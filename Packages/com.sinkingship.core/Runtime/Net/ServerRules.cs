using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// What a server lets its clients do (SH12, R9), every one of whom may be hostile: how
    /// many may connect and how many rooms they may hold, how big and how frequent their
    /// packets may be, how long they may say nothing, and how much the server holds for one
    /// that has stopped reading. Times are authored in seconds and counted in the server's
    /// beats, a tick each (Ticks). The numbers live in Data/net/server.json.
    /// </summary>
    public sealed class ServerRules
    {
        public const string RulesPath = "net/server.json";

        /// <summary>The makings at once of rules that do not say (the reference's: its server bakes on the beat).</summary>
        public const int DefaultMaxBakes = 2;

        /// <summary>The characters a display name may hold besides letters and digits.</summary>
        public const string NamePunctuation = " -_.'";

        /// <summary>
        /// The port a server listens on and the address it binds, unless told otherwise; the
        /// loopback address keeps a dev server off the network.
        /// </summary>
        public int Port;
        public string BindAddress = "";

        /// <summary>
        /// The server a native build's Online screen offers when the player has saved none,
        /// or "" for this machine's own on Port.
        /// </summary>
        public string DefaultServerUrl = "";

        /// <summary>
        /// Frames a second a headless server or client runs at: its socket is looked at once
        /// a frame, and the match stepped at 30 Hz among them.
        /// </summary>
        public int HeadlessFps;
        public int MaxConnections;
        public int MaxRooms;

        /// <summary>
        /// Members a room holds — players and watchers alike — at most the match's seats:
        /// bots take the seats nobody plays.
        /// </summary>
        public int PlayersPerRoom;
        public int NameLength;

        /// <summary>
        /// CREATEs and JOINs one connection may send at once before it is turned away, and
        /// how long it waits for one more: what bounds the codes it may guess.
        /// </summary>
        public int RoomAttempts;
        public double AttemptRefill;

        /// <summary>
        /// STARTs the whole server takes in any one second of beats, and how long one
        /// connection waits between two: building a match stalls every room. A START past
        /// either is refused BUSY before anything is built.
        /// </summary>
        public int StartsPerSecond;
        public double StartCooldown;

        /// <summary>The largest packet a client may send; a larger one ends its connection.</summary>
        public int PacketBytes;

        /// <summary>Packets a client may send in any one second of beats.</summary>
        public int PacketsPerSecond;

        /// <summary>
        /// Bytes the server holds for one client that has not yet left: past it, the client
        /// has stopped reading and is dropped.
        /// </summary>
        public int OutboundBacklog;

        /// <summary>How long a socket may take over its WebSocket handshake, then over its HELLO.</summary>
        public double HandshakeTimeout;
        public double HelloTimeout;

        /// <summary>How long a client may stay in no room, and a room wait for its match.</summary>
        public double LobbyTimeout;
        public double IdleRoomTimeout;

        /// <summary>
        /// How long a player in a room may send neither an input nor a pong past which the
        /// client is gone however its socket looks, and its seat is a bot's — LoadTimeout
        /// instead while its match loads. At least two PingIntervals and a second.
        /// </summary>
        public double SilenceTimeout;

        /// <summary>
        /// How long a player may say nothing from its match's start until its first input:
        /// its client builds the match scene in one frame, answering nothing meanwhile —
        /// seconds on a slow machine, longer than SilenceTimeout on a loaded one. At least
        /// SilenceTimeout.
        /// </summary>
        public double LoadTimeout;

        /// <summary>
        /// How long a quick game waits for more players once its first is aboard (QUICK):
        /// then it starts with whoever is in it, bots on the seats nobody holds — at once when
        /// it fills first. Its room waits as long again after each match.
        /// </summary>
        public double QuickWait = 15.0;

        /// <summary>
        /// How long a finished match keeps sending its last snapshot before its room goes
        /// back to waiting.
        /// </summary>
        public double FinishedLinger;

        /// <summary>How long a refused client has to read why before its connection is closed.</summary>
        public double RefusalLinger;
        public double PingInterval;

        /// <summary>How often the server logs each room's tick time, round trips and bandwidth.</summary>
        public double LogInterval;

        /// <summary>
        /// How many rooms' matches may be made ready at once apart from the beat — her sinking
        /// baked, her sim made (RoomServer, MatchWork) —, those of rooms closed mid-bake among
        /// them: a START past it is refused BUSY. Each holds a thread and her states while it
        /// runs. The reference's server bakes on the beat and streams her timeline; none is
        /// streamed here, each player baking her sinking itself.
        /// </summary>
        public int MaxBakes = DefaultMaxBakes;

        /// <summary>
        /// Whether a room's match sinks on the match data's fast_clock until its host chooses,
        /// and every quick game's: or on her paced clock, as a player's local match does unless
        /// they tick Fast sinking (RoomChoices.Standard).
        /// </summary>
        public bool Fast = false;

        /// <summary>
        /// Whether bonuses come aboard a room's match until its host chooses, and every quick
        /// game's (#307), as the match data's bonus rules bring them, or none at all.
        /// </summary>
        public bool Bonuses = true;

        /// <summary>
        /// The ships quick games play, one after another, each a fleet's ship by name that takes
        /// players_per_room (RoomServer.Problems); none, the match data's.
        /// </summary>
        public List<string> QuickShips = new List<string>();

        /// <summary>The time of day a room is drawn in until its host chooses, and every quick game (RoomChoices.Times).</summary>
        public string TimeOfDay = RoomChoices.Times[0];

        /// <summary>
        /// The ships whose matches weigh on a server the most (the titanic: her bake, her sim,
        /// her snapshots), by name: at most MaxHeavyRooms of them start or play at once, a START
        /// past it refused BUSY. No quick ship may be one.
        /// </summary>
        public List<string> HeavyShips = new List<string>();
        public int MaxHeavyRooms;

        /// <summary>The server rules of the Data folder at a path.</summary>
        public static ServerRules LoadDefault(string dataRoot)
        {
            string file = Path.Combine(dataRoot, RulesPath);
            return NetLoaders.ReadServerRules(Json.Parse(File.ReadAllText(file)), RulesPath);
        }

        /// <summary>A copy of the rules, for a test to change without changing the loaded ones.</summary>
        public ServerRules Copy()
        {
            ServerRules copy = (ServerRules)MemberwiseClone();
            copy.QuickShips = new List<string>(QuickShips);
            copy.HeavyShips = new List<string>(HeavyShips);
            return copy;
        }

        /// <summary>
        /// A typed name as a display name — trimmed as Godot's strip_edges trims, every
        /// character up to the space off either end — or "" when it cannot be one: empty,
        /// longer than NameLength, or holding anything but ASCII letters, digits and
        /// NamePunctuation.
        /// </summary>
        public string CleanName(string typed)
        {
            string cleaned = StripEdges(typed);
            if (cleaned.Length == 0 || cleaned.Length > NameLength)
            {
                return "";
            }

            foreach (char letter in cleaned)
            {
                int code = letter;
                bool alphanumeric = (code >= 0x30 && code <= 0x39)
                    || (code >= 0x41 && code <= 0x5A)
                    || (code >= 0x61 && code <= 0x7A);
                if (!alphanumeric && NamePunctuation.IndexOf(letter) < 0)
                {
                    return "";
                }
            }

            return cleaned;
        }

        /// <summary>A text with every character up to the space taken off both ends, as Godot's strip_edges takes them.</summary>
        public static string StripEdges(string text)
        {
            int start = 0;
            int end = text.Length;
            while (start < end && text[start] <= ' ')
            {
                start++;
            }

            while (end > start && text[end - 1] <= ' ')
            {
                end--;
            }

            return text.Substring(start, end - start);
        }

        /// <summary>Seconds in server beats.</summary>
        public static int Beats(double seconds)
        {
            return Ticks.FromSeconds(seconds);
        }

        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Port < 1 || Port > 0xFFFF)
            {
                found.Add("server: port must be within 1…65535");
            }

            KeyValuePair<string, int>[] counts =
            {
                new KeyValuePair<string, int>("headless_fps", HeadlessFps),
                new KeyValuePair<string, int>("max_connections", MaxConnections),
                new KeyValuePair<string, int>("max_rooms", MaxRooms),
                new KeyValuePair<string, int>("players_per_room", PlayersPerRoom),
                new KeyValuePair<string, int>("name_length", NameLength),
                new KeyValuePair<string, int>("room_attempts", RoomAttempts),
                new KeyValuePair<string, int>("starts_per_second", StartsPerSecond),
                new KeyValuePair<string, int>("packet_bytes", PacketBytes),
                new KeyValuePair<string, int>("packets_per_second", PacketsPerSecond),
                new KeyValuePair<string, int>("outbound_backlog", OutboundBacklog),
                new KeyValuePair<string, int>("max_bakes", MaxBakes),
            };
            foreach (KeyValuePair<string, int> field in counts)
            {
                if (field.Value < 1)
                {
                    found.Add("server: " + field.Key + " must be at least 1");
                }
            }

            KeyValuePair<string, double>[] times =
            {
                new KeyValuePair<string, double>("handshake_timeout", HandshakeTimeout),
                new KeyValuePair<string, double>("hello_timeout", HelloTimeout),
                new KeyValuePair<string, double>("lobby_timeout", LobbyTimeout),
                new KeyValuePair<string, double>("idle_room_timeout", IdleRoomTimeout),
                new KeyValuePair<string, double>("silence_timeout", SilenceTimeout),
                new KeyValuePair<string, double>("load_timeout", LoadTimeout),
                new KeyValuePair<string, double>("attempt_refill", AttemptRefill),
                new KeyValuePair<string, double>("start_cooldown", StartCooldown),
                new KeyValuePair<string, double>("finished_linger", FinishedLinger),
                new KeyValuePair<string, double>("quick_wait", QuickWait),
                new KeyValuePair<string, double>("refusal_linger", RefusalLinger),
                new KeyValuePair<string, double>("ping_interval", PingInterval),
                new KeyValuePair<string, double>("log_interval", LogInterval),
            };
            foreach (KeyValuePair<string, double> field in times)
            {
                if (Beats(field.Value) < 1)
                {
                    found.Add("server: " + field.Key + " must be at least a tick");
                }
            }

            // A player in a waiting room is heard from only through the pongs it answers, at
            // most a ping_interval apart plus the round trip.
            if (SilenceTimeout < 2.0 * PingInterval + 1.0)
            {
                found.Add("server: silence_timeout must be at least 2 × ping_interval + 1 s");
            }

            if (LoadTimeout < SilenceTimeout)
            {
                found.Add("server: load_timeout must be at least silence_timeout");
            }

            // A name travels behind one length byte, and a roster lists its players in one.
            if (NameLength > 0xFF)
            {
                found.Add("server: name_length must be at most 255");
            }

            if (PlayersPerRoom > 0xFE)
            {
                found.Add("server: players_per_room must be at most 254");
            }

            if (!QuickShips.TrueForAll(RoomChoices.IsName))
            {
                found.Add("server: quick_ships must name ships, each a plain name");
            }

            if (!HeavyShips.TrueForAll(RoomChoices.IsName))
            {
                found.Add("server: heavy_ships must name ships, each a plain name");
            }

            if (HeavyShips.Count != 0 && MaxHeavyRooms < 1)
            {
                found.Add("server: max_heavy_rooms must be at least 1");
            }

            if (QuickShips.Exists(HeavyShips.Contains))
            {
                found.Add("server: no quick_ships may be heavy_ships");
            }

            if (System.Array.IndexOf(RoomChoices.Times, TimeOfDay) < 0)
            {
                found.Add("server: time_of_day must be one of " + string.Join(", ", RoomChoices.Times));
            }

            return found;
        }
    }
}
