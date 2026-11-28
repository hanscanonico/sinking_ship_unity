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
                    int under = Rings(Below(aftLine, shared), Below(foreLine, shared), aft, fore, boot, out Vector3[] aftRing, out Vector3[] foreRing);
                    Loft(mesh, aftRing, foreRing, side, under);
                    tops[side] = new[] { aftRing[aftRing.Length - 1], foreRing[foreRing.Length - 1] };
                    double halfway = (aft + fore) * 0.5;
                    if (aftTop > shared + Step)
                    {
                        Vec2[] over = Above(aftLine, shared);
                        Loft(mesh, Ring(over, aft), Ring(over, halfway), side, 0);
                    }

                    if (foreTop > shared + Step)
                    {
                        Vec2[] over = Above(foreLine, shared);
                        Loft(mesh, Ring(over, halfway), Ring(over, fore), side, 0);
                    }
                }

                Lid(mesh, layout, (aft + fore) * 0.5, tops[1][0], tops[0][0], tops[0][1], tops[1][1]);
            }

            // Flat across her stern, port to starboard.
            int bottom = Rings(lines[0][0], lines[1][0], stations[0], stations[0], boot, out Vector3[] starboard, out Vector3[] port);
            for (int point = 0; point + 1 < starboard.Length; point++)
            {
                mesh.Outdoors = true;
                mesh.Sheet(
                    point < bottom ? (int)ShipPaint.HullBottom : (int)ShipPaint.Hull,
                    (int)ShipPaint.Ceiling,
                    port[point],
                    starboard[point],
                    starboard[point + 1],
                    port[point + 1],
                    Vector3.back);
                mesh.Outdoors = false;
            }

            Plating(mesh, layout, shape);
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
        /// Returns how many rows lie under her boot line.
        /// </summary>
        private static int Rings(Vec2[] aftLine, Vec2[] foreLine, double aft, double fore, double boot, out Vector3[] aftRing, out Vector3[] foreRing)
        {
            Split(aftLine, boot, out Vec2[] aftUnder, out Vec2[] aftOver);
            Split(foreLine, boot, out Vec2[] foreUnder, out Vec2[] foreOver);
            List<double> under = Shares(aftUnder, foreUnder);
            List<double> over = Shares(aftOver, foreOver);
            List<Vector3> aftPoints = new List<Vector3>();
            List<Vector3> forePoints = new List<Vector3>();
            for (int part = 0; part < 2; part++)
            {
                List<double> shares = part == 0 ? under : over;
                for (int index = part; index < shares.Count; index++)
                {
                    Vec2 a = Along(part == 0 ? aftUnder : aftOver, shares[index]);
                    Vec2 f = Along(part == 0 ? foreUnder : foreOver, shares[index]);
                    aftPoints.Add(Axes.Point(aft, a.Y, a.X));
                    forePoints.Add(Axes.Point(fore, f.Y, f.X));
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

        /// <summary>A line at a station as a ring: a strip of her side over a step in her sheer.</summary>
        private static Vector3[] Ring(Vec2[] line, double x)
        {
            Vector3[] ring = new Vector3[line.Length];
            for (int point = 0; point < ring.Length; point++)
            {
                ring[point] = Axes.Point(x, line[point].Y, line[point].X);
            }

            return ring;
        }

        /// <summary>
        /// The plates between two rings of a side — 0 starboard, 1 port —, the rows under a
        /// count in her bottom's paint: hull paint outside, white inside.
        /// </summary>
        private static void Loft(MeshBuilder mesh, Vector3[] aft, Vector3[] fore, int side, int rowsUnder)
        {
            // Along her crossed with up her side looks inboard to starboard, outboard to port.
            // Each plate is two triangles, each looking its own way: a plate from a full
            // section to one that has closed to a point is far from flat.
            float sign = side == 0 ? -1f : 1f;
            for (int row = 0; row + 1 < aft.Length; row++)
            {
                int paint = row < rowsUnder ? (int)ShipPaint.HullBottom : (int)ShipPaint.Hull;
                mesh.Outdoors = true;
                mesh.Sheet(
                    paint,
                    (int)ShipPaint.Ceiling,
                    aft[row],
                    fore[row],
                    fore[row + 1],
                    Vector3.Cross(fore[row] - aft[row], fore[row + 1] - fore[row]) * sign);
                mesh.Sheet(
                    paint,
                    (int)ShipPaint.Ceiling,
                    aft[row],
                    fore[row + 1],
                    aft[row + 1],
                    Vector3.Cross(fore[row + 1] - aft[row + 1], aft[row + 1] - aft[row]) * sign);
                mesh.Outdoors = false;
            }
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

            mesh.Sheet((int)ShipPaint.Hull, (int)ShipPaint.Ceiling, aftPort, aftStarboard, foreStarboard, forePort, Vector3.up);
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
