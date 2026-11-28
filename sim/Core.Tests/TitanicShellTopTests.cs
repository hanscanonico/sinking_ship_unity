using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_shell_top.gd, test for test. The
    /// Titanic's side stands to A deck over her house under it only as far forward as the
    /// house's corners, where its rooms stop reaching her side (#582). The 1912 plan rounds them
    /// in 6.9 m short of the house's front, and Plate III's elevation draws her side open forward
    /// of that curve: there her bridge deck is open, railed along its edge (#580), her house
    /// standing in from her side on it. Her sections stood her shell to A deck all along the
    /// house, closing that open deck in and hiding its railing. So no railing along her bridge
    /// deck's side stands inside her shell: where one runs, her shell's top is that deck's, on
    /// her and on her sisters.
    ///
    /// Nor along C deck's: where her shell stands over it, under her poop and B deck's after end,
    /// her plating lines its edge (#580), and its promenades there were railed inside her plating,
    /// 6 to 35 cm in (#598).
    /// </summary>
    public class TitanicShellTopTests
    {
        private const string Ship = "titanic";

        /// <summary>Her and her sisters, the test-only ships the fixtures'.</summary>
        private static readonly string[] Ships = { Ship, "titanic_britannic", "titanic_olympic_1913" };

        /// <summary>A railing this near her shell at its deck runs along her side.</summary>
        private const double AlongSide = 1.0;

        /// <summary>A shell standing this near a railing's line, or past it, closes it in.</summary>
        private const double Slack = 0.05;

        /// <summary>Under a deck, its height less this: her shell's breadth there.</summary>
        private const double Under = 0.05;

        /// <summary>Her bridge deck's platforms.</summary>
        private const string BridgeDeck = "B deck";

        /// <summary>Her shelter deck's platforms.</summary>
        private const string ShelterDeck = "C deck";

        /// <summary>Her decks, as her generator lays them (tools/gen_titanic.py).</summary>
        private const double BDeck = 2.75;
        private const double ADeck = 5.5;

        /// <summary>Her house under A deck: its corners, which the 1912 plan rounds in, and its front.</summary>
        private const double Corners = 64.875;
        private const double Front = 71.8125;

        private readonly BrawlRules _rules = TestData.Rules();

        private static ShipLayout Load(string ship)
        {
            return ship == Ship ? TestData.Layout(ship) : TestData.FixtureLayout(ship);
        }

        [Test]
        public void NoRailingAlongHerBridgeDecksSideStandsInsideHerShell()
        {
            AssertNoneRailedInside(BridgeDeck);
        }

        [Test]
        public void NoRailingAlongHerShelterDecksSideStandsInsideHerShell()
        {
            AssertNoneRailedInside(ShelterDeck);
        }

        private void AssertNoneRailedInside(string deck)
        {
            foreach (string path in Ships)
            {
                ShipLayout layout = Load(path);
                List<ShipRailing> railings = new List<ShipRailing>();
                foreach (ShipRailing railing in layout.Railings)
                {
                    if (layout.Platforms[railing.Platform].Name == deck)
                    {
                        railings.Add(railing);
                    }
                }

                Assert.That(railings.Count, Is.GreaterThan(0), path);
                Assert.That(RailedInside(layout.Platforms, railings, layout.Structure!.Sections), Is.Empty, path);
            }
        }

        [Test]
        public void HerSideStandsToADeckToHerHouseCornersOnly()
        {
            ShipLayout layout = Load(Ship);
            List<HullSection> sections = layout.Structure!.Sections;
            foreach (int way in new[] { 1, -1 })
            {
                HullSection aft = SectionAt(sections, Corners - 0.3)!;
                HullSection fore = SectionAt(sections, Corners + 0.3)!;
                double side = SimMath.Abs(aft.ShellAt(BDeck - Under, way));
                Assert.That(
                    SimMath.Abs(aft.ShellAt(ADeck - Under, way)), Is.EqualTo(side).Within(0.2), "aft of her corners: her side");
                foreach (double x in new[] { Corners + 0.3, (Corners + Front) * 0.5, Front - 0.1 })
                {
                    HullSection section = SectionAt(sections, x)!;
                    double house = SimMath.Abs(section.ShellAt((BDeck + ADeck) * 0.5, way));
                    string at = "forward of her corners at x " + TestData.Hundredths(x) + ": her house";
                    Assert.That(house, Is.LessThan(side - 3.0), at);
                    Assert.That(house, Is.GreaterThan(9.0), at);
                }

                Assert.That(
                    SimMath.Abs(fore.ShellAt(BDeck - Under, way)), Is.GreaterThan(side - 0.2), "under her bridge deck: her side");
            }
        }

        [Test]
        public void ARailingInsideHerShellIsFound()
        {
            ShipPlatform deck = new ShipPlatform();
            deck.Area = new Rect2(-5.0, -4.0, 10.0, 8.0);
            deck.Height = 0.0;
            HullSection section = new HullSection();
            section.X = 0.0;
            section.Length = 10.0;
            section.Outline = new[]
            {
                new Vec2(0.0, -6.0), new Vec2(4.2, -6.0).Held(), new Vec2(4.2, 3.0).Held(), new Vec2(-4.2, 3.0).Held(),
                new Vec2(-4.2, -6.0).Held(),
            };
            ShipRailing railing = new ShipRailing();
            railing.Platform = 0;
            railing.From = new Vec2(-5.0, 4.0);
            railing.To = new Vec2(5.0, 4.0);
            List<ShipPlatform> platforms = new List<ShipPlatform> { deck };
            List<ShipRailing> railings = new List<ShipRailing> { railing };
            List<HullSection> sections = new List<HullSection> { section };
            Assert.That(RailedInside(platforms, railings, sections).Count, Is.EqualTo(1), "her shell over it");
            section.Outline = new[]
            {
                new Vec2(0.0, -6.0), new Vec2(4.2, -6.0).Held(), new Vec2(4.2, 0.0).Held(), new Vec2(-4.2, 0.0).Held(),
                new Vec2(-4.2, -6.0).Held(),
            };
            Assert.That(RailedInside(platforms, railings, sections).Count, Is.EqualTo(0), "her shell to its deck");
        }

        /// <summary>
        /// Each railing along her side — along her, within AlongSide of her shell at its deck —
        /// that her shell stands at or outboard of half way up it, at any section's middle along
        /// it.
        /// </summary>
        private List<string> RailedInside(
            List<ShipPlatform> platforms, List<ShipRailing> railings, List<HullSection> sections)
        {
            List<string> found = new List<string>();
            double halfUp = _rules.RailingHeight * 0.5;
            for (int index = 0; index < railings.Count; index++)
            {
                ShipRailing railing = railings[index];
                if (SimMath.Abs(railing.From.Y - railing.To.Y) > 1e-4)
                {
                    continue;
                }

                double z = railing.From.Y;
                int way = z > 0.0 ? 1 : -1;
                double height = platforms[railing.Platform].Height;
                double x0 = SimMath.Min(railing.From.X, railing.To.X);
                double x1 = SimMath.Max(railing.From.X, railing.To.X);
                foreach (HullSection section in sections)
                {
                    if (section.X <= x0 || section.X >= x1)
                    {
                        continue;
                    }

                    double side = SimMath.Abs(section.ShellAt(height - Under, way));
                    if (double.IsNaN(side) || side - SimMath.Abs(z) > AlongSide)
                    {
                        continue;
                    }

                    double shell = section.ShellAt(height + halfUp, way);
                    if (!double.IsNaN(shell) && SimMath.Abs(shell) >= SimMath.Abs(z) - Slack)
                    {
                        found.Add(string.Format(
                            CultureInfo.InvariantCulture,
                            "railing {0} at z {1:F2}, x {2:F2} to {3:F2}, {4:F2} up: her shell to {5:F2} at x {6:F2}",
                            index,
                            z,
                            x0,
                            x1,
                            height,
                            SimMath.Abs(shell),
                            section.X));
                        break;
                    }
                }
            }

            return found;
        }

        private static HullSection? SectionAt(List<HullSection> sections, double x)
        {
            foreach (HullSection section in sections)
            {
                if (SimMath.Abs(x - section.X) <= section.Length * 0.5)
                {
                    return section;
                }
            }

            return null;
        }
    }
}
