using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Which of a ship's cells a ship point lies in (§5b.1, D6): inside the cell's box —
    /// from its low corner up to, not including, its high one, so a deck's top belongs to
    /// the space over it — and inside her hull there, where the box pokes outside its
    /// curve. The helper behind ShipPose's water and so behind Surfaces.wet (D13): a point
    /// in no cell is outside her, in the sea's water. Ship-local metres — or, framed along
    /// another of her axes as up (Faces), that face's: each box turned with the frame, so
    /// its floor and ceiling are along that up.
    /// </summary>
    public sealed class CellMap
    {
        public const int None = -1;

        /// <summary>Water this shallow over a cell's floor, in metres, is none: the cell is dry.</summary>
        public const double Dry = 0.01;

        /// <summary>
        /// How long a slot along her is, in metres: a point is tried only against the cells
        /// whose boxes reach into its slot, in her cells' order, past a box round them all.
        /// </summary>
        public const double Slot = 1.0;

        private readonly List<Vec3> _low = new List<Vec3>();
        private readonly List<Vec3> _high = new List<Vec3>();
        private readonly Aabb _bounds;
        private readonly List<int[]> _slots = new List<int[]>();

        /// <summary>
        /// Each slot's cells again by the band of Slot up her the point stands in: those of the
        /// slot whose boxes reach into the band, a hair over, in the same order — what CellAt
        /// tries, so a point is tried against the cells of its deck, not of every deck.
        /// </summary>
        private readonly List<int[][]> _bands = new List<int[][]>();

        /// <summary>How far past a band a box is counted into it: more than a subtraction rounds by.</summary>
        private const double BandSlack = 0.01;

        /// <summary>
        /// Per cell, 1 where its box pokes outside her hull, so a point in it is checked
        /// against her shell — but for one no further out to port or starboard than her shell
        /// stands anywhere along the box, which is inside it for sure.
        /// </summary>
        private readonly List<byte> _poking = new List<byte>();
        private readonly List<double> _insidePort = new List<double>();
        private readonly List<double> _insideStarboard = new List<double>();
        private readonly ShipStructure _structure;

        /// <summary>From the frame's points to ship-local ones, and whether it is any other than hers.</summary>
        private readonly Basis _toShip;
        private readonly bool _framed;

        /// <summary>
        /// Her sections as they stood when these were made (ShipStructure.SectionsAsTheyStand),
        /// for cells read while nothing changes her structure; null to find them as
        /// ShipStructure.SectionAt() does, held to her sections at every call.
        /// </summary>
        private readonly Func<double, HullSection?>? _sections;

        /// <summary>The structure whose cells these are.</summary>
        public ShipStructure Structure => _structure;

        /// <summary>A structure's cells, read in her own frame.</summary>
        public CellMap(ShipStructure structure)
            : this(structure, Basis.Identity)
        {
        }

        /// <summary>
        /// A structure's cells, read in her own frame, her sections found as they stand now when
        /// standing (ShipStructure.SectionsAsTheyStand): the same answers for as long as nothing
        /// changes her sections, without walking every one of them each time a point is in a
        /// cell that pokes out of her hull — most of what finding a point's cell cost her
        /// drawing, which asks it of millions of points (#312).
        /// </summary>
        public CellMap(ShipStructure structure, bool standing)
            : this(structure, Basis.Identity)
        {
            if (standing)
            {
                _sections = structure.SectionsAsTheyStand();
            }
        }

        /// <summary>A structure's cells, read in the frame a basis takes to ship space.</summary>
        public CellMap(ShipStructure structure, Basis toShip)
        {
            _structure = structure;
            _toShip = toShip;
            _framed = toShip != Basis.Identity;
            Basis toFrame = toShip.Transposed();
            foreach (FloodCell cell in structure.Cells)
            {
                Vec3 a = toFrame * cell.Low;
                Vec3 b = toFrame * cell.High;
                Vec3 low = a.Min(b);
                Vec3 high = a.Max(b);
                _low.Add(low);
                _high.Add(high);
                _poking.Add(cell.Shape < 1.0 ? (byte)1 : (byte)0);
                Aabb box = new Aabb(low, high - low);
                _bounds = _low.Count == 1 ? box : _bounds.Merge(box);
                _insidePort.Add(SurelyInside(cell, -1));
                _insideStarboard.Add(SurelyInside(cell, 1));
            }

            int slots = SimMath.CeilToInt(_bounds.Size.X / Slot);
            for (int slot = 0; slot < slots; slot++)
            {
                double from = _bounds.Position.X + (slot * Slot);
                List<int> reaching = new List<int>();
                for (int index = 0; index < _low.Count; index++)
                {
                    if (_low[index].X < from + Slot && _high[index].X > from)
                    {
                        reaching.Add(index);
                    }
                }

                _slots.Add(reaching.ToArray());
                int bands = SimMath.Max(SimMath.CeilToInt(_bounds.Size.Y / Slot), 1);
                int[][] banded = new int[bands][];
                for (int band = 0; band < bands; band++)
                {
                    double bottom = _bounds.Position.Y + (band * Slot);
                    List<int> into = new List<int>();
                    foreach (int index in reaching)
                    {
                        if (_low[index].Y < bottom + Slot + BandSlack && _high[index].Y > bottom - BandSlack)
                        {
                            into.Add(index);
                        }
                    }

                    banded[band] = into.ToArray();
                }

                _bands.Add(banded);
            }
        }

        /// <summary>How many cells there are.</summary>
        public int Count()
        {
            return _low.Count;
        }

        /// <summary>The index of the cell a ship point lies in, or None outside every one.</summary>
        public int CellAt(Vec3 shipPoint)
        {
            Vec3 from = _bounds.Position;
            Vec3 to = _bounds.End;
            if (shipPoint.X < from.X || shipPoint.X >= to.X || shipPoint.Y < from.Y)
            {
                return None;
            }

            if (shipPoint.Y >= to.Y || shipPoint.Z < from.Z || shipPoint.Z >= to.Z)
            {
                return None;
            }

            int slot = SimMath.Min(SimMath.FloorToInt((shipPoint.X - from.X) / Slot), _slots.Count - 1);
            int[][] banded = _bands[slot];
            int band = SimMath.Min(SimMath.FloorToInt((shipPoint.Y - from.Y) / Slot), banded.Length - 1);
            foreach (int index in banded[band])
            {
                Vec3 low = _low[index];
                Vec3 high = _high[index];
                if (shipPoint.X < low.X || shipPoint.X >= high.X)
                {
                    continue;
                }

                if (shipPoint.Y < low.Y || shipPoint.Y >= high.Y)
                {
                    continue;
                }

                if (shipPoint.Z < low.Z || shipPoint.Z >= high.Z)
                {
                    continue;
                }

                if (_poking[index] == 1)
                {
                    Vec3 ship = _framed ? _toShip * shipPoint : shipPoint;
                    double inside = ship.Z >= 0.0 ? _insideStarboard[index] : _insidePort[index];
                    if (SimMath.Abs(ship.Z) > inside && !InHull(ship))
                    {
                        continue;
                    }
                }

                return index;
            }

            return None;
        }

        /// <summary>
        /// The cells ShipPose.above_water looks down through from a ship point, in
        /// order: the one it lies in, the one under that one's floor, and so on down to the sea
        /// outside her. Geometry alone, whatever water they hold: a point that never moves in
        /// her has them found once (ShipPose.above_water_through). Each is the one CellAt
        /// finds there: only the height changes on the way down, so the cells whose boxes the
        /// point's column runs through are picked out once, in CellAt's order, and — in her own
        /// frame, where the column's x is the ship's — its hull section looked up once.
        /// </summary>
        public List<int> CellsUnder(Vec3 shipPoint)
        {
            List<int> chain = new List<int>();
            Vec3 from = _bounds.Position;
            Vec3 to = _bounds.End;
            if (shipPoint.X < from.X || shipPoint.X >= to.X)
            {
                return chain;
            }

            if (shipPoint.Z < from.Z || shipPoint.Z >= to.Z)
            {
                return chain;
            }

            List<int> column = new List<int>();
            int slot = SimMath.Min(SimMath.FloorToInt((shipPoint.X - from.X) / Slot), _slots.Count - 1);
            foreach (int index in _slots[slot])
            {
                Vec3 low = _low[index];
                Vec3 high = _high[index];
                if (shipPoint.X < low.X || shipPoint.X >= high.X)
                {
                    continue;
                }

                if (shipPoint.Z < low.Z || shipPoint.Z >= high.Z)
                {
                    continue;
                }

                column.Add(index);
            }

            HullSection? section = null;
            bool sought = false;
            Vec3 under = shipPoint;
            int cell = 0;
            while (cell != None)
            {
                cell = None;
                foreach (int index in column)
                {
                    if (under.Y < _low[index].Y || under.Y >= _high[index].Y)
                    {
                        continue;
                    }

                    if (_poking[index] == 1)
                    {
                        Vec3 ship = _framed ? _toShip * under : under;
                        double inside = ship.Z >= 0.0 ? _insideStarboard[index] : _insidePort[index];
                        if (SimMath.Abs(ship.Z) > inside)
                        {
                            if (_framed)
                            {
                                if (!InHull(ship))
                                {
                                    continue;
                                }
                            }
                            else
                            {
                                if (!sought)
                                {
                                    section = _sections != null ? _sections(ship.X) : _structure.SectionAt(ship.X);
                                    sought = true;
                                }

                                if (!InSection(section, ship))
                                {
                                    continue;
                                }
                            }
                        }
                    }

                    cell = index;
                    break;
                }

                if (cell != None)
                {
                    chain.Add(cell);
                    under = under.WithY(FloorOf(cell));
                    under = under.WithY(under.Y - Dry);
                }
            }

            return chain;
        }

        /// <summary>The height of a cell's floor, and of its ceiling.</summary>
        public double FloorOf(int cell)
        {
            return _low[cell].Y;
        }

        public double CeilingOf(int cell)
        {
            return _high[cell].Y;
        }

        /// <summary>These cells framed with a basis taking the frame's points to ship space.</summary>
        public CellMap Framed(Basis toShip)
        {
            return new CellMap(_structure, toShip);
        }

        /// <summary>A cell's box.</summary>
        public Aabb BoxOf(int cell)
        {
            return new Aabb(_low[cell], _high[cell] - _low[cell]);
        }

        /// <summary>
        /// How far to a side (-1 port, 1 starboard) of her middle line a point of
        /// a cell's box is inside her shell wherever along and up the box it stands: the
        /// least breadth of every section reaching into the box, at the box's foot and top and
        /// at each corner of its outline between; nothing, where the box leaves the outline.
        /// </summary>
        private double SurelyInside(FloodCell cell, int side)
        {
            if (cell.Shape >= 1.0)
            {
                return double.PositiveInfinity;
            }

            double least = double.PositiveInfinity;
            List<Vec2> spans = new List<Vec2>();
            foreach (HullSection section in _structure.Sections)
            {
                double half = section.Length * 0.5;
                if (section.X + half <= cell.Low.X || section.X - half >= cell.High.X)
                {
                    continue;
                }

                spans.Add(new Vec2(section.X - half, section.X + half));
                List<double> heights = new List<double> { cell.Low.Y, cell.High.Y };
                foreach (Vec2 corner in section.Outline)
                {
                    if (corner.Y > cell.Low.Y && corner.Y < cell.High.Y)
                    {
                        heights.Add(corner.Y);
                    }
                }

                foreach (double height in heights)
                {
                    double shell = section.ShellAt(height, side);
                    if (double.IsNaN(shell))
                    {
                        return double.NegativeInfinity;
                    }

                    least = SimMath.Min(least, shell * side);
                }
            }

            // Somewhere along the box no section stands: outside her there.
            spans.Sort(CompareSpans);
            double reached = cell.Low.X;
            foreach (Vec2 span in spans)
            {
                if (span.X > reached)
                {
                    return double.NegativeInfinity;
                }

                reached = SimMath.Max(reached, span.Y);
            }

            return reached >= cell.High.X ? least : double.NegativeInfinity;
        }

        /// <summary>Godot's order of two Vector2s: by x, then by y — a total order, so any sort agrees.</summary>
        private static int CompareSpans(Vec2 a, Vec2 b)
        {
            int byX = a.X.CompareTo(b.X);
            return byX != 0 ? byX : a.Y.CompareTo(b.Y);
        }

        /// <summary>Whether a ship point stands inside her shell's outline at its x and height.</summary>
        private bool InHull(Vec3 shipPoint)
        {
            return InSection(_sections != null ? _sections(shipPoint.X) : _structure.SectionAt(shipPoint.X), shipPoint);
        }

        /// <summary>
        /// Whether a ship point stands inside a section's outline at its height:
        /// InHull, its section found.
        /// </summary>
        private bool InSection(HullSection? section, Vec3 shipPoint)
        {
            if (section == null)
            {
                return false;
            }

            int side = shipPoint.Z >= 0.0 ? 1 : -1;
            double shell = section.ShellAt(shipPoint.Y, side);
            return !double.IsNaN(shell) && shipPoint.Z * side <= shell * side;
        }
    }
}
