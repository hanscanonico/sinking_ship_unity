using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_ladders_hug_hull.gd, test for test. A boarding ladder
    /// hangs down her side on her shell (D6, SH5): from its deck to under the sea, following
    /// her flare and her bilge — the Titanic's flare out of her well decks' edges and come in
    /// under the sea — never through her plating; and a body climbing it hangs outside her
    /// shell at every height.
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

        [Test]
        [Category("Long")]
        public void AClimberUpTheTitanicHangsOutsideHerShell()
        {
            // A swimmer at the after well's port ladder, pressing in to her side: it climbs,
            // and every tick it hangs on the ladder its body stands outside her plating.
            ShipLayout layout = TestData.Fleet().Layout("titanic")!;
            BrawlRules rules = TestData.Rules();
            ShipLadder? ladder = null;
            foreach (ShipLadder each in layout.Ladders)
            {
                if (layout.Platforms[each.Platform].Name == "after well deck" && each.From.Y < 0.0)
                {
                    ladder = each;
                }
            }

            Assert.That(ladder, Is.Not.Null, "the ladder");
            if (ladder == null)
            {
                return;
            }

            MatchSim sim = Sims.Sim(2, TestData.Calm(), layout);
            Sims.Place(sim, 1, new Vec3(82.0, 0.0, 0.0));
            Vec2 middle = ((ladder.From + ladder.To) * 0.5).Held();

            // Just off it where a swimmer takes hold, a reach up her flare over the water.
            Vec2[] foot = layout.LadderAt(ladder, -layout.Freeboard + rules.ClimbReach);
            double outboard = foot[0].Y - rules.BodyRadius - 0.2;
            Sims.Swim(sim, 0, new Vec3(middle.X, 0.0, outboard));
            PlayerState climber = sim.State.Seats[0];
            InputFrame starboard = Sims.Frame(0, new Vec2(0.0, 1.0));
            int hung = 0;
            bool climbed = false;
            int ticks = Ticks.FromSeconds(rules.ColdMeter + 10.0);
            for (int tick = 0; tick < ticks; tick++)
            {
                bool wasClimbing = climber.IsClimbing();
                foreach (SimEvent simEvent in Sims.Step(sim, starboard))
                {
                    climbed = climbed || simEvent.Kind == SimEvent.EventKind.ClimbedOut;
                }

                if (climbed)
                {
                    break;
                }

                if (!(wasClimbing && climber.IsClimbing()))
                {
                    continue;
                }

                Vec3 feet = climber.Pos;
                if (feet.Y < climber.ClimbTo.Y - 1.0)
                {
                    hung += 1;
                    double shell = layout.Structure!.HalfBreadth(feet.X, feet.Y, -1);
                    Assert.That(
                        -feet.Z,
                        Is.GreaterThan(shell + rules.BodyRadius - 0.01),
                        "outside her shell at " + SimText.Fixed(feet.Y, 2) + " m: " + SimText.Fixed(-feet.Z, 2)
                        + " against " + SimText.Fixed(shell, 2));
                }
            }

            Assert.That(climbed, Is.True, "it climbed out");
            Assert.That(hung, Is.GreaterThan(30), "it hung on her side on the way up");
            Assert.That(TestData.NameOf(layout, climber.Surface), Is.EqualTo("after well deck"), "up the ladder");
        }
    }
}
