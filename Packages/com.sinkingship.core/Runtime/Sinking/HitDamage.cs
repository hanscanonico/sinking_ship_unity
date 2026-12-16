using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// What a match's iceberg hit does to her before any water moves (HitMapper, §5b.1):
    /// the gash's openings to the sea, the line it runs along her shell, the watertight
    /// walls it weakens, and which watertight doors will jam open and which openings that
    /// start shut were left open. Match data, like the hit: never in a snapshot (D5).
    /// Ship-local metres (D6).
    /// </summary>
    public sealed class HitDamage
    {
        /// <summary>
        /// The gash's span along her within her hit zone; ToX at or under FromX when it
        /// misses the zone.
        /// </summary>
        public double FromX;
        public double ToX;

        /// <summary>One GASH opening per cell the gash crosses within its bite, in her cells' order.</summary>
        public List<ShipOpening> Openings = new List<ShipOpening>();

        /// <summary>Where the gash runs on her shell, aft to fore: where it is seen from outside.</summary>
        public Vec3[] Trace = Array.Empty<Vec3>();

        /// <summary>
        /// The watertight walls next to its ends, in her walls' order, and the share of their
        /// strength they keep.
        /// </summary>
        public List<string> Weakened = new List<string>();
        public double WeakenedTo = 1.0;

        /// <summary>
        /// The watertight doors that will jam open as the ship shuts them, and the openings
        /// that start shut but were left open — a porthole — each in her openings' order.
        /// </summary>
        public List<string> Jammed = new List<string>();
        public List<string> LeftOpen = new List<string>();

        /// <summary>
        /// The sea she is struck in: its waves' height, in metres, drawn once a match from the
        /// scenario's band (SinkScenario.wave_height) — 0 for a still sea. What her open wells
        /// ship (ShippedWater).
        /// </summary>
        public double WaveHeight = 0.0;

        /// <summary>
        /// How deep the sea is under her, in metres (SinkScenario.sea_depth): where the bottom
        /// she can come to rest on lies (Seabed, SH32).
        /// </summary>
        public double SeaDepth = double.PositiveInfinity;

        /// <summary>
        /// The watertight compartments holed (the Rust game's ADR 0146): the spans between her
        /// walls across that hold a hole's centre, each counted once.
        /// </summary>
        public int Compartments(List<ShipWall> walls)
        {
            List<int> holed = new List<int>();
            foreach (ShipOpening opening in Openings)
            {
                int aft = 0;
                foreach (ShipWall wall in walls)
                {
                    if (wall.Axis == ShipWall.WallAxis.Across && wall.At < opening.Centre.X)
                    {
                        aft += 1;
                    }
                }

                if (!holed.Contains(aft))
                {
                    holed.Add(aft);
                }
            }

            return holed.Count;
        }

        /// <summary>The area the gash lets the sea in through, all its openings together, in m².</summary>
        public double Area()
        {
            double total = 0.0;
            foreach (ShipOpening opening in Openings)
            {
                total += opening.Area;
            }

            return total;
        }
    }
}
