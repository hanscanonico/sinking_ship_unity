using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_lifebuoys.gd, test for test. Lifebuoys
    /// (#273): hung on her side railings at the start, taken by a Grab press, carried at a
    /// cost, knocked loose only by a charged shove, and in the sea a slower cold drain — never
    /// none. Nothing brings one back once it is lost.
    /// </summary>
    public class LifebuoysTests
    {
        private const int Grab = InputFrame.Grab;
        private const int Shove = InputFrame.Shove;
        private const int Brace = InputFrame.Brace;

        /// <summary>The flat deck's port railing span aft of its gap, and where along it a ring hangs.</summary>
        private const int Span = 0;
        private static readonly Vec3 Station = new Vec3(-6.0, 0.0, -4.0);

        private static PropKind Ring()
        {
            return new PropKinds(TestData.Root).Named("lifebuoy")!;
        }

        private static void Near(Vec3 got, Vec3 expected, double within, string what)
        {
            Assert.That(got.X, Is.EqualTo(expected.X).Within(within), what);
            Assert.That(got.Y, Is.EqualTo(expected.Y).Within(within), what);
            Assert.That(got.Z, Is.EqualTo(expected.Z).Within(within), what);
        }

        /// <summary>The flat deck — its one platform called "deck" — with a ring hung at Station on Span.</summary>
        private static ShipLayout HungDeck()
        {
            ShipLayout layout = TestData.Crated(new List<ShipProp> { TestData.Lifebuoy(Station, Span) });
            ShipPlatform deck = layout.Platforms[0].Copy();
            deck.Name = "deck";
            layout.Platforms = new List<ShipPlatform> { deck };
            return layout;
        }

        private static MatchSim Sim(int seats, SinkScenario? sinking = null)
        {
            return Sims.Sim(seats, sinking, HungDeck());
        }

        private static InputFrame Grabbing(int seat)
        {
            return Sims.Frame(seat, Vec2.Zero, Grab);
        }

        [Test]
        public void ARingHangsOnItsSpanUntilAGrabTakesItOff()
        {
            MatchSim sim = Sim(1, Sims.Tilted(0.0, 30.0));
            PropState ring = sim.State.Props[0];
            Assert.That(ring.Body, Is.EqualTo(PropState.PropBody.Hung), "hung from the start");
            Sims.Place(sim, 0, new Vec3(-6.0, 0.0, -3.4), -90.0);
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Brace), Ticks.Rate);
            Assert.That(ring.Pos, Is.EqualTo(Station), "her list does not move a hung ring");
            Assert.That(ring.Body, Is.EqualTo(PropState.PropBody.Hung));
            Sims.Step(sim, Grabbing(0));
            Assert.That(ring.Holder, Is.EqualTo(0), "taken off its span from the deck");
        }

        [Test]
        public void AHungRingGoesIntoTheSeaWithItsSpan()
        {
            SinkEvent failing = new SinkEvent();
            failing.Kind = SinkEvent.EventKind.RailingFail;
            failing.At = 1.0;
            failing.Railing = Span;
            SinkEvent other = new SinkEvent();
            other.Kind = SinkEvent.EventKind.RailingFail;
            other.At = 0.5;
            other.Railing = Span + 1;
            SinkScenario[] sinkings =
            {
                TestData.WithEvents(TestData.Calm(), new List<SinkEvent> { other, failing }),
                TestData.WithEvents(TestData.Calm(), new List<SinkEvent> { TestData.Collapse(1.0, "deck") }),
            };
            string[] cases = { "the sinking fails it", "its deck collapses" };
            for (int index = 0; index < cases.Length; index++)
            {
                MatchSim sim = Sim(1, sinkings[index]);
                Sims.Place(sim, 0, new Vec3(10.0, 0.0, 0.0));
                List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(1.0) - 1);
                Assert.That(sim.State.Props[0].Body, Is.EqualTo(PropState.PropBody.Hung), cases[index] + ": not before");
                events = Sims.Step(sim, 2);
                Assert.That(sim.State.Props[0].Body, Is.EqualTo(PropState.PropBody.Lost), cases[index]);
                Assert.That(Sims.Of(events, SimEvent.EventKind.PropLost).Count, Is.EqualTo(1), cases[index]);
            }

            MatchSim broken = Sim(1);
            Sims.Place(broken, 0, new Vec3(10.0, 0.0, 0.0));
            broken.State.RailingHp[Span] = 0.0;
            Sims.Step(broken);
            Assert.That(broken.State.Props[0].Body, Is.EqualTo(PropState.PropBody.Lost), "the match breaks it");
        }

        /// <summary>So many seats on the flat deck, seat 0 holding a ring taken at the start.</summary>
        private static MatchSim Carrying(int seats)
        {
            MatchSim sim = Sims.Sim(
                seats, null, TestData.Crated(new List<ShipProp> { TestData.Lifebuoy(new Vec3(1.0, 0.0, 0.0)) }));
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Step(sim, Grabbing(0));
            Sims.Step(sim, Sims.Frame(0));
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(0), "set up holding its ring");
            return sim;
        }

        [Test]
        public void CarryingARingSlowsTheWalk()
        {
            MatchSim sim = Carrying(1);
            Sims.Step(sim, Sims.Frame(0, Vec2.Right), Ticks.Rate);
            double walk = new Vec2(sim.State.Seats[0].Vel.X, sim.State.Seats[0].Vel.Z).Held().Length();
            Assert.That(walk, Is.EqualTo(Ring().CarryWalk).Within(0.001), "at carry_walk");
            Assert.That(walk, Is.LessThan(TestData.Rules().WalkSpeed));
            Near(sim.State.Props[0].Pos, sim.State.Seats[0].Pos, 0.001, "the ring rides at its holder");
        }

        [Test]
        public void CarryingARingBarsTheBraceAndTheChargeButKeepsTheQuickShove()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Carrying(1);
            PlayerState player = sim.State.Seats[0];
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Brace), 5);
            Assert.That(player.Bracing, Is.False, "no brace");
            Sims.Step(sim, Sims.Frame(0));
            double stamina = player.Stamina;
            bool fired = false;
            int ticks = Ticks.FromSeconds(rules.ChargeFull) + 2;
            for (int tick = 0; tick < ticks; tick++)
            {
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Shove));
                Assert.That(player.Action, Is.Not.EqualTo(PlayerState.PlayerAction.Charge), "no charge");
                fired = fired || player.Action == PlayerState.PlayerAction.Active;
            }

            Assert.That(fired, Is.True, "held, its shove goes off quick");
            Assert.That(player.Stamina, Is.EqualTo(stamina), "and costs nothing");
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump));
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Airborne), "a jump is kept");
        }

        /// <summary>
        /// Seat 1 shoves seat 0, who holds a ring and stands in front of it, with so many ticks
        /// of the shove held; returns the tick's events of the shove landing on.
        /// </summary>
        private static List<SimEvent> ShovedFor(MatchSim sim, int ticks)
        {
            Sims.Place(sim, 1, new Vec3(-1.5, 0.0, 0.0), 0.0);
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < ticks; tick++)
            {
                events.AddRange(Sims.Step(sim, Sims.Frame(1, Vec2.Zero, Shove)));
            }

            events.AddRange(Sims.Step(sim, Sims.Frame(1), Ticks.Rate));
            return events;
        }

        [Test]
        public void AChargedShoveKnocksARingLooseAtItsHoldersFeet()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Carrying(2);
            Vec3 feet = sim.State.Seats[0].Pos;
            List<SimEvent> events = ShovedFor(sim, Ticks.FromSeconds(rules.ChargeFull));
            Assert.That(Sims.Of(events, SimEvent.EventKind.ShoveLanded).Count, Is.EqualTo(1), "the charge lands");
            PropState ring = sim.State.Props[0];
            Assert.That(ring.Holder, Is.EqualTo(-1), "out of its hands");
            Assert.That(ring.Body, Is.EqualTo(PropState.PropBody.Grounded), "onto the deck");
            Near(ring.Pos, feet, 0.001, "at its feet");
            List<SimEvent> loose = Sims.Of(events, SimEvent.EventKind.KnockedLoose);
            Assert.That(loose.Count, Is.EqualTo(1));
            Assert.That(loose[0].Seat, Is.EqualTo(0));
            Assert.That(loose[0].Prop, Is.EqualTo(0));
            Assert.That(loose[0].Credit, Is.EqualTo(1));
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropLetGo), Is.Empty, "knocked, not let go");
            Sims.Place(sim, 1, feet - new Vec3(0.8, 0.0, 0.0), 0.0);
            Sims.Step(sim, Grabbing(1));
            Assert.That(ring.Holder, Is.EqualTo(1), "and the shover takes it");
        }

        [Test]
        public void AQuickShoveNeverKnocksARingLoose()
        {
            MatchSim sim = Carrying(2);
            List<SimEvent> events = ShovedFor(sim, 1);
            Assert.That(Sims.Of(events, SimEvent.EventKind.ShoveLanded).Count, Is.EqualTo(1), "the tap lands");
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(0), "and the ring stays held");
            Assert.That(Sims.Of(events, SimEvent.EventKind.KnockedLoose), Is.Empty);
        }

        /// <summary>
        /// Seat 0 swimming off the flat deck's starboard side, a freeboard out of the sea, at z
        /// with a ring in its hands.
        /// </summary>
        private static MatchSim AfloatWithARing(double freeboard, double z = 6.0)
        {
            ShipLayout layout = TestData.Crated(
                new List<ShipProp> { TestData.Lifebuoy(new Vec3(0.0, 0.0, 0.0)) }, Sims.LowDeck(freeboard));
            MatchSim sim = Sims.Sim(1, null, layout);
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, z), 90.0);
            Sims.Hand(sim, 0, 0);
            return sim;
        }

        [Test]
        public void ARingInTheSeaSlowsTheColdButNeverStopsIt()
        {
            BrawlRules rules = TestData.Rules();
            double rate = Ring().SeaColdRate;
            Assert.That(rate, Is.GreaterThan(0.0), "never none: every match still ends");
            MatchSim sim = AfloatWithARing(3.0);
            PlayerState swimmer = sim.State.Seats[0];
            Sims.Step(sim, Ticks.Rate);
            Assert.That(rules.ColdMeter - swimmer.Cold, Is.EqualTo(rate).Within(0.0001), "a second costs rate");
            int lasts = Ticks.FromSeconds(rules.ColdMeter / rate);
            List<SimEvent> events = Sims.Step(sim, lasts);
            Assert.That(swimmer.IsOut(), Is.True, "the cold takes it in the end");
            PropState ring = sim.State.Props[0];
            Assert.That(ring.Body, Is.EqualTo(PropState.PropBody.Lost), "and its ring with it");
            Assert.That(ring.Holder, Is.EqualTo(-1));
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropLost).Count, Is.EqualTo(1));
        }

        [Test]
        public void ARingInTrappedAirDrainsAtTheLowerRateNotBoth()
        {
            ShipLayout layout = TestData.Layout("steamer");
            layout.Props.Add(TestData.Lifebuoy(new Vec3(13.5, 0.0, 0.0)));
            MatchSim sim = Sims.Sim(2, null, layout);
            double[] full = { 1.0 };
            Dictionary<string, double[]> flooded = new Dictionary<string, double[]>
            {
                { "hold", full },
                { "hold_bilge", full },
                { "hold_wing_p", full },
                { "hold_wing_s", full },
                { "forepeak", full },
                { "hold_fwd_top", new[] { 0.2, 0.8 } },
                { "engine_room", new[] { -1.0 } },
            };
            HeldPose.Hold(sim, HeldPose.Flooded(layout, 1.0, flooded));
            Sims.Place(sim, 1, new Vec3(-2.5, 4.7, 0.0));
            Sims.Swim(sim, 0, new Vec3(13.5, 0.0, 0.0));
            Sims.Hand(sim, 0, layout.Props.Count - 1);
            PlayerState swimmer = sim.State.Seats[0];
            Sims.Step(sim, Ticks.Rate);
            BrawlRules rules = TestData.Rules();
            Vec3 head = (swimmer.Pos + (Vec3.Up * rules.HeadHeight())).Held();
            Assert.That(sim.Pose().InPocket(head), Is.True, "its head in the trapped air");
            double lower = SimMath.Min(rules.PocketColdRate, Ring().SeaColdRate);
            Assert.That(rules.ColdMeter - swimmer.Cold, Is.EqualTo(lower).Within(0.0001), "the lower of the two");
        }

        [Test]
        public void ARingIsKeptThroughAClimbOut()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = AfloatWithARing(rules.ClimbReach * 0.5, 4.3);
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, new Vec2(0.0, -1.0)), Ticks.Rate);
            Assert.That(Sims.Of(events, SimEvent.EventKind.ClimbedOut).Count, Is.EqualTo(1), "it climbs out");
            Assert.That(sim.State.Seats[0].Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(0), "its ring still in its hands");
        }

        [Test]
        public void ARingLetGoInTheSeaIsLost()
        {
            MatchSim sim = AfloatWithARing(3.0);
            List<SimEvent> events = Sims.Step(sim, Grabbing(0), 2);
            Assert.That(sim.State.Props[0].Body, Is.EqualTo(PropState.PropBody.Lost));
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropLost).Count, Is.EqualTo(1));
        }

        /// <summary>The frames of the continuation test's plan on a tick.</summary>
        private static Dictionary<int, InputFrame> Plan(int tick)
        {
            if (tick == 0)
            {
                return Sims.Frames(Grabbing(0));
            }

            if (tick < 4)
            {
                return Sims.Frames(Sims.Frame(0, (Vec2.Right * 0.3).Held()));
            }

            if (tick < 4 + Ticks.FromSeconds(TestData.Rules().ChargeFull))
            {
                return Sims.Frames(Sims.Frame(1, (Vec2.Right * 0.3).Held(), Shove));
            }

            return Sims.Frames(Sims.Frame(1, Vec2.Right), Sims.Frame(0, Vec2.Left));
        }

        /// <summary>
        /// A match resumed from its own snapshot (D5) — mid-carry, a ring knocked loose, a ring
        /// in the sea — plays on as the match it was taken from: the same snapshot every tick.
        /// </summary>
        [Test]
        public void AMatchWithRingsInPlayContinuesFromItsSnapshot()
        {
            List<ShipProp> props = new List<ShipProp>
            {
                TestData.Lifebuoy(new Vec3(1.0, 0.0, 0.0)),
                TestData.Lifebuoy(Station, Span),
                TestData.Lifebuoy(new Vec3(0.0, 0.0, 0.0)),
            };
            ShipLayout layout = TestData.Crated(props, Sims.LowDeck(3.0));
            MatchSim sim = Sims.Sim(3, null, layout);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3(-1.5, 0.0, 0.0), 0.0);
            Sims.Swim(sim, 2, new Vec3(0.0, 0.0, 6.0));
            Sims.Hand(sim, 2, 2);
            int ticks = 3 * Ticks.Rate;
            MatchSim? resumed = null;
            HashSet<SimEvent.EventKind> seen = new HashSet<SimEvent.EventKind>();
            for (int tick = 0; tick < ticks; tick++)
            {
                if (tick % 5 == 2)
                {
                    resumed = MatchSim.FromSnapshot(sim.Snapshot(), sim.Config);
                }

                Dictionary<int, InputFrame> frames = Plan(tick);
                Sims.Step(sim, frames);
                foreach (SimEvent simEvent in sim.State.Events)
                {
                    seen.Add(simEvent.Kind);
                }

                if (resumed != null)
                {
                    Sims.Step(resumed, frames);
                    Assert.That(
                        SnapshotDigest.Quantized(resumed.Snapshot()),
                        Is.EqualTo(SnapshotDigest.Quantized(sim.Snapshot())),
                        "tick " + tick);
                }
            }

            foreach (SimEvent.EventKind kind in new[] { SimEvent.EventKind.PropGrabbed, SimEvent.EventKind.KnockedLoose })
            {
                Assert.That(seen.Contains(kind), Is.True, "the match played " + kind);
            }
        }

        /// <summary>`make match` tells a ring's hands (#273): taken, knocked loose by whom, let go.</summary>
        [Test]
        public void TheTranscriptTellsWhoTookARingAndWhoKnockedItLoose()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Carrying(2);
            MatchTranscript told = new MatchTranscript();
            told.Add(ShovedFor(sim, Ticks.FromSeconds(rules.ChargeFull)));
            Sims.Place(sim, 1, sim.State.Props[0].Pos - new Vec3(0.8, 0.0, 0.0), 0.0);
            told.Add(Sims.Step(sim, Grabbing(1)));
            Sims.Step(sim, Sims.Frame(1));
            told.Add(Sims.Step(sim, Grabbing(1)));
            string text = told.Text();
            Assert.That(text, Does.Contain("seat 0's prop 0 knocked loose by seat 1"));
            Assert.That(text, Does.Contain("seat 1 grabs prop 0"));
            Assert.That(text, Does.Contain("seat 1 lets go of prop 0"));
        }

        /// <summary>
        /// A ring loose on a deck the water rises over floats as a crate does, but rides in the
        /// water no deeper than half its own height: crate_draft is deeper than a ring is tall.
        /// </summary>
        [Test]
        public void ALooseRingFloatsAtTheWaterOnAFloodingDeck()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout deck = Sims.LowDeck(0.5);
            SinkScenario rising = TestData.ScenarioOf(
                new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 2.0, 1.0, 0.0, 0.0 } });
            ShipLayout layout = TestData.Crated(
                new List<ShipProp> { TestData.Lifebuoy(new Vec3(-5.0, 0.0, 0.0)) }, deck);
            MatchSim sim = Sims.Sim(1, rising, layout);
            Sims.Place(sim, 0, new Vec3(10.0, 0.0, 0.0));
            PropState ring = sim.State.Props[0];
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(2.5));
            Assert.That(ring.Body, Is.EqualTo(PropState.PropBody.Floating), "lifted off the deck");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropAfloat).Count, Is.EqualTo(1));
            double water = sim.Pose().WaterHeight(ring.Pos);
            Assert.That(water - ring.Pos.Y, Is.GreaterThan(0.0), "in the water");
            Assert.That(water - ring.Pos.Y, Is.EqualTo(Ring().Height * 0.5).Within(0.001), "half its height under");
            Assert.That(rules.CrateDraft, Is.LessThan(1.0));
        }

        /// <summary>
        /// The last swim (MatchVerdict.ByTheCold) goes to the most cold left: with every deck
        /// under, two swimmers on meters alike, the one holding a ring — its cold coming slower
        /// — wins it.
        /// </summary>
        [Test]
        public void HoldingARingToTheEndWinsTheLastSwim()
        {
            ShipLayout layout = TestData.Crated(new List<ShipProp> { TestData.Lifebuoy(Vec3.Zero) });
            MatchSim sim = Sims.SimOver(2, TestData.ScenarioOf(new[] { new[] { 0.0, 5.0, 0.0, 0.0 } }), layout);
            Sims.Swim(sim, 0, new Vec3(-6.0, 0.0, 0.0));
            Sims.Swim(sim, 1, new Vec3(6.0, 0.0, 0.0));
            Sims.Hand(sim, 1, 0);
            for (int seat = 0; seat < 2; seat++)
            {
                sim.State.Seats[seat].Cold = 2.0;
            }

            Sims.Step(sim);
            Assert.That(sim.State.Phase, Is.EqualTo(MatchState.MatchPhase.Ended), "the last swim is over at once");
            Assert.That(sim.State.Winner(), Is.EqualTo(1), "the ring's holder has the more cold left");
            Assert.That(sim.State.Seats[0].Place, Is.EqualTo(2));
            Assert.That(sim.State.Seats[1].Place, Is.EqualTo(1));
        }
    }
}
