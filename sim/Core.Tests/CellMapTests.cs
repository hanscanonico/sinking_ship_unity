using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_cell_map.gd. CellMap answers in slots
    /// along her and takes a point well inside her shell on trust (SH26): the same cell,
    /// everywhere in and round her, as trying every box in her cells' order and every
    /// poking box against her shell.
    /// </summary>
    public class CellMapTests
    {
        [Test]
        public void SlotsAndTheShellShortcutFindTheCellTheLongWayDoes()
        {
            ShipStructure structure = TestData.Structure("steamer");
            CellMap cells = new CellMap(structure);
            int differing = 0;
            int inside = 0;
            int tried = 0;

            // Half a metre along, on every whole and half metre her boxes start and end on; a
            // fifth of a metre across and up, through her shell and her boxes' faces.
            for (int along = 0; along < 85; along++)
            {
                double x = -21.0 + (along * 0.5);
                for (int up = 0; up < 70; up++)
                {
                    double y = -6.0 + (up * 0.2);
                    for (int across = 0; across < 61; across++)
                    {
                        Vec3 point = new Vec3(x, y, -6.0 + (across * 0.2));
                        int found = cells.CellAt(point);
                        tried++;
                        if (found != CellMap.None)
                        {
                            inside++;
                        }

                        if (found != TheLongWay(structure, point))
                        {
                            differing++;
                        }
                    }
                }
            }

            Assert.That(inside, Is.GreaterThan(tried / 10), "a fair share of the points are in her cells");
            Assert.That(differing, Is.EqualTo(0), "the same cell as the long way, at all " + tried + " points");
        }

        /// <summary>
        /// Every ship, deck on deck: the slots along her, each banded up her by Slot (CellAt
        /// tries only the cells of a point's band), find the cell the long way does — at seeded
        /// points through the box round all her cells, and at points on every box's faces and
        /// a hair either side of them, where a band's edge could part the two. A map made while
        /// her sections stand (CellMap(structure, true): her sections' index checked once, not at
        /// every point, #312) finds the same cell at every one of them.
        /// </summary>
        [TestCaseSource(typeof(TestData), nameof(TestData.Structured))]
        public void TheBandsUpHerFindTheCellTheLongWayDoes(string name)
        {
            ShipStructure structure = TestData.Structure(name);
            CellMap cells = new CellMap(structure);
            Aabb bounds = cells.BoxOf(0);
            for (int cell = 1; cell < cells.Count(); cell++)
            {
                bounds = bounds.Merge(cells.BoxOf(cell));
            }

            List<Vec3> points = new List<Vec3>();
            SimRng rng = new SimRng(17);
            for (int i = 0; i < 40000; i++)
            {
                points.Add(bounds.Position + new Vec3(
                    rng.Randf() * bounds.Size.X, (rng.Randf() * (bounds.Size.Y + 2.0)) - 1.0, rng.Randf() * bounds.Size.Z));
            }

            foreach (FloodCell cell in structure.Cells)
            {
                foreach (double y in new[] { cell.Low.Y, cell.High.Y })
                {
                    foreach (double off in new[] { -1e-9, 0.0, 1e-9 })
                    {
                        points.Add(new Vec3((cell.Low.X + cell.High.X) * 0.5, y + off, (cell.Low.Z + cell.High.Z) * 0.5));
                    }
                }
            }

            CellMap standing = new CellMap(structure, true);
            int differing = 0;
            int standingDiffers = 0;
            int inside = 0;
            foreach (Vec3 point in points)
            {
                int found = cells.CellAt(point);
                inside += found != CellMap.None ? 1 : 0;
                differing += found != TheLongWay(structure, point) ? 1 : 0;
                standingDiffers += standing.CellAt(point) != found ? 1 : 0;
            }

            Assert.That(inside, Is.GreaterThan(points.Count / 10), "a fair share of the points are in her cells");
            Assert.That(differing, Is.EqualTo(0), "the same cell as the long way, at all " + points.Count + " points");
            Assert.That(standingDiffers, Is.EqualTo(0), "the same cell with her sections standing, at all " + points.Count + " points");
        }

        /// <summary>
        /// The cell a ship point lies in, found the long way: every box in order, one
        /// that pokes outside her hull only where the point is inside her shell.
        /// </summary>
        private static int TheLongWay(ShipStructure structure, Vec3 shipPoint)
        {
            for (int index = 0; index < structure.Cells.Count; index++)
            {
                FloodCell cell = structure.Cells[index];
                Vec3 low = cell.Low;
                Vec3 high = cell.High;
                if (shipPoint.X < low.X || shipPoint.X >= high.X)
                {
                    continue;
                }

                if (shipPoint.Y < low.Y || shipPoint.Y >= high.Y)
                {
                    continue;
                }

                if (shipPoint.Z < low.Z || shipPoint.Z >= high.Z)
                {
                    continue;
                }

                if (cell.Shape < 1.0)
                {
                    HullSection? section = structure.SectionAt(shipPoint.X);
                    if (section == null)
                    {
                        continue;
                    }

                    int side = shipPoint.Z >= 0.0 ? 1 : -1;
                    double shell = section.ShellAt(shipPoint.Y, side);
                    if (double.IsNaN(shell) || shipPoint.Z * side > shell * side)
                    {
                        continue;
                    }
                }

                return index;
            }

            return CellMap.None;
        }

        [Test]
        public void HerCellsHoldAnEyeNoRoomFloorDoes()
        {
            // The freighter's engine room ladder, and swimming in her flooded galley: no room's
            // floor holds the feet there, but she is round them all the same (her cells), as
            // the spray and dust drawn only outdoors ask (SinkingFx), feet and eye alike.
            ShipLayout layout = TestData.Layout("freighter");
            RoomIndex rooms = new RoomIndex(layout);
            CellMap cells = new CellMap(layout.Structure!);
            double step = TestData.Rules().StepHeight;
            foreach (Vec3 feet in new[] { new Vec3(-71.9, -3.2, 5.8).Held(), new Vec3(-76.1, 0.7, -0.3).Held() })
            {
                Assert.That(rooms.RoomAt(feet, step), Is.EqualTo(-1), "no room's floor at " + feet);
                foreach (double up in new[] { 0.0, 1.6 })
                {
                    Vec3 at = (feet + (Vec3.Up * up)).Held();
                    Assert.That(cells.CellAt(at), Is.Not.EqualTo(CellMap.None), "inside her at " + at);
                }
            }
        }
    }
}
