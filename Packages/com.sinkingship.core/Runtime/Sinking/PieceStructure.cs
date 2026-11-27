using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// A piece of a broken hull as the physics sees it (§5b.3, "Pieces"; SH33): her structure
    /// cut to the stretch of her length the piece spans, in the same ship-local metres — so a
    /// piece's space is her ship space, turned and set down by the piece's own pose (D6). A
    /// section across the cut is shortened to its part; a cell across it is cut in two, each
    /// half its own cell under the cell's name; a watertight wall standing on the cut is torn
    /// away with every opening in it; an opening along her keeps its part and the share of its
    /// area that goes with it; a mass item bearing across the cut keeps the share of its mass
    /// that bears on the piece, spread evenly as the girder spreads it (HullGirder) — one wholly
    /// on the piece keeps its own place; her fittings go with the piece they stand on — the
    /// same fittings, but for an emergency power losing the cells it lit off it — and her
    /// weak spots with the piece they lie inside. Every cell the cut opens has a TORN opening to
    /// the sea over its whole face there: the cut face is a huge opening (§5b.1). Her radius of
    /// gyration for a pitch shrinks with her length, est. Pure: (structure, from, to) in, the
    /// piece out, so the bake that breaks her and the schedule that draws the pieces cut her
    /// alike.
    /// The Godot game keeps what it cuts — a cell's corners, an opening's centre and size, a
    /// mass item's centre and stretch, a wall's span — in 32-bit vectors; here they stay the
    /// doubles they were worked out as.
    /// </summary>
    public static class PieceStructure
    {
        /// <summary>A stretch shorter than this, in metres, is none.</summary>
        public const double Sliver = 1e-6;

        /// <summary>
        /// A structure cut to the stretch from one x to another along her: every end that is
        /// not one of hers is torn.
        /// </summary>
        public static ShipStructure Cut(ShipStructure structure, double from, double to)
        {
            Vec2 ends = SpanOf(structure);
            ShipStructure piece = new ShipStructure();
            piece.WaterlineY = structure.WaterlineY;
            piece.KeelY = structure.KeelY;
            foreach (HullSection section in structure.Sections)
            {
                double low = SimMath.Max(section.X - (section.Length * 0.5), from);
                double high = SimMath.Min(section.X + (section.Length * 0.5), to);
                if (high - low <= Sliver)
                {
                    continue;
                }

                HullSection made = new HullSection();
                made.X = (low + high) * 0.5;
                made.Length = high - low;
                made.Outline = section.Outline;
                piece.Sections.Add(made);
            }

            foreach (FloodCell cell in structure.Cells)
            {
                FloodCell? made = Cell(cell, from, to);
                if (made != null)
                {
                    piece.Cells.Add(made);
                }
            }

            foreach (ShipWall wall in structure.Walls)
            {
                ShipWall? made = Wall(wall, piece, from, to);
                if (made != null)
                {
                    piece.Walls.Add(made);
                }
            }

            foreach (ShipOpening opening in structure.Openings)
            {
                ShipOpening? made = Clipped(opening, piece, from, to);
                if (made != null)
                {
                    piece.Openings.Add(made);
                }
            }

            foreach (double at in new[] { from, to })
            {
                if (at > ends.X + Sliver && at < ends.Y - Sliver)
                {
                    piece.Openings.AddRange(Torn(piece, at));
                }
            }

            foreach (MassItem item in structure.Mass)
            {
                MassItem? made = Mass(item, from, to);
                if (made != null)
                {
                    piece.Mass.Add(made);
                }
            }

            piece.RollRadius = structure.RollRadius;
            piece.PitchRadius = structure.PitchRadius * (to - from) / (ends.Y - ends.X);
            piece.AddedMass = structure.AddedMass;
            piece.HeaveDamping = structure.HeaveDamping;
            piece.RollDamping = structure.RollDamping;
            piece.PitchDamping = structure.PitchDamping;
            foreach (ShipFitting fitting in structure.Fittings)
            {
                double along = PlaceOf(fitting, structure);
                if (along < from || along >= to)
                {
                    continue;
                }

                List<string> cells = Present(fitting.EmergencyCells, piece);
                if (cells.Count == fitting.EmergencyCells.Count)
                {
                    piece.Fittings.Add(fitting);
                    continue;
                }

                ShipFitting made = fitting.Copy();
                made.EmergencyCells = cells;
                piece.Fittings.Add(made);
            }

            if (structure.Strength != null)
            {
                List<WeakSpot> spots = new List<WeakSpot>();
                foreach (WeakSpot spot in structure.Strength.Weak)
                {
                    if (spot.X > from + Sliver && spot.X < to - Sliver)
                    {
                        spots.Add(spot);
                    }
                }

                piece.Strength = structure.Strength.Copy();
                piece.Strength.Weak = spots;
            }

            piece.HitZoneX = structure.HitZoneX;
            piece.HitZoneY = structure.HitZoneY;
            piece.SureHit = structure.SureHit;
            return piece;
        }

        /// <summary>
        /// What a hit's damage did to the piece of her from one x to another: its gash's part
        /// there, and the rest of what the hit found as it was.
        /// </summary>
        public static HitDamage Damaged(HitDamage damage, ShipStructure piece, double from, double to)
        {
            HitDamage made = new HitDamage();
            made.FromX = damage.FromX;
            made.ToX = damage.ToX;
            made.Trace = damage.Trace;
            made.Weakened = damage.Weakened;
            made.WeakenedTo = damage.WeakenedTo;
            made.Jammed = damage.Jammed;
            made.LeftOpen = damage.LeftOpen;
            made.WaveHeight = damage.WaveHeight;
            made.SeaDepth = damage.SeaDepth;
            foreach (ShipOpening opening in damage.Openings)
            {
                ShipOpening? kept = Clipped(opening, piece, from, to);
                if (kept != null)
                {
                    made.Openings.Add(kept);
                }
            }

            return made;
        }

        /// <summary>
        /// Where her hull starts and ends along her: the aft end of her first section and the
        /// fore end of her last.
        /// </summary>
        public static Vec2 SpanOf(ShipStructure structure)
        {
            HullSection first = structure.Sections[0];
            HullSection last = structure.Sections[structure.Sections.Count - 1];
            return new Vec2(first.X - (first.Length * 0.5), last.X + (last.Length * 0.5));
        }

        /// <summary>Per cell of a piece, the index in her structure of the cell it is (part of).</summary>
        public static int[] Sources(ShipStructure structure, ShipStructure piece)
        {
            int[] found = new int[piece.Cells.Count];
            for (int index = 0; index < found.Length; index++)
            {
                found[index] = structure.CellNamed(piece.Cells[index].Name);
            }

            return found;
        }

        /// <summary>
        /// An opening as the piece from one x to another has it, or null where it has none of
        /// it: both its places must be on the piece; flat across her length, it must stand
        /// inside the stretch, never on a cut; along her, its part inside the stretch, with
        /// that share of its area.
        /// </summary>
        public static ShipOpening? Clipped(ShipOpening opening, ShipStructure piece, double from, double to)
        {
            foreach (string place in opening.Joins)
            {
                if (place != ShipOpening.Sea && place != ShipOpening.Sky && piece.CellNamed(place) == -1)
                {
                    return null;
                }
            }

            double low = opening.Centre.X - (opening.Size.X * 0.5);
            double high = opening.Centre.X + (opening.Size.X * 0.5);
            if (opening.Size.X == 0.0)
            {
                return low > from + Sliver && low < to - Sliver ? opening : null;
            }

            double keptLow = SimMath.Max(low, from);
            double keptHigh = SimMath.Min(high, to);
            if (keptHigh - keptLow <= Sliver)
            {
                return null;
            }

            if (keptLow == low && keptHigh == high)
            {
                return opening;
            }

            ShipOpening made = opening.Copy();
            made.Centre = made.Centre.WithX((keptLow + keptHigh) * 0.5);
            made.Size = made.Size.WithX(keptHigh - keptLow);
            made.Area = opening.Area * (keptHigh - keptLow) / (high - low);
            return made;
        }

        /// <summary>
        /// A cell cut to the stretch from one x to another, or null where none of it lies
        /// there; itself where all of it does.
        /// </summary>
        private static FloodCell? Cell(FloodCell cell, double from, double to)
        {
            double low = SimMath.Max(cell.Low.X, from);
            double high = SimMath.Min(cell.High.X, to);
            if (high - low <= Sliver)
            {
                return null;
            }

            if (low == cell.Low.X && high == cell.High.X)
            {
                return cell;
            }

            FloodCell made = cell.Copy();
            made.Low = made.Low.WithX(low);
            made.High = made.High.WithX(high);
            List<Vec3> edges = new List<Vec3>();
            for (int at = 0; at < cell.ShippingEdges.Length; at += 2)
            {
                Vec3 a = cell.ShippingEdges[at];
                Vec3 b = cell.ShippingEdges[at + 1];
                Vec3[] kept = Segment(a, b, low, high);
                if (kept.Length != 0)
                {
                    edges.AddRange(kept);
                }
            }

            made.ShippingEdges = edges.ToArray();
            return made;
        }

        /// <summary>
        /// The part of the line from a to b between one x and another along her, as its two
        /// ends; empty where none of it is.
        /// </summary>
        private static Vec3[] Segment(Vec3 a, Vec3 b, double from, double to)
        {
            if (a.X == b.X)
            {
                return a.X >= from && a.X <= to ? new[] { a, b } : Array.Empty<Vec3>();
            }

            double start = SimMath.Clamp(SimMath.Min(a.X, b.X), from, to);
            double end = SimMath.Clamp(SimMath.Max(a.X, b.X), from, to);
            if (end - start <= Sliver)
            {
                return Array.Empty<Vec3>();
            }

            Vec3 first = a.Lerp(b, (start - a.X) / (b.X - a.X));
            Vec3 last = a.Lerp(b, (end - a.X) / (b.X - a.X));
            return new[] { first, last };
        }

        /// <summary>
        /// A wall as a piece, from one x to another, has it: across her, standing inside the
        /// stretch — torn away on a cut; along her, its part there; each parting only the cells
        /// the piece has. Null where none of it stands.
        /// </summary>
        private static ShipWall? Wall(ShipWall wall, ShipStructure piece, double from, double to)
        {
            ShipWall made = wall.Copy();
            made.Cells = Present(wall.Cells, piece);
            if (made.Cells.Count < 2)
            {
                return null;
            }

            if (wall.Axis == ShipWall.WallAxis.Across)
            {
                return wall.At > from + Sliver && wall.At < to - Sliver ? made : null;
            }

            made.Span = new Vec2(SimMath.Max(wall.Span.X, from), SimMath.Min(wall.Span.Y, to));
            return made.Span.Y - made.Span.X > Sliver ? made : null;
        }

        /// <summary>The names that are cells of a piece, in their order.</summary>
        private static List<string> Present(List<string> names, ShipStructure piece)
        {
            List<string> found = new List<string>();
            foreach (string named in names)
            {
                if (piece.CellNamed(named) != -1)
                {
                    found.Add(named);
                }
            }

            return found;
        }

        /// <summary>
        /// A TORN opening to the sea for every cell of a piece the cut at an x opens: over
        /// the cell's whole face there.
        /// </summary>
        private static List<ShipOpening> Torn(ShipStructure piece, double at)
        {
            List<ShipOpening> made = new List<ShipOpening>();
            foreach (FloodCell cell in piece.Cells)
            {
                if (!SimMath.IsEqualApprox(cell.Low.X, at) && !SimMath.IsEqualApprox(cell.High.X, at))
                {
                    continue;
                }

                ShipOpening opening = new ShipOpening();
                opening.Name = "torn_" + cell.Name;
                opening.Kind = ShipOpening.OpeningKind.Torn;
                opening.Joins = new List<string> { cell.Name, ShipOpening.Sea };
                opening.Centre = new Vec3(at, (cell.Low.Y + cell.High.Y) * 0.5, (cell.Low.Z + cell.High.Z) * 0.5);
                opening.Size = new Vec3(0.0, cell.High.Y - cell.Low.Y, cell.High.Z - cell.Low.Z);
                opening.Starts = ShipOpening.OpeningStart.Open;
                made.Add(opening);
            }

            return made;
        }

        /// <summary>
        /// A mass item's part bearing on the stretch from one x to another, or null for none:
        /// itself where it bears on nothing else; across a cut, the share of its mass the
        /// stretch bears, spread evenly along it, about its part's middle.
        /// </summary>
        private static MassItem? Mass(MassItem item, double from, double to)
        {
            double low = item.Along.X;
            double high = item.Along.Y;
            if (low >= from && high <= to)
            {
                return item;
            }

            double keptLow = SimMath.Max(low, from);
            double keptHigh = SimMath.Min(high, to);
            if (keptHigh - keptLow <= Sliver)
            {
                return null;
            }

            MassItem made = item.Copy();
            made.Mass = item.Mass * (keptHigh - keptLow) / (high - low);
            made.Along = new Vec2(keptLow, keptHigh);
            made.Centre = made.Centre.WithX((keptLow + keptHigh) * 0.5);
            return made;
        }

        /// <summary>
        /// Where along her a fitting stands: a lifeboat at its x, a funnel or a generator at
        /// its foot, a pump at the middle of its cell.
        /// </summary>
        private static double PlaceOf(ShipFitting fitting, ShipStructure structure)
        {
            switch (fitting.Kind)
            {
                case ShipFitting.FittingKind.Lifeboat:
                    return fitting.X;
                case ShipFitting.FittingKind.Funnel:
                case ShipFitting.FittingKind.Generator:
                    return fitting.Base.X;
                default:
                    break;
            }

            FloodCell cell = structure.Cells[structure.CellNamed(fitting.Cell)];
            return (cell.Low.X + cell.High.X) * 0.5;
        }
    }
}
