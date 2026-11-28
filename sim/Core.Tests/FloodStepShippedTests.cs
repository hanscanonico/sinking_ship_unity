using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_step_shipped.gd. §5b.4 layer 1, split
    /// from test_flood_stepper so CI's shards run it alongside: the step the physics chooses
    /// sinks her as the bake held to a second does.
    /// </summary>
    public class FloodStepShippedTests
    {
        /// <summary>The match hits the step is checked on.</summary>
        private const int MatchSeeds = 20;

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
            SeaPhysics chosen = SeaPhysics.LoadDefault(TestData.Root);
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
                if (SimMath.Abs(shipped - held.GoneAt) > held.GoneAt * 0.1)
                {
                    off.Add(
                        "seed " + (index + 1) + ": " + SimText.Fixed(shipped, 0) + " s against "
                        + SimText.Fixed(held.GoneAt, 0) + " s");
                }
            }

            Assert.That(off, Is.Empty, "gone within 10% of the bake held to 1 s");
        }
    }
}
