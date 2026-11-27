using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Green water (§5b.1): the mean effect of a seaway on an open well — a working deck
    /// between bulwarks — whose edge stands low over the sea. Each edge the sea can come over
    /// (FloodCell.ShippingEdges) is a weir between the well and a sea that stands
    /// wave_reach × the wave height over its still level at a crest and as far under it in
    /// a trough: water comes aboard where the crest stands over the edge and over the well's
    /// own water, and goes back over where the well's water stands over the edge and over
    /// the trough — per metre of edge, discharge × √(2g) × the depth over it^1.5 (SeaPhysics:
    /// shipping_discharge, wave_reach, est.). So a well whose freeing ports drain it slower
    /// than the sea comes over its edge stands above the sea, its loose water to the low side
    /// (TiltedBox), and a deck hole in it lets that water below — the Gaul's loss; an edge
    /// deep under even the troughs only keeps the well at the sea's level; in a still sea the
    /// edge is a plain weir both ways, so nothing comes over until the edge is under.
    /// A well its edges pass water for fills and drains within seconds — far inside a step —
    /// so SinkStepper holds it as a stiff cell: its head solved for the step with this flow
    /// counted (Into), and the step's water given at that head (Ship). One the stepper lets
    /// go is given the flow at its level, stopped where the flow turns, so it never
    /// overshoots. Only +, −, ×, ÷ and square roots on 64-bit floats run here (D4, R21).
    /// Ship-local metres; heights along the world's up from her origin, as the sea's.
    /// The Godot game's layout() and surface(), which only hand her wells to the extension,
    /// are not here, nor the up surface() kept for it.
    /// </summary>
    public sealed class ShippedWater
    {
        /// <summary>
        /// A stretch of edge whose depth changes by less than this along it, in metres, is
        /// taken at its middle's depth; the level where the flow turns is found to
        /// TurnTolerance metres in at most TurnSteps halvings.
        /// </summary>
        public const double LevelStretch = 1e-6;
        public const double TurnTolerance = 1e-6;
        public const int TurnSteps = 60;

        /// <summary>
        /// Per cell, its place among the wells, or -1 for a cell the sea comes into only
        /// through its openings; per well, its cell, its edges' ends in ship space — six
        /// numbers an edge — and lengths, and at the attitude last begun, its edges' ends'
        /// heights — two an edge — and the lowest of them.
        /// </summary>
        private readonly int[] _wellOf;
        private readonly List<int> _cells = new List<int>();
        private readonly List<double[]> _ends = new List<double[]>();
        private readonly List<double[]> _lengths = new List<double[]>();
        private readonly List<double[]> _heights = new List<double[]>();
        private readonly List<double> _lowest = new List<double>();

        /// <summary>
        /// How far a crest stands over the still sea, and a trough under it, in metres;
        /// discharge × √(2g); and at the step last begun, the crest's and the trough's heights.
        /// </summary>
        private readonly double _reach;
        private readonly double _rate;
        private double _crest = 0.0;
        private double _trough = 0.0;

        /// <summary>
        /// The green water a structure's open wells ship in a sea of waves
        /// waveHeight metres high, under the sea's constants.
        /// </summary>
        public ShippedWater(ShipStructure structure, double waveHeight, SeaPhysics sea)
        {
            _reach = sea.WaveReach * waveHeight;
            _rate = sea.ShippingDischarge * SimMath.Sqrt(2.0 * sea.Gravity);
            _wellOf = new int[structure.Cells.Count];
            for (int cell = 0; cell < structure.Cells.Count; cell++)
            {
                FloodCell well = structure.Cells[cell];
                if (well.Kind != FloodCell.CellKind.OpenWell || well.ShippingEdges.Length == 0)
                {
                    _wellOf[cell] = -1;
                    continue;
                }

                _wellOf[cell] = _cells.Count;
                int edges = well.ShippingEdges.Length / 2;
                double[] ends = new double[edges * 6];
                double[] lengths = new double[edges];
                for (int edge = 0; edge < edges; edge++)
                {
                    Vec3 a = well.ShippingEdges[edge * 2];
                    Vec3 b = well.ShippingEdges[(edge * 2) + 1];
                    ends[edge * 6] = a.X;
                    ends[(edge * 6) + 1] = a.Y;
                    ends[(edge * 6) + 2] = a.Z;
                    ends[(edge * 6) + 3] = b.X;
                    ends[(edge * 6) + 4] = b.Y;
                    ends[(edge * 6) + 5] = b.Z;
                    double dx = b.X - a.X;
                    double dy = b.Y - a.Y;
                    double dz = b.Z - a.Z;
                    lengths[edge] = SimMath.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
                }

                _cells.Add(cell);
                _ends.Add(ends);
                _lengths.Add(lengths);
                _heights.Add(new double[lengths.Length * 2]);
                _lowest.Add(0.0);
            }
        }

        /// <summary>
        /// Turns the wells' edges to a rotation, the sea still at sea: the step
        /// about to be taken.
        /// </summary>
        public void Begin(double[] rotation, double sea)
        {
            _crest = sea + _reach;
            _trough = sea - _reach;
            double[] up = Attitude.Up(rotation);
            for (int well = 0; well < _cells.Count; well++)
            {
                double[] ends = _ends[well];
                double[] heights = _heights[well];
                double lowest = double.PositiveInfinity;
                for (int end = 0; end < heights.Length; end++)
                {
                    int at = end * 3;
                    heights[end] = (up[0] * ends[at]) + (up[1] * ends[at + 1]) + (up[2] * ends[at + 2]);
                    lowest = SimMath.Min(lowest, heights[end]);
                }

                _lowest[well] = lowest;
            }
        }

        /// <summary>
        /// Whether a cell, its water at level, is a well its edges may pass
        /// water for at the attitude begun: the crest or its own water over an edge's lowest end.
        /// </summary>
        public bool Ships(int cell, double level)
        {
            int well = _wellOf[cell];
            return well != -1 && SimMath.Max(_crest, level) > _lowest[well];
        }

        /// <summary>
        /// The highest a cell's water may be held at: the crest for a well, which
        /// nothing comes over past it; negative infinity for any other cell.
        /// </summary>
        public double Highest(int cell)
        {
            return _wellOf[cell] != -1 ? _crest : double.NegativeInfinity;
        }

        /// <summary>
        /// The m³ a second a cell takes over its edges, its water at level:
        /// positive aboard, 0 for a cell that is no well.
        /// </summary>
        public double Into(int cell, double level)
        {
            int well = _wellOf[cell];
            if (well == -1)
            {
                return 0.0;
            }

            double[] heights = _heights[well];
            double[] lengths = _lengths[well];
            double depth = 0.0;
            for (int edge = 0; edge < lengths.Length; edge++)
            {
                double from = heights[edge * 2];
                double to = heights[(edge * 2) + 1];
                depth += Over(from, to, lengths[edge], _crest, level);
                depth -= Over(from, to, lengths[edge], level, _trough);
            }

            return _rate * depth;
        }

        /// <summary>
        /// Gives every well of a state its seconds of green water on the sea's
        /// account, before the step's openings move theirs: one held (1) at the head the
        /// step solved in heads, the flow there — what its openings pass then brings it
        /// to that head, so it may hold more than it can for the moment; any other the flow at
        /// its level, stopped where the flow turns and at its ceiling — each cell's water at any
        /// attitude boxes — its head in heads following. A full well is the
        /// sea's own: nothing comes over its edge.
        /// </summary>
        public void Ship(FloodState state, double[] heads, byte[] held, List<TiltedBox> boxes, double seconds)
        {
            foreach (int cell in _cells)
            {
                TiltedBox box = boxes[cell];
                double water = state.Water[cell];
                if (water >= box.Capacity())
                {
                    continue;
                }

                bool solved = held[cell] == 1;
                double level = solved ? heads[cell] : box.Height(water);
                double now = Into(cell, level);
                if (now == 0.0)
                {
                    continue;
                }

                double amount = now * seconds;
                if (!solved)
                {
                    double after = box.Height(water + amount);
                    if (Into(cell, after) * now <= 0.0)
                    {
                        amount = box.Volume(StillLevel(cell, level, after, now > 0.0)) - water;
                    }

                    amount = SimMath.Min(amount, box.Capacity() - water);
                }

                amount = SimMath.Max(amount, -water);
                state.Water[cell] = water + amount;
                state.SeaGiven += amount;
                if (!solved)
                {
                    heads[cell] = box.Height(state.Water[cell]);
                }
            }
        }

        /// <summary>
        /// The level between low — a cell taking water there when
        /// rising, giving it when not — and high, where it is not, at which its
        /// edges pass nothing: halved down to TurnTolerance.
        /// </summary>
        private double StillLevel(int cell, double low, double high, bool rising)
        {
            for (int step = 0; step < TurnSteps; step++)
            {
                if (SimMath.Abs(high - low) <= TurnTolerance)
                {
                    break;
                }

                double middle = (low + high) * 0.5;
                if ((Into(cell, middle) > 0.0) == rising)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return (low + high) * 0.5;
        }

        /// <summary>
        /// ∫ max(0, high − max(edge, low))^1.5 along an edge length
        /// long whose height runs straight from from to to: the depth^1.5 a
        /// weir passes, summed over its wet stretch, water at high coming over it to
        /// water at low. With u the depth over the edge itself, straight from u0 to u1
        /// and capped at the most, U = high − low: the integral of min(u, U)^1.5 over u's
        /// positive part is ⅖ u^2.5 up to U and ⅖ U^2.5 + U^1.5 (u − U) past it, so the
        /// stretch's is its length × the difference of that between u0 and u1 over u1 − u0.
        /// </summary>
        public static double Over(double from, double to, double length, double high, double low)
        {
            double most = high - low;
            if (most <= 0.0)
            {
                return 0.0;
            }

            double u0 = high - from;
            double u1 = high - to;
            if (SimMath.Abs(u1 - u0) < LevelStretch)
            {
                double depth = SimMath.Clamp((u0 + u1) * 0.5, 0.0, most);
                return length * depth * SimMath.Sqrt(depth);
            }

            return length * (Summed(u1, most) - Summed(u0, most)) / (u1 - u0);
        }

        /// <summary>∫₀^u min(max(v, 0), most)^1.5 dv.</summary>
        private static double Summed(double u, double most)
        {
            if (u <= 0.0)
            {
                return 0.0;
            }

            if (u <= most)
            {
                return 0.4 * u * u * SimMath.Sqrt(u);
            }

            return (0.4 * most * most * SimMath.Sqrt(most)) + (most * SimMath.Sqrt(most) * (u - most));
        }
    }
}
