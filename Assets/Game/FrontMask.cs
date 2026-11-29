using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Where a spreading cell's first water has run to, as InnerWater draws it (WaterFronts,
    /// the Godot game's FrontMask): the rectangles its fronts run out from and how far each has
    /// run, a reach -1 before it starts — the sim's own answer of where its floor is wet
    /// (ShipPose.Reached), blended between two ticks' poses as the levels are. A front's water
    /// is every point within its reach of its rectangle: across her at a station along her, an
    /// interval to each front, which Spans merges.
    /// </summary>
    public static class FrontMask
    {
        /// <summary>The most fronts a cell's sheet is masked by: those of its first openings.</summary>
        public const int Most = 8;

        /// <summary>
        /// A cell's fronts under a pose, alpha of the way on from the pose before it where it
        /// spreads then too, into rects and reaches: false, and none, while the cell is not
        /// spreading — drawn whole. A pose whose fronts are not in its own ship space (a seat's
        /// framed one) is read as not spreading.
        /// </summary>
        public static bool Of(
            ShipPose now, ShipPose then, double alpha, int cell, List<Vec4> rects, List<double> reaches)
        {
            rects.Clear();
            reaches.Clear();
            if (now.Fronts == null || cell >= now.Spreading.Length || now.Spreading[cell] == 0 ||
                now.FrontFrame != Basis.Identity)
            {
                return false;
            }

            WaterFronts fronts = now.Fronts;
            Vec2i span = fronts.OfCell(cell);
            bool blend = ReferenceEquals(then.Fronts, fronts) && cell < then.Spreading.Length && then.Spreading[cell] == 1;
            for (int front = span.X; front < span.X + Math.Min(span.Y, Most); front++)
            {
                double reach = now.Reaches[front];
                if (blend && then.Reaches[front] >= 0.0 && reach >= 0.0)
                {
                    reach = then.Reaches[front] + ((reach - then.Reaches[front]) * alpha);
                }

                rects.Add(fronts.RectOf(front));
                reaches.Add(reach);
            }

            return true;
        }

        /// <summary>
        /// Where across her the fronts have run at a station along her (ship x), each held back
        /// by so much (its lip's width, for the water behind its lip): the intervals of z within
        /// some front's reach of its rectangle, low to high and none overlapping, as pairs
        /// (low, high) into spans; how many.
        /// </summary>
        public static int Spans(List<Vec4> rects, List<double> reaches, double x, List<double> spans, double back = 0.0)
        {
            spans.Clear();
            for (int front = 0; front < rects.Count; front++)
            {
                if (reaches[front] < 0.0)
                {
                    continue;
                }

                double reach = reaches[front] - back;
                Vec4 rect = rects[front];
                double dx = Math.Max(Math.Max(rect.X - x, x - rect.Z), 0.0);
                if (reach < 0.0 || dx > reach)
                {
                    continue;
                }

                double half = Math.Sqrt((reach * reach) - (dx * dx));
                Insert(spans, rect.Y - half, rect.W + half);
            }

            return spans.Count / 2;
        }

        /// <summary>
        /// What of one set of sorted, disjoint pairs another leaves uncovered — the spans of a
        /// front's lip, its water less the water behind the lip — as pairs into left: how many.
        /// </summary>
        public static int Less(List<double> spans, List<double> taken, List<double> left)
        {
            left.Clear();
            int at = 0;
            for (int span = 0; span < spans.Count; span += 2)
            {
                double low = spans[span];
                double high = spans[span + 1];
                while (at < taken.Count && taken[at + 1] <= low)
                {
                    at += 2;
                }

                int next = at;
                while (next < taken.Count && taken[next] < high)
                {
                    if (taken[next] > low)
                    {
                        left.Add(low);
                        left.Add(taken[next]);
                    }

                    low = Math.Max(low, taken[next + 1]);
                    next += 2;
                }

                if (high > low)
                {
                    left.Add(low);
                    left.Add(high);
                }
            }

            return left.Count / 2;
        }

        /// <summary>Adds an interval to sorted, disjoint pairs, merging what it overlaps.</summary>
        private static void Insert(List<double> spans, double low, double high)
        {
            int at = 0;
            while (at < spans.Count && spans[at + 1] < low)
            {
                at += 2;
            }

            int end = at;
            while (end < spans.Count && spans[end] <= high)
            {
                low = Math.Min(low, spans[end]);
                high = Math.Max(high, spans[end + 1]);
                end += 2;
            }

            spans.RemoveRange(at, end - at);
            spans.Insert(at, high);
            spans.Insert(at, low);
        }
    }
}
