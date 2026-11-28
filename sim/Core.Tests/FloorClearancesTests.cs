using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_floor_clearances.gd, test for test.
    /// FloorClearances finds each platform's clearance from the rest of its cell — the
    /// nearest height of the other surfaces there, a ramp anywhere between its ends — as
    /// trying every other surface of the cell finds it, to the last bit: on cells crowded
    /// with platforms and blockers at shared heights, ramps between them, as a ship on her
    /// side has.
    /// </summary>
    public class FloorClearancesTests
    {
        private const double Slack = 0.000001;

        /// <summary>
        /// The clearances found the long way: every platform against every other surface of
        /// its cell.
        /// </summary>
        private static List<double[]> AllAgainstAll(
            SpatialIndex grid, List<double> tops, List<double> bottoms, int firstRamp, int firstTop)
        {
            List<double[]> found = new List<double[]>();
            for (int cell = 0; cell < grid.CellCount(); cell++)
            {
                List<int> near = grid.InCell(cell);
                List<double> clearances = new List<double>();
                foreach (int surface in near)
                {
                    if (surface >= firstRamp)
                    {
                        continue;
                    }

                    double height = tops[surface];
                    double clearance = double.PositiveInfinity;
                    foreach (int other in near)
                    {
                        if (other == surface)
                        {
                            continue;
                        }

                        bool ramp = other >= firstRamp && other < firstTop;
                        double low = ramp ? bottoms[other] : tops[other];
                        clearance = SimMath.Min(clearance, SimMath.Max(low - height, height - tops[other]));
                    }

                    clearances.Add(clearance - Slack);
                }

                found.Add(clearances.ToArray());
            }

            return found;
        }

        [Test]
        public void EachPlatformClearsTheRestAsTryingThemAll()
        {
            SimRng rng = new SimRng();
            rng.Seed = 2026;
            int platforms = 300;
            int ramps = 40;
            int blockers = 260;
            List<double> tops = new List<double>();
            List<double> bottoms = new List<double>();
            List<Rect2> areas = new List<Rect2>();
            for (int surface = 0; surface < platforms + ramps + blockers; surface++)
            {
                // Heights on a coarse grid of a few values, so many surfaces share one, and a few
                // off it.
                double coarse = rng.RandiRange(0, 12) * 0.5;
                double top = coarse + (rng.Randf() < 0.8 ? 0.0 : rng.Randf());
                double bottom = top - rng.RandfRange(0.2, 3.0);
                tops.Add(top);
                bottoms.Add(bottom);
                double atX = rng.RandfRange(0.0, 30.0);
                double atY = rng.RandfRange(0.0, 12.0);
                double sizeX = rng.RandfRange(0.5, 9.0);
                double sizeY = rng.RandfRange(0.5, 4.0);
                areas.Add(new Rect2(new Vec2(atX, atY), new Vec2(sizeX, sizeY)));
            }

            SpatialIndex grid = new SpatialIndex(new Rect2(0.0, 0.0, 40.0, 16.0), 2.0);
            for (int surface = 0; surface < tops.Count; surface++)
            {
                grid.Insert(surface, areas[surface], bottoms[surface], tops[surface]);
            }

            int firstRamp = platforms;
            int firstTop = platforms + ramps;
            FloorClearances index = new FloorClearances(grid, tops, bottoms, firstRamp, firstTop, Slack);
            List<double[]> expected = AllAgainstAll(grid, tops, bottoms, firstRamp, firstTop);
            int crowded = 0;
            for (int cell = 0; cell < grid.CellCount(); cell++)
            {
                Assert.That(index.Clearances[cell], Is.EqualTo(expected[cell]), "cell " + cell + "'s clearances");
                List<int> on = new List<int>();
                foreach (int surface in grid.InCell(cell))
                {
                    if (surface < firstRamp)
                    {
                        on.Add(surface);
                    }
                }

                Assert.That(index.Floors[cell], Is.EqualTo(on.ToArray()), "cell " + cell + "'s platforms, in its order");
                crowded += grid.InCell(cell).Count > 50 ? 1 : 0;
            }

            Assert.That(crowded, Is.GreaterThan(10), "a good many crowded cells");
        }

        [Test]
        public void APlatformAloneHasItsCellClear()
        {
            SpatialIndex grid = new SpatialIndex(new Rect2(0.0, 0.0, 4.0, 4.0), 2.0);
            grid.Insert(0, new Rect2(0.5, 0.5, 1.0, 1.0), 0.0, 1.0);
            FloorClearances index = new FloorClearances(
                grid, new List<double> { 1.0 }, new List<double> { 0.0 }, 1, 1, Slack);
            Assert.That(index.Clearances[0], Is.EqualTo(new[] { double.PositiveInfinity }), "nothing else over its cell");
        }
    }
}
