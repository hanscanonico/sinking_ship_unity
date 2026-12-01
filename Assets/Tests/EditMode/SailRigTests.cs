using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A ship under sail rigged as a barque (SailRig), held to her data and her rules: only the
    /// barque goes under sail; her fore and main carry five yards each with their sails furled,
    /// her mizzen a spanker's boom and gaff; each mast four shrouds a side on its deadeyes and
    /// ratlines across them; a bowsprit and jib-boom over her stem; no derrick, and no screw
    /// at her stern; and every line and spar of it clears a body where a body stands.
    /// </summary>
    public class SailRigTests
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

        [TestCase("barque", true)]
        [TestCase("steamer", false)]
        [TestCase("trawler", false)]
        [TestCase("tug", false)]
        [TestCase("ferry", false)]
        [TestCase("freighter", false)]
        [TestCase("titanic", false)]
        [TestCase("small_titanic", false)]
        public void OnlyTheBarqueGoesUnderSail(string ship, bool sail)
        {
            Assert.That(SailRig.UnderSail(Ships().Layout(ship)!), Is.EqualTo(sail));
        }

        [Test]
        public void TheBarqueIsRiggedAsOne()
        {
            ShipLayout layout = Ships().Layout("barque")!;
            BrawlRules rules = Rules();
            List<RigFittings.Line> lines = RigFittings.Lines(layout, rules);
            int masts = SailRig.Masts(layout).Count;
            Assert.That(masts, Is.EqualTo(3));
            foreach (RigFittings.Line line in lines)
            {
                Assert.That(RigFittings.Clears(layout, rules, line), Is.True, "a " + line.Kind + " from " + line.From + " in a body's way");
            }

            Assert.That(Count(lines, "yard"), Is.EqualTo(2 * SailRig.YardsAt.Length), "a yard missing");
            Assert.That(Count(lines, "spanker boom"), Is.EqualTo(1));
            Assert.That(Count(lines, "gaff"), Is.EqualTo(1));
            Assert.That(Count(lines, "bowsprit"), Is.EqualTo(1));
            Assert.That(Count(lines, "jib-boom"), Is.EqualTo(1));
            Assert.That(Count(lines, "shroud"), Is.EqualTo(2 * SailRig.Shrouds * masts), "a shroud that does not clear a body");
            Assert.That(Count(lines, "backstay"), Is.EqualTo(4 * masts));
            Assert.That(Count(lines, "deadeyes"), Is.EqualTo(Count(lines, "shroud") + Count(lines, "backstay")));
            Assert.That(Count(lines, "ratline"), Is.GreaterThan(20 * masts));
            Assert.That(Count(lines, "stay"), Is.GreaterThanOrEqualTo(4 * (masts - 1)));
            Assert.That(Count(lines, "boom"), Is.EqualTo(0), "a steamer's derrick");
            Assert.That(Count(lines, "halyard"), Is.EqualTo(0), "a steamer's signal halyards");

            // Her yards are square across her, and their furled sails lie on them.
            foreach (RigFittings.Line yard in lines.FindAll(line => line.Kind == "yard"))
            {
                Assert.That(yard.From.X, Is.EqualTo(yard.To.X).Within(1e-9));
                Assert.That(yard.From.Y, Is.EqualTo(yard.To.Y).Within(1e-9));
            }

            // Her stern turns no screw.
            HullShape shape = new HullShape(layout.Structure!);
            Assert.That(SternGear.Of(layout, shape)!.Screw, Is.EqualTo(0.0));
        }

        [Test]
        public void AYardStandsUprightAlongItsLine()
        {
            RigFittings.Line line = new RigFittings.Line { From = new Vec3(2.0, 12.0, -8.0), To = new Vec3(2.0, 12.0, 8.0), Thickness = 0.24, Part = SailRig.Yard };
            Matrix4x4 place = RigFittings.Place(line);
            Assert.That(Vector3.Distance(place.MultiplyPoint3x4(Vector3.zero), Axes.Point(line.From)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(place.MultiplyPoint3x4(Vector3.right), Axes.Point(line.To)), Is.LessThan(1e-4f));

            // The model's up (its mesh's Y) is her up, at the yard's thickness over the model's.
            Vector3 up = place.MultiplyVector(Vector3.up);
            Assert.That(Vector3.Angle(up, Vector3.up), Is.LessThan(1e-3f));
            Assert.That(up.magnitude, Is.EqualTo((float)(0.24 / SailRig.YardMade)).Within(1e-4f));
        }
    }
}
