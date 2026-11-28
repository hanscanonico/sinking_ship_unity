using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Where a cell's first water has run to (#642, D7): water let onto a dry floor runs out
    /// from where it comes in as a thin gravity current, its front at u = Fr·√(g·h), h the
    /// current's depth just behind it — with q = u·h the flux per metre of front,
    /// u = Fr^(2/3)·(g·q)^(1/3) (Huppert &amp; Simpson 1980; Simpson, Gravity Currents, 1997). From
    /// a door or a gash in a wall the flow Q spreads over a half-disc, q = Q / w with
    /// w = max(b, π·r), b the opening's width and r the front's reach from it; from a hole in
    /// a floor — water rising through it, or a pour landing under it — over a full disc,
    /// w = max(its perimeter, 2π·r). Either way w is at most the widest the cell's floor runs
    /// across that way — twice its narrower side for a disc — so a corridor's front runs on
    /// as a 2D current at q = Q / width. Hence dr/dt = Fr^(2/3)·(g·Q(t)/w(r))^(1/3).
    ///
    /// Each opening that brings water into a cell (Currents.Joined: its passages and their
    /// sides) starts a front there at the first kept stretch of the timeline its inflow into
    /// that cell runs over — the cell downstream, its water lower than the other side's, the
    /// sea's always upstream — integrated over the timeline's stretches from that opening's
    /// flow (SinkTimeline.Flow) until it covers the cell's floor. A cell holding water at
    /// the hit, and one no front reaches, has none: wet everywhere at once, as before. Its
    /// fronts read beyond every one of them as no water on its floor (ShipPose.Reached), until
    /// one covers the floor; then the cell is wet as before.
    ///
    /// A pure function of the timeline, made once a schedule, lazily (SinkSchedule): never in
    /// a snapshot, nothing on a clock (D4, D5, D11). Its points are ship space, x/z.
    /// </summary>
    public sealed class WaterFronts
    {
        /// <summary>
        /// How far a front moves between two samples of its reach at most, in metres: its reach
        /// between samples is read linearly.
        /// </summary>
        public const double Step = 0.25;

        /// <summary>The least time a sample spans, in physics seconds.</summary>
        public const double Shortest = 1.0 / 120.0;

        /// <summary>
        /// Per cell: its first front and how many it has, when the first starts and when one
        /// covers its floor — infinity for never — in physics seconds after the hit.
        /// </summary>
        private readonly int[] _first;
        private readonly int[] _count;
        private readonly double[] _starts;
        private readonly double[] _dones;

        /// <summary>The cells with fronts, ascending.</summary>
        private readonly List<int> _spreading = new List<int>();

        /// <summary>
        /// Per front: the x/z rectangle it runs out from (low x, low z, high x, high z), and its
        /// samples' span in _times and _reaches: from _from[front] to _from[front + 1].
        /// </summary>
        private readonly List<Vec4> _rects = new List<Vec4>();
        private readonly List<int> _from = new List<int> { 0 };
        private readonly List<double> _times = new List<double>();
        private readonly List<double> _reaches = new List<double>();

        /// <summary>Per front, its cell.</summary>
        private readonly List<int> _cells = new List<int>();

        /// <summary>What a front needs to run (Spread), with its pull Fr^(2/3)·g^(1/3).</summary>
        private sealed class Spreading
        {
            public Vec4 Rect;
            public double RoundIt;
            public double Least;
            public double Widest;
            public double Farthest;
            public double[] Inflow = System.Array.Empty<double>();
            public double Pull;
        }

        /// <summary>A front's samples (Run): when it covers the floor, infinity for never.</summary>
        private sealed class Ran
        {
            public List<double> Times = new List<double>();
            public List<double> Reaches = new List<double>();
            public double Done = double.PositiveInfinity;
        }

        /// <summary>
        /// The fronts of a timeline's cells of a structure — numbered in the timeline as at
        /// has them — through its openings and more (Currents.Joined), those holding water at
        /// the hit, wet (1 per cell), left without; spreading at a Froude number under a
        /// gravity (SeaPhysics). Per kept state, rises is the world height a cell's head stands
        /// over (its level, head + rise, against the sea's 0): none, 0 throughout.
        /// </summary>
        public WaterFronts(
            SinkTimeline timeline,
            ShipStructure structure,
            List<ShipOpening> more,
            int[] at,
            byte[] wet,
            double froude,
            double gravity,
            double[]? rises = null)
        {
            rises ??= System.Array.Empty<double>();
            int cellCount = structure.Cells.Count;
            _first = new int[cellCount];
            _count = new int[cellCount];
            _starts = new double[cellCount];
            _dones = new double[cellCount];
            for (int cell = 0; cell < cellCount; cell++)
            {
                _starts[cell] = double.PositiveInfinity;
                _dones[cell] = double.PositiveInfinity;
            }

            int stride = timeline.Passages.Count;
            if (stride == 0 || timeline.Count() < 2)
            {
                return;
            }

            double pull = SimMath.Pow(froude, 2.0 / 3.0) * SimMath.Pow(gravity, 1.0 / 3.0);
            List<Currents.Joining> joined = new Currents(null, structure, more).Joined(timeline.Passages);

            // Per cell, the fronts found for it: rect and samples each, in passage order.
            List<KeyValuePair<Vec4, Ran>>[] found = new List<KeyValuePair<Vec4, Ran>>[cellCount];
            for (int cell = 0; cell < cellCount; cell++)
            {
                found[cell] = new List<KeyValuePair<Vec4, Ran>>();
            }

            foreach (Currents.Joining each in joined)
            {
                ShipOpening opening = each.Opening;
                int passage = each.Passage;
                for (int side = 0; side < 2; side++)
                {
                    int cell = side == 0 ? each.First : each.Second;
                    int other = side == 0 ? each.Second : each.First;
                    if (cell == -1 || wet[cell] == 1)
                    {
                        continue;
                    }

                    Spreading? spread = Spread(timeline, opening, passage, cell, other, at, structure, rises);
                    if (spread != null)
                    {
                        spread.Pull = pull;
                        Ran made = Run(timeline, spread);
                        if (made.Times.Count > 0)
                        {
                            found[cell].Add(new KeyValuePair<Vec4, Ran>(spread.Rect, made));
                        }
                    }
                }
            }

            for (int cell = 0; cell < cellCount; cell++)
            {
                _first[cell] = _rects.Count;
                foreach (KeyValuePair<Vec4, Ran> front in found[cell])
                {
                    Ran made = front.Value;
                    List<double> times = made.Times;
                    _rects.Add(front.Key);
                    _times.AddRange(times);
                    _reaches.AddRange(made.Reaches);
                    _from.Add(_times.Count);
                    _cells.Add(cell);
                    _starts[cell] = SimMath.Min(_starts[cell], times[0]);
                    _dones[cell] = SimMath.Min(_dones[cell], made.Done);
                }

                _count[cell] = _rects.Count - _first[cell];
                if (_count[cell] > 0)
                {
                    _spreading.Add(cell);
                }
            }
        }

        /// <summary>
        /// What a front of an opening, a passage, into a cell from another (-1 the sea, upstream
        /// while the cell's level stands under its 0) needs to run: its rectangle, half-disc or
        /// disc (π or 2π), its least width, its widest, its farthest corner, per stretch the m³
        /// a second it brings in — null where it brings none in.
        /// </summary>
        private static Spreading? Spread(
            SinkTimeline timeline,
            ShipOpening opening,
            int passage,
            int cell,
            int other,
            int[] at,
            ShipStructure structure,
            double[] rises)
        {
            int stride = timeline.Passages.Count;
            double[] inflow = new double[timeline.Count() - 1];
            bool any = false;
            int count = timeline.Cells;
            for (int stretch = 0; stretch < inflow.Length; stretch++)
            {
                double flow = timeline.Flows[((stretch + 1) * stride) + passage];
                if (flow <= 0.0)
                {
                    continue;
                }

                int here = at[cell];
                double mine = timeline.Heads[(stretch * count) + here] + timeline.Heads[((stretch + 1) * count) + here];
                if (other == -1)
                {
                    if (rises.Length != 0 && mine + rises[stretch] + rises[stretch + 1] >= 0.0)
                    {
                        continue;
                    }
                }
                else
                {
                    int there = at[other];
                    double theirs =
                        timeline.Heads[(stretch * count) + there] + timeline.Heads[((stretch + 1) * count) + there];
                    if (mine >= theirs)
                    {
                        continue;
                    }
                }

                inflow[stretch] = flow;
                any = true;
            }

            if (!any)
            {
                return null;
            }

            FloodCell box = structure.Cells[cell];
            Vec3 half = opening.Size * 0.5;
            Vec4 rect = new Vec4(
                SimMath.Max(opening.Centre.X - half.X, box.Low.X),
                SimMath.Max(opening.Centre.Z - half.Z, box.Low.Z),
                SimMath.Min(opening.Centre.X + half.X, box.High.X),
                SimMath.Min(opening.Centre.Z + half.Z, box.High.Z));
            rect = new Vec4(rect.X, rect.Y, SimMath.Max(rect.Z, rect.X), SimMath.Max(rect.W, rect.Y));
            int axis = opening.Facing();
            double roundIt = SimMath.Tau;
            double least = 2.0 * ((rect.Z - rect.X) + (rect.W - rect.Y));
            double widest = 2.0 * SimMath.Min(box.High.X - box.Low.X, box.High.Z - box.Low.Z);
            if (axis != 1)
            {
                roundIt = SimMath.Pi;
                int along = axis == 0 ? 2 : 0;
                least = opening.Size[along];
                widest = box.High[along] - box.Low[along];
            }

            least = SimMath.Max(least, 0.01);
            widest = SimMath.Max(widest, least);
            double farthest = 0.0;
            Vec2[] corners =
            {
                new Vec2(box.Low.X, box.Low.Z),
                new Vec2(box.High.X, box.Low.Z),
                new Vec2(box.Low.X, box.High.Z),
                new Vec2(box.High.X, box.High.Z),
            };
            foreach (Vec2 corner in corners)
            {
                farthest = SimMath.Max(farthest, Apart(rect, corner.X, corner.Y));
            }

            return new Spreading
            {
                Rect = rect,
                RoundIt = roundIt,
                Least = least,
                Widest = widest,
                Farthest = farthest,
                Inflow = inflow,
            };
        }

        /// <summary>
        /// A front's samples from what it needs to run (Spread, with its pull): its times, its
        /// reaches and when it covers the floor — infinity for never; no times for none.
        /// </summary>
        private static Ran Run(SinkTimeline timeline, Spreading spread)
        {
            double roundIt = spread.RoundIt;
            double least = spread.Least;
            double widest = spread.Widest;
            double farthest = spread.Farthest;
            double[] inflow = spread.Inflow;
            double pull = spread.Pull;
            Ran ran = new Ran();
            List<double> times = ran.Times;
            List<double> reaches = ran.Reaches;
            double reach = 0.0;
            for (int stretch = 0; stretch < inflow.Length; stretch++)
            {
                double from = timeline.Times[stretch];
                double to = timeline.Times[stretch + 1];
                double flow = inflow[stretch];
                if (times.Count == 0)
                {
                    if (flow <= 0.0)
                    {
                        continue;
                    }
                }
                else if (times[times.Count - 1] < from)
                {
                    times.Add(from);
                    reaches.Add(reach);
                }

                if (times.Count == 0)
                {
                    times.Add(from);
                    reaches.Add(0.0);
                }

                if (flow <= 0.0 || to <= from)
                {
                    continue;
                }

                double now = from;
                while (now < to)
                {
                    double speed = Speed(reach, flow, roundIt, least, widest, pull);
                    double span = SimMath.Min(to - now, SimMath.Max(Step / speed, Shortest));
                    double half = Speed(reach + (speed * span * 0.5), flow, roundIt, least, widest, pull);
                    double next = reach + (half * span);
                    if (next >= farthest)
                    {
                        ran.Done = now + ((farthest - reach) / half);
                        times.Add(ran.Done);
                        reaches.Add(farthest);
                        return ran;
                    }

                    reach = next;
                    now += span;
                    times.Add(now);
                    reaches.Add(reach);
                }
            }

            return ran;
        }

        /// <summary>How fast a front so far out goes with a flow behind it (Spread's).</summary>
        private static double Speed(double reach, double flow, double roundIt, double least, double widest, double pull)
        {
            double wide = SimMath.Clamp(roundIt * reach, least, widest);
            return pull * SimMath.Pow(flow / wide, 1.0 / 3.0);
        }

        /// <summary>How far x/z lies from a rectangle (low x, low z, high x, high z).</summary>
        public static double Apart(Vec4 rect, double x, double z)
        {
            double dx = SimMath.Max(SimMath.Max(rect.X - x, x - rect.Z), 0.0);
            double dz = SimMath.Max(SimMath.Max(rect.Y - z, z - rect.W), 0.0);
            return SimMath.Sqrt((dx * dx) + (dz * dz));
        }

        /// <summary>Whether no cell has a front.</summary>
        public bool IsEmpty()
        {
            return _spreading.Count == 0;
        }

        /// <summary>The cells with fronts, ascending.</summary>
        public List<int> SpreadingCells()
        {
            return _spreading;
        }

        /// <summary>
        /// Leaves a cell without fronts: one already holding water as its first front starts —
        /// from a leak or a deck's gaps, which start none — is wet everywhere, as before.
        /// </summary>
        public void Drop(int cell)
        {
            _count[cell] = 0;
            _starts[cell] = double.PositiveInfinity;
            _dones[cell] = double.PositiveInfinity;
            _spreading.RemoveAt(_spreading.IndexOf(cell));
        }

        /// <summary>
        /// Sets on a pose where the fronts stand so many seconds after the hit
        /// (ShipPose.Spreading, ShipPose.Reaches): nothing where no cell is spreading then.
        /// </summary>
        public void Pose(ShipPose pose, double seconds)
        {
            foreach (int cell in _spreading)
            {
                if (seconds < _starts[cell] || seconds >= _dones[cell])
                {
                    continue;
                }

                if (pose.Spreading.Length == 0)
                {
                    pose.Spreading = new byte[_first.Length];
                    pose.Reaches = new double[_rects.Count];
                    pose.Fronts = this;
                }

                pose.Spreading[cell] = 1;
                pose.SpreadCells.Add(cell);
                for (int front = _first[cell]; front < _first[cell] + _count[cell]; front++)
                {
                    pose.Reaches[front] = ReachOf(front, seconds);
                }
            }
        }

        /// <summary>How far a front has run so many seconds after the hit: -1 before it starts.</summary>
        public double ReachOf(int front, double seconds)
        {
            int low = _from[front];
            int high = _from[front + 1] - 1;
            if (seconds < _times[low])
            {
                return -1.0;
            }

            if (seconds >= _times[high])
            {
                return _reaches[high];
            }

            while (high - low > 1)
            {
                int middle = (low + high) >> 1;
                if (_times[middle] <= seconds)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            double span = _times[high] - _times[low];
            double weight = span > 0.0 ? (seconds - _times[low]) / span : 1.0;
            return SimMath.Lerp(_reaches[low], _reaches[high], weight);
        }

        /// <summary>
        /// Whether ship x/z of a cell is inside one of its fronts, standing at the reaches
        /// (ShipPose.Reaches).
        /// </summary>
        public bool Within(int cell, double x, double z, double[] reaches)
        {
            return Margin(cell, x, z, reaches) >= 0.0;
        }

        /// <summary>
        /// How far inside its nearest front ship x/z of a cell lies, standing at the reaches:
        /// below 0 beyond every one — what InnerWater's mask reads.
        /// </summary>
        public double Margin(int cell, double x, double z, double[] reaches)
        {
            double best = double.NegativeInfinity;
            for (int front = _first[cell]; front < _first[cell] + _count[cell]; front++)
            {
                double reach = reaches[front];
                if (reach >= 0.0)
                {
                    best = SimMath.Max(best, reach - Apart(_rects[front], x, z));
                }
            }

            return best;
        }

        /// <summary>A cell's fronts: their first number and how many.</summary>
        public Vec2i OfCell(int cell)
        {
            return new Vec2i(_first[cell], _count[cell]);
        }

        /// <summary>A front's rectangle (low x, low z, high x, high z).</summary>
        public Vec4 RectOf(int front)
        {
            return _rects[front];
        }

        /// <summary>
        /// When a cell's first front starts and when one covers its floor, in physics seconds
        /// after the hit; infinity for never. Each as the 32-bit float nearest it, as the Godot
        /// game's Vector2 hands them out: a front starts on a kept state's own second, and the
        /// schedule asks which kept state stands at that second (SinkSchedule.WaterFronts) — at
        /// the float's, which may be the state before.
        /// </summary>
        public Vec2 SpanOf(int cell)
        {
            return new Vec2(SimMath.RoundToSingle(_starts[cell]), SimMath.RoundToSingle(_dones[cell]));
        }
    }
}
