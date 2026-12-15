using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// The server (SH12): rooms over one Transport, stepped a beat at a time — each beat one
    /// tick of every match on — by whatever keeps its time. Nothing here is the engine's: the
    /// tests drive it over a loopback, a server process over a socket.
    ///
    /// Every client is hostile until it is not (R9). Its first packet must be a HELLO of this
    /// protocol and data with a display name ServerRules accepts, or it is refused — VERSION
    /// and DATA name the mismatch — and its connection closed. After that, a packet too big,
    /// unreadable or of a kind a client never sends ends the connection, as do too many
    /// packets a second, too many CREATEs and JOINs, a silence too long and a backlog a client
    /// has stopped reading. A client's input only ever reaches its own seat: the seat is the
    /// connection's, never the packet's, and one who watches has none. A room holds
    /// PlayersPerRoom members, watchers among them, so its players never outnumber the
    /// match's seats. Rooms and connections are capped — a client past the cap is told so —
    /// an idle room is closed, a finished match let go, a player silent too long given up for
    /// gone, and the matches built in a second, and by one connection, are capped.
    ///
    /// A QUICK game needs no code: the client is put in the waiting quick game with room for
    /// it, the oldest first, or a new one is made. A quick game starts on its own — QuickWait
    /// after it was made, or as soon as it is full — with every player waiting in it and bots
    /// on the rest, and waits QuickWait again after each match. Its host may still start it
    /// sooner, and its code still lets a friend in.
    ///
    /// A match whose sinking is baked is made ready by the server's MatchWork (ADR 0118's
    /// amendment in the Rust port): apart from the beat where it runs work so, the room
    /// Starting meanwhile and BEGIN sent once her sinking is baked, her sim made and her bots
    /// seated, so no room's beat waits on another's bake. At most MaxBakes at once, those of
    /// rooms closed mid-bake among them; a START past them, or with no thread to be had, is
    /// BUSY. Each player bakes the sinking too and holds it to the digest BEGIN carries: no
    /// timeline travels. A match steps once every player in it has sent a frame, or
    /// LoadTimeout after BEGIN, so a player whose bake is slow plays from the countdown's
    /// first tick; one still loading then is let go. A room whose making or step throws is
    /// closed, its members told, and the server's other rooms play on.
    ///
    /// A room's match is its host's to choose while it waits (CHOICES, the Rust port's
    /// protocol 14): any ship of the fleet, her scenario, the bots, the seats, the pace, the
    /// bonuses and the time of day it is drawn in, checked as hostile input (RoomOffer) and
    /// shown to everyone in every ROSTER; a refused choice is CHOICES, the room's left as they
    /// were. Its players never outnumber its seats: a JOIN or a WATCH to play past them is
    /// ROOM_FULL. A quick game's are the server's: QuickShips in turn, the server's pace,
    /// bonuses and time of day. At most MaxHeavyRooms of HeavyShips start or play at once, a
    /// START past them BUSY. Each client makes the match BEGIN names of its choices and holds
    /// it to BEGIN's match hash.
    ///
    /// A room code is all that keeps a room to those it is given to, and every player is
    /// shown the match seeds: codes and seeds come from separate Draws, so no seed seen says
    /// anything of a code.
    ///
    /// The log, line by line through Logged: who came and went, each room's match, its
    /// transcript, and every LogInterval each running room's tick time, round trips and
    /// snapshot bandwidth — timed by the clock in microseconds the server is given, where
    /// Godot reads the engine's: the sim reads none of its own, and with none every time is 0.
    /// </summary>
    public sealed class RoomServer
    {
        /// <summary>A line for the server's log.</summary>
        public event Action<string>? Logged;

        /// <summary>A room's match has finished and been let go: its linger over, or everyone gone.</summary>
        public event Action<string>? MatchFinished;

        /// <summary>
        /// Where a connection is: waiting for its HELLO, welcomed and in no room, in a room, or
        /// refused and about to be closed.
        /// </summary>
        public enum Stage
        {
            Hello,
            Lobby,
            Room,
            Leaving,
        }

        /// <summary>The most round trips a connection keeps, oldest dropped first.</summary>
        public const int RttSamples = 512;

        /// <summary>
        /// Codes drawn for one room before the server gives up on it: a free one comes at the
        /// first draw but for a sliver of the time, unless the Draws are broken.
        /// </summary>
        public const int CodeDraws = 16;

        /// <summary>One client's connection.</summary>
        public sealed class Connection
        {
            public readonly int Peer;
            public Stage Stage = Stage.Hello;
            public string Name = "";
            public Room? Room;

            /// <summary>The beat its stage began at.</summary>
            public int Since;

            /// <summary>The beat it last sent an input or a pong at, or its stage began at if later.</summary>
            public int Heard;

            /// <summary>
            /// Whether its match has begun and no input of it has come yet: its client is
            /// building the match, held to LoadTimeout rather than SilenceTimeout.
            /// </summary>
            public bool Loading;

            /// <summary>
            /// The beat a watcher's loading ends at, LoadTimeout after its match began: it sends
            /// no input to end it. -1 for a player's, ended by its first input.
            /// </summary>
            public int LoadEnds = -1;

            /// <summary>
            /// The CREATEs and JOINs it has used of RoomAttempts, and the beat the next one given
            /// back is counted from: one each AttemptRefill.
            /// </summary>
            public int Attempts;
            public int AttemptsFrom;

            /// <summary>The beat it last started a match at; -1 when it never has.</summary>
            public int Started = -1;

            /// <summary>The beat the current second of its packets began at, and how many came in it.</summary>
            public int WindowFrom;
            public int WindowPackets;

            /// <summary>
            /// The last PING's stamp, the beat it went at and when, in microseconds; -1 when none
            /// is out.
            /// </summary>
            public long PingStamp = -1;
            public int PingBeat;
            public long PingUsec;
            public readonly List<double> RttMs = new List<double>();

            public Connection(int peerId, int beat)
            {
                Peer = peerId;
                Since = beat;
                Heard = beat;
                AttemptsFrom = beat;
                WindowFrom = beat;
            }
        }

        private readonly Transport _wire;
        private readonly ServerRules _rules;
        private readonly NetRules _net;
        private readonly MatchRules _matchRules;
        private readonly RoomCodec _codec;
        private readonly Draws _seeds;
        private readonly Draws _codes;
        private readonly Func<long> _microseconds;
        private readonly MatchWork _work;

        /// <summary>What its rooms may play, read once.</summary>
        private readonly RoomOffer _offer;

        /// <summary>How many quick games have taken their ship from QuickShips.</summary>
        private int _rotation;
        private int _beat;

        /// <summary>The makings under way: the starting rooms' and those of rooms closed mid-bake.</summary>
        private int _bakes;

        /// <summary>The makings of rooms closed mid-bake, counted against MaxBakes until each ends.</summary>
        private readonly List<Making<ReadyMatch>> _orphans = new List<Making<ReadyMatch>>();

        /// <summary>
        /// The stamp of the last ping sent, counted as a u32: settable so a test can bring it
        /// to its wrap, as Godot's test sets the field.
        /// </summary>
        public long Pings { get; set; }

        /// <summary>The beat the current second of STARTs began at, and how many came in it.</summary>
        private int _startsFrom;
        private int _starts;

        /// <summary>Peer id → Connection.</summary>
        private readonly OrderedMap<int, Connection> _connections = new OrderedMap<int, Connection>();

        /// <summary>
        /// Peer id → the beat it was turned away at, the server full: closed RefusalLinger
        /// later, once it has read why. Never more than MaxConnections at once.
        /// </summary>
        private readonly OrderedMap<int, int> _full = new OrderedMap<int, int>();

        /// <summary>Code → Room.</summary>
        private readonly OrderedMap<string, Room> _rooms = new OrderedMap<string, Room>();

        /// <summary>
        /// A server of a match rules' matches over a wire, drawing match seeds from seeds and
        /// room codes' letters from codes, its ticks and round trips timed by a clock in
        /// microseconds — none, all zero —, its matches made ready where work says: on the
        /// beat when none is given.
        /// </summary>
        public RoomServer(
            Transport wire,
            ServerRules serverRules,
            NetRules netRules,
            MatchRules matchRules,
            Draws seeds,
            Draws codes,
            Func<long>? microseconds = null,
            MatchWork? work = null)
        {
            _work = work ?? new MatchWork();
            _wire = wire;
            _rules = serverRules;
            _net = netRules;
            _matchRules = matchRules;
            _seeds = seeds;
            _codes = codes;
            _microseconds = microseconds ?? (() => 0L);
            _codec = new RoomCodec(DataHash(matchRules, netRules));
            _offer = new RoomOffer(matchRules);
        }

        /// <summary>
        /// The hash a client's data must match at its HELLO (the Rust port's, protocol 14): the
        /// sim's build and the protocol, every file of the data but its words (locale/) and the
        /// server's own rules (net/server.json, tuned without a release: no match reads it but
        /// through BEGIN), and the MatchHash of the match rules' own match at each pace — the
        /// rules as read, which a tool or a test may change whatever the files say. A room's
        /// match is any of the data's, its choices told in BEGIN with its own match's hash.
        /// </summary>
        public static string DataHash(MatchRules matchRules, NetRules netRules)
        {
            List<string> described = new List<string>
            {
                WireCodec.SimBuild.ToString(CultureInfo.InvariantCulture),
                WireCodec.ProtocolVersion.ToString(CultureInfo.InvariantCulture),
                FilesHash(matchRules.DataRoot),
            };
            MatchChoices over = new MatchChoices();
            foreach (bool fast in new[] { false, true })
            {
                RoomChoices choices = new RoomChoices { Fast = fast };
                MatchConfig config = choices.Config(matchRules, over, 0, out string why)
                    ?? throw new InvalidOperationException("data: " + why);
                described.Add(WireCodec.MatchHash(config, netRules));
            }

            return WireCodec.Sha256Text(string.Join("|", described));
        }

        /// <summary>The server's own rules, which the HELLO's hash leaves out.</summary>
        private const string ServerOwn = "net/server.json";

        /// <summary>A Data folder's files' hash by its path, worked out once a process.</summary>
        private static readonly Dictionary<string, string> FilesRead = new Dictionary<string, string>();

        /// <summary>
        /// The hash of every file under a Data folder but locale/ and the server's own rules,
        /// in the order of their paths ('/' between folders): each its path, a zero byte, its
        /// length as eight bytes little-endian and its bytes, carriage returns dropped so a
        /// checkout's line endings never part two machines — the Rust port's, byte for byte.
        /// </summary>
        public static string FilesHash(string dataRoot)
        {
            lock (FilesRead)
            {
                if (FilesRead.TryGetValue(dataRoot, out string kept))
                {
                    return kept;
                }
            }

            List<string> paths = new List<string>();
            FilesUnder(dataRoot, "", paths);
            if (paths.Count == 0)
            {
                throw new InvalidOperationException("data: " + dataRoot + ": no data files");
            }

            paths.Sort(StringComparer.Ordinal);
            List<byte> all = new List<byte>();
            foreach (string path in paths)
            {
                byte[] read = File.ReadAllBytes(Path.Combine(dataRoot, path));
                List<byte> bytes = new List<byte>(read.Length);
                foreach (byte value in read)
                {
                    if (value != (byte)'\r')
                    {
                        bytes.Add(value);
                    }
                }

                all.AddRange(Encoding.UTF8.GetBytes(path));
                all.Add(0);
                long length = bytes.Count;
                for (int shift = 0; shift < 64; shift += 8)
                {
                    all.Add((byte)((length >> shift) & 0xFF));
                }

                all.AddRange(bytes);
            }

            string hash;
            using (SHA256 hashing = SHA256.Create())
            {
                hash = WireCodec.HexEncode(hashing.ComputeHash(all.ToArray()));
            }

            lock (FilesRead)
            {
                FilesRead[dataRoot] = hash;
            }

            return hash;
        }

        private static void FilesUnder(string folder, string under, List<string> paths)
        {
            foreach (string entry in Directory.GetFileSystemEntries(folder))
            {
                string name = Path.GetFileName(entry);
                string path = under.Length == 0 ? name : under + "/" + name;
                if (Directory.Exists(entry))
                {
                    if (path != "locale")
                    {
                        FilesUnder(entry, path, paths);
                    }
                }
                else if (path != ServerOwn)
                {
                    paths.Add(path);
                }
            }
        }

        /// <summary>Every reason a server of these rules cannot run; empty when it can.</summary>
        public static List<string> Problems(ServerRules serverRules, NetRules netRules, MatchRules matchRules)
        {
            List<string> found = serverRules.Problems();
            found.AddRange(netRules.Problems());
            found.AddRange(matchRules.Problems());
            if (found.Count == 0)
            {
                found.AddRange(MatchConfig.FromRules(matchRules, 0).Problems());
                try
                {
                    DataHash(matchRules, netRules);
                }
                catch (Exception unread) when (unread is InvalidOperationException || unread is IOException || unread is UnauthorizedAccessException)
                {
                    found.Add(unread.Message);
                }

                RoomOffer offer = new RoomOffer(matchRules);
                RoomChoices standard = RoomChoices.Standard(serverRules);
                RoomChoices? own = offer.Check(standard, 0, out string why);
                if (own == null || offer.Config(own, 0, out why) == null)
                {
                    found.Add("match: " + why);
                }

                foreach (string ship in serverRules.QuickShips)
                {
                    RoomChoices quick = standard.Copy();
                    quick.Ship = ship;
                    if (offer.Check(quick, serverRules.PlayersPerRoom, out why) == null)
                    {
                        found.Add("server: quick_ships: " + why);
                    }
                }

                if (serverRules.PlayersPerRoom > matchRules.Seats)
                {
                    found.Add("server: players_per_room must be at most the match's seats");
                }

                BotProfile? profile = BotProfile.ForTier(matchRules.DataRoot, matchRules.BotTier);
                if (profile == null)
                {
                    found.Add("bot: no profile for the tier " + matchRules.BotTier);
                }
                else
                {
                    found.AddRange(profile.Problems());
                }
            }

            return found;
        }

        public Room? RoomOf(string code)
        {
            return _rooms.TryGetValue(code, out Room room) ? room : null;
        }

        public int RoomCount()
        {
            return _rooms.Count;
        }

        public int ConnectionCount()
        {
            return _connections.Count;
        }

        /// <summary>The makings under way: the starting rooms' and those of rooms closed mid-bake.</summary>
        public int BakeCount()
        {
            return _bakes;
        }

        /// <summary>
        /// One beat: what has come taken in, every room's match a tick on, then the clocks —
        /// timeouts, pings, idle rooms, the log.
        /// </summary>
        public void Step()
        {
            _beat += 1;
            TakeIn();
            Reap();
            foreach (string code in _rooms.Keys())
            {
                if (_rooms.TryGetValue(code, out Room room))
                {
                    StepOrClose(room);
                }
            }

            KeepTime();
        }

        /// <summary>
        /// Connections opened and closed, and packets taken in, between beats as well as on
        /// them: a pong is timed as it comes, and a frame waits in its seat's buffer. A peer
        /// that opened and closed since the last look is never a connection at all.
        /// </summary>
        public void TakeIn()
        {
            HashSet<int> gone = new HashSet<int>();
            foreach (int peer in _wire.Closed())
            {
                gone.Add(peer);
                Forget(peer);
            }

            foreach (int peer in _wire.Opened())
            {
                if (!gone.Contains(peer))
                {
                    Accept(peer);
                }
            }

            foreach (Transport.Packet packet in _wire.Receive())
            {
                Take(packet);
            }
        }

        /// <summary>
        /// Makes a peer a connection, or — the server full — tells it so and lets it go:
        /// closed at once when as many are already waiting to be.
        /// </summary>
        private void Accept(int peer)
        {
            if (_connections.Count < _rules.MaxConnections)
            {
                _connections.Set(peer, new Connection(peer, _beat));
                return;
            }

            Say("peer " + Num(peer) + " turned away: " + Num(_connections.Count) + " connections already");
            if (_full.Count < _rules.MaxConnections)
            {
                _wire.Send(peer, _codec.EncodeRefused(RoomCodec.Refusal.ServerFull));
                _full.Set(peer, _beat);
            }
            else
            {
                _wire.Close(peer);
            }
        }

        private void Forget(int peer)
        {
            _full.Remove(peer);
            if (!_connections.TryGetValue(peer, out Connection connection))
            {
                return;
            }

            _connections.Remove(peer);
            if (connection.Stage != Stage.Leaving)
            {
                Say(Who(connection) + " disconnected");
            }

            LeaveRoom(connection);
        }

        private void Take(Transport.Packet packet)
        {
            if (!_connections.TryGetValue(packet.Peer, out Connection connection) || connection.Stage == Stage.Leaving)
            {
                return;
            }

            if (_beat - connection.WindowFrom >= Ticks.Rate)
            {
                connection.WindowFrom = _beat;
                connection.WindowPackets = 0;
            }

            connection.WindowPackets += 1;
            if (connection.WindowPackets > _rules.PacketsPerSecond)
            {
                TurnAway(connection, RoomCodec.Refusal.Flood);
                return;
            }

            if (packet.Bytes.Length > _rules.PacketBytes)
            {
                TurnAway(connection, RoomCodec.Refusal.Malformed);
                return;
            }

            if (connection.Stage == Stage.Hello)
            {
                Hello(connection, packet.Bytes);
                return;
            }

            RoomCodec.Message? message = _codec.Decode(packet.Bytes);
            if (message == null)
            {
                TurnAway(connection, RoomCodec.Refusal.Malformed);
                return;
            }

            switch (message.Kind)
            {
                case WireCodec.Kind.Input:
                    {
                        // Only a seated player's, to their room's match — whose host reads it as
                        // the connection's seat's; late ones from a room left are dropped unread.
                        connection.Heard = _beat;
                        connection.Loading = false;
                        Room? at = connection.Room;
                        if (at != null && at.Phase == Room.RoomPhase.Playing)
                        {
                            at.Wire.Deliver(packet);
                        }

                        break;
                    }

                case WireCodec.Kind.Pong:
                    connection.Heard = _beat;
                    Pong(connection, message.Value);
                    break;
                case WireCodec.Kind.Create:
                    Create(connection);
                    break;
                case WireCodec.Kind.Quick:
                    QuickGame(connection);
                    break;
                case WireCodec.Kind.Join:
                    Join(connection, message.Text);
                    break;
                case WireCodec.Kind.Start:
                    StartMatch(connection);
                    break;
                case WireCodec.Kind.Choices:
                    Choose(connection, message.Choices!);
                    break;
                case WireCodec.Kind.Watch:
                    Watch(connection, message.Value == 1);
                    break;
                case WireCodec.Kind.Leave:
                    Leave(connection);
                    break;
                default:
                    TurnAway(connection, RoomCodec.Refusal.Malformed);
                    break;
            }
        }

        private void Hello(Connection connection, byte[] bytes)
        {
            switch (_codec.Wire.MismatchOf(bytes))
            {
                case WireCodec.Mismatch.Version:
                    TurnAway(connection, RoomCodec.Refusal.Version);
                    return;
                case WireCodec.Mismatch.Data:
                    TurnAway(connection, RoomCodec.Refusal.Data);
                    return;
            }

            RoomCodec.Message? message = _codec.Decode(bytes);
            if (message == null || message.Kind != WireCodec.Kind.Hello)
            {
                TurnAway(connection, RoomCodec.Refusal.Malformed);
                return;
            }

            string cleaned = _rules.CleanName(message.Text);
            if (cleaned.Length == 0)
            {
                TurnAway(connection, RoomCodec.Refusal.Name);
                return;
            }

            connection.Name = cleaned;
            Enter(connection, Stage.Lobby);
            _wire.Send(connection.Peer, _codec.EncodeBare(WireCodec.Kind.Welcome));
            Say(Who(connection) + " said hello");
        }

        private void Create(Connection connection)
        {
            if (connection.Room != null)
            {
                Refuse(connection, RoomCodec.Refusal.InRoom);
                return;
            }

            if (!Attempt(connection))
            {
                return;
            }

            Room? created = NewRoom(connection);
            if (created != null)
            {
                created.Choices = StandardChoices();
                Seat(connection, created);
            }
        }

        /// <summary>Puts a connection in the waiting quick game with room for it — the oldest — or in a new one.</summary>
        private void QuickGame(Connection connection)
        {
            if (connection.Room != null)
            {
                Refuse(connection, RoomCodec.Refusal.InRoom);
                return;
            }

            if (!Attempt(connection))
            {
                return;
            }

            foreach (Room waiting in _rooms.Values())
            {
                if (waiting.Quick && waiting.Phase == Room.RoomPhase.Waiting && waiting.Members.Count < _rules.PlayersPerRoom
                    && waiting.Players() < waiting.Choices.Seats)
                {
                    Seat(connection, waiting);
                    return;
                }
            }

            Room? created = NewRoom(connection);
            if (created == null)
            {
                return;
            }

            created.Quick = true;
            created.Choices = QuickChoices();
            created.StartsAt = _beat + ServerRules.Beats(_rules.QuickWait);
            Say("room " + created.Code + " is a quick game on the " + created.Choices.Ship);
            Seat(connection, created);
        }

        /// <summary>
        /// A new room, made for a connection; null, and the connection told why, when the
        /// server holds all the rooms it may or draws no free code.
        /// </summary>
        private Room? NewRoom(Connection connection)
        {
            if (_rooms.Count >= _rules.MaxRooms)
            {
                Refuse(connection, RoomCodec.Refusal.ServerFull);
                return null;
            }

            string code = NewCode();
            if (code.Length == 0)
            {
                Say("no free room code drawn for " + Who(connection));
                Refuse(connection, RoomCodec.Refusal.Busy);
                return null;
            }

            Room created = new Room(code, _wire, _beat, _microseconds);
            _rooms.Set(created.Code, created);
            Say("room " + created.Code + " created by " + Who(connection));
            return created;
        }

        private void Join(Connection connection, string typed)
        {
            if (connection.Room != null)
            {
                Refuse(connection, RoomCodec.Refusal.InRoom);
                return;
            }

            if (!Attempt(connection))
            {
                return;
            }

            Room? joined = RoomOf(RoomCodec.NormalizeCode(typed));
            if (joined == null)
            {
                Refuse(connection, RoomCodec.Refusal.NoRoom);
            }
            else if (joined.Phase != Room.RoomPhase.Waiting)
            {
                Refuse(connection, RoomCodec.Refusal.Playing);
            }
            else if (joined.Members.Count >= _rules.PlayersPerRoom || joined.Players() >= joined.Choices.Seats)
            {
                Refuse(connection, RoomCodec.Refusal.RoomFull);
            }
            else
            {
                Seat(connection, joined);
            }
        }

        /// <summary>
        /// Counts a CREATE or JOIN of a connection's, one of those used given back each
        /// AttemptRefill; false, and the connection turned away, when it is one too many.
        /// </summary>
        private bool Attempt(Connection connection)
        {
            int refill = ServerRules.Beats(_rules.AttemptRefill);
            int back = (_beat - connection.AttemptsFrom) / refill;
            if (back >= connection.Attempts)
            {
                connection.Attempts = 0;
                connection.AttemptsFrom = _beat;
            }
            else
            {
                connection.Attempts -= back;
                connection.AttemptsFrom += back * refill;
            }

            connection.Attempts += 1;
            if (connection.Attempts > _rules.RoomAttempts)
            {
                TurnAway(connection, RoomCodec.Refusal.Attempts);
                return false;
            }

            return true;
        }

        private void Seat(Connection connection, Room into)
        {
            into.Add(connection.Peer, into.FreeName(connection.Name, _rules.NameLength), _beat);
            connection.Room = into;
            Enter(connection, Stage.Room);
            Say("room " + into.Code + ": " + Who(connection) + " is in ("
                + Num(into.Members.Count) + "/" + Num(_rules.PlayersPerRoom) + ")");
            SendRosters(into);
        }

        private void StartMatch(Connection connection)
        {
            Room? at = connection.Room;
            if (at == null)
            {
                Refuse(connection, RoomCodec.Refusal.NoRoom);
                return;
            }

            if (at.HostPeer() != connection.Peer)
            {
                Refuse(connection, RoomCodec.Refusal.NotHost);
                return;
            }

            if (at.Phase != Room.RoomPhase.Waiting)
            {
                Refuse(connection, RoomCodec.Refusal.Playing);
                return;
            }

            if (!at.HasPlayers())
            {
                Refuse(connection, RoomCodec.Refusal.NoPlayers);
                return;
            }

            if (at.Players() > at.Choices.Seats)
            {
                Refuse(connection, RoomCodec.Refusal.Choices);
                return;
            }

            if (!MayBuild(connection))
            {
                Refuse(connection, RoomCodec.Refusal.Busy);
                return;
            }

            if (!BeginMatch(at, connection))
            {
                Refuse(connection, RoomCodec.Refusal.Busy);
            }
        }

        /// <summary>
        /// A host's choice of its waiting room's match: checked by the offer — a quick game's
        /// are the server's — and refused CHOICES, the room's left as they were, where the
        /// server plays no such match; else the room's, shown to everyone in it.
        /// </summary>
        private void Choose(Connection connection, RoomChoices asked)
        {
            Room? at = connection.Room;
            if (at == null)
            {
                Refuse(connection, RoomCodec.Refusal.NoRoom);
                return;
            }

            if (at.HostPeer() != connection.Peer)
            {
                Refuse(connection, RoomCodec.Refusal.NotHost);
                return;
            }

            if (at.Phase != Room.RoomPhase.Waiting)
            {
                Refuse(connection, RoomCodec.Refusal.Playing);
                return;
            }

            string why = "a quick game plays the server's ships";
            RoomChoices? chosen = at.Quick ? null : _offer.Check(asked, at.Players(), out why);
            if (chosen == null)
            {
                Say("room " + at.Code + ": choices refused: " + why);
                Refuse(connection, RoomCodec.Refusal.Choices);
                return;
            }

            if (chosen.Same(at.Choices))
            {
                return;
            }

            at.Choices = chosen;
            at.Since = _beat;
            Say("room " + at.Code + ": " + chosen.Described());
            SendRosters(at);
        }

        /// <summary>A room's choices until its host chooses: the server's, as the offer fills them.</summary>
        private RoomChoices StandardChoices()
        {
            RoomChoices standard = RoomChoices.Standard(_rules);
            return _offer.Check(standard, 0, out _) ?? standard;
        }

        /// <summary>A new quick game's: the next of QuickShips, or the standard ones with none, or should the data not play her.</summary>
        private RoomChoices QuickChoices()
        {
            List<string> ships = _rules.QuickShips;
            if (ships.Count == 0)
            {
                return StandardChoices();
            }

            RoomChoices quick = RoomChoices.Standard(_rules);
            quick.Ship = ships[_rotation % ships.Count];
            _rotation = (_rotation + 1) % ships.Count;
            RoomChoices? checkedChoices = _offer.Check(quick, 0, out string why);
            if (checkedChoices == null)
            {
                Say("quick ship " + quick.Ship + " skipped: " + why);
                return StandardChoices();
            }

            return checkedChoices;
        }

        /// <summary>
        /// Starts a waiting quick game whose wait is over, or which is full: when someone in it
        /// plays and the server may build a match this beat — else on a later beat, its wait
        /// begun again when everyone in it watches or no seed is drawn.
        /// </summary>
        private void StartQuick(Room waiting)
        {
            if (waiting.Members.Count < _rules.PlayersPerRoom && _beat < waiting.StartsAt)
            {
                return;
            }

            if (waiting.HasPlayers() && !MayBuild(null))
            {
                return;
            }

            if (!waiting.HasPlayers() || !BeginMatch(waiting, null))
            {
                WaitAgain(waiting);
                SendRosters(waiting);
            }
        }

        /// <summary>
        /// Builds a room's match — for a connection, or for the server itself, a quick game's,
        /// when null —, its players told once it is made ready: at once for a match with no
        /// sinking to bake, else once its making is done (Baked); false, nothing built, when no
        /// seed is drawn, MaxBakes are under way or no making can begin.
        /// </summary>
        private bool BeginMatch(Room at, Connection? by)
        {
            if (at.Players() > at.Choices.Seats)
            {
                Say("room " + at.Code + ": " + Num(at.Players()) + " players for " + Num(at.Choices.Seats) + " seats");
                return false;
            }

            long matchSeed = _seeds.U32();
            if (matchSeed < 0)
            {
                Say("room " + at.Code + ": no match seed drawn");
                return false;
            }

            RoomChoices choices = at.Choices.Copy();
            MatchConfig? config = _offer.Config(choices, matchSeed, out string why);
            if (config == null)
            {
                Say("room " + at.Code + ": no match: " + why);
                return false;
            }

            bool heavy = _rules.HeavyShips.Contains(Fleet.NameOf(config.Ship));
            int heavyRooms = HeavyRooms();
            if (heavy && heavyRooms >= _rules.MaxHeavyRooms)
            {
                Say("room " + at.Code + ": " + Num(heavyRooms) + " heavy rooms on already");
                return false;
            }

            at.Heavy = heavy;
            if (config.Choosing() == null)
            {
                CountBuild(by);
                at.StartsAt = -1;
                Go(at, Ready(config, false));
                return true;
            }

            if (_bakes >= _rules.MaxBakes)
            {
                Say("room " + at.Code + ": " + Num(_bakes) + " bakes on already");
                return false;
            }

            // Made apart, on rules of its own: nothing of the server's loaded ships is shared
            // with a thread (MatchWork).
            string dataRoot = _matchRules.DataRoot;
            Making<ReadyMatch>? making = _work.Begin(
                "bake " + at.Code,
                apart => Ready(apart ? Apart(dataRoot, choices, matchSeed) : config, apart));
            if (making == null)
            {
                Say("room " + at.Code + ": no thread to bake on");
                return false;
            }

            _bakes += 1;
            CountBuild(by);
            at.StartsAt = -1;
            at.Making = making;
            at.Phase = Room.RoomPhase.Starting;
            at.Since = _beat;
            Say("room " + at.Code + ": baking her sinking · seed " + matchSeed.ToString(CultureInfo.InvariantCulture));
            return true;
        }

        /// <summary>How many rooms' matches of a heavy ship are starting or on.</summary>
        private int HeavyRooms()
        {
            int heavy = 0;
            foreach (Room room in _rooms.Values())
            {
                heavy += room.Heavy && room.Phase != Room.RoomPhase.Waiting ? 1 : 0;
            }

            return heavy;
        }

        /// <summary>
        /// The match choices make with a seed on match rules read again from a Data folder:
        /// what a making apart from the beat makes, so nothing of the server's loaded ships is
        /// shared with its thread (MatchWork).
        /// </summary>
        public static MatchConfig Apart(string dataRoot, RoomChoices choices, long matchSeed)
        {
            return choices.Config(MatchRules.Load(dataRoot), new MatchChoices(), matchSeed, out string why)
                ?? throw new InvalidOperationException("no match: " + why);
        }

        /// <summary>
        /// A config's match made ready: her sinking baked where the server's work bakes, her
        /// sim made — her shapes warmed whole when made apart, so no tick of hers builds them —
        /// and a bot of her tier for every seat. Run by MatchWork, on the beat or apart.
        /// </summary>
        private ReadyMatch Ready(MatchConfig config, bool apart)
        {
            _work.Bake(config);
            MatchSim sim = MatchSim.Create(config);
            if (apart)
            {
                ShapeWarmer.Warm(sim);
            }

            BotProfile profile = BotProfile.ForTier(config.DataRoot, config.BotTier)
                ?? throw new InvalidOperationException("no bot profile for the tier " + config.BotTier);
            return new ReadyMatch(config, sim, BotInputSource.Fill(config, profile));
        }

        /// <summary>
        /// A starting room's making, once done: its match begun, or — nobody left to play it —
        /// the room waiting again. True when the making failed, and the room is to be closed.
        /// </summary>
        private bool Baked(Room starting)
        {
            Making<ReadyMatch>? making = starting.Making;
            if (making == null || !making.IsDone())
            {
                return false;
            }

            ReadyMatch? ready = making.Wait();
            starting.Making = null;
            _bakes -= 1;
            if (ready == null)
            {
                return true;
            }

            if (starting.HasPlayers())
            {
                Go(starting, ready);
                return false;
            }

            starting.Reopen(_beat);
            WaitAgain(starting);
            Say("room " + starting.Code + ": nobody left to play");
            SendRosters(starting);
            return false;
        }

        /// <summary>Lets go the ended makings of rooms closed mid-bake.</summary>
        private void Reap()
        {
            int before = _orphans.Count;
            _orphans.RemoveAll(orphan =>
            {
                if (!orphan.IsDone())
                {
                    return false;
                }

                orphan.Wait();
                return true;
            });
            _bakes -= before - _orphans.Count;
        }

        /// <summary>A quick game's wait begun again; nothing for a room of a host's.</summary>
        private void WaitAgain(Room waiting)
        {
            if (waiting.Quick)
            {
                waiting.StartsAt = _beat + ServerRules.Beats(_rules.QuickWait);
            }
        }

        /// <summary>
        /// Starts a match made ready and tells its players — BEGIN, with the digest of her
        /// sinking's timeline, which each player bakes again and holds to it.
        /// </summary>
        private void Go(Room at, ReadyMatch ready)
        {
            MatchConfig config = ready.Config;
            at.Start(ready, _net, _beat, _codec.Wire);
            SinkTimeline? timeline = at.Host!.Runner.Sim.Schedule.Timeline();
            string digest = timeline != null ? timeline.Digest() : "";
            string matchHash = WireCodec.MatchHash(config, _net);
            RoomChoices choices = at.Choices;
            int loading = ServerRules.Beats(_rules.LoadTimeout);
            List<string> players = new List<string>();
            List<string> watchers = new List<string>();
            foreach (Room.Member player in at.Members)
            {
                // Its silence counts from here, held to LoadTimeout until its first input — a
                // watcher's, sending none, for LoadTimeout: its client bakes her sinking and
                // builds the match, which may outlast SilenceTimeout.
                if (_connections.TryGetValue(player.Peer, out Connection member))
                {
                    member.Heard = _beat;
                    member.Loading = true;
                    member.LoadEnds = _beat + loading;
                }

                if (player.Watching)
                {
                    watchers.Add(player.Name);
                }
                else
                {
                    players.Add(player.Name + " seat " + Num(player.Seat));
                }

                byte[] begin = _codec.EncodeBegin(config.MatchSeed, player.Seat, choices, matchHash, digest);
                _wire.Send(player.Peer, begin);
            }

            string pace = choices.Fast ? "fast" : "paced";
            string bonuses = choices.Bonuses ? "on" : "off";
            Say("room " + at.Code + ": match begins · " + Fleet.NameOf(config.Ship)
                + (choices.Scenario.Length != 0 ? " · " + choices.Scenario : "")
                + " · seed " + config.MatchSeed.ToString(CultureInfo.InvariantCulture)
                + " · " + Num(config.Seats) + " seats · " + pace + " sinking · bonuses " + bonuses + " · "
                + string.Join(", ", players)
                + (players.Count < config.Seats ? " · bots on the rest" : "")
                + (watchers.Count > 0 ? " · " + string.Join(", ", watchers) + " watching" : ""));
            SendRosters(at);
        }

        /// <summary>
        /// Whether a playing room's match steps: once every player still in it has sent a
        /// frame, or LoadTimeout is over since it began.
        /// </summary>
        private bool Loaded(Room playing)
        {
            if (playing.Loaded)
            {
                return true;
            }

            bool waited = _beat - playing.Begun >= ServerRules.Beats(_rules.LoadTimeout);
            bool all = true;
            foreach (Room.Member member in playing.Members)
            {
                if (!member.Gone && !member.Watching
                    && _connections.TryGetValue(member.Peer, out Connection connection) && connection.Loading)
                {
                    all = false;
                }
            }

            playing.Loaded = waited || all;
            return playing.Loaded;
        }

        /// <summary>
        /// Has a connection watch its room's matches when on, else play them: its own say,
        /// while the room waits.
        /// </summary>
        private void Watch(Connection connection, bool on)
        {
            Room? at = connection.Room;
            if (at == null)
            {
                Refuse(connection, RoomCodec.Refusal.NoRoom);
                return;
            }

            if (at.Phase != Room.RoomPhase.Waiting)
            {
                Refuse(connection, RoomCodec.Refusal.Playing);
                return;
            }

            Room.Member member = at.MemberOf(connection.Peer)!;
            if (member.Watching == on)
            {
                return;
            }

            if (!on && at.Players() >= at.Choices.Seats)
            {
                Refuse(connection, RoomCodec.Refusal.RoomFull);
                return;
            }

            member.Watching = on;
            at.Since = _beat;
            Say("room " + at.Code + ": " + Who(connection) + " " + (on ? "watches" : "plays"));
            SendRosters(at);
        }

        /// <summary>
        /// Whether a match may be built for a connection now: no sooner than StartCooldown after
        /// its last, and no more than StartsPerSecond on the whole server — the last alone for a
        /// quick game starting itself, the connection null.
        /// </summary>
        private bool MayBuild(Connection? connection)
        {
            int cooldown = ServerRules.Beats(_rules.StartCooldown);
            if (connection != null && connection.Started >= 0 && _beat - connection.Started < cooldown)
            {
                return false;
            }

            if (_beat - _startsFrom >= Ticks.Rate)
            {
                _startsFrom = _beat;
                _starts = 0;
            }

            return _starts < _rules.StartsPerSecond;
        }

        /// <summary>
        /// Counts a match built for a connection against both of MayBuild's limits: only once
        /// its seed is drawn, as a START refused before that built nothing.
        /// </summary>
        private void CountBuild(Connection? connection)
        {
            _starts += 1;
            if (connection != null)
            {
                connection.Started = _beat;
            }
        }

        private void Leave(Connection connection)
        {
            if (connection.Room == null)
            {
                return;
            }

            LeaveRoom(connection);
            Enter(connection, Stage.Lobby);
        }

        /// <summary>
        /// Takes a connection out of its room, if it is in one: the room's other players are
        /// told, or the room is closed when nobody is left in it.
        /// </summary>
        private void LeaveRoom(Connection connection)
        {
            Room? left = connection.Room;
            if (left == null)
            {
                return;
            }

            connection.Room = null;
            int seat = left.MemberOf(connection.Peer)!.Seat;
            bool hosted = left.HostPeer() == connection.Peer;
            left.Remove(connection.Peer, _beat);
            if (left.Phase == Room.RoomPhase.Playing && seat < 0)
            {
                Say("room " + left.Code + ": " + connection.Name + " left, watching no more");
            }
            else if (left.Phase == Room.RoomPhase.Playing)
            {
                Say("room " + left.Code + ": " + connection.Name + " left · seat " + Num(seat) + " to a bot");
            }
            else
            {
                Say("room " + left.Code + ": " + connection.Name + " left");
            }

            if (left.Present().Count == 0)
            {
                CloseRoom(left, "everyone left");
            }
            else
            {
                if (hosted)
                {
                    Say("room " + left.Code + ": " + left.MemberOf(left.HostPeer())!.Name + " hosts now");
                }

                SendRosters(left);
            }
        }

        /// <summary>
        /// A room stepped (StepRoom), or closed — its members told ROOM_CLOSED — where its
        /// making failed or its step threw: the server's other rooms play on.
        /// </summary>
        private void StepOrClose(Room stepped)
        {
            string why;
            try
            {
                if (!StepRoom(stepped))
                {
                    return;
                }

                why = "her sinking's bake failed";
            }
            catch (Exception thrown)
            {
                why = "it threw stepping: " + thrown.Message;
            }

            CloseRoom(stepped, why);
        }

        /// <summary>A room's beat; true when its making failed, and it is to be closed.</summary>
        private bool StepRoom(Room stepped)
        {
            // A quick game started here plays its first tick on this beat, as a START's does.
            if (stepped.Quick && stepped.Phase == Room.RoomPhase.Waiting)
            {
                StartQuick(stepped);
            }

            if (stepped.Phase == Room.RoomPhase.Starting && Baked(stepped))
            {
                return true;
            }

            switch (stepped.Phase)
            {
                case Room.RoomPhase.Playing:
                    if (!Loaded(stepped))
                    {
                        break;
                    }

                    stepped.Step(_beat);
                    if (stepped.Phase == Room.RoomPhase.Finished)
                    {
                        Say("room " + stepped.Code + ": match over at tick " + Num(stepped.Host!.Tick()));
                        foreach (string line in ServerRules.StripEdges(stepped.Transcript!.Text()).Split('\n'))
                        {
                            Say("room " + stepped.Code + " | " + line);
                        }

                        Report(stepped, "match");
                    }

                    break;
                case Room.RoomPhase.Finished:
                    stepped.Step(_beat);
                    if (_beat - stepped.Since >= ServerRules.Beats(_rules.FinishedLinger))
                    {
                        stepped.Reopen(_beat);
                        WaitAgain(stepped);
                        if (stepped.Quick)
                        {
                            stepped.Choices = QuickChoices();
                        }

                        Say("room " + stepped.Code + ": waiting for its host again");
                        SendRosters(stepped);
                        MatchFinished?.Invoke(stepped.Code);
                    }

                    break;
            }

            return false;
        }

        /// <summary>Timeouts, backlogs, pings, idle rooms and the periodic log.</summary>
        private void KeepTime()
        {
            int linger = ServerRules.Beats(_rules.RefusalLinger);
            int silence = ServerRules.Beats(_rules.SilenceTimeout);
            int loading = ServerRules.Beats(_rules.LoadTimeout);
            foreach (int peer in _full.Keys())
            {
                if (_full.TryGetValue(peer, out int at) && _beat - at >= linger)
                {
                    _full.Remove(peer);
                    _wire.Close(peer);
                }
            }

            int pingBeats = ServerRules.Beats(_rules.PingInterval);
            bool pinging = _beat % pingBeats == 0;
            foreach (Connection connection in _connections.Values())
            {
                int waited = _beat - connection.Since;
                bool stalled = false;
                if (connection.Loading && connection.LoadEnds >= 0 && _beat >= connection.LoadEnds)
                {
                    connection.Loading = false;
                    connection.LoadEnds = -1;
                    stalled = Seated(connection);
                }

                // A silent player stalled goes as silent while loading.
                bool stillLoading = connection.Loading || stalled;

                if (connection.Stage == Stage.Leaving)
                {
                    if (waited >= linger)
                    {
                        _connections.Remove(connection.Peer);
                        _wire.Close(connection.Peer);
                    }
                }
                else if (connection.Stage == Stage.Hello)
                {
                    if (waited >= ServerRules.Beats(_rules.HelloTimeout))
                    {
                        TurnAway(connection, RoomCodec.Refusal.Timeout);
                    }
                }
                else if (connection.Stage == Stage.Lobby && waited >= ServerRules.Beats(_rules.LobbyTimeout))
                {
                    TurnAway(connection, RoomCodec.Refusal.Timeout);
                }
                else if (connection.Stage == Stage.Room && _beat - connection.Heard >= (stillLoading ? loading : silence))
                {
                    string why = stillLoading ? " loading its match" : "";
                    Say(Who(connection) + " went silent" + why);
                    TurnAway(connection, RoomCodec.Refusal.Timeout);
                }
                else if (connection.Stage == Stage.Room && stalled)
                {
                    // It held the match that long: let go, so it cannot hold the next one too.
                    Say(Who(connection) + " never loaded its match");
                    TurnAway(connection, RoomCodec.Refusal.Timeout);
                }
                else if (_wire.Backlog(connection.Peer) > _rules.OutboundBacklog)
                {
                    Say(Who(connection) + " stopped reading");
                    _connections.Remove(connection.Peer);
                    _wire.Close(connection.Peer);
                    LeaveRoom(connection);
                }
                else if (pinging && (connection.PingStamp == -1 || _beat - connection.PingBeat >= 2 * pingBeats))
                {
                    // One out twice the interval was lost, or its pong was: a new one replaces it.
                    Ping(connection);
                }
            }

            foreach (Room waiting in _rooms.Values())
            {
                int idle = _beat - waiting.Since;
                if (waiting.Phase == Room.RoomPhase.Waiting && !waiting.Quick && idle >= ServerRules.Beats(_rules.IdleRoomTimeout))
                {
                    CloseRoom(waiting, "idle");
                }
            }

            if (_beat % ServerRules.Beats(_rules.LogInterval) == 0)
            {
                foreach (Room running in _rooms.Values())
                {
                    if (running.Phase == Room.RoomPhase.Playing)
                    {
                        Report(running, "so far");
                    }
                }
            }
        }

        /// <summary>Whether a connection plays a seat of its room's match: in one, neither watching nor gone.</summary>
        private static bool Seated(Connection connection)
        {
            Room.Member? member = connection.Room?.MemberOf(connection.Peer);
            return member != null && !member.Watching && !member.Gone;
        }

        private void CloseRoom(Room closing, string why)
        {
            _rooms.Remove(closing.Code);
            if (closing.Making != null)
            {
                _orphans.Add(closing.Making);
                closing.Making = null;
            }

            if (closing.Phase == Room.RoomPhase.Finished)
            {
                MatchFinished?.Invoke(closing.Code);
            }

            foreach (Room.Member player in closing.Present())
            {
                if (_connections.TryGetValue(player.Peer, out Connection connection) && connection.Room == closing)
                {
                    connection.Room = null;
                    Enter(connection, Stage.Lobby);
                    Refuse(connection, RoomCodec.Refusal.RoomClosed);
                }
            }

            Say("room " + closing.Code + " closed: " + why);
        }

        /// <summary>
        /// A code no room has: CodeLength letters of CodeLetters from the codes' Draws, drawn
        /// until one is free — MaxRooms being a sliver of the codes there are — or "" when the
        /// Draws cannot draw, or CodeDraws codes were all taken.
        /// </summary>
        private string NewCode()
        {
            for (int draw = 0; draw < CodeDraws; draw++)
            {
                string code = "";
                for (int letter = 0; letter < RoomCodec.CodeLength; letter++)
                {
                    int drawn = _codes.Below(RoomCodec.CodeLetters.Length);
                    if (drawn < 0)
                    {
                        return "";
                    }

                    code += RoomCodec.CodeLetters[drawn];
                }

                if (!_rooms.ContainsKey(code))
                {
                    return code;
                }
            }

            return "";
        }

        private void Ping(Connection connection)
        {
            // The stamp travels as a u32: the count wraps with it, or no pong would match.
            Pings = (Pings + 1) & 0xFFFFFFFF;
            connection.PingStamp = Pings;
            connection.PingBeat = _beat;
            connection.PingUsec = _microseconds();
            _wire.Send(connection.Peer, _codec.EncodeStamp(WireCodec.Kind.Ping, Pings));
        }

        private void Pong(Connection connection, long stamp)
        {
            if (stamp != connection.PingStamp)
            {
                return;
            }

            connection.PingStamp = -1;
            if (connection.RttMs.Count >= RttSamples)
            {
                connection.RttMs.RemoveAt(0);
            }

            connection.RttMs.Add((_microseconds() - connection.PingUsec) / 1000.0);
        }

        /// <summary>
        /// Logs a room's match: its tick time, and each player's round trip and the snapshots
        /// sent them — payload bytes, before what a WebSocket frame adds to each.
        /// </summary>
        private void Report(Room reported, string about)
        {
            int ticks = reported.StepUsec.Count;
            if (ticks == 0)
            {
                return;
            }

            List<double> tickMs = new List<double>(ticks);
            foreach (long usec in reported.StepUsec)
            {
                tickMs.Add(usec / 1000.0);
            }

            string head = "room " + reported.Code + " " + about;
            Say(head + ": " + Num(ticks) + " ticks · tick ms " + Spread(tickMs));
            double seconds = Ticks.ToSeconds(ticks);
            foreach (Room.Member player in reported.Members)
            {
                reported.Wire.SentBytes.TryGetValue(player.Peer, out long sent);
                reported.Wire.SentPackets.TryGetValue(player.Peer, out int packets);
                string rtt = "none";
                if (_connections.TryGetValue(player.Peer, out Connection connection) && connection.RttMs.Count > 0)
                {
                    rtt = Spread(connection.RttMs);
                }

                Say(head + ": " + player.Name + " " + (player.Seat < 0 ? "watching" : "seat " + Num(player.Seat))
                    + (player.Gone ? " (gone, a bot's)" : "")
                    + " · rtt ms " + rtt
                    + " · " + Num(packets) + " snapshots of " + SimText.Fixed((double)sent / SimMath.Max(packets, 1), 0) + " B"
                    + " · " + SimText.Fixed(sent / seconds / 1000.0, 2) + " kB/s");
            }
        }

        /// <summary>"mean m · p50 a · p95 b · max c" of some values.</summary>
        private static string Spread(List<double> values)
        {
            List<double> sorted = new List<double>(values);
            sorted.Sort();
            double total = 0.0;
            foreach (double value in sorted)
            {
                total += value;
            }

            int count = sorted.Count;
            return "mean " + SimText.Fixed(total / count, 2)
                + " · p50 " + SimText.Fixed(sorted[(int)(count * 0.5)], 2)
                + " · p95 " + SimText.Fixed(sorted[SimMath.Min(count - 1, (int)(count * 0.95))], 2)
                + " · max " + SimText.Fixed(sorted[count - 1], 2);
        }

        private void Enter(Connection connection, Stage stage)
        {
            connection.Stage = stage;
            connection.Since = _beat;
            connection.Heard = _beat;
            connection.Loading = false;
            connection.LoadEnds = -1;
        }

        private void Refuse(Connection connection, RoomCodec.Refusal reason)
        {
            _wire.Send(connection.Peer, _codec.EncodeRefused(reason));
        }

        /// <summary>
        /// Refuses a connection for a reason and closes it once it has had RefusalLinger to read
        /// why: a socket closed at once can lose what was sent last.
        /// </summary>
        private void TurnAway(Connection connection, RoomCodec.Refusal reason)
        {
            Refuse(connection, reason);
            Say(Who(connection) + " turned away: " + RoomCodec.RefusalNames[(int)reason]);
            LeaveRoom(connection);
            Enter(connection, Stage.Leaving);
        }

        private void SendRosters(Room changed)
        {
            foreach (Room.Member player in changed.Present())
            {
                RoomRoster roster = changed.RosterFor(player.Peer);
                if (changed.StartsAt >= 0 && changed.Phase == Room.RoomPhase.Waiting)
                {
                    roster.StartsIn = SimMath.Max(changed.StartsAt - _beat, 0);
                }

                _wire.Send(player.Peer, _codec.EncodeRoster(roster));
            }
        }

        private static string Who(Connection connection)
        {
            if (connection.Name.Length == 0)
            {
                return "peer " + Num(connection.Peer);
            }

            return connection.Name + " (peer " + Num(connection.Peer) + ")";
        }

        private static string Num(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private void Say(string line)
        {
            Logged?.Invoke(line);
        }
    }
}
