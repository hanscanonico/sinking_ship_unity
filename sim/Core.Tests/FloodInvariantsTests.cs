using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_invariants.gd, test for test. The
    /// flooding's invariants (FloodWatch, #619) at every step of whole ships' bakes: the
    /// steamer's, the trawler's and the tug's sure hits, each baked to her end in her open
    /// sea, keep her water conserved cell by cell, running down its head, within her cells'
    /// boxes, rising only where something higher feeds it, and her pockets to Boyle's law.
    /// And the watch itself sees a breach planted in a step.
    /// Run on the ships as the Godot game steps them (TestData.StructureAsGodotSteps: her
    /// walls' panels as Godot keeps them; the hit's gashes as Godot holds them,
    /// DamageAsGodotHolds), as the Godot tests are: two of them hang on a bake's last bits.
    /// Measured before the loaders read a ship's vectors as Godot's 32-bit floats, on the
    /// ships as the sim then loaded them: the trawler's sure hit passes 0.8 litres up 1.5 cm of head through
    /// pipe_engine_wing_s in one step at 1207 s (one DOWNHILL breach in
    /// test_every_step_of_the_fleets_sure_hits_keeps_the_invariants), and the barque's coast
    /// hit on seed 21 lets no pocket go under its floor, so
    /// test_a_pocket_leaked_under_its_floor_is_let_go_not_lost has nothing to see.
    /// </summary>
    public class FloodInvariantsTests
    {
        private static readonly string[] Ships = { "steamer", "trawler", "tug" };

        /// <summary>The steps a planted breach is baked for, each showing it at least once.</summary>
        private const int PlantedSteps = 20;

        [Test]
        public void EveryStepOfTheFleetsSureHitsKeepsTheInvariants()
        {
            FloodWatch.Law[] laws =
            {
                FloodWatch.Law.Conserved, FloodWatch.Law.Downhill, FloodWatch.Law.Capacity, FloodWatch.Law.Fed,
                FloodWatch.Law.Boyle,
            };
            foreach (string ship in Ships)
            {
                FloodWatch watch = Watched(ship, Stepper(ship));
                Assert.That(watch.Steps, Is.GreaterThan(0), ship + "'s bake was watched");
                foreach (FloodWatch.Law law in laws)
                {
                    Assert.That(
                        watch.Counts[(int)law],
                        Is.EqualTo(0),
                        ship + "'s sure hit keeps " + FloodWatch.Names[(int)law] + ": "
                        + string.Join("; ", watch.Breaches(law)));
                }
            }
        }

        [Test]
        public void AWatchedBakeIsTheBakeUnwatched()
        {
            ShipStructure structure = TestData.Structure("tug");
            HitDamage damage = Damage("tug");
            SeaPhysics sea = TestData.Sea();
            double cap = TestData.ReferenceScenario("tug_open_sea").BakeCap;
            SinkStepper unwatched = new SinkStepper(TestData.StructureAsGodotSteps("tug"), damage, sea);
            SinkBake plain = new SinkBake(unwatched, sea, cap, HullBreak.Of(structure, damage, sea));
            plain.Run(SinkBake.EveryStep);
            SinkBake watched = new SinkBake(Stepper("tug"), sea, cap, HullBreak.Of(structure, damage, sea));
            watched.Run(SinkBake.EveryStep);
            Assert.That(watched.Timeline().Digest(), Is.EqualTo(plain.Timeline().Digest()), "the watch moves nothing");
        }

        [Test]
        public void TheWatchSeesWaterMade()
        {
            HitDamage damage = Damage("tug");
            Making stepper = new Making(TestData.StructureAsGodotSteps("tug"), damage, TestData.Sea());
            FloodWatch watch = Watched("tug", stepper, PlantedSteps);
            Assert.That(
                watch.Counts[(int)FloodWatch.Law.Conserved], Is.GreaterThanOrEqualTo(PlantedSteps), "water made is seen");
        }

        [Test]
        public void TheWatchSeesWaterRunUpItsHead()
        {
            HitDamage damage = Damage("tug");
            Uphill stepper = new Uphill(TestData.StructureAsGodotSteps("tug"), damage, TestData.Sea());
            FloodWatch watch = Watched("tug", stepper, PlantedSteps);
            Assert.That(watch.Counts[(int)FloodWatch.Law.Conserved], Is.EqualTo(0), "turned round, the water is kept");
            Assert.That(
                watch.Counts[(int)FloodWatch.Law.Downhill] + watch.Counts[(int)FloodWatch.Law.DownhillCut],
                Is.GreaterThan(0),
                "water run up its head is seen");
        }

        [Test]
        public void APocketReadPastItsFloorMakesNoAir()
        {
            // The ferry's open-sea hit on seed 11: a pocket of hers is left less room than
            // pocket_least, its push worked out at that room; a later step its room grows past it
            // and the air its floor left unread is read again — what was a gain. (The freighter's
            // coast sure hit did, 0.89 m3 in wing_1_p, until stalled held groups were solved in
            // turn, #632.)
            FloodWatch watch = WatchedIn("ferry", "open_sea", 11);
            Assert.That(
                watch.Counts[(int)FloodWatch.Law.Boyle],
                Is.EqualTo(0),
                "her pockets keep Boyle's law: " + string.Join("; ", watch.Breaches(FloodWatch.Law.Boyle)));
            Assert.That(watch.Floored, Is.GreaterThan(0), "a pocket was read past its floor");
        }

        [Test]
        [Reference]
        public void APocketLeakedUnderItsFloorIsLetGoNotLost()
        {
            // The reference's barque's coast hit on seed 21, aground (the game's reworked barque,
            // the Rust game's ADR 0117, floods otherwise): a pocket of hers leaks down through
            // pocket_least, and SinkAir counts it gone — 1 m3 that was a loss. (Seed 3's did until
            // a cell at a sill was held, #632.)
            FloodWatch watch = WatchedIn("barque", "coast", 21);
            Assert.That(
                watch.Counts[(int)FloodWatch.Law.Boyle],
                Is.EqualTo(0),
                "her pockets keep Boyle's law: " + string.Join("; ", watch.Breaches(FloodWatch.Law.Boyle)));
            Assert.That(watch.LetGo, Is.GreaterThan(0), "a pocket was let go under its floor");
        }

        private static HitDamage Damage(string ship)
        {
            ShipStructure structure = TestData.Structure(ship);
            SinkScenario scenario = TestData.ReferenceScenario(ship + "_open_sea");
            HitDamage damage = TestData.DamageAsGodotHolds(HitMapper.MapExplicit(structure.SureHit!, structure, scenario.Hit!));
            damage.SeaDepth = scenario.SeaDepth;
            return damage;
        }

        /// <summary>A ship's sure hit baked by a stepper: to her end, or some steps.</summary>
        private static FloodWatch Watched(string ship, WatchedStepper stepper, long steps = SinkBake.EveryStep)
        {
            ShipStructure structure = TestData.Structure(ship);
            HitDamage damage = Damage(ship);
            SeaPhysics sea = TestData.Sea();
            SinkBake bake = new SinkBake(
                stepper, sea, TestData.ReferenceScenario(ship + "_open_sea").BakeCap, HullBreak.Of(structure, damage, sea));
            bake.Run(steps);
            stepper.Watch.Close();
            return stepper.Watch;
        }

        private static WatchedStepper Stepper(string ship)
        {
            return new WatchedStepper(TestData.StructureAsGodotSteps(ship), Damage(ship), TestData.Sea());
        }

        /// <summary>
        /// A ship's bake in a setting of a match on a seed's hit — or her sure hit at 0 —
        /// watched to her end.
        /// </summary>
        private static FloodWatch WatchedIn(string ship, string setting, long seedValue)
        {
            ShipStructure structure = TestData.Structure(ship);
            SinkScenario scenario = TestData.ReferenceScenario(ship + "_" + setting);
            SeaPhysics sea = TestData.Sea();
            HitDamage damage;
            if (seedValue == 0)
            {
                damage = HitMapper.MapExplicit(structure.SureHit!, structure, scenario.Hit!);
            }
            else
            {
                SimRng stream = SeedStreams.Derive(seedValue, "sink");
                damage = TestData.DamageAsGodotHolds(MustSink.Choose(structure, scenario, stream, sea).Damage!);
            }

            damage.SeaDepth = scenario.SeaDepth;
            WatchedStepper stepper = new WatchedStepper(TestData.StructureAsGodotSteps(ship), damage, sea);
            SinkBake bake = new SinkBake(stepper, sea, scenario.BakeCap, HullBreak.Of(structure, damage, sea));
            bake.Run(SinkBake.EveryStep);
            stepper.Watch.Close();
            return stepper.Watch;
        }

        /// <summary>A stepper that makes a litre of water in each cell it gives any to.</summary>
        private sealed class Making : WatchedStepper
        {
            public Making(ShipStructure structure, HitDamage damage, SeaPhysics sea)
                : base(structure, damage, sea)
            {
            }

            protected override void GiveTo(int side, double amount, FloodState state, double[] heads)
            {
                base.GiveTo(side, amount, state, heads);
                if (side != Outside)
                {
                    state.Water[side] += 1e-3;
                }
            }
        }

        /// <summary>A stepper whose every flow runs the other way: up its head, the water still conserved.</summary>
        private sealed class Uphill : WatchedStepper
        {
            public Uphill(ShipStructure structure, HitDamage damage, SeaPhysics sea)
                : base(structure, damage, sea)
            {
            }

            protected override double Transfer(
                int index, double[] heads, double sea, double since, double seconds, double[]? following = null)
            {
                return -base.Transfer(index, heads, sea, since, seconds, following);
            }
        }
    }
}
