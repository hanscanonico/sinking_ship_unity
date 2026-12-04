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
        /// How many stations her drawn stern rounds in to her centreline by under a counter:
        /// a quarter of a circle in plan, from nothing at her aft end to all of her at her
        /// first section, a station at each step of as much of its turn.
        /// </summary>
        public const int RoundSteps = 10;

        /// <summary>
        /// Her shell as it is drawn: her ends faired (Faired) and, her decks given, her stern
        /// cut up under them into a counter (Counter), a ship under sail's (Sail) more of a
        /// ship's lines if told; plain, as her data's sections have her, with her ends only
        /// lifted and her counter rounded in plan.
        /// </summary>
        public HullShape(ShipStructure structure, bool sail = false, bool plain = false, List<ShipPlatform>? decks = null)
        {
            _waterline = structure.WaterlineY;
            _decks = decks ?? new List<ShipPlatform>();
            _counter = decks != null;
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
                for (int step = 0; step < (counter ? RoundSteps : 1); step++)
                {
                    // A quarter of a circle in plan: nothing at her aft end, all of it at her section.
                    double turn = Math.PI * 0.5 * step / RoundSteps;
                    double share = counter ? 1.0 - Math.Cos(turn) : 0.0;
                    if (side == 0)
                    {
                        Stations.Add(aftEnd + ((first.X - aftEnd) * share));
                    }

                    // Its bottom rounded up into her side, the more the further aft (Rounded).
                    Vec2[] round = counter && !plain
                        ? Rounded(lines[0], lines[0], Knee * (Top(lines[0]) - lines[0][0].Y) * (1.0 - share))
                        : lines[0];
                    Lines[side].Add(Narrowed(round, counter ? Math.Sin(turn) : 1.0));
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

            if (!plain && sail)
            {
                Sail();
            }
            else if (!plain)
            {
                Faired();
                if (_counter)
                {
                    Counter();
                }
            }

            // Kept once she is shaped, for what she is asked at every point sorted indoors or out.
            _stations = Stations.ToArray();
            for (int side = 0; side < 2; side++)
            {
                _lowest[side] = new double[Lines[side].Count];
                _highest[side] = new double[Lines[side].Count];
                for (int station = 0; station < Lines[side].Count; station++)
                {
                    double lowest = double.PositiveInfinity;
                    double highest = double.NegativeInfinity;
                    foreach (Vec2 point in Lines[side][station])
                    {
                        lowest = Math.Min(lowest, point.Y);
                        highest = Math.Max(highest, point.Y);
                    }

                    _lowest[side][station] = lowest;
                    _highest[side][station] = highest;
                }
            }
        }

        /// <summary>
        /// Her stations, as Stations has them once she is shaped, and per side and station the
        /// lowest and the highest her line there reaches: a height further past them than Beyond
        /// the line does not reach (At), and is not walked up it (#312).
        /// </summary>
        private readonly double[] _stations;
        private readonly double[][] _lowest = new double[2][];
        private readonly double[][] _highest = new double[2][];

        /// <summary>How far past the ends of a line a height is for no step of the line to be asked: far more than a product of two of its rises rounds to nothing.</summary>
        private const double Beyond = 1e-9;

        /// <summary>The outermost a side's line at a station stands at a height (At); NaN without asking where the height is past the line's ends.</summary>
        private double LineAt(int side, int station, double y, int way)
        {
            if (y > _highest[side][station] + Beyond || y < _lowest[side][station] - Beyond)
            {
                return double.NaN;
            }

            return At(Lines[side][station], y, way);
        }

        /// <summary>How far in from each of her ends her waterlines are faired (Faired): FairRun, or FairShare of her length if that is more.</summary>
        public const double FairRun = 4.0;
        public const double FairShare = 0.1;

        /// <summary>
        /// Her ends faired: stations put in no further apart than EndStep over the last of her
        /// at either end, each a monotone cubic through her own (Fair), so her bow and her run
        /// close in curves and not in the straight facets of a few stations. Never further
        /// out at a height than the further out of the two stations about it.
        /// </summary>
        private void Faired()
        {
            double length = Stations[Stations.Count - 1] - Stations[0];
            double run = Math.Max(FairRun, FairShare * length);
            if (!TornFore)
            {
                int last = Stations.Count - 1;
                int start = last;
                while (start > 0 && Stations[start - 1] >= Stations[last] - run)
                {
                    start--;
                }

                Refine(start, last, fair: true);
            }

            if (!TornAft)
            {
                int end = 0;
                while (end + 1 < Stations.Count && Stations[end + 1] <= Stations[0] + run)
                {
                    end++;
                }

                Refine(0, end, fair: true);
            }
        }

        private readonly double _waterline;

        /// <summary>Whether her decks were given, without which no counter is cut under them (Counter).</summary>
        private readonly bool _counter;

        /// <summary>Her decks, which her counter rises no higher than (Counter).</summary>
        private readonly List<ShipPlatform> _decks;

        /// <summary>How high the lowest of her decks stands across her at x, a station's length either way; infinity where none does.</summary>
        private double Deck(double x)
        {
            double lowest = double.PositiveInfinity;
            foreach (ShipPlatform deck in _decks)
            {
                if (deck.Area.Position.X <= x + EndStep && deck.Area.End.X >= x - EndStep)
                {
                    lowest = Math.Min(lowest, deck.Height);
                }
            }

            return lowest;
        }

        /// <summary>How far under the deck over it her counter's underside stands at least: the deck's own depth.</summary>
        public const double DeckDepth = 0.3;

        /// <summary>Her shell as drawn for the layout given: a ship under sail's (SailRig.UnderSail) with her lines.</summary>
        public static HullShape Of(ShipLayout layout)
        {
            return new HullShape(layout.Structure!, SailRig.UnderSail(layout), decks: layout.Platforms);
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

                _bulwarks[Stations[station]] = raise;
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

            Counter();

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

        /// <summary>
        /// Her counter, where her stern stands square and whole across her: her run rising aft
        /// to a taffrail under her sheer — Taffrail under it, or Clearance over her waterline
        /// if that is higher —, rounded in under her, in place of a flat transom down into
        /// the sea. Inside her data's shell: her decks, her rails and her rooms stand where
        /// they stood (D6), a room under it brought in onto it (MeshBuilder.Fit).
        /// </summary>
        private void Counter()
        {
            if (!TornAft && Widest(Lines[0][0]) > Level)
            {
                // Her run: as long as CounterRun on a ship of Reach or longer, in proportion on a shorter one, never less than Overhang of her.
                double length = Stations[Stations.Count - 1] - Stations[0];
                double run = Math.Max(CounterRun * Math.Min(1.0, length / Reach), Overhang * length);
                int end = 0;
                while (end + 1 < Stations.Count && Stations[end + 1] <= Stations[0] + run)
                {
                    end++;
                }

                if (end > 0)
                {
                    end = Refine(0, end);
                    double from = Stations[0];
                    double to = Stations[end];

                    // Under her lowest deck at each station, if that is lower than her sheer: her
                    // taffrail Taffrail under it, or Clearance over her waterline if that is higher;
                    // and under every deck forward of it by Rise a metre aft of that deck, so it
                    // does not stand up in a fin aft of a deck.
                    double[] tops = new double[end + 1];
                    double[] cuts = new double[end + 1];
                    double under = double.PositiveInfinity;
                    for (int station = end; station >= 0; station--)
                    {
                        double t = (Stations[station] - from) / (to - from);
                        double top = Math.Min(Math.Min(Top(Lines[0][station]), Top(Lines[1][station])), Deck(Stations[station]) - DeckDepth);
                        double foot = Math.Min(Lines[0][station][0].Y, Lines[1][station][0].Y);
                        double taffrail = Math.Min(top, Math.Max(top - Taffrail, _waterline + Clearance));
                        double cut = Math.Min(top, foot + ((Math.Max(foot, taffrail) - foot) * Math.Sqrt(Math.Max(0.0, 1.0 - (t * t)))));
                        under = station == end ? top : Math.Min(top, under + (Rise * (Stations[station + 1] - Stations[station])));
                        tops[station] = top;
                        cuts[station] = Math.Min(cut, under);
                    }

                    for (int station = 0; station < end; station++)
                    {
                        double t = (Stations[station] - from) / (to - from);
                        for (int side = 0; side < 2; side++)
                        {
                            double top = tops[station];
                            Vec2[] line = Cornered(Lines[side][station], top);
                            double foot = line[0].Y;
                            double cut = cuts[station];
                            if (cut <= foot + Level)
                            {
                                continue;
                            }

                            Vec2[] counter = Rounded(Cut(line, cut), line, Knee * (top - cut) * (1.0 - t));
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
        }

        /// <summary>A counter's run is CounterRun on a ship this long or longer, less in proportion on a shorter one; never less than Overhang of her length.</summary>
        public const double Reach = 40.0;
        public const double Overhang = 0.03;

        /// <summary>How high over her waterline her taffrail stands at least, no higher than her lowest deck over it.</summary>
        public const double Clearance = 0.5;

        /// <summary>How steeply her counter's underside rises aft of a deck over it at most: so far up a metre aft.</summary>
        public const double Rise = 2.5;

        /// <summary>How high up her side, of the way from her counter's underside to her sheer, its rounded bottom meets her side at her taffrail.</summary>
        public const double Knee = 0.6;

        /// <summary>How many corners a counter's rounded bottom is drawn in.</summary>
        private const int Bilge = 8;

        /// <summary>
        /// A counter's cut line with its bottom rounded: a quarter of an ellipse from her
        /// centreline at its underside out to where it meets her side so high over it, never
        /// further out than her data's line stands there, then her side on up as it was.
        /// </summary>
        private static Vec2[] Rounded(Vec2[] cut, Vec2[] data, double rise)
        {
            double bottom = cut[0].Y;
            double knee = bottom + rise;
            if (rise <= Level || knee >= Top(cut) - Level)
            {
                return cut;
            }

            double side = Math.Sign(Outermost(data));
            double reach = At(cut, knee, side);
            if (double.IsNaN(reach) || reach <= Level)
            {
                return cut;
            }

            List<Vec2> points = new List<Vec2>();
            for (int step = 0; step <= Bilge; step++)
            {
                double angle = Math.PI * 0.5 * step / Bilge;
                double y = bottom + (rise * (1.0 - Math.Cos(angle)));
                double z = reach * Math.Sin(angle);
                double bound = At(data, y, side);
                if (!double.IsNaN(bound))
                {
                    z = Math.Min(z, bound);
                }

                points.Add(new Vec2(Math.Max(0.0, z) * side, y));
            }

            foreach (Vec2 point in cut)
            {
                if (point.Y > knee + Level)
                {
                    points.Add(point);
                }
            }

            return points.ToArray();
        }

        private readonly Dictionary<double, double> _bulwarks = new Dictionary<double, double>();

        /// <summary>How high a ship under sail's waist bulwark stands over her data's sheer at a station of hers (Sail); 0 for none.</summary>
        public double Bulwark(double station)
        {
            return _bulwarks.TryGetValue(station, out double raise) ? raise : 0.0;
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
        /// lines blended from the two about it — faired, if told, through the station either
        /// side of those two as well (Fair). Returns where the second now is.
        /// </summary>
        private int Refine(int from, int to, bool fair = false)
        {
            List<double> stations = new List<double>(Stations);
            List<Vec2[]>[] lines = { new List<Vec2[]>(Lines[0]), new List<Vec2[]>(Lines[1]) };
            int added = 0;
            for (int station = to; station > from; station--)
            {
                double aft = Stations[station - 1];
                double fore = Stations[station];
                int parts = (int)Math.Ceiling((fore - aft) / EndStep);

                // A step in her sheer is drawn halfway between its stations (HullDrawing): faired, it stays there.
                if (fair && (Math.Abs(Top(Lines[0][station - 1]) - Top(Lines[0][station])) > Level
                    || Math.Abs(Top(Lines[1][station - 1]) - Top(Lines[1][station])) > Level))
                {
                    continue;
                }

                int before = Math.Max(0, station - 2);
                int after = Math.Min(stations.Count - 1, station + 1);
                double[] xs = { stations[before], aft, fore, stations[after] };
                for (int part = parts - 1; part >= 1; part--)
                {
                    double share = (double)part / parts;
                    Vec2[][] blended = new Vec2[2][];
                    for (int side = 0; side < 2; side++)
                    {
                        Vec2[][] four = { lines[side][before], lines[side][station - 1], lines[side][station], lines[side][after] };
                        blended[side] = fair
                            ? Fair(four, xs, share)
                            : Blend(four[1], four[2], share);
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
        /// her keel between the two up to the lower top.
        /// </summary>
        private static Vec2[] Blend(Vec2[] one, Vec2[] other, double share)
        {
            double side = Widest(one) > Level ? Math.Sign(Outermost(one)) : Math.Sign(Outermost(other));
            double foot = one[0].Y + ((other[0].Y - one[0].Y) * share);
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

        /// <summary>
        /// The line a share of the way from the second of four lines to the third, height by
        /// height as Blend, each breadth on a curve through all four's there that never runs
        /// past the two about it (a monotone cubic, Fritsch and Carlson's), nor in of the
        /// straight line between them: her waterlines fair through her stations, not broken
        /// at each.
        /// </summary>
        private static Vec2[] Fair(Vec2[][] four, double[] xs, double share)
        {
            Vec2[] one = four[1];
            Vec2[] other = four[2];
            double side = Widest(one) > Level ? Math.Sign(Outermost(one)) : Math.Sign(Outermost(other));
            double foot = one[0].Y + ((other[0].Y - one[0].Y) * share);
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

            double span = xs[2] - xs[1];
            List<Vec2> faired = new List<Vec2> { new Vec2(0.0, foot) };
            double[] v = new double[4];
            foreach (double y in heights)
            {
                for (int at = 0; at < 4; at++)
                {
                    double reach = At(four[at], y, side);
                    v[at] = double.IsNaN(reach) ? 0.0 : reach;
                }

                double slope = span > Level ? (v[2] - v[1]) / span : 0.0;
                double aftSlope = xs[1] - xs[0] > Level ? (v[1] - v[0]) / (xs[1] - xs[0]) : slope;
                double foreSlope = xs[3] - xs[2] > Level ? (v[3] - v[2]) / (xs[3] - xs[2]) : slope;
                double m1 = Tangent(aftSlope, slope);
                double m2 = Tangent(slope, foreSlope);
                double t = share;
                double t2 = t * t;
                double t3 = t2 * t;
                double z = (((2.0 * t3) - (3.0 * t2) + 1.0) * v[1])
                    + ((t3 - (2.0 * t2) + t) * span * m1)
                    + (((-2.0 * t3) + (3.0 * t2)) * v[2])
                    + ((t3 - t2) * span * m2);
                // Out to her straight loft at least, so nothing that stood within her stands past her; to the further out of the two at most.
                z = Math.Min(Math.Max(v[1], v[2]), Math.Max(v[1] + ((v[2] - v[1]) * share), z));
                faired.Add(new Vec2(z * side, y));
            }

            return faired.ToArray();
        }

        /// <summary>A monotone cubic's slope at a station between two of its spans' slopes: none where they turn, else their harmonic mean.</summary>
        private static double Tangent(double before, double after)
        {
            return before * after <= 0.0 ? 0.0 : 2.0 * before * after / (before + after);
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

        /// <summary>A side's line with a corner put in at a height, so what stands over it is left as it is.</summary>
        private static Vec2[] Cornered(Vec2[] line, double height)
        {
            for (int index = 1; index < line.Length; index++)
            {
                Vec2 a = line[index - 1];
                Vec2 b = line[index];
                if (a.Y < height - Level && b.Y > height + Level)
                {
                    double at = (height - a.Y) / (b.Y - a.Y);
                    List<Vec2> points = new List<Vec2>(line);
                    points.Insert(index, new Vec2(a.X + ((b.X - a.X) * at), height));
                    return points.ToArray();
                }
            }

            return line;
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
            double[] stations = _stations;
            if (x < stations[0] || x > stations[stations.Length - 1])
            {
                return double.NaN;
            }

            int fore = Fore(x);

            int side = way > 0 ? 0 : 1;
            double aftReach = LineAt(side, fore - 1, y, way);
            double foreReach = LineAt(side, fore, y, way);
            double span = stations[fore] - stations[fore - 1];
            double share = span > 0.0 ? (x - stations[fore - 1]) / span : 0.0;
            if (double.IsNaN(aftReach) || double.IsNaN(foreReach))
            {
                return share <= 0.5 ? aftReach : foreReach;
            }

            return aftReach + ((foreReach - aftReach) * share);
        }

        /// <summary>
        /// Whether Breadth is a number at (x, y) on the side a way points to — whether her drawn
        /// shell stands there —, without walking her lines up to y: a line of two points or more
        /// reaches every height from its lowest point's to its highest's and no other (At), so
        /// whether each station about x reaches y is those two compared. Her eaves ask it four
        /// times of every point a face of hers is sorted by, only to learn whether the open air
        /// is past it, and walking her lines for it was most of what they cost (#312).
        /// </summary>
        public bool Reaches(double x, double y, int way)
        {
            double[] stations = _stations;
            if (x < stations[0] || x > stations[stations.Length - 1])
            {
                return false;
            }

            int fore = Fore(x);
            double span = stations[fore] - stations[fore - 1];
            return Reaches(fore, span > 0.0 ? (x - stations[fore - 1]) / span : 0.0, y, way);
        }

        /// <summary>
        /// Whether a point is in the open air as her shell alone has it (Eaves.OpenAir), its x held
        /// between her ends: over her keel there (Keel), and no side of hers standing at its height
        /// (Reaches) — her stations searched once for both. Her eaves ask it of every point past a
        /// side of a cell a face of hers looks into, millions of a Titanic's (#312).
        /// </summary>
        public bool OverKeelClear(double x, double y, int way)
        {
            double[] stations = _stations;
            x = Math.Max(stations[0], Math.Min(stations[stations.Length - 1], x));
            if (x < stations[0] || x > stations[stations.Length - 1])
            {
                return false;
            }

            int fore = Fore(x);
            double span = stations[fore] - stations[fore - 1];
            double share = span > 0.0 ? (x - stations[fore - 1]) / span : 0.0;
            double aftKeel = Lines[0][fore - 1][0].Y;
            double foreKeel = Lines[0][fore][0].Y;
            double keel = aftKeel + ((foreKeel - aftKeel) * share);
            return !double.IsNaN(keel) && y > keel && !Reaches(fore, share, y, way);
        }

        /// <summary>Whether a side of hers stands at a height between the station forward of x and the one aft of it, so far from that one (Reaches).</summary>
        private bool Reaches(int fore, double share, double y, int way)
        {
            int side = way > 0 ? 0 : 1;
            bool aftReaches = Reached(side, fore - 1, y);
            bool foreReaches = Reached(side, fore, y);
            if (aftReaches && foreReaches)
            {
                return true;
            }

            return share <= 0.5 ? aftReaches : foreReaches;
        }

        /// <summary>Whether a side's line at a station reaches a height: LineAt a number there.</summary>
        private bool Reached(int side, int station, double y)
        {
            return Lines[side][station].Length > 1 && y >= _lowest[side][station] && y <= _highest[side][station];
        }

        /// <summary>The higher of the sheers of the two stations about x — over it she has no side —; NaN past her ends.</summary>
        public double Sheer(double x)
        {
            if (x < Stations[0] || x > Stations[Stations.Count - 1])
            {
                return double.NaN;
            }

            int fore = Fore(x);

            // Each side's two lines in turn, as they always were: nothing made for it, as every
            // point of hers in none of her cells asks it (DrawnCellAt).
            double top = double.NegativeInfinity;
            foreach (List<Vec2[]> side in Lines)
            {
                Vec2[] aft = side[fore - 1];
                Vec2[] forward = side[fore];
                top = Math.Max(top, aft[aft.Length - 1].Y);
                top = Math.Max(top, forward[forward.Length - 1].Y);
            }

            return top;
        }

        /// <summary>How high her keel is at x: the foot of her drawn shell there; NaN past her ends.</summary>
        public double Keel(double x)
        {
            double[] stations = _stations;
            if (x < stations[0] || x > stations[stations.Length - 1])
            {
                return double.NaN;
            }

            int fore = Fore(x);

            double aftKeel = Lines[0][fore - 1][0].Y;
            double foreKeel = Lines[0][fore][0].Y;
            double span = stations[fore] - stations[fore - 1];
            return aftKeel + ((foreKeel - aftKeel) * (span > 0.0 ? (x - stations[fore - 1]) / span : 0.0));
        }

        /// <summary>
        /// The station forward of x, of the two about it: the first from the second on that
        /// stands at x or forward of it, else the last — found by halves, her stations running
        /// aft to forward (a long ship has hundreds, and her shell is asked of at every point
        /// sorted indoors or out).
        /// </summary>
        private int Fore(double x)
        {
            double[] stations = _stations;
            int low = 1;
            int high = stations.Length - 1;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (stations[middle] < x)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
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
