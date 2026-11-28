using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_ladders_hug_hull.gd. A boarding ladder
    /// hangs down her side on her shell (D6, SH5): from its deck to under the sea, following
    /// her flare and her bilge — the Titanic's flare out of her well decks' edges and come in
    /// under the sea — never through her plating; and a body climbing it hangs outside her
    /// shell at every height.
    /// Left out until MatchSim is ported: test_a_climber_up_the_titanic_hangs_outside_her_shell.
    /// </summary>
    public class LaddersHugHullTests
    {
        /// <summary>
        /// How far under her waterline the drawn ladder reaches (ShipArt.LADDER_BELOW), and the
        /// steps its line is read at on the way.
        /// </summary>
        private const double Below = 0.4;
        private const double Step = 0.1;

        /// <summary>Her shell and a ladder on it, or a climber against it, are one this close.</summary>
        private const double Near = 0.0001;

        /// <summary>Every height from a ladder's top down past a layout's waterline, Step apart.</summary>
        private static List<double> Heights(ShipLayout layout, ShipLadder ladder)
        {
            List<double> heights = new List<double>();
            double height = layout.Platforms[ladder.Platform].Height;
            while (height > -layout.Freeboard - Below)
            {
                heights.Add(height);
                height -= Step;
            }

            return heights;
        }

        private static string Tenths(double value)
        {
            return value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void EveryLadderDownHerSideLiesOnHerShell()
        {
            Fleet fleet = TestData.Fleet();
            foreach (string ship in new[] { "titanic", "ferry", "trawler", "steamer" })
            {
                ShipLayout layout = fleet.Layout(ship)!;
                Assert.That(layout.Ladders, Is.Not.Empty, ship + " has ladders");
                for (int index = 0; index < layout.Ladders.Count; index++)
                {
                    ShipLadder ladder = layout.Ladders[index];
                    int way = layout.LadderOutward(ladder).Y > 0.0 ? 1 : -1;
                    foreach (double height in Heights(layout, ladder))
                    {
                        Vec2[] hangs = layout.LadderAt(ladder, height);
                        for (int end = 0; end < 2; end++)
                        {
                            double shell = layout.Structure!.HalfBreadth(hangs[end].X, height, way);
                            if (shell <= 0.0)
                            {
                                continue;
                            }

                            Assert.That(
                                hangs[end].Y * way,
                                Is.EqualTo(shell).Within(Near),
                                ship + " ladder " + index + ", end " + end + ", on her shell at " + Tenths(height) + " m");
                        }
                    }
                }
            }
        }

        [Test]
        public void TheTitanicLaddersFlareOutAndComeInUnderTheSea()
        {
            // Her well decks' edges stand inside her shell at their height and outside it at
            // the waterline: her ladders reach out over her flare at the top and in to her side
            // at the foot.
            ShipLayout layout = TestData.Fleet().Layout("titanic")!;
            Assert.That(layout.Ladders.Count, Is.EqualTo(4));
            foreach (ShipLadder ladder in layout.Ladders)
            {
                ShipPlatform deck = layout.Platforms[ladder.Platform];
                double edge = SimMath.Abs(ladder.From.Y);
                Vec2[] top = layout.LadderAt(ladder, deck.Height);
                Vec2[] foot = layout.LadderAt(ladder, -layout.Freeboard);
                for (int end = 0; end < 2; end++)
                {
                    Assert.That(SimMath.Abs(top[end].Y), Is.GreaterThan(edge + 0.5), "out over her flare at the deck");
                    Assert.That(SimMath.Abs(foot[end].Y), Is.LessThan(edge - 1.5), "in to her side at the sea");
                    Assert.That(top[end].X, Is.EqualTo(new[] { ladder.From, ladder.To }[end].X), "along her at its own x");
                }
            }
        }

        [Test]
        public void AWallSidedLadderHangsFromItsDeckEdge()
        {
            // The steamer's side stands plumb at her main deck's edge down to her bilge: her
            // ladders hang as they always did, straight down from it.
            ShipLayout layout = TestData.Fleet().Layout("steamer")!;
            foreach (ShipLadder ladder in layout.Ladders)
            {
                double height = 0.0;
                while (height > -2.5)
                {
                    Vec2[] hangs = layout.LadderAt(ladder, height);
                    Assert.That(hangs[0].DistanceTo(ladder.From), Is.EqualTo(0.0).Within(Near), "at " + Tenths(height) + " m");
                    Assert.That(hangs[1].DistanceTo(ladder.To), Is.EqualTo(0.0).Within(Near), "at " + Tenths(height) + " m");
                    height -= Step;
                }
            }
        }

        [Test]
        public void ALadderWithNoStructureHangsFromItsEdge()
        {
            ShipLayout layout = TestData.Fleet().Layout("titanic")!;
            layout.Structure = null;
            ShipLadder ladder = layout.Ladders[0];
            Vec2[] hangs = layout.LadderAt(ladder, -layout.Freeboard);
            Assert.That(hangs[0], Is.EqualTo(ladder.From));
            Assert.That(hangs[1], Is.EqualTo(ladder.To));
        }

        [Test]
        public void AClimberInsideHerShellIsLeftWhereItIs()
        {
            // In a pocket inside her, climbing onto a dry face: off_hull() never moves it out
            // through her side; outside her, it keeps a body's radius off her plating.
            ShipStructure structure = TestData.Fleet().Layout("titanic")!.Structure!;
            Vec3 before = new Vec3(-100.0, -6.0, -2.0);
            Vec3 after = new Vec3(-100.0, -5.9, -2.0).Held();
            Assert.That(structure.OffHull(before, after, 0.4), Is.EqualTo(after));
            Vec3 outside = new Vec3(-100.0, -11.0, -9.5);
            Vec3 rising = new Vec3(-100.0, -2.0, -9.5);
            double shell = structure.HalfBreadth(-100.0, -2.0, -1);
            Assert.That(structure.OffHull(outside, rising, 0.4).Z, Is.EqualTo(-(shell + 0.4)).Within(Near), "out");
        }
    }
}
