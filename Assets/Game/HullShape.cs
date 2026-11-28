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
    /// deck, or down. Drawing only: the sim's own answer is ShipStructure.HalfBreadth.
    /// </summary>
    public sealed class HullShape
    {
        /// <summary>Two heights, or two breadths, this close are one.</summary>
        public const double Level = 1e-3;

        /// <summary>Where along her each station is, aft to fore.</summary>
        public readonly List<double> Stations = new List<double>();

        /// <summary>Per side — 0 starboard, 1 port — and station, the line up it in (z, y), keel to sheer.</summary>
        public readonly List<Vec2[]>[] Lines = { new List<Vec2[]>(), new List<Vec2[]>() };

        public HullShape(ShipStructure structure)
        {
            List<HullSection> sections = structure.Sections;
            HullSection first = sections[0];
            HullSection last = sections[sections.Count - 1];
            for (int index = -1; index <= sections.Count; index++)
            {
                HullSection held = sections[Math.Min(Math.Max(index, 0), sections.Count - 1)];
                Stations.Add(
                    index < 0
                        ? first.X - (first.Length * 0.5)
                        : index == sections.Count ? last.X + (last.Length * 0.5) : held.X);
                for (int side = 0; side < 2; side++)
                {
                    Vec2[] line = Side(held.Outline, side == 0 ? 1.0 : -1.0);
                    for (int point = 0; index == sections.Count && point < line.Length; point++)
                    {
                        line[point] = new Vec2(0.0, line[point].Y);
                    }

                    Lines[side].Add(line);
                }
            }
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
        private static double At(Vec2[] line, double y, double side)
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
