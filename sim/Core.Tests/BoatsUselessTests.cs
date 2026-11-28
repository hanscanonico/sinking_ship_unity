using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_boats_useless.gd. A side's lifeboats go
    /// useless as news once (§5b.1): the ferry and the Titanic hang several boats a side, and
    /// the timeline — so the transcript and the HUD — says it once.
    /// </summary>
    public class BoatsUselessTests
    {
        [Test]
        public void ASideWithTwoBoatsIsAnnouncedUselessOnce()
        {
            // heavy_list with a second boat hung on each side, as the ferry and the Titanic hang
            // several: her high side's boats go useless together, and the timeline says so once.
            // (Her structure is loaded anew here, where the Godot test copies the one it shares.)
            ShipStructure structure = TestData.Structure("steamer");
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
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

            MustSink.Choice choice = TestData.MatchHit(TestData.PinnedSeed("heavy_list"));
            SinkStepper stepper = new SinkStepper(structure, choice.Damage!, sea);
            SinkTimeline timeline = new SinkBake(stepper, sea, scenario.BakeCap).Uncompacted();
            List<string> sides = new List<string>();
            Dictionary<string, int> told = new Dictionary<string, int>();
            foreach (SinkTimeline.Event told1 in timeline.Events)
            {
                if (told1.Kind == SinkTimeline.EventKind.BoatsUseless)
                {
                    if (!told.ContainsKey(told1.Name))
                    {
                        sides.Add(told1.Name);
                        told[told1.Name] = 0;
                    }

                    told[told1.Name] += 1;
                }
            }

            Assert.That(sides, Is.Not.Empty, "her high side's boats go useless");
            foreach (string side in sides)
            {
                Assert.That(told[side], Is.EqualTo(1), "her " + side + " boats announced useless once");
            }
        }
    }
}
