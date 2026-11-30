using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>The cell overlay's shapes (CellShapes, the Godot game's CellOverlay): its water cut to a level, its sheet, its dashes and where its names stand.</summary>
    public class CellOverlayTests
    {
        private static FloodCell Cell(string name, double x0, double x1, double y0 = 0.0, double y1 = 3.0, double z0 = -2.0, double z1 = 2.0)
        {
            return new FloodCell { Name = name, Low = new Vec3(x0, y0, z0), High = new Vec3(x1, y1, z1) };
        }

        [Test]
        public void TheCommandLineAsksForTheCells()
        {
            Assert.That(MatchArguments.Parse(new[] { "game.exe", "--observer", "--observer-cells" }).ObserverCells, Is.True);
            Assert.That(MatchArguments.Parse(new[] { "game.exe", "--observer" }).ObserverCells, Is.False);
        }

        [Test]
        public void AFaceIsCutToWhatLiesUnderTheLevel()
        {
            Vector3[] box = CellShapes.Corners(Vector3.zero, new Vector3(2f, 2f, 2f));
            List<Vector3> side = CellShapes.Face(box, 0);
            List<Vector3> under = CellShapes.Under(side, 0.5f);
            Assert.That(under.Count, Is.EqualTo(4));
            foreach (Vector3 point in under)
            {
                Assert.That(point.y, Is.LessThanOrEqualTo(0.5f + 1e-5f));
            }

            Assert.That(CellShapes.Under(side, -1f), Is.Empty, "a level under the box wets nothing");
            Assert.That(CellShapes.Over(side, 0.5f).Count, Is.EqualTo(4));
        }

        [Test]
        public void TheSheetCrossesTheBoxAtItsLevel()
        {
            Vector3[] box = CellShapes.Corners(Vector3.zero, new Vector3(2f, 2f, 4f));
            List<Vector3> sheet = CellShapes.Sheet(box, 1f);
            Assert.That(sheet.Count, Is.EqualTo(4));
            foreach (Vector3 point in sheet)
            {
                Assert.That(point.y, Is.EqualTo(1f).Within(1e-5f));
            }

            Assert.That(CellShapes.Sheet(box, 3f), Is.Empty, "over the box: no sheet");
            Assert.That(CellShapes.Reach(box), Is.EqualTo(new Vector2(0f, 2f)));
        }

        [Test]
        public void AVoidsEdgeIsDashedWithADashAtEachEnd()
        {
            List<Vector2> dashes = CellShapes.Dashes(3.0f, 0.4f, 0.25f);
            Assert.That(dashes.Count, Is.EqualTo(5));
            Assert.That(dashes[0].x, Is.EqualTo(0f));
            Assert.That(dashes[dashes.Count - 1].y, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(CellShapes.Dashes(0.1f, 0.4f, 0.25f).Count, Is.EqualTo(1), "a short edge one dash");
        }

        [Test]
        public void NamesOverOneStretchAreSpreadAlongIt()
        {
            List<FloodCell> cells = new List<FloodCell>
            {
                Cell("hold", 0.0, 12.0, 0.0, 3.0, -2.0, 2.0),
                Cell("bilge", 0.0, 12.0, -1.0, 0.0, -2.0, 2.0),
                Cell("boiler", 12.0, 24.0),
            };
            Vec3[] spots = CellShapes.NameSpots(cells);
            Assert.That(spots[0].X, Is.EqualTo(4.0).Within(1e-9), "the higher first along her");
            Assert.That(spots[1].X, Is.EqualTo(8.0).Within(1e-9));
            Assert.That(spots[2], Is.EqualTo(new Vec3(18.0, 1.5, 0.0)), "alone on its stretch: its middle");
        }

        [Test]
        public void NarrowCellsSideBySideTakeTurnsLowAndHigh()
        {
            List<FloodCell> cells = new List<FloodCell>
            {
                Cell("a", 0.0, 3.0),
                Cell("b", 3.0, 6.0),
                Cell("c", 6.0, 9.0),
                Cell("wide", 9.0, 20.0),
            };
            Vec3[] spots = CellShapes.NameSpots(cells);
            Assert.That(spots[0].Y, Is.EqualTo(0.75).Within(1e-9), "the aftmost low");
            Assert.That(spots[1].Y, Is.EqualTo(2.25).Within(1e-9), "the next high");
            Assert.That(spots[2].Y, Is.EqualTo(0.75).Within(1e-9), "then low again");
            Assert.That(spots[3].Y, Is.EqualTo(1.5).Within(1e-9), "a wide cell keeps its middle");
        }
    }
}
