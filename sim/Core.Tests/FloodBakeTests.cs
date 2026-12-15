using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core, test for test, the one-test files that hold a
    /// whole bake to the physics: test_flood_released.gd, test_flood_step_sill.gd,
    /// test_flood_full_well.gd, test_flood_step_bounds.gd, test_flood_step_shipped.gd and
    /// test_boats_useless.gd — one class here, a test each, named for its file. The first
    /// bakes the small Titanic, the reference's, to her end and is in the Slow category.
    /// </summary>
    public class FloodBakeTests
    {
        /// <summary>test_flood_released: how far a flow through a cell let go may run against its head, in metres.</summary>
        private const double Against = 0.1;

        /// <summary>
        /// test_flood_step_sill: how far apart her end at step_max and at a quarter of it may
        /// stand, as a share of the finer one's.
        /// </summary>
        private const double Apart = 0.05;

        /// <summary>
        /// test_flood_step_bounds and test_flood_step_shipped: the match hits the step is
        /// checked on, and the water under nothing a cell may hold: rounding's, in m³.
        /// </summary>
        private const int MatchSeeds = 20;

        private const double Nothing = 1e-6;

        // test_flood_full_well: a barge so broad the water in her well barely moves the sea up
        // her. The well: 20 m along her, 10 m across, its deck 0.6 m under the sea and its edges
        // 0.1 m under it, full; its freeing ports at its deck; waves cresting 0.25 m over the sea.
        private const double Broad = 1000.0;
        private const double WellLength = 20.0;
        private const double WellBreadth = 10.0;
        private const double WellDeck = -0.6;
        private const double WellEdge = -0.1;
        private const double Ports = 16.0;
        private const double Crest = 0.25;
        private const double StepSeconds = 5.0;

        /// <summary>
        /// test_flood_released.gd. Cells held together whose solve does not close (#632): in a
        /// deep plunge a group of full cells beside a squeezed pocket has slopes Newton's method
        /// cannot follow, and let go to the capped sweep its water ran up its head — 52 m of it
        /// on the small Titanic's seed 1, after_hold_fwd into electric_room at 2920 s. Solved
        /// alone in turn until they creep to their heads, then by Newton's method from there,
        /// the group closes instead. She is the reference's: the game's fleet no longer carries her.
        /// </summary>
        [Test]
        [Category("Slow")]
        [Reference]
        public void AStiffGroupLetGoRunsNoWaterUpItsHead()
        {
            ShipStructure structure = TestData.Structure("small_titanic");
            SinkScenario scenario = TestData.Scenario("small_titanic_open_sea");
            SeaPhysics sea = TestData.Sea();
            SimRng stream = SeedStreams.Derive(1, "sink");
            HitDamage damage = MustSink.Choose(structure, scenario, stream, sea).Damage!;
            damage.SeaDepth = scenario.SeaDepth;
            WatchedStepper stepper = new WatchedStepper(structure, damage, sea);
            SinkBake bake = new SinkBake(stepper, sea, scenario.BakeCap, HullBreak.Of(structure, damage, sea));
            bake.Run(SinkBake.EveryStep);
            FloodWatch watch = stepper.Watch;
            watch.Close();
            Assert.That(watch.Steps, Is.GreaterThan(0), "her bake was watched");
            Assert.That(
                watch.Worst[(int)FloodWatch.Law.Released],
                Is.LessThanOrEqualTo(Against),
                string.Join("; ", watch.Breaches(FloodWatch.Law.Released)));
        }

        /// <summary>
        /// test_flood_step_sill.gd. A cell whose surface hovers at a sill it spills over (#632):
        /// the trawler's seed 1 brings the fish hold's water to the sill of the gaps in its floor
        /// from about 250 s, the gash filling it and the engine room's door taking the rest.
        /// Swept in turn, the gaps took the gash's water on the steps it was swept first and none
        /// on the others, so at a 5 s step the bilge under it filled and she lay at her list for
        /// 1593 s, at 1.25 s she rolled over at 885 s. Held at the sill, its head solved for the
        /// step with every opening at once, her end no longer hangs on the step.
        /// </summary>
        [Test]
        public void ACellHoveringAtASillLeavesHerEndToThePhysics()
        {
            double stepMax = TestData.Sea().StepMax;
            double coarse = GoneAt(1, stepMax);
            double fine = GoneAt(1, stepMax / 4.0);
            Assert.That(fine, Is.GreaterThan(0.0), "seed 1 sinks her");
            Assert.That(
                coarse,
                Is.EqualTo(fine).Within(Apart * fine),
                string.Format(
                    CultureInfo.InvariantCulture, "gone at {0:F0} s at a {1:F2} s step, {2:F0} s at {3:F2} s", coarse,
                    stepMax, fine, stepMax / 4.0));
        }

        /// <summary>
        /// test_flood_full_well.gd. A full open well whose edges stand under the still sea is the
        /// sea's own: nothing comes over its edges (ShippedWater.ship), and the solve of its head
        /// counts nothing coming over them either — or its freeing ports pass out what that solve
        /// counted on coming in, and the well drains under the sea it stands open to (#619: the
        /// tug's towing deck, 14 cm under the sea in one step of her seed 1's bake).
        /// </summary>
        [Test]
        public void AFullWellUnderTheSeaStaysFull()
        {
            WatchedStepper stepper = WellStepper();
            FloodState state = stepper.Start();
            double full = stepper.CapacityOf(0);
            state.Water[0] = full;
            state.Heads[0] = stepper.Head(0, full);
            FloodState next = stepper.Step(state, StepSeconds);
            FloodWatch watch = stepper.Watch;
            Assert.That(
                next.Water[0], Is.GreaterThanOrEqualTo(full - SinkStepper.SurplusTolerance), "it stays full, the sea over it");
            Assert.That(next.Heads[0], Is.GreaterThanOrEqualTo(next.Sea - 1e-3), "its water stands no lower than the sea");
            watch.Close();

            // A step taken outside advance is a cut one, its breaches counted apart.
            FloodWatch.Law law = FloodWatch.Law.DownhillCut;
            Assert.That(
                watch.Counts[(int)law],
                Is.EqualTo(0),
                "its ports pass no water up its head: " + string.Join("; ", watch.Breaches(law)));
        }

        /// <summary>
        /// test_flood_step_bounds.gd. §5b.4 layer 1: the bake held to the longest step the
        /// physics takes still makes no water of nothing.
        /// </summary>
        [Test]
        public void NoCellGivesMoreThanItHoldsAtTheLongestStep()
        {
            // The stiff cells' solve can miss at a long step: its cells then go back to the capped
            // sweep, and a held cell never gives more than it holds — on twenty match hits held
            // to the longest step the physics takes, no cell's water ever goes under nothing.
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            SeaPhysics longest = TestData.HeldAt(TestData.Sea().StepMax);
            List<string> under = new List<string>();
            for (int index = 0; index < MatchSeeds; index++)
            {
                HitDamage damage = TestData.MatchHit(index + 1).Damage!;
                SinkStepper stepper = new SinkStepper(structure, damage, longest);
                FloodState state = stepper.Start();
                double least = 0.0;
                while (state.Seconds < scenario.BakeCap && state.Above > -longest.GoneDepth)
                {
                    state = stepper.Advance(state);
                    foreach (double water in state.Water)
                    {
                        least = Math.Min(least, water);
                    }
                }

                if (least < -Nothing)
                {
                    under.Add(string.Format(CultureInfo.InvariantCulture, "seed {0}: {1:F3} m³", index + 1, least));
                }
            }

            Assert.That(under, Is.Empty, "no cell under nothing at a " + longest.StepMax + " s step");
        }

        /// <summary>
        /// test_flood_step_shipped.gd. §5b.4 layer 1: the step the physics chooses sinks her as
        /// the bake held to a second does.
        /// </summary>
        [Test]
        public void TheShippedStepSinksHerAsASecondDoes()
        {
            // The step the physics chooses reaches step_max while little changes: on twenty match
            // hits she is gone within a tenth of when the bake held to a second has her gone. With
            // the failures stage off, the hits chosen under it too: a door or a wall's panel the
            // water stands just under the head of, as a list lingers, may give way at one step and
            // not the other — a threshold, which no step converges across (R21); the failures' own
            // landing is test_failures'.
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            SeaPhysics chosen = TestData.Sea();
            chosen.Failures = false;
            SeaPhysics second = TestData.HeldAt(1.0);
            second.Failures = false;
            List<string> off = new List<string>();
            for (int index = 0; index < MatchSeeds; index++)
            {
                SimRng stream = SeedStreams.Derive(index + 1, "sink");
                MustSink.Choice choice = MustSink.Choose(structure, scenario, stream, chosen);
                SinkTimeline held = SinkTimeline.Bake(
                    new SinkStepper(structure, choice.Damage!, second), second, scenario.BakeCap);
                double shipped = choice.Timeline!.GoneAt;
                if (Math.Abs(shipped - held.GoneAt) > held.GoneAt * 0.1)
                {
                    off.Add(
                        string.Format(
                            CultureInfo.InvariantCulture, "seed {0}: {1:F0} s against {2:F0} s", index + 1, shipped,
                            held.GoneAt));
                }
            }

            Assert.That(off, Is.Empty, "gone within 10% of the bake held to 1 s");
        }

        /// <summary>
        /// test_boats_useless.gd. A side's lifeboats go useless as news once (§5b.1): the ferry
        /// and the Titanic hang several boats a side, and the timeline — so the transcript and
        /// the HUD — says it once. The seed is the Godot tests' pinned "heavy_list"
        /// (tests/fixtures/pinned_seeds.tres), 130.
        /// </summary>
        [Test]
        public void ASideWithTwoBoatsIsAnnouncedUselessOnce()
        {
            // heavy_list with a second boat hung on each side, as the ferry and the Titanic hang
            // several: her high side's boats go useless together, and the timeline says so once.
            const long HeavyList = 130;
            ShipStructure structure = TestData.Structure("steamer");
            SeaPhysics sea = TestData.Sea();
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            foreach (ShipFitting fitting in new List<ShipFitting>(structure.Fittings))
            {
                if (fitting.Kind == ShipFitting.FittingKind.Lifeboat)
                {
                    ShipFitting second = fitting.Copy();
                    second.Name = fitting.Name + "_2";
                    structure.Fittings.Add(second);
                }
            }

            MustSink.Choice choice = TestData.MatchHit(HeavyList);
            SinkStepper stepper = new SinkStepper(structure, choice.Damage!, sea);
            SinkTimeline timeline = new SinkBake(stepper, sea, scenario.BakeCap).Uncompacted();
            Dictionary<string, int> told = new Dictionary<string, int>();
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Kind == SinkTimeline.EventKind.BoatsUseless)
                {
                    told[happened.Name] = (told.TryGetValue(happened.Name, out int count) ? count : 0) + 1;
                }
            }

            Assert.That(told, Is.Not.Empty, "her high side's boats go useless");
            foreach (KeyValuePair<string, int> side in told)
            {
                Assert.That(side.Value, Is.EqualTo(1), "her " + side.Key + " boats announced useless once");
            }
        }

        /// <summary>
        /// The trawler's open-sea bake of a match on a seed's hit, its step no longer than
        /// stepMax: when she is gone.
        /// </summary>
        private static double GoneAt(long seedValue, double stepMax)
        {
            ShipStructure structure = TestData.Structure("trawler");
            SinkScenario scenario = TestData.Scenario("trawler_open_sea");
            SeaPhysics sea = TestData.Sea();
            SimRng stream = SeedStreams.Derive(seedValue, "sink");
            HitDamage damage = MustSink.Choose(structure, scenario, stream, sea).Damage!;
            damage.SeaDepth = scenario.SeaDepth;
            SeaPhysics stepped = TestData.Sea();
            stepped.StepMax = stepMax;
            return SinkBake.Of(structure, damage, stepped, scenario.BakeCap).Timeline().GoneAt;
        }

        private static WatchedStepper WellStepper()
        {
            BoxBarge barge = new BoxBarge(Broad, Broad, 20.0, 10.0, 0.0);
            barge.SectionLength = Broad / 4.0;
            FloodCell well = barge.Cell(
                "well", new Vec3(0.0, WellDeck, 0.0), new Vec3(WellLength, WellEdge, WellBreadth));
            well.Kind = FloodCell.CellKind.OpenWell;
            well.ShippingEdges = new[]
            {
                new Vec3(0.0, WellEdge, 0.0),
                new Vec3(WellLength, WellEdge, 0.0),
                new Vec3(0.0, WellEdge, WellBreadth),
                new Vec3(WellLength, WellEdge, WellBreadth),
            };
            ShipOpening port = new ShipOpening();
            port.Name = "freeing_ports";
            port.Kind = ShipOpening.OpeningKind.FreeingPort;
            port.Joins = new List<string> { "well", ShipOpening.Sea };
            port.Centre = new Vec3(WellLength * 0.5, WellDeck + 0.05, 0.0);
            port.Size = new Vec3(2.0, 0.1, 0.0);
            port.Area = Ports;
            barge.Openings.Add(port);
            SeaPhysics sea = TestData.Sea();
            sea.Attitude = false;
            sea.Air = false;
            HitDamage damage = new HitDamage();
            damage.WaveHeight = Crest / sea.WaveReach;
            return new WatchedStepper(barge.Structure(), damage, sea);
        }
    }
}
