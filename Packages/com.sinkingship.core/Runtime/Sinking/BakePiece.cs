using System;
using System.Collections.Generic;
using System.Globalization;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// One piece of her hull as the bake follows it (SinkBake): a whole ship is one piece,
    /// a broken one two or three (SH33, HullBreak) — each its own stepper (SinkStepper) over
    /// its own sections, cells, mass and openings, and its own state. Each step it is carried
    /// to brings its events — a cell's first water, a cell full, water first over a low wall
    /// or down a stair, a pocket trapped or let out, a lurch, a side's boats useless, what
    /// gives way, the plunge, the bottom, the piece going — and where a ceiling, a sill or a
    /// threshold comes within a step, how far it stands from each (GapsOf), so the bake lands
    /// a step there. How it ends — gone, afloat, aground — once it does: a piece that has
    /// ended is not stepped again.
    /// </summary>
    public sealed class BakePiece
    {
        /// <summary>
        /// A level this close to a ceiling or a sill, in metres, has reached it: the
        /// timeline's millimetre.
        /// </summary>
        public const double Reached = 1e-3;

        /// <summary>
        /// Less than this many m³ a second of its water changing anywhere, and no door still
        /// moving: the water has stopped coming in — or its pumps lift out what still does
        /// (SH31) — (est.: a litre a second, under 20 t in the bake's whole cap, where sinking
        /// her within it takes hundreds).
        /// </summary>
        public const double Still = 1e-3;

        /// <summary>
        /// Slower than this it lies still: m/s of heave, radians a second of pitch and roll
        /// (est.: a millimetre and a twentieth of a degree in a quarter of an hour).
        /// </summary>
        public const double StillRise = 1e-6;
        public const double StillTurn = 1e-6;

        /// <summary>The cosine of 45°.</summary>
        public const double SqrtHalf = 0.7071067811865476;

        public SinkStepper Stepper;
        public FloodState State;

        /// <summary>Its place among the pieces (SinkTimeline.Spans): 0 for the whole ship.</summary>
        public int Id;
        public SinkTimeline.TimelineEnd End = SinkTimeline.TimelineEnd.Capped;

        /// <summary>The physics second it was wholly under, or -1 for never.</summary>
        public double GoneAt = -1.0;

        /// <summary>Its pockets' pressures at its last state kept (SinkStepper.Pressures).</summary>
        public double[] Pressures;

        /// <summary>The worst its bending came to, a share of its strength — positive hogging — and where.</summary>
        public double Bending = 0.0;
        public double BendingX = 0.0;

        /// <summary>
        /// While a hinge is forming in it (HullBreak): the weak spot's index in her strength, and
        /// the second the hinge began; -1 for none.
        /// </summary>
        public int Hinge = -1;
        public double HingedAt = -1.0;
        private readonly SeaPhysics _sea;
        private List<SinkTimeline.Event> _events = new List<SinkTimeline.Event>();
        private readonly int _cells = 0;
        private readonly byte[] _wet;
        private readonly byte[] _full;
        private readonly List<string> _names;

        /// <summary>Each opening's two sides (SinkStepper.OpeningSides), as they stay.</summary>
        private readonly List<Vec2i> _sides = new List<Vec2i>();
        private readonly byte[] _spilled;
        private readonly double _doorsMoveUntil = 0.0;
        private bool _plunged = false;
        private bool _grounded = false;
        private readonly Lurches _lurches;
        private readonly List<ShipFitting> _boats;
        private readonly byte[] _useless;

        /// <summary>What gives way, with the failures stage on; and its events (Failures).</summary>
        private readonly SinkFailures? _failures;
        private readonly Failures? _failing;

        /// <summary>
        /// Per ceiling and sill — every cell's ceiling, then every opening's sill, then with the
        /// air stage on every cell's highest opening top, then with the failures stage on every
        /// threshold of what can give way (SinkFailures.Gaps) — how far under it the water stood at
        /// the last state, and 1 once it was ever under it by more than Reached; and 1 once a
        /// step has landed on it, or for a sill no step lands on.
        /// </summary>
        private double[] _gaps;
        private readonly byte[] _under;
        private readonly byte[] _landed;

        /// <summary>
        /// The piece of an id the bake follows with a stepper under the sea,
        /// from a state — its state at the hit, or as a break left it — its gaps from there
        /// with more of the break's after its own (HullBreak.Gaps).
        /// </summary>
        public BakePiece(SinkStepper pieceStepper, SeaPhysics sea, FloodState from, int pieceId, double[]? more = null)
        {
            more = more ?? Array.Empty<double>();
            Stepper = pieceStepper;
            _sea = sea;
            State = from;
            Id = pieceId;
            _failures = Stepper.Failures();
            _cells = State.Water.Length;
            Pressures = Stepper.Pressures(State);
            _wet = new byte[_cells];
            _full = new byte[_cells];
            for (int cell = 0; cell < _cells; cell++)
            {
                _wet[cell] = State.Heads[cell] >= Stepper.FloorOf(cell) + SinkTimeline.FirstWater ? (byte)1 : (byte)0;
            }

            _names = Stepper.OpeningNames();
            for (int index = 0; index < _names.Count; index++)
            {
                _sides.Add(Stepper.OpeningSides(index));
            }

            _spilled = new byte[_names.Count];
            _gaps = GapsOf(State, more);
            _under = new byte[_gaps.Length];
            _landed = new byte[_gaps.Length];

            // Water passing any other kind of opening is never news — as though it had spilled
            // — and no step lands on its sill: only the timeline's events are landed on. One shut
            // until it fails is news as it gives way.
            for (int index = 0; index < _names.Count; index++)
            {
                bool watched = _failures != null && _failures.Watches(index);
                if (!Spills(Stepper.OpeningKind(index)) || watched || State.Opened[index] > 0.0)
                {
                    _spilled[index] = 1;
                    _landed[_cells + index] = 1;
                }
            }

            NoteUnder();
            _doorsMoveUntil = Stepper.LastDoor();
            _lurches = new Lurches(sea);
            _boats = Stepper.Lifeboats();
            _useless = new byte[_boats.Count];
            for (int boat = 0; boat < _boats.Count; boat++)
            {
                _useless[boat] = SinkBake.BoatsUseless(State.Rotation, _boats[boat]) ? (byte)1 : (byte)0;
            }

            if (_failures != null)
            {
                _failing = new Failures(Stepper, sea);
            }
        }

        /// <summary>
        /// Takes what a parent — the piece it broke from — had announced, by name, as
        /// announced here too: a cell's first water and its being full, water first over a sill,
        /// the plunge, the bottom, a side's boats, the hull's creak. A break is no news of those.
        /// </summary>
        public void CarryNews(BakePiece parent)
        {
            for (int cell = 0; cell < _cells; cell++)
            {
                string named = Stepper.CellName(cell);
                for (int other = 0; other < parent._cells; other++)
                {
                    if (parent.Stepper.CellName(other) == named)
                    {
                        _wet[cell] = parent._wet[other];
                        _full[cell] = parent._full[other];
                    }
                }
            }

            for (int index = 0; index < _names.Count; index++)
            {
                int was = parent._names.IndexOf(_names[index]);
                if (was != -1 && parent._spilled[was] == 1)
                {
                    _spilled[index] = 1;
                    _landed[_cells + index] = 1;
                }
            }

            _plunged = parent._plunged;
            _grounded = parent._grounded;
            for (int boat = 0; boat < _boats.Count; boat++)
            {
                int was = parent._boats.IndexOf(_boats[boat]);
                if (was != -1)
                {
                    _useless[boat] = parent._useless[was];
                }
            }

            if (_failing != null && parent._failing != null)
            {
                _failing.Creaked = parent._failing.Creaked;
            }
        }

        /// <summary>Whether it has ended: it is not stepped again.</summary>
        public bool HasEnded()
        {
            return End != SinkTimeline.TimelineEnd.Capped;
        }

        /// <summary>
        /// Its events, in the order they happen — its lurches' and failures' merged in once it
        /// has ended or the bake is over (Close).
        /// </summary>
        public List<SinkTimeline.Event> Events()
        {
            return _events;
        }

        /// <summary>
        /// How far under each ceiling and sill of its own a step lands on the water of
        /// a state stands, the stepper turned to its attitude: the water a cell still has
        /// room for, over its average surface — not a full cell's push, which stands over its
        /// ceiling —; the higher of an opening's two sides — the sea's, outside — under its sill;
        /// then more, the break's (HullBreak.Gaps).
        /// </summary>
        public double[] GapsOf(FloodState at, double[]? more = null)
        {
            more = more ?? Array.Empty<double>();

            // Made at its length and filled in place, the failures' too: this runs at every step,
            // and several times over where a step lands.
            int failing = _failures != null ? _failures.GapCount() : 0;
            double[] gaps = new double[_cells + _names.Count + (_sea.Air ? _cells : 0) + failing + more.Length];
            int put = 0;

            // Room() and the sills, the stepper's arrays read once: this runs at every step.
            double[] floors = Stepper.Floors();
            double[] ceilings = Stepper.Ceilings();
            double[] capacities = Stepper.Capacities();
            double[] sills = Stepper.Sills();
            double[] water = at.Water;
            double[] heads = at.Heads;
            for (int cell = 0; cell < _cells; cell++)
            {
                double full = capacities[cell];
                gaps[put] = (full - water[cell]) * (ceilings[cell] - floors[cell]) / full;
                put++;
            }

            for (int index = 0; index < _names.Count; index++)
            {
                Vec2i sides = _sides[index];
                double first = sides.X == SinkStepper.Outside ? at.Sea : heads[sides.X];
                double second = sides.Y == SinkStepper.Outside ? at.Sea : heads[sides.Y];
                gaps[put] = sills[index] - SimMath.Max(first, second);
                put++;
            }

            if (_sea.Air)
            {
                for (int cell = 0; cell < _cells; cell++)
                {
                    gaps[put] = Stepper.HighestTop(cell) - at.Heads[cell];
                    put++;
                }
            }

            if (_failures != null)
            {
                _failures.GapsInto(at, Stepper, gaps, put);
                put += failing;
            }

            Array.Copy(more, 0, gaps, put, more.Length);
            return gaps;
        }

        /// <summary>
        /// How high some water short of full leaves a cell, over its average surface
        /// at the attitude last turned to; under 0 past full.
        /// </summary>
        public double Room(int cell, double water)
        {
            double full = Stepper.CapacityOf(cell);
            return (full - water) * (Stepper.CeilingOf(cell) - Stepper.FloorOf(cell)) / full;
        }

        /// <summary>
        /// The first ceiling or sill some gaps — its gaps after a step — carry the water
        /// past, not yet reached or landed on, as the share of the step that reaches it, then
        /// its index; infinity and -1 for none.
        /// </summary>
        public Vec2 FirstCrossing(double[] after)
        {
            int first = -1;
            double share = double.PositiveInfinity;
            for (int crossing = 0; crossing < _gaps.Length; crossing++)
            {
                double gap = _gaps[crossing];
                if (_landed[crossing] == 1 || gap <= Reached || after[crossing] >= -Reached)
                {
                    continue;
                }

                double at = gap / (gap - after[crossing]);
                if (at < share)
                {
                    share = at;
                    first = crossing;
                }
            }

            return new Vec2(share, first);
        }

        /// <summary>The gap a crossing stood at, before the step.</summary>
        public double Gap(int crossing)
        {
            return _gaps[crossing];
        }

        /// <summary>A step is landing on a crossing: none lands there again.</summary>
        public void Land(int crossing)
        {
            _landed[crossing] = 1;
        }

        /// <summary>
        /// Takes some gaps as where the water now stands from each ceiling and sill, and
        /// marks each it now stands clearly under: one it then reaches, it reached from below.
        /// </summary>
        public void Note(double[] gaps)
        {
            _gaps = gaps;
            NoteUnder();
        }

        public void NoteUnder()
        {
            for (int crossing = 0; crossing < _gaps.Length; crossing++)
            {
                if (_gaps[crossing] > Reached)
                {
                    _under[crossing] = 1;
                }
            }
        }

        /// <summary>
        /// Carries it to the next state, some seconds after its state, and keeps the events the
        /// step brought; whether it ended there.
        /// </summary>
        public bool Follow(FloodState next, double seconds)
        {
            FloodState before = State;
            State = next;
            double[] held = Pressures;
            Pressures = Stepper.Pressures(next);
            double at = next.Seconds;
            for (int index = 0; index < _names.Count; index++)
            {
                double moved = SimMath.Abs(next.Moved[index]);
                bool reached = _under[_cells + index] == 1 && _gaps[_cells + index] <= Reached;
                if (_spilled[index] == 0 && (moved > 0.0 || reached))
                {
                    _spilled[index] = 1;
                    AddOwn(SinkTimeline.EventKind.Spilling, _names[index], at);
                }
            }

            for (int cell = 0; cell < _cells; cell++)
            {
                double head = next.Heads[cell];
                if (_wet[cell] == 0 && head >= Stepper.FloorOf(cell) + SinkTimeline.FirstWater)
                {
                    _wet[cell] = 1;
                    AddOwn(SinkTimeline.EventKind.Flooding, Stepper.CellName(cell), at);
                }

                if (_full[cell] == 0 && _gaps[cell] <= Reached)
                {
                    _full[cell] = 1;
                    AddOwn(SinkTimeline.EventKind.Full, Stepper.CellName(cell), at);
                }

                // A pocket at the state before this one, and at this one.
                bool had = held[cell] > 0.0;
                bool holds = Pressures[cell] > 0.0;
                if (holds && !had)
                {
                    AddOwn(SinkTimeline.EventKind.Trapped, Stepper.CellName(cell), at);
                }
                else if (had && next.Air[cell] < 0.0)
                {
                    AddOwn(SinkTimeline.EventKind.Vented, Stepper.CellName(cell), at);
                }
            }

            _lurches.Follow(before, next, seconds);
            for (int boat = 0; boat < _boats.Count; boat++)
            {
                if (_useless[boat] == 0 && SinkBake.BoatsUseless(next.Rotation, _boats[boat]))
                {
                    // A side is news once: when the first of its boats goes.
                    if (!SideUseless(_boats[boat].Side))
                    {
                        string side = _boats[boat].Side == 1 ? "starboard" : "port";
                        AddOwn(SinkTimeline.EventKind.BoatsUseless, side, at);
                    }

                    _useless[boat] = 1;
                }
            }

            if (_failing != null)
            {
                _failures!.Measure(next);
                _failing.Follow(before, next);
                if (SimMath.Abs(next.Bending) > SimMath.Abs(Bending))
                {
                    Bending = next.Bending;
                    BendingX = next.BendingX;
                }
            }

            if (next.Sea > SinkTimeline.MainDeck && !_plunged)
            {
                _plunged = true;
                AddOwn(SinkTimeline.EventKind.Plunging, Named(), at);
            }

            double above = next.Above;
            bool grounded = Stepper.Grounded(next);
            if (grounded && !_grounded)
            {
                _grounded = true;
                AddOwn(SinkTimeline.EventKind.Grounded, Named(), at);
            }

            if (GoneAt < 0.0 && above < 0.0)
            {
                GoneAt = at;
                AddOwn(SinkTimeline.EventKind.Gone, Named(), at);
            }

            if (GoneAt >= 0.0 && (-above >= _sea.GoneDepth || (above < 0.0 && grounded)))
            {
                End = SinkTimeline.TimelineEnd.Gone;
            }
            else if (GoneAt < 0.0 && Changed(before, next) < Still * seconds && at >= _doorsMoveUntil)
            {
                // Upside down she floats on air still leaking: followed on, to whether it lets
                // her go under within the cap (§5b.1).
                if (LiesStill(next) && (grounded || next.Rotation[4] > 0.0))
                {
                    End = grounded ? SinkTimeline.TimelineEnd.Aground : SinkTimeline.TimelineEnd.Afloat;
                }
            }

            return HasEnded();
        }

        /// <summary>
        /// It is over, by its end or the bake's: still capped and on the bottom, it is aground;
        /// its lurch under way ends, and its lurches' and failures' events join its own.
        /// </summary>
        public void Close()
        {
            if (End == SinkTimeline.TimelineEnd.Capped && Stepper.Grounded(State))
            {
                End = SinkTimeline.TimelineEnd.Aground;
            }

            _lurches.Close(State);
            _events = SinkBake.Merged(_events, Owned(_lurches.Events));
            if (_failing != null)
            {
                _events = SinkBake.Merged(_events, Owned(_failing.Events));
            }
        }

        /// <summary>Some events, each marked as this piece's.</summary>
        private List<SinkTimeline.Event> Owned(List<SinkTimeline.Event> found)
        {
            foreach (SinkTimeline.Event happened in found)
            {
                happened.Piece = Id;
            }

            return found;
        }

        /// <summary>
        /// Adds an event of its own — one the bake does not merge in later — of a kind
        /// naming something at a second.
        /// </summary>
        private void AddOwn(SinkTimeline.EventKind kind, string named, double at)
        {
            SinkTimeline.Event happened = new SinkTimeline.Event(at, kind, named);
            happened.Piece = Id;
            _events.Add(happened);
        }

        /// <summary>Whether a boat on a side (ShipFitting.Side) has already gone useless.</summary>
        private bool SideUseless(int side)
        {
            for (int boat = 0; boat < _boats.Count; boat++)
            {
                if (_useless[boat] == 1 && _boats[boat].Side == side)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// What an event of the whole of it names: nothing for the whole ship; a piece she broke
        /// into, by its number.
        /// </summary>
        private string Named()
        {
            return Id == 0 ? "" : "piece " + Id.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Adds an event, from the break, after every one at or before its second.</summary>
        public void Add(SinkTimeline.Event happened)
        {
            happened.Piece = Id;
            int at = _events.Count;
            while (at > 0 && _events[at - 1].Seconds > happened.Seconds)
            {
                at -= 1;
            }

            _events.Insert(at, happened);
        }

        /// <summary>
        /// How much water a later state's cells hold more or less than an earlier one's, all of
        /// them together, in m³.
        /// </summary>
        private double Changed(FloodState before, FloodState after)
        {
            double changed = 0.0;
            for (int cell = 0; cell < _cells; cell++)
            {
                changed += SimMath.Abs(after.Water[cell] - before.Water[cell]);
            }

            return changed;
        }

        /// <summary>
        /// Whether a state lies still: neither rising nor falling, pitching nor rolling, nor
        /// standing unstable.
        /// </summary>
        private static bool LiesStill(FloodState at)
        {
            return SimMath.Abs(at.HeaveRate) < StillRise
                && SimMath.Abs(at.PitchRate) < StillTurn
                && SimMath.Abs(at.RollRate) < StillTurn
                && at.RollStiffness >= 0.0;
        }

        /// <summary>
        /// Whether water first passing an opening of a kind is news: over a low wall,
        /// down a stair or a hatch, through a doorway between cells.
        /// </summary>
        private static bool Spills(ShipOpening.OpeningKind kind)
        {
            return kind == ShipOpening.OpeningKind.OverWall
                || kind == ShipOpening.OpeningKind.Stairwell
                || kind == ShipOpening.OpeningKind.Hatch;
        }

        /// <summary>
        /// The lurch rule (§5b.4), followed step by step: a lurch while her list changes faster
        /// than lurch_rate_deg a second, the list it swings her by added up over it; warned at
        /// its precursor — the last time she lost her stability since the lurch before — and
        /// never less than lurch_warning seconds ahead, which is where the bake places the
        /// warning when the precursor comes later or never. Stood further on end than she is
        /// level along her length — past 45° of trim — she has no list to speak of: a roll then
        /// is no lurch.
        /// </summary>
        public sealed class Lurches
        {
            public List<SinkTimeline.Event> Events = new List<SinkTimeline.Event>();
            private readonly double _rate;
            private readonly double _warning;

            /// <summary>
            /// The second she last lost her stability, -1 for not since the last lurch; and the
            /// lurch under way: its first second, and the list it has swung her by, in radians,
            /// or -1 for none.
            /// </summary>
            private double _lostAt = -1.0;
            private double _from = -1.0;
            private double _swung = 0.0;

            public Lurches(SeaPhysics sea)
            {
                _rate = sea.LurchRateDeg * SimMath.Pi / 180.0;
                _warning = sea.LurchWarning;
            }

            /// <summary>Follows the step from one state to the next, some seconds long.</summary>
            public void Follow(FloodState before, FloodState after, double seconds)
            {
                if (after.RollStiffness < 0.0 && before.RollStiffness >= 0.0)
                {
                    _lostAt = after.Seconds;
                }

                bool fast = SimMath.Abs(after.RollRate) > _rate && SimMath.Abs(after.Rotation[0]) > SqrtHalf;
                if (fast)
                {
                    if (_from < 0.0)
                    {
                        _from = before.Seconds;
                        _swung = 0.0;
                    }

                    _swung += after.RollRate * seconds;
                }
                else if (_from >= 0.0)
                {
                    Close(after);
                }
            }

            /// <summary>
            /// Ends the lurch under way, if any, at a state: its warning first, then the
            /// lurch, which carries the second it was warned at.
            /// </summary>
            public void Close(FloodState at)
            {
                if (_from < 0.0)
                {
                    return;
                }

                double warned = _from - _warning;
                if (_lostAt >= 0.0 && _lostAt < warned)
                {
                    warned = _lostAt;
                }

                warned = SimMath.Max(warned, 0.0);
                double heel = _swung * 180.0 / SimMath.Pi;
                Events.Add(new SinkTimeline.Event(warned, SinkTimeline.EventKind.Lurching, "", heel));
                SinkTimeline.Event lurch = new SinkTimeline.Event(
                    _from, SinkTimeline.EventKind.Lurched, "", heel, at.Seconds - _from);
                lurch.Warned = warned;
                Events.Add(lurch);
                _from = -1.0;
                _lostAt = -1.0;
            }
        }

        /// <summary>
        /// What gives way (SinkFailures), followed step by step: an opening or a wall's panel
        /// starting to leak, and giving way; a funnel's fall, warned at its creak — the last time
        /// it began to creak while it stood, creak_share of the way to a limit of its stays — and
        /// never less than fall_warning seconds ahead, the bake placing the warning where the
        /// creak comes later or never; her generator stopping and running again, and her going
        /// dark; a cell's water reaching its lamps; and her hull creaking once its bending passes
        /// stressed_share of its strength.
        /// </summary>
        public sealed class Failures
        {
            public List<SinkTimeline.Event> Events = new List<SinkTimeline.Event>();
            private readonly SinkStepper _stepper;
            private readonly FunnelStays _funnels;
            private readonly ShipPower _power;
            private readonly string _generator;

            /// <summary>Whether her hull has creaked.</summary>
            public bool Creaked = false;
            private readonly double _warning;
            private readonly double _stressed;

            /// <summary>Per funnel, the second it last began to creak while standing, or -1 for not now.</summary>
            private readonly double[] _creakAt;

            public Failures(SinkStepper stepper, SeaPhysics sea)
            {
                _stepper = stepper;
                _funnels = stepper.Failures()!.Funnels();
                _power = stepper.Failures()!.Power();
                ShipFitting? generator = _power.Generator();
                _generator = generator != null ? generator.Name : "";
                _warning = sea.FallWarning;
                _stressed = sea.StressedShare;
                _creakAt = new double[_funnels.Fittings().Count];
                Array.Fill(_creakAt, -1.0);
            }

            /// <summary>Follows the step from one state to the next.</summary>
            public void Follow(FloodState before, FloodState after)
            {
                double at = after.Seconds;
                List<string> names = _stepper.OpeningNames();
                for (int index = 0; index < names.Count; index++)
                {
                    double opened = after.Opened[index];
                    if (opened == before.Opened[index])
                    {
                        continue;
                    }

                    SinkTimeline.EventKind kind = SinkTimeline.EventKind.GaveWay;
                    if (opened < SinkFailures.GaveWay)
                    {
                        kind = SinkTimeline.EventKind.Leaking;
                    }

                    Add(new SinkTimeline.Event(at, kind, names[index]));
                }

                for (int funnel = 0; funnel < _creakAt.Length; funnel++)
                {
                    if (before.Fallen[funnel] == 0 && after.Fallen[funnel] == 1)
                    {
                        Fall(funnel, after);
                    }
                    else if (after.Fallen[funnel] == 0 && _funnels.Strained(after, funnel))
                    {
                        if (_creakAt[funnel] < 0.0)
                        {
                            _creakAt[funnel] = at;
                        }
                    }
                    else
                    {
                        _creakAt[funnel] = -1.0;
                    }
                }

                const int main = (int)ShipPower.Power.Main;
                const int dark = (int)ShipPower.Power.Dark;
                if (before.Power == main && after.Power != main)
                {
                    Add(new SinkTimeline.Event(at, SinkTimeline.EventKind.PowerLost, _generator));
                }
                else if (before.Power != main && after.Power == main)
                {
                    Add(new SinkTimeline.Event(at, SinkTimeline.EventKind.PowerBack, _generator));
                }

                if (before.Power != dark && after.Power == dark)
                {
                    Add(new SinkTimeline.Event(at, SinkTimeline.EventKind.LightsOut, ""));
                }

                Shorts(before, after);
                if (!Creaked && SimMath.Abs(after.Bending) >= _stressed)
                {
                    Creaked = true;
                    Add(new SinkTimeline.Event(at, SinkTimeline.EventKind.HullStressed, "", after.Bending));
                }
            }

            /// <summary>
            /// Each cell whose lamps the step from one state to the next reached: its
            /// short, where along the step its water's gap to them closed, read straight between
            /// the two — no step lands on a lamp (ShipPower.LampGaps), so the step is never cut
            /// for it.
            /// </summary>
            private void Shorts(FloodState before, FloodState after)
            {
                double[] gapsBefore = Array.Empty<double>();
                double[] gapsAfter = Array.Empty<double>();
                double seconds = after.Seconds - before.Seconds;
                for (int cell = 0; cell < after.Shorted.Length; cell++)
                {
                    if (before.Shorted[cell] == 1 || after.Shorted[cell] == 0)
                    {
                        continue;
                    }

                    if (gapsBefore.Length == 0)
                    {
                        gapsBefore = _power.LampGaps(before);
                        gapsAfter = _power.LampGaps(after);
                    }

                    double was = gapsBefore[cell];
                    double share = 1.0;
                    if (was > gapsAfter[cell])
                    {
                        share = SimMath.Clamp(was / (was - gapsAfter[cell]), 0.0, 1.0);
                    }

                    double at = before.Seconds + (seconds * share);
                    Add(new SinkTimeline.Event(at, SinkTimeline.EventKind.Shorted, _stepper.CellName(cell)));
                }
            }

            /// <summary>
            /// A funnel let go at a state: its creak, then its fall, along the
            /// world's down there, as long as it takes.
            /// </summary>
            private void Fall(int funnel, FloodState state)
            {
                ShipFitting fitting = _funnels.Fittings()[funnel];
                double at = state.Seconds;
                double warned = at - _warning;
                if (_creakAt[funnel] >= 0.0 && _creakAt[funnel] < warned)
                {
                    warned = _creakAt[funnel];
                }

                warned = SimMath.Max(warned, 0.0);
                Vec2 toward = FunnelStays.Toward(state);
                SinkTimeline.Event creak = new SinkTimeline.Event(
                    warned, SinkTimeline.EventKind.FunnelStraining, fitting.Name, 0.0, at - warned);
                creak.Along = toward;
                Add(creak);
                SinkTimeline.Event falling = new SinkTimeline.Event(
                    at, SinkTimeline.EventKind.FunnelFalling, fitting.Name, 0.0, fitting.FallTime);
                falling.Warned = warned;
                falling.Along = toward;
                Add(falling);
                _creakAt[funnel] = -1.0;
            }

            /// <summary>Adds an event after every one at or before its second.</summary>
            private void Add(SinkTimeline.Event happened)
            {
                int at = Events.Count;
                while (at > 0 && Events[at - 1].Seconds > happened.Seconds)
                {
                    at -= 1;
                }

                Events.Insert(at, happened);
            }
        }
    }
}
