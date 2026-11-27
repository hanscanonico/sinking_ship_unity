using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_low_hull.gd, test for test. The
    /// Titanic's low hull off her plates (#395): Plate V's tank top reads her side some height
    /// over its floor (tools/gen_titanic.py, LOW_PLANS), Fig. 22 of The Shipbuilder's special
    /// number draws her bilge under it, and the reading holds her displacement to the inquiry's.
    /// </summary>
    public class TitanicLowHullTests
    {
        private const double Ft = 0.3048;

        /// <summary>
        /// Her keel and tank top, as her generator lays them; the tank top's plan is true this far
        /// over its floor.
        /// </summary>
        private const double Keel = -19.8125;
        private const double TankTop = Keel + (5.25 * Ft);
        private const double TankTopCut = 3.75;
        private const double LoadWaterline = -30.5 * Ft;

        /// <summary>A section stands for up to its length: her side between them is read linearly.</summary>
        private const double TraceMargin = 0.3;

        /// <summary>Fig. 22's half breadth at her tank top's height.</summary>
        private const double MidshipAtTankTop = 12.9;

        /// <summary>The inquiry's 52 310 long tons at 34 ft 7 in (BOT), as cubic metres of her sea.</summary>
        private const double LoadVolume = 53149e3 / 1025.0;
        private const double LoadShare = 0.015;

        /// <summary>
        /// Each space's x and half breadth off the tank top's trace (tools/titanic_plates/tanktop.py),
        /// a room's middle, both sides' mean. Godot keeps each in a Vector2, as 32-bit floats.
        /// </summary>
        private static readonly KeyValuePair<string, Vec2>[] TankTopTrace =
        {
            new KeyValuePair<string, Vec2>("shaft tunnel, O to N", BoxBarge.Held(new Vec2(-98.9, 5.56))),
            new KeyValuePair<string, Vec2>("boiler room 5", BoxBarge.Held(new Vec2(45.6, 13.22))),
            new KeyValuePair<string, Vec2>("boiler room 6", BoxBarge.Held(new Vec2(62.3, 11.72))),
            new KeyValuePair<string, Vec2>("No. 3 hold", BoxBarge.Held(new Vec2(81.0, 9.9))),
            new KeyValuePair<string, Vec2>("No. 2 hold", BoxBarge.Held(new Vec2(89.8, 8.06))),
            new KeyValuePair<string, Vec2>("No. 1 hold", BoxBarge.Held(new Vec2(104.1, 4.72))),
        };

        private ShipStructure _structure = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("titanic");
        }

        [Test]
        public void HerSideIsTheTankTopsTraceAtItsCut()
        {
            double height = TankTop + TankTopCut;
            foreach (KeyValuePair<string, Vec2> space in TankTopTrace)
            {
                Vec2 trace = space.Value;
                foreach (int way in new[] { 1, -1 })
                {
                    Assert.That(
                        _structure.HalfBreadth(trace.X, height, way), Is.EqualTo(trace.Y).Within(TraceMargin), space.Key);
                }
            }
        }

        [Test]
        public void HerBilgeTurnsAsHerMidshipSectionDrawsIt()
        {
            Assert.That(
                _structure.HalfBreadth(0.0, TankTop, 1), Is.EqualTo(MidshipAtTankTop).Within(0.2), "at her tank top");
            Assert.That(_structure.HalfBreadth(0.0, Keel + 5.8, 1), Is.GreaterThan(13.9), "her full breadth over the turn");
            Assert.That(_structure.HalfBreadth(0.0, Keel + 0.01, 1), Is.LessThan(10.2), "her flat of bottom");
        }

        [Test]
        public void HerSideNeverTurnsInAsItClimbs()
        {
            foreach (double x in new[] { -110.0, -94.0, -60.0, 0.0, 62.0, 74.0, 86.0, 98.0, 110.0 })
            {
                double below = 0.0;
                for (int rise = 1; rise < 40; rise++)
                {
                    double here = _structure.HalfBreadth(x, Keel + (rise * 0.5), 1);
                    Assert.That(
                        here,
                        Is.GreaterThanOrEqualTo(below - 0.02),
                        "at x " + x.ToString("F0", CultureInfo.InvariantCulture) + ", "
                        + (rise * 0.5).ToString("F1", CultureInfo.InvariantCulture) + " m over her keel");
                    below = here;
                }
            }
        }

        [Test]
        public void SheDisplacesTheInquirysFigureAtHerLoadWaterline()
        {
            double volume = 0.0;
            double x = -130.0;
            while (x < 131.0)
            {
                double y = Keel + 0.05;
                while (y < LoadWaterline)
                {
                    volume += (_structure.HalfBreadth(x, y, 1) + _structure.HalfBreadth(x, y, -1)) * 0.1 * 0.5;
                    y += 0.1;
                }

                x += 0.5;
            }

            TestContext.Out.WriteLine(
                volume.ToString("F0", CultureInfo.InvariantCulture) + " m³ at her load waterline, the inquiry's "
                + LoadVolume.ToString("F0", CultureInfo.InvariantCulture));
            Assert.That(volume, Is.EqualTo(LoadVolume).Within(LoadVolume * LoadShare));
        }
    }
}
