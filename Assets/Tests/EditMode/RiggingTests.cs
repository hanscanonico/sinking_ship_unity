using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her rigging (RigFittings), held to her data and her rules: every line keeps a body's
    /// height and jump clear over what a body stands on under it, a mast carries a halyard
    /// either side, a stay runs from each mast to the next spar, a derrick works the steamer's
    /// and the trawler's hatch — not the barque's, under sail (SailRig) —, and each line's part is
    /// drawn from its one end to the other.
    /// </summary>
    public class RiggingTests
    {
        private static Fleet Ships()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data"));
        }

        private static BrawlRules Rules()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return MatchRules.Load(Path.Combine(root, "Data")).Rules!;
        }

        private static int Count(List<RigFittings.Line> lines, string kind)
        {
            return lines.FindAll(line => line.Kind == kind).Count;
        }

        [TestCase("steamer", 1)]
        [TestCase("trawler", 1)]
        [TestCase("barque", 0)]
        [TestCase("tug", 0)]
        [TestCase("titanic", 3)]
        public void EveryLineClearsABodyAndHerMastsAreRigged(string ship, int derricks)
        {
            ShipLayout layout = Ships().Layout(ship)!;
            BrawlRules rules = Rules();
            List<RigFittings.Line> lines = RigFittings.Lines(layout, rules);
            Debug.Log(ship + ": " + Count(lines, "halyard") + " halyard lines, " + Count(lines, "stay") + " stays, "
                + Count(lines, "aerial") + " aerial wires, " + Count(lines, "boom") + " derricks");
            foreach (RigFittings.Line line in lines)
            {
                if (line.Kind != "gooseneck")
                {
                    Assert.That(RigFittings.Clears(layout, rules, line), Is.True, ship + ": a " + line.Kind + " from " + line.From + " in a body's way");
                }
            }

            int masts = 0;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                masts += MastFittings.IsMast(layout, blocker) ? 1 : 0;
            }

            Assert.That(Count(lines, "halyard"), Is.LessThanOrEqualTo(4 * masts));
            if (masts > 0)
            {
                Assert.That(Count(lines, "halyard") + Count(lines, "stay"), Is.GreaterThan(0), ship + ": a mast with nothing rigged to it");
            }

            Assert.That(Count(lines, "boom"), Is.EqualTo(derricks), ship + ": derricks");
        }

        [Test]
        public void ALinesPartIsDrawnFromItsOneEndToTheOther()
        {
            RigFittings.Line line = new RigFittings.Line { From = new Vec3(1.0, 5.0, 2.0), To = new Vec3(4.0, 9.0, -1.0), Thickness = 0.04, Part = RigFittings.Wire };
            Matrix4x4 place = RigFittings.Place(line);
            Vector3 from = place.MultiplyPoint3x4(Vector3.zero);
            Vector3 to = place.MultiplyPoint3x4(new Vector3(1f, 0f, 0f));
            Assert.That(Vector3.Distance(from, Axes.Point(line.From)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(to, Axes.Point(line.To)), Is.LessThan(1e-4f));

            // Across it, it is as thick as the line: the model's line is LineMade thick.
            Vector3 across = place.MultiplyVector(new Vector3(0f, 1f, 0f));
            Assert.That(across.magnitude, Is.EqualTo((float)(0.04 / RigFittings.LineMade)).Within(1e-4f));
            Assert.That(Vector3.Dot(across, to - from), Is.EqualTo(0f).Within(1e-4f));
        }
    }
}
