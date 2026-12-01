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

        /// <summary>Her shell as her data has it, a ship under sail's (Sail) given her lines if told.</summary>
        public HullShape(ShipStructure structure, bool sail = false)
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

            if (sail)
            {
                Sail();
            }
        }

        /// <summary>Her shell as drawn for the layout given: a ship under sail's (SailRig.UnderSail) with her lines.</summary>
        public static HullShape Of(ShipLayout layout)
        {
            return new HullShape(layout.Structure!, SailRig.UnderSail(layout));
        }

        /// <summary>A ship under sail's waist has a bulwark this high over the sheer her data gives it, no higher than her poop's and forecastle's.</summary>
        public const double SailBulwark = 0.9;

        /// <summary>How far in from her transom her counter runs, and how deep her taffrail stands under her sheer there.</summary>
        public const double CounterRun = 3.5;
        public const double Taffrail = 1.0;

        /// <summary>How much narrower her counter is at its foot than at her sheer, at her taffrail: it rounds in under her, the more the lower.</summary>
        public const double Bowl = 0.85;

        /// <summary>How far aft of her stem her bow's forefoot starts, and how its stem sweeps up and forward (the more, a power over 1).</summary>
        public const double BowRun = 3.2;
        public const double Sweep = 1.3;

        /// <summary>How deep her stem's edge is at her stemhead.</summary>
        public const double Stemhead = 0.15;

        /// <summary>How far apart along her the stations of her lofted ends are, at most.</summary>
        public const double EndStep = 0.4;

        /// <summary>
        /// A ship under sail drawn with a ship's lines where her data's sections end square: a
        /// bulwark round her waist, a rounded counter rising aft from her run to a taffrail
        /// under her poop in place of a flat transom down into the sea, and a stem sweeping
        /// up and forward from her forefoot to her stemhead in place of one standing upright
        /// over the water. All of it inside her data's shell but the waist's bulwark, which
        /// stands over her sheer and no higher than her poop and forecastle: her decks, her
        /// rails and her rooms stand where they stood (D6).
        /// </summary>
        private void Sail()
        {
            int count = Stations.Count;

            // The waist's bulwark: a side lower than her sheer both aft and fore of it.
            List<double> tops = new List<double>();
            for (int station = 0; station < count; station++)
            {
                tops.Add(Top(Lines[0][station]));
            }

            for (int station = 1; station + 1 < count; station++)
            {
                double aftHigh = double.NegativeInfinity;
                double foreHigh = double.NegativeInfinity;
                for (int other = 0; other < count; other++)
                {
                    if (other < station)
                    {
                        aftHigh = Math.Max(aftHigh, tops[other]);
                    }
                    else if (other > station)
                    {
                        foreHigh = Math.Max(foreHigh, tops[other]);
                    }
                }

                double raise = Math.Min(SailBulwark, Math.Min(aftHigh, foreHigh) - tops[station]);
                if (raise <= Level)
                {
                    continue;
                }

                for (int side = 0; side < 2; side++)
                {
                    Vec2[] line = Lines[side][station];
                    Vec2 last = line[line.Length - 1];
                    Vec2[] raised = new Vec2[line.Length + 1];
                    Array.Copy(line, raised, line.Length);
                    raised[line.Length] = new Vec2(last.X, last.Y + raise);
                    Lines[side][station] = raised;
                }
            }

            // Her counter, where her stern stands square and whole across her.
            if (!TornAft && Widest(Lines[0][0]) > Level)
            {
                int end = 0;
                while (end + 1 < Stations.Count && Stations[end + 1] <= Stations[0] + CounterRun)
                {
                    end++;
                }

                if (end > 0)
                {
                    end = Refine(0, end);
                    double from = Stations[0];
                    double to = Stations[end];
                    for (int station = 0; station < end; station++)
                    {
                        double t = (Stations[station] - from) / (to - from);
                        for (int side = 0; side < 2; side++)
                        {
                            Vec2[] line = Lines[side][station];
                            double top = Top(line);
                            double foot = line[0].Y;
                            double cut = foot + ((Math.Max(foot, top - Taffrail) - foot) * Math.Sqrt(Math.Max(0.0, 1.0 - (t * t))));
                            Vec2[] counter = Cut(line, cut);
                            for (int point = 0; point < counter.Length; point++)
                            {
                                double low = top - cut > Level ? Math.Min(1.0, Math.Max(0.0, (top - counter[point].Y) / (top - cut))) : 0.0;
                                double narrow = 1.0 - (Bowl * (1.0 - t) * low * low);
                                counter[point] = new Vec2(counter[point].X * narrow, counter[point].Y);
                            }

                            Lines[side][station] = counter;
                        }
                    }
                }
            }

            // Her stem, sweeping up and forward from her forefoot.
            if (!TornFore)
            {
                int last = Stations.Count - 1;
                int start = last;
                while (start > 0 && Stations[start - 1] >= Stations[last] - BowRun)
                {
                    start--;
                }

                if (start < last)
                {
                    last = Refine(start, last);
                    double from = Stations[start];
                    double to = Stations[last];
                    double forefoot = Lines[0][start][0].Y;
                    double head = Top(Lines[0][last]) - Stemhead;
                    Clipper = true;
                    _stemFrom = from;
                    _stemTo = to;
                    _forefoot = forefoot;
                    StemHead = head;
                    for (int station = start + 1; station <= last; station++)
                    {
                        double u = (Stations[station] - from) / (to - from);
                        double stem = forefoot + ((head - forefoot) * Math.Pow(u, 1.0 / Sweep));
                        for (int side = 0; side < 2; side++)
                        {
                            Lines[side][station] = Cut(Lines[side][station], stem);
                        }
                    }
                }
            }
        }

        /// <summary>Whether her stem sweeps up from her forefoot (Sail), and its edge's top.</summary>
        public bool Clipper { get; private set; }
        public double StemHead { get; private set; } = double.NaN;

        private double _stemFrom;
        private double _stemTo;
        private double _forefoot;

        /// <summary>Where along her her swept stem's edge stands at a height: her forefoot's station under it, her stem's over its head; NaN for no swept stem.</summary>
        public double StemX(double y)
        {
            if (!Clipper)
            {
                return double.NaN;
            }

            double share = Math.Min(1.0, Math.Max(0.0, (y - _forefoot) / (StemHead - _forefoot)));
            return _stemFrom + ((_stemTo - _stemFrom) * Math.Pow(share, Sweep));
        }

        /// <summary>
        /// Stations put in between two of hers, none further apart than EndStep, each with the
        /// lines blended from the two about it. Returns where the second now is.
        /// </summary>
        private int Refine(int from, int to)
        {
            int added = 0;
            for (int station = to; station > from; station--)
            {
                double aft = Stations[station - 1];
                double fore = Stations[station];
                int parts = (int)Math.Ceiling((fore - aft) / EndStep);
                Vec2[][] aftLines = { Lines[0][station - 1], Lines[1][station - 1] };
                Vec2[][] foreLines = { Lines[0][station], Lines[1][station] };
                for (int part = parts - 1; part >= 1; part--)
                {
                    double share = (double)part / parts;
                    Vec2[][] blended = new Vec2[2][];
                    for (int side = 0; side < 2; side++)
                    {
                        blended[side] = Blend(aftLines[side], foreLines[side], share);
                    }

                    Stations.Insert(station, aft + ((fore - aft) * share));
                    for (int side = 0; side < 2; side++)
                    {
                        Lines[side].Insert(station, blended[side]);
                    }

                    added++;
                }
            }

            return to + added;
        }

        /// <summary>
        /// The line a share of the way from one line to another, height by height as her
        /// breadth is read (Breadth): at every height either has a corner, as far out as the
        /// two stand there, a line that does not reach it standing at her centreline. From
        /// the lower foot up to the lower top.
        /// </summary>
        private static Vec2[] Blend(Vec2[] one, Vec2[] other, double share)
        {
            double side = Widest(one) > Level ? Math.Sign(Outermost(one)) : Math.Sign(Outermost(other));
            double foot = Math.Min(one[0].Y, other[0].Y);
            double top = Math.Min(Top(one), Top(other));
            SortedSet<double> heights = new SortedSet<double> { foot, top };
            foreach (Vec2[] line in new[] { one, other })
            {
                foreach (Vec2 point in line)
                {
                    if (point.Y > foot && point.Y < top)
                    {
                        heights.Add(point.Y);
                    }
                }
            }

            List<Vec2> blended = new List<Vec2> { new Vec2(0.0, foot) };
            foreach (double y in heights)
            {
                double a = At(one, y, side);
                double b = At(other, y, side);
                double z = (double.IsNaN(a) ? 0.0 : a) + (((double.IsNaN(b) ? 0.0 : b) - (double.IsNaN(a) ? 0.0 : a)) * share);
                blended.Add(new Vec2(Math.Max(0.0, z) * side, y));
            }

            return blended.ToArray();
        }

        private static double Outermost(Vec2[] line)
        {
            Vec2 outermost = line[0];
            foreach (Vec2 point in line)
            {
                if (Math.Abs(point.X) > Math.Abs(outermost.X))
                {
                    outermost = point;
                }
            }

            return outermost.X;
        }

        /// <summary>A side's line cut from under a height: from her centreline there, out to where the line crosses it, and on up.</summary>
        private static Vec2[] Cut(Vec2[] line, double height)
        {
            height = Math.Min(height, Top(line) - Level);
            if (height <= line[0].Y + Level)
            {
                return line;
            }

            List<Vec2> points = new List<Vec2> { new Vec2(0.0, height) };
            for (int index = 1; index < line.Length; index++)
            {
                Vec2 a = line[index - 1];
                Vec2 b = line[index];
                if (b.Y <= height)
                {
                    continue;
                }

                if (a.Y < height)
                {
                    double at = (height - a.Y) / (b.Y - a.Y);
                    points.Add(new Vec2(a.X + ((b.X - a.X) * at), height));
                }

                points.Add(b);
            }

            return points.ToArray();
        }

        private static double Top(Vec2[] line)
        {
            return line[line.Length - 1].Y;
        }

        private static double Widest(Vec2[] line)
        {
            double widest = 0.0;
            foreach (Vec2 point in line)
            {
                widest = Math.Max(widest, Math.Abs(point.X));
            }

            return widest;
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
