using System;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A player's side of a server's rooms (SH12), engine-free, so the menu, a headless
    /// autoplayer and the tests drive the same one. It says HELLO with the display name as the
    /// connection opens; then, on the caller's word, it creates a room, joins one by its code,
    /// asks for a quick game with whoever else is asking, chooses the room's match as its host
    /// (Choose), starts it, watches its matches rather than plays them, or leaves. What the
    /// server says comes back as events and in State and Roster, the room's choices with it.
    /// As a match begins, Began gives its config — made of the choices BEGIN carried, the
    /// room's, never this end's own, and held to BEGIN's match hash: a match this data makes
    /// otherwise, or cannot make, is refused DATA — and this client's seat, Played the choices
    /// it is drawn by (its time of day), and Play() the RemoteMatch a scene steps, the server's
    /// snapshots routed to it from here. Poll() reads the wire: call it every frame, a match on
    /// or not.
    ///
    /// A match the physics sinks begins only once this end has baked her sinking itself, as
    /// the offline game does, and found its timeline's digest the one BEGIN carried — where
    /// its MatchWork runs work: on the caller's poll (the tests', a tool's) or on a thread of
    /// its own (the game's), Poll only looking in. No timeline travels (the Rust port's ADR
    /// 0118, amended: the reference's stream of a liner's timeline could not be whole by the
    /// countdown's end, its pages past the socket's limits). A bake of another digest, or one
    /// that fails, is refused — TIMELINE — and the connection let go.
    ///
    /// A packet of another protocol version or another match's data is the server's refusal
    /// of this client, and closes it with VERSION or DATA; so is any refusal before the
    /// server's WELCOME.
    /// </summary>
    public sealed class RoomClient
    {
        /// <summary>The server took the HELLO: rooms may be created and joined.</summary>
        public event Action? Welcomed;

        /// <summary>
        /// The server refused what was asked — a RoomCodec.Refusal — and the client stays where
        /// it was; one that ends the connection comes as Closed instead.
        /// </summary>
        public event Action<int>? Refused;

        /// <summary>The room changed, or was left or closed: Roster is null then.</summary>
        public event Action<RoomRoster?>? RosterChanged;

        /// <summary>The room's match began: its config, and this client's seat — -1 when it only watches.</summary>
        public event Action<MatchConfig, int>? Began;

        /// <summary>The connection is over: a RoomCodec.Refusal, or -1 when it was lost or never made.</summary>
        public event Action<int>? Closed;

        public enum ClientState
        {
            Connecting,
            Lobby,
            Room,
            Playing,
            Closed,
        }

        public ClientState State = ClientState.Connecting;

        /// <summary>The room this client is in, as last sent; null in none.</summary>
        public RoomRoster? Roster;

        /// <summary>Why the connection is over, as Closed said.</summary>
        public int CloseReason = -1;

        private readonly Transport _wire;
        private readonly RoomCodec _codec;
        private readonly MatchRules _matchRules;
        private readonly NetRules _net;
        private readonly string _name;
        private readonly MatchWork _work;
        private int _server = -1;

        /// <summary>The match begun, until Play() takes it.</summary>
        private MatchConfig? _config;
        private int _seat = -1;

        /// <summary>The playing match's share of the wire; null while none is played.</summary>
        private SharedTransport? _share;

        /// <summary>The digest BEGIN gave the match's timeline, "" for none.</summary>
        private string _digest = "";

        /// <summary>The choices every match here is made over: each ship and scenario read once.</summary>
        private readonly MatchChoices _over = new MatchChoices();

        /// <summary>The choices of the match last begun, as BEGIN carried them: its time of day among them.</summary>
        public RoomChoices Played { get; private set; } = new RoomChoices();

        /// <summary>The match BEGIN announced, its sinking baking; null when none is.</summary>
        private Making<MatchConfig>? _making;

        /// <summary>
        /// Whether this client left its room and has asked for no other since: what the room
        /// sent before the server read the leave is no longer this client's.
        /// </summary>
        private bool _left;

        /// <summary>The code of the room joined, until its first roster comes; "" when none is awaited.</summary>
        private string _joiningCode = "";

        /// <summary>
        /// A client over a wire of a match rules' matches, played to the net rules — the data
        /// the server must have too — known by a display name, its matches' sinkings baked where
        /// work says: in its poll when none is given.
        /// </summary>
        public RoomClient(Transport wire, MatchRules matchRules, NetRules netRules, string displayName, MatchWork? work = null)
        {
            _wire = wire;
            _work = work ?? new MatchWork();
            _matchRules = matchRules;
            _net = netRules;
            _name = displayName;
            _codec = new RoomCodec(RoomServer.DataHash(matchRules, netRules));
        }

        /// <summary>Whether the match BEGIN announced is having her sinking baked here: the room says it is coming.</summary>
        public bool Baking => _making != null;

        public void CreateRoom()
        {
            _left = false;
            _joiningCode = "";
            Send(_codec.EncodeBare(WireCodec.Kind.Create));
        }

        /// <summary>Asks for a quick game: a room with every other player asking for one, whose match starts on its own.</summary>
        public void QuickGame()
        {
            _left = false;
            _joiningCode = "";
            Send(_codec.EncodeBare(WireCodec.Kind.Quick));
        }

        /// <summary>Joins the room a code names, however it is cased.</summary>
        public void JoinRoom(string code)
        {
            _left = false;
            _joiningCode = RoomCodec.NormalizeCode(code);
            Send(_codec.EncodeJoin(code));
        }

        /// <summary>Starts the room's match: the host's alone to do.</summary>
        public void StartMatch()
        {
            Send(_codec.EncodeBare(WireCodec.Kind.Start));
        }

        /// <summary>
        /// Asks for the room's match to be the one choices make, drawn at a time of day (a code
        /// of RoomChoices.Times): the host's alone, in a room of its own that waits. The seed,
        /// watching and the hit are no room's to choose.
        /// </summary>
        public void Choose(MatchChoices choices, string timeOfDay)
        {
            Send(_codec.EncodeChoices(RoomChoices.Of(choices, timeOfDay)));
        }

        /// <summary>Watches the room's matches without a seat when on, else plays them: while the room waits.</summary>
        public void Watch(bool on)
        {
            Send(_codec.EncodeWatch(on));
        }

        public void LeaveRoom()
        {
            if (State != ClientState.Room && State != ClientState.Playing)
            {
                return;
            }

            Send(_codec.EncodeBare(WireCodec.Kind.Leave));
            _left = true;
            _joiningCode = "";
            _share = null;
            _making = null;
            State = ClientState.Lobby;
            Roster = null;
            RosterChanged?.Invoke(Roster);
        }

        /// <summary>Ends the connection.</summary>
        public void HangUp()
        {
            if (_server >= 0)
            {
                _wire.Close(_server);
            }

            Close(-1);
        }

        /// <summary>
        /// The match Began announced, played with a source's frames for this client's seat — or
        /// only watched, with no seat and no source: the RemoteMatch to step.
        /// </summary>
        public RemoteMatch Play(InputSource? source)
        {
            _share = new SharedTransport(_wire);
            return new RemoteMatch(new MatchClient(_config!, _net, _share, _server, _seat, source, null, _codec.Wire));
        }

        /// <summary>
        /// Reads what has come: the connection opening or closing, the server's answers, its
        /// pings — answered at once — and the playing match's snapshots, handed on to it; and
        /// looks in on a sinking baking apart.
        /// </summary>
        public void Poll()
        {
            ReadWire();
            if (_making != null && _making.IsDone())
            {
                Baked();
            }
        }

        private void ReadWire()
        {
            if (State == ClientState.Closed)
            {
                return;
            }

            foreach (int peer in _wire.Opened())
            {
                if (_server < 0)
                {
                    _server = peer;
                    Send(_codec.EncodeHello(_name));
                }
            }

            foreach (int peer in _wire.Closed())
            {
                if (peer == _server || _server < 0)
                {
                    Close(-1);
                    return;
                }
            }

            foreach (Transport.Packet packet in _wire.Receive())
            {
                if (packet.Peer != _server)
                {
                    continue;
                }

                switch (_codec.Wire.MismatchOf(packet.Bytes))
                {
                    case WireCodec.Mismatch.Version:
                        OnRefused((int)RoomCodec.Refusal.Version);
                        break;
                    case WireCodec.Mismatch.Data:
                        OnRefused((int)RoomCodec.Refusal.Data);
                        break;
                    case WireCodec.Mismatch.None:
                        Read(packet);
                        break;
                }

                if (State == ClientState.Closed)
                {
                    return;
                }
            }
        }

        private void Read(Transport.Packet packet)
        {
            RoomCodec.Message? message = _codec.Decode(packet.Bytes);
            if (message == null)
            {
                return;
            }

            switch (message.Kind)
            {
                case WireCodec.Kind.Welcome:
                    State = ClientState.Lobby;
                    Welcomed?.Invoke();
                    break;
                case WireCodec.Kind.Refused:
                    OnRefused((int)message.Value);
                    break;
                case WireCodec.Kind.Roster:
                    if (_left || (_joiningCode.Length != 0 && message.Roster!.Code != _joiningCode))
                    {
                        return;
                    }

                    _joiningCode = "";
                    Roster = message.Roster;
                    if (!Roster!.Playing)
                    {
                        _share = null;
                        State = ClientState.Room;
                    }
                    else if (State != ClientState.Playing)
                    {
                        State = ClientState.Room;
                    }

                    RosterChanged?.Invoke(Roster);
                    break;
                case WireCodec.Kind.Begin:
                    if (Roster != null && !_left && _joiningCode.Length == 0)
                    {
                        Begin(message);
                    }

                    break;
                case WireCodec.Kind.Snapshot:
                    _share?.Deliver(packet);
                    break;
                case WireCodec.Kind.Ping:
                    Send(_codec.EncodeStamp(WireCodec.Kind.Pong, message.Value));
                    break;
            }
        }

        private void OnRefused(int reason)
        {
            if (RoomCodec.EndsConnection(reason) || State == ClientState.Connecting)
            {
                _wire.Close(_server);
                Close(reason);
                return;
            }

            // A join refused is a join no longer awaited.
            _joiningCode = "";
            if (reason == (int)RoomCodec.Refusal.RoomClosed)
            {
                _share = null;
                _making = null;
                State = ClientState.Lobby;
                Roster = null;
                RosterChanged?.Invoke(Roster);
            }

            Refused?.Invoke(reason);
        }

        /// <summary>
        /// Takes up the match BEGIN announces, when it is the one this client's data makes of its
        /// choices — to the match hash BEGIN carried —, and bakes her sinking; one it cannot make,
        /// or makes otherwise, is refused — DATA — and the connection let go, so the server waits
        /// on no load that will never come.
        /// </summary>
        private void Begin(RoomCodec.Message message)
        {
            RoomChoices choices = message.Choices!;
            long matchSeed = message.Value;
            MatchConfig? config = choices.Config(_matchRules, _over, matchSeed, out _);
            if (config == null || message.Hash.Length != 2 * WireCodec.HashBytes
                || !WireCodec.MatchHash(config, _net).StartsWith(message.Hash, StringComparison.Ordinal))
            {
                OnRefused((int)RoomCodec.Refusal.Data);
                return;
            }

            _seat = message.Seat;
            State = ClientState.Playing;
            _digest = message.Text;
            Played = choices;
            _config = null;

            // Made apart, on rules of its own, as a server's room is (MatchWork); no thread to be
            // had, baked here.
            string dataRoot = _matchRules.DataRoot;
            Func<bool, MatchConfig> bake = apart =>
                Baked(apart ? RoomServer.Apart(dataRoot, choices, matchSeed) : config);
            _making = _work.Begin("bake", bake) ?? new MatchWork().Begin("bake", bake);
            if (_making!.IsDone())
            {
                Baked();
            }
        }

        /// <summary>
        /// A config's sinking baked where this client's work bakes, and her schedule made of it.
        /// No seat is a bot here: the server plays its bots (D11). Counted so, the client's match
        /// has none of their shapes built ahead (ShapeWarmer) that nothing here claims.
        /// </summary>
        private MatchConfig Baked(MatchConfig config)
        {
            config.Humans = config.Seats;
            _work.Bake(config);
            config.Schedule();
            return config;
        }

        /// <summary>
        /// The match begun once her sinking is baked to the digest BEGIN carried; refused —
        /// TIMELINE — where it is another, or the bake failed.
        /// </summary>
        private void Baked()
        {
            MatchConfig? config = _making!.Wait();
            _making = null;
            SinkTimeline? timeline = config?.Schedule().Timeline();
            if (config == null || (timeline != null ? timeline.Digest() : "") != _digest)
            {
                OnRefused((int)RoomCodec.Refusal.Timeline);
                return;
            }

            _config = config;
            Began?.Invoke(_config, _seat);
        }

        private void Send(byte[] bytes)
        {
            if (_server >= 0 && State != ClientState.Closed)
            {
                _wire.Send(_server, bytes);
            }
        }

        private void Close(int reason)
        {
            if (State == ClientState.Closed)
            {
                return;
            }

            State = ClientState.Closed;
            CloseReason = reason;
            _share = null;
            _making = null;
            Closed?.Invoke(reason);
        }
    }
}
