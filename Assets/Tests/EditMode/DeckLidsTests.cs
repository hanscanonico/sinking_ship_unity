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
    /// Her open decks kept from the drawn sea while they stand clear of it (DeckLids, #234): the
    /// tug's deck stands lower than the sea's waves, which were drawn foaming over it at the
    /// start of a match. Every open deck is lidded, no deck a room covers is, and a lid shows
    /// only while its deck stands clear of the sea.
    /// </summary>
    public class DeckLidsTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data")).Layout(name)!;
        }

        [TestCase("tug")]
        [TestCase("trawler")]
        [TestCase("steamer")]
        public void HerOpenDecksAreLiddedAndNoRoomIs(string ship)
        {
            ShipLayout layout = Ship(ship);
            Func<Vector3, bool> indoors = ShipDrawing.Indoors(layout)!;
            List<Vector3[]> tiles = DeckLids.Tiles(layout, indoors);
            Assert.That(tiles.Count, Is.GreaterThan(2), ship + "'s open decks have no lids");
            foreach (Vector3[] tile in tiles)
            {
                Vector3 middle = (tile[0] + tile[1] + tile[2] + tile[3]) * 0.25f;
                Assert.That(indoors(middle + (Vector3.up * 0.5f)), Is.False, ship + ": a lid over a room's floor");
                Assert.That(Vector3.Distance(tile[0], tile[2]), Is.LessThanOrEqualTo((float)(DeckLids.Tile * Math.Sqrt(2.0)) + 1e-3f));
            }
        }

        [TestCase("tug")]
        [TestCase("steamer")]
        public void EachLidIsDrawnOverItsTileFacingUp(string ship)
        {
            // Every lid is the one square set over its tile and stretched to it (DeckLids.Square):
            // its corners, where it is drawn, are its tile's, and it faces her up as each did drawn alone.
            ShipLayout layout = Ship(ship);
            List<Vector3[]> tiles = DeckLids.Tiles(layout, ShipDrawing.Indoors(layout));
            GameObject holder = new GameObject(ship);
            Material excluder = new Material(Shader.Find("HDRP/Unlit"));
            try
            {
                DeckLids lids = new DeckLids(tiles, holder.transform, excluder, 1u);
                MeshFilter[] drawn = holder.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(drawn.Length, Is.EqualTo(tiles.Count));
                Mesh square = DeckLids.Square();
                Vector3[] corners = square.vertices;
                int[] triangles = square.triangles;
                for (int lid = 0; lid < tiles.Count; lid++)
                {
                    Assert.That(drawn[lid].sharedMesh, Is.SameAs(square));
                    for (int corner = 0; corner < 4; corner++)
                    {
                        Vector3 at = drawn[lid].transform.TransformPoint(corners[corner]);
                        Assert.That(Vector3.Distance(at, tiles[lid][corner]), Is.LessThan(1e-4f), ship + ": lid " + lid + ", corner " + corner);
                    }

                    // Wound as each lid drawn alone was, whichever way its tile's corners ran: facing up.
                    Vector3 a = drawn[lid].transform.TransformPoint(corners[triangles[0]]);
                    Vector3 b = drawn[lid].transform.TransformPoint(corners[triangles[1]]);
                    Vector3 c = drawn[lid].transform.TransformPoint(corners[triangles[2]]);
                    Assert.That(Vector3.Cross(b - a, c - a).y, Is.GreaterThan(0f), ship + ": lid " + lid + " faces up");
                }

                Assert.That(lids.Count, Is.EqualTo(tiles.Count));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                UnityEngine.Object.DestroyImmediate(excluder);
            }
        }

        [Test]
        public void ALidShowsOnlyWhileItsDeckIsClearOfTheSea()
        {
            ShipLayout layout = Ship("tug");
            GameObject holder = new GameObject("tug");
            Material excluder = new Material(Shader.Find("HDRP/Unlit"));
            try
            {
                DeckLids lids = new DeckLids(layout, ShipDrawing.Indoors(layout), holder.transform, excluder, 1u);
                Assert.That(lids.Count, Is.GreaterThan(2));
                // Floating as loaded: her waterline on the sea's mean face.
                holder.transform.position = Vector3.up * (float)-layout.Structure!.WaterlineY;
                lids.Show(holder.transform);
                int shown = 0;
                foreach (MeshRenderer lid in holder.GetComponentsInChildren<MeshRenderer>())
                {
                    shown += lid.enabled ? 1 : 0;
                }

                Assert.That(shown, Is.GreaterThan(0), "her dry deck is the sea's");
                holder.transform.position = Vector3.down * 20f;
                lids.Show(holder.transform);
                foreach (MeshRenderer lid in holder.GetComponentsInChildren<MeshRenderer>())
                {
                    Assert.That(lid.enabled, Is.False, "a deck under the sea kept from it");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                UnityEngine.Object.DestroyImmediate(excluder);
            }
        }
    }
}
