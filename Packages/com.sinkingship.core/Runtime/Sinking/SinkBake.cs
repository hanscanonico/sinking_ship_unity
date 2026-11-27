using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The bake (§5b.1, §5b.4, D7): SinkStepper run once from the hit, over every piece of
    /// her hull (BakePiece) — one, or from SH33 the two or three she breaks into (HullBreak)
    /// — each step as long as the physics chooses (SinkStepper.Advance; the shortest any
    /// piece chooses, every piece stepped by it) but cut short to land where a cell's water
    /// reaches its ceiling, the sill of an opening it spills over or — with the air stage on
    /// — the top of the last opening its air had, so those events stand at their own seconds
    /// and a pocket traps the air it had then — and, with the failures stage on, where
    /// anything reaches the threshold it gives way at (SinkFailures), and where her hull
    /// reaches a threshold of its breaking, so each happens at its own second too; to the
    /// end — every piece gone, wholly under and going down or on the bottom, or the water
    /// stopped coming in and it lies still, upright or aground — or the bake's cap, which
    /// finds a piece aground where it rests on the bottom. Every state and every event, a
    /// lurch and a funnel's fall with their warnings, how she broke and the worst her bending
    /// came to go into the timeline it makes (SinkTimeline). It runs a slice at a time — Run()
    /// takes the steps it is allowed — so a scene can spread it across frames (R20): a bake
    /// run in slices is the bake run straight through, step for step, and the stepper stays
    /// state in, state out.
    /// </summary>
    public sealed class SinkBake
    {
        /// <summary>
        /// A level this close to a ceiling or a sill, in metres, has reached it: the
        /// timeline's millimetre. A landing its first guess misses is guessed again, by false
        /// position, at most LandTries times in all, once per ceiling or sill.
        /// </summary>
        public const double Reached = 1e-3;
        public const int LandTries = 4;

        /// <summary>Every step there is: what Run takes to run straight through.</summary>
        public const long EveryStep = 1L << 62;

        private readonly SeaPhysics _sea;
        private readonly double _cap;
        private readonly HullBreak? _breaking;
        private bool _done = false;
        private SinkTimeline.TimelineEnd _end = SinkTimeline.TimelineEnd.Capped;
        private double _goneAt = -1.0;
        private double _seconds = 0.0;

        /// <summary>
        /// Every piece of her the bake has followed, the whole ship first, each one a break made
        /// after the piece it broke from (SinkTimeline.Spans): where along her it runs, from
        /// then to, the piece it broke from — -1 for the whole ship — and the second it did.
        /// </summary>
        private readonly List<BakePiece> _pieces = new List<BakePiece>();
        private readonly List<double> _spans = new List<double>();
        private readonly List<int> _parents = new List<int>();
        private readonly List<double> _born = new List<double>();

        /// <summary>The pieces she is in now, aft to fore.</summary>
        private int[] _alive = { 0 };

        /// <summary>
        /// Every state, the hit's first: its physics second and the pieces she was in then, and
        /// per piece of those, in their order, the sea up it, its rotation (nine numbers), and
        /// every cell's head, water, pocket's pressure (SinkStepper.Pressures) and what lights it
        /// (FloodState.Lit).
        /// </summary>
        private readonly List<double> _times = new List<double>();
        private readonly List<int[]> _aliveOf = new List<int[]>();
        private readonly List<double> _seas = new List<double>();
        private readonly List<double> _rotations = new List<double>();
        private readonly List<double> _heads = new List<double>();
        private readonly List<double> _waters = new List<double>();
        private readonly List<double> _pockets = new List<double>();
        private readonly List<byte> _lits = new List<byte>();

        /// <summary>
        /// Every state's water in her, in m³: every cell of every piece she was in then, each
        /// counted once (SinkTimeline.Sunk). Read, never written, outside the bake.
        /// </summary>
        public List<double> WaterHeld = new List<double>();

        /// <summary>
        /// The openings the whole ship's stepper moves water through, in its order, by name; and
        /// per state, per one of them, the m³ that passed it in the step that led there, either
        /// way — every piece's own opening of that name together, once she broke (FloodState.Moved;
        /// SinkTimeline.Flows). A field, as WaterHeld is.
        /// </summary>
        public List<string> Passages;
        public List<double> Passed = new List<double>();

        /// <summary>
        /// The same per piece of her that never broke (Leaves), once the bake is over and she
        /// broke: made from the above, each state's numbers for a piece being those of the piece
        /// it was part of then.
        /// </summary>
        private Leafed? _leafed;

        /// <summary>
        /// Per piece, worked out once, where each of its openings is in Passages — -1 for one the
        /// whole ship has not, a wall torn at a break.
        /// </summary>
        private readonly List<int[]> _passageOf = new List<int[]>();
        private SinkTimeline? _timeline;

        /// <summary>
        /// The bake of a stepper under the sea, to the cap's physics seconds, her
        /// hull breaking as a breaking says — never, without it.
        /// </summary>
        public SinkBake(SinkStepper stepper, SeaPhysics sea, double cap, HullBreak? breaking = null)
        {
            _sea = sea;
            _cap = cap;
            _breaking = breaking;
            double[] more = Array.Empty<double>();
            if (breaking != null)
            {
                more = new double[breaking.Count()];
                Array.Fill(more, double.PositiveInfinity);
            }

            BakePiece whole = new BakePiece(stepper, sea, stepper.Start(), 0, more);
            _pieces.Add(whole);
            Passages = new List<string>(stepper.OpeningNames());
            Vec2 ends = breaking != null ? breaking.Ends() : Vec2.Zero;
            _spans.Add(ends.X);
            _spans.Add(ends.Y);
            _parents.Add(-1);
            _born.Add(0.0);
            if (breaking != null)
            {
                whole.Note(whole.GapsOf(whole.State, breaking.Gaps(whole, ends, whole.State, 1)));
            }

            _seconds = whole.State.Seconds;
            Keep(Array.Empty<int>());
            _done = _seconds >= _cap;
        }

        /// <summary>
        /// The bake of the hit that did some damage to a structure under the sea, to
        /// the cap's physics seconds: her stepper, and her breaking where she can break.
        /// </summary>
        public static SinkBake Of(ShipStructure structure, HitDamage damage, SeaPhysics sea, double cap)
        {
            SinkStepper stepper = new SinkStepper(structure, damage, sea);
            return new SinkBake(stepper, sea, cap, HullBreak.Of(structure, damage, sea));
        }

        /// <summary>Takes up to so many more steps; whether the bake is over.</summary>
        public bool Run(long steps)
        {
            long taken = 0;
            while (!_done && taken < steps)
            {
                Take();
                taken += 1;
            }

            return _done;
        }

        public bool IsDone()
        {
            return _done;
        }

        /// <summary>The steps taken so far, and the physics second reached.</summary>
        public int Steps()
        {
            return _times.Count - 1;
        }

        public double Seconds()
        {
            return _seconds;
        }

        /// <summary>
        /// The timeline once the bake is over, compacted (SinkTimeline): run straight through
        /// when it is not yet.
        /// </summary>
        public SinkTimeline Timeline()
        {
            if (_timeline == null)
            {
                Run(EveryStep);
                _timeline = SinkTimeline.Made(this, _sea.KeepLevel, _sea.KeepTurnDeg, _sea.KeepAir);
            }

            return _timeline;
        }

        /// <summary>The same bake with every state kept: what the compaction is held to.</summary>
        public SinkTimeline Uncompacted()
        {
            Run(EveryStep);
            return SinkTimeline.Made(this, 0.0, 0.0, 0.0);
        }

        /// <summary>
        /// What the bake kept, for SinkTimeline to make itself from, per piece that never broke
        /// (Leaves): every state's second; and per state, per leaf, the sea up it and its
        /// rotation, then per cell of every leaf in turn its head, water, pocket and light; and
        /// how many cells the leaves have, all together.
        /// </summary>
        public List<double> Times()
        {
            return _times;
        }

        public List<double> Seas()
        {
            return Kept(0);
        }

        public List<double> Rotations()
        {
            return Kept(1);
        }

        public List<double> Heads()
        {
            return Kept(2);
        }

        public List<double> Waters()
        {
            return Kept(3);
        }

        public List<double> Pockets()
        {
            return Kept(4);
        }

        public List<byte> Lits()
        {
            if (_pieces.Count == 1)
            {
                return _lits;
            }

            _leafed = _leafed ?? ByLeaf();
            return _leafed.Lits;
        }

        public int Cells()
        {
            int count = 0;
            foreach (int leaf in Leaves())
            {
                count += CellsOf(leaf);
            }

            return count;
        }

        /// <summary>
        /// Where each piece runs along her, from then to (SinkTimeline.Spans); the piece each broke
        /// from; the second each did; and the pieces that never broke, in that order.
        /// </summary>
        public List<double> Spans()
        {
            return _spans;
        }

        public List<int> Parents()
        {
            return _parents;
        }

        public List<double> Born()
        {
            return _born;
        }

        public int[] Leaves()
        {
            List<int> found = new List<int>();
            for (int piece = 0; piece < _pieces.Count; piece++)
            {
                if (!_parents.Contains(piece))
                {
                    found.Add(piece);
                }
            }

            return found.ToArray();
        }

        /// <summary>How many cells a leaf has.</summary>
        public int CellsOf(int leaf)
        {
            return _pieces[leaf].State.Water.Length;
        }

        /// <summary>
        /// Its events, every piece's, in the order they happen — where two fall on the same
        /// second, the earlier piece's first; how it ends and when she was wholly under, -1 for
        /// never; where the sea stands up her at rest with no water in her.
        /// </summary>
        public List<SinkTimeline.Event> Events()
        {
            List<SinkTimeline.Event> found = new List<SinkTimeline.Event>();
            foreach (BakePiece piece in _pieces)
            {
                found = Merged(found, piece.Events());
            }

            return found;
        }

        public SinkTimeline.TimelineEnd End()
        {
            return _end;
        }

        public double GoneAt()
        {
            return _goneAt;
        }

        public double Rest()
        {
            return _pieces[0].Stepper.Rest();
        }

        /// <summary>
        /// The worst her bending came to in any piece, a share of its strength — positive hogging
        /// — and where along her (FloodState.Bending): 0 where nobody measured it.
        /// </summary>
        public double Bending()
        {
            return _pieces[WorstPiece()].Bending;
        }

        public double BendingX()
        {
            return _pieces[WorstPiece()].BendingX;
        }

        private int WorstPiece()
        {
            int worst = 0;
            for (int piece = 0; piece < _pieces.Count; piece++)
            {
                if (SimMath.Abs(_pieces[piece].Bending) > SimMath.Abs(_pieces[worst].Bending))
                {
                    worst = piece;
                }
            }

            return worst;
        }

        /// <summary>
        /// How high some water short of full leaves the whole ship's cell, over its
        /// average surface at the attitude last turned to; under 0 past full.
        /// </summary>
        public double Room(int cell, double water)
        {
            return _pieces[0].Room(cell, water);
        }

        /// <summary>
        /// One step of every piece still going, landed where a ceiling, a sill or a threshold
        /// comes within it, what it brought, and any break it made.
        /// </summary>
        private void Take()
        {
            List<int> going = new List<int>();
            foreach (int index in _alive)
            {
                if (!_pieces[index].HasEnded())
                {
                    going.Add(index);
                }
            }

            int[] stepping = going.ToArray();
            FloodState[] nexts = Next(stepping);
            for (int at = 0; at < stepping.Length; at++)
            {
                BakePiece piece = _pieces[stepping[at]];
                if (piece.Follow(nexts[at], nexts[at].Seconds - piece.State.Seconds))
                {
                    piece.Close();
                }
            }

            _seconds = nexts[0].Seconds;
            Keep(stepping);
            if (_breaking != null)
            {
                Break();
            }

            bool still = false;
            foreach (int index in _alive)
            {
                still = still || !_pieces[index].HasEnded();
            }

            _done = _seconds >= _cap || !still;
            if (_done)
            {
                Finish();
            }
        }

        /// <summary>
        /// Every piece still going at the end closed, and how she ends: gone once every piece
        /// is, aground once every piece is gone or aground, afloat while any lies afloat, else
        /// capped; wholly under at the last piece's going, once every piece has gone.
        /// </summary>
        private void Finish()
        {
            foreach (int index in _alive)
            {
                if (!_pieces[index].HasEnded())
                {
                    _pieces[index].Close();
                }
            }

            bool[] ends = new bool[SinkTimeline.EndCount];
            bool allGone = true;
            foreach (int index in _alive)
            {
                BakePiece piece = _pieces[index];
                ends[(int)piece.End] = true;
                allGone = allGone && piece.GoneAt >= 0.0;
                _goneAt = SimMath.Max(_goneAt, piece.GoneAt);
            }

            if (!allGone)
            {
                _goneAt = -1.0;
            }

            if (ends[(int)SinkTimeline.TimelineEnd.Capped])
            {
                _end = SinkTimeline.TimelineEnd.Capped;
            }
            else if (ends[(int)SinkTimeline.TimelineEnd.Afloat])
            {
                _end = SinkTimeline.TimelineEnd.Afloat;
            }
            else if (ends[(int)SinkTimeline.TimelineEnd.Aground])
            {
                _end = SinkTimeline.TimelineEnd.Aground;
            }
            else
            {
                _end = SinkTimeline.TimelineEnd.Gone;
            }
        }

        /// <summary>
        /// Breaks every piece still going whose hinge has run and holds no more, at the weak spot
        /// it hinged at: its two pieces take its place, aft then fore.
        /// </summary>
        private void Break()
        {
            int[] alive = _alive;
            foreach (int index in alive)
            {
                BakePiece piece = _pieces[index];
                if (piece.HasEnded())
                {
                    continue;
                }

                Vec2 span = new Vec2(_spans[index * 2], _spans[(index * 2) + 1]);
                if (_breaking!.Follow(piece, span, _alive.Length) == -1)
                {
                    continue;
                }

                int at = _pieces.Count;
                double x = _breaking.At(piece.Hinge);
                List<BakePiece> parted = _breaking.Split(piece, span, at);
                piece.Close();
                double cut = parted[1].State.Seconds;
                List<int> now = new List<int>();
                foreach (int other in _alive)
                {
                    if (other != index)
                    {
                        now.Add(other);
                        continue;
                    }

                    now.Add(at);
                    now.Add(at + 1);
                }

                _alive = now.ToArray();
                for (int side = 0; side < 2; side++)
                {
                    _pieces.Add(parted[side]);
                    if (side == 0)
                    {
                        _spans.Add(span.X);
                        _spans.Add(x);
                    }
                    else
                    {
                        _spans.Add(x);
                        _spans.Add(span.Y);
                    }

                    _parents.Add(index);
                    _born.Add(cut);
                }

                for (int side = 0; side < 2; side++)
                {
                    BakePiece child = parted[side];
                    Vec2 childSpan = new Vec2(_spans[(at + side) * 2], _spans[((at + side) * 2) + 1]);
                    child.Note(child.GapsOf(child.State, _breaking.Gaps(child, childSpan, child.State, _alive.Length)));
                }
            }
        }

        /// <summary>
        /// The states some pieces step to next: the step each chooses
        /// (SinkStepper.Advance), all carried by the shortest; or — where that carries the water
        /// past a ceiling, a sill or a threshold not yet reached — the shorter one that lands on
        /// the first of them, its length found by false position on how far from it that piece
        /// stands, every piece stepped by it, the step to try next kept as each chose it.
        /// </summary>
        private FloodState[] Next(int[] stepping)
        {
            FloodState[] nexts = new FloodState[stepping.Length];
            double[] used = new double[stepping.Length];
            double seconds = double.PositiveInfinity;
            for (int at = 0; at < stepping.Length; at++)
            {
                BakePiece piece = _pieces[stepping[at]];
                FloodState next = piece.Stepper.Advance(piece.State);
                nexts[at] = next;
                used[at] = next.Seconds - piece.State.Seconds;
                seconds = SimMath.Min(seconds, used[at]);
            }

            for (int at = 0; at < stepping.Length; at++)
            {
                if (used[at] > seconds)
                {
                    nexts[at] = Stepped(_pieces[stepping[at]], seconds, nexts[at].NextStep);
                }
            }

            double[][] afters = new double[stepping.Length][];
            Vec2 first = new Vec2(1.0, -1.0);
            int landing = -1;
            for (int at = 0; at < stepping.Length; at++)
            {
                BakePiece piece = _pieces[stepping[at]];
                afters[at] = piece.GapsOf(nexts[at], More(stepping[at], nexts[at]));
                Vec2 found = piece.FirstCrossing(afters[at]);
                if (found.X < first.X)
                {
                    first = found;
                    landing = at;
                }
            }

            if (landing == -1)
            {
                for (int at = 0; at < stepping.Length; at++)
                {
                    _pieces[stepping[at]].Note(afters[at]);
                }

                return nexts;
            }

            BakePiece lands = _pieces[stepping[landing]];
            int crossing = (int)first.Y;
            lands.Land(crossing);
            double low = 0.0;
            double lowGap = lands.Gap(crossing);
            double high = seconds;
            double highGap = afters[landing][crossing];
            FloodState landed = nexts[landing];
            double[] gaps = afters[landing];
            double taken = seconds;
            for (int attempt = 0; attempt < LandTries; attempt++)
            {
                taken = low + ((high - low) * lowGap / (lowGap - highGap));
                landed = lands.Stepper.Step(lands.State, taken);
                gaps = lands.GapsOf(landed, More(stepping[landing], landed));
                double gap = gaps[crossing];
                if (SimMath.Abs(gap) <= Reached)
                {
                    break;
                }

                if (gap > 0.0)
                {
                    low = taken;
                    lowGap = gap;
                }
                else
                {
                    high = taken;
                    highGap = gap;
                }
            }

            landed.Above = lands.Stepper.Above(landed);
            landed.NextStep = nexts[landing].NextStep;
            lands.Note(gaps);
            for (int at = 0; at < stepping.Length; at++)
            {
                if (at == landing)
                {
                    nexts[at] = landed;
                    continue;
                }

                BakePiece piece = _pieces[stepping[at]];
                nexts[at] = Stepped(piece, taken, nexts[at].NextStep);
                piece.Note(piece.GapsOf(nexts[at], More(stepping[at], nexts[at])));
            }

            return nexts;
        }

        /// <summary>A piece stepped some seconds, the step to try next given.</summary>
        private static FloodState Stepped(BakePiece piece, double seconds, double nextStep)
        {
            FloodState next = piece.Stepper.Step(piece.State, seconds);
            next.Above = piece.Stepper.Above(next);
            next.NextStep = nextStep;
            return next;
        }

        /// <summary>
        /// The break's gaps for a piece at a state (HullBreak.Gaps): none where
        /// she cannot break.
        /// </summary>
        private double[] More(int index, FloodState at)
        {
            if (_breaking == null)
            {
                return Array.Empty<double>();
            }

            Vec2 span = new Vec2(_spans[index * 2], _spans[(index * 2) + 1]);
            return _breaking.Gaps(_pieces[index], span, at, _alive.Length);
        }

        /// <summary>
        /// Keeps the state every piece stands at now, what passed each opening in the step
        /// some pieces took to it — none, for the first.
        /// </summary>
        private void Keep(int[] stepping)
        {
            _times.Add(_seconds);
            int at = Passed.Count;
            for (int passage = 0; passage < Passages.Count; passage++)
            {
                Passed.Add(0.0);
            }

            foreach (int index in stepping)
            {
                BakePiece piece = _pieces[index];
                while (_passageOf.Count <= index)
                {
                    List<string> names = _pieces[_passageOf.Count].Stepper.OpeningNames();
                    int[] found = new int[names.Count];
                    for (int opening = 0; opening < names.Count; opening++)
                    {
                        found[opening] = Passages.IndexOf(names[opening]);
                    }

                    _passageOf.Add(found);
                }

                int[] whole = _passageOf[index];
                for (int opening = 0; opening < whole.Length; opening++)
                {
                    if (whole[opening] != -1)
                    {
                        Passed[at + whole[opening]] += SimMath.Abs(piece.State.Moved[opening]);
                    }
                }
            }

            _aliveOf.Add(_alive);
            double held = 0.0;
            foreach (int index in _alive)
            {
                BakePiece piece = _pieces[index];
                FloodState state = piece.State;
                foreach (double water in state.Water)
                {
                    held += water;
                }

                _seas.Add(state.Sea);
                _rotations.AddRange(state.Rotation);
                _heads.AddRange(state.Heads);
                _waters.AddRange(state.Water);
                _pockets.AddRange(piece.Pressures);
                _lits.AddRange(state.Lit.Length != 0 ? state.Lit : LitThroughout(state));
            }

            WaterHeld.Add(held);
        }

        /// <summary>
        /// What lights each cell of a state without the failures stage: everything, as
        /// before SH31.
        /// </summary>
        private static byte[] LitThroughout(FloodState state)
        {
            byte[] lit = new byte[state.Water.Length];
            Array.Fill(lit, (byte)ShipPower.Power.Main);
            return lit;
        }

        /// <summary>
        /// The kept numbers of a kind — seas, rotations, heads, waters, pockets —
        /// per leaf: as kept, while she is whole. Her lights are Lits()'s.
        /// </summary>
        private List<double> Kept(int kind)
        {
            if (_pieces.Count == 1)
            {
                switch (kind)
                {
                    case 0:
                        return _seas;
                    case 1:
                        return _rotations;
                    case 2:
                        return _heads;
                    case 3:
                        return _waters;
                    default:
                        return _pockets;
                }
            }

            _leafed = _leafed ?? ByLeaf();
            return _leafed.Numbers[kind];
        }

        /// <summary>
        /// The kept numbers per leaf (Kept): each state's for a leaf those of the piece it was
        /// part of then, its cells found in that piece by name — a cell cut in two by a later
        /// break carries the whole cell's head, water, pocket and light until it is.
        /// </summary>
        private Leafed ByLeaf()
        {
            Leafed made = new Leafed();
            int[] leafPieces = Leaves();

            // Per leaf and piece holding it, where in that piece each of the leaf's cells is.
            Dictionary<long, int[]> places = new Dictionary<long, int[]>();
            int poseAt = 0;
            int cellAt = 0;
            for (int state = 0; state < _times.Count; state++)
            {
                int[] alive = _aliveOf[state];
                int[] starts = new int[alive.Length];
                int cellsFrom = cellAt;
                for (int at = 0; at < alive.Length; at++)
                {
                    starts[at] = cellsFrom;
                    cellsFrom += CellsOf(alive[at]);
                }

                foreach (int leaf in leafPieces)
                {
                    int holder = Holder(alive, leaf);
                    int pose = poseAt + holder;
                    made.Numbers[0].Add(_seas[pose]);
                    made.Numbers[1].AddRange(_rotations.GetRange(pose * 9, 9));
                    long key = ((long)leaf << 32) | (uint)alive[holder];
                    if (!places.TryGetValue(key, out int[]? place))
                    {
                        place = CellsIn(_pieces[leaf], _pieces[alive[holder]]);
                        places.Add(key, place);
                    }

                    for (int cell = 0; cell < CellsOf(leaf); cell++)
                    {
                        int at = starts[holder] + place[cell];
                        made.Numbers[2].Add(_heads[at]);
                        made.Numbers[3].Add(_waters[at]);
                        made.Numbers[4].Add(_pockets[at]);
                        made.Lits.Add(_lits[at]);
                    }
                }

                poseAt += alive.Length;
                cellAt = cellsFrom;
            }

            return made;
        }

        /// <summary>
        /// The place in some pieces alive of the piece holding a leaf: itself, or the piece
        /// it broke from that was standing then.
        /// </summary>
        private int Holder(int[] alive, int leaf)
        {
            for (int at = 0; at < alive.Length; at++)
            {
                int piece = alive[at];
                if (_spans[piece * 2] <= _spans[leaf * 2] && _spans[(leaf * 2) + 1] <= _spans[(piece * 2) + 1])
                {
                    return at;
                }
            }

            return -1;
        }

        /// <summary>Per cell of a leaf, the first cell of a piece of its name; -1 for none.</summary>
        private static int[] CellsIn(BakePiece leaf, BakePiece piece)
        {
            Dictionary<string, int> first = new Dictionary<string, int>();
            for (int cell = 0; cell < piece.State.Water.Length; cell++)
            {
                string named = piece.Stepper.CellName(cell);
                if (!first.ContainsKey(named))
                {
                    first.Add(named, cell);
                }
            }

            int[] found = new int[leaf.State.Water.Length];
            for (int cell = 0; cell < found.Length; cell++)
            {
                found[cell] = first.TryGetValue(leaf.Stepper.CellName(cell), out int at) ? at : -1;
            }

            return found;
        }

        /// <summary>
        /// Whether a boat's side stands high past its list limit under a rotation:
        /// its list's sine, read off her rotation — her up's reach athwartships — past the
        /// limit's, the boat's side up; or she is past her beam ends either way.
        /// </summary>
        public static bool BoatsUseless(double[] rotation, ShipFitting boat)
        {
            double leaning = rotation[7] * boat.Side;
            return -leaning >= Attitude.SineOfDegrees(boat.ListLimitDeg) || rotation[8] < 0.0;
        }

        /// <summary>
        /// Two lists of events, each in the order they happen, as one: where two
        /// fall on the same second, the first's first.
        /// </summary>
        public static List<SinkTimeline.Event> Merged(List<SinkTimeline.Event> first, List<SinkTimeline.Event> second)
        {
            List<SinkTimeline.Event> made = new List<SinkTimeline.Event>();
            int at = 0;
            foreach (SinkTimeline.Event happened in first)
            {
                while (at < second.Count && second[at].Seconds < happened.Seconds)
                {
                    made.Add(second[at]);
                    at += 1;
                }

                made.Add(happened);
            }

            while (at < second.Count)
            {
                made.Add(second[at]);
                at += 1;
            }

            return made;
        }

        /// <summary>The kept numbers per leaf: seas, rotations, heads, waters and pockets, and her lights.</summary>
        private sealed class Leafed
        {
            public readonly List<double>[] Numbers =
            {
                new List<double>(), new List<double>(), new List<double>(), new List<double>(), new List<double>(),
            };

            public readonly List<byte> Lits = new List<byte>();
        }
    }
}
