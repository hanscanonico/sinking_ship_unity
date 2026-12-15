using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_untrusted_peers.gd. Every byte a client sends
    /// is hostile input (SH12, R9). Garbage, a packet cut short, one too big, one of a kind only
    /// the server sends, a flood, a bad name, a guessed code too many, a silence, a client that
    /// stops reading: each is refused without an exception, and the connection closed. Rooms
    /// and connections are capped — a client past the cap told so — the matches built are
    /// budgeted, and a client's input reaches its own seat and no other. The client reads its
    /// server as warily.
    /// </summary>
    [Category("Matches")]
    public class UntrustedPeersTests
    {
        /// <summary>A server end whose clients in Stalled have stopped reading: their bytes pile up unsent.</summary>
        private sealed class StalledEnd : LoopbackTransport
        {
            public readonly HashSet<int> Stalled = new HashSet<int>();

            public StalledEnd(int peerId, NetClock clock, NetConditions conditions, SimRng stream)
                : base(peerId, clock, conditions, stream)
            {
            }

            public override int Backlog(int toPeer)
            {
                return Stalled.Contains(toPeer) ? 1 << 30 : 0;
            }
        }

        /// <summary>A walk to starboard on a tick, claiming to be a seat's.</summary>
        private static InputFrame Walk(int seat, int tick)
        {
            return new InputFrame(seat, tick, new Vec2i(0, InputFrame.AxisMax));
        }

        /// <summary>Sends bytes as a fresh end's first words — after a HELLO, when hello — and returns the end once the server has had them.</summary>
        private static LoopbackTransport SendRaw(RoomFixtures fixture, byte[] bytes, bool hello = true)
        {
            LoopbackTransport end = fixture.RawEnd();
            if (hello)
            {
                fixture.Hello(end);
            }

            end.Send(RoomFixtures.ServerPeer, bytes);
            fixture.Beat();
            return end;
        }

        /// <summary>Asserts the server refused an end for a reason and then let it go.</summary>
        private static void AssertTurnedAway(RoomFixtures fixture, LoopbackTransport end, RoomCodec.Refusal reason)
        {
            Assert.That(fixture.Refusal(end), Is.EqualTo((long)reason), "refused for " + RoomCodec.RefusalNames[(int)reason]);
            fixture.Beat(ServerRules.Beats(fixture.Rules.RefusalLinger));
            Assert.That(end.Closed(), Is.EqualTo(new List<int> { RoomFixtures.ServerPeer }), "and let go");
        }

        private static RoomCodec DefaultCodec()
        {
            return new RoomCodec(RoomServer.DataHash(TestData.MatchRules(), RoomFixtures.Net()));
        }

        /// <summary>A steamer's match of so many seats, as a room's choices say it.</summary>
        private static RoomChoices Seated(int seats)
        {
            return new RoomChoices { Ship = "steamer", BotTier = "normal", Seats = seats };
        }

        private static RoomRoster OnePlayer()
        {
            RoomRoster roster = new RoomRoster();
            roster.Code = "ABCD";
            roster.You = 0;
            roster.Players.Add(new RoomRoster.Player("Ada", true, false));
            return roster;
        }

        private static byte[] Resized(byte[] bytes, int size)
        {
            byte[] resized = new byte[size];
            Array.Copy(bytes, resized, Math.Min(size, bytes.Length));
            return resized;
        }

        [Test]
        public void GarbageBeforeAHelloIsTurnedAway()
        {
            RoomFixtures fixture = new RoomFixtures();
            SimRng noise = new SimRng();
            noise.Seed = 7;
            byte[] random = new byte[40];
            for (int index = 0; index < random.Length; index++)
            {
                random[index] = (byte)noise.RandiRange(0, 255);
            }

            random[0] = 0xFF;
            byte[] otherData = (byte[])random.Clone();
            otherData[0] = WireCodec.ProtocolVersion;
            byte[] join = fixture.Codec.EncodeJoin("ABCD");
            byte[] input = fixture.Codec.Wire.EncodeInputs(new List<InputFrame> { Walk(0, 0) });
            (byte[], RoomCodec.Refusal)[] cases =
            {
                (new byte[0], RoomCodec.Refusal.Malformed),
                (new byte[] { WireCodec.ProtocolVersion }, RoomCodec.Refusal.Malformed),
                (random, RoomCodec.Refusal.Version),
                (otherData, RoomCodec.Refusal.Data),
                (join, RoomCodec.Refusal.Malformed),
                (input, RoomCodec.Refusal.Malformed),
            };
            foreach ((byte[] bytes, RoomCodec.Refusal reason) in cases)
            {
                AssertTurnedAway(fixture, SendRaw(fixture, bytes, false), reason);
            }

            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(0));
        }

        [Test]
        public void ShortUnknownAndServerOnlyPacketsAreTurnedAway()
        {
            RoomFixtures fixture = new RoomFixtures();
            byte[] join = fixture.Codec.EncodeJoin("ABCD");
            byte[] cutShort = Resized(join, join.Length - 2);
            byte[] create = fixture.Codec.EncodeBare(WireCodec.Kind.Create);
            byte[] tooLong = Resized(create, create.Length + 1);
            byte[] noKind = (byte[])create.Clone();
            noKind[1 + WireCodec.HashBytes] = WireCodec.KindCount;
            byte[] notAscii = fixture.Codec.EncodeJoin("ABCD");
            notAscii[notAscii.Length - 1] = 0xC3;
            byte[][] packets =
            {
                cutShort,
                tooLong,
                noKind,
                notAscii,
                fixture.Codec.EncodeBare(WireCodec.Kind.Welcome),
                fixture.Codec.EncodeBegin(1, 0, Seated(8), ""),
                fixture.Codec.EncodeHello("Twice"),
            };
            foreach (byte[] bytes in packets)
            {
                AssertTurnedAway(fixture, SendRaw(fixture, bytes), RoomCodec.Refusal.Malformed);
            }
        }

        [Test]
        public void AnOversizedPacketIsTurnedAway()
        {
            RoomFixtures fixture = new RoomFixtures();
            byte[] big = Resized(fixture.Codec.EncodeJoin("ABCD"), fixture.Rules.PacketBytes + 1);
            AssertTurnedAway(fixture, SendRaw(fixture, big), RoomCodec.Refusal.Malformed);
        }

        /// <summary>
        /// Seeded noise behind a header of this protocol and match, of every kind: each is a
        /// message or nothing, and nothing throws.
        /// </summary>
        [Test]
        public void RandomPacketsNeverBreakTheCodecs()
        {
            RoomCodec codec = DefaultCodec();
            SimRng noise = new SimRng();
            noise.Seed = 1701;
            int read = 0;
            for (int index = 0; index < 3000; index++)
            {
                List<byte> bytes = new List<byte>(codec.EncodeBare((WireCodec.Kind)noise.RandiRange(0, WireCodec.KindCount - 1)));
                int extra = noise.RandiRange(0, 40);
                for (int added = 0; added < extra; added++)
                {
                    bytes.Add((byte)noise.RandiRange(0, 255));
                }

                byte[] packet = bytes.ToArray();
                if (codec.Decode(packet) != null)
                {
                    read += 1;
                }

                codec.Wire.DecodeInputs(packet, 0);
                codec.Wire.DecodeSnapshot(packet);
            }

            Assert.That(read, Is.GreaterThan(0), "some noise happens to read");
        }

        [Test]
        public void NamesAreBounded()
        {
            RoomFixtures fixture = new RoomFixtures();
            string longest = new string('N', fixture.Rules.NameLength);
            string[] refused = { "", "   ", longest + "N", "Zoë", "<b>", "Ada\n" };
            List<RoomClient> clients = new List<RoomClient>();
            List<string> typed = new List<string>(refused) { longest, "Mary-Jo O'Neil" };
            foreach (string name in typed)
            {
                clients.Add(fixture.ConnectClient(name));
            }

            fixture.Beat();
            for (int index = 0; index < refused.Length; index++)
            {
                Assert.That(clients[index].State, Is.EqualTo(RoomClient.ClientState.Closed), refused[index] + " is refused");
                Assert.That(
                    clients[index].CloseReason,
                    Is.AnyOf((int)RoomCodec.Refusal.Name, (int)RoomCodec.Refusal.Malformed));
            }

            Assert.That(clients[clients.Count - 2].State, Is.EqualTo(RoomClient.ClientState.Lobby), "the longest name is welcome");
            Assert.That(clients[clients.Count - 1].State, Is.EqualTo(RoomClient.ClientState.Lobby));
        }

        [Test]
        public void RoomAttemptsAreCapped()
        {
            RoomFixtures fixture = new RoomFixtures();
            RoomClient guesser = fixture.ConnectClient("Guesser");
            List<int> reasons = RoomFixtures.Refusals(guesser);
            fixture.Beat();
            for (int guess = 0; guess < fixture.Rules.RoomAttempts + 1; guess++)
            {
                guesser.JoinRoom("ZZZZ");
                fixture.Beat();
            }

            Assert.That(reasons.Count, Is.EqualTo(fixture.Rules.RoomAttempts), "every guess refused");
            Assert.That(reasons, Is.All.EqualTo((int)RoomCodec.Refusal.NoRoom));
            Assert.That(guesser.State, Is.EqualTo(RoomClient.ClientState.Closed), "one too many ends the connection");
            Assert.That(guesser.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Attempts));
        }

        /// <summary>
        /// Attempts come back one an attempt_refill, so a player going from room to room is not
        /// cut off; a burst past room_attempts still is.
        /// </summary>
        [Test]
        public void RoomAttemptsComeBackWithTime()
        {
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.AttemptRefill = 1.0));
            RoomClient guesser = fixture.ConnectClient("Guesser");
            List<int> reasons = RoomFixtures.Refusals(guesser);
            fixture.Beat();
            for (int guess = 0; guess < fixture.Rules.RoomAttempts; guess++)
            {
                guesser.JoinRoom("ZZZZ");
                fixture.Beat();
            }

            fixture.Beat(Ticks.Rate);
            guesser.JoinRoom("ZZZZ");
            fixture.Beat();
            Assert.That(guesser.State, Is.EqualTo(RoomClient.ClientState.Lobby), "one more, a refill later");
            Assert.That(reasons.Count, Is.EqualTo(fixture.Rules.RoomAttempts + 1));
            guesser.JoinRoom("ZZZZ");
            fixture.Beat();
            Assert.That(guesser.State, Is.EqualTo(RoomClient.ClientState.Closed), "but not two");
            Assert.That(guesser.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Attempts));
        }

        /// <summary>
        /// Building a match stalls every room: the server builds starts_per_second at most, one
        /// connection waits start_cooldown between two, and a START past either is refused BUSY
        /// before anything is built.
        /// </summary>
        [Test]
        public void MatchBuildsAreBudgeted()
        {
            RoomFixtures fixture = new RoomFixtures(
                RoomFixtures.RulesWith(rules =>
                {
                    rules.StartsPerSecond = 1;
                    rules.StartCooldown = 5.0;
                }),
                RoomFixtures.FlatRules());
            RoomClient first = fixture.RoomOf(1)[0];
            RoomClient second = fixture.RoomOf(1)[0];
            List<int> busy = RoomFixtures.Refusals(second);
            first.StartMatch();
            second.StartMatch();
            fixture.Beat();
            Assert.That(first.State, Is.EqualTo(RoomClient.ClientState.Playing));
            Assert.That(busy, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Busy }), "one build a second");
            Assert.That(fixture.Room(second).Phase, Is.EqualTo(Room.RoomPhase.Waiting), "nothing was built for it");
            Assert.That(fixture.Room(second).Host, Is.Null);
            fixture.Beat(Ticks.Rate);
            second.StartMatch();
            fixture.Beat();
            Assert.That(second.State, Is.EqualTo(RoomClient.ClientState.Playing), "a second later, one more");
            List<int> again = RoomFixtures.Refusals(first);
            first.LeaveRoom();
            first.CreateRoom();
            fixture.Beat(Ticks.Rate);
            first.StartMatch();
            fixture.Beat();
            Assert.That(again, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Busy }), "too soon after its last");
            Assert.That(first.State, Is.EqualTo(RoomClient.ClientState.Room));
            fixture.Beat(ServerRules.Beats(fixture.Rules.StartCooldown));
            first.StartMatch();
            fixture.Beat();
            Assert.That(first.State, Is.EqualTo(RoomClient.ClientState.Playing), "its cooldown over");
        }

        [Test]
        public void AFloodIsCutOff()
        {
            RoomFixtures fixture = new RoomFixtures();
            LoopbackTransport end = fixture.RawEnd();
            fixture.Hello(end);
            for (int packet = 0; packet < fixture.Rules.PacketsPerSecond + 1; packet++)
            {
                end.Send(RoomFixtures.ServerPeer, fixture.Codec.EncodeStamp(WireCodec.Kind.Pong, packet));
            }

            fixture.Beat();
            AssertTurnedAway(fixture, end, RoomCodec.Refusal.Flood);
        }

        [Test]
        public void ASilentConnectionTimesOut()
        {
            RoomFixtures fixture = new RoomFixtures();
            LoopbackTransport end = fixture.RawEnd();
            fixture.Beat(ServerRules.Beats(fixture.Rules.HelloTimeout) + 1);
            AssertTurnedAway(fixture, end, RoomCodec.Refusal.Timeout);
        }

        /// <summary>
        /// A client gone without closing its socket — a machine switched off, a cable pulled —
        /// sends neither inputs nor pongs: once its match was up, past silence_timeout its seat
        /// is a bot's and its connection is closed, however long load_timeout is. A player who
        /// only answers pings is still there.
        /// </summary>
        [Test]
        public void ASilentPlayerIsGivenUp()
        {
            RoomFixtures fixture = new RoomFixtures(
                RoomFixtures.RulesWith(rules =>
                {
                    rules.SilenceTimeout = 3.0;
                    rules.LoadTimeout = 9.0;
                }),
                RoomFixtures.FlatRules());
            List<RoomClient> players = fixture.RoomOf(2);
            players[0].StartMatch();
            fixture.Beat();
            Room room = fixture.Room(players[0]);
            players[1].Play(new InputSource()).Step();
            fixture.Beat();
            fixture.Hush(players[1]);
            fixture.Beat(ServerRules.Beats(fixture.Rules.SilenceTimeout));
            Assert.That(room.IsBot(1), Is.True, "its seat is a bot's");
            Assert.That(fixture.Logged("went silent"), Is.True);
            Assert.That(players[0].Roster!.Players.Count, Is.EqualTo(2));
            Assert.That(players[0].Roster!.Players[1].Bot, Is.True, "the others are told");
            Assert.That(players[0].State, Is.EqualTo(RoomClient.ClientState.Playing), "the one answering pings plays on");
            fixture.Beat(ServerRules.Beats(fixture.Rules.RefusalLinger));
            Assert.That(fixture.EndOf(players[1]).Closed(), Is.EqualTo(new List<int> { RoomFixtures.ServerPeer }));
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(1));
        }

        /// <summary>
        /// A client's match may take a while to load: its scene is built in one frame, seconds
        /// on a slow machine and longer than silence_timeout on a loaded one, answering nothing
        /// meanwhile. Until its first input its silence is held to load_timeout instead, counted
        /// from the match's start, not from the last pong before it.
        /// </summary>
        [Test]
        public void APlayerLoadingTheMatchIsNotGivenUp()
        {
            RoomFixtures fixture = new RoomFixtures(
                RoomFixtures.RulesWith(rules =>
                {
                    rules.SilenceTimeout = 3.0;
                    rules.LoadTimeout = 9.0;
                }),
                RoomFixtures.FlatRules());
            int loading = ServerRules.Beats(fixture.Rules.LoadTimeout);
            List<RoomClient> players = fixture.RoomOf(2);
            fixture.Hush(players[1]);
            fixture.Beat(ServerRules.Beats(fixture.Rules.SilenceTimeout) / 2);
            players[0].StartMatch();
            fixture.Beat();
            Room room = fixture.Room(players[0]);
            fixture.Beat(loading - 1);
            Assert.That(room.IsBot(1), Is.False, "a whole load_timeout from the start, past silence_timeout");
            Assert.That(room.IsBot(0), Is.False, "nor the one only answering pings while it loads");

            // Loaded now: one still loading at load_timeout is let go.
            fixture.Load(players[0]);
            fixture.Beat();
            Assert.That(room.IsBot(1), Is.True, "and no longer");
            Assert.That(fixture.Logged("went silent loading its match"), Is.True);
        }

        /// <summary>
        /// A ping's stamp travels as a u32: once the server's count passes 2^32 the stamps wrap,
        /// and a pong carrying one still answers its ping, so the server goes on pinging.
        /// </summary>
        [Test]
        public void PingStampsWrapWithTheWire()
        {
            RoomFixtures fixture = new RoomFixtures();
            fixture.Server.Pings = 0xFFFFFFFF;
            LoopbackTransport end = fixture.RawEnd();
            fixture.Hello(end);
            List<long> stamps = new List<long>();
            for (int ping = 0; ping < 2; ping++)
            {
                long stamp = -1;
                for (int beat = 0; beat < ServerRules.Beats(fixture.Rules.PingInterval) + 1; beat++)
                {
                    fixture.Beat();
                    stamp = PingStamp(fixture, end);
                    if (stamp >= 0)
                    {
                        break;
                    }
                }

                stamps.Add(stamp);
                end.Send(RoomFixtures.ServerPeer, fixture.Codec.EncodeStamp(WireCodec.Kind.Pong, stamp));
            }

            Assert.That(stamps, Is.EqualTo(new List<long> { 0, 1 }), "the count wraps, and the next ping comes");
        }

        /// <summary>
        /// A ping lost on the way — or its pong — is sent again once it has been out twice
        /// ping_interval: a player who answers every ping that reaches them is never silent.
        /// </summary>
        [Test]
        public void ALostPingIsSentAgain()
        {
            RoomFixtures fixture = new RoomFixtures();
            LoopbackTransport end = fixture.RawEnd();
            fixture.Hello(end);
            end.Send(RoomFixtures.ServerPeer, fixture.Codec.EncodeBare(WireCodec.Kind.Create));
            fixture.Beat();
            List<long> pings = new List<long>();
            for (int beat = 0; beat < 2 * ServerRules.Beats(fixture.Rules.SilenceTimeout); beat++)
            {
                fixture.Beat();
                long stamp = PingStamp(fixture, end);
                if (stamp < 0)
                {
                    continue;
                }

                pings.Add(stamp);
                if (pings.Count > 1)
                {
                    end.Send(RoomFixtures.ServerPeer, fixture.Codec.EncodeStamp(WireCodec.Kind.Pong, stamp));
                }
            }

            Assert.That(pings.Count, Is.GreaterThan(2), "pinged again after the first went unanswered");
            Assert.That(fixture.Logged("went silent"), Is.False);
            Assert.That(fixture.Server.RoomCount(), Is.EqualTo(1), "the player is still in their room");
        }

        /// <summary>The stamp of a PING an end has been sent, or -1 when none came.</summary>
        private static long PingStamp(RoomFixtures fixture, LoopbackTransport end)
        {
            long stamp = -1;
            foreach (Transport.Packet packet in end.Receive())
            {
                RoomCodec.Message? message = fixture.Codec.Decode(packet.Bytes);
                if (message != null && message.Kind == WireCodec.Kind.Ping)
                {
                    stamp = message.Value;
                }
            }

            return stamp;
        }

        [Test]
        public void AClientThatStopsReadingIsDropped()
        {
            RoomFixtures fixture = new RoomFixtures(
                null, null, (peer, clock, conditions, stream) => new StalledEnd(peer, clock, conditions, stream));
            List<RoomClient> players = fixture.RoomOf(2);
            int stalledPeer = fixture.EndOf(players[1]).Peer;
            ((StalledEnd)fixture.ServerEnd).Stalled.Add(stalledPeer);
            fixture.Beat();
            Assert.That(players[1].State, Is.EqualTo(RoomClient.ClientState.Closed), "its connection is closed");
            Assert.That(fixture.Logged("(peer " + stalledPeer + ") stopped reading"), Is.True);
            Assert.That(fixture.Room(players[0]).Members.Count, Is.EqualTo(1), "and it is out of the room");
            Assert.That(players[0].State, Is.EqualTo(RoomClient.ClientState.Room), "the others play on");
        }

        [Test]
        public void RoomsAndConnectionsAreCapped()
        {
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules =>
            {
                rules.MaxRooms = 1;
                rules.MaxConnections = 2;
            }));
            RoomClient first = fixture.ConnectClient("First");
            RoomClient second = fixture.ConnectClient("Second");
            List<int> reasons = RoomFixtures.Refusals(second);
            fixture.Beat();
            first.CreateRoom();
            second.CreateRoom();
            fixture.Beat();
            Assert.That(fixture.Server.RoomCount(), Is.EqualTo(1));
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.ServerFull }), "no room for a room");
            RoomClient third = fixture.ConnectClient("Third");
            fixture.Beat();
            Assert.That(third.State, Is.EqualTo(RoomClient.ClientState.Closed), "no room for a connection");
            Assert.That(third.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.ServerFull), "and told so");
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(2));
        }

        /// <summary>
        /// A peer past max_connections is told the server is full and let go once it has read
        /// it, nothing of it kept after; past as many again waiting to be, it is let go at once,
        /// untold.
        /// </summary>
        [Test]
        public void AFullServerSaysSo()
        {
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.MaxConnections = 1));
            fixture.Hello(fixture.RawEnd());
            LoopbackTransport told = fixture.RawEnd();
            LoopbackTransport untold = fixture.RawEnd();
            fixture.Beat();
            Assert.That(fixture.Refusal(told), Is.EqualTo((long)RoomCodec.Refusal.ServerFull));
            Assert.That(told.Closed(), Is.Empty, "given time to read it");
            Assert.That(fixture.Refusal(untold), Is.EqualTo(-1L));
            Assert.That(untold.Closed(), Is.EqualTo(new List<int> { RoomFixtures.ServerPeer }), "one too many, gone at once");
            fixture.Beat(ServerRules.Beats(fixture.Rules.RefusalLinger));
            Assert.That(told.Closed(), Is.EqualTo(new List<int> { RoomFixtures.ServerPeer }), "then let go");
            LoopbackTransport later = fixture.RawEnd();
            fixture.Beat();
            Assert.That(fixture.Refusal(later), Is.EqualTo((long)RoomCodec.Refusal.ServerFull), "nothing held for the last");
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(1));
        }

        /// <summary>A peer that opens and closes before the server looks is never a connection, and holds no place.</summary>
        [Test]
        public void APeerGoneBeforeItIsSeenIsNoConnection()
        {
            RoomFixtures fixture = new RoomFixtures();
            LoopbackTransport.Unlink(fixture.ServerEnd, fixture.RawEnd());
            fixture.Beat();
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(0));
        }

        /// <summary>A client's frames reach its own seat whatever seat they claim; frames from a client in no match reach none.</summary>
        [Test]
        public void InputsReachOnlyTheirOwnSeat()
        {
            RoomFixtures fixture = new RoomFixtures(null, RoomFixtures.FlatRules());
            List<RoomClient> players = fixture.RoomOf(2);
            LoopbackTransport outsider = fixture.RawEnd();
            fixture.Hello(outsider);
            players[0].StartMatch();
            fixture.Beat();
            fixture.Load(players[0]);
            Room room = fixture.Room(players[0]);
            WireCodec wire = fixture.Codec.Wire;
            for (int beat = 0; beat < Ticks.Rate; beat++)
            {
                List<InputFrame> claiming = new List<InputFrame> { Walk(0, room.Host!.Tick()) };
                fixture.EndOf(players[1]).Send(RoomFixtures.ServerPeer, wire.EncodeInputs(claiming));
                outsider.Send(RoomFixtures.ServerPeer, wire.EncodeInputs(claiming));
                fixture.Beat();
            }

            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)room.Host!.Runner.Snapshot["seats"];
            Assert.That(((List<int>)seats[1]["last_input"])[1], Is.EqualTo(InputFrame.AxisMax), "the sender's own seat walks");
            Assert.That(((List<int>)seats[0]["last_input"])[1], Is.EqualTo(0), "the seat it claimed does not");
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(3), "nobody was cut off for it");
        }

        /// <summary>
        /// A server's packets are read as warily as a client's: a roster naming a player it does
        /// not list, holding no room's code or choosing a crowd, and a BEGIN giving a seat past
        /// its seats, no seats, a crowd, a flag there is none of or a name past
        /// RoomChoices.NameLength, are nothing, and a client is left as it was.
        /// </summary>
        [Test]
        public void AClientReadsImpossibleServerPacketsAsNothing()
        {
            RoomCodec codec = DefaultCodec();
            RoomRoster roster = OnePlayer();
            Assert.That(codec.Decode(codec.EncodeRoster(roster)), Is.Not.Null, "a roster as a server sends it");
            Assert.That(codec.Decode(codec.EncodeBegin(1, 7, Seated(8), "")), Is.Not.Null, "and a BEGIN");
            string digest = string.Concat(System.Linq.Enumerable.Repeat("ab", 32));
            string hash = "0123456789abcdef";
            foreach (bool fast in new[] { true, false })
            {
                foreach (bool bonuses in new[] { true, false })
                {
                    RoomChoices choices = Seated(8);
                    choices.Scenario = "steamer_coast";
                    choices.Fast = fast;
                    choices.Bonuses = bonuses;
                    choices.Time = "dusk";
                    RoomCodec.Message begin = codec.Decode(codec.EncodeBegin(1701, 7, choices, hash, digest))!;
                    Assert.That(
                        new object[] { begin.Value, begin.Seats, begin.Seat, begin.Hash, begin.Text },
                        Is.EqualTo(new object[] { 1701L, 8, 7, hash, digest }));
                    Assert.That(begin.Choices!.Same(choices), Is.True, "a BEGIN's choices come through: " + begin.Choices);
                }
            }

            roster.You = 1;
            byte[] pastYou = codec.EncodeRoster(roster);
            roster.You = 0;
            roster.Choices.Crowd = true;
            byte[] crowdRoster = codec.EncodeRoster(roster);
            roster.Choices.Crowd = false;
            roster.Code = "AB1D";
            byte[] badCode = codec.EncodeRoster(roster);
            byte[] pastSeats = codec.EncodeBegin(1, 8, Seated(8), hash);
            byte[] noSeats = codec.EncodeBegin(1, -1, Seated(0), hash);
            RoomChoices crowd = Seated(8);
            crowd.Crowd = true;
            byte[] crowdBegin = codec.EncodeBegin(1, 0, crowd, hash);
            byte[] noFlag = codec.EncodeBegin(1, 0, Seated(8), hash);
            noFlag[noFlag.Length - RoomCodec.DigestBytes - WireCodec.HashBytes - 1] |= 8;
            RoomChoices longName = Seated(8);
            longName.Scenario = new string('s', RoomChoices.NameLength + 1);
            byte[] pastName = codec.EncodeBegin(1, 0, longName, hash);
            foreach (byte[] bytes in new[] { pastYou, crowdRoster, badCode, pastSeats, noSeats, crowdBegin, noFlag, pastName })
            {
                Assert.That(codec.Decode(bytes), Is.Null);
            }

            LoopbackTransport serverEnd = new LoopbackTransport(
                RoomFixtures.ServerPeer, new NetClock(), new NetConditions(), SeedStreams.Derive(1, 0));
            LoopbackTransport clientEnd = new LoopbackTransport(2, new NetClock(), new NetConditions(), SeedStreams.Derive(1, 1));
            LoopbackTransport.Link(serverEnd, clientEnd);
            RoomClient client = new RoomClient(clientEnd, TestData.MatchRules(), RoomFixtures.Net(), "Ada");
            client.Poll();
            serverEnd.Send(2, codec.EncodeBare(WireCodec.Kind.Welcome));
            foreach (byte[] bytes in new[] { pastYou, badCode, pastSeats })
            {
                serverEnd.Send(2, bytes);
            }

            client.Poll();
            Assert.That(client.State, Is.EqualTo(RoomClient.ClientState.Lobby), "welcomed, and nothing more");
            Assert.That(client.Roster, Is.Null);
        }

        /// <summary>
        /// A BEGIN of more seats than this client's ship has is a match its data cannot play: it
        /// hangs up with DATA at once, rather than leave the server waiting on its load.
        /// </summary>
        [Test]
        public void ABeginPastTheShipsSeatsIsHungUpOn()
        {
            MatchRules rules = TestData.MatchRules();
            RoomCodec codec = new RoomCodec(RoomServer.DataHash(rules, RoomFixtures.Net()));
            LoopbackTransport serverEnd = new LoopbackTransport(
                RoomFixtures.ServerPeer, new NetClock(), new NetConditions(), SeedStreams.Derive(1, 0));
            LoopbackTransport clientEnd = new LoopbackTransport(2, new NetClock(), new NetConditions(), SeedStreams.Derive(1, 1));
            LoopbackTransport.Link(serverEnd, clientEnd);
            RoomClient client = new RoomClient(clientEnd, rules, RoomFixtures.Net(), "Ada");
            List<int> begun = new List<int>();
            client.Began += (config, seat) => begun.Add(seat);
            client.Poll();
            serverEnd.Send(2, codec.EncodeBare(WireCodec.Kind.Welcome));
            serverEnd.Send(2, codec.EncodeRoster(OnePlayer()));
            serverEnd.Send(2, codec.EncodeBegin(1701, 0, Seated(rules.Ship!.MaxSeats + 1), "0123456789abcdef"));
            client.Poll();
            Assert.That(client.State, Is.EqualTo(RoomClient.ClientState.Closed), "the client hangs up");
            Assert.That(client.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Data), "on a match its data cannot play");
            Assert.That(begun, Is.Empty, "and begins nothing");
            Assert.That(serverEnd.Closed().Contains(2), Is.True, "the server hears it go");
        }

        /// <summary>
        /// Watching on the wire (#611): WATCH carries the sender's word, a roster marks who
        /// watches, and a BEGIN gives a watcher no seat; a WATCH saying neither is nothing.
        /// </summary>
        [Test]
        public void WatchingRoundTrips()
        {
            RoomCodec codec = DefaultCodec();
            foreach (bool on in new[] { true, false })
            {
                RoomCodec.Message watch = codec.Decode(codec.EncodeWatch(on))!;
                Assert.That(new object[] { watch.Kind, watch.Value }, Is.EqualTo(new object[] { WireCodec.Kind.Watch, on ? 1L : 0L }));
            }

            byte[] neither = codec.EncodeWatch(true);
            neither[neither.Length - 1] = 2;
            Assert.That(codec.Decode(neither), Is.Null, "a WATCH neither on nor off");
            RoomRoster roster = OnePlayer();
            roster.You = 1;
            roster.Players.Add(new RoomRoster.Player("Bea", false, false, true));
            RoomRoster read = codec.Decode(codec.EncodeRoster(roster))!.Roster!;
            Assert.That(new[] { read.Players[0].Watching, read.Players[1].Watching }, Is.EqualTo(new[] { false, true }));
            Assert.That(read.YouWatch(), Is.True);
            Assert.That(read.Seated().Count, Is.EqualTo(1), "the watcher is no seat");
            RoomCodec.Message begin = codec.Decode(codec.EncodeBegin(1701, -1, Seated(8), ""))!;
            Assert.That(new object[] { begin.Value, begin.Seats, begin.Seat }, Is.EqualTo(new object[] { 1701L, 8, -1 }), "a BEGIN with no seat");
        }

        /// <summary>
        /// A watcher sends no input to end its loading: held to load_timeout from its match's
        /// start, it is held to silence_timeout after, answering pings all the while — and silent
        /// past it, it is let go.
        /// </summary>
        [Test]
        public void AWatcherIsHeldToTheSilenceOnceLoaded()
        {
            RoomFixtures fixture = new RoomFixtures(
                RoomFixtures.RulesWith(rules =>
                {
                    rules.SilenceTimeout = 3.0;
                    rules.LoadTimeout = 9.0;
                }),
                RoomFixtures.FlatRules());
            List<RoomClient> players = fixture.RoomOf(2);
            players[1].Watch(true);
            fixture.Beat();
            players[0].StartMatch();
            fixture.Beat();
            players[0].Play(new InputSource()).Step();
            fixture.Beat(ServerRules.Beats(fixture.Rules.LoadTimeout) * 2);
            Assert.That(fixture.Logged("went silent"), Is.False, "a watcher answering pings stays");
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(2));
            fixture.Hush(players[1]);
            fixture.Beat(ServerRules.Beats(fixture.Rules.SilenceTimeout));
            Assert.That(fixture.Logged("went silent"), Is.True, "silent past silence_timeout, it is let go");
            Assert.That(fixture.Logged("loading its match"), Is.False);
        }

        /// <summary>
        /// Quick games on the wire: QUICK carries nothing, and a roster says whether its room is
        /// a quick game and how long it waits yet — a wait on a room that is none is nothing.
        /// </summary>
        [Test]
        public void AQuickGamesRosterComesThrough()
        {
            RoomCodec codec = DefaultCodec();
            RoomCodec.Message quick = codec.Decode(codec.EncodeBare(WireCodec.Kind.Quick))!;
            Assert.That(quick.Kind, Is.EqualTo(WireCodec.Kind.Quick));
            RoomRoster roster = OnePlayer();
            roster.Quick = true;
            roster.StartsIn = 300;
            RoomRoster read = codec.Decode(codec.EncodeRoster(roster))!.Roster!;
            Assert.That(read.Quick, Is.True);
            Assert.That(read.StartsIn, Is.EqualTo(300));
            roster.Quick = false;
            Assert.That(codec.Decode(codec.EncodeRoster(roster)), Is.Null, "a wait for no quick game");
            roster.StartsIn = 0;
            Assert.That(codec.Decode(codec.EncodeRoster(roster))!.Roster!.Quick, Is.False);
        }
    }
}
