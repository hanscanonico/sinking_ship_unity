using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_ship_structure_lint.gd. §5b.2's structure
    /// lint, run over every ship under Data/ships/ that has a structure: the shape of the
    /// physics' view of a ship, not any one ship's numbers.
    /// </summary>
    public class ShipStructureLintTests
    {
        /// <summary>How far apart two faces or a point and a face may stand and still meet, in metres.</summary>
        private const double Touch = 0.01;

        /// <summary>How much the cells' volume may differ from the sections' (est.).</summary>
        private const double Enclosed = 0.02;

        /// <summary>How far past an opening a point is out of its cell.</summary>
        private const double StepOut = 0.05;
        private const double AlongWall = 0.5;

        [Test]
        public void EveryEnclosedVolumeIsInACell()
        {
            Hydrostatics.Sea everything = Hydrostatics.Level(double.PositiveInfinity);
            foreach (string path in TestData.Structured)
            {
                ShipStructure structure = TestData.Structure(path);
                double enclosed = Hydrostatics.CutHull(structure.Sections, everything).Volume;
                double inCells = 0.0;
                foreach (FloodCell cell in structure.Cells)
                {
                    inCells += cell.Volume();
                }

                double off = (inCells - enclosed) / enclosed;
                TestContext.Out.WriteLine(
                    path + ": sections " + enclosed.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
                    + " m³, cells " + inCells.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " m³ ("
                    + (off * 100.0).ToString("+0.000;-0.000", System.Globalization.CultureInfo.InvariantCulture) + "%)");
                Assert.That(off, Is.EqualTo(0.0).Within(Enclosed), path + ": the cells hold what the hull encloses");
            }
        }

        [Test]
        public void TheSteamerHasAStructure()
        {
            Assert.That(TestData.Structured, Does.Contain("steamer"), "the steamer has a structure");
            Assert.That(TestData.Ship("steamer").Field("structure")!.IsNull, Is.False);
        }

        [Test]
        public void EveryRoomLiesInExactlyOneCell()
        {
            foreach (string path in TestData.Structured)
            {
                ShipLayout layout = TestData.Layout(path);
                ShipStructure structure = layout.Structure!;
                List<string> roomNames = new List<string>();
                foreach (ShipRoom room in layout.Rooms)
                {
                    roomNames.Add(room.Name);
                    Vec2 middle = room.Area.GetCenter();
                    Vec3 floorPoint = new Vec3(middle.X, room.FloorHeight + Touch, middle.Y).Held();
                    List<FloodCell> holding = CellsAt(structure, floorPoint);
                    Assert.That(holding.Count, Is.EqualTo(1), path + ": room " + room.Name + " stands in one cell");
                    List<FloodCell> listing = new List<FloodCell>();
                    foreach (FloodCell each in structure.Cells)
                    {
                        if (each.Rooms.Contains(room.Name))
                        {
                            listing.Add(each);
                        }
                    }

                    Assert.That(listing.Count, Is.EqualTo(1), path + ": one cell lists room " + room.Name);
                    if (holding.Count != 1 || listing.Count != 1)
                    {
                        continue;
                    }

                    FloodCell cell = holding[0];
                    Assert.That(listing[0], Is.SameAs(cell), path + ": room " + room.Name + " is listed by its cell");
                    foreach (Vec2 corner in new[] { room.Area.Position, room.Area.End })
                    {
                        Assert.That(
                            InBox(cell, new Vec3(corner.X, room.FloorHeight, corner.Y).Held(), Touch),
                            Is.True,
                            path + ": room " + room.Name + " lies wholly in " + cell.Name);
                    }
                }

                foreach (FloodCell cell in structure.Cells)
                {
                    foreach (string roomName in cell.Rooms)
                    {
                        Assert.That(roomNames, Does.Contain(roomName), path + ": " + cell.Name + " lists a room there is");
                    }
                }
            }
        }

        [Test]
        public void CellsDoNotOverlap()
        {
            foreach (string path in TestData.Structured)
            {
                List<FloodCell> cells = TestData.Structure(path).Cells;
                for (int i = 0; i < cells.Count; i++)
                {
                    for (int j = i + 1; j < cells.Count; j++)
                    {
                        double overlap = 1.0;
                        for (int axis = 0; axis < 3; axis++)
                        {
                            double from = Math.Max(cells[i].Low[axis], cells[j].Low[axis]);
                            double to = Math.Min(cells[i].High[axis], cells[j].High[axis]);
                            overlap *= Math.Max(to - from, 0.0);
                        }

                        Assert.That(
                            overlap,
                            Is.EqualTo(0.0).Within(1e-6),
                            path + ": " + cells[i].Name + " and " + cells[j].Name + " overlap");
                    }
                }
            }
        }

        [Test]
        public void EveryOpeningJoinsTwoCellsOrACellAndTheOutside()
        {
            foreach (string path in TestData.Structured)
            {
                ShipStructure structure = TestData.Structure(path);
                foreach (ShipOpening opening in structure.Openings)
                {
                    string what = path + ": opening " + opening.Name;
                    Assert.That(opening.Problems(), Is.Empty, what);
                    List<FloodCell> cells = new List<FloodCell>();
                    List<string> outside = new List<string>();
                    foreach (string place in opening.Joins)
                    {
                        int index = structure.CellNamed(place);
                        if (index != -1)
                        {
                            cells.Add(structure.Cells[index]);
                        }
                        else if (place == ShipOpening.Sea || place == ShipOpening.Sky)
                        {
                            outside.Add(place);
                        }
                    }

                    Assert.That(cells.Count + outside.Count, Is.EqualTo(2), what + " joins places there are");
                    Assert.That(cells.Count, Is.Not.EqualTo(0), what + " joins a cell");
                    int across = opening.Facing();
                    if (cells.Count == 0 || across == -1)
                    {
                        continue;
                    }

                    foreach (FloodCell each in cells)
                    {
                        Assert.That(RectIn(opening, each), Is.True, what + " lies in " + each.Name);
                    }

                    if (cells.Count == 2)
                    {
                        double at = opening.Centre[across];
                        bool shared =
                            (Math.Abs(cells[0].High[across] - at) < Touch && Math.Abs(cells[1].Low[across] - at) < Touch)
                            || (Math.Abs(cells[0].Low[across] - at) < Touch
                                && Math.Abs(cells[1].High[across] - at) < Touch);
                        Assert.That(shared, Is.True, what + " lies on the face its cells share");
                        continue;
                    }

                    // Past the rectangle: the sea outside the hull, away from her middle — a box
                    // may stand out of the hull's curve —, or the sky outside every cell, away
                    // from its cell's middle.
                    FloodCell cell = cells[0];
                    double middle = (cell.Low[across] + cell.High[across]) * 0.5;
                    if (outside[0] == ShipOpening.Sea)
                    {
                        middle = 0.0;
                    }

                    double step = opening.Centre[across] > middle ? StepOut : -StepOut;
                    Vec3 beyond = opening.Centre + new Vec3(
                        across == 0 ? step : 0.0, across == 1 ? step : 0.0, across == 2 ? step : 0.0);
                    if (outside[0] == ShipOpening.Sea)
                    {
                        Assert.That(InHull(structure, beyond), Is.False, what + " opens out of the hull");
                    }
                    else
                    {
                        Assert.That(CellsAt(structure, beyond).Count, Is.EqualTo(0), what + " opens to the sky");
                    }
                }
            }
        }

        [Test]
        public void EveryWatertightDoorSitsInAWall()
        {
            foreach (string path in TestData.Structured)
            {
                ShipStructure structure = TestData.Structure(path);
                foreach (ShipOpening opening in structure.Openings)
                {
                    if (opening.Kind != ShipOpening.OpeningKind.WatertightDoor)
                    {
                        continue;
                    }

                    ShipWall? holding = null;
                    foreach (ShipWall wall in structure.Walls)
                    {
                        int across = wall.Axis == ShipWall.WallAxis.Across ? 0 : 2;
                        int along = 2 - across;
                        Vec3 half = opening.Size * 0.5;
                        if (opening.Facing() == across
                            && Math.Abs(opening.Centre[across] - wall.At) < Touch
                            && opening.Centre[along] - half[along] >= wall.Span.X - Touch
                            && opening.Centre[along] + half[along] <= wall.Span.Y + Touch
                            && opening.Centre.Y - half.Y >= wall.Bottom - Touch
                            && opening.Centre.Y + half.Y <= wall.Top + Touch)
                        {
                            holding = wall;
                        }
                    }

                    Assert.That(holding, Is.Not.Null, path + ": " + opening.Name + " sits in a watertight wall");
                    if (holding != null)
                    {
                        foreach (string place in opening.Joins)
                        {
                            Assert.That(
                                holding.Cells,
                                Does.Contain(place),
                                path + ": " + opening.Name + " joins cells its wall parts");
                        }
                    }
                }
            }
        }

        [Test]
        public void EveryWallTopIsAtOrUnderTheDeckAbove()
        {
            foreach (string path in TestData.Structured)
            {
                ShipLayout layout = TestData.Layout(path);
                ShipStructure structure = layout.Structure!;
                foreach (ShipWall wall in structure.Walls)
                {
                    // The deck above: the lowest one over the wall higher than every floor of
                    // the cells it parts — a cell's own, or the highest of its rooms' under the
                    // wall's top where a floor stands inside it (the trawler's compartments,
                    // keel to deck).
                    double floors = double.NegativeInfinity;
                    foreach (string cellName in wall.Cells)
                    {
                        int cell = structure.CellNamed(cellName);
                        floors = Math.Max(floors, FloorOf(layout, cell, wall.Top));
                    }

                    int steps = Math.Max(1, (int)Math.Ceiling((wall.Span.Y - wall.Span.X) / AlongWall));
                    for (int step = 0; step < steps + 1; step++)
                    {
                        double along = SimMath.Lerp(wall.Span.X + Touch, wall.Span.Y - Touch, (double)step / steps);
                        double x = wall.Axis == ShipWall.WallAxis.Across ? wall.At : along;
                        double z = wall.Axis == ShipWall.WallAxis.Across ? along : wall.At;
                        double deck = double.PositiveInfinity;
                        foreach (ShipPlatform platform in layout.Platforms)
                        {
                            if (platform.Height > floors + Touch && platform.Contains(x, z))
                            {
                                deck = Math.Min(deck, platform.Height);
                            }
                        }

                        string over = "(" + TestData.Hundredths(x) + ", " + TestData.Hundredths(z) + ")";
                        Assert.That(
                            wall.Top <= deck + (Touch * 0.1),
                            Is.True,
                            path + ": " + wall.Name + "'s top at " + TestData.Hundredths(wall.Top) + " under the deck over "
                            + over);
                        Assert.That(
                            deck, Is.Not.EqualTo(double.PositiveInfinity), path + ": a deck over " + wall.Name + " at " + over);
                    }
                }
            }
        }

        [Test]
        public void EveryCellLeaksItsAir()
        {
            // A pocket loses its air through its cell's rivets and seams, by construction (est.
            // 10⁻³ m² per 1 000 m³, §5b.1): every cell has a leak, none rounded away to nothing,
            // or a pocket there would hold its air for ever (SH29).
            foreach (string path in TestData.Structured)
            {
                ShipStructure structure = TestData.Structure(path);
                foreach (FloodCell cell in structure.Cells)
                {
                    double perVolume = cell.LeakArea / cell.Volume();
                    Assert.That(
                        perVolume, Is.EqualTo(1e-6).Within(1e-8), path + ": " + cell.Name + "'s leak by its volume");
                }
            }
        }

        /// <summary>Whether a ship point stands inside a cell's box, within a margin of it.</summary>
        private static bool InBox(FloodCell cell, Vec3 point, double margin)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                if (point[axis] < cell.Low[axis] - margin || point[axis] > cell.High[axis] + margin)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The cells of a structure whose boxes hold a point.</summary>
        private static List<FloodCell> CellsAt(ShipStructure structure, Vec3 point)
        {
            List<FloodCell> found = new List<FloodCell>();
            foreach (FloodCell cell in structure.Cells)
            {
                if (InBox(cell, point, -Touch * 0.1))
                {
                    found.Add(cell);
                }
            }

            return found;
        }

        /// <summary>Whether an opening's rectangle lies within a cell's box.</summary>
        private static bool RectIn(ShipOpening opening, FloodCell cell)
        {
            Vec3 half = opening.Size * 0.5;
            return InBox(cell, opening.Centre - half, Touch) && InBox(cell, opening.Centre + half, Touch);
        }

        /// <summary>
        /// Whether a ship point stands inside the hull: inside the outline of the
        /// section whose stretch holds its x.
        /// </summary>
        private static bool InHull(ShipStructure structure, Vec3 point)
        {
            foreach (HullSection section in structure.Sections)
            {
                if (Math.Abs(point.X - section.X) > section.Length * 0.5)
                {
                    continue;
                }

                bool inside = false;
                Vec2[] outline = section.Outline;
                for (int index = 0; index < outline.Length; index++)
                {
                    Vec2 a = outline[index];
                    Vec2 b = outline[(index + 1) % outline.Length];
                    if ((a.Y > point.Y) != (b.Y > point.Y))
                    {
                        double z = a.X + ((point.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X));
                        if (point.Z < z)
                        {
                            inside = !inside;
                        }
                    }
                }

                return inside;
            }

            return false;
        }

        /// <summary>
        /// The floor of a layout's cell under a height: the highest of its rooms' there, or
        /// its box's bottom.
        /// </summary>
        private static double FloorOf(ShipLayout layout, int index, double under)
        {
            FloodCell cell = layout.Structure!.Cells[index];
            double highest = cell.Low.Y;
            foreach (ShipRoom room in layout.Rooms)
            {
                if (cell.Rooms.Contains(room.Name) && room.FloorHeight < under)
                {
                    highest = Math.Max(highest, room.FloorHeight);
                }
            }

            return highest;
        }
    }
}
