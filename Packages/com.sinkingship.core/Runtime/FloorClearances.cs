using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// What Surfaces.Under reads to stand feet on a floor without looking at the rest of its
    /// cell (SH18): per cell of a Surfaces' grid, its platforms, and for each the distance
    /// from its height to the heights every other surface of the cell stands at — a ramp
    /// anywhere between its ends — less a slack. Every other surface but a ramp stands at
    /// its top, so the nearest of those is either side of a platform's own height among the
    /// cell's heights sorted: a ship on her side (Faces) has hundreds over a cell, which all
    /// against all would take her bots most of a second to set up.
    /// </summary>
    public sealed class FloorClearances
    {
        /// <summary>Per cell, its platforms in the order the cell lists them, and their clearances.</summary>
        public List<int[]> Floors = new List<int[]>();
        public List<double[]> Clearances = new List<double[]>();

        /// <summary>
        /// The clearances over a grid's cells of surfaces standing at their tops — platforms
        /// numbered below the first ramp, ramps from there to the first top, each reaching down
        /// to its bottom — less a slack.
        /// </summary>
        public FloorClearances(
            SpatialIndex grid, List<double> tops, List<double> bottoms, int firstRamp, int firstTop, double slack)
        {
            for (int cell = 0; cell < grid.CellCount(); cell++)
            {
                List<int> near = grid.InCell(cell);
                List<double> levels = new List<double>();
                List<int> ramps = new List<int>();
                foreach (int surface in near)
                {
                    if (surface >= firstRamp && surface < firstTop)
                    {
                        ramps.Add(surface);
                    }
                    else
                    {
                        levels.Add(tops[surface]);
                    }
                }

                levels.Sort();
                List<int> on = new List<int>();
                List<double> clear = new List<double>();
                foreach (int surface in near)
                {
                    if (surface >= firstRamp)
                    {
                        continue;
                    }

                    double height = tops[surface];
                    double clearance = FromTheOthers(levels, height);
                    foreach (int ramp in ramps)
                    {
                        clearance = SimMath.Min(clearance, SimMath.Max(bottoms[ramp] - height, height - tops[ramp]));
                    }

                    on.Add(surface);
                    clear.Add(clearance - slack);
                }

                Floors.Add(on.ToArray());
                Clearances.Add(clear.ToArray());
            }
        }

        /// <summary>
        /// How far a height — one of the sorted levels, a surface's own — is from the nearest
        /// of the others: none when another stands level with it.
        /// </summary>
        private static double FromTheOthers(List<double> levels, double height)
        {
            // Godot's bsearch: the first of the levels not under the height.
            int at = 0;
            int end = levels.Count;
            while (at < end)
            {
                int middle = (at + end) / 2;
                if (levels[middle] < height)
                {
                    at = middle + 1;
                }
                else
                {
                    end = middle;
                }
            }

            if (at + 1 < levels.Count && levels[at + 1] == height)
            {
                return 0.0;
            }

            double nearest = double.PositiveInfinity;
            if (at > 0)
            {
                nearest = height - levels[at - 1];
            }

            if (at + 1 < levels.Count)
            {
                nearest = SimMath.Min(nearest, levels[at + 1] - height);
            }

            return nearest;
        }
    }
}
