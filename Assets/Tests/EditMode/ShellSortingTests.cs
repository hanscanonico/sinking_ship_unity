using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The inside of her plating sorted indoors or out (ShipDrawing.Indoors): under her deck it looks into her, even where her drawn shell stands outside the sim's hull.
    /// </summary>
    public class ShellSortingTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data")).Layout(name)!;
        }

        /// <summary>
        /// Below her weather deck the inside of her plating looks into her, all of it: where her
        /// drawn shell stands outside the sim's hull, as at a tug's bow, its plates had been
        /// sorted into the open air one by one, a fan of sky-lit white and unlit black (#177).
        /// </summary>
        [TestCase("tug")]
        [TestCase("trawler")]
        public void TheInsideOfHerPlatingBelowHerDeckIsIndoors(string name)
        {
            ShipLayout layout = Ship(name);
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, new MeshBuilder(ShipDrawing.Paints), new MeshBuilder(1));
            Mesh drawn = open.ToMesh("drawn");
            Vector3[] points = drawn.vertices;
            int[] inside = drawn.GetTriangles((int)ShipPaint.Ceiling);
            HullShape shell = new HullShape(layout.Structure!);

            // Her plates where her forefoot fans in to her stem, within a hand of her keel, aside.
            List<string> outdoors = new List<string>();
            for (int corner = 0; corner + 2 < inside.Length; corner += 3)
            {
                Vector3 a = points[inside[corner]];
                Vector3 b = points[inside[corner + 1]];
                Vector3 c = points[inside[corner + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                Vector3 middle = (a + b + c) / 3f;
                if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < -0.5f && Mathf.Abs(normal.x) > 0.3f && middle.y > shell.Keel(middle.z) + 0.3)
                {
                    outdoors.Add(Axes.ToSim((a + b + c) / 3f).ToString());
                }
            }

            Assert.That(outdoors, Is.Empty, name + ": the inside of her plating under her deck drawn in the open air");
        }
    }
}
