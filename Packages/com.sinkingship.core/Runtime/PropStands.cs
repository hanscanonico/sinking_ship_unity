using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// Where her solid props stand as Surfaces was last told (SH10, #273): each an upright
    /// circle — its underside's point, its radius, its height and whether its top is a lid —
    /// on a grid of Cell squares over her bounds, so a question about a point looks only at
    /// the props in the cells within its reach. A saloon laid with tables and chairs costs a
    /// body's step, a bot's probe or a crate's contact no more than a hold of cargo. It holds
    /// nothing it is not told: every prop gone until told where it stands. (In the Godot game
    /// the grid is the extension's where that is loaded, to the same answers; here there is
    /// the one.)
    /// </summary>
    public sealed class PropStands
    {
        /// <summary>How wide a cell of the grid is, in metres: a laid table and its chairs to a few cells.</summary>
        public const double Cell = 2.0;

        /// <summary>
        /// How much wider than its reach Near() looks, in metres: past any rounding of a point's
        /// distance, single precision or double, at her size.
        /// </summary>
        public const double Slack = 0.001;

        /// <summary>
        /// Per prop of the layout: its radius and height; 1 for a solid one, and 1 for a solid
        /// one whose top is a lid (PropKind.Lid); where its underside stands as last told; and 1
        /// while it stands nowhere — lost, held, hung, never solid or never told.
        /// </summary>
        public readonly double[] Radii;
        public readonly double[] Heights;
        public readonly byte[] Solid;
        public readonly byte[] Lids;
        public readonly Vec3[] Feet;
        public readonly byte[] Gone;

        /// <summary>
        /// The widest prop's radius: how far a prop reaches out of the cell its middle is in;
        /// how many props stand; and per prop, StandAll()'s mark of those it stands.
        /// </summary>
        private readonly double _widest;
        private int _standingCount;
        private readonly byte[] _marked;

        /// <summary>
        /// The grid: where its first cell's corner stands and how many cells it is across x and
        /// z; per cell, the props whose middles stand in it, in index order, and how many stand
        /// in it or the cells round it — none, and a question within a cell of it is answered at
        /// once; per prop, its cell, or -1 while it is gone.
        /// </summary>
        private readonly Vec2 _origin;
        private readonly int _columns;
        private readonly int _rows;
        private readonly List<int>[] _cells;
        private readonly int[] _round;
        private readonly int[] _cellOf;

        /// <summary>
        /// The props of a layout, every one gone, on a grid over bounds — a point off it counts
        /// as in its nearest edge cell.
        /// </summary>
        public PropStands(ShipLayout layout, Rect2 bounds)
        {
            int count = layout.Props.Count;
            Radii = new double[count];
            Heights = new double[count];
            Solid = new byte[count];
            Lids = new byte[count];
            for (int index = 0; index < count; index++)
            {
                ShipProp prop = layout.Props[index];
                PropKind kind = prop.PropKind()!;
                Radii[index] = prop.Radius;
                Heights[index] = prop.Height;
                Solid[index] = (byte)(kind.Solid ? 1 : 0);
                Lids[index] = (byte)(kind.Solid && kind.Lid ? 1 : 0);
                _widest = SimMath.Max(_widest, prop.Radius);
            }

            Feet = new Vec3[count];
            Gone = new byte[count];
            _marked = new byte[count];
            _cellOf = new int[count];
            for (int index = 0; index < count; index++)
            {
                Gone[index] = 1;
                _cellOf[index] = -1;
            }

            _origin = bounds.Position;
            _columns = SimMath.Max(1, SimMath.CeilToInt(bounds.Size.X / Cell));
            _rows = SimMath.Max(1, SimMath.CeilToInt(bounds.Size.Y / Cell));
            _cells = new List<int>[_columns * _rows];
            for (int cell = 0; cell < _cells.Length; cell++)
            {
                _cells[cell] = new List<int>();
            }

            _round = new int[_cells.Length];
        }

        public int Count()
        {
            return Radii.Length;
        }

        /// <summary>
        /// Stands each solid prop of those given loose where it has it, and none of the others —
        /// told of every prop at once, as a tick or a bot's reading starts: one where it stood
        /// costs no more than the looking, and none is taken off unless one standing is missing.
        /// </summary>
        public void StandAll(List<PropState> props)
        {
            System.Array.Clear(_marked, 0, _marked.Length);
            int stood = _standingCount;
            int still = 0;
            foreach (PropState crate in props)
            {
                int prop = crate.Prop;
                PropState.PropBody body = crate.Body;

                // PropState.IsLoose(), written out: every tick asks it of every prop.
                if (Solid[prop] == 0 || body == PropState.PropBody.Lost || body >= PropState.PropBody.Hung)
                {
                    continue;
                }

                _marked[prop] = 1;
                if (Gone[prop] == 0)
                {
                    still += 1;
                    if (Feet[prop] == crate.Pos)
                    {
                        continue;
                    }
                }

                Put(prop, crate.Pos);
            }

            if (still == stood)
            {
                return;
            }

            for (int prop = 0; prop < Radii.Length; prop++)
            {
                if (_marked[prop] == 0)
                {
                    Take(prop);
                }
            }
        }

        /// <summary>
        /// Stands a crate where it has it, if it is loose and solid, else nowhere — told of one
        /// crate as it moves, the others as they were.
        /// </summary>
        public void Stand(PropState crate)
        {
            if (crate.IsLoose() && Solid[crate.Prop] == 1)
            {
                Put(crate.Prop, crate.Pos);
            }
            else
            {
                Take(crate.Prop);
            }
        }

        /// <summary>A prop standing at a point, whatever its kind, in the cell its middle is in.</summary>
        public void Put(int prop, Vec3 at)
        {
            Feet[prop] = at;
            if (Gone[prop] == 1)
            {
                Gone[prop] = 0;
                _standingCount += 1;
            }

            int cell = CellAt(at.X, at.Z);
            if (cell == _cellOf[prop])
            {
                return;
            }

            if (_cellOf[prop] != -1)
            {
                _cells[_cellOf[prop]].Remove(prop);
                CountRound(_cellOf[prop], -1);
            }

            List<int> into = _cells[cell];
            int place = into.BinarySearch(prop);
            into.Insert(place < 0 ? ~place : place, prop);
            CountRound(cell, 1);
            _cellOf[prop] = cell;
        }

        /// <summary>Stands a prop nowhere.</summary>
        public void Take(int prop)
        {
            if (Gone[prop] == 1)
            {
                return;
            }

            Gone[prop] = 1;
            _standingCount -= 1;
            _cells[_cellOf[prop]].Remove(prop);
            CountRound(_cellOf[prop], -1);
            _cellOf[prop] = -1;
        }

        /// <summary>Every prop standing nowhere.</summary>
        public void Clear()
        {
            for (int prop = 0; prop < Radii.Length; prop++)
            {
                Take(prop);
            }
        }

        /// <summary>
        /// Every prop standing whose circle may come within a reach of the ship-plane point x,
        /// z — a box about it Slack wider, so some may not, and none a question's own rounding
        /// would find is left out — in index order; never the one excepted.
        /// </summary>
        public List<int> Near(double x, double z, double reach, int exceptProp = -1)
        {
            List<int> found = new List<int>();
            NearInto(found, x, z, reach, exceptProp);
            return found;
        }

        /// <summary>
        /// Near, into a list of the asker's, emptied first: what a question asked at every step
        /// a bot probes reads with nothing made.
        /// </summary>
        public void NearInto(List<int> found, double x, double z, double reach, int exceptProp = -1)
        {
            found.Clear();
            double @out = reach + _widest + Slack;
            if (@out <= Cell - Slack)
            {
                // CellAt(), written out: every question about a point is asked here first.
                int column = Held((x - _origin.X) / Cell, _columns - 1);
                int row = Held((z - _origin.Y) / Cell, _rows - 1);
                if (_round[(row * _columns) + column] == 0)
                {
                    return;
                }
            }

            Vec2i from = CellXz(x - @out, z - @out);
            Vec2i to = CellXz(x + @out, z + @out);
            int cells = 0;
            for (int row = from.Y; row <= to.Y; row++)
            {
                for (int column = from.X; column <= to.X; column++)
                {
                    List<int> props = _cells[(row * _columns) + column];
                    if (props.Count == 0)
                    {
                        continue;
                    }

                    cells += 1;
                    foreach (int prop in props)
                    {
                        Vec3 at = Feet[prop];
                        double within = Radii[prop] + reach + Slack;
                        if (prop != exceptProp && SimMath.Abs(at.X - x) <= within && SimMath.Abs(at.Z - z) <= within)
                        {
                            found.Add(prop);
                        }
                    }
                }
            }

            // Each cell is in index order; cells after cells are not.
            if (cells > 1)
            {
                found.Sort();
            }
        }

        /// <summary>Whether the ship-plane point x, z is within a prop's circle.</summary>
        public bool Covers(int prop, double x, double z)
        {
            Vec3 at = Feet[prop];
            // Held as Godot's Vector2 holds it: a point a hair past the edge in doubles is on it.
            return new Vec2(x - at.X, z - at.Z).Held().Length() <= Radii[prop];
        }

        /// <summary>How high a prop's top stands.</summary>
        public double Top(int prop)
        {
            return Feet[prop].Y + Heights[prop];
        }

        /// <summary>Counts a prop in or out — by 1 or -1 — of a cell and the cells round it.</summary>
        private void CountRound(int cell, int by)
        {
            int column = cell % _columns;
            int row = cell / _columns;
            for (int nearRow = SimMath.Max(row - 1, 0); nearRow < SimMath.Min(row + 2, _rows); nearRow++)
            {
                for (int nearColumn = SimMath.Max(column - 1, 0); nearColumn < SimMath.Min(column + 2, _columns); nearColumn++)
                {
                    _round[(nearRow * _columns) + nearColumn] += by;
                }
            }
        }

        private int CellAt(double x, double z)
        {
            Vec2i at = CellXz(x, z);
            return (at.Y * _columns) + at.X;
        }

        /// <summary>
        /// The column and row of the cell the ship-plane point x, z is in, or the nearest edge
        /// cell's.
        /// </summary>
        private Vec2i CellXz(double x, double z)
        {
            return new Vec2i(Held((x - _origin.X) / Cell, _columns - 1), Held((z - _origin.Y) / Cell, _rows - 1));
        }

        /// <summary>
        /// A number's whole part held from 0 to a most: Godot's clampi(floori()), held before
        /// it is made a whole number so that one too great for 32 bits is the most all the same.
        /// </summary>
        private static int Held(double value, int most)
        {
            if (!(value > 0.0))
            {
                return 0;
            }

            return value >= most ? most : SimMath.FloorToInt(value);
        }
    }
}
