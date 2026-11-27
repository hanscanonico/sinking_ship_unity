using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_leakage.gd, test for test. Her
    /// boundaries that are not watertight leak (#513): every hatch trunk's casing weeps
    /// through its seams into each cell standing beside it, as does the end wall two of her
    /// deckhouses share. Each leak's area is the seams' gaps (tools/titanic_leakage.py, its
    /// sizes and their sources there): tenths of a millimetre along a few metres of seam per
    /// square metre of casing, never the casing opened.
    /// </summary>
    public class TitanicLeakageTests
    {
        /// <summary>
        /// A leak's area over the face it weeps through: at least a hundred-thousandth of it, at
        /// most a thousandth. Godot keeps the two in a Vector2, as 32-bit floats.
        /// </summary>
        private static readonly Vec2 Share = BoxBarge.Held(new Vec2(1e-5, 1e-3));

        private ShipStructure _structure = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("titanic");
        }

        [Test]
        public void EachTrunksCasingWeepsIntoEveryCellBesideIt()
        {
            int trunks = 0;
            foreach (FloodCell cell in _structure.Cells)
            {
                if (!cell.Name.EndsWith("_trunk", StringComparison.Ordinal))
                {
                    continue;
                }

                trunks += 1;
                List<KeyValuePair<string, double>> beside = Beside(cell.Name);
                Assert.That(beside.Count, Is.GreaterThan(0), cell.Name + " stands beside cells");
                foreach (KeyValuePair<string, double> other in beside)
                {
                    AssertWeeps(cell.Name, other.Key, other.Value);
                }
            }

            Assert.That(trunks, Is.GreaterThan(0), "her No. 1 hatch is trunked");
        }

        [Test]
        public void TheEndWallTwoOfHerHousesShareWeeps()
        {
            List<KeyValuePair<string, double>> beside = Beside("officers_house");
            int at = beside.FindIndex(pair => pair.Key == "staircase_house");
            Assert.That(at, Is.Not.EqualTo(-1), "the officers' house stands against the staircase's");
            if (at != -1)
            {
                AssertWeeps("staircase_house", "officers_house", beside[at].Value);
            }
        }

        /// <summary>
        /// The cells sharing a face standing up with a cell's, by name in her cells' order:
        /// each its face's area.
        /// </summary>
        private List<KeyValuePair<string, double>> Beside(string name)
        {
            FloodCell it = _structure.Cells[_structure.CellNamed(name)];
            List<KeyValuePair<string, double>> found = new List<KeyValuePair<string, double>>();
            foreach (FloodCell cell in _structure.Cells)
            {
                if (cell == it)
                {
                    continue;
                }

                foreach (int axis in new[] { 0, 2 })
                {
                    int other = 2 - axis;
                    bool touches = Math.Abs(cell.Low[axis] - it.High[axis]) < 1e-4
                        || Math.Abs(cell.High[axis] - it.Low[axis]) < 1e-4;
                    double tall = Math.Min(cell.High.Y, it.High.Y) - Math.Max(cell.Low.Y, it.Low.Y);
                    double wide = Math.Min(cell.High[other], it.High[other]) - Math.Max(cell.Low[other], it.Low[other]);
                    if (touches && tall > 1e-3 && wide > 1e-3)
                    {
                        // A cell found on both axes keeps its place and takes the later face, as
                        // a Godot Dictionary's key does.
                        int had = found.FindIndex(pair => pair.Key == cell.Name);
                        KeyValuePair<string, double> face = new KeyValuePair<string, double>(cell.Name, tall * wide);
                        if (had == -1)
                        {
                            found.Add(face);
                        }
                        else
                        {
                            found[had] = face;
                        }
                    }
                }
            }

            return found;
        }

        private ShipOpening? Leak(string a, string b)
        {
            foreach (ShipOpening opening in _structure.Openings)
            {
                if (opening.Kind == ShipOpening.OpeningKind.Leak && opening.Joins.Contains(a) && opening.Joins.Contains(b))
                {
                    return opening;
                }
            }

            return null;
        }

        private void AssertWeeps(string a, string b, double face)
        {
            ShipOpening? leak = Leak(a, b);
            Assert.That(leak, Is.Not.Null, a + " weeps into " + b);
            if (leak == null)
            {
                return;
            }

            double share = leak.FlowArea() / face;
            TestContext.Out.WriteLine(
                a + " → " + b + ": " + leak.FlowArea().ToString("F4", CultureInfo.InvariantCulture) + " m² over "
                + face.ToString("F1", CultureInfo.InvariantCulture) + " m²");
            Assert.That(share, Is.InRange(Share.X, Share.Y), a + "'s seams into " + b + ", a share of its face");
        }
    }
}
