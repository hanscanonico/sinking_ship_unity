using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_floating_crates.gd, test for test. Crates
    /// afloat (SH10): as she heels and trims her water runs to her low side and carries a
    /// floating crate there, whatever its height in her — into her railings and walls, or off
    /// an open edge into the sea — a shove or a push sends one farther than one standing, a
    /// body may stand on its lid, and all of it is in the snapshot (D5).
    /// </summary>
    public class FloatingCratesTests
    {
        private const int Shove = InputFrame.Shove;

        /// <summary>Clear of the flat deck's railing gaps on either side.</summary>
        private const double RailedX = -8.0;

        /// <summary>Where she turns about: her centre of mass, under her deck, as a ship's is.</summary>
        private const double UnderDeck = -3.0;

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        private static ShipProp SteamerCrate()
        {
            return TestData.Layout("steamer").Props[0];
        }

        private static ShipLayout Deck()
        {
            return TestData.Layout("flat_deck");
        }

        /// <summary>
        /// The sea from the flat deck's edge rising so many metres over it in some seconds,
        /// then held.
        /// </summary>
        private static SinkScenario Rising(double metres, double seconds)
        {
            double edge = Deck().Freeboard;
            return TestData.ScenarioOf(
                new[] { new[] { 0.0, edge, 0.0, 0.0 }, new[] { seconds, edge + metres, 0.0, 0.0 } });
        }

        /// <summary>The water over a point as a sim's last step had it.</summary>
        private static double Water(MatchSim sim, Vec3 point)
        {
            return sim.Schedule.PoseAt(sim.State.Tick - 1).WaterHeight(point);
        }

        /// <summary>
        /// The flat deck carrying one crate at a point, with a roof so many metres over the
        /// deck from x -2 to 2 across her beam — none when it is not given: test data.
        /// </summary>
        private static ShipLayout Roofed(Vec3 at, double roof = -1.0)
        {
            ShipLayout layout = TestData.Crated(new List<ShipProp> { TestData.Crate(at) });
            if (roof >= 0.0)
            {
                ShipPlatform over = new ShipPlatform();
                over.Name = "roof";
                over.Area = new Rect2(-2.0, -4.0, 4.0, 8.0);
                over.Height = roof;
                layout.Platforms.Add(over);
            }

            return layout;
        }

        /// <summary>
        /// Steps a sim a tick at a time, up to so many, until its crate 0 is in a state; the
        /// events of every tick stepped.
        /// </summary>
        private static List<SimEvent> Until(MatchSim sim, PropState.PropBody body, int ticks)
        {
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < ticks; tick++)
            {
                events.AddRange(Sims.Step(sim));
                if (sim.State.Props[0].Body == body)
                {
                    break;
                }
            }

            return events;
        }

        /// <summary>
        /// Rebuilds a sim from snapshots at a start and steps it up to a second on, fed the
        /// frames of each tick; false, failing the test, when it leaves the recorded snapshots.
        /// </summary>
        private static bool Continues(
            List<Dictionary<string, object>> snapshots, int start, MatchConfig config, Func<int, InputFrame?[]> framesAt)
        {
            MatchSim resumed = MatchSim.FromSnapshot(snapshots[start], config);
            int last = SimMath.Min(Ticks.Rate, snapshots.Count - 1 - start);
            for (int offset = 1; offset < last + 1; offset++)
            {
                int tick = start + offset - 1;
                resumed.Step(framesAt(tick));
                if (!Snapshots.Same(resumed.Snapshot(), snapshots[start + offset]))
                {
                    Assert.Fail("continuation from tick " + start + " diverged at tick " + tick);
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// The sea so many metres over the flat deck from the start, held, while she heels from
        /// level to a heel and trims to a trim between two seconds about a point pivotY metres
        /// over her deck — under it, her centre of mass, unless given: test data.
        /// </summary>
        private static SinkScenario Heeling(
            double metres, double heelDeg, double from = 1.0, double to = 2.0, double pivotY = UnderDeck, double trimDeg = 0.0)
        {
            double sea = Deck().Freeboard + metres;
            SinkScenario made = TestData.ScenarioOf(
                new[]
                {
                    new[] { 0.0, sea, 0.0, 0.0 },
                    new[] { from, sea, 0.0, 0.0 },
                    new[] { to, sea, trimDeg, heelDeg },
                });
            made.Pivot = new Vec3(0.0, pivotY, 0.0);
            return made;
        }

        /// <summary>
        /// The flat deck carrying one crate at a point, the water so many metres over it and
        /// her heeling 5° to starboard over a second from one second in, about pivotY over her
        /// deck.
        /// </summary>
        private static MatchSim Drifting(Vec3 at, double metres = 0.45, double pivotY = UnderDeck)
        {
            MatchSim sim = Sims.Sim(1, Heeling(metres, 5.0, 1.0, 2.0, pivotY), Roofed(at));
            Sims.Place(sim, 0, new Vec3(-12.0, 0.0, -2.0));
            return sim;
        }

        [Test]
        public void AFloatingCrateDriftsToTheLowSideAsSheHeelsAndTheRailingHoldsIt()
        {
            ShipProp crateDef = SteamerCrate();
            double edge = Deck().Platforms[0].Area.End.Y;
            Vec3 start = new Vec3(RailedX, 0.0, edge - crateDef.Radius - 0.2).Held();
            MatchSim sim = Drifting(start);
            PropState crate = sim.State.Props[0];
            Sims.Step(sim, Ticks.Rate / 2);
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating), "afloat before she heels");
            Assert.That(
                new Vec2(crate.Pos.X, crate.Pos.Z).Held(), Is.EqualTo(new Vec2(start.X, start.Z)), "still while level");
            Sims.Step(sim, 4 * Ticks.Rate);
            Assert.That(
                crate.Body, Is.EqualTo(PropState.PropBody.Floating), "aboard, the railing between it and the sea");
            Vec2 low = ShipPose.LowSide(sim.Pose().HeelDeg);
            Assert.That(low, Is.EqualTo(new Vec2(0.0, 1.0)), "she heels to starboard");
            Assert.That(crate.Pos.Z, Is.GreaterThan(start.Z + 0.1), "her water carried it nearer her low side");
            Assert.That(
                crate.Pos.Z, Is.LessThanOrEqualTo(edge - crateDef.Radius + 0.0001), "no farther than her railing");
            Assert.That(crate.Pos.X, Is.EqualTo(start.X).Within(0.0001), "a heel moves it athwartships only");
        }

        [Test]
        public void AFloatingCrateGoesDownhillWhateverItsHeightAgainstHerTurn()
        {
            // Over her centre of mass, as on an open deck, and under where she turns, as in a
            // hold: either way her water carries it down her heel and her trim.
            Vec3 start = Vec3.Zero;
            foreach (double pivotY in new[] { UnderDeck, 12.0 })
            {
                SinkScenario scenario = Heeling(0.6, 5.0, 1.0, 2.0, pivotY, 3.0);
                MatchSim sim = Sims.Sim(1, scenario, Roofed(start));
                Sims.Place(sim, 0, new Vec3(-12.0, 0.0, -2.0));
                PropState crate = sim.State.Props[0];
                Sims.Step(sim, 3 * Ticks.Rate);
                string pivot = SimText.Fixed(pivotY, 1);
                Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating), "afloat, pivot " + pivot);
                Assert.That(crate.Pos.Z, Is.GreaterThan(start.Z + 0.1), "to starboard, she heeling so: " + pivot);
                Assert.That(crate.Pos.X, Is.GreaterThan(start.X + 0.05), "forward, she down by the head: " + pivot);
            }
        }

        [Test]
        public void AFloatingCrateHoldsItsPlaceOnAnEvenKeel()
        {
            // Level the whole time while the sea rises over her deck: nothing runs anywhere.
            double sea = Deck().Freeboard;
            SinkScenario scenario = TestData.ScenarioOf(
                new[] { new[] { 0.0, sea, 0.0, 0.0 }, new[] { 3.0, sea + 0.8, 0.0, 0.0 } });
            scenario.Pivot = new Vec3(0.0, UnderDeck, 0.0);
            Vec3 at = new Vec3(RailedX, 0.0, 0.0);
            MatchSim sim = Sims.Sim(1, scenario, Roofed(at));
            Sims.Place(sim, 0, new Vec3(-12.0, 0.0, -2.0));
            PropState crate = sim.State.Props[0];
            Until(sim, PropState.PropBody.Floating, 3 * Ticks.Rate);
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating));
            Sims.Step(sim, Ticks.Rate);
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating));
            Assert.That(
                new Vec2(crate.Pos.X, crate.Pos.Z).Held(), Is.EqualTo(new Vec2(at.X, at.Z)), "where it lifted");
            Assert.That(crate.Vel, Is.EqualTo(Vec3.Zero), "and not moving");
        }

        [Test]
        public void AFloatingCrateDriftingThroughARailingGapIsLost()
        {
            BrawlRules rules = Rules();
            ShipProp crateDef = SteamerCrate();
            Vec2 gap = Sims.RailGap(Deck().Platforms[0].Area.End.Y);
            MatchSim sim = Drifting(new Vec3(gap.X, 0.0, gap.Y - crateDef.Radius - 0.2));
            PropState crate = sim.State.Props[0];
            List<SimEvent> events = new List<SimEvent>();
            double deepest = 0.0;
            for (int tick = 0; tick < 5 * Ticks.Rate; tick++)
            {
                events.AddRange(Sims.Step(sim));
                if (crate.IsLost())
                {
                    break;
                }

                deepest = SimMath.Max(deepest, Water(sim, crate.Pos));
            }

            Assert.That(Sims.Of(events, SimEvent.EventKind.PropAfloat).Count, Is.EqualTo(1), "afloat first");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropLost).Count, Is.EqualTo(1), "then over the side");
            Assert.That(crate.Pos.Z, Is.GreaterThan(gap.Y), "lost out past her deck's edge, through the gap");
            Assert.That(deepest, Is.LessThan(rules.CrateAdriftDepth), "never swept off by the water's depth");
        }

        [Test]
        public void AShoveSendsAFloatingCrateFartherThanAStandingOne()
        {
            BrawlRules rules = Rules();
            ShipProp crateDef = SteamerCrate();

            // A quay 0.5 m over the deck aft of x -0.6, as a floating crate's walker had: the
            // shover stands on it, the crate on the deck — dry, or afloat in 0.6 m of sea.
            List<double> went = new List<double>();
            foreach (SinkScenario scenario in new[] { TestData.Calm(), Rising(0.6, 1.0) })
            {
                ShipLayout layout = Roofed(Vec3.Zero);
                ShipPlatform quay = new ShipPlatform();
                quay.Name = "quay";
                quay.Area = new Rect2(-12.0, -4.0, 11.4, 8.0);
                quay.Height = 0.5;
                layout.Platforms.Add(quay);
                MatchSim sim = Sims.Sim(1, scenario, layout);
                Sims.Place(sim, 0, new Vec3(-crateDef.Radius - rules.BodyRadius - 0.2, 0.5, 0.0));
                Sims.Step(sim, Sims.Frame(0), 2 * Ticks.Rate);
                PropState crate = sim.State.Props[0];
                double from = crate.Pos.X;
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Shove));
                Sims.Step(sim, Sims.Frame(0), 3 * Ticks.Rate);
                Assert.That(crate.ShovedBy, Is.EqualTo(0), "the shove landed");
                went.Add(crate.Pos.X - from);
            }

            Assert.That(went[0], Is.GreaterThan(0.0), "a shove moves a standing crate");
            Assert.That(
                went[1], Is.GreaterThan(went[0]), "and one afloat farther: the water drags less than the deck");
        }

        [Test]
        public void ABodyStandsOnAFloatingCrateSLidAndRisesWithIt()
        {
            ShipProp crateDef = SteamerCrate();
            MatchSim sim = Sims.Sim(1, Rising(0.9, 3.0), Roofed(Vec3.Zero));
            Sims.Place(sim, 0, new Vec3(-10.0, 0.0, 0.0));
            PropState crate = sim.State.Props[0];
            Until(sim, PropState.PropBody.Floating, 3 * Ticks.Rate);
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating));
            int lid = sim.Surfaces.Count();
            Sims.Place(sim, 0, new Vec3(0.0, crate.Pos.Y + crateDef.Height, 0.0));
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Surface, Is.EqualTo(lid), "on the floating crate's lid");
            double from = player.Pos.Y;
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating));
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "still standing");
            Assert.That(player.Surface, Is.EqualTo(lid), "on its lid");
            Assert.That(player.Pos.Y, Is.GreaterThan(from), "risen with it");
            Assert.That(
                player.Pos.Y,
                Is.EqualTo(crate.Pos.Y + crateDef.Height).Within(0.05),
                "riding its lid, a tick behind");
        }

        [Test]
        public void ADriftingCrateSurvivesSnapshotContinuation()
        {
            double edge = Deck().Platforms[0].Area.End.Y;
            MatchSim sim = Drifting(new Vec3(RailedX, 0.0, edge - SteamerCrate().Radius - 0.6));
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            List<int> drifting = new List<int>();
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                Sims.Step(sim);
                played.Add(sim.Snapshot());
                PropState crate = sim.State.Props[0];
                if (crate.Body == PropState.PropBody.Floating && crate.Vel != Vec3.Zero)
                {
                    drifting.Add(played.Count - 1);
                }
            }

            Assert.That(drifting.Count, Is.GreaterThan(2), "the crate drifts a while");
            int[] starts =
            {
                drifting[0] - 1, drifting[0], drifting[drifting.Count / 2], drifting[drifting.Count - 1],
            };
            foreach (int start in starts)
            {
                if (!Continues(played, start, sim.Config, tick => new InputFrame?[1]))
                {
                    return;
                }
            }
        }
    }
}
