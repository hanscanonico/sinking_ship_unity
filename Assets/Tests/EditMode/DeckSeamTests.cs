using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Where a deck of hers reaches her shell it is drawn a plate's thickness inside it
    /// (ShipDrawing.Fitted), and her deck plating closes the seam (HullDrawing.Plating): open,
    /// the sun shone down it onto the top of her side under the deck, a serrated white line
    /// along the deckhead of her holds and cabins (#236).
    /// </summary>
    public class DeckSeamTests
    {
        [TestCase("steamer")]
        [TestCase("trawler")]
        public void NoSeamOpensBetweenADeckAndHerShell(string ship)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout(ship)!;
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, indoor, new MeshBuilder(1));
            List<Vector3[]> flats = Flats(open.ToMesh("open"));
            flats.AddRange(Flats(indoor.ToMesh("indoor")));
            HullShape shell = HullShape.Of(layout);
            int tried = 0;
            List<string> unclosed = new List<string>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                Rect2 area = platform.Area;
                for (double x = area.Position.X + 0.75; x < area.End.X - 0.75; x += 1.0)
                {
                    for (int way = -1; way <= 1; way += 2)
                    {
                        double breadth = shell.Breadth(x, platform.Height - HullDrawing.PlateDrop, way);
                        double edge = way > 0 ? area.End.Y : -area.Position.Y;
                        if (double.IsNaN(breadth) || edge < breadth || breadth < 1.0)
                        {
                            continue;
                        }

                        // A hair in from her shell, in the seam a deck brought in onto it leaves.
                        Vector3 at = Axes.Point(x, platform.Height, (breadth - 0.03) * way);
                        tried++;
                        if (!Covered(flats, at, ShipDrawing.DeckThickness))
                        {
                            unclosed.Add(platform.Name + " at x " + x.ToString("F2") + (way > 0 ? " to starboard" : " to port"));
                        }
                    }
                }
            }

            TestContext.WriteLine(ship + ": " + tried + " tried, " + unclosed.Count + " open");
            Assert.That(tried, Is.GreaterThan(10), "places a deck reaches her shell");
            Assert.That(unclosed, Is.Empty, string.Join("\n", unclosed.GetRange(0, System.Math.Min(20, unclosed.Count))));
        }

        /// <summary>
        /// Her deck plating reaches her side all along her, a hair in from it, where her side
        /// curves in to her bow too: plated in straight steps across her stations, it fell
        /// short of her faired bow at each, a sliver the sky showed through as a serrated white
        /// edge along her forecastle's deckhead (#236, the trawler's shot 80).
        /// </summary>
        [TestCase("trawler")]
        [TestCase("steamer")]
        [TestCase("barque")]
        public void HerPlatingReachesHerSideAlongHerCurves(string ship)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout(ship)!;
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, indoor, new MeshBuilder(1));
            List<Vector3[]> flats = Flats(open.ToMesh("open"));
            flats.AddRange(Flats(indoor.ToMesh("indoor")));
            HullShape shell = HullShape.Of(layout);
            int tried = 0;
            List<string> unreached = new List<string>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                Rect2 area = platform.Area;
                for (double x = area.Position.X + 0.5; x < area.End.X - 0.5; x += 0.05)
                {
                    for (int way = -1; way <= 1; way += 2)
                    {
                        double breadth = shell.Breadth(x, platform.Height - HullDrawing.PlateDrop, way);
                        if (double.IsNaN(breadth) || breadth < 0.5)
                        {
                            continue;
                        }

                        Vector3 at = Axes.Point(x, platform.Height, (breadth - 0.002) * way);
                        tried++;
                        if (!Covered(flats, at, ShipDrawing.DeckThickness))
                        {
                            unreached.Add(platform.Name + " at x " + x.ToString("F2") + (way > 0 ? " to starboard" : " to port"));
                        }
                    }
                }
            }

            TestContext.WriteLine(ship + ": " + tried + " tried, " + unreached.Count + " short");
            Assert.That(tried, Is.GreaterThan(100), "places along her side");
            Assert.That(unreached, Is.Empty, string.Join("\n", unreached.GetRange(0, System.Math.Min(20, unreached.Count))));
        }

        /// <summary>Whether a face looking up lies over a point, no further under it than a depth and not over it.</summary>
        private static bool Covered(List<Vector3[]> flats, Vector3 at, float depth)
        {
            Vector2 p = new Vector2(at.x, at.z);
            foreach (Vector3[] flat in flats)
            {
                Vector3 a = flat[0];
                if (a.y > at.y + 0.001f || a.y < at.y - depth)
                {
                    continue;
                }

                float d1 = Side(p, new Vector2(a.x, a.z), new Vector2(flat[1].x, flat[1].z));
                float d2 = Side(p, new Vector2(flat[1].x, flat[1].z), new Vector2(flat[2].x, flat[2].z));
                float d3 = Side(p, new Vector2(flat[2].x, flat[2].z), new Vector2(a.x, a.z));
                bool negative = d1 < 0f || d2 < 0f || d3 < 0f;
                bool positive = d1 > 0f || d2 > 0f || d3 > 0f;
                if (!(negative && positive))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A mesh's faces looking straight up, as triangles of three corners.</summary>
        private static List<Vector3[]> Flats(Mesh mesh)
        {
            List<Vector3[]> flats = new List<Vector3[]>();
            Vector3[] points = mesh.vertices;
            Vector3[] normals = mesh.normals;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] corners = mesh.GetTriangles(sub);
                for (int index = 0; index < corners.Length; index += 3)
                {
                    if (normals[corners[index]].y > 0.99f)
                    {
                        flats.Add(new[] { points[corners[index]], points[corners[index + 1]], points[corners[index + 2]] });
                    }
                }
            }

            return flats;
        }

        private static float Side(Vector2 p, Vector2 a, Vector2 b)
        {
            return ((p.x - b.x) * (a.y - b.y)) - ((a.x - b.x) * (p.y - b.y));
        }
    }
}
