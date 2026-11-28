using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_step_bounds.gd. §5b.4 layer 1, split
    /// from test_flood_stepper so CI's shards run it alongside: the bake held to the longest
    /// step the physics takes still makes no water of nothing.
    /// </summary>
    public class FloodStepBoundsTests
    {
        /// <summary>
        /// The match hits the step is checked on, and the water under nothing a cell may hold:
        /// rounding's, in m³.
        /// </summary>
        private const int MatchSeeds = 20;
        private const double Nothing = 1e-6;

        [Test]
        public void NoCellGivesMoreThanItHoldsAtTheLongestStep()
        {
            // The stiff cells' solve can miss at a long step: its cells then go back to the capped
            // sweep, and a held cell never gives more than it holds — on twenty match hits held
            // to the longest step the physics takes, no cell's water ever goes under nothing.
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            SeaPhysics longest = TestData.HeldAt(SeaPhysics.LoadDefault(TestData.Root).StepMax);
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
                        least = SimMath.Min(least, water);
                    }
                }

                if (least < -Nothing)
                {
                    under.Add("seed " + (index + 1) + ": " + SimText.Fixed(least, 3) + " m³");
                }
            }

            Assert.That(under, Is.Empty, "no cell under nothing at a " + SimText.Num(longest.StepMax) + " s step");
        }
    }
}
