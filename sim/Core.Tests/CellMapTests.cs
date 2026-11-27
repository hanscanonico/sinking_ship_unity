using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_cell_map.gd. CellMap answers in slots
    /// along her and takes a point well inside her shell on trust (SH26): the same cell,
    /// everywhere in and round her, as trying every box in her cells' order and every
    /// poking box against her shell.
    /// test_her_cells_hold_an_eye_no_room_floor_does waits for RoomIndex and ShipLayout.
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
    }
}
