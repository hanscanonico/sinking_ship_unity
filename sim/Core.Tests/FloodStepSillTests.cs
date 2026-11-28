using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_step_sill.gd. A cell whose surface
    /// hovers at a sill it spills over (#632): the trawler's seed 1 brings the fish hold's
    /// water to the sill of the gaps in its floor from about 250 s, the gash filling it and
    /// the engine room's door taking the rest. Swept in turn, the gaps took the gash's water
    /// on the steps it was swept first and none on the others, so at a 5 s step the bilge
    /// under it filled and she lay at her list for 1593 s, at 1.25 s she rolled over at 885 s.
    /// Held at the sill, its head solved for the step with every opening at once, her end no
    /// longer hangs on the step.
    /// </summary>
    public class FloodStepSillTests
    {
        /// <summary>
        /// How far apart her end at step_max and at a quarter of it may stand, as a share of
        /// the finer one's.
        /// </summary>
        private const double Apart = 0.05;

        /// <summary>
        /// The trawler's open-sea bake of a match on a seed's hit, its step no longer than
        /// stepMax: when she is gone.
        /// </summary>
        private static double GoneAt(long seed, double stepMax)
        {
            Fleet fleet = TestData.Fleet();
            ShipStructure structure = fleet.Layout("trawler")!.Structure!;
            SinkScenario scenario = fleet.Setting("trawler_open_sea")!;
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            SimRng stream = SeedStreams.Derive(seed, "sink");
            HitDamage damage = MustSink.Choose(structure, scenario, stream, sea).Damage!;
            damage.SeaDepth = scenario.SeaDepth;
            SeaPhysics stepped = SeaPhysics.LoadDefault(TestData.Root);
            stepped.StepMax = stepMax;
            return SinkBake.Of(structure, damage, stepped, scenario.BakeCap).Timeline().GoneAt;
        }

        [Test]
        public void ACellHoveringAtASillLeavesHerEndToThePhysics()
        {
            double stepMax = SeaPhysics.LoadDefault(TestData.Root).StepMax;
            double coarse = GoneAt(1, stepMax);
            double fine = GoneAt(1, stepMax / 4.0);
            Assert.That(fine, Is.GreaterThan(0.0), "seed 1 sinks her");
            Assert.That(
                coarse,
                Is.EqualTo(fine).Within(Apart * fine),
                "gone at " + SimText.Fixed(coarse, 0) + " s at a " + SimText.Fixed(stepMax, 2) + " s step, "
                + SimText.Fixed(fine, 0) + " s at " + SimText.Fixed(stepMax / 4.0, 2) + " s");
        }
    }
}
