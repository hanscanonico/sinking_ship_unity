using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_section_at.gd. ShipStructure.SectionAt()
    /// bisects her sections (#635): it answers exactly what walking them in order answers,
    /// for every ship, past her ends, across a missing section, and after her sections
    /// change.
    /// </summary>
    public class SectionAtTests
    {
        private static readonly string[] Ships = { "titanic", "small_titanic", "steamer", "trawler", "tug", "barque" };

        /// <summary>How finely x is swept, in metres, and how far past her ends.</summary>
        private const double Step = 0.037;
        private const double Past = 6.0;

        [Test]
        public void EveryShipAnswersAsTheScanDoes()
        {
            foreach (string ship in Ships)
            {
                ShipStructure structure = TestData.Structure(ship);
                double aft = structure.Sections[0].X - (structure.Sections[0].Length * 0.5);
                double x = aft - Past;
                string wrong = FirstWrong(structure, x, aft + structure.Length() + Past, Step);
                Assert.That(wrong, Is.EqualTo(""), ship);

                // Every end exactly, and the float either side of it.
                foreach (HullSection section in structure.Sections)
                {
                    double[] ends = { section.X - (section.Length * 0.5), section.X + (section.Length * 0.5) };
                    foreach (double end in ends)
                    {
                        foreach (double at in new[] { end, NextDown(end), NextUp(end) })
                        {
                            Assert.That(structure.SectionAt(at), Is.SameAs(structure.SectionAtByScan(at)));
                            Assert.That(structure.SectionsAsTheyStand()(at), Is.SameAs(structure.SectionAtByScan(at)), "as her sections stand");
                        }
                    }
                }
            }
        }

        [Test]
        public void AMissingSectionAndTouchingEnds()
        {
            ShipStructure structure = new ShipStructure();
            List<HullSection> sections = new List<HullSection>
            {
                Section(0.0, 2.0), null!, Section(2.0, 2.0), Section(4.0, 2.0), null!,
            };
            structure.Sections = sections;
            Assert.That(FirstWrong(structure, -3.0, 8.0, 0.01), Is.EqualTo(""));
            Assert.That(structure.SectionAt(1.0), Is.SameAs(sections[2]), "the fore end is out, the after in");
            Assert.That(structure.SectionAt(-1.0), Is.SameAs(sections[0]));
            Assert.That(structure.SectionAt(5.0), Is.Null, "her fore end is past her");
            Assert.That(structure.SectionAt(double.NaN), Is.Null);
        }

        [Test]
        public void OverlapsAndGapsAnswerAsTheScanDoes()
        {
            ShipStructure structure = new ShipStructure();
            structure.Sections = new List<HullSection>
            {
                Section(0.0, 2.0), Section(1.9, 2.0), Section(4.5, 2.0), Section(5.5, 2.0),
            };
            Assert.That(FirstWrong(structure, -2.0, 8.0, 0.01), Is.EqualTo(""));
        }

        [Test]
        public void SectionsOutOfOrderFallBackToTheScan()
        {
            ShipStructure structure = new ShipStructure();
            List<HullSection> sections = new List<HullSection>
            {
                Section(4.0, 2.0), Section(0.0, 2.0), Section(2.0, 6.0),
            };
            structure.Sections = sections;
            Assert.That(FirstWrong(structure, -2.0, 7.0, 0.01), Is.EqualTo(""));
            Assert.That(structure.SectionAt(0.5), Is.SameAs(sections[1]));
            Assert.That(structure.SectionAt(1.0), Is.SameAs(sections[2]));
        }

        [Test]
        public void AChangeToHerSectionsIsNeverAnsweredStale()
        {
            ShipStructure structure = new ShipStructure();
            HullSection first = Section(0.0, 2.0);
            structure.Sections = new List<HullSection> { first, Section(2.0, 2.0) };
            Assert.That(structure.SectionAt(2.5), Is.SameAs(structure.Sections[1]));
            structure.Sections.Add(Section(4.0, 2.0));
            Assert.That(structure.SectionAt(4.5), Is.SameAs(structure.Sections[2]), "one appended");
            first.Length = 6.0;
            Assert.That(structure.SectionAt(2.5), Is.SameAs(first), "a section lengthened");
            first.X = -10.0;
            Assert.That(structure.SectionAt(2.5), Is.SameAs(structure.Sections[1]), "a section moved");
            structure.Sections[1] = Section(2.0, 0.5);
            Assert.That(structure.SectionAt(2.5), Is.Null, "a section replaced");
            structure.Sections[1] = null!;
            Assert.That(FirstWrong(structure, -14.0, 7.0, 0.01), Is.EqualTo(""), "a section dropped");
        }

        /// <summary>
        /// The first x from one to another where bisection and the scan differ, or bisection over
        /// her sections as they stand (SectionsAsTheyStand: its index checked once, #312), as
        /// text; empty where they never do.
        /// </summary>
        private static string FirstWrong(ShipStructure structure, double from, double to, double step)
        {
            Func<double, HullSection?> standing = structure.SectionsAsTheyStand();
            int count = (int)Math.Ceiling((to - from) / step);
            for (int index = 0; index < count + 1; index++)
            {
                double x = from + (index * step);
                HullSection? found = structure.SectionAt(x);
                HullSection? scanned = structure.SectionAtByScan(x);
                if (!ReferenceEquals(found, scanned))
                {
                    return "x " + x + ": " + Named(found) + ", the scan " + Named(scanned);
                }

                HullSection? stood = standing(x);
                if (!ReferenceEquals(stood, scanned))
                {
                    return "x " + x + ": " + Named(stood) + " as her sections stand, the scan " + Named(scanned);
                }
            }

            return "";
        }

        private static string Named(HullSection? section)
        {
            return section == null ? "none" : "the section at " + section.X;
        }

        [Test]
        public void TheMatchsDataHashDoesNotSeeTheIndex()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            ShipStructure structure = config.Ship.Structure!;
            string before = config.DataHash();
            structure.SectionAt(0.0);
            Assert.That(config.DataHash(), Is.EqualTo(before));
        }

        private static HullSection Section(double x, double length)
        {
            HullSection section = new HullSection();
            section.X = x;
            section.Length = length;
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
