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

        public static void Into(MeshBuilder mesh, ShipLayout layout, HullShape shape)
        {
            ShipStructure structure = layout.Structure!;
            List<double> stations = shape.Stations;
            List<Vec2[]>[] lines = shape.Lines;
            double boot = structure.WaterlineY + BootAbove;
            for (int station = 0; station + 1 < stations.Count; station++)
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
        /// </summary>
        private static void Lid(
            MeshBuilder mesh, ShipLayout layout, double x, Vector3 aftPort, Vector3 aftStarboard, Vector3 foreStarboard, Vector3 forePort)
        {
            double sheer = (aftStarboard.y + foreStarboard.y) * 0.5;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Area.Position.X <= x
                    && platform.Area.End.X >= x
                    && Math.Abs(platform.Height - sheer) < LidSlack + Math.Abs(aftStarboard.y - foreStarboard.y))
                {
                    return;
                }
            }

            mesh.Sheet((int)ShipPaint.Deck, (int)ShipPaint.Ceiling, aftPort, aftStarboard, foreStarboard, forePort, Vector3.up);
        }

        /// <summary>
        /// Her deck plating out to her shell, either side, wherever her decks' rectangles at a
        /// height stop short of it: planks over, white under.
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

            int steps = (int)Math.Ceiling((foreEnd - aftEnd) / PlateStep);
            foreach (double height in heights)
            {
                double y = height - PlateDrop;
                for (int step = 0; step < steps; step++)
                {
                    double from = aftEnd + ((foreEnd - aftEnd) * step / steps);
                    double to = aftEnd + ((foreEnd - aftEnd) * (step + 1) / steps);
                    double x = (from + to) * 0.5;
                    for (int way = -1; way <= 1; way += 2)
                    {
                        double edge = double.NegativeInfinity;
                        foreach (ShipPlatform platform in layout.Platforms)
                        {
                            Rect2 area = platform.Area;
                            if (platform.Height == height && area.Position.X <= x && area.End.X >= x)
                            {
                                edge = Math.Max(edge, way > 0 ? area.End.Y : -area.Position.Y);
                            }
                        }

                        double shellAft = shape.Breadth(from, y, way);
                        double shellFore = shape.Breadth(to, y, way);
                        if (double.IsNegativeInfinity(edge) || double.IsNaN(shellAft) || double.IsNaN(shellFore))
                        {
                            continue;
                        }

                        if (shellAft < edge + HullShape.Level && shellFore < edge + HullShape.Level)
                        {
                            continue;
                        }

                        mesh.Sheet(
                            (int)ShipPaint.Deck,
                            (int)ShipPaint.Ceiling,
                            Axes.Point(from, y, edge * way),
                            Axes.Point(to, y, edge * way),
                            Axes.Point(to, y, Math.Max(edge, shellFore) * way),
                            Axes.Point(from, y, Math.Max(edge, shellAft) * way),
                            Vector3.up);
                    }
                }
            }
        }
    }
}
