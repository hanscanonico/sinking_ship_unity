using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Maps an iceberg hit onto a ship (§5b.1): the gash, a straight line along her shell
    /// within her hit zone, becomes one thin opening for each cell it crosses within its
    /// bite for least_run or more — to the sea from the cell at her shell, and from a cell
    /// behind that one into it: a gash biting less deep than a side void is wide opens only
    /// the void, a deeper one holes the void's inner wall too — each bigger or smaller than
    /// its share of the gash by a factor from the bands, as real damage is uneven; the
    /// watertight walls next to its ends are weakened; then, from the same stream and in a
    /// fixed order, the watertight doors that will jam open and the openings that were left
    /// open. An explicit hit draws nothing: every share is even and it names its own doors
    /// and openings. Pure in (hit, ship, bands, stream), and only +, −, ×, ÷ run on 64-bit
    /// floats here (D4, R21).
    /// The Godot game keeps a gash's centre and size, and its trace, in 32-bit vectors; here
    /// they stay the doubles they were worked out as.
    /// </summary>
    public static class HitMapper
    {
        /// <summary>A stretch of the gash shorter than this is nothing, in metres.</summary>
        public const double Sliver = 1e-6;

        /// <summary>
        /// What a hit does to a structure, drawing from the sinking stream each crossed
        /// cell's unevenness in her cells' order, then the doors that jam, then the openings
        /// left open, each in her openings' order.
        /// </summary>
        public static HitDamage Map(IcebergHit hit, ShipStructure structure, HitBands bands, SimRng sinkStream)
        {
            HitDamage damage = new HitDamage();
            damage.FromX = SimMath.Max(hit.StartX, structure.HitZoneX.X);
            damage.ToX = SimMath.Min(hit.EndX(), structure.HitZoneX.Y);
            damage.WeakenedTo = bands.WeakenedTo;
            if (damage.ToX - damage.FromX > Sliver)
            {
                double[] ends = Gash(hit, structure, bands, sinkStream, damage);
                Weaken(structure, bands.WeakensWithin, ends, damage);
            }

            Fittings(structure, sinkStream, damage);
            return damage;
        }

        /// <summary>
        /// What an explicit hit does to a structure, weakening walls as the bands say: no
        /// draw — every cell's share of the gash even — and its own jammed doors and openings
        /// left open.
        /// </summary>
        public static HitDamage MapExplicit(IcebergHit hit, ShipStructure structure, HitBands bands)
        {
            HitDamage damage = new HitDamage();
            damage.FromX = SimMath.Max(hit.StartX, structure.HitZoneX.X);
            damage.ToX = SimMath.Min(hit.EndX(), structure.HitZoneX.Y);
            damage.WeakenedTo = bands.WeakenedTo;
            if (damage.ToX - damage.FromX > Sliver)
            {
                double[] ends = Gash(hit, structure, bands, null, damage);
                Weaken(structure, bands.WeakensWithin, ends, damage);
            }

            damage.Jammed = new List<string>(hit.Jammed);
            damage.LeftOpen = new List<string>(hit.LeftOpen);
            return damage;
        }

        /// <summary>
        /// What a match's wounds do to a structure together (the Rust game's ADR 0146): each in
        /// turn as Map maps one hit — its unevenness drawn from the stream, or every share even
        /// without one — its holes named for it (gash_…, then gash1_…, gash2_… by its place),
        /// a fire's wound weakening the wall across her nearest it and holing nothing; the
        /// first wound's span and trace kept, the walls weakened each once; then the fittings,
        /// drawn once, or without a stream the first wound's own doors and openings.
        /// </summary>
        public static HitDamage MapWounds(List<IcebergHit> hits, ShipStructure structure, HitBands bands, SimRng? sinkStream)
        {
            IcebergHit first = hits[0];
            HitDamage damage = new HitDamage();
            damage.FromX = SimMath.Max(first.StartX, structure.HitZoneX.X);
            damage.ToX = SimMath.Min(first.EndX(), structure.HitZoneX.Y);
            damage.WeakenedTo = bands.WeakenedTo;
            for (int index = 0; index < hits.Count; index++)
            {
                IcebergHit hit = hits[index];
                if (!hit.Breach)
                {
                    Fire(structure, hit.StartX, damage);
                    continue;
                }

                HitDamage wound = new HitDamage();
                wound.FromX = SimMath.Max(hit.StartX, structure.HitZoneX.X);
                wound.ToX = SimMath.Min(hit.EndX(), structure.HitZoneX.Y);
                wound.WeakenedTo = bands.WeakenedTo;
                if (wound.ToX - wound.FromX > Sliver)
                {
                    double[] ends = Gash(hit, structure, bands, sinkStream, wound);
                    Weaken(structure, bands.WeakensWithin, ends, wound);
                }

                if (index == 0)
                {
                    damage.Trace = wound.Trace;
                }

                foreach (ShipOpening hole in wound.Openings)
                {
                    if (index > 0)
                    {
                        hole.Name = "gash" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "_"
                            + hole.Name.Substring("gash_".Length);
                    }

                    damage.Openings.Add(hole);
                }

                foreach (string wall in wound.Weakened)
                {
                    if (!damage.Weakened.Contains(wall))
                    {
                        damage.Weakened.Add(wall);
                    }
                }
            }

            if (sinkStream != null)
            {
                Fittings(structure, sinkStream, damage);
            }
            else
            {
                damage.Jammed = new List<string>(first.Jammed);
                damage.LeftOpen = new List<string>(first.LeftOpen);
            }

            return damage;
        }

        /// <summary>
        /// A fire's wound: the watertight wall across her nearest an x weakened, as a gash's end
        /// weakens one — the first of her walls' order where two stand as near.
        /// </summary>
        private static void Fire(ShipStructure structure, double x, HitDamage damage)
        {
            ShipWall? nearest = null;
            foreach (ShipWall wall in structure.Walls)
            {
                if (wall.Axis != ShipWall.WallAxis.Across)
                {
                    continue;
                }

                if (nearest == null || SimMath.Abs(wall.At - x) < SimMath.Abs(nearest.At - x))
                {
                    nearest = wall;
                }
            }

            if (nearest != null && !damage.Weakened.Contains(nearest.Name))
            {
                damage.Weakened.Add(nearest.Name);
            }
        }

        /// <summary>
        /// Walks the gash aft to fore in stretches that each lie in one section and cross no
        /// cell's face, opening every cell a stretch's middle lies in within the bite of her
        /// shell there. Returns the gash's ends on her shell, x, y and z of each, or nothing
        /// where it misses her hull.
        /// </summary>
        private static double[] Gash(
            IcebergHit hit, ShipStructure structure, HitBands bands, SimRng? sinkStream, HitDamage damage)
        {
            List<double> cuts = new List<double> { damage.FromX, damage.ToX };
            foreach (HullSection section in structure.Sections)
            {
                Cut(cuts, section.X - (section.Length * 0.5), damage);
                Cut(cuts, section.X + (section.Length * 0.5), damage);
            }

            List<double> levels = new List<double> { structure.HitZoneY.X, structure.HitZoneY.Y };
            foreach (FloodCell cell in structure.Cells)
            {
                Cut(cuts, cell.Low.X, damage);
                Cut(cuts, cell.High.X, damage);
                levels.Add(cell.Low.Y);
                levels.Add(cell.High.Y);
            }

            if (hit.DepthEnd != hit.DepthStart)
            {
                // Where the gash's line passes each height.
                foreach (double level in levels)
                {
                    double under = structure.WaterlineY - level - hit.DepthStart;
                    Cut(cuts, hit.StartX + (under * hit.Length / (hit.DepthEnd - hit.DepthStart)), damage);
                }
            }

            cuts.Sort();
            int count = structure.Cells.Count;
            double[] runs = new double[count];

            // Per cell, the cell at her shell its hole opens into, or -1 for the sea; and the
            // least and the most x, y and z of the gash in it.
            int[] into = new int[count];
            Array.Fill(into, -1);
            double[][] reach = new double[count][];
            for (int cell = 0; cell < count; cell++)
            {
                reach[cell] = new[]
                {
                    double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity,
                    double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity,
                };
            }

            List<Vec3> trace = new List<Vec3>(damage.Trace);
            double[] ends = Array.Empty<double>();
            for (int index = 0; index < cuts.Count - 1; index++)
            {
                double a = cuts[index];
                double b = cuts[index + 1];
                double middle = (a + b) * 0.5;
                HullSection? section = structure.SectionAt(middle);
                if (b - a <= Sliver || section == null)
                {
                    continue;
                }

                double y = Height(hit, structure, middle);
                double shell = section.ShellAt(y, hit.Side);
                if (double.IsNaN(shell))
                {
                    continue;
                }

                double yA = Height(hit, structure, a);
                double yB = Height(hit, structure, b);
                if (ends.Length == 0)
                {
                    ends = new[] { a, yA, shell, 0.0, 0.0, 0.0 };
                    trace.Add(new Vec3(a, yA, shell));
                }

                trace.Add(new Vec3(middle, y, shell));
                ends[3] = b;
                ends[4] = yB;
                ends[5] = shell;
                double inner = shell - (hit.Side * hit.Bite);
                int outer = -1;
                for (int cellIndex = 0; cellIndex < count; cellIndex++)
                {
                    FloodCell cell = structure.Cells[cellIndex];
                    bool inside = middle > cell.Low.X && middle < cell.High.X;
                    inside = inside && y > cell.Low.Y && y < cell.High.Y;
                    if (!inside || SimMath.Max(shell, inner) < cell.Low.Z || SimMath.Min(shell, inner) > cell.High.Z)
                    {
                        continue;
                    }

                    runs[cellIndex] += b - a;

                    // Where the gash breaks into the cell: her shell, or the cell's side nearest it.
                    double z = SimMath.Clamp(shell, cell.Low.Z, cell.High.Z);
                    if (z == shell)
                    {
                        outer = cellIndex;
                    }
                    else if (into[cellIndex] == -1)
                    {
                        into[cellIndex] = -2;
                    }

                    Extend(reach[cellIndex], a, yA, z);
                    Extend(reach[cellIndex], b, yB, z);
                }

                for (int cellIndex = 0; cellIndex < count; cellIndex++)
                {
                    if (into[cellIndex] == -2)
                    {
                        into[cellIndex] = outer;
                    }
                }
            }

            if (ends.Length != 0)
            {
                trace.Add(new Vec3(ends[3], ends[4], ends[5]));
            }

            damage.Trace = trace.ToArray();
            for (int cellIndex = 0; cellIndex < count; cellIndex++)
            {
                if (runs[cellIndex] >= SimMath.Max(bands.LeastRun, Sliver))
                {
                    double unevenness = 1.0;
                    if (sinkStream != null)
                    {
                        unevenness = sinkStream.RandfRange(bands.Unevenness.X, bands.Unevenness.Y);
                    }

                    double share = hit.Width * runs[cellIndex] * unevenness;
                    ShipOpening hole = Opening(structure.Cells[cellIndex].Name, reach[cellIndex], share, runs[cellIndex]);
                    if (into[cellIndex] >= 0)
                    {
                        hole.Joins[1] = structure.Cells[into[cellIndex]].Name;
                    }

                    damage.Openings.Add(hole);
                }
            }

            return ends;
        }

        /// <summary>
        /// One GASH opening of an area from a cell to the sea, over the stretch of shell its
        /// reach spans: as long as the gash runs in the cell, as tall as its line climbs there
        /// and the slit it is as wide as.
        /// </summary>
        private static ShipOpening Opening(string cellName, double[] reach, double area, double run)
        {
            ShipOpening opening = new ShipOpening();
            opening.Name = "gash_" + cellName;
            opening.Kind = ShipOpening.OpeningKind.Gash;
            opening.Joins = new List<string> { cellName, ShipOpening.Sea };
            opening.Centre = new Vec3(
                (reach[0] + reach[3]) * 0.5, (reach[1] + reach[4]) * 0.5, (reach[2] + reach[5]) * 0.5);
            opening.Size = new Vec3(reach[3] - reach[0], reach[4] - reach[1] + (area / run), 0.0);
            opening.Area = area;
            return opening;
        }

        /// <summary>
        /// Every watertight wall across her within some metres of either of the gash's
        /// ends: its ends lie along her, so a wall along her — a hold's side — runs
        /// beside the gash, never past an end of it.
        /// </summary>
        private static void Weaken(ShipStructure structure, double within, double[] ends, HitDamage damage)
        {
            if (ends.Length == 0)
            {
                return;
            }

            foreach (ShipWall wall in structure.Walls)
            {
                if (wall.Axis != ShipWall.WallAxis.Across)
                {
                    continue;
                }

                for (int end = 0; end < 2; end++)
                {
                    double x = ends[end * 3];
                    double y = ends[(end * 3) + 1];
                    double z = ends[(end * 3) + 2];
                    if (DistanceSquared(wall, x, y, z) <= within * within)
                    {
                        damage.Weakened.Add(wall.Name);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// The doors the ship shuts at the hit that will jam open, then the openings that start
        /// shut and were left open: one draw for each with a chance of it, in her openings'
        /// order.
        /// </summary>
        private static void Fittings(ShipStructure structure, SimRng sinkStream, HitDamage damage)
        {
            foreach (ShipOpening opening in structure.Openings)
            {
                if (opening.ShutsAtHit && opening.FlipChance > 0.0)
                {
                    if (sinkStream.Randf() < opening.FlipChance)
                    {
                        damage.Jammed.Add(opening.Name);
                    }
                }
            }

            foreach (ShipOpening opening in structure.Openings)
            {
                bool shut = opening.Starts == ShipOpening.OpeningStart.Shut;
                if (!opening.ShutsAtHit && shut && opening.FlipChance > 0.0)
                {
                    if (sinkStream.Randf() < opening.FlipChance)
                    {
                        damage.LeftOpen.Add(opening.Name);
                    }
                }
            }
        }

        /// <summary>The gash's height at an x: its line, kept within her hit zone.</summary>
        private static double Height(IcebergHit hit, ShipStructure structure, double x)
        {
            double y = structure.WaterlineY - hit.DepthAt(x);
            return SimMath.Clamp(y, structure.HitZoneY.X, structure.HitZoneY.Y);
        }

        /// <summary>Cuts the gash at an x where that falls inside it.</summary>
        private static void Cut(List<double> cuts, double x, HitDamage damage)
        {
            if (x > damage.FromX && x < damage.ToX)
            {
                cuts.Add(x);
            }
        }

        private static void Extend(double[] reach, double x, double y, double z)
        {
            reach[0] = SimMath.Min(reach[0], x);
            reach[1] = SimMath.Min(reach[1], y);
            reach[2] = SimMath.Min(reach[2], z);
            reach[3] = SimMath.Max(reach[3], x);
            reach[4] = SimMath.Max(reach[4], y);
            reach[5] = SimMath.Max(reach[5], z);
        }

        /// <summary>How far a ship point stands from a wall across her, squared.</summary>
        private static double DistanceSquared(ShipWall wall, double x, double y, double z)
        {
            double offAcross = SimMath.Max(SimMath.Max(wall.Span.X - z, z - wall.Span.Y), 0.0);
            double offUp = SimMath.Max(SimMath.Max(wall.Bottom - y, y - wall.Top), 0.0);
            return ((x - wall.At) * (x - wall.At)) + (offAcross * offAcross) + (offUp * offUp);
        }
    }
}
