using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_cells_under.gd. CellMap.CellsUnder()
    /// walks a point's column down once (its cells picked out, its hull section found
    /// once): it answers exactly what asking CellAt() under each floor in turn answers, on
    /// every ship, in her frame and in one turned along another axis (Faces).
    /// The four tests of NativeWater's chains_under and cells_at are not ported: the
    /// extension is not, nor the CellMap functions that only hand it her cells.
    /// </summary>
    public class CellsUnderTests
    {
        private static readonly string[] Ships = { "titanic", "small_titanic", "steamer", "trawler", "tug", "barque" };

        /// <summary>How many points are tried anywhere in her box round her cells, besides her cells' own.</summary>
        private const int Scattered = 600;

        [Test]
        public void EveryShipAnswersAsCellAtDoes()
        {
            foreach (string ship in Ships)
            {
                ShipStructure structure = TestData.Structure(ship);
                CellMap cells = new CellMap(structure);
                Assert.That(FirstWrong(cells, Points(structure, Basis.Identity)), Is.EqualTo(""), ship);
            }
        }

        [Test]
        public void ATurnedFrameAnswersAsCellAtDoes()
        {
            Basis toShip = new Basis(Vec3.Forward, SimMath.Pi * 0.5);
            foreach (string ship in new[] { Ships[1], Ships[2] })
            {
                ShipStructure structure = TestData.Structure(ship);
                CellMap cells = new CellMap(structure, toShip);
                Assert.That(FirstWrong(cells, Points(structure, toShip)), Is.EqualTo(""), ship);
                Assert.That(new CellMap(structure).Framed(toShip).Count(), Is.EqualTo(cells.Count()));
            }
        }

        /// <summary>
        /// Every cell's floor corners and middle, a point a hair over each corner and one just
        /// outside it, and points scattered through the box round them all — in the frame
        /// a basis takes to ship space.
        /// </summary>
        private static List<Vec3> Points(ShipStructure structure, Basis toShip)
        {
            List<Vec3> points = new List<Vec3>();
            Aabb box = default;
            foreach (FloodCell cell in structure.Cells)
            {
                Vec3 low = cell.Low;
                Vec3 high = cell.High;
                box = points.Count == 0 ? new Aabb(low, high - low) : box.Merge(new Aabb(low, high - low));
                Vec3[] corners =
                {
                    low,
                    new Vec3(high.X, low.Y, low.Z),
                    new Vec3(low.X, low.Y, high.Z),
                    new Vec3(high.X, low.Y, high.Z),
                };
                foreach (Vec3 corner in corners)
                {
                    points.Add(corner);
                    points.Add(corner + new Vec3(0.0, 0.004, 0.0));
                    points.Add(corner - new Vec3(0.001, 0.0, 0.001));
                }

                points.Add((low + high) * 0.5);
            }

            SimRng rng = new SimRng(635);
            for (int index = 0; index < Scattered; index++)
            {
                double x = rng.Randf();
                double y = rng.Randf();
                double z = rng.Randf();
                points.Add(box.Position + (box.Size * new Vec3(x, y, z)));
            }

            Basis toFrame = toShip.Transposed();
            for (int index = 0; index < points.Count; index++)
            {
                points[index] = toFrame * points[index];
            }

            return points;
        }

        /// <summary>The first point whose CellsUnder differs from walking CellAt down, or "".</summary>
        private static string FirstWrong(CellMap cells, List<Vec3> points)
        {
            foreach (Vec3 point in points)
            {
                List<int> walked = new List<int>();
                Vec3 under = point;
                int cell = cells.CellAt(under);
                while (cell != CellMap.None)
                {
                    walked.Add(cell);
                    under = under.WithY(cells.FloorOf(cell));
                    under = under.WithY(under.Y - CellMap.Dry);
                    cell = cells.CellAt(under);
                }

                List<int> found = cells.CellsUnder(point);
                if (!Same(found, walked))
                {
                    return point + ": " + string.Join(",", found) + ", not " + string.Join(",", walked);
                }
            }

            return "";
        }

        private static bool Same(List<int> a, List<int> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int index = 0; index < a.Count; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
