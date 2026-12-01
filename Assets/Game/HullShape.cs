using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her shell as it is drawn, read off the sections her structure is cut in (D6): at each
    /// station — her stern's flat end, every section, her stem — the line up either side from
    /// her keel to her sheer, and between stations the breadth the loft has there
    /// (HullDrawing). A section's outline holds her deckhouses too; its side is the part from
    /// where the outline starts, or ends, for as long as it climbs — a counter's tumblehome
    /// with it — or stands out without falling: it stops where it turns in level, onto a
    /// deck, or down. Her ends are drawn as a ship's, not as her data's pods (Lift): her
    /// counter rounds in to her centreline under her poop, and her bow stands up to her
    /// forecastle. Drawing only: the sim's own answer is ShipStructure.HalfBreadth.
    /// </summary>
    public sealed class HullShape
    {
        /// <summary>Two heights, or two breadths, this close are one.</summary>
        public const double Level = 1e-3;

        /// <summary>Where along her each station is, aft to fore.</summary>
        public readonly List<double> Stations = new List<double>();

        /// <summary>Per side — 0 starboard, 1 port — and station, the line up it in (z, y), keel to sheer.</summary>
        public readonly List<Vec2[]>[] Lines = { new List<Vec2[]>(), new List<Vec2[]>() };

        /// <summary>
        /// Whether her aft end, or her fore end, is where her hull parted, not one of hers: a
        /// piece's (PieceStructure), whose cells are torn open to the sea there. A torn end is
        /// drawn open, as her sections stand at it — no counter, no stem and no plating across
        /// it —, so her rooms show through it.
        /// </summary>
        public readonly bool TornAft;
        public readonly bool TornFore;

        /// <summary>
        /// How much of the way out to the sheer of the section inboard of it a lifted end
        /// section's side flares, from its widest point up.
        /// </summary>
        public const double Flare = 0.25;

        /// <summary>
        /// Where her drawn stern rounds in to her centreline under a counter: the shares of
        /// the way from her aft end to her first section a station stands at.
        /// </summary>
        private static readonly double[] Round = { 0.0, 0.15, 0.4, 0.7 };

        public HullShape(ShipStructure structure)
        {
            List<HullSection> sections = structure.Sections;
            HullSection first = sections[0];
            HullSection last = sections[sections.Count - 1];
            double aftEnd = first.X - (first.Length * 0.5);
            double foreEnd = last.X + (last.Length * 0.5);
            foreach (ShipOpening opening in structure.Openings)
            {
                if (opening.Kind == ShipOpening.OpeningKind.Torn)
                {
                    TornAft |= Math.Abs(opening.Centre.X - aftEnd) < Level;
                    TornFore |= Math.Abs(opening.Centre.X - foreEnd) < Level;
                }
            }

            for (int side = 0; side < 2; side++)
            {
                double way = side == 0 ? 1.0 : -1.0;
                Vec2[][] lines = new Vec2[sections.Count][];
                for (int index = 0; index < sections.Count; index++)
                {
                    lines[index] = Side(sections[index].Outline, way);
                }

                bool counter = Lift(lines, way) && !TornAft;
                foreach (double share in counter ? Round : new[] { 0.0 })
                {
                    if (side == 0)
                    {
                        Stations.Add(aftEnd + ((first.X - aftEnd) * share));
                    }

                    // A quarter of a circle in plan: nothing at her aft end, all of it at her section.
                    Lines[side].Add(Narrowed(lines[0], counter ? Math.Sqrt(1.0 - ((1.0 - share) * (1.0 - share))) : 1.0));
                }

                for (int index = 0; index < sections.Count; index++)
                {
                    if (side == 0)
                    {
                        Stations.Add(sections[index].X);
                    }

                    Lines[side].Add(lines[index]);
                }

                if (side == 0)
                {
                    Stations.Add(foreEnd);
                }

                Lines[side].Add(Narrowed(lines[sections.Count - 1], TornFore ? 1.0 : 0.0));
            }
        }

        /// <summary>
        /// Whether a side's line closes over itself onto her centreline: the section of a
        /// counter or of a bow under her forecastle, which her data has as the pod it floats
        /// by and no more.
        /// </summary>
        private static bool Closed(Vec2[] line)
        {
            Vec2 top = line[line.Length - 1];
            return line.Length > 2 && Math.Abs(top.X) < Level && top.Y > line[0].Y + Level;
        }

        /// <summary>
        /// Draws her ends as a ship has them: a run of closed sections at her stern, or at her
        /// bow, has each one's side carried from its widest point straight up, flaring, to the
        /// sheer of the first whole section inboard, so her counter and her bow stand under
        /// her poop and her forecastle and not as a pod past a cut-off hull. Whether her
        /// stern was lifted.
        /// </summary>
        private static bool Lift(Vec2[][] lines, double way)
        {
            int aft = 0;
            while (aft < lines.Length && Closed(lines[aft]))
            {
                aft++;
            }

            if (aft == lines.Length)
            {
                return false;
            }

            int fore = lines.Length - 1;
            while (fore > aft && Closed(lines[fore]))
            {
                fore--;
            }

            for (int index = 0; index < aft; index++)
            {
                lines[index] = Lifted(lines[index], lines[aft], way);
            }

            for (int index = fore + 1; index < lines.Length; index++)
            {
                lines[index] = Lifted(lines[index], lines[fore], way);
            }

            return aft > 0;
        }

        private static Vec2[] Lifted(Vec2[] line, Vec2[] inboard, double way)
        {
            int widest = 0;
            for (int index = 1; index < line.Length; index++)
            {
                // The last of the points that stand as far out as any: the top of her side there.
                if (Math.Abs(line[index].X) >= Math.Abs(line[widest].X) - Level)
                {
                    widest = index;
                }
            }

            Vec2 sheer = inboard[inboard.Length - 1];
            if (sheer.Y <= line[widest].Y + Level)
            {
                return line;
            }

            double widestOut = Math.Abs(line[widest].X);
            double top = widestOut + (Math.Max(0.0, Math.Abs(sheer.X) - widestOut) * Flare);
            List<Vec2> points = new List<Vec2>();
            for (int index = 0; index <= widest; index++)
            {
                points.Add(line[index]);
            }

            points.Add(new Vec2(top * way, sheer.Y));
            return points.ToArray();
        }

        /// <summary>A side's line a share as far out from her centreline.</summary>
        private static Vec2[] Narrowed(Vec2[] line, double share)
        {
            Vec2[] narrowed = new Vec2[line.Length];
            for (int point = 0; point < line.Length; point++)
            {
                narrowed[point] = new Vec2(line[point].X * share, line[point].Y);
            }

            return narrowed;
        }

        /// <summary>One side of an outline — side 1 for starboard, -1 for port — from her keel up to her sheer.</summary>
        public static Vec2[] Side(Vec2[] outline, double side)
        {
            int count = outline.Length;
            List<Vec2> points = new List<Vec2>();
            for (int step = 0; step < count; step++)
            {
                Vec2 point = outline[side > 0.0 ? step : (count - step) % count];
                if (points.Count != 0)
                {
                    Vec2 before = points[points.Count - 1];
                    bool climbs = point.Y > before.Y + Level;
                    bool standsOut = point.Y >= before.Y - Level && point.X * side >= (before.X * side) - Level;
                    if ((!climbs && !standsOut) || point.X * side < -Level)
                    {
                        break;
                    }
                }

                points.Add(point);
            }

            if (Math.Abs(points[0].X) > Level)
            {
                points.Insert(0, new Vec2(0.0, points[0].Y));
            }

            return points.ToArray();
        }

        /// <summary>
        /// How far out her drawn shell stands at (x, y) on the side a way points to — 1 for
        /// starboard, -1 for port; NaN past her ends, under her keel or over her sheer there.
        /// Where only one of the two stations about x reaches y — a step in her sheer — that
        /// one's breadth, as far as halfway to the other.
        /// </summary>
        public double Breadth(double x, double y, int way)
        {
            if (x < Stations[0] || x > Stations[Stations.Count - 1])
            {
                return double.NaN;
            }

            int fore = 1;
            while (fore < Stations.Count - 1 && Stations[fore] < x)
            {
                fore++;
            }

            int side = way > 0 ? 0 : 1;
            double aftReach = At(Lines[side][fore - 1], y, way);
            double foreReach = At(Lines[side][fore], y, way);
            double span = Stations[fore] - Stations[fore - 1];
            double share = span > 0.0 ? (x - Stations[fore - 1]) / span : 0.0;
            if (double.IsNaN(aftReach) || double.IsNaN(foreReach))
            {
                return share <= 0.5 ? aftReach : foreReach;
            }

            return aftReach + ((foreReach - aftReach) * share);
        }

        /// <summary>The higher of the sheers of the two stations about x — over it she has no side —; NaN past her ends.</summary>
        public double Sheer(double x)
        {
            if (x < Stations[0] || x > Stations[Stations.Count - 1])
            {
                return double.NaN;
            }

            int fore = 1;
            while (fore < Stations.Count - 1 && Stations[fore] < x)
            {
                fore++;
            }

            double top = double.NegativeInfinity;
            foreach (List<Vec2[]> side in Lines)
            {
                foreach (Vec2[] line in new[] { side[fore - 1], side[fore] })
                {
                    top = Math.Max(top, line[line.Length - 1].Y);
                }
            }

            return top;
        }

        /// <summary>How high her keel is at x: the foot of her drawn shell there; NaN past her ends.</summary>
        public double Keel(double x)
        {
            if (x < Stations[0] || x > Stations[Stations.Count - 1])
            {
                return double.NaN;
            }

            int fore = 1;
            while (fore < Stations.Count - 1 && Stations[fore] < x)
            {
                fore++;
            }

            double aftKeel = Lines[0][fore - 1][0].Y;
            double foreKeel = Lines[0][fore][0].Y;
            double span = Stations[fore] - Stations[fore - 1];
            return aftKeel + ((foreKeel - aftKeel) * (span > 0.0 ? (x - Stations[fore - 1]) / span : 0.0));
        }

        /// <summary>The outermost a side's line stands at a height; NaN where it does not reach it.</summary>
        public static double At(Vec2[] line, double y, double side)
        {
            double outermost = double.NaN;
            for (int index = 0; index + 1 < line.Length; index++)
            {
                Vec2 a = line[index];
                Vec2 b = line[index + 1];
                if ((a.Y - y) * (b.Y - y) > 0.0)
                {
                    continue;
                }

                double z = Math.Abs(b.Y - a.Y) < 1e-9
                    ? Math.Max(a.X * side, b.X * side)
                    : (a.X + ((b.X - a.X) * (y - a.Y) / (b.Y - a.Y))) * side;
                outermost = double.IsNaN(outermost) ? z : Math.Max(outermost, z);
            }

            return outermost;
        }
    }
}
