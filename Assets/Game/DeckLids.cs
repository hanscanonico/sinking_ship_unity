using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// The sea kept off her open decks while they stand clear of it (#234): the drawn sea's
    /// waves reach higher than a low ship's freeboard — the tug's is 0.7 m —, and nothing over
    /// an open deck was in the sea's excluder, so on a deck the sim has dry the sea's foaming
    /// face was drawn across her planks round people's feet. Each open deck of hers — a
    /// platform no room covers — is laid in tiles at most Tile across, each a lid a hair over
    /// the deck's planks facing up, in the sea's excluder, shown only while all its corners
    /// stand Clear of the sea's mean face where her node now stands: once the sea comes over
    /// that part of her deck, it is the sea's and drawn there. Facing up and lying on the
    /// planks, a lid hides the sea only where the deck itself is seen, never beside her.
    /// Drawn only, from her data and her pose; nothing of the match reads it.
    /// </summary>
    public sealed class DeckLids
    {
        /// <summary>How far over its deck a lid lies, in metres, and how far across a tile is at most.</summary>
        public const double Over = 0.004;
        public const double Tile = 3.0;

        /// <summary>How clear of the sea's mean face a tile's lowest corner must stand for its lid to show: its waves' reach (WaistLids.Clear).</summary>
        public const float Clear = WaistLids.Clear;

        /// <summary>How far over a deck the point asked whether a room covers it is.</summary>
        private const float Probe = 0.5f;

        private readonly List<MeshRenderer> _lids = new List<MeshRenderer>();
        private readonly List<Vector3[]> _corners = new List<Vector3[]>();

        public int Count => _lids.Count;

        /// <summary>The open decks' tiles of a layout, each the corners of its lid in her ship space, in Unity's axes; none where a room covers the deck.</summary>
        public static List<Vector3[]> Tiles(ShipLayout layout, Func<Vector3, bool>? indoors)
        {
            List<Vector3[]> tiles = new List<Vector3[]>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                Rect2 area = platform.Area;
                int alongs = Math.Max(1, (int)Math.Ceiling(area.Size.X / Tile));
                int acrosses = Math.Max(1, (int)Math.Ceiling(area.Size.Y / Tile));
                double height = platform.Height + Over;
                for (int along = 0; along < alongs; along++)
                {
                    for (int across = 0; across < acrosses; across++)
                    {
                        double x0 = area.Position.X + (area.Size.X * along / alongs);
                        double x1 = area.Position.X + (area.Size.X * (along + 1) / alongs);
                        double z0 = area.Position.Y + (area.Size.Y * across / acrosses);
                        double z1 = area.Position.Y + (area.Size.Y * (across + 1) / acrosses);
                        Vector3 middle = Axes.Point((x0 + x1) * 0.5, platform.Height + Probe, (z0 + z1) * 0.5);
                        if (indoors != null && indoors(middle))
                        {
                            continue;
                        }

                        tiles.Add(new[]
                        {
                            Axes.Point(x0, height, z0),
                            Axes.Point(x1, height, z0),
                            Axes.Point(x1, height, z1),
                            Axes.Point(x0, height, z1),
                        });
                    }
                }
            }

            return tiles;
        }

        public DeckLids(ShipLayout layout, Func<Vector3, bool>? indoors, Transform holder, Material excluder, uint layers)
            : this(Tiles(layout, indoors), holder, excluder, layers)
        {
        }

        /// <summary>
        /// A lid over each tile of her open decks (Tiles, worked out ahead where it may be), under
        /// her node: every one the same square (Square), set over its tile and stretched to it.
        /// A mesh of its own for each, a Titanic's thousands of lids were near a fifth of a second
        /// of her load's main thread a piece, and as many buffers made on the graphics card (#312).
        /// </summary>
        public DeckLids(List<Vector3[]> tiles, Transform holder, Material excluder, uint layers)
        {
            if (tiles.Count == 0)
            {
                return;
            }

            Mesh square = Square();
            foreach (Vector3[] corners in tiles)
            {
                GameObject made = MeshNode.Made("Deck lid");
                made.transform.SetParent(holder, false);
                Vector3 low = Vector3.Min(corners[0], corners[2]);
                Vector3 high = Vector3.Max(corners[0], corners[2]);
                made.transform.localPosition = (low + high) * 0.5f;
                made.transform.localScale = new Vector3(high.x - low.x, 1f, high.z - low.z);
                made.GetComponent<MeshFilter>().sharedMesh = square;
                MeshRenderer drawn = made.GetComponent<MeshRenderer>();
                drawn.sharedMaterial = excluder;
                drawn.renderingLayerMask = layers;
                drawn.shadowCastingMode = ShadowCastingMode.Off;
                _lids.Add(drawn);
                _corners.Add(corners);
            }
        }

        /// <summary>The square every lid is drawn with: a metre across each way, lying level about its middle, facing up.</summary>
        private static Mesh? _square;

        /// <summary>The square every lid is drawn with (Square), made once.</summary>
        public static Mesh Square()
        {
            if (_square == null)
            {
                // Its corners in a tile's order (Tiles): along her first, then across; facing up,
                // wound so its front faces her up in Unity's left-handed axes.
                Vector3[] corners =
                {
                    new Vector3(-0.5f, 0f, -0.5f),
                    new Vector3(-0.5f, 0f, 0.5f),
                    new Vector3(0.5f, 0f, 0.5f),
                    new Vector3(0.5f, 0f, -0.5f),
                };
                Vector3 normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]);
                Mesh made = new Mesh { name = "deck lid" };
                made.vertices = corners;
                made.triangles = normal.y > 0f ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
                made.RecalculateNormals();
                made.RecalculateBounds();
                _square = made;
            }

            return _square;
        }

        /// <summary>Shows each lid whose lowest corner, where her node now stands, is clear of the sea.</summary>
        public void Show(Transform holder)
        {
            for (int lid = 0; lid < _lids.Count; lid++)
            {
                float lowest = float.PositiveInfinity;
                foreach (Vector3 corner in _corners[lid])
                {
                    lowest = Mathf.Min(lowest, holder.TransformPoint(corner).y);
                }

                bool shown = WaistLids.Kept(lowest);
                if (_lids[lid].enabled != shown)
                {
                    _lids[lid].enabled = shown;
                }
            }
        }
    }
}
