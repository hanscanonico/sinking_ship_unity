using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_sink_events.gd, test for test. The scheduled
    /// events of an authored sinking — SH6's script, kept as a fixture for the mechanics it
    /// exercises (§5b.4): lurches, collapses, failing railings and the plunge, all pure in
    /// (scenario, tick) (D7) and none of them snapshot state (D5).
    /// </summary>
    public class SinkEventsTests
    {
        private static SinkSchedule SteamerSchedule(long seedValue, SinkScenario? scenario = null)
        {
            return new SinkSchedule(
                scenario ?? TestData.FixtureScenario("steamer"),
                TestData.Layout("steamer").Freeboard,
                SeedStreams.Derive(seedValue, "sink"));
        }

        /// <summary>Every event a schedule holds, happened or not.</summary>
        private static List<SinkSchedule.Scheduled> All(SinkSchedule schedule)
        {
            return schedule.Fired(1 << 30);
        }

        /// <summary>The kinds of some events, in order.</summary>
        private static List<SimEvent.EventKind> Kinds(List<SimEvent> events)
        {
            List<SimEvent.EventKind> kinds = new List<SimEvent.EventKind>();
            foreach (SimEvent simEvent in events)
            {
                kinds.Add(simEvent.Kind);
            }

            return kinds;
        }

        /// <summary>The highest world height, under a pose, of a layout's surfaces.</summary>
        private static double Top(ShipLayout layout, ShipPose pose)
        {
            double top = double.NegativeInfinity;
            foreach (Vec3 point in TestData.SurfacePoints(layout))
            {
                top = SimMath.Max(top, pose.WorldHeight(point));
            }

            return top;
        }

        /// <summary>
        /// The steamer's scenario turned end for end and side for side: stern down, listing
        /// and lurching the other way. The steamer's mast stands forward and tall, so a stern
        /// going down lifts it: the mirror sinks deeper to put it under.
        /// </summary>
        private static SinkScenario Mirrored()
        {
            SinkScenario mirror = TestData.FixtureScenario("steamer");
            foreach (SinkKeyframe keyframe in mirror.Keyframes)
            {
                keyframe.TrimDeg = -keyframe.TrimDeg;
                keyframe.HeelDeg = -keyframe.HeelDeg;
            }

            mirror.Keyframes[mirror.Keyframes.Count - 1].Sink = 21.5;
            foreach (SinkEvent sinkEvent in mirror.Events)
            {
                sinkEvent.HeelDeg = -sinkEvent.HeelDeg;
            }

            return mirror;
        }

        [Test]
        public void EventsArePureInSeedAndTick()
        {
            SinkSchedule first = SteamerSchedule(1701);
            SinkSchedule second = SteamerSchedule(1701);
            List<int> ticks = new List<int>();
            for (int tick = 0; tick < 220 * Ticks.Rate; tick += 7)
            {
                ticks.Add(tick);
            }

            ticks.Reverse();
            Dictionary<int, List<SimEvent.EventKind>> toldKinds = new Dictionary<int, List<SimEvent.EventKind>>();
            Dictionary<int, Transform3D> toldPoses = new Dictionary<int, Transform3D>();
            foreach (int tick in ticks)
            {
                toldKinds[tick] = Kinds(first.EventsAt(tick));
                toldPoses[tick] = first.PoseAt(tick).Transform;
            }

            // Array.shuffle() draws on the global RNG; this order is seeded.
            SimRng rng = new SimRng();
            rng.Seed = 1701;
            for (int index = ticks.Count - 1; index > 0; index--)
            {
                int other = rng.RandiRange(0, index);
                int held = ticks[index];
                ticks[index] = ticks[other];
                ticks[other] = held;
            }

            foreach (int tick in ticks)
            {
                Assert.That(Kinds(second.EventsAt(tick)), Is.EqualTo(toldKinds[tick]), "events at " + tick);
                Assert.That(second.PoseAt(tick).Transform, Is.EqualTo(toldPoses[tick]), "pose at " + tick);
            }
        }

        [Test]
        public void TelegraphComesFirstThenTheEvent()
        {
            SinkEvent lurch = TestData.Lurch(2.0, 18.0);
            SinkEvent going = TestData.Collapse(4.0, "bridge");
            SinkScenario scenario = TestData.WithEvents(TestData.Calm(), new List<SinkEvent> { lurch, going });
            SinkSchedule schedule = new SinkSchedule(scenario, 3.4, SeedStreams.Derive(1, "sink"));
            Dictionary<SimEvent.EventKind, int> announced = new Dictionary<SimEvent.EventKind, int>();
            for (int tick = 0; tick < 6 * Ticks.Rate; tick++)
            {
                foreach (SimEvent simEvent in schedule.EventsAt(tick))
                {
                    announced[simEvent.Kind] = tick;
                    Assert.That(simEvent.Seat, Is.EqualTo(-1));
                }
            }

            Assert.That(announced[SimEvent.EventKind.ShipLurching], Is.EqualTo(Ticks.FromSeconds(1.0)));
            Assert.That(announced[SimEvent.EventKind.ShipLurched], Is.EqualTo(Ticks.FromSeconds(2.0)));
            Assert.That(announced[SimEvent.EventKind.PlatformCollapsing], Is.EqualTo(Ticks.FromSeconds(1.0)));
            Assert.That(announced[SimEvent.EventKind.PlatformCollapsed], Is.EqualTo(Ticks.FromSeconds(4.0)));
            ShipPose warned = schedule.PoseAt(Ticks.FromSeconds(1.5));
            Assert.That(warned.LurchWarning, Is.EqualTo(18.0), "the telegraph names the heel to come");
            Assert.That(warned.HeelDeg, Is.EqualTo(0.0), "and moves nothing yet");
            Assert.That(warned.Collapsing, Is.EqualTo(new List<string> { "bridge" }));
            ShipPose swinging = schedule.PoseAt(Ticks.FromSeconds(3.5));
            Assert.That(swinging.HeelDeg, Is.EqualTo(18.0).Within(0.01), "the height of the swing");
            Assert.That(swinging.Lurch, Is.EqualTo(18.0));
            Assert.That(schedule.PoseAt(Ticks.FromSeconds(5.0)).HeelDeg, Is.EqualTo(0.0), "and back");
            Assert.That(schedule.PoseAt(Ticks.FromSeconds(5.0)).Collapsed, Is.EqualTo(new List<string> { "bridge" }));
        }

        [Test]
        public void HighestPlatformReadsThePoseItIsHanded()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            int bridge = TestData.PlatformNamed(layout, "bridge");
            ShipPose standing = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            ShipPose gone = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            gone.Collapsed = new List<string> { "bridge" };
            Assert.That(surfaces.HighestPlatform(standing), Is.EqualTo(bridge));
            Assert.That(surfaces.HighestPlatform(gone), Is.Not.EqualTo(bridge), "gone in the pose, never honoured");
            surfaces.Honour(gone);
            Assert.That(surfaces.HighestPlatform(standing), Is.EqualTo(bridge), "standing in the pose, honoured gone");
        }

        [Test]
        public void MirroredScenarioAlsoGoesUnder()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario mirror = Mirrored();
            SinkSchedule schedule = new SinkSchedule(mirror, layout.Freeboard, SeedStreams.Derive(7, "sink"));
            int lurches = 0;
            foreach (SinkSchedule.Scheduled scheduled in All(schedule))
            {
                if (scheduled.Event.Kind != SinkEvent.EventKind.Lurch)
                {
                    continue;
                }

                lurches += 1;
                int middle = (scheduled.At + scheduled.EndsAt) / 2;
                double swing = schedule.PoseAt(middle).HeelDeg - schedule.PoseAt(scheduled.At).HeelDeg;
                Assert.That(Math.Sign(swing), Is.EqualTo(Math.Sign(scheduled.Event.HeelDeg)), "the lurch swings its own way");
            }

            Assert.That(lurches, Is.EqualTo(3));
            Vec3 bow = new Vec3(18.0, 1.8, 0.0).Held();
            Vec3 stern = new Vec3(-18.0, 1.2, 0.0).Held();
            ShipPose late = schedule.PoseAt(Ticks.FromSeconds(200.0));
            Assert.That(late.WorldHeight(bow), Is.GreaterThan(late.WorldHeight(stern)), "stern down");
            Assert.That(Top(layout, schedule.PoseAt(schedule.EndTick())), Is.LessThanOrEqualTo(-0.5), "all under");
            MatchSim sim = MatchSim.Create(TestData.Config(3, mirror, 7, layout));
            Sims.Place(sim, 0, new Vec3(16.0, 1.8, 0.0));
            Sims.Place(sim, 1, new Vec3(-2.0, 2.5, 0.0));
            Sims.Place(sim, 2, new Vec3(-2.5, 4.7, 0.0));
            bool collapsed = false;
            while (!sim.IsOver())
            {
                foreach (SimEvent simEvent in Sims.Step(sim))
                {
                    collapsed = collapsed || simEvent.Kind == SimEvent.EventKind.PlatformCollapsed;
                }
            }

            Assert.That(collapsed, Is.True, "the bridge went");

            // Under at its end, every seat swims and the cold settles it within its meter.
            int settled = schedule.EndTick() + Ticks.FromSeconds(TestData.Rules().ColdMeter) + 1;
            Assert.That(sim.State.Tick, Is.LessThanOrEqualTo(settled), "over once she is under");
        }

        [Test]
        public void AnAuthoredTickSPoseIsBuiltOnceAndShared()
        {
            // An authored sinking's pose is shared as a baked one's is (SinkSchedule.pose_at):
            // asked for again, the same pose — mid-lurch and with platforms collapsed, its values
            // a fresh schedule's for that tick.
            SinkSchedule schedule = SteamerSchedule(7);
            SinkSchedule fresh = SteamerSchedule(7);
            List<int> ticks = new List<int> { 0 };
            foreach (SinkSchedule.Scheduled scheduled in All(schedule))
            {
                ticks.Add((scheduled.At + scheduled.EndsAt) / 2);
            }

            bool swung = false;
            foreach (int tick in ticks)
            {
                ShipPose pose = schedule.PoseAt(tick);
                schedule.PoseAt(tick + 1);
                Assert.That(schedule.PoseAt(tick), Is.SameAs(pose), "tick " + tick + ": the same pose again");
                ShipPose expected = fresh.PoseAt(tick);
                Assert.That(pose.Transform, Is.EqualTo(expected.Transform), "tick " + tick + ": where she stands");
                Assert.That(pose.HeelDeg, Is.EqualTo(expected.HeelDeg), "tick " + tick + ": her heel");
                Assert.That(pose.Lurch, Is.EqualTo(expected.Lurch), "tick " + tick + ": her lurch");
                Assert.That(pose.Collapsed, Is.EqualTo(expected.Collapsed), "tick " + tick + ": what has collapsed");
                Assert.That(pose.BrokenRailings, Is.EqualTo(expected.BrokenRailings), "tick " + tick + ": railings");
                swung = swung || pose.Lurch != 0.0;
            }

            Assert.That(swung, Is.True, "asked mid-lurch");
            Assert.That(schedule.PoseAt(ticks[ticks.Count - 1]).Collapsed, Is.Not.Empty, "and once collapsed");
        }

        [Test]
        public void LurchSlidesBodiesDownhill()
        {
            // The pose swings, nothing pushes: an idle body slides toward the side the lurch
            // puts down, whichever that is, and a braced one holds.
            foreach (double heel in new[] { 20.0, -20.0 })
            {
                SinkScenario lifted = Sims.Tilted(2.0, 0.0);
                MatchSim sim = Sims.Sim(
                    2, TestData.WithEvents(lifted, new List<SinkEvent> { TestData.Lurch(2.0, heel) }));
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0));
                Sims.Place(sim, 1, new Vec3(8.0, 0.0, 0.0));
                InputFrame brace = Sims.Frame(1, Vec2.Zero, InputFrame.Brace);
                Sims.Step(sim, brace, Ticks.FromSeconds(2.0));
                Assert.That(sim.State.Seats[0].Pos.Z, Is.EqualTo(0.0), "nothing moves during the telegraph");
                Sims.Step(sim, brace, Ticks.FromSeconds(3.0));
                double low = ShipPose.LowSide(heel).Y;
                Assert.That(
                    sim.State.Seats[0].Pos.Z * low, Is.GreaterThan(0.3), "heel " + heel + ": slid to the low side");
                Assert.That(
                    sim.State.Seats[1].Pos.Z, Is.EqualTo(0.0).Within(0.0001), "heel " + heel + ": the brace held");
            }
        }

        [Test]
        public void CollapseDropsTheBodiesOnIt()
        {
            ShipLayout layout = TestData.Layout("steamer");
            BrawlRules rules = TestData.Rules();
            SinkScenario scenario = TestData.WithEvents(
                TestData.Calm(), new List<SinkEvent> { TestData.Collapse(2.0, "bridge", 1.0) });
            MatchSim sim = Sims.Sim(3, scenario, layout);
            int bridge = TestData.PlatformNamed(layout, "bridge");
            int boatDeck = TestData.PlatformNamed(layout, "boat deck");
            Sims.Place(sim, 0, new Vec3(-2.5, 4.7, 0.0));
            Sims.Place(sim, 1, new Vec3(-2.5, 2.5, 0.6));
            Sims.Place(sim, 2, new Vec3(-17.0, 1.2, 0.0));
            Assert.That(sim.State.Seats[0].Surface, Is.EqualTo(bridge));
            int falls = Ticks.FromSeconds(2.0);
            List<SimEvent> before = Sims.Step(sim, falls);
            Assert.That(
                Kinds(before), Has.No.Member(SimEvent.EventKind.Fell), "the bridge stands through its warning");
            Assert.That(Kinds(before), Has.Member(SimEvent.EventKind.PlatformCollapsing));
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(
                Kinds(events).GetRange(0, 2),
                Is.EqualTo(new List<SimEvent.EventKind> { SimEvent.EventKind.PlatformCollapsed, SimEvent.EventKind.Fell }));
            Assert.That(events[1].Seat, Is.EqualTo(0), "the body on the bridge falls");
            Assert.That(sim.State.Seats[0].Body, Is.EqualTo(PlayerState.PlayerBody.Airborne));
            Assert.That(
                sim.Surfaces.Under(new Vec3(-2.5, 4.7, 0.0).Held(), rules.StepHeight), Is.EqualTo(Surfaces.None));

            // The wheelhouse walls stood flush under the roof; their tops went with it.
            Assert.That(
                sim.Surfaces.Under(new Vec3(-3.9, 4.7, 0.0).Held(), rules.StepHeight), Is.EqualTo(Surfaces.None));
            SimEvent? landed = null;
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                foreach (SimEvent simEvent in Sims.Step(sim))
                {
                    if (simEvent.Kind == SimEvent.EventKind.Landed)
                    {
                        landed = simEvent;
                    }
                }
            }

            Assert.That(landed, Is.Not.Null, "it lands");
            Assert.That(landed!.Surface, Is.EqualTo(boatDeck), "on the wheelhouse floor beneath");
            Assert.That(landed.StaggerTicks, Is.EqualTo(Ticks.FromSeconds(2.2 * rules.FallStaggerPerM)));
            Assert.That(layout.RoomAt(sim.State.Seats[0].Pos, rules.StepHeight), Is.EqualTo(Wheelhouse(layout)));
            Assert.That(sim.State.Seats[0].IsOut(), Is.False);
            Assert.That(sim.State.Seats[1].Pos.Y, Is.EqualTo(2.5), "the one inside stays on its floor");
            Assert.That(sim.State.Seats[1].IsOut(), Is.False);
        }

        private static int Wheelhouse(ShipLayout layout)
        {
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                if (layout.Rooms[index].Name == "wheelhouse")
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// Steps a sim with an empty frame until a seat is grounded again; returns the highest
        /// its feet went.
        /// </summary>
        private static double Land(MatchSim sim, int seat)
        {
            PlayerState player = sim.State.Seats[seat];
            double apex = player.Pos.Y;
            int ticks = 0;
            while (player.Body == PlayerState.PlayerBody.Airborne && ticks < 2 * Ticks.Rate)
            {
                Sims.Step(sim);
                apex = SimMath.Max(apex, player.Pos.Y);
                ticks += 1;
            }

            return apex;
        }

        [Test]
        public void ACollapsedRoofNoLongerCapsAJump()
        {
            ShipLayout layout = TestData.Layout("steamer");
            BrawlRules rules = TestData.Rules();
            SinkScenario scenario = TestData.WithEvents(
                TestData.Calm(), new List<SinkEvent> { TestData.Collapse(1.0, "bridge", 0.5) });
            MatchSim sim = Sims.Sim(1, scenario, layout);
            Sims.Place(sim, 0, new Vec3(-2.5, 2.5, 0.0));
            Sims.Step(sim, 2 * Ticks.Rate);
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump));
            double apex = Land(sim, 0);
            Assert.That(apex, Is.EqualTo(2.5 + rules.JumpHeight).Within(0.02), "a full jump: no roof overhead");
            Assert.That(sim.State.Seats[0].Pos.Y, Is.EqualTo(2.5), "back on the wheelhouse floor");
        }

        [Test]
        public void AJumperInTheAirAsTheBridgeGoesLandsInTheWheelhouse()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario scenario = TestData.WithEvents(
                TestData.Calm(), new List<SinkEvent> { TestData.Collapse(2.0, "bridge", 1.0) });
            MatchSim sim = Sims.Sim(1, scenario, layout);
            Sims.Place(sim, 0, new Vec3(-2.5, 4.7, 0.0));
            PlayerState jumper = sim.State.Seats[0];
            Sims.Step(sim, Ticks.FromSeconds(2.0) - 3);
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump));
            Sims.Step(sim, Sims.Frame(0), 2);
            Assert.That(jumper.Body, Is.EqualTo(PlayerState.PlayerBody.Airborne), "in the air as the bridge goes");
            Assert.That(jumper.Vel.Y, Is.GreaterThan(0.0), "still rising");
            SimEvent? landed = null;
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                foreach (SimEvent simEvent in Sims.Step(sim))
                {
                    if (simEvent.Kind == SimEvent.EventKind.Landed)
                    {
                        landed = simEvent;
                    }
                }
            }

            Assert.That(landed, Is.Not.Null, "it lands");
            Assert.That(landed!.Surface, Is.EqualTo(TestData.PlatformNamed(layout, "boat deck")));
            Assert.That(jumper.Pos.Y, Is.EqualTo(2.5), "on the wheelhouse floor");
            Assert.That(layout.RoomAt(jumper.Pos, TestData.Rules().StepHeight), Is.EqualTo(Wheelhouse(layout)));
            Assert.That(jumper.IsOut(), Is.False);
        }

        [Test]
        public void AJumpInALurchKeepsTheDownhillPull()
        {
            // Mid-swing, past the grip angle: a body that jumps is pulled toward the low side
            // all the way through the air, as on any steep deck.
            foreach (double heel in new[] { 20.0, -20.0 })
            {
                SinkScenario lifted = Sims.Tilted(2.0, 0.0);
                MatchSim sim = Sims.Sim(
                    1, TestData.WithEvents(lifted, new List<SinkEvent> { TestData.Lurch(2.0, heel) }));
                Sims.Place(sim, 0, new Vec3(0.0, 0.0, 0.0));
                InputFrame brace = Sims.Frame(0, Vec2.Zero, InputFrame.Brace);
                Sims.Step(sim, brace, Ticks.FromSeconds(3.2));
                PlayerState jumper = sim.State.Seats[0];
                double low = ShipPose.LowSide(heel).Y;
                double tookOff = jumper.Pos.Z;
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump));
                Assert.That(
                    jumper.Body, Is.EqualTo(PlayerState.PlayerBody.Airborne), "heel " + heel + ": off the deck");
                Land(sim, 0);
                Assert.That(
                    (jumper.Pos.Z - tookOff) * low, Is.GreaterThan(0.05), "heel " + heel + ": came down downhill");
                Assert.That(jumper.Vel.Z * low, Is.GreaterThan(0.0), "heel " + heel + ": still sliding that way");
            }
        }

        [Test]
        public void BodyFrozenOnACollapseFallsWhenItsStopEnds()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario scenario = TestData.WithEvents(
                TestData.Calm(), new List<SinkEvent> { TestData.Collapse(1.0, "bridge", 0.5) });
            MatchSim sim = Sims.Sim(2, scenario, layout);
            Sims.Place(sim, 0, new Vec3(-2.5, 4.7, 0.0));
            Sims.Place(sim, 1, new Vec3(-17.0, 1.2, 0.0));
            Sims.Step(sim, Ticks.Rate);
            PlayerState frozen = sim.State.Seats[0];
            frozen.Hitstop = 3;
            frozen.HeldVel = new Vec3(0.5, 0.0, 0.0);
            Sims.Step(sim);
            Assert.That(frozen.Body, Is.EqualTo(PlayerState.PlayerBody.Airborne), "off the deck as it goes");
            Sims.Step(sim);
            Assert.That(frozen.Pos.Y, Is.EqualTo(4.7).Within(0.0001), "held where it stood while the stop runs");
            Sims.Step(sim, 2);
            Assert.That(frozen.IsFrozen(), Is.False);
            Sims.Step(sim);
            Assert.That(frozen.Pos.Y, Is.LessThan(4.69), "falling once it ends");
            Assert.That(frozen.Vel.X, Is.GreaterThan(0.0), "with the velocity it held");
        }

        [Test]
        public void FailedRailingStopsHolding()
        {
            ShipLayout deck = TestData.Layout("flat_deck");
            SinkEvent fail = new SinkEvent();
            fail.Kind = SinkEvent.EventKind.RailingFail;
            fail.At = 1.0;
            fail.Railing = 0;
            MatchSim sim = Sims.Sim(2, TestData.WithEvents(TestData.Calm(), new List<SinkEvent> { fail }), deck);
            ShipRailing railing = deck.Railings[0];
            Vec2 onIt = ((railing.From + railing.To).Held() * 0.5).Held();
            Vec3 near = new Vec3(onIt.X, 0.0, onIt.Y + 0.3).Held();
            BrawlRules rules = TestData.Rules();
            Assert.That(
                sim.Surfaces.RailContacts(near, rules.BodyRadius, 0, rules.StepHeight, rules.RailingHeight),
                Is.Not.Empty);
            List<SimEvent> events = Sims.Step(sim, Ticks.Rate + 1);
            Assert.That(Kinds(events), Has.Member(SimEvent.EventKind.RailingBroke));
            Assert.That(
                sim.Surfaces.RailContacts(near, rules.BodyRadius, 0, rules.StepHeight, rules.RailingHeight),
                Is.Empty,
                "gone");
            ShipRailing other = deck.Railings[1];
            Vec2 byOther = ((other.From + other.To).Held() * 0.5).Held();
            Assert.That(
                sim.Surfaces.RailContacts(
                    new Vec3(byOther.X, 0.0, byOther.Y + 0.3).Held(), 0.4, 0, rules.StepHeight, rules.RailingHeight),
                Is.Not.Empty,
                "the others hold");
        }

        [Test]
        public void TheColdSettlesSwimmersOnceEverySurfaceIsUnder()
        {
            BrawlRules rules = TestData.Rules();

            // Three swimmers over a deck sunk far under: the lone warmest wins, and the others
            // place by the cold they have left, all on the one tick the cold settles it.
            double[][] under = { new[] { 0.0, 20.0, 0.0, 0.0 } };
            MatchSim sim = Sims.SimOver(3, TestData.ScenarioOf(under));
            for (int seat = 0; seat < 3; seat++)
            {
                Sims.Swim(sim, seat, new Vec3(-6.0 + (6.0 * seat), 0.0, 0.0));
            }

            sim.State.Seats[1].Cold = rules.ColdMeter - 0.5;
            sim.State.Seats[2].Cold = rules.ColdMeter - 1.0;
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(sim.IsOver(), Is.True);
            Assert.That(events[events.Count - 1].Kind, Is.EqualTo(SimEvent.EventKind.MatchEnded));
            Assert.That(events[events.Count - 1].Seat, Is.EqualTo(0), "the lone warmest wins");
            foreach (int seat in new[] { 1, 2 })
            {
                PlayerState player = sim.State.Seats[seat];
                Assert.That(player.OutTick, Is.EqualTo(0));
                Assert.That(player.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            }

            Assert.That(
                new[] { sim.State.Seats[1].Place, sim.State.Seats[2].Place },
                Is.EqualTo(new[] { 2, 3 }),
                "warmer places higher");

            // Two swimmers as warm as each other and warmer than the third: a draw.
            MatchSim tied = Sims.Sim(3, TestData.ScenarioOf(under));
            for (int seat = 0; seat < 3; seat++)
            {
                Sims.Swim(tied, seat, new Vec3(-6.0 + (6.0 * seat), 0.0, 0.0));
            }

            tied.State.Seats[2].Cold = rules.ColdMeter - 1.0;
            List<SimEvent> ended = Sims.Step(tied);
            Assert.That(tied.IsOver(), Is.True);
            Assert.That(ended[ended.Count - 1].Seat, Is.EqualTo(-1), "a tie for the warmest is the sea's");
            List<int> places = tied.State.Seats.ConvertAll(player => player.Place);
            Assert.That(places, Is.EqualTo(new List<int> { 1, 1, 3 }));

            // One still on a deck that stands: nothing settles it.
            MatchSim standing = Sims.Sim(3, TestData.Calm());
            Sims.Swim(standing, 1, new Vec3(0.0, 0.0, 8.0));
            Sims.Swim(standing, 2, new Vec3(0.0, 0.0, -8.0));
            Sims.Step(standing);
            Assert.That(standing.IsOver(), Is.False, "no cap: the deck's seat is still in");
        }

        [Test]
        public void AClimbWhoseDeckCollapsesDropsTheClimberBackIn()
        {
            // The sea 0.4 m under the steamer's bridge, which goes while a swimmer beside it is
            // climbing onto it: it lets go, back into the sea.
            ShipLayout layout = TestData.Layout("steamer");
            BrawlRules rules = TestData.Rules();
            double sea = 4.7 - 0.4;
            SinkScenario sinking = TestData.WithEvents(
                TestData.ScenarioOf(new[] { new[] { 0.0, layout.Freeboard + sea, 0.0, 0.0 } }),
                new List<SinkEvent> { TestData.Collapse(0.3, "bridge", 0.2) });
            MatchSim sim = Sims.Sim(1, sinking, layout);
            Sims.Swim(sim, 0, new Vec3(-2.5, 0.0, 1.5 + rules.BodyRadius + 0.2));
            PlayerState climber = sim.State.Seats[0];
            InputFrame press = Sims.Frame(0, new Vec2(0.0, -1.0));
            Sims.Step(sim, press, 2);
            Assert.That(climber.IsClimbing(), Is.True, "it started up onto the bridge");
            List<SimEvent> events = Sims.Step(sim, press, Ticks.Rate);
            List<SimEvent.EventKind> kinds = Kinds(events);
            Assert.That(kinds, Has.Member(SimEvent.EventKind.PlatformCollapsed), "the bridge went");
            Assert.That(kinds, Has.No.Member(SimEvent.EventKind.ClimbedOut), "it never stood on it");
            Assert.That(climber.IsClimbing(), Is.False);
            Assert.That(climber.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "back in the sea");
            Assert.That(climber.Pos.Y, Is.LessThan(sea), "under the surface's height, afloat");
            Assert.That(climber.IsOut(), Is.False);
        }

        /// <summary>
        /// Resumed from a snapshot taken in a lurch's telegraph, mid-lurch, on the collapse tick
        /// and as the bodies fall, a match steps on exactly as the one it came from (D5):
        /// nothing of the sinking is in a snapshot, and none of it has to be.
        /// </summary>
        [Test]
        public void ContinuesAcrossALurchAndACollapse()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario scenario = TestData.WithEvents(
                Sims.Tilted(3.0, 0.0),
                new List<SinkEvent> { TestData.Lurch(1.0, 18.0), TestData.Collapse(3.0, "bridge", 1.0) });
            MatchConfig config = TestData.Config(4, scenario, 3, layout);
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, new Vec3(-2.5, 4.7, 0.0));
            Sims.Place(sim, 1, new Vec3(-3.0, 4.7, 1.0));
            Sims.Place(sim, 2, new Vec3(-4.0, 2.5, 2.5));
            Sims.Place(sim, 3, new Vec3(-2.5, 2.5, 0.5));
            InputFrame?[] walk =
            {
                Sims.Frame(0, Vec2.Zero, 0, 0.0),
                Sims.Frame(1, Vec2.Left, 0, 180.0),
                Sims.Frame(2, Vec2.Up, 0, 270.0),
                Sims.Frame(3, Vec2.Zero, InputFrame.Brace, 0.0),
            };
            List<Dictionary<string, object>> snapshots = new List<Dictionary<string, object>> { sim.Snapshot() };
            for (int tick = 0; tick < 5 * Ticks.Rate; tick++)
            {
                sim.Step(walk);
                snapshots.Add(sim.Snapshot());
            }

            SinkSchedule schedule = sim.Schedule;
            SinkSchedule.Scheduled lurch = All(schedule)[0];
            SinkSchedule.Scheduled going = All(schedule)[1];
            string[] labels = { "telegraph", "mid-lurch", "collapse tick", "falling" };
            int[] starts = { lurch.WarnedAt + 5, (lurch.At + lurch.EndsAt) / 2, going.At, going.At + 2 };
            for (int index = 0; index < labels.Length; index++)
            {
                string label = labels[index];
                int start = starts[index];
                Assert.That((int)snapshots[start]["tick"], Is.EqualTo(start));
                MatchSim resumed = MatchSim.FromSnapshot(snapshots[start], config);
                if (start >= going.At)
                {
                    // Asked before its first step — a client drawing what it resumed — the ship
                    // already stands as the pose says.
                    Assert.That(
                        resumed.Surfaces.Under(new Vec3(-2.5, 4.7, 0.0).Held(), TestData.Rules().StepHeight),
                        Is.EqualTo(Surfaces.None),
                        label + ": resumed without the bridge");
                }

                for (int tick = start; tick < SimMath.Min(start + Ticks.Rate, snapshots.Count - 1); tick++)
                {
                    resumed.Step(walk);
                    bool same = Snapshots.Same(resumed.Snapshot(), snapshots[tick + 1]);
                    Assert.That(same, Is.True, label + ", tick " + (tick + 1));
                    if (!same)
                    {
                        return;
                    }
                }
            }

            bool fell = false;
            foreach (Dictionary<string, object> snapshot in snapshots)
            {
                fell = fell || (int)Snapshots.Seats(snapshot)[0]["state"] == (int)PlayerState.PlayerBody.Airborne;
            }

            Assert.That(fell, Is.True, "the bridge's body fell within the window");
        }
    }
}
