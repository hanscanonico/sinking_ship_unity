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
    /// Her shell closed over at her sheer (HullDrawing.Lid): only where she has no open deck a bulwark under it, and with no slot left between a deck at her sheer and the next stretch's lid.
    /// </summary>
    public class HullLidTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data")).Layout(name)!;
        }

        /// <summary>
        /// Over every place a body is put down on her open decks, nothing is drawn facing up
        /// within a body's height that her data does not have there: her shell's lid at her
        /// sheer stood a metre over a trawler's working deck and a tug's towing deck, its planks
        /// cutting every brawler on them at the chest (#174).
        /// </summary>
        [TestCase("trawler")]
        [TestCase("tug")]
        [TestCase("steamer")]
        public void NoDeckIsDrawnOverHerOpenDecksAtABodysHeight(string name)
        {
            ShipLayout layout = Ship(name);
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, new MeshBuilder(ShipDrawing.Paints), new MeshBuilder(1));
            Mesh drawn = open.ToMesh("drawn");
            Vector3[] points = drawn.vertices;
            int[] planks = drawn.GetTriangles((int)ShipPaint.Deck);
            int standing = 0;
            foreach (Vec3 spawn in layout.Spawns)
            {
                bool roofed = false;
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    roofed |= platform.Height > spawn.Y + 0.1 && platform.Contains(spawn.X, spawn.Z);
                }

                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    bool under = blocker.Shape == ShipBlocker.BlockerShape.Box
                        ? spawn.X >= blocker.Area.Position.X && spawn.X <= blocker.Area.End.X
                            && spawn.Z >= blocker.Area.Position.Y && spawn.Z <= blocker.Area.End.Y
                        : new Vec2(spawn.X, spawn.Z).DistanceTo(blocker.Centre) <= blocker.Radius;
                    roofed |= under && blocker.Top > spawn.Y + 0.1;
                }

                if (roofed)
                {
                    continue;
                }

                standing++;
                Vector3 at = Axes.Point(spawn);
                for (int corner = 0; corner + 2 < planks.Length; corner += 3)
                {
                    if (Over(at, points[planks[corner]], points[planks[corner + 1]], points[planks[corner + 2]], out float height))
                    {
                        Assert.That(
                            height <= at.y + 0.3f || height >= at.y + 1.8f,
                            Is.True,
                            name + ": planks drawn " + (height - at.y) + " m over the deck at " + spawn);
                    }
                }
            }

            Assert.That(standing, Is.GreaterThan(0), "some of her spawns stand in the open");
        }

        /// <summary>
        /// Her forecastle deck ends at its wall short of her next section, and from there to the
        /// stem her lid closes her at her sheer: no slot is left open between them, down into
        /// her bow, black at the foot of the wall (#172).
        /// </summary>
        [Test]
        public void NoSlotOpensBetweenHerForecastleAndHerBow()
        {
            ShipLayout layout = Ship("steamer");
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, new MeshBuilder(ShipDrawing.Paints), new MeshBuilder(1));
            Mesh drawn = open.ToMesh("drawn");
            Vector3[] points = drawn.vertices;
            int[] planks = drawn.GetTriangles((int)ShipPaint.Deck);
            for (double x = 19.6; x < 22.0; x += 0.1)
            {
                bool closed = false;
                Vector3 at = Axes.Point(x, 1.8, 0.0);
                for (int corner = 0; corner + 2 < planks.Length && !closed; corner += 3)
                {
                    closed = Over(at, points[planks[corner]], points[planks[corner + 1]], points[planks[corner + 2]], out float height)
                        && Mathf.Abs(height - 1.8f) < 0.05f;
                }

                Assert.That(closed, Is.True, "no deck at her sheer at x " + x.ToString("0.0"));
            }
        }

        /// <summary>The height of a triangle over a point of her plane (Unity's x and z), if it lies over it.</summary>
        private static bool Over(Vector3 point, Vector3 a, Vector3 b, Vector3 c, out float height)
        {
            height = 0f;
            float d = ((b.z - c.z) * (a.x - c.x)) + ((c.x - b.x) * (a.z - c.z));
            if (Mathf.Abs(d) < 1e-9f)
            {
                return false;
            }

            float u = (((b.z - c.z) * (point.x - c.x)) + ((c.x - b.x) * (point.z - c.z))) / d;
            float v = (((c.z - a.z) * (point.x - c.x)) + ((a.x - c.x) * (point.z - c.z))) / d;
            float w = 1f - u - v;
            if (u < 0f || v < 0f || w < 0f)
            {
                return false;
            }

            height = (u * a.y) + (v * b.y) + (w * c.y);
            return true;
        }
    }
}
