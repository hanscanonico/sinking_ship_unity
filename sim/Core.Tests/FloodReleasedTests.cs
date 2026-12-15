using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_released.gd. Cells held together whose
    /// solve does not close (#632): in a deep plunge a group of full cells beside a squeezed
    /// pocket has slopes Newton's method cannot follow, and let go to the capped sweep its
    /// water ran up its head — 52 m of it on the small Titanic's seed 1, after_hold_fwd into
    /// electric_room at 2920 s. Solved alone in turn until they creep to their heads, then by
    /// Newton's method from there, the group closes instead. She is the reference's: the game's
    /// fleet no longer carries her.
    /// </summary>
    [Reference]
    public class FloodReleasedTests
    {
        /// <summary>How far a flow through a cell let go may run against its head, in metres.</summary>
        private const double Against = 0.1;

        [Test]
        public void AStiffGroupLetGoRunsNoWaterUpItsHead()
        {
            Fleet fleet = TestData.Fleet();
            ShipStructure structure = fleet.Layout("small_titanic")!.Structure!;
            SinkScenario scenario = fleet.Setting("small_titanic_open_sea")!;
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            SimRng stream = SeedStreams.Derive(1, "sink");
            HitDamage damage = MustSink.Choose(structure, scenario, stream, sea).Damage!;
            damage.SeaDepth = scenario.SeaDepth;
            WatchedStepper stepper = new WatchedStepper(structure, damage, sea);
            SinkBake bake = new SinkBake(stepper, sea, scenario.BakeCap, HullBreak.Of(structure, damage, sea));
            bake.Run(1L << 62);
            FloodWatch watch = stepper.Watch;
            watch.Close();
            Assert.That(watch.Steps, Is.GreaterThan(0), "her bake was watched");
            Assert.That(
                watch.Worst[(int)FloodWatch.Law.Released],
                Is.LessThanOrEqualTo(Against),
                string.Join("; ", watch.Breaches(FloodWatch.Law.Released)));
        }
    }
}
