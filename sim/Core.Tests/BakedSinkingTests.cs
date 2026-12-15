using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NUnit.Framework;
using SinkingShip.Core.Net;
using SinkingShip.Core.Sinking;
using SinkingShip.Socket;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The Rust port's baked_sinking tests (its ADR 0118, amended), for the Godot game's
    /// TimelineStreamTests: no timeline travels. The server makes each room's match ready
    /// where its MatchWork runs it — on the beat here, or held as a thread's would be, or on
    /// a thread of the socket package's —, the room Starting meanwhile, and each player bakes
    /// her sinking again, held to the digest BEGIN carries. A match steps once its players
    /// have sent a frame, or load_timeout after BEGIN. Over loopbacks, as RoomClients a menu
    /// would drive.
    /// </summary>
    [Category("Matches")]
    public class BakedSinkingTests
    {
        /// <summary>
        /// Makings held as a thread's would be until released, then made on the beat that next
        /// looks in on them: a room starting as long as a test needs, with no thread.
        /// </summary>
        private sealed class HeldWork : MatchWork
        {
            public bool Released;

            /// <summary>Whether the bake throws, as a bake that fails would.</summary>
            public bool Failing;

            public override Making<T>? Begin<T>(string name, Func<bool, T> work)
            {
                return new Held<T>(this, work);
            }

            public override void Bake(MatchConfig config)
            {
                if (Failing)
                {
                    throw new InvalidOperationException("a test's bake");
                }

                base.Bake(config);
            }

            private sealed class Held<T> : Making<T>
                where T : class
            {
                private readonly HeldWork _work;
                private readonly Func<bool, T> _made;
                private bool _ran;
                private T? _result;

                public Held(HeldWork work, Func<bool, T> made)
                {
                    _work = work;
                    _made = made;
                }

                public override bool IsDone()
                {
                    return _work.Released;
                }

                public override T? Wait()
                {
                    if (!_ran)
                    {
                        _ran = true;
                        _result = Run(_made, false);
                    }

                    return _result;
                }
            }
        }

        /// <summary>A server end that spoils the digest of every BEGIN it sends: a byte of it flipped.</summary>
        private sealed class Spoiling : LoopbackTransport
        {
            public Spoiling(int peerId, NetClock clock, NetConditions conditions, SimRng stream)
                : base(peerId, clock, conditions, stream)
            {
            }

            public override void Send(int toPeer, byte[] bytes)
            {
                byte[] sent = bytes;
                if (bytes.Length > 1 + WireCodec.HashBytes && bytes[1 + WireCodec.HashBytes] == (int)WireCodec.Kind.Begin)
                {
                    sent = (byte[])bytes.Clone();
                    sent[sent.Length - 1] ^= 0x20;
                }

                base.Send(toPeer, sent);
            }
        }

        private static List<MatchConfig> Begun(RoomClient player)
        {
            List<MatchConfig> begun = new List<MatchConfig>();
            player.Began += (config, seat) => begun.Add(config);
            return begun;
        }

        private static SinkSchedule Served(RoomFixtures fixture, RoomClient player)
        {
            return fixture.Room(player).Host!.Runner.Sim.Schedule;
        }

        /// <summary>A one-player room's match, started and loaded: its client's begun list.</summary>
        private static Room Playing(RoomFixtures fixture, out RoomClient player)
        {
            player = fixture.RoomOf(1)[0];
            player.StartMatch();
            fixture.Beat();
            fixture.Load(player);
            fixture.Beat();
            return fixture.Room(player);
        }

        /// <summary>Her pose and water on every so many ticks of her sinking.</summary>
        private static void AssertSameSinking(SinkSchedule mine, SinkSchedule theirs)
        {
            Assert.That(mine.HitTick(), Is.EqualTo(theirs.HitTick()), "struck when the server strikes her");
            Assert.That(mine.Hit()!.StartX, Is.EqualTo(theirs.Hit()!.StartX), "where it strikes her");
            Assert.That(mine.Damage()!.Area(), Is.EqualTo(theirs.Damage()!.Area()), "and as hard");
            Assert.That(new[] { mine.GoneTick(), mine.EndTick() }, Is.EqualTo(new[] { theirs.GoneTick(), theirs.EndTick() }));
            int stride = Math.Max((theirs.EndTick() - theirs.HitTick()) / 97, 1);
            for (int tick = 0; tick <= theirs.EndTick() + stride; tick += stride)
            {
                Assert.That(mine.PoseAt(tick).Transform, Is.EqualTo(theirs.PoseAt(tick).Transform), "tick " + tick + ": her pose");
                Assert.That(mine.PoseAt(tick).Levels, Is.EqualTo(theirs.PoseAt(tick).Levels), "tick " + tick + ": her water");
                Assert.That(mine.EventsAt(tick).Count, Is.EqualTo(theirs.EventsAt(tick).Count));
            }
        }

        /// <summary>ClientPlaysTheHostsTimeline: the client's sinking, baked there, is the server's to the byte.</summary>
        [Test]
        public void TheClientBakesTheHostsSinking()
        {
            RoomFixtures fixture = new RoomFixtures();
            RoomClient player = fixture.RoomOf(1)[0];
            List<MatchConfig> begun = Begun(player);
            player.StartMatch();
            fixture.Beat();
            Assert.That(begun, Has.Count.EqualTo(1), "the match began");
            MatchConfig config = begun[0];
            SinkSchedule host = Served(fixture, player);
            Assert.That(config.Scenario.Clock, Is.EqualTo(fixture.MatchRules.Sinking!.Clock), "paced, as the server says");
            MustSink.Choice choice = config.Sinking()!;
            Assert.That(choice.Received, Is.False, "the client's sinking is its own");
            Assert.That(config.BakeSteps(), Is.GreaterThan(0), "baked there");
            Assert.That(choice.Timeline!.IsWhole(), Is.True, "all of it");
            Assert.That(choice.Timeline.Digest(), Is.EqualTo(host.Timeline()!.Digest()), "the server's, to the byte");
            SinkSchedule schedule = config.Schedule();
            AssertSameSinking(schedule, host);

            // And plays it: the client's prediction runs on the sinking it baked.
            RemoteMatch played = player.Play(new InputSource());
            for (int beat = 0; beat < Ticks.Rate; beat++)
            {
                played.Step();
                fixture.Beat();
            }

            Assert.That(played.Client.Sim.Schedule, Is.SameAs(schedule), "the prediction reads it");
            Assert.That((int)played.Client.View()["tick"], Is.GreaterThanOrEqualTo(Ticks.Rate / 2), "and the match plays on");
        }

        /// <summary>MismatchedTimelineIsRefused: a bake of another digest than BEGIN's, and the client hangs up.</summary>
        [Test]
        public void ASinkingBakedToAnotherDigestIsRefused()
        {
            RoomFixtures spoiling = new RoomFixtures(null, null, (peer, clock, conditions, stream) => new Spoiling(peer, clock, conditions, stream));
            RoomClient refused = spoiling.RoomOf(1)[0];
            List<MatchConfig> never = Begun(refused);
            refused.StartMatch();
            spoiling.Beat(2);
            Assert.That(never, Is.Empty, "the match never begins");
            Assert.That(refused.State, Is.EqualTo(RoomClient.ClientState.Closed), "the client hangs up");
            Assert.That(refused.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Timeline), "refusing the sinking");

            RoomFixtures fixture = new RoomFixtures();
            RoomClient player = fixture.RoomOf(1)[0];
            List<MatchConfig> begun = Begun(player);
            player.StartMatch();
            fixture.Beat(2);
            Assert.That(begun, Has.Count.EqualTo(1), "untouched, it is played");
        }

        /// <summary>Meanwhile the room is starting, BEGIN not yet sent, and every other room steps on.</summary>
        [Test]
        public void ARoomStartsWhileItsSinkingBakesOffTheBeat()
        {
            HeldWork work = new HeldWork { Released = true };
            RoomFixtures fixture = new RoomFixtures(null, null, null, null, null, work);
            Room first = Playing(fixture, out RoomClient _);

            work.Released = false;
            RoomClient second = fixture.RoomOf(1)[0];
            List<MatchConfig> begun = Begun(second);
            second.StartMatch();
            fixture.Beat();
            Assert.That(fixture.Room(second).Phase, Is.EqualTo(Room.RoomPhase.Starting), "baking");
            Assert.That(fixture.Logged("baking her sinking"), Is.True);
            Assert.That(fixture.Server.BakeCount(), Is.EqualTo(1));
            Assert.That(second.State, Is.EqualTo(RoomClient.ClientState.Room), "no BEGIN yet");
            Assert.That(second.Roster!.Playing, Is.False, "nor a match on");
            int before = first.Host!.Tick();
            fixture.Beat(3);
            Assert.That(first.Host.Tick(), Is.EqualTo(before + 3), "the other room steps on");
            Assert.That(fixture.Room(second).Phase, Is.EqualTo(Room.RoomPhase.Starting), "still baking");

            work.Released = true;
            fixture.Beat();
            Assert.That(begun, Has.Count.EqualTo(1), "begun once baked");
            Assert.That(fixture.Room(second).Phase, Is.EqualTo(Room.RoomPhase.Playing));
            Assert.That(fixture.Server.BakeCount(), Is.EqualTo(0));
        }

        /// <summary>Struck off as from a waiting room: the match begins without them, the rest told.</summary>
        [Test]
        public void AStartingRoomLosesThoseWhoGo()
        {
            HeldWork work = new HeldWork();
            RoomFixtures fixture = new RoomFixtures(null, null, null, null, null, work);
            List<RoomClient> players = fixture.RoomOf(3);
            List<List<MatchConfig>> begun = players.ConvertAll(Begun);
            players[0].StartMatch();
            fixture.Beat();
            players[1].LeaveRoom();
            players[2].HangUp();
            fixture.Beat();
            Room room = fixture.Room(players[0]);
            Assert.That(room.Phase, Is.EqualTo(Room.RoomPhase.Starting));
            Assert.That(room.Members, Has.Count.EqualTo(1), "both struck off");
            Assert.That(players[0].Roster!.Players, Has.Count.EqualTo(1), "and the host told");

            work.Released = true;
            fixture.Beat();
            Assert.That(begun[0], Has.Count.EqualTo(1), "the host plays");
            Assert.That(begun[1], Is.Empty, "not those gone");
            Assert.That(begun[2], Is.Empty);
            Assert.That(room.Present(), Has.Count.EqualTo(1));
        }

        /// <summary>Everyone leaving a starting room closes it; its bake runs out, counted until it has.</summary>
        [Test]
        public void AStartingRoomEveryoneLeavesIsClosed()
        {
            HeldWork work = new HeldWork();
            RoomFixtures fixture = new RoomFixtures(null, null, null, null, null, work);
            RoomClient player = fixture.RoomOf(1)[0];
            string code = player.Roster!.Code;
            player.StartMatch();
            fixture.Beat();
            player.LeaveRoom();
            fixture.Beat();
            Assert.That(fixture.Server.RoomOf(code), Is.Null, "closed");
            Assert.That(fixture.Server.BakeCount(), Is.EqualTo(1), "its bake still on");
            work.Released = true;
            fixture.Beat();
            Assert.That(fixture.Server.BakeCount(), Is.EqualTo(0), "and let go once over");
        }

        /// <summary>A starting room left to watchers, its bake over, waits again: no match without a player.</summary>
        [Test]
        public void AStartingRoomLeftToWatchersWaitsAgain()
        {
            HeldWork work = new HeldWork();
            RoomFixtures fixture = new RoomFixtures(null, null, null, null, null, work);
            List<RoomClient> players = fixture.RoomOf(2);
            players[1].Watch(true);
            fixture.Beat();
            List<MatchConfig> begun = Begun(players[1]);
            players[0].StartMatch();
            fixture.Beat();
            players[0].LeaveRoom();
            fixture.Beat();
            Assert.That(fixture.Room(players[1]).Phase, Is.EqualTo(Room.RoomPhase.Starting));
            work.Released = true;
            fixture.Beat();
            Assert.That(fixture.Room(players[1]).Phase, Is.EqualTo(Room.RoomPhase.Waiting), "waiting again");
            Assert.That(fixture.Logged("nobody left to play"), Is.True);
            Assert.That(begun, Is.Empty, "nothing to watch");
            Assert.That(players[1].State, Is.EqualTo(RoomClient.ClientState.Room));
            Assert.That(players[1].Roster!.Playing, Is.False);
        }

        /// <summary>Bakes of rooms closed mid-bake count to max_bakes; a START past it is BUSY until one ends.</summary>
        [Test]
        public void BakesPastMaxBakesAreBusy()
        {
            HeldWork work = new HeldWork();
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.MaxBakes = 1), null, null, null, null, work);
            RoomClient first = fixture.RoomOf(1)[0];
            first.StartMatch();
            fixture.Beat();
            RoomClient second = fixture.RoomOf(1)[0];
            List<int> reasons = RoomFixtures.Refusals(second);
            second.StartMatch();
            fixture.Beat();
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Busy }));
            Assert.That(fixture.Room(second).Phase, Is.EqualTo(Room.RoomPhase.Waiting));

            first.LeaveRoom();
            fixture.Beat(ServerRules.Beats(fixture.Rules.StartCooldown));
            reasons.Clear();
            second.StartMatch();
            fixture.Beat();
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Busy }), "a closed room's bake still counts");

            work.Released = true;
            fixture.Beat(ServerRules.Beats(fixture.Rules.StartCooldown));
            reasons.Clear();
            List<MatchConfig> begun = Begun(second);
            second.StartMatch();
            fixture.Beat();
            Assert.That(reasons, Is.Empty);
            Assert.That(begun, Has.Count.EqualTo(1), "taken once it is over");
        }

        /// <summary>A bake that fails closes its own room, its players told, and no other.</summary>
        [Test]
        public void ABakeThatFailsClosesItsRoomAlone()
        {
            HeldWork work = new HeldWork { Released = true };
            RoomFixtures fixture = new RoomFixtures(null, null, null, null, null, work);
            Room first = Playing(fixture, out RoomClient _);

            work.Failing = true;
            RoomClient second = fixture.RoomOf(1)[0];
            string code = second.Roster!.Code;
            List<int> reasons = RoomFixtures.Refusals(second);
            second.StartMatch();
            fixture.Beat();
            Assert.That(fixture.Server.RoomOf(code), Is.Null, "its room closed");
            Assert.That(fixture.Logged("bake failed"), Is.True);
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.RoomClosed }));
            Assert.That(second.State, Is.EqualTo(RoomClient.ClientState.Lobby));
            Assert.That(second.Roster, Is.Null);
            Assert.That(fixture.Server.BakeCount(), Is.EqualTo(0));
            int before = first.Host!.Tick();
            fixture.Beat(2);
            Assert.That(first.Host.Tick(), Is.EqualTo(before + 2), "the other room steps on");
        }

        /// <summary>Pings answered but no frame sent holds the match load_timeout, then the seat is a bot's.</summary>
        [Test]
        public void APlayerThatNeverLoadsIsLetGoAtLoadTimeout()
        {
            RoomFixtures fixture = new RoomFixtures(null, RoomFixtures.FlatRules());
            int loading = ServerRules.Beats(fixture.Rules.LoadTimeout);
            List<RoomClient> players = fixture.RoomOf(2);
            List<int> closings = new List<int>();
            players[1].Closed += reason => closings.Add(reason);
            players[0].StartMatch();
            fixture.Beat();
            fixture.Load(players[0]);
            fixture.Beat(loading - 2);
            Room room = fixture.Room(players[0]);
            Assert.That(room.Host!.Tick(), Is.EqualTo(0), "the match waits");
            Assert.That(room.IsBot(1), Is.False, "for the one loading");
            fixture.Beat(2);
            Assert.That(room.IsBot(1), Is.True, "then hands its seat to a bot");
            Assert.That(room.Host.Tick(), Is.GreaterThan(0), "and steps");
            Assert.That(fixture.Logged("never loaded its match"), Is.True);
            Assert.That(closings, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Timeout }));
        }

        /// <summary>The match waits for a slow baker, which plays from the countdown's first tick.</summary>
        [Test]
        public void ASlowBakerPlaysFromTheFirstTick()
        {
            RoomFixtures fixture = new RoomFixtures();
            HeldWork slow = new HeldWork();
            RoomClient player = fixture.ConnectClient("Slow", null, null, slow);
            fixture.Beat();
            player.CreateRoom();
            fixture.Beat();
            List<MatchConfig> begun = Begun(player);
            player.StartMatch();
            for (int beat = 0; beat < 2 * Ticks.Rate; beat++)
            {
                fixture.Beat();
                Assert.That(fixture.Room(player).Host!.Tick(), Is.EqualTo(0), "beat " + beat + ": the match waits for its player");
                Assert.That(player.Baking, Is.True);
            }

            slow.Released = true;
            fixture.Beat();
            Assert.That(begun, Has.Count.EqualTo(1), "baked");
            RemoteMatch played = player.Play(new RoomsTests.Walking());
            for (int beat = 0; beat < Ticks.Rate; beat++)
            {
                played.Step();
                fixture.Beat();
            }

            MatchHost host = fixture.Room(player).Host!;
            Assert.That(host.Tick(), Is.GreaterThanOrEqualTo(Ticks.Rate / 2), "the match on");
            Assert.That(host.Runner.InputLog.Frame(0, 0), Is.Not.Null, "its first tick played by the client's frame");
        }

        /// <summary>
        /// A bake on a thread (the socket package's ThreadWork), the server's and the client's:
        /// a poll never waits on it, and the client plays the sinking the server's thread baked.
        /// </summary>
        [Test]
        public void BakesOnThreadsBeginTheMatch()
        {
            RoomFixtures fixture = new RoomFixtures(null, null, null, null, null, new ThreadWork());
            RoomClient player = fixture.ConnectClient("Threaded", null, null, new ThreadWork());
            fixture.Beat();
            player.CreateRoom();
            fixture.Beat();
            List<MatchConfig> begun = Begun(player);
            player.StartMatch();
            Stopwatch waited = Stopwatch.StartNew();
            while (begun.Count == 0)
            {
                fixture.Beat();
                Assert.That(waited.Elapsed.TotalSeconds, Is.LessThan(120), "the bakes end");
                Thread.Sleep(5);
            }

            Assert.That(player.Baking, Is.False);
            Assert.That(begun[0].Sinking()!.Timeline!.Digest(), Is.EqualTo(Served(fixture, player).Timeline()!.Digest()), "the server's sinking");
            RemoteMatch played = player.Play(new RoomsTests.Walking());
            for (int beat = 0; beat < Ticks.Rate; beat++)
            {
                played.Step();
                fixture.Beat();
            }

            Assert.That(fixture.Room(player).Host!.Tick(), Is.GreaterThanOrEqualTo(Ticks.Rate / 2), "the match on");
        }
    }
}
