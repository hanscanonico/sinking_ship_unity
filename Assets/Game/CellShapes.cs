using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The shapes the cell overlay draws (CellOverlay), worked out in the world before they are
    /// seen: a box's corners, faces and edges, a face cut to what lies under a water level, the
    /// level's own sheet across a box, a polygon cut at the camera's near plane, an edge cut into
    /// dashes; and where each cell's name stands (the Godot game's CellOverlay._name_spots). Pure,
    /// so the edit-mode tests hold them.
    /// </summary>
    public static class CellShapes
    {
        /// <summary>Cells narrower than this along her, side by side on one deck, stand their names above and below their middles in turn, by this share of their height; two faces nearer than Touch meet.</summary>
        public const double Narrow = 4.0;
        public const double Stagger = 0.25;
        public const double Touch = 0.01;

        /// <summary>The corners of a box, by the bits of their index: 1 high along the first axis, 2 the second, 4 the third.</summary>
        public static Vector3[] Corners(Vector3 low, Vector3 high)
        {
            Vector3[] corners = new Vector3[8];
            for (int index = 0; index < 8; index++)
            {
                corners[index] = new Vector3(
                    (index & 1) != 0 ? high.x : low.x,
                    (index & 2) != 0 ? high.y : low.y,
                    (index & 4) != 0 ? high.z : low.z);
            }

            return corners;
        }

        /// <summary>The six faces of a box, each its four corners round, by Corners' indices.</summary>
        public static readonly int[][] Faces =
        {
            new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 },
            new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 },
            new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 },
        };

        /// <summary>The twelve edges of a box, end to end, by Corners' indices.</summary>
        public static readonly int[][] Edges =
        {
            new[] { 0, 1 }, new[] { 2, 3 }, new[] { 4, 5 }, new[] { 6, 7 },
            new[] { 0, 2 }, new[] { 1, 3 }, new[] { 4, 6 }, new[] { 5, 7 },
            new[] { 0, 4 }, new[] { 1, 5 }, new[] { 2, 6 }, new[] { 3, 7 },
        };

        /// <summary>A face's corners as points.</summary>
        public static List<Vector3> Face(Vector3[] corners, int face)
        {
            List<Vector3> points = new List<Vector3>(4);
            foreach (int corner in Faces[face])
            {
                points.Add(corners[corner]);
            }

            return points;
        }

        /// <summary>
        /// A convex polygon cut to the side of a plane its points' distances say are kept — a
        /// distance of nought or more kept —, in order; empty where none of it is.
        /// </summary>
        public static List<Vector3> Clip(List<Vector3> polygon, Func<Vector3, float> distance)
        {
            List<Vector3> kept = new List<Vector3>(polygon.Count + 2);
            for (int index = 0; index < polygon.Count; index++)
            {
                Vector3 from = polygon[index];
                Vector3 to = polygon[(index + 1) % polygon.Count];
                float a = distance(from);
                float b = distance(to);
                if (a >= 0f)
                {
                    kept.Add(from);
                }

                if ((a >= 0f) != (b >= 0f))
                {
                    kept.Add(Vector3.Lerp(from, to, a / (a - b)));
                }
            }

            return kept;
        }

        /// <summary>A polygon cut to what lies at or under a world height.</summary>
        public static List<Vector3> Under(List<Vector3> polygon, float level) => Clip(polygon, point => level - point.y);

        /// <summary>A polygon cut to what lies at or over a world height.</summary>
        public static List<Vector3> Over(List<Vector3> polygon, float level) => Clip(polygon, point => point.y - level);

        /// <summary>
        /// The sheet a world height makes across a box however it leans: where the level crosses
        /// its edges, round its middle; empty where it misses the box.
        /// </summary>
        public static List<Vector3> Sheet(Vector3[] corners, float level)
        {
            List<Vector3> points = new List<Vector3>();
            foreach (int[] edge in Edges)
            {
                Vector3 from = corners[edge[0]];
                Vector3 to = corners[edge[1]];
                float a = from.y - level;
                float b = to.y - level;
                if ((a < 0f) != (b < 0f))
                {
                    points.Add(Vector3.Lerp(from, to, a / (a - b)));
                }
            }

            if (points.Count < 3)
            {
                return new List<Vector3>();
            }

            Vector3 middle = Vector3.zero;
            foreach (Vector3 point in points)
            {
                middle += point;
            }

            middle /= points.Count;
            points.Sort((p, q) => Mathf.Atan2(p.z - middle.z, p.x - middle.x).CompareTo(Mathf.Atan2(q.z - middle.z, q.x - middle.x)));
            return points;
        }

        /// <summary>The lowest and highest world height of a box's corners.</summary>
        public static Vector2 Reach(Vector3[] corners)
        {
            float low = float.PositiveInfinity;
            float high = float.NegativeInfinity;
            foreach (Vector3 corner in corners)
            {
                low = Mathf.Min(low, corner.y);
                high = Mathf.Max(high, corner.y);
            }

            return new Vector2(low, high);
        }

        /// <summary>An edge cut into dashes so long, so far apart, a dash at each end: each dash's two ends as shares of the way along.</summary>
        public static List<Vector2> Dashes(float length, float dash, float gap)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt((length + gap) / (dash + gap)));
            float each = (length - (gap * (count - 1))) / count;
            List<Vector2> dashes = new List<Vector2>(count);
            for (int index = 0; index < count; index++)
            {
                float start = (each + gap) * index;
                dashes.Add(new Vector2(start / length, (start + each) / length));
            }

            return dashes;
        }

        /// <summary>
        /// Per cell, where its name stands in her ship space: its middle, but that the names of
        /// cells over one stretch of her — a compartment's room, its bilge, its side voids — are
        /// spread along it, port to starboard and top to bottom, so none stands over another;
        /// and narrow cells side by side on one deck — the deckhouse's rooms — take turns
        /// standing theirs low and high, aft to fore.
        /// </summary>
        public static Vec3[] NameSpots(IReadOnlyList<FloodCell> cells)
        {
            Dictionary<(double, double), List<int>> stretches = new Dictionary<(double, double), List<int>>();
            for (int index = 0; index < cells.Count; index++)
            {
                (double, double) stretch = (cells[index].Low.X, cells[index].High.X);
                if (!stretches.TryGetValue(stretch, out List<int> along))
                {
                    along = new List<int>();
                    stretches[stretch] = along;
                }

                along.Add(index);
            }

            Vec3[] spots = new Vec3[cells.Count];
            for (int index = 0; index < cells.Count; index++)
            {
                FloodCell cell = cells[index];
                List<int> along = new List<int>(stretches[(cell.Low.X, cell.High.X)]);
                along.Sort((a, b) =>
                {
                    if (cells[a].Low.Z != cells[b].Low.Z)
                    {
                        return cells[a].Low.Z.CompareTo(cells[b].Low.Z);
                    }

                    return cells[b].High.Y.CompareTo(cells[a].High.Y);
                });
                Vec3 spot = (cell.Low + cell.High) * 0.5;
                double share = (double)(along.IndexOf(index) + 1) / (along.Count + 1);
                spots[index] = spot.WithX(cell.Low.X + ((cell.High.X - cell.Low.X) * share));
            }

            List<int> order = new List<int>();
            for (int index = 0; index < cells.Count; index++)
            {
                order.Add(index);
            }

            order.Sort((a, b) => cells[a].Low.X != cells[b].Low.X ? cells[a].Low.X.CompareTo(cells[b].Low.X) : a.CompareTo(b));
            Dictionary<int, bool> raised = new Dictionary<int, bool>();
            foreach (int index in order)
            {
                FloodCell cell = cells[index];
                int aft = NarrowBeside(cells, cell, true);
                if (aft == -1 && NarrowBeside(cells, cell, false) == -1)
                {
                    continue;
                }

                bool up = aft != -1 && !(raised.TryGetValue(aft, out bool aftUp) && aftUp);
                raised[index] = up;
                double height = 0.5 + (up ? Stagger : -Stagger);
                spots[index] = spots[index].WithY(cell.Low.Y + ((cell.High.Y - cell.Low.Y) * height));
            }

            return spots;
        }

        /// <summary>The cell narrower than Narrow beside one on its deck — aft of it, or fore —, when it is narrow too; -1 for none.</summary>
        private static int NarrowBeside(IReadOnlyList<FloodCell> cells, FloodCell cell, bool aft)
        {
            if (cell.High.X - cell.Low.X >= Narrow)
            {
                return -1;
            }

            for (int index = 0; index < cells.Count; index++)
            {
                FloodCell other = cells[index];
                bool meets = aft ? Math.Abs(other.High.X - cell.Low.X) < Touch : Math.Abs(other.Low.X - cell.High.X) < Touch;
                if (meets && other.High.X - other.Low.X < Narrow
                    && Math.Abs(other.Low.Y - cell.Low.Y) < Touch && Math.Abs(other.High.Y - cell.High.Y) < Touch)
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
