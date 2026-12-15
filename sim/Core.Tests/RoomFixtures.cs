using System;
using System.Collections.Generic;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/room_fixtures.gd. A RoomServer and its clients in
    /// one process (SH12), over loopbacks that do not lie: RoomClients as a menu would drive
    /// them, and raw ends for packets made by hand. A beat is every client polling, the server
    /// stepping, and every client polling again — but for a client hushed, gone without a
    /// word. Match seeds and room codes come from generators of their own, each seeded.
    ///
    /// The Godot fixture is handed the script of the server end's kind; here it is handed
    /// what makes one.
    /// </summary>
    public sealed class RoomFixtures
    {
        /// <summary>What makes a server end of a kind, a LoopbackTransport or one of its own.</summary>
        public delegate LoopbackTransport EndMaker(int peer, NetClock clock, NetConditions conditions, SimRng stream);

        public const int ServerPeer = 1;
        public const long Seed = 1701;
        public const long LettersSeed = 1702;

        /// <summary>
        /// Seats in a flat-deck room's match: a few, so a room's players all have one and bots
        /// take the rest. Not the ship's fewest — that is one, a lone seat playing alone.
        /// </summary>
        public const int FlatSeats = 4;

        public readonly NetClock Clock = new NetClock();
        public readonly ServerRules Rules;
        public readonly MatchRules MatchRules;

        /// <summary>What the server draws match seeds from, and room codes' letters.</summary>
        public readonly SimRng Seeds = new SimRng();
        public readonly SimRng Letters = new SimRng();
        public readonly LoopbackTransport ServerEnd;
        public readonly RoomServer Server;

        /// <summary>The server's codec: what a raw end speaks.</summary>
        public readonly RoomCodec Codec;

        /// <summary>Every line the server logged.</summary>
        public readonly List<string> Said = new List<string>();

        private readonly List<RoomClient> _clients = new List<RoomClient>();
        private readonly Dictionary<RoomClient, LoopbackTransport> _ends = new Dictionary<RoomClient, LoopbackTransport>();
        private int _nextPeer = ServerPeer + 1;

        /// <summary>
        /// A server held to server rules — the shipped ones when null — serving a match rules'
        /// matches — the default match's when null — over a server end a maker makes, a plain
        /// LoopbackTransport when none, drawing room codes from codes and match seeds from
        /// match seeds — Letters and Seeds when null —, its matches made ready where work says:
        /// on the beat when null.
        /// </summary>
        public RoomFixtures(
            ServerRules? serverRules = null,
            MatchRules? served = null,
            EndMaker? serverEndKind = null,
            Draws? codes = null,
            Draws? matchSeeds = null,
            MatchWork? work = null)
        {
            Rules = serverRules ?? ServerRules.LoadDefault(TestData.Root);
            MatchRules = served ?? TestData.MatchRules();
            Seeds.Seed = Seed;
            Letters.Seed = LettersSeed;
            EndMaker kind = serverEndKind ?? ((peer, clock, conditions, stream) => new LoopbackTransport(peer, clock, conditions, stream));
            ServerEnd = kind(ServerPeer, Clock, new NetConditions(), SeedStreams.Derive(Seed, 0));
            Server = new RoomServer(
                ServerEnd,
                Rules,
                Net(),
                MatchRules,
                matchSeeds ?? new SeededDraws(Seeds),
                codes ?? new SeededDraws(Letters),
                null,
                work);
            Server.Logged += line => Said.Add(line);
            Codec = new RoomCodec(RoomServer.DataHash(MatchRules, Net()));
        }

        public static NetRules Net() => NetRules.LoadDefault(TestData.Root);

        /// <summary>
        /// The default match's rules on the flat deck: FlatSeats seats, no countdown, and a
        /// sinking — the flat deck's own scenario, afloat, when null.
        /// </summary>
        public static MatchRules FlatRules(SinkScenario? sinking = null)
        {
            MatchRules flat = TestData.MatchRules().Copy();
            flat.Seats = FlatSeats;
            flat.Countdown = 0.0;
            flat.Ship = TestData.Layout("flat_deck");
            flat.Sinking = sinking ?? TestData.FixtureScenario("flat");
            return flat;
        }

        /// <summary>A server's rules as shipped, but for what a change sets.</summary>
        public static ServerRules RulesWith(Action<ServerRules> change)
        {
            return ServerRulesTests.RulesWith(change);
        }

        /// <summary>A new end connected to the server, for packets made by hand.</summary>
        public LoopbackTransport RawEnd()
        {
            LoopbackTransport end = new LoopbackTransport(_nextPeer, Clock, new NetConditions(), SeedStreams.Derive(Seed, _nextPeer));
            _nextPeer += 1;
            LoopbackTransport.Link(ServerEnd, end);
            return end;
        }

        /// <summary>
        /// A client known by a display name connected to the server — of a data's matches played
        /// to net rules, the server's when null, its sinkings baked where work says, in its
        /// poll when null. It says hello on the next beat.
        /// </summary>
        public RoomClient ConnectClient(string displayName, MatchRules? data = null, NetRules? net = null, MatchWork? work = null)
        {
            LoopbackTransport end = RawEnd();
            RoomClient client = new RoomClient(end, data ?? MatchRules, net ?? Net(), displayName, work);
            _clients.Add(client);
            _ends[client] = end;
            return client;
        }

        /// <summary>The end a client talks through.</summary>
        public LoopbackTransport EndOf(RoomClient client)
        {
            return _ends[client];
        }

        /// <summary>Parts a client from the server, as a process killed mid-match would be.</summary>
        public void Cut(RoomClient client)
        {
            LoopbackTransport.Unlink(ServerEnd, EndOf(client));
        }

        /// <summary>
        /// Has clients say they have loaded their match: an idle frame each, as a scene playing
        /// it sends, so the server steps it (RoomServer: a match steps once its players have).
        /// </summary>
        public void Load(params RoomClient[] players)
        {
            byte[] idle = Codec.Wire.EncodeInputs(new List<InputFrame> { new InputFrame(0, 0, new Vec2i(0, 0)) });
            foreach (RoomClient player in players)
            {
                EndOf(player).Send(ServerPeer, idle);
            }
        }

        /// <summary>
        /// Silences a client for good, its connection left open: a machine gone without closing
        /// its socket. It is polled no more, so it answers nothing.
        /// </summary>
        public void Hush(RoomClient client)
        {
            _clients.Remove(client);
        }

        /// <summary>So many beats.</summary>
        public void Beat(int count = 1)
        {
            for (int beat = 0; beat < count; beat++)
            {
                Clock.Advance(Ticks.SecondsPerTick);
                foreach (RoomClient client in new List<RoomClient>(_clients))
                {
                    client.Poll();
                }

                Server.Step();
                foreach (RoomClient client in new List<RoomClient>(_clients))
                {
                    client.Poll();
                }
            }
        }

        /// <summary>So many clients welcomed in one room, the first its creator and host.</summary>
        public List<RoomClient> RoomOf(int count)
        {
            List<RoomClient> players = new List<RoomClient>();
            for (int index = 0; index < count; index++)
            {
                players.Add(ConnectClient("Player " + index));
            }

            Beat();
            players[0].CreateRoom();
            Beat();
            for (int index = 1; index < count; index++)
            {
                players[index].JoinRoom(players[0].Roster!.Code);
            }

            Beat();
            return players;
        }

        /// <summary>The reasons a client is refused for from now on, as they come.</summary>
        public static List<int> Refusals(RoomClient client)
        {
            List<int> reasons = new List<int>();
            client.Refused += reason => reasons.Add(reason);
            return reasons;
        }

        /// <summary>The server's room a client is in.</summary>
        public Room Room(RoomClient client)
        {
            return Server.RoomOf(client.Roster!.Code)!;
        }

        /// <summary>Whether the server logged a line holding a text.</summary>
        public bool Logged(string text)
        {
            foreach (string line in Said)
            {
                if (line.Contains(text))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The reason of the REFUSED an end has been sent, or -1 when none came.</summary>
        public long Refusal(LoopbackTransport end)
        {
            long reason = -1;
            foreach (Transport.Packet packet in end.Receive())
            {
                RoomCodec.Message? message = Codec.Decode(packet.Bytes);
                if (message != null && message.Kind == WireCodec.Kind.Refused)
                {
                    reason = message.Value;
                }
            }

            return reason;
        }

        /// <summary>A HELLO from an end, said and answered.</summary>
        public void Hello(LoopbackTransport end, string displayName = "Raw")
        {
            end.Send(ServerPeer, Codec.EncodeHello(displayName));
            Beat();
            end.Receive();
        }
    }
}
