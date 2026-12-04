using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// A uniform grid in ship space (D6, SH18): a rectangle of the ship plane (x, z) cut
    /// into square cells of a side the data gives (IndexRules), each listing, in the order
    /// they went in, the items whose areas reach into it; and each cell cut again into bands
    /// of a height the data gives, each listing those of them whose heights reach into it. A
    /// point off the grid is in the nearest cell on its edge, and a height above or below
    /// every band in the nearest band, so nothing is ever off it. Items go in in ascending
    /// number, and Near() answers in ascending number, each once: the order a scan of every
    /// item meets them in (D4), so a caller asking it in place of the whole list meets the
    /// same candidates in the same order and decides as it did. A side of infinity is one
    /// cell, a band of infinity one band, and Near() that scan; and a query reaching more
    /// cells than the data's scan_over is handed every item — that scan itself, cheaper than
    /// gathering them.
    /// </summary>
    public sealed class SpatialIndex
    {
        /// <summary>
        /// The most blocks Near() keeps once gathered: a body's reach or a swimmer's search asked
        /// again finds its block kept, but sight lines, seldom asked twice, would pile up without
        /// end — past this many it forgets them all and starts again.
        /// </summary>
        public const int KeptBlocks = 1024;

        /// <summary>
        /// How far past its ends Near() takes a query's heights: a caller's own sums of heights
        /// may round a hair past them.
        /// </summary>
        public const double Rounding = 0.000001;

        /// <summary>
        /// How many cells long the stretches of a line Along() asks Near() of are at most, and
        /// how far each stretch's box reaches past it: well past what rounding moves a point of
        /// the line by.
        /// </summary>
        public const double StretchCells = 2.0;
        public const double StretchSlack = 0.001;

        private Vec2 _origin;
        private double _side;
        private Vec2i _size;

        /// <summary>The height the lowest band starts at, a band's height, and how many there are.</summary>
        private double _low;
        private double _band;
        private int _bands;
        private double _scanOver;

        /// <summary>
        /// Per cell of the plane, every item over it; and per band of each, band after band, the
        /// items reaching into it — with one band, the plane's cells themselves.
        /// </summary>
        private List<List<int>> _columns = new List<List<int>>();
        private List<List<int>> _cells = new List<List<int>>();

        /// <summary>The cells of each holding anything, so that Clear() empties only those.</summary>
        private List<int> _filledColumns = new List<int>();
        private List<int> _filled = new List<int>();

        /// <summary>Every item in, in ascending number.</summary>
        private List<int> _all = new List<int>();

        /// <summary>
        /// The items of each block of cells Near() has gathered, by its corner cells and its
        /// bands, until anything goes in or is cleared.
        /// </summary>
        private readonly Dictionary<(int, int, int, int), List<int>> _blocks =
            new Dictionary<(int, int, int, int), List<int>>();

        /// <summary>A block's cells' items as Near() gathers them, before they are sorted: kept from one block to the next.</summary>
        private readonly List<int> _gathered = new List<int>();

        private int _last = -1;

        /// <summary>
        /// A grid over bounds (x/z) of cells so many metres square, cut into bands so many
        /// metres high from the heights' low (x) to its high (y), that hands a query reaching
        /// more than scanOver cells every item.
        /// </summary>
        public SpatialIndex(
            Rect2 bounds,
            double side,
            Vec2 heights = default,
            double band = double.PositiveInfinity,
            double scanOver = double.PositiveInfinity)
        {
            _origin = bounds.Position;
            _side = side;
            _size = new Vec2i(SimMath.FloorToInt(bounds.Size.X / side) + 1, SimMath.FloorToInt(bounds.Size.Y / side) + 1);
            _low = heights.X;
            _band = band;
            _bands = SimMath.FloorToInt((heights.Y - heights.X) / band) + 1;
            _scanOver = scanOver;
            for (int cell = 0; cell < _size.X * _size.Y; cell++)
            {
                _columns.Add(new List<int>());
            }

            if (_bands == 1)
            {
                _cells = _columns;
                return;
            }

            for (int cell = 0; cell < _columns.Count * _bands; cell++)
            {
                _cells.Add(new List<int>());
            }
        }

        /// <summary>
        /// A grid holding what this one holds, its cells the same ones — nothing goes into
        /// either again — with its own Near() blocks, so each may be asked on a thread of its
        /// own (ShapeStock).
        /// </summary>
        public SpatialIndex Sharing()
        {
            SpatialIndex made = new SpatialIndex(new Rect2(0.0, 0.0, 0.0, 0.0), 1.0);
            made._origin = _origin;
            made._side = _side;
            made._size = _size;
            made._low = _low;
            made._band = _band;
            made._bands = _bands;
            made._scanOver = _scanOver;
            made._columns = _columns;
            made._cells = _cells;
            made._filledColumns = _filledColumns;
            made._filled = _filled;
            made._all = _all;
            made._last = _last;
            return made;
        }

        /// <summary>
        /// The rectangle (x/z) every platform, ramp and blocker of a layout stands in — a
        /// cylinder by its square.
        /// </summary>
        public static Rect2 BoundsOf(ShipLayout layout)
        {
            List<Rect2> areas = new List<Rect2>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                areas.Add(platform.Area);
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                areas.Add(ramp.Area);
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                {
                    areas.Add(blocker.Area);
                }
                else
                {
                    Vec2 corner = blocker.Centre - new Vec2(blocker.Radius, blocker.Radius);
                    areas.Add(new Rect2(corner, new Vec2(blocker.Radius, blocker.Radius) * 2.0));
                }
            }

            if (areas.Count == 0)
            {
                return new Rect2(0.0, 0.0, 0.0, 0.0);
            }

            Rect2 bounds = areas[0];
            foreach (Rect2 area in areas)
            {
                bounds = bounds.Merge(area);
            }

            return bounds;
        }

        /// <summary>The lowest (x) and highest (y) any platform, ramp end or blocker of a layout stands.</summary>
        public static Vec2 HeightsOf(ShipLayout layout)
        {
            List<double> heights = new List<double>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                heights.Add(platform.Height);
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                heights.Add(ramp.StartHeight);
                heights.Add(ramp.EndHeight);
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                heights.Add(blocker.Bottom);
                heights.Add(blocker.Top);
            }

            if (heights.Count == 0)
            {
                return Vec2.Zero;
            }

            heights.Sort();
            return new Vec2(heights[0], heights[heights.Count - 1]);
        }

        /// <summary>
        /// Puts an item, numbered above every item already in, into every cell its area (x/z)
        /// reaches, in every band from a bottom up to a top.
        /// </summary>
        public void Insert(
            int item, Rect2 area, double bottom = double.NegativeInfinity, double top = double.PositiveInfinity)
        {
            if (item <= _last)
            {
                throw new System.InvalidOperationException("items go in in ascending number");
            }

            _last = item;
            _all.Add(item);
            _blocks.Clear();
            Vec2i low = CellOf(area.Position);
            Vec2i high = CellOf(area.End);
            for (int row = low.Y; row <= high.Y; row++)
            {
                for (int column = low.X; column <= high.X; column++)
                {
                    int cell = (row * _size.X) + column;
                    if (_columns[cell].Count == 0)
                    {
                        _filledColumns.Add(cell);
                    }

                    _columns[cell].Add(item);
                }
            }

            if (_bands == 1)
            {
                return;
            }

            int lastBand = BandOf(top);
            for (int band = BandOf(bottom); band <= lastBand; band++)
            {
                for (int row = low.Y; row <= high.Y; row++)
                {
                    for (int column = low.X; column <= high.X; column++)
                    {
                        int cell = (((band * _size.Y) + row) * _size.X) + column;
                        if (_cells[cell].Count == 0)
                        {
                            _filled.Add(cell);
                        }

                        _cells[cell].Add(item);
                    }
                }
            }
        }

        /// <summary>Takes every item out.</summary>
        public void Clear()
        {
            foreach (int cell in _filledColumns)
            {
                _columns[cell].Clear();
            }

            foreach (int cell in _filled)
            {
                _cells[cell].Clear();
            }

            _filledColumns.Clear();
            _filled.Clear();
            _all.Clear();
            _blocks.Clear();
            _last = -1;
        }

        /// <summary>
        /// The items whose areas reach the cells a box (x/z) touches, in the bands from a bottom
        /// up to a top, in ascending number, each once: every item whose area meets the box and
        /// whose heights meet those is among them. What it hands back may be a cell's own list:
        /// never added to.
        /// </summary>
        public List<int> Near(Rect2 box, double bottom = double.NegativeInfinity, double top = double.PositiveInfinity)
        {
            Vec2i low = CellOf(box.Position);
            Vec2i high = CellOf(box.End);
            int first = BandOf(bottom - Rounding);
            int last = BandOf(top + Rounding);
            if ((high.X - low.X + 1) * (high.Y - low.Y + 1) * (last - first + 1) > _scanOver)
            {
                return _all;
            }

            (int, int, int, int) block = ((low.Y * _size.X) + low.X, (high.Y * _size.X) + high.X, first, last);
            List<List<int>> cells = _cells;
            if (last - first + 1 == _bands)
            {
                // Every band over a cell holds nothing its column does not.
                cells = _columns;
                first = 0;
                last = 0;
            }

            if (low == high && first == last)
            {
                return cells[(((first * _size.Y) + low.Y) * _size.X) + low.X];
            }

            if (_blocks.TryGetValue(block, out List<int>? kept))
            {
                return kept;
            }

            List<int> gathered = _gathered;
            gathered.Clear();
            for (int band = first; band <= last; band++)
            {
                for (int row = low.Y; row <= high.Y; row++)
                {
                    for (int column = low.X; column <= high.X; column++)
                    {
                        gathered.AddRange(cells[(((band * _size.Y) + row) * _size.X) + column]);
                    }
                }
            }

            gathered.Sort();

            // As many as there are items, each once: the list it keeps is made that long at once.
            int distinct = 0;
            for (int at = 0; at < gathered.Count; at++)
            {
                distinct += at == 0 || gathered[at - 1] != gathered[at] ? 1 : 0;
            }

            List<int> found = new List<int>(distinct);
            foreach (int item in gathered)
            {
                if (found.Count == 0 || found[found.Count - 1] != item)
                {
                    found.Add(item);
                }
            }

            if (_blocks.Count == KeptBlocks)
            {
                _blocks.Clear();
            }

            _blocks[block] = found;
            return found;
        }

        /// <summary>
        /// The items whose areas may reach the straight line from a start to an end (x/z), in
        /// the bands from a bottom up to a top: Near() of the line's box for a line no longer
        /// than StretchCells cells, else of the box of each stretch of it that long, a hair
        /// over, one after the other — an item over two stretches is there twice, and the order
        /// is theirs. Every item whose area meets the line is among them: for a question any one
        /// of them answers, so a line the length of her is never handed every item she has, nor
        /// a box of cells mostly off the line.
        /// </summary>
        public List<int> Along(
            Vec2 start, Vec2 end, double bottom = double.NegativeInfinity, double top = double.PositiveInfinity)
        {
            return AlongInto(start, end, bottom, top, null);
        }

        /// <summary>
        /// Along(), a line of more than one stretch gathered into a list of the caller's,
        /// emptied first, rather than a new one (none, a new one): what it hands back is that
        /// list or one of Near()'s, to be read — never added to — before that list is handed in
        /// again.
        /// </summary>
        public List<int> AlongInto(Vec2 start, Vec2 end, double bottom, double top, List<int>? into)
        {
            int stretches = SimMath.CeilToInt(start.DistanceTo(end) / (_side * StretchCells));
            if (stretches <= 1)
            {
                return Near(new Rect2(start, Vec2.Zero).Expand(end), bottom, top);
            }

            List<int> found = into ?? new List<int>();
            found.Clear();
            for (int stretch = 0; stretch < stretches; stretch++)
            {
                Vec2 from = start.Lerp(end, (double)stretch / stretches);
                Vec2 to = start.Lerp(end, (double)(stretch + 1) / stretches);
                found.AddRange(Near(new Rect2(from, Vec2.Zero).Expand(to).Grow(StretchSlack), bottom, top));
            }

            return found;
        }

        /// <summary>How many cells there are in the plane: rows of the grid, each from its low-x end.</summary>
        public int CellCount()
        {
            return _columns.Count;
        }

        /// <summary>The cell of the plane holding a point (x/z), by number.</summary>
        public int CellAt(Vec2 point)
        {
            Vec2i at = CellOf(point);
            return (at.Y * _size.X) + at.X;
        }

        /// <summary>
        /// The items over a cell of the plane, every band's, in the order they went in. Never
        /// added to.
        /// </summary>
        public List<int> InCell(int cell)
        {
            return _columns[cell];
        }

        /// <summary>
        /// The column and row of the cell holding a point (x/z), the nearest one for a point
        /// off the grid.
        /// </summary>
        private Vec2i CellOf(Vec2 point)
        {
            Vec2 at = (point - _origin) / _side;
            return new Vec2i(Held(at.X, _size.X - 1), Held(at.Y, _size.Y - 1));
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

        /// <summary>The band holding a height, the nearest one for a height above or below them all.</summary>
        private int BandOf(double height)
        {
            if (_bands == 1)
            {
                return 0;
            }

            return SimMath.FloorToInt(SimMath.Clamp((height - _low) / _band, 0.0, _bands - 1));
        }
    }
}
