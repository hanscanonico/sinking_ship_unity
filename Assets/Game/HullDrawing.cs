using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her shell, drawn from the sections her structure is cut in (D6): each section's side
    /// from her keel up to her sheer — as far as its outline climbs, or stands out without
    /// falling —, lofted from section to section through every corner of both, flat across her stern and closed onto her
    /// centreline at her stem; red oxide under her boot line, which is a row of the loft on
    /// every section; white inside; her deck plating out to the shell where her decks'
    /// rectangles stop short of it; and a lid over a stretch of her that no deck covers.
    /// Where her sheer steps — a poop, a forecastle — the two sections are lofted as high as
    /// the lower stands, and the higher one's side over that runs on alone to halfway
    /// between them. A plain loft: nothing is fitted to her (no keel bar, rudder, propeller
    /// or anchors), and her break bulkheads are her layout's walls.
    /// </summary>
    public static class HullDrawing
    {
        /// <summary>A sheer this much higher than the next section's is a step.</summary>
        public const double Step = 0.05;

        /// <summary>How far over her waterline her boot line runs.</summary>
        public const double BootAbove = 0.35;

        /// <summary>A deck's plating lies this far under its planks' top.</summary>
        public const double PlateDrop = 0.011;

        /// <summary>How long a piece of deck plating is, along her.</summary>
        public const double PlateStep = 0.5;

        /// <summary>A deck this near her sheer covers her there: no lid.</summary>
        public const double LidSlack = 0.35;

        /// <summary>
        /// Her shell into a builder: her lofts from station to station, then her stern and her
        /// deck plating; given shares, only the lofts from the one share of her stations, aft to
        /// fore, and short of the other, out of so many, and the rest only if told — a run of her
        /// body on a worker of its own (BodyRun).
        /// </summary>
        public static void Into(MeshBuilder mesh, ShipLayout layout, HullShape shape, int fromShare = 0, int toShare = 1, int shares = 1, bool rest = true)
        {
            ShipStructure structure = layout.Structure!;
            List<double> stations = shape.Stations;
            List<Vec2[]>[] lines = shape.Lines;
            double boot = structure.WaterlineY + BootAbove;
            int lofts = Math.Max(0, stations.Count - 1);
            int first = lofts * fromShare / shares;
            int last = lofts * toShare / shares;
            for (int station = first; station < last && station + 1 < stations.Count; station++)
            {
                double aft = stations[station];
                double fore = stations[station + 1];
                Vector3[][] tops = new Vector3[2][];
                for (int side = 0; side < 2; side++)
                {
                    Vec2[] aftLine = lines[side][station];
                    Vec2[] foreLine = lines[side][station + 1];
                    double aftTop = aftLine[aftLine.Length - 1].Y;
                    double foreTop = foreLine[foreLine.Length - 1].Y;
                    double shared = Math.Min(aftTop, foreTop);
                    int under = Rings(Below(aftLine, shared), Below(foreLine, shared), boot, out Vec2[] aftRing, out Vec2[] foreRing);
                    Skin aftSkin = new Skin(shape, side, station, aft, aftRing, 0.0);
                    Skin foreSkin = new Skin(shape, side, station + 1, fore, foreRing, 0.0);
                    Loft(mesh, aftSkin, foreSkin, under);
                    tops[side] = new[] { aftSkin.Points[aftRing.Length - 1], foreSkin.Points[foreRing.Length - 1] };
                    double halfway = (aft + fore) * 0.5;
                    if (aftTop > shared + Step)
                    {
                        Vec2[] over = Above(aftLine, shared);
                        double girth = Length(Below(aftLine, shared));
                        Loft(mesh, new Skin(shape, side, station, aft, over, girth), new Skin(shape, side, station, halfway, over, girth), 0);
                    }

                    if (foreTop > shared + Step)
                    {
                        Vec2[] over = Above(foreLine, shared);
                        double girth = Length(Below(foreLine, shared));
                        Loft(mesh, new Skin(shape, side, station + 1, halfway, over, girth), new Skin(shape, side, station + 1, fore, over, girth), 0);
                    }
                }

                Lid(mesh, layout, (aft + fore) * 0.5, tops[1][0], tops[0][0], tops[0][1], tops[1][1]);
            }

            if (!rest)
            {
                return;
            }

            // Flat across her stern, port to starboard, where she does not round in to a point
            // there; open where her hull parted (HullShape.TornAft).
            int bottom = Rings(lines[0][0], lines[1][0], boot, out Vec2[] starboardRing, out Vec2[] portRing);
            for (int point = 0; point + 1 < starboardRing.Length && !shape.TornAft; point++)
            {
                mesh.Outdoors = true;
                mesh.Sheet(
                    point < bottom ? (int)ShipPaint.HullBottom : (int)ShipPaint.Hull,
                    (int)ShipPaint.Ceiling,
                    Axes.Point(stations[0], portRing[point].Y, portRing[point].X),
                    Axes.Point(stations[0], starboardRing[point].Y, starboardRing[point].X),
                    Axes.Point(stations[0], starboardRing[point + 1].Y, starboardRing[point + 1].X),
                    Axes.Point(stations[0], portRing[point + 1].Y, portRing[point + 1].X),
                    Vector3.back);
                mesh.Outdoors = false;
            }

            Plating(mesh, layout, shape);
        }

        /// <summary>
        /// A ring of her skin at a place along her: its points, the way her plating looks at
        /// each — square to the ring, and leaning as her breadth at that height changes from
        /// the station before to the one after, so her plating is shaded as one skin and not
        /// as the flats it is drawn in — and where each is on her paint: how far along her,
        /// and how far round her girth from her keel.
        /// </summary>
        private readonly struct Skin
        {
            public readonly Vector3[] Points;
            public readonly Vector3[] Normals;
            public readonly Vector2[] Places;

            public Skin(HullShape shape, int side, int station, double x, Vec2[] ring, double girth)
            {
                double way = side == 0 ? 1.0 : -1.0;
                List<Vec2[]> lines = shape.Lines[side];
                int before = Math.Max(station - 1, 0);
                int after = Math.Min(station + 1, lines.Count - 1);
                double span = shape.Stations[after] - shape.Stations[before];
                Points = new Vector3[ring.Length];
                Normals = new Vector3[ring.Length];
                Places = new Vector2[ring.Length];
                for (int point = 0; point < ring.Length; point++)
                {
                    Vec2 at = ring[point];
                    if (point > 0)
                    {
                        girth += at.DistanceTo(ring[point - 1]);
                    }

                    Vec2 run = ring[Math.Min(point + 1, ring.Length - 1)] - ring[Math.Max(point - 1, 0)];
                    double length = run.Length();
                    Vec2 outward = length > 1e-9 ? new Vec2(run.Y, -run.X) * (way / length) : new Vec2(way, 0.0);
                    double own = Math.Abs(at.X);
                    double aft = HullShape.At(lines[before], at.Y, way);
                    double fore = HullShape.At(lines[after], at.Y, way);
                    double lean = span > 0.0
                        ? ((double.IsNaN(fore) ? own : fore) - (double.IsNaN(aft) ? own : aft)) / span
                        : 0.0;
                    Vec3 normal = new Vec3(-lean * Math.Abs(outward.X), outward.Y, outward.X);
                    Points[point] = Axes.Point(x, at.Y, at.X);
                    Normals[point] = Axes.Point(normal).normalized;
                    Places[point] = new Vector2((float)x, (float)girth);
                }
            }
        }

        /// <summary>The part of a side's line at or under a height, cut where it crosses it.</summary>
        private static Vec2[] Below(Vec2[] line, double height)
        {
            List<Vec2> kept = new List<Vec2> { line[0] };
            for (int index = 1; index < line.Length; index++)
            {
                if (line[index].Y > height + HullShape.Level)
                {
                    Vec2 under = line[index - 1];
                    if (line[index].Y > under.Y)
                    {
                        kept.Add(under + ((line[index] - under) * ((height - under.Y) / (line[index].Y - under.Y))));
                    }

                    break;
                }

                kept.Add(line[index]);
            }

            return kept.ToArray();
        }

        /// <summary>The part of a side's line over a height, from where it crosses it.</summary>
        private static Vec2[] Above(Vec2[] line, double height)
        {
            List<Vec2> kept = new List<Vec2>();
            for (int index = 1; index < line.Length; index++)
            {
                if (line[index].Y <= height + HullShape.Level)
                {
                    continue;
                }

                if (kept.Count == 0)
                {
                    Vec2 under = line[index - 1];
                    kept.Add(
                        line[index].Y > under.Y
                            ? under + ((line[index] - under) * ((height - under.Y) / (line[index].Y - under.Y)))
                            : under);
                }

                kept.Add(line[index]);
            }

            return kept.ToArray();
        }

        /// <summary>
        /// Two stations' lines of a side as two rings of as many points, to loft between: each
        /// line cut at her boot line, and each part walked by the share of its length at which
        /// either line has a corner, so both rings keep every corner of their own line — a
        /// ring is its section's side exactly — and her boot line is a row of every loft.
        /// Each ring in (z, y), as her lines are. Returns how many rows lie under her boot line.
        /// </summary>
        private static int Rings(Vec2[] aftLine, Vec2[] foreLine, double boot, out Vec2[] aftRing, out Vec2[] foreRing)
        {
            Split(aftLine, boot, out Vec2[] aftUnder, out Vec2[] aftOver);
            Split(foreLine, boot, out Vec2[] foreUnder, out Vec2[] foreOver);
            List<double> under = Shares(aftUnder, foreUnder);
            List<double> over = Shares(aftOver, foreOver);
            List<Vec2> aftPoints = new List<Vec2>();
            List<Vec2> forePoints = new List<Vec2>();
            for (int part = 0; part < 2; part++)
            {
                List<double> shares = part == 0 ? under : over;
                for (int index = part; index < shares.Count; index++)
                {
                    aftPoints.Add(Along(part == 0 ? aftUnder : aftOver, shares[index]));
                    forePoints.Add(Along(part == 0 ? foreUnder : foreOver, shares[index]));
                }
            }

            aftRing = aftPoints.ToArray();
            foreRing = forePoints.ToArray();
            return under.Count - 1;
        }

        /// <summary>A side's line as the part under her boot line and the part over it, each at least a point.</summary>
        private static void Split(Vec2[] line, double boot, out Vec2[] under, out Vec2[] over)
        {
            under = Below(line, boot);
            over = Above(line, boot);
            if (over.Length == 0)
            {
                over = new[] { under[under.Length - 1] };
            }

            if (line[0].Y > boot)
            {
                under = new[] { line[0] };
                over = line;
            }
        }

        /// <summary>The shares of their lengths, 0 to 1 in order, at which either of two lines has a corner.</summary>
        private static List<double> Shares(Vec2[] one, Vec2[] other)
        {
            List<double> found = new List<double> { 0.0, 1.0 };
            foreach (Vec2[] line in new[] { one, other })
            {
                double total = Length(line);
                double reach = 0.0;
                for (int index = 1; index + 1 < line.Length && total > 0.0; index++)
                {
                    reach += line[index].DistanceTo(line[index - 1]);
                    found.Add(reach / total);
                }
            }

            found.Sort();
            List<double> shares = new List<double> { 0.0 };
            foreach (double share in found)
            {
                if (share - shares[shares.Count - 1] > 1e-6 && share < 1.0 - 1e-6)
                {
                    shares.Add(share);
                }
            }

            shares.Add(1.0);
            return shares;
        }

        private static double Length(Vec2[] line)
        {
            double total = 0.0;
            for (int index = 1; index < line.Length; index++)
            {
                total += line[index].DistanceTo(line[index - 1]);
            }

            return total;
        }

        /// <summary>The point a share of the way along a line, by its length.</summary>
        private static Vec2 Along(Vec2[] line, double share)
        {
            double reach = Length(line) * share;
            for (int index = 1; index < line.Length; index++)
            {
                double span = line[index].DistanceTo(line[index - 1]);
                if (reach <= span || index == line.Length - 1)
                {
                    return span > 0.0 ? line[index - 1] + ((line[index] - line[index - 1]) * Math.Min(1.0, reach / span)) : line[index];
                }

                reach -= span;
            }

            return line[0];
        }

        /// <summary>
        /// The plates between two rings of a side, the rows under a count in her bottom's
        /// paint: hull paint outside, and inside her what the room it looks into has on its walls.
        /// </summary>
        private static void Loft(MeshBuilder mesh, Skin aft, Skin fore, int rowsUnder)
        {
            // Each plate is two triangles: a plate from a full section to one that has closed
            // to a point is far from flat.
            for (int row = 0; row + 1 < aft.Points.Length; row++)
            {
                int paint = row < rowsUnder ? (int)ShipPaint.HullBottom : (int)ShipPaint.Hull;
                Plate(mesh, paint, aft, row, fore, row, fore, row + 1);
                Plate(mesh, paint, aft, row, fore, row + 1, aft, row + 1);
            }
        }

        /// <summary>One triangle of her plating, seen from outside in its paint and from inside her in white.</summary>
        private static void Plate(MeshBuilder mesh, int paint, Skin one, int a, Skin two, int b, Skin three, int c)
        {
            mesh.Outdoors = true;
            mesh.Curved(
                paint,
                one.Points[a],
                two.Points[b],
                three.Points[c],
                one.Normals[a],
                two.Normals[b],
                three.Normals[c],
                one.Places[a],
                two.Places[b],
                three.Places[c]);
            mesh.Outdoors = false;
            mesh.Curved(
                (int)ShipPaint.Ceiling,
                one.Points[a],
                two.Points[b],
                three.Points[c],
                -one.Normals[a],
                -two.Normals[b],
                -three.Normals[c],
                one.Places[a],
                two.Places[b],
                three.Places[c]);
        }

        /// <summary>
        /// A lid from sheer to sheer over a stretch of her that no deck covers at about her
        /// sheer's height: nothing where her two sides meet over her, as over her counter.
        /// None where her side stands over her highest deck there by no more than a bulwark
        /// (Lidded): a trawler's working deck, a tug's towing deck, open to the sky.
        /// </summary>
        private static void Lid(
            MeshBuilder mesh, ShipLayout layout, double x, Vector3 aftPort, Vector3 aftStarboard, Vector3 foreStarboard, Vector3 forePort)
        {
            double sheer = (aftStarboard.y + foreStarboard.y) * 0.5;
            double rise = Math.Abs(aftStarboard.y - foreStarboard.y);
            if (Lidded(layout, x, sheer, rise))
            {
                mesh.Sheet((int)ShipPaint.Deck, (int)ShipPaint.Ceiling, aftPort, aftStarboard, foreStarboard, forePort, Vector3.up);
                return;
            }

            // A deck at her sheer over the stretch's middle may stop short of its ends: where
            // nothing of hers stands under the sheer there, the lid closes the rest of it, or
            // a slot opens down into her between the deck's end and the next stretch's lid —
            // a black gap at the foot of her forecastle's end wall (#172).
            double aft = aftStarboard.z;
            double fore = foreStarboard.z;
            foreach (Vec2 gap in Gaps(layout, aft, fore, sheer, rise))
            {
                if (!Open(layout, (gap.X + gap.Y) * 0.5))
                {
                    continue;
                }

                float from = (float)((gap.X - aft) / (fore - aft));
                float to = (float)((gap.Y - aft) / (fore - aft));
                mesh.Sheet(
                    (int)ShipPaint.Deck,
                    (int)ShipPaint.Ceiling,
                    Vector3.Lerp(aftPort, forePort, from),
                    Vector3.Lerp(aftStarboard, foreStarboard, from),
                    Vector3.Lerp(aftStarboard, foreStarboard, to),
                    Vector3.Lerp(aftPort, forePort, to),
                    Vector3.up);
            }
        }

        /// <summary>The stretches, aft to fore (x from, x to), of her from aft to fore that no deck at about a sheer's height covers.</summary>
        private static List<Vec2> Gaps(ShipLayout layout, double aft, double fore, double sheer, double rise)
        {
            List<Vec2> covered = new List<Vec2>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (Math.Abs(platform.Height - sheer) < LidSlack + rise && platform.Area.End.X > aft && platform.Area.Position.X < fore)
                {
                    covered.Add(new Vec2(Math.Max(aft, platform.Area.Position.X), Math.Min(fore, platform.Area.End.X)));
                }
            }

            covered.Sort((a, b) => a.X.CompareTo(b.X));
            List<Vec2> gaps = new List<Vec2>();
            double reached = aft;
            foreach (Vec2 span in covered)
            {
                if (span.X > reached + GapLeast)
                {
                    gaps.Add(new Vec2(reached, span.X));
                }

                reached = Math.Max(reached, span.Y);
            }

            if (fore > reached + GapLeast)
            {
                gaps.Add(new Vec2(reached, fore));
            }

            return gaps;
        }

        /// <summary>A stretch of her shorter than this along her is no gap.</summary>
        public const double GapLeast = 0.01;

        /// <summary>Whether no deck of hers at all stands at x: open down into her.</summary>
        private static bool Open(ShipLayout layout, double x)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Area.Position.X <= x && platform.Area.End.X >= x)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>A side standing no more than this over her highest deck is a bulwark round an open deck, not a space to close over.</summary>
        public const double Bulwark = 1.3;

        /// <summary>
        /// Whether a stretch of her at x, her sheer there at a height (rising by so much along
        /// the stretch), is closed over by a lid: no deck of hers there at about her sheer's
        /// height, and her sheer more than a bulwark over the highest deck there — a deck a
        /// bulwark under her sheer is open to the sky, and a lid would be drawn as a second
        /// deck at chest height over the one people stand on.
        /// </summary>
        public static bool Lidded(ShipLayout layout, double x, double sheer, double rise = 0.0)
        {
            double highest = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Area.Position.X > x || platform.Area.End.X < x)
                {
                    continue;
                }

                if (Math.Abs(platform.Height - sheer) < LidSlack + rise)
                {
                    return false;
                }

                highest = Math.Max(highest, platform.Height);
            }

            return !(highest < sheer && sheer - highest <= Bulwark);
        }

        /// <summary>
        /// How far in from her shell her deck plating starts where a deck reaches it: past the
        /// plate's thickness a deck is brought in by (ShipDrawing.ShellInset), under its edge.
        /// </summary>
        public const double Seam = ShipDrawing.ShellInset + 0.02;

        /// <summary>
        /// Her deck plating out to her shell, either side, wherever her decks' rectangles at a
        /// height stop short of it, and across the seam where they reach it (Seam): planks
        /// over, white under.
        /// </summary>
        private static void Plating(MeshBuilder mesh, ShipLayout layout, HullShape shape)
        {
            double aftEnd = shape.Stations[0];
            double foreEnd = shape.Stations[shape.Stations.Count - 1];
            SortedSet<double> heights = new SortedSet<double>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                heights.Add(platform.Height);
            }

            // Cut at every station as well as every PlateStep: her breadth runs straight only
            // from station to station, and a plate across one — her bow's, faired every
            // EndStep — fell short of her side there in a sliver the sky showed through, a
            // serrated white edge along the deckhead (#236).
            int steps = (int)Math.Ceiling((foreEnd - aftEnd) / PlateStep);
            SortedSet<double> cuts = new SortedSet<double>(shape.Stations);
            for (int step = 0; step <= steps; step++)
            {
                cuts.Add(aftEnd + ((foreEnd - aftEnd) * step / steps));
            }

            List<double> ends = new List<double>(cuts);
            List<Rect2> level = new List<Rect2>();
            foreach (double height in heights)
            {
                // The decks at this height, gathered once: a Titanic's every deck was asked of at
                // every plate of every height (#312).
                level.Clear();
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    if (platform.Height == height)
                    {
                        level.Add(platform.Area);
                    }
                }

                double y = height - PlateDrop;
                for (int step = 0; step + 1 < ends.Count; step++)
                {
                    double from = ends[step];
                    double to = ends[step + 1];
                    double x = (from + to) * 0.5;
                    for (int way = -1; way <= 1; way += 2)
                    {
                        double edge = double.NegativeInfinity;
                        foreach (Rect2 area in level)
                        {
                            if (area.Position.X <= x && area.End.X >= x)
                            {
                                edge = Math.Max(edge, way > 0 ? area.End.Y : -area.Position.Y);
                            }
                        }

                        if (double.IsNegativeInfinity(edge))
                        {
                            continue;
                        }

                        double shellAft = shape.Breadth(from, y, way);
                        double shellFore = shape.Breadth(to, y, way);
                        if (double.IsNaN(shellAft) || double.IsNaN(shellFore))
                        {
                            continue;
                        }

                        // Where the deck reaches her shell, it is drawn brought in a plate's
                        // thickness inside it (ShipDrawing.Fitted): the plating closes that seam
                        // too, or the sun shone down it onto the top of her side under the deck
                        // in a serrated white line along the deckhead (#236).
                        double inAft = Math.Min(edge, shellAft - Seam);
                        double inFore = Math.Min(edge, shellFore - Seam);
                        mesh.Sheet(
                            (int)ShipPaint.Deck,
                            (int)ShipPaint.Ceiling,
                            Axes.Point(from, y, inAft * way),
                            Axes.Point(to, y, inFore * way),
                            Axes.Point(to, y, Math.Max(inFore, shellFore) * way),
                            Axes.Point(from, y, Math.Max(inAft, shellAft) * way),
                            Vector3.up);
                    }
                }
            }
        }
    }
}
