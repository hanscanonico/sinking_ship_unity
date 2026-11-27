using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// One cut across the hull (§5b.2): the outline of everything enclosed at X —
    /// the hull from its keel to its sheer and the deckhouses on it — standing for the
    /// stretch of hull Length long about it. Ship-local metres (D6).
    /// </summary>
    public sealed class HullSection
    {
        /// <summary>Where along the ship it is cut, and the length of hull it stands for, centred on it.</summary>
        public double X;
        public double Length;

        /// <summary>
        /// Closed and counter-clockwise in (z, y) — z to starboard, y up — its last point
        /// joining its first.
        /// </summary>
        public Vec2[] Outline = Array.Empty<Vec2>();

        /// <summary>
        /// The z of the outline's outermost point at a height on a side — 1 for
        /// starboard, -1 for port: where her shell stands there; NaN where the outline does not
        /// reach that height.
        /// </summary>
        public double ShellAt(double y, int side)
        {
            double outermost = double.NegativeInfinity;
            for (int index = 0; index < Outline.Length; index++)
            {
                Vec2 a = Outline[index];
                Vec2 b = Outline[(index + 1) % Outline.Length];
                if (a.Y == b.Y || (a.Y - y) * (b.Y - y) > 0.0)
                {
                    continue;
                }

                double z = a.X + ((b.X - a.X) * (y - a.Y) / (b.Y - a.Y));
                outermost = SimMath.Max(outermost, z * side);
            }

            return outermost > double.NegativeInfinity ? outermost * side : double.NaN;
        }

        /// <summary>ShellAt() at each of some heights on a side.</summary>
        public double[] ShellsAt(double[] heights, int side)
        {
            double[] found = new double[heights.Length];
            for (int at = 0; at < heights.Length; at++)
            {
                found[at] = ShellAt(heights[at], side);
            }

            return found;
        }

        /// <summary>Every reason this section cannot be read; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Length <= 0.0)
            {
                found.Add("structure: section at x " + SimText.Num(X) + " has no length");
            }

            if (Outline.Length < 3)
            {
                found.Add("structure: section at x " + SimText.Num(X) + " has no outline");
                return found;
            }

            double twice = 0.0;
            for (int index = 0; index < Outline.Length; index++)
            {
                Vec2 a = Outline[index];
                Vec2 b = Outline[(index + 1) % Outline.Length];
                twice += (a.X * b.Y) - (b.X * a.Y);
            }

            if (twice <= 0.0)
            {
                found.Add("structure: section at x " + SimText.Num(X) + " is not counter-clockwise");
            }

            return found;
        }
    }
}
