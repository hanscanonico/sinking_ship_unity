using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her shell, drawn from the sections her structure is cut in (D6), as the Godot game's
    /// greybox draws it: each section's side from her keel up to her sheer — as far as its
    /// outline climbs and stands out —, lofted from section to section, flat across her stern
    /// and closed onto her centreline at her stem; red oxide under her boot line; white
    /// inside; her deck plating out to the shell where her decks' rectangles stop short of
    /// it; and a lid over a stretch of her that no deck covers. A plain loft: a step in her
    /// sheer is a slope from one section to the next, and nothing is fitted to her (no keel
    /// bar, rudder, propeller or anchors).
    /// </summary>
    public static class HullDrawing
    {
        /// <summary>Points up each side, keel to sheer, and how far apart at most on her longest side.</summary>
        public const int SidePoints = 18;
        public const double SideSpacing = 0.5;

        /// <summary>Two heights, or two breadths, this close are one.</summary>
        public const double Level = 1e-3;

        /// <summary>How far over her waterline her boot line runs.</summary>
        public const double BootAbove = 0.35;

        /// <summary>A deck's plating lies this far under its planks' top.</summary>
        public const double PlateDrop = 0.011;

        /// <summary>How long a piece of deck plating is, along her.</summary>
        public const double PlateStep = 0.5;

        /// <summary>A deck this near her sheer covers her there: no lid.</summary>
        public const double LidSlack = 0.35;

        public static void Into(MeshBuilder mesh, ShipLayout layout)
        {
            ShipStructure structure = layout.Structure!;
            List<HullSection> sections = structure.Sections;
            if (sections.Count < 2)
            {
                return;
            }

            List<Vec2[]>[] sides = { new List<Vec2[]>(), new List<Vec2[]>() };
            double longest = 0.0;
            foreach (HullSection section in sections)
            {
                for (int side = 0; side < 2; side++)
                {
                    Vec2[] line = Side(section.Outline, side == 0 ? 1.0 : -1.0);
                    sides[side].Add(line);
                    longest = Math.Max(longest, Length(line));
                }
            }

            int count = Math.Max(SidePoints, (int)Math.Ceiling(longest / SideSpacing) + 1);

            // Her rings, aft to fore: her stern's flat end, every section, her stem.
            List<double> stations = new List<double>();
            List<Vector3[]>[] rings = { new List<Vector3[]>(), new List<Vector3[]>() };
            HullSection first = sections[0];
            HullSection last = sections[sections.Count - 1];
            for (int index = -1; index <= sections.Count; index++)
            {
                int held = Mathf.Clamp(index, 0, sections.Count - 1);
                double x = index < 0
                    ? first.X - (first.Length * 0.5)
                    : index == sections.Count ? last.X + (last.Length * 0.5) : sections[held].X;
                stations.Add(x);
                for (int side = 0; side < 2; side++)
                {
                    Vec2[] line = Resampled(sides[side][held], count);
                    Vector3[] ring = new Vector3[count];
                    for (int point = 0; point < count; point++)
                    {
                        ring[point] = Axes.Point(x, line[point].Y, index == sections.Count ? 0.0 : line[point].X);
                    }

                    rings[side].Add(ring);
                }
            }

            float boot = (float)(structure.WaterlineY + BootAbove);
            float middle = (float)((structure.KeelY + structure.WaterlineY) * 0.5);
            for (int side = 0; side < 2; side++)
            {
                for (int ring = 0; ring + 1 < stations.Count; ring++)
                {
                    Vector3[] aft = rings[side][ring];
                    Vector3[] fore = rings[side][ring + 1];
                    for (int point = 0; point + 1 < count; point++)
                    {
                        Plate(mesh, aft[point], fore[point], fore[point + 1], aft[point + 1], boot, middle);
                    }
                }
            }

            // Flat across her stern, port to starboard.
            Vector3[] starboard = rings[0][0];
            Vector3[] port = rings[1][0];
            for (int point = 0; point + 1 < count; point++)
            {
                int paint = (starboard[point].y + starboard[point + 1].y) * 0.5f < boot
                    ? (int)ShipPaint.HullBottom
                    : (int)ShipPaint.Hull;
                mesh.Outdoors = true;
                mesh.Sheet(
                    paint,
                    (int)ShipPaint.Ceiling,
                    port[point],
                    starboard[point],
                    starboard[point + 1],
                    port[point + 1],
                    Vector3.back);
                mesh.Outdoors = false;
            }

            Lids(mesh, layout, stations, rings, count);
            Plating(mesh, layout, stations[0], stations[stations.Count - 1]);
        }

        /// <summary>
        /// One side of an outline — side 1 for starboard, -1 for port — in (z, y) from her keel
        /// up to her sheer: from where the outline starts, or ends, while it climbs and stands out.
        /// </summary>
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
                    if (point.Y < before.Y - Level || point.X * side < (before.X * side) - Level)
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

        /// <summary>A line as so many points evenly along it.</summary>
        public static Vec2[] Resampled(Vec2[] line, int count)
        {
            if (line.Length < 2)
            {
                line = new[] { line[0], line[0] };
            }

            double[] lengths = new double[line.Length];
            for (int index = 1; index < line.Length; index++)
            {
                lengths[index] = lengths[index - 1] + line[index].DistanceTo(line[index - 1]);
            }

            double total = lengths[lengths.Length - 1];
            Vec2[] points = new Vec2[count];
            int at = 0;
            for (int step = 0; step < count; step++)
            {
                double reach = total * step / (count - 1);
                while (at < line.Length - 2 && lengths[at + 1] < reach)
                {
                    at++;
                }

                double span = lengths[at + 1] - lengths[at];
                double share = span > 0.0 ? Math.Min(1.0, Math.Max(0.0, (reach - lengths[at]) / span)) : 0.0;
                points[step] = line[at] + ((line[at + 1] - line[at]) * share);
            }

            return points;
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

        /// <summary>
        /// One plate of her shell, lower edge then upper: hull paint outside — red oxide under
        /// the boot line, the plate cut along it where it crosses both ends — and white inside.
        /// </summary>
        private static void Plate(
            MeshBuilder mesh, Vector3 lowAft, Vector3 lowFore, Vector3 highFore, Vector3 highAft, float boot, float middle)
        {
            bool cutAft = lowAft.y < boot && highAft.y > boot;
            bool cutFore = lowFore.y < boot && highFore.y > boot;
            if (cutAft && cutFore)
            {
                Vector3 midAft = Vector3.Lerp(lowAft, highAft, (boot - lowAft.y) / (highAft.y - lowAft.y));
                Vector3 midFore = Vector3.Lerp(lowFore, highFore, (boot - lowFore.y) / (highFore.y - lowFore.y));
                Skin(mesh, (int)ShipPaint.HullBottom, lowAft, lowFore, midFore, midAft, middle);
                Skin(mesh, (int)ShipPaint.Hull, midAft, midFore, highFore, highAft, middle);
                return;
            }

            float height = (lowAft.y + lowFore.y + highFore.y + highAft.y) * 0.25f;
            Skin(mesh, height < boot ? (int)ShipPaint.HullBottom : (int)ShipPaint.Hull, lowAft, lowFore, highFore, highAft, middle);
        }

        private static void Skin(MeshBuilder mesh, int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float middle)
        {
            Vector3 centre = (a + b + c + d) * 0.25f;
            // Outward is away from her axis: the line along her, halfway down her draught.
            Vector3 outward = centre - new Vector3(0f, middle, centre.z);
            mesh.Outdoors = true;
            mesh.Sheet(paint, (int)ShipPaint.Ceiling, a, b, c, d, outward);
            mesh.Outdoors = false;
        }

        /// <summary>
        /// A lid from sheer to sheer over each stretch of her that no deck covers at about her
        /// sheer's height: her counter's top, at her stern.
        /// </summary>
        private static void Lids(
            MeshBuilder mesh, ShipLayout layout, List<double> stations, List<Vector3[]>[] rings, int count)
        {
            for (int ring = 0; ring + 1 < stations.Count; ring++)
            {
                Vector3 aftStarboard = rings[0][ring][count - 1];
                Vector3 foreStarboard = rings[0][ring + 1][count - 1];
                double x = (stations[ring] + stations[ring + 1]) * 0.5;
                double sheer = (aftStarboard.y + foreStarboard.y) * 0.5;
                bool covered = false;
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    covered |= platform.Area.Position.X <= x
                        && platform.Area.End.X >= x
                        && Math.Abs(platform.Height - sheer) < LidSlack + Math.Abs(aftStarboard.y - foreStarboard.y);
                }

                if (!covered)
                {
                    mesh.Sheet(
                        (int)ShipPaint.Hull,
                        (int)ShipPaint.Ceiling,
                        rings[1][ring][count - 1],
                        aftStarboard,
                        foreStarboard,
                        rings[1][ring + 1][count - 1],
                        Vector3.up);
                }
            }
        }

        /// <summary>
        /// Her deck plating out to her shell, either side, wherever her decks' rectangles at a
        /// height stop short of it: planks over, white under.
        /// </summary>
        private static void Plating(MeshBuilder mesh, ShipLayout layout, double aftEnd, double foreEnd)
        {
            ShipStructure structure = layout.Structure!;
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

                        double shellAft = structure.HalfBreadth(from, y, way);
                        double shellFore = structure.HalfBreadth(to, y, way);
                        if (double.IsNegativeInfinity(edge) || shellAft <= 0.0 || shellFore <= 0.0)
                        {
                            continue;
                        }

                        if (shellAft < edge + Level && shellFore < edge + Level)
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
