using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_half_breadth.gd.
    /// ShipStructure.HalfBreadth() bisects her sections' middles (#411): it answers exactly
    /// what walking them in order answers, for every ship, at every middle and the float
    /// either side of it, and for sections out of order or changed.
    /// </summary>
    public class HalfBreadthTests
    {
        private static readonly string[] Ships = { "titanic", "small_titanic", "steamer", "trawler", "tug", "barque" };

        /// <summary>How finely x is swept, in metres, and how far past her ends.</summary>
        private const double Step = 0.37;
        private const double Past = 3.0;

        [Test]
        public void EveryShipAnswersAsTheScanDoes()
        {
            foreach (string ship in Ships)
            {
                ShipStructure structure = TestData.Structure(ship);
                double[] ys =
                {
                    structure.KeelY,
                    SimMath.Lerp(structure.KeelY, structure.WaterlineY, 0.5),
                    structure.WaterlineY,
                    structure.WaterlineY + 4.0,
                };
                double aft = structure.Sections[0].X - (structure.Sections[0].Length * 0.5);
                double to = aft + structure.Length() + Past;
                Assert.That(FirstWrong(structure, aft - Past, to, Step, ys), Is.EqualTo(""), ship);
                string wrong = "";
                foreach (HullSection section in structure.Sections)
                {
                    foreach (double at in new[] { section.X, NextDown(section.X), NextUp(section.X) })
                    {
                        wrong = WrongAt(structure, at, ys);
                        if (wrong != "")
                        {
                            break;
                        }
                    }

                    if (wrong != "")
                    {
                        break;
                    }
                }

                Assert.That(wrong, Is.EqualTo(""), ship + " at a middle");
            }
        }

        [Test]
        public void SectionsOutOfOrderFallBackToTheScan()
        {
            ShipStructure structure = new ShipStructure();
            structure.Sections = new List<HullSection>
            {
                Section(0.0, 2.0), Section(3.0, 2.0), Section(2.5, 1.0), Section(5.0, 2.0),
            };
            Assert.That(FirstWrong(structure, -2.0, 7.0, 0.01, new[] { 0.0, 0.5 }), Is.EqualTo(""));
        }

        [Test]
        public void AChangeToHerSectionsIsNeverAnsweredStale()
        {
            ShipStructure structure = new ShipStructure();
            HullSection first = Section(0.0, 2.0);
            structure.Sections = new List<HullSection> { first, Section(2.0, 2.0), Section(4.0, 2.0) };
            double[] ys = { 0.0, 0.5 };
            Assert.That(FirstWrong(structure, -2.0, 6.0, 0.01, ys), Is.EqualTo(""));
            first.X = 1.0;
            Assert.That(FirstWrong(structure, -2.0, 6.0, 0.01, ys), Is.EqualTo(""), "a section moved");
            structure.Sections.Add(Section(6.0, 2.0, 2.0));
            Assert.That(FirstWrong(structure, -2.0, 8.0, 0.01, ys), Is.EqualTo(""), "one appended");
        }

        /// <summary>
        /// The first (x, y, way) from one x to another where bisection and the scan
        /// differ, as text; empty where they never do.
        /// </summary>
        private static string FirstWrong(ShipStructure structure, double from, double to, double step, double[] ys)
        {
            int count = (int)Math.Ceiling((to - from) / step);
            for (int index = 0; index < count + 1; index++)
            {
                string wrong = WrongAt(structure, from + (index * step), ys);
                if (wrong != "")
                {
                    return wrong;
                }
            }

            return "";
        }

        private static string WrongAt(ShipStructure structure, double x, double[] ys)
        {
            foreach (double y in ys)
            {
                foreach (int way in new[] { 1, -1 })
                {
                    double found = structure.HalfBreadth(x, y, way);
                    double scanned = structure.HalfBreadthByScan(x, y, way);
                    if (BitConverter.DoubleToInt64Bits(found) != BitConverter.DoubleToInt64Bits(scanned))
                    {
                        return "x " + x + " y " + y + " way " + way + ": " + found + ", the scan " + scanned;
                    }
                }
            }

            return "";
        }

        private static HullSection Section(double x, double length, double halfWidth = 1.0)
        {
            HullSection section = new HullSection();
            section.X = x;
            section.Length = length;
            section.Outline = new[]
            {
                new Vec2(-halfWidth * 0.5, -1.0),
                new Vec2(halfWidth * 0.5, -1.0),
                new Vec2(halfWidth, 1.0),
                new Vec2(-halfWidth, 1.0),
            };
            return section;
        }

        private static double NextUp(double value) => Stepped(value, 1);

        private static double NextDown(double value) => Stepped(value, -1);

        /// <summary>The double next to a value towards a way's sign.</summary>
        private static double Stepped(double value, int way)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            if (value == 0.0)
            {
                return BitConverter.Int64BitsToDouble(1) * way;
            }

            bits += value > 0.0 ? way : -way;
            return BitConverter.Int64BitsToDouble(bits);
        }
    }
}
