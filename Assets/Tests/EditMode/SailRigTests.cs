using System;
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
            HullShape shape = HullShape.Of(layout);
            Assert.That(SternGear.Of(layout, shape)!.Screw, Is.EqualTo(0.0));
        }

        [Test]
        public void HerSpankerBoomIsLowAndHerBowspritClearsHerRail()
        {
            ShipLayout layout = Ships().Layout("barque")!;
            BrawlRules rules = Rules();
            List<RigFittings.Line> lines = RigFittings.Lines(layout, rules);

            // The boom swings a body's height and jump over the highest deck under it, a deckhouse's roof under it
            // no reason to cock it up the mast (#222), and the gaff peaks up from over it.
            RigFittings.Line boom = lines.Find(line => line.Kind == "spanker boom")!;
            RigFittings.Line gaff = lines.Find(line => line.Kind == "gaff")!;
            double poop = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                for (double along = 0.0; along <= 1.0; along += 0.05)
                {
                    Vec3 under = boom.From.Lerp(boom.To, along);
                    if (platform.Height < under.Y && platform.Area.HasPoint(new Vec2(under.X, under.Z)))
                    {
                        poop = Math.Max(poop, platform.Height);
                    }
                }
            }

            Assert.That(boom.From.Y - poop, Is.LessThan(rules.BodyHeight + rules.JumpHeight + 1.5), "the boom's heel half up her mizzen");
            Assert.That(gaff.From.Y, Is.GreaterThan(boom.From.Y + 2.0));
            double peak = Math.Atan2(gaff.To.Y - gaff.From.Y, Math.Abs(gaff.To.X - gaff.From.X)) * 180.0 / Math.PI;
            Assert.That(peak, Is.InRange(15.0, 45.0), "the gaff's peak");

            // The bowsprit's heel stands over her forecastle's rail, never through it (#222).
            RigFittings.Line bowsprit = lines.Find(line => line.Kind == "bowsprit")!;
            double deck = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Area.HasPoint(new Vec2(bowsprit.From.X - 0.5, 0.0)))
                {
                    deck = Math.Max(deck, platform.Height);
                }
            }

            Assert.That(bowsprit.From.Y - (SailRig.BowspritThick * 0.5), Is.GreaterThan(deck + rules.RailingHeight), "the bowsprit through her rail");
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
