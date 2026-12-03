using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her faces are cut along the outside face of a house's wall (ShipDrawing.Seams), so no piece
    /// runs on past it from a room to the open air: a piece of deck did under the Titanic's
    /// verandah café windows, and a piece of wall in a corner of the café, each sorted out of
    /// doors by its middle, and the strip of it in the room was drawn in the sky's light (#236).
    /// </summary>
    public class DeckSeamsTests
    {
        private static ShipLayout Titanic()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data")).Layout("titanic")!;
        }

        /// <summary>The shares a piece of A deck from inside the café out past its port wall is cut at, across the wall.</summary>
        private static List<float> AcrossTheCafesWall(ShipLayout titanic, Vec3 from, Vec3 to)
        {
            Action<Vector3, Vector3, Vector3, List<float>, List<float>> seams = ShipDrawing.Seams(titanic, ShipDrawing.Indoors(titanic))!;
            Vector3 corner = Axes.Point(from);
            Vector3 across = Axes.Point(to) - corner;
            Vector3 along = Axes.Point(new Vec3(from.X + 1.0, from.Y, from.Z)) - corner;
            List<float> columns = new List<float> { 0f, 1f };
            List<float> rows = new List<float> { 0f, 1f };
            seams(corner, across, along, columns, rows);
            return columns;
        }

        [Test]
        public void ADeckIsCutAtTheOutsideFaceOfTheCafesPortWall()
        {
            ShipLayout titanic = Titanic();

            // Her A deck at 5.5 m, from 0.1 m inside the café's port wall (its inner face at z -9.525,
            // its outer at -9.725) out 0.6 m onto her promenade, under a window of it.
            List<float> cuts = AcrossTheCafesWall(titanic, new Vec3(-70.3, 5.5, -9.425), new Vec3(-70.3, 5.5, -10.025));
            float outside = (float)((9.725 - 9.425) / 0.6);
            Assert.That(cuts.Exists(cut => Mathf.Abs(cut - outside) < 1e-3f), Is.True, "cut at " + string.Join(", ", cuts));
        }

        [Test]
        public void ADeckInsideARoomIsNotCut()
        {
            ShipLayout titanic = Titanic();

            // The middle of the café's floor: no wall stands there.
            List<float> cuts = AcrossTheCafesWall(titanic, new Vec3(-70.3, 5.5, -7.0), new Vec3(-70.3, 5.5, -6.4));
            Assert.That(cuts, Is.EqualTo(new List<float> { 0f, 1f }));
        }
        [Test]
        public void AWallIsCutWhereTheCafesCornerMeetsTheOpenAir()
        {
            ShipLayout titanic = Titanic();
            Action<Vector3, Vector3, Vector3, List<float>, List<float>> seams = ShipDrawing.Seams(titanic, ShipDrawing.Indoors(titanic))!;

            // The face of the block forward of the café's aft corner that looks into the café: the
            // box aft of the café stands across the part of it aft of x -74.9375, out of doors.
            Vector3 corner = Axes.Point(new Vec3(-77.6875, 5.5, -3.0625));
            Vector3 across = Axes.Point(new Vec3(-73.8125, 5.5, -3.0625)) - corner;
            Vector3 up = Vector3.up * 2.875f;
            List<float> columns = new List<float> { 0f, 1f };
            List<float> rows = new List<float> { 0f, 1f };
            seams(corner, across, up, columns, rows);
            float behind = (float)((77.6875 - 74.9375) / 3.875);
            Assert.That(columns.Exists(cut => Mathf.Abs(cut - behind) < 1e-3f), Is.True, "cut at " + string.Join(", ", columns));
            Assert.That(rows, Is.EqualTo(new List<float> { 0f, 1f }));
        }
    }
}
