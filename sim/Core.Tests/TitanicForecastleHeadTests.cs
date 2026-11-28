using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_forecastle_head.gd, test for test.
    /// The Titanic's forecastle head (#469), from her fo'c'sle step to her stem: a body walks
    /// it out to her stem along her side as Plate IV draws it, and it never stands past her
    /// shell. She was laid in 3 m strips, each as narrow as her hull at its forward end,
    /// ending 2.8 m short of her stem. Her shell there is the plate's side too, where her
    /// lines (est.) once stood it 0.3-0.6 m inside it (the owner's ruling of 2026-11-06).
    /// </summary>
    public class TitanicForecastleHeadTests
    {
        /// <summary>Her forecastle head's deck (tools/gen_titanic.py's FCSL[1]).</summary>
        private const double Head = 4.9375;

        /// <summary>A body's step (data/rules/brawl.tres), how far off the deck its feet may stand.</summary>
        private const double Step = 0.35;

        /// <summary>
        /// Plate IV's half breadths of her forecastle head, at stations along her (x, half breadth),
        /// off her side's line (tools/titanic_plates/forecastle.py's SIDE, px 10050-10625). Godot
        /// keeps each in a Vector2, as 32-bit floats.
        /// </summary>
        private static readonly Vec2[] Plate =
        {
            new Vec2(113.91, 8.16).Held(),
            new Vec2(117.92, 6.77).Held(),
            new Vec2(121.93, 5.01).Held(),
            new Vec2(125.94, 3.00).Held(),
            new Vec2(129.28, 1.04).Held(),
        };

        /// <summary>How far short of her stem the deck may stop: where she is a few tenths across.</summary>
        private const double StemShort = 0.5;

        /// <summary>
        /// How far in from her plate's side, or her shell where that stands inside it, the deck may
        /// stop: a strip half a metre long narrows that much along it at her bow.
        /// </summary>
        private const double SideShort = 0.35;

        /// <summary>The grain the deck's edge is found to.</summary>
        private const double Grain = 0.01;

        private ShipLayout _layout = null!;
        private Surfaces _surfaces = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Fleet().Layout("titanic")!;
            _surfaces = TestData.Surfaces(_layout);
        }

        /// <summary>Her stem's head, where her shell closes: her last section's forward end.</summary>
        private double Stem()
        {
            List<HullSection> sections = _layout.Structure!.Sections;
            HullSection last = sections[sections.Count - 1];
            return last.X + (last.Length * 0.5);
        }

        /// <summary>
        /// Whether a body's feet at x, z stand on her forecastle head's deck, or on gear
        /// standing a step high on it (a capstan's bed, a cable holder's plate: DeckGear.PARTS),
        /// its footing that deck.
        /// </summary>
        private bool OnHead(double x, double z)
        {
            Vec3 point = new Vec3(x, Head, z).Held();
            int surface = _surfaces.Under(point, Step);
            if (surface == Surfaces.None)
            {
                return false;
            }

            int deck = _surfaces.Footing(surface);
            return deck != Surfaces.None && SimMath.IsEqualApprox(_surfaces.HeightAt(deck, point), Head);
        }

        /// <summary>
        /// How far out from her centre line her forecastle head's deck runs at x on the side a
        /// way points to.
        /// </summary>
        private double DeckHalf(double x, double way)
        {
            double z = 0.0;
            while (OnHead(x, way * (z + Grain)))
            {
                z += Grain;
            }

            return z;
        }

        [Test]
        public void HerForecastleHeadRunsOnToHerStem()
        {
            double stem = Stem();
            double x = 112.5;
            while (x < stem && OnHead(x + Grain, 0.0))
            {
                x += Grain;
            }

            Assert.That(
                x,
                Is.GreaterThan(stem - StemShort),
                "her forecastle head ends " + TestData.Hundredths(stem - x) + " m short of her stem");
        }

        [Test]
        public void HerForecastleHeadFollowsHerPlateSSideInsideHerShell()
        {
            foreach (Vec2 station in Plate)
            {
                foreach (double way in new[] { -1.0, 1.0 })
                {
                    double shell = _layout.Structure!.HalfBreadth(station.X, Head - 0.001, (int)way);
                    double side = SimMath.Min(station.Y, shell);
                    double deck = DeckHalf(station.X, way);
                    string at = "at x " + TestData.Hundredths(station.X) + ", side " + (int)way + ": deck "
                        + TestData.Hundredths(deck) + ", plate " + TestData.Hundredths(station.Y) + ", shell "
                        + TestData.Hundredths(shell);
                    Assert.That(deck, Is.LessThanOrEqualTo(side), "inside her plate's side and her shell " + at);
                    Assert.That(deck, Is.GreaterThan(side - SideShort), "out to her plate's side or her shell " + at);
                }
            }
        }

        [Test]
        public void HerForecastleHeadSShellIsHerPlateSSide()
        {
            double tolerance = _layout.Structure!.SectionTolerance;
            foreach (Vec2 station in Plate)
            {
                foreach (double way in new[] { -1.0, 1.0 })
                {
                    double shell = _layout.Structure.HalfBreadth(station.X, Head - 0.001, (int)way);
                    Assert.That(
                        shell,
                        Is.EqualTo(station.Y).Within(tolerance),
                        "her shell at x " + TestData.Hundredths(station.X) + ", side " + (int)way
                        + ", against her plate's side");
                }
            }
        }
    }
}
