using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A ship under sail's head: the knee standing forward of her swept stem under her
    /// bowsprit, from under her waterline up to her stemhead, reaching out more the higher
    /// it stands and curled up at its head in a fiddle scroll — a clipper's beak. A slab of
    /// her plating's paint on her centreline, fitted to her drawn stem (HullShape.StemX).
    /// Drawn only: nothing of it is her data's, and nothing stands on it (D6).
    /// </summary>
    public static class HeadKnee
    {
        /// <summary>How far forward of her stem the knee reaches at her stemhead, and how far at its foot.</summary>
        public const double Reach = 0.9;
        public const double FootReach = 0.12;

        /// <summary>How far under her waterline its foot is, how thick it is, and how wide its scroll curls under her stemhead.</summary>
        public const double Under = 0.4;
        public const double Thickness = 0.4;
        public const double Curl = 0.3;

        private const int Steps = 14;

        /// <summary>Its outline in her ship space (x, y) on her centreline: up its after edge on her stem, round its scroll and down its fore edge; empty for none.</summary>
        public static List<Vec2> Outline(HullShape shape, double waterline)
        {
            List<Vec2> outline = new List<Vec2>();
            if (!shape.Clipper)
            {
                return outline;
            }

            double foot = waterline - Under;
            double head = shape.StemHead;
            if (head <= foot)
            {
                return outline;
            }

            List<Vec2> fore = new List<Vec2>();
            for (int step = 0; step <= Steps; step++)
            {
                double share = (double)step / Steps;
                double y = foot + ((head - foot) * share);
                double stem = shape.StemX(y);
                outline.Add(new Vec2(stem, y));
                fore.Add(new Vec2(stem + FootReach + ((Reach - FootReach) * share * share), y));
            }

            // The scroll: from its after edge's top over and down onto its fore edge, curled
            // under her stemhead, never standing over her sheer.
            Vec2 tip = fore[fore.Count - 1];
            double radius = Curl * 0.5;
            double centre = head - radius;
            for (int step = 0; step <= 6; step++)
            {
                double angle = Math.PI * (1.0 - (step / 6.0));
                outline.Add(new Vec2(tip.X - radius + (radius * Math.Cos(angle)), centre + (radius * Math.Sin(angle))));
            }

            // Down its fore edge from under the scroll.
            fore[fore.Count - 1] = new Vec2(tip.X, centre);
            for (int step = fore.Count - 1; step >= 0; step--)
            {
                outline.Add(fore[step]);
            }

            return outline;
        }

        /// <summary>Where along her its fore edge stands at a height; NaN past its foot or head.</summary>
        public static double ForeAt(HullShape shape, double waterline, double y)
        {
            double foot = waterline - Under;
            if (!shape.Clipper || y < foot || y > shape.StemHead)
            {
                return double.NaN;
            }

            double share = (y - foot) / (shape.StemHead - foot);
            return shape.StemX(y) + FootReach + ((Reach - FootReach) * share * share);
        }

        public static void Draw(MeshBuilder mesh, HullShape shape, double waterline)
        {
            List<Vec2> outline = Outline(shape, waterline);
            if (outline.Count < 3)
            {
                return;
            }

            int paint = (int)ShipPaint.Hull;
            float half = (float)(Thickness * 0.5);
            Vector3 side = Axes.Point(new Vec3(0.0, 0.0, half));

            // Its two faces, strip by strip from its after edge to its fore edge.
            int up = Steps + 1;
            int count = outline.Count;
            for (int step = 0; step + 1 < up; step++)
            {
                Vector3 aftLow = Point(outline[step]);
                Vector3 aftHigh = Point(outline[step + 1]);
                Vector3 foreLow = Point(outline[count - 1 - step]);
                Vector3 foreHigh = Point(outline[count - 2 - step]);
                mesh.Quad(paint, aftLow + side, foreLow + side, foreHigh + side, aftHigh + side, side.normalized);
                mesh.Quad(paint, aftHigh - side, foreHigh - side, foreLow - side, aftLow - side, -side.normalized);
            }

            // The scroll's faces, fanned from its middle.
            Vector3 middle = Vector3.zero;
            for (int point = up - 1; point <= up + 7 && point < count; point++)
            {
                middle += Point(outline[point]);
            }

            middle /= Math.Min(count, up + 8) - (up - 1);
            for (int point = up - 1; point < up + 6 && point + 1 < count; point++)
            {
                Vector3 a = Point(outline[point]);
                Vector3 b = Point(outline[point + 1]);
                mesh.Quad(paint, a + side, b + side, middle + side, middle + side, side.normalized);
                mesh.Quad(paint, b - side, a - side, middle - side, middle - side, -side.normalized);
            }

            // Round its edge, but where it lies on her stem.
            for (int point = up - 1; point + 1 < count; point++)
            {
                Vector3 a = Point(outline[point]);
                Vector3 b = Point(outline[point + 1]);
                Vec2 run = outline[point + 1] - outline[point];
                if (run.Length() <= 1e-6)
                {
                    continue;
                }

                Vector3 outward = Axes.Point(new Vec3(run.Y, -run.X, 0.0)).normalized;
                mesh.Quad(paint, a - side, b - side, b + side, a + side, outward);
            }
        }

        private static Vector3 Point(Vec2 at)
        {
            return Axes.Point(at.X, at.Y, 0.0);
        }
    }
}
