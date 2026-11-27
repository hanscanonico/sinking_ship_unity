using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Her hull held level (§5b.1, SH26: heave only): the volume under a level sea at any
    /// height, and the height at which she displaces a given volume. Built once from her
    /// sections: each section's breadth runs straight between the heights of its outline's
    /// corners, so the hull's volume is exact and quadratic between those heights, and
    /// inverting it takes one square root — no search, no Vec3, no sine (D4, R21).
    /// The Godot game's NativeLevelHull and native_off are not here: this is the path they
    /// stood in for.
    /// </summary>
    public sealed class LevelHull
    {
        /// <summary>
        /// Every corner height of every section, ascending; per stretch between two of them,
        /// the hull's breadth times length at its foot and how fast that grows per metre up;
        /// and the volume under each height.
        /// </summary>
        private readonly double[] _heights;
        private readonly double[] _areas;
        private readonly double[] _growth;
        private readonly double[] _volumes;

        public LevelHull(List<HullSection> sections)
        {
            List<double[]> lines = new List<double[]>();
            foreach (HullSection section in sections)
            {
                lines.Add(BreadthLines(section));
            }

            List<double> heights = new List<double>();
            foreach (double[] line in lines)
            {
                for (int index = 0; index < line.Length; index += 3)
                {
                    heights.Add(line[index]);
                }
            }

            _heights = Ascending(heights);
            int[] at = new int[sections.Count];
            int stretches = SimMath.Max(_heights.Length - 1, 0);
            _areas = new double[stretches];
            _growth = new double[stretches];
            _volumes = new double[stretches + 1];
            _volumes[0] = 0.0;
            for (int index = 0; index < _heights.Length - 1; index++)
            {
                double foot = _heights[index];
                double area = 0.0;
                double growth = 0.0;
                for (int section = 0; section < sections.Count; section++)
                {
                    double[] line = lines[section];

                    // Each section's stretches run up the global heights in step with them.
                    while (at[section] + 3 < line.Length && line[at[section] + 3] <= foot)
                    {
                        at[section] += 3;
                    }

                    int from = at[section];
                    if (from + 3 >= line.Length || line[from] > foot)
                    {
                        continue;
                    }

                    double length = sections[section].Length;
                    area += (line[from + 1] + (line[from + 2] * (foot - line[from]))) * length;
                    growth += line[from + 2] * length;
                }

                _areas[index] = area;
                _growth[index] = growth;
                double rise = _heights[index + 1] - foot;
                _volumes[index + 1] = _volumes[index] + (area * rise) + (growth * rise * rise * 0.5);
            }
        }

        /// <summary>The volume under a level sea height up her hull, in m³.</summary>
        public double Volume(double height)
        {
            if (height <= _heights[0])
            {
                return 0.0;
            }

            if (height >= _heights[_heights.Length - 1])
            {
                return _volumes[_volumes.Length - 1];
            }

            int index = Stretch(height);
            double rise = height - _heights[index];
            return _volumes[index] + (_areas[index] * rise) + (_growth[index] * rise * rise * 0.5);
        }

        /// <summary>
        /// The height of a level sea under which she displaces displaced m³; infinite when
        /// that is more than her whole hull holds.
        /// </summary>
        public double HeightOf(double displaced)
        {
            if (displaced <= 0.0)
            {
                return _heights[0];
            }

            if (displaced > _volumes[_volumes.Length - 1])
            {
                return double.PositiveInfinity;
            }

            int low = 0;
            int high = _volumes.Length - 1;
            while (high - low > 1)
            {
                int middle = (low + high) >> 1;
                if (_volumes[middle] <= displaced)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            double rest = displaced - _volumes[low];
            double area = _areas[low];

            // The root of growth/2 · rise² + area · rise = rest, in the form that keeps its
            // precision where the area is small.
            double root = SimMath.Sqrt((area * area) + (2.0 * _growth[low] * rest));
            return _heights[low] + (area + root > 0.0 ? 2.0 * rest / (area + root) : 0.0);
        }

        /// <summary>The area of her waterplane under a level sea at height, in m².</summary>
        public double Waterplane(double height)
        {
            if (height <= _heights[0] || height >= _heights[_heights.Length - 1])
            {
                return 0.0;
            }

            int index = Stretch(height);
            return _areas[index] + (_growth[index] * (height - _heights[index]));
        }

        /// <summary>
        /// Where the sea stands up her once she carries displaced m³ of weight as sea,
        /// seconds after it stood at sea: level where her lift is her weight;
        /// where no height of the sea holds her, lower by the speed a hull of waterplane
        /// plan sinks at whose weight past her lift is dragged through the water
        /// broadside (SeaPhysics.SinkDrag of physics), est. (SinkStepper without the
        /// attitude stage).
        /// </summary>
        public double Settled(double sea, double displaced, double seconds, double plan, SeaPhysics physics)
        {
            if (displaced <= Whole())
            {
                return HeightOf(displaced);
            }

            double excess = displaced - Volume(sea);
            return sea + (SimMath.Sqrt(2.0 * physics.Gravity * excess / (physics.SinkDrag * plan)) * seconds);
        }

        /// <summary>Everything her hull holds, in m³.</summary>
        public double Whole()
        {
            return _volumes[_volumes.Length - 1];
        }

        /// <summary>The height of her keel and of the top of everything enclosed.</summary>
        public double Bottom()
        {
            return _heights[0];
        }

        public double Top()
        {
            return _heights[_heights.Length - 1];
        }

        /// <summary>The stretch between two corner heights that height stands in.</summary>
        private int Stretch(double height)
        {
            int low = 0;
            int high = _heights.Length - 1;
            while (high - low > 1)
            {
                int middle = (low + high) >> 1;
                if (_heights[middle] <= height)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        /// <summary>
        /// A section's breadth as straight lines between its outline's corner heights:
        /// per stretch, its foot, the breadth there and how fast it grows per metre up — read
        /// a quarter and three quarters of the way up the stretch, never at a corner — and a
        /// last height closing the last stretch.
        /// </summary>
        private static double[] BreadthLines(HullSection section)
        {
            List<double> corners = new List<double>();
            foreach (Vec2 point in section.Outline)
            {
                corners.Add(point.Y);
            }

            double[] heights = Ascending(corners);
            double[] line = new double[heights.Length * 3];
            for (int index = 0; index < heights.Length - 1; index++)
            {
                double foot = heights[index];
                double rise = heights[index + 1] - foot;
                double low = Breadth(section, foot + (rise * 0.25));
                double high = Breadth(section, foot + (rise * 0.75));
                double growth = (high - low) / (rise * 0.5);
                line[index * 3] = foot;
                line[(index * 3) + 1] = low - (growth * rise * 0.25);
                line[(index * 3) + 2] = growth;
            }

            line[(heights.Length - 1) * 3] = heights[heights.Length - 1];
            line[((heights.Length - 1) * 3) + 1] = 0.0;
            line[((heights.Length - 1) * 3) + 2] = 0.0;
            return line;
        }

        /// <summary>
        /// How much of the line at height across a section lies inside its
        /// outline, in metres.
        /// </summary>
        private static double Breadth(HullSection section, double height)
        {
            List<double> crossings = new List<double>();
            Vec2[] outline = section.Outline;
            for (int index = 0; index < outline.Length; index++)
            {
                Vec2 a = outline[index];
                Vec2 b = outline[(index + 1) % outline.Length];
                if ((a.Y - height) * (b.Y - height) < 0.0)
                {
                    crossings.Add(a.X + ((b.X - a.X) * (height - a.Y) / (b.Y - a.Y)));
                }
            }

            crossings.Sort();
            double breadth = 0.0;
            for (int pair = 0; pair < crossings.Count / 2; pair++)
            {
                breadth += crossings[(pair * 2) + 1] - crossings[pair * 2];
            }

            return breadth;
        }

        /// <summary>
        /// Each of some heights once, ascending: what the Godot game takes from a
        /// dictionary's keys, sorted — here sorted first and each kept once, so no order
        /// of a hash can reach it.
        /// </summary>
        private static double[] Ascending(List<double> heights)
        {
            List<double> sorted = new List<double>(heights);
            sorted.Sort();
            List<double> once = new List<double>();
            foreach (double height in sorted)
            {
                if (once.Count == 0 || once[once.Count - 1] != height)
                {
                    once.Add(height);
                }
            }

            return once.ToArray();
        }
    }
}
