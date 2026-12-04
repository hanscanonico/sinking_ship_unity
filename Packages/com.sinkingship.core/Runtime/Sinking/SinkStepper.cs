using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The one physics of the sinking (§5b.1, D7, D13): state in, state out — a FloodState
    /// and a step of simulated seconds give the next FloodState, from her structure, what
    /// the hit did to it and the sea's constants. Only the bake calls it; nothing else
    /// moves water. SH26 builds its flooding and heave: water moves between cells, and
    /// between a cell and the sea, through every opening that is open, under water on both
    /// sides (an orifice), over a bottom edge (a weir) or falling through a hole in a floor;
    /// each transfer is capped at what levels its two sides, the openings swept in a fixed
    /// order that turns round every step, so nothing sloshes (R22); a cell too stiff for the
    /// step — a full one, whose only surface is the thin one over its ceiling, or one whose
    /// openings would empty or fill it many times over within it — has its head solved for
    /// the step instead, one backward step of its level, so the push of the water behind a
    /// chain of full cells passes straight through it whatever the step's length, and where
    /// that solve does not close the cells go back to the capped sweep; the sea is an
    /// account, so water is never made or lost, and no cell gives more than it holds. With
    /// the attitude stage on (SH27) she heaves, pitches and rolls under her water's weight
    /// (ShipMotion), each cell's water level with the world (TiltedBox) and every opening's
    /// corners turned into world heights each step; without it she settles level to where
    /// her lift is her weight, or goes down once no height of the sea holds her. She chooses
    /// her own step (Advance). With the air stage on (SH29) a cell whose air is trapped
    /// (SinkAir) pushes back on the water coming in by its pocket's pressure, and its head is
    /// always solved for the step, as a stiff cell's is. With the failures stage on (SH31)
    /// what can give way is shut until it does, and each step ends failing what it brought
    /// to a threshold (SinkFailures). Only +, −, ×, ÷ and square roots on 64-bit floats run
    /// here (D4, R21). Ship-local metres, seconds; heights along the world's up from her
    /// origin, as the sea's (Hydrostatics.Sea).
    /// The Godot game's extension (SinkNative), every branch on it, _turn_natively and the
    /// boxes' following of the turn (TiltedBox.Turning) are not here: this is the path they
    /// stood in for. The class is open, as the Godot game's is, to the test that puts a solve
    /// of its own in SolveTogether's place.
    /// </summary>
    public class SinkStepper
    {
        /// <summary>The other side of an opening to the sea or the sky: the water outside her.</summary>
        public const int Outside = -1;

        /// <summary>
        /// A cell is stiff (HoldStiff) when its wet openings, at the head across each but no
        /// more than StiffHead, would pass more in the step than StiffHead of its surface holds
        /// or than it has room for, and some opening has more than StillHead across it; or when
        /// it stands within the step's rise, at least OpeningFlow.LevelHead, of a sill it spills
        /// over, dry beyond, which the turning sweep would feed only every other step (#632). Metres.
        /// </summary>
        public const double StiffHead = 1.0;
        public const double StillHead = 5e-3;

        /// <summary>
        /// A held head is solved until the step's water on it is out by no more than
        /// SurplusTolerance m³ — a slip that stays in that cell's own water, never lost: cells
        /// held together by Newton's method in at most NewtonTries tries, each step halved at
        /// most Halvings times, slopes measured over Nudge metres; one alone by false position, to
        /// HeadTolerance metres in at most Tries tries, first Reach metres out where its slope
        /// cannot say how far.
        /// </summary>
        public const double SurplusTolerance = 1e-2;
        public const int NewtonTries = 25;
        public const int Halvings = 12;
        public const double Nudge = 1e-7;
        public const double HeadTolerance = 1e-9;
        public const int Tries = 60;
        public const double Reach = 1e-3;

        /// <summary>How many times cells held together whose solve stalls are solved alone in turn.</summary>
        public const int InTurn = 20;

        private readonly SeaPhysics _sea;
        private readonly LevelHull _hull;

        /// <summary>
        /// Her own weight as a volume of sea, the sea's height up her at rest with no water in
        /// her, and her waterplane there: what a hull going down drags through the water.
        /// </summary>
        private readonly double _ownVolume;
        private readonly double _rest;
        private readonly double _plan;

        /// <summary>Her motion, with the attitude stage on; null without it.</summary>
        private readonly ShipMotion? _motion;

        /// <summary>
        /// Per cell: its water at any attitude, and at the attitude last turned to its floor
        /// and ceiling — its lowest and highest corner — and how much water raises its level a
        /// metre, on average up it, while it has a surface.
        /// </summary>
        private readonly string[] _cellNames;
        protected readonly List<TiltedBox> _boxes = new List<TiltedBox>();
        private readonly double[] _floor;
        private readonly double[] _ceiling;
        private readonly double[] _area;
        private readonly double[] _capacity;

        /// <summary>The rotation her cells and openings were last turned to.</summary>
        private double[] _turned = Array.Empty<double>();

        /// <summary>
        /// Per opening water can pass, as SinkOpenings compiled them: its name and kind, its
        /// sides (a hole in a floor's first side is the one under it), whether it is a hole in a
        /// floor, its middle and its half extents along x, y and z, the area water passes
        /// through, and the seconds it takes to shut from the hit — 0 for one that stays as it
        /// is; and at the attitude last turned to, its bottom and top, and its width (a wall's:
        /// its area over its height) or area (a floor's).
        /// </summary>
        private readonly List<string> _names;
        private readonly int[] _kinds;
        private readonly int[] _first;
        private readonly int[] _second;
        protected readonly byte[] _inFloor;
        private readonly double[] _middle;
        private readonly double[] _half;
        private readonly double[] _flowArea;
        private readonly double[] _bottom;
        private readonly double[] _top;
        private readonly double[] _size;
        private readonly double[] _shutTime;

        /// <summary>
        /// Per cell, the openings that touch it, by index; and, within a step, 1 where it is a
        /// stiff cell whose head is held, as the sea's is, at the height solved for the step.
        /// And per cell every opening with it for a side, open or shut, by index: what Touch
        /// sorts each time an opening gives way.
        /// </summary>
        private readonly int[][] _touching;
        protected readonly byte[] _held;
        private readonly int[][] _sided;

        /// <summary>Her lifeboats, in her fittings' order (§5b.1, step 10 of the physics: fittings).</summary>
        private readonly List<ShipFitting> _lifeboats = new List<ShipFitting>();

        /// <summary>Her cells' air (§5b.1, step 5 of the physics).</summary>
        protected readonly SinkAir _air;

        /// <summary>What the sea brings over her open wells' edges (ShippedWater).</summary>
        protected readonly ShippedWater _shipped;

        /// <summary>
        /// What gives way, with the failures stage on; and how far each opening's failure has
        /// opened it in the step begun (FloodState.Opened).
        /// </summary>
        private readonly SinkFailures? _failures;
        private double[] _opened;

        /// <summary>
        /// Within a solve together (SolveTogether), per opening, twice — the flow at the heads
        /// the solve stands at, and at one nudged — what it passed, the two sides' heads it passed
        /// that at and the solve it was worked out in, and which of the two was asked last: a flow
        /// asked again in that solve at the same two heads, neither side sharing a pocket with
        /// another cell, is that flow to the last bit (Transfer); and the solve under way, or 0.
        /// </summary>
        private readonly double[] _flows;
        private readonly double[] _flowFrom;
        private readonly double[] _flowTo;
        private readonly int[] _flowSolve;
        private readonly byte[] _flowLast;
        private int _solves = 0;
        private int _solving = 0;

        /// <summary>
        /// What a solve together works in (Newton), kept from one to the next, each as long as
        /// the most cells held together has asked: the slopes, a row of them per held cell; the
        /// surpluses it stands at and those it tries; the values and the change the slopes are
        /// solved for in place (LinearSystem.Solve) and a place per column that solve works in;
        /// each held cell's head where the change is tried from; and per cell of hers its row,
        /// -1 for one not held. Nothing a solve finds is kept in them past it.
        /// </summary>
        private double[] _slopes = Array.Empty<double>();
        private double[] _surplus = Array.Empty<double>();
        private double[] _tried = Array.Empty<double>();
        private double[] _values = Array.Empty<double>();
        private double[] _change = Array.Empty<double>();
        private int[] _filled = Array.Empty<int>();
        private double[] _started = Array.Empty<double>();
        private readonly int[] _rows;

        /// <summary>
        /// Within a solve together (Newton), per opening, what it passes at the heads the solve
        /// stands at, at the heads it tries, and with the one held cell whose slopes are measured
        /// nudged — each as the surpluses found it (Surplus) — and the pass of surpluses that last
        /// worked it out, and the pass under way: a flow both its sides ask in one pass is worked
        /// out once, and the slopes read the flows the surpluses found rather than asking again.
        /// </summary>
        private readonly double[] _atStanding;
        private readonly double[] _atTried;
        private readonly double[] _atNudged;
        private readonly int[] _flowPass;
        private int _pass = 0;

        /// <summary>
        /// In the step under way: each opening's share open (ShareOut) and the second it was
        /// worked out for; 1 for each cell whose water a pocket holds (SinkAir.Holding); and 1
        /// for each cell whose push hangs on its own head alone (SinkAir.Alone).
        /// </summary>
        protected readonly double[] _shares;
        private double _sharesAt = double.NaN;
        private byte[] _holding = Array.Empty<byte>();
        private byte[] _alone = Array.Empty<byte>();
        private readonly double _g;
        private readonly double _discharge;

        /// <summary>
        /// What a step works in, kept from one to the next: the heads a held cell's openings
        /// pass at and the order the sweep takes the openings in (Sweep), and two cells' floors
        /// and ceilings as their common level is sought (Levelling).
        /// </summary>
        private readonly double[] _solved;
        private readonly List<int> _order = new List<int>();
        private readonly double[] _breaks = new double[4];

        /// <summary>The laws an opening passes water by.</summary>
        private readonly OpeningFlow _law;

        /// <summary>
        /// The physics of a structure after a hit that did damage — its gash, the
        /// doors it jammed and the openings it found left open — under the sea's constants.
        /// </summary>
        public SinkStepper(ShipStructure structure, HitDamage damage, SeaPhysics sea)
        {
            _sea = sea;
            _g = sea.Gravity;
            _discharge = sea.Discharge;
            _law = new OpeningFlow(sea);
            _hull = new LevelHull(structure.Sections);
            _ownVolume = structure.TotalMass() / sea.SeaDensity;
            _rest = _hull.HeightOf(_ownVolume);
            _plan = _hull.Waterplane(_rest);
            _air = new SinkAir(sea);
            _shipped = new ShippedWater(structure, damage.WaveHeight, sea);
            if (sea.Attitude)
            {
                _motion = new ShipMotion(structure, sea, _rest, damage.SeaDepth);
            }

            int cells = structure.Cells.Count;
            _cellNames = new string[cells];
            _capacity = new double[cells];
            for (int cell = 0; cell < cells; cell++)
            {
                TiltedBox box = TiltedBox.Of(structure.Cells[cell], sea);
                _cellNames[cell] = structure.Cells[cell].Name;
                _capacity[cell] = box.Capacity();
                _boxes.Add(box);
                _air.AddCell(box, box.Capacity(), structure.Cells[cell].LeakArea);
            }

            _floor = new double[cells];
            _ceiling = new double[cells];
            _area = new double[cells];
            List<ShipOpening> openings = new List<ShipOpening>(structure.Openings);
            openings.AddRange(damage.Openings);
            if (sea.Failures)
            {
                _failures = new SinkFailures(structure, damage, sea, _motion, _air);
            }

            SinkOpenings compiled = new SinkOpenings();
            foreach (ShipOpening opening in openings)
            {
                if (opening.Starts == ShipOpening.OpeningStart.Shut && !damage.LeftOpen.Contains(opening.Name))
                {
                    continue;
                }

                compiled.Add(structure, opening, damage, _air, _failures);
            }

            if (_failures != null)
            {
                // Shut until they fail: after every other opening, so those keep their order.
                foreach (ShipOpening opening in SinkFailures.Shut(structure, damage))
                {
                    compiled.Add(structure, opening, damage, _air, _failures, true);
                }
            }

            _names = compiled.Names;
            _kinds = compiled.Kinds.ToArray();
            _first = compiled.First.ToArray();
            _second = compiled.Second.ToArray();
            _inFloor = compiled.InFloor.ToArray();
            _middle = compiled.Middle.ToArray();
            _half = compiled.Half.ToArray();
            _flowArea = compiled.FlowArea.ToArray();
            _shutTime = compiled.ShutTime.ToArray();
            int count = _names.Count;
            _bottom = new double[count];
            _top = new double[count];
            _size = new double[count];
            _touching = new int[cells][];
            _opened = new double[count];
            _flows = new double[count * 2];
            _flowFrom = new double[count * 2];
            _flowTo = new double[count * 2];
            _flowSolve = new int[count * 2];
            _flowLast = new byte[count];
            _atStanding = new double[count];
            _atTried = new double[count];
            _atNudged = new double[count];
            _flowPass = new int[count];
            _shares = new double[count];
            _solved = new double[cells];
            _sided = new int[cells][];
            List<int> sided = new List<int>();
            for (int cell = 0; cell < cells; cell++)
            {
                sided.Clear();
                for (int index = 0; index < count; index++)
                {
                    if (_first[index] == cell || _second[index] == cell)
                    {
                        sided.Add(index);
                    }
                }

                _sided[cell] = sided.ToArray();
            }

            Touch(_opened);
            _air.Close(_touching);
            _held = new byte[cells];
            _rows = new int[cells];
            foreach (ShipFitting fitting in structure.Fittings)
            {
                if (fitting.Kind == ShipFitting.FittingKind.Lifeboat)
                {
                    _lifeboats.Add(fitting);
                }
            }

            Turn(Attitude.Level());
        }

        /// <summary>Her state at the hit: no water in her, level, the sea where she rests.</summary>
        public FloodState Start()
        {
            Turn(Attitude.Level());
            FloodState state = new FloodState();
            state.Water = new double[_area.Length];
            state.Heads = (double[])_floor.Clone();
            state.Moved = new double[_names.Count];
            state.Opened = new double[_names.Count];
            state.Sea = _rest;
            state.NextStep = _sea.StepMin;
            state.Above = Above(state);
            _air.Start(state);
            if (_failures != null)
            {
                _failures.Start(state);
            }

            return state;
        }

        /// <summary>
        /// The state after a state once the physics has taken the step it chooses
        /// (§5b.1): the one the state says to try, no longer than she can take with her
        /// stability lost (ShipMotion.SteadyStep), halved and taken again while it turns or
        /// sinks her more than a step may (SeaPhysics: StepListDeg, StepTrimDeg,
        /// StepSink) — never under StepMin — and the next one to try longer by as much as the
        /// turn left room for, at most twice, never over StepMax.
        /// </summary>
        public virtual FloodState Advance(FloodState state)
        {
            double seconds = SimMath.Clamp(state.NextStep, _sea.StepMin, _sea.StepMax);
            if (_motion != null)
            {
                seconds = SimMath.Clamp(_motion.SteadyStep(state), _sea.StepMin, seconds);
            }

            FloodState next = Tried(state, seconds);
            double over = Overshoot(state, next, seconds);
            while (over > 1.0 && seconds > _sea.StepMin)
            {
                seconds = SimMath.Max(seconds * 0.5, _sea.StepMin);
                next = Tried(state, seconds);
                over = Overshoot(state, next, seconds);
            }

            double room = over <= 0.45 ? 2.0 : 0.9 / over;
            next.NextStep = SimMath.Clamp(seconds * room, _sea.StepMin, _sea.StepMax);
            return next;
        }

        /// <summary>A state stepped by seconds, knowing how far over the sea she stands.</summary>
        private FloodState Tried(FloodState state, double seconds)
        {
            FloodState next = Step(state, seconds);
            next.Above = Above(next);
            return next;
        }

        /// <summary>
        /// How far past what a step may do the next state has come from a state in
        /// seconds: the most of its list, its trim and its sinkage over their limits —
        /// 1 just at one. Once wholly under she is past sinking slowly: only her turn counts.
        /// </summary>
        private double Overshoot(FloodState state, FloodState next, double seconds)
        {
            if (_motion == null)
            {
                return SimMath.Abs(next.Sea - state.Sea) / _sea.StepSink;
            }

            double degree = SimMath.Pi / 180.0;
            double over = SimMath.Max(
                SimMath.Abs(next.RollRate) * seconds / (_sea.StepListDeg * degree),
                SimMath.Abs(next.PitchRate) * seconds / (_sea.StepTrimDeg * degree));
            if (next.Above > 0.0)
            {
                over = SimMath.Max(over, SimMath.Abs(next.HeaveRate) * seconds / _sea.StepSink);
            }

            return over;
        }

        /// <summary>
        /// How far the highest point of a state's hull stands over the sea, along the
        /// world's up: under it when negative.
        /// </summary>
        public double Above(FloodState state)
        {
            if (_motion == null)
            {
                return _hull.Top() - state.Sea;
            }

            return _motion.Highest(state.Rotation, state.Sea);
        }

        /// <summary>The state seconds of physics after a state.</summary>
        public virtual FloodState Step(FloodState state, double seconds)
        {
            Turn(state.Rotation);
            if (!Same(state.Opened, _opened))
            {
                Touch(state.Opened);
            }

            _air.Begin(state, seconds);
            _holding = _air.Holding();
            _alone = _air.Alone();
            _sharesAt = double.NaN;
            _shipped.Begin(state.Rotation, state.Sea);
            FloodState next = state.Copy();
            double[] heads = (double[])state.Heads.Clone();
            double sea = next.Sea;
            List<int> held = HoldStiff(state, heads, sea, seconds);
            _shipped.Ship(next, heads, _held, _boxes, seconds);
            heads = Sweep(state, next, heads, sea, seconds);
            byte[] fullHeld = new byte[_boxes.Count];
            foreach (int cell in held)
            {
                // A full cell keeps the head it was held at — the push it passes on, where the
                // next step's solve starts — any other stands where its water does.
                if (next.Water[cell] < _capacity[cell] || heads[cell] < _ceiling[cell])
                {
                    heads[cell] = _boxes[cell].Height(next.Water[cell]);
                }
                else
                {
                    fullHeld[cell] = 1;
                }

                _held[cell] = 0;
            }

            next.Heads = heads;
            next.Seconds = state.Seconds + seconds;
            next.Steps = state.Steps + 1;
            if (_motion == null)
            {
                next.Sea = _hull.Settled(state.Sea, _ownVolume + next.Total(), seconds, _plan, _sea);
            }
            else
            {
                double[] ceilings = (double[])_ceiling.Clone();
                _motion.Move(state, next, _boxes, seconds);
                Turn(next.Rotation);
                for (int cell = 0; cell < _boxes.Count; cell++)
                {
                    if (fullHeld[cell] == 1)
                    {
                        // Its push rides with its ceiling as she turns.
                        next.Heads[cell] += _ceiling[cell] - ceilings[cell];
                    }
                    else
                    {
                        next.Heads[cell] = _boxes[cell].Height(next.Water[cell]);
                    }
                }
            }

            _air.Settle(next);
            if (_failures != null)
            {
                _failures.Follow(state, next, seconds, this);
            }

            return next;
        }

        /// <summary>
        /// Sweeps the openings of the next state, stepped seconds from a state, the sea
        /// at sea, in a fixed order turning round every step: each passes what it would at
        /// the heads standing, capped, its sides' heads following. Gives the heads it leaves.
        /// </summary>
        protected virtual double[] Sweep(FloodState state, FloodState next, double[] heads, double sea, double seconds)
        {
            int count = _names.Count;

            // A held cell's openings pass what its solve said: the sweep's heads overfill a small one.
            double[] solved = _solved.Length == heads.Length ? _solved : new double[heads.Length];
            Array.Copy(heads, solved, heads.Length);
            List<int> order = _order;
            order.Clear();
            if (state.Steps % 2 == 0)
            {
                for (int index = 0; index < count; index++)
                {
                    order.Add(index);
                }
            }
            else
            {
                for (int index = count - 1; index > -1; index--)
                {
                    order.Add(index);
                }
            }

            int at = 0;
            int waiting = 0;
            while (at < order.Count)
            {
                int index = order[at];
                at++;

                // Dry on both sides below it: nothing to pass, and nothing worth a call.
                int first = _first[index];
                int second = _second[index];
                bool byHeld = (first >= 0 && _held[first] == 1) || (second >= 0 && _held[second] == 1);
                double[] standing = byHeld ? solved : heads;
                if ((first == Outside ? sea : standing[first]) <= _bottom[index]
                    && (second == Outside ? sea : standing[second]) <= _bottom[index])
                {
                    next.Moved[index] = 0.0;
                    continue;
                }

                double amount = Transfer(index, standing, sea, state.Seconds, seconds, heads);

                // A held cell gives no more than it holds once all else that can has passed in (caps may
                // keep some back): short, its flow waits until every flow waiting has, since one passed.
                int giver = amount > 0.0 ? first : second;
                if (giver != Outside && byHeld)
                {
                    double holds = SimMath.Max(next.Water[giver], 0.0);
                    if (SimMath.Abs(amount) > holds && (at <= count || waiting < order.Count - at))
                    {
                        order.Add(index);
                        waiting++;
                        continue;
                    }

                    amount = SimMath.Clamp(amount, -holds, holds);
                }

                next.Moved[index] = amount;
                if (amount == 0.0)
                {
                    continue;
                }

                waiting = 0;
                GiveTo(first, -amount, next, heads);
                GiveTo(second, amount, next, heads);
            }

            return heads;
        }

        /// <summary>
        /// Turns her cells and openings to a rotation: each cell's floor, ceiling and
        /// average surface, and each opening's corners as heights along the world's up.
        /// </summary>
        private void Turn(double[] rotation)
        {
            if (Same(rotation, _turned))
            {
                return;
            }

            _turned = (double[])rotation.Clone();
            double[] up = Attitude.Up(rotation);
            for (int cell = 0; cell < _boxes.Count; cell++)
            {
                TiltedBox box = _boxes[cell];
                box.Turn(up[0], up[1], up[2]);
                _floor[cell] = box.Bottom();
                _ceiling[cell] = box.Top();
                _area[cell] = box.Capacity() / (box.Top() - box.Bottom());
            }

            for (int index = 0; index < _names.Count; index++)
            {
                int at = index * 3;
                double middle = (up[0] * _middle[at]) + (up[1] * _middle[at + 1]) + (up[2] * _middle[at + 2]);
                double reach =
                    (SimMath.Abs(up[0]) * _half[at])
                    + (SimMath.Abs(up[1]) * _half[at + 1])
                    + (SimMath.Abs(up[2]) * _half[at + 2]);
                _air.Turned(index, middle + reach, up);
                if (_inFloor[index] == 1)
                {
                    _bottom[index] = middle;
                    _top[index] = middle;
                    _size[index] = _flowArea[index];
                }
                else
                {
                    _bottom[index] = middle - reach;
                    _top[index] = middle + reach;
                    _size[index] = _flowArea[index] / (reach * 2.0);
                }
            }
        }

        /// <summary>
        /// Each cell's openings water can pass — every one but those shut until they fail and
        /// not yet opened by opened (FloodState.Opened) — in her openings' order: what
        /// the step sweeps and solves, and its air passes.
        /// </summary>
        private void Touch(double[] opened)
        {
            _opened = opened;
            List<int> touching = new List<int>();
            for (int cell = 0; cell < _boxes.Count; cell++)
            {
                touching.Clear();
                foreach (int index in _sided[cell])
                {
                    if (_shutTime[index] >= 0.0 || opened[index] > 0.0)
                    {
                        touching.Add(index);
                    }
                }

                _touching[cell] = touching.ToArray();
            }
        }

        /// <summary>
        /// Gives a side — a cell, or the sea's account — an amount in m³ of a
        /// state's water, keeping its head in heads unless the step holds it.
        /// </summary>
        protected virtual void GiveTo(int side, double amount, FloodState state, double[] heads)
        {
            if (side == Outside)
            {
                state.SeaGiven -= amount;
                return;
            }

            state.Water[side] += amount;
            if (_held[side] == 0)
            {
                heads[side] = _boxes[side].Height(state.Water[side]);
            }
        }

        /// <summary>
        /// Holds every stiff cell's head in heads — see StiffHead, any cell whose air
        /// is trapped, its pocket stiff as squeezed air is (R22), and any well its edges pass
        /// water for (ShippedWater) — at the height solved for
        /// a step of seconds from a state, the sea at sea: a cell alone by
        /// Balanced, cells that hold each other together — or share a pocket — by
        /// SolveTogether. A full cell next to a held one is held too, however level
        /// it stands: it passes on what that one asks of it. Cells whose solve together does not
        /// close are let go, their heads where their water stands: the capped sweep moves their
        /// water this step, as it does every other cell's. Gives the cells it holds.
        /// </summary>
        private List<int> HoldStiff(FloodState state, double[] heads, double sea, double seconds)
        {
            double perMetre = _discharge * SimMath.Sqrt(2.0 * _g * StiffHead) * seconds;
            if (state.Seconds != _sharesAt)
            {
                ShareOut(state.Seconds);
            }

            List<int> held = Stiff(state, heads, sea, perMetre);
            foreach (int[] group in Groups(held, heads))
            {
                if (group.Length == 1)
                {
                    heads[group[0]] = Balanced(group[0], state.Water[group[0]], heads, sea, state.Seconds, seconds);
                }
                else if (!SolveTogether(group, state, heads, sea, seconds))
                {
                    Release(group, state, heads, sea, seconds);
                }
            }

            List<int> kept = new List<int>();
            foreach (int cell in held)
            {
                if (_held[cell] == 1)
                {
                    kept.Add(cell);
                }
            }

            return kept;
        }

        /// <summary>
        /// The cells a state's step holds stiff, before its groups (HoldStiff), each
        /// marked in _held: those found in her cells' order, then every full cell beside a held
        /// one; perMetre what a metre of opening passes in the step at StiffHead.
        /// </summary>
        private List<int> Stiff(FloodState state, double[] heads, double sea, double perMetre)
        {
            List<int> held = new List<int>();
            for (int cell = 0; cell < _area.Length; cell++)
            {
                double room = SimMath.Min(_area[cell] * StiffHead, _capacity[cell] - state.Water[cell]);
                bool trapped = _air.Holds(cell);
                if (_shipped.Ships(cell, heads[cell]))
                {
                    held.Add(cell);
                    _held[cell] = 1;
                    continue;
                }

                if (!trapped && state.Water[cell] <= 0.0)
                {
                    continue;
                }

                double passes = 0.0;
                bool moving = false;
                double own = heads[cell];
                double near = double.PositiveInfinity;
                foreach (int index in _touching[cell])
                {
                    int other = _first[index] == cell ? _second[index] : _first[index];
                    double beyond = other == Outside ? sea : heads[other];
                    double bottom = _bottom[index];
                    double share = _shares[index];
                    bool spills = share > 0.0 && beyond <= bottom;
                    if (spills && (_inFloor[index] == 0 || other == _first[index]))
                    {
                        near = SimMath.Min(near, SimMath.Abs(own - bottom));
                    }

                    if (own <= bottom && beyond <= bottom)
                    {
                        continue;
                    }

                    double across = SimMath.Abs(SimMath.Max(beyond, bottom) - SimMath.Max(own, bottom));
                    passes += _flowArea[index] * share * SimMath.Sqrt(SimMath.Min(across, StiffHead) / StiffHead);

                    // Squeezed air moves water however level the two stand.
                    moving = moving || (share > 0.0 && (trapped || across > StillHead));
                }

                double moves = passes * perMetre;
                near -= SimMath.Max(moves / _area[cell], OpeningFlow.LevelHead);
                if (moving && (trapped || moves > room || near <= 0.0))
                {
                    held.Add(cell);
                    _held[cell] = 1;
                }
            }

            int at = 0;
            while (at < held.Count)
            {
                int cell = held[at];
                at++;
                foreach (int index in _touching[cell])
                {
                    int other = _first[index] == cell ? _second[index] : _first[index];
                    if (other == Outside || _held[other] == 1 || state.Water[other] < _capacity[other])
                    {
                        continue;
                    }

                    if (heads[cell] <= _bottom[index] && heads[other] <= _bottom[index])
                    {
                        continue;
                    }

                    held.Add(other);
                    _held[other] = 1;
                }
            }

            return held;
        }

        /// <summary>
        /// Lets go of a group, whose solve together did not close: each cell's head where
        /// its water stands, for the capped sweep to move — but a cell holding squeezed air, which
        /// the sweep would set chattering (R22), is solved alone in turn instead, the heads let go
        /// and solved before it standing. Only those: cells solved alone in turn level with one
        /// another each step, what one should have passed on left in its own water, past what its
        /// box holds.
        /// </summary>
        protected virtual void Release(int[] group, FloodState state, double[] heads, double sea, double seconds)
        {
            foreach (int cell in group)
            {
                if (!_air.Holds(cell))
                {
                    _held[cell] = 0;
                    heads[cell] = Head(cell, state.Water[cell]);
                }
            }

            foreach (int cell in group)
            {
                if (_air.Holds(cell))
                {
                    heads[cell] = Balanced(cell, state.Water[cell], heads, sea, state.Seconds, seconds);
                }
            }
        }

        /// <summary>
        /// The held cells cut into groups that hold each other: cells joined, directly or along
        /// a chain of held cells, by an opening wet on either side or by one pocket, in her
        /// cells' order.
        /// </summary>
        private List<int[]> Groups(List<int> held, double[] heads)
        {
            List<int[]> found = new List<int[]>();
            byte[] placed = new byte[_area.Length];
            List<int> group = new List<int>();
            foreach (int first in held)
            {
                if (placed[first] == 1)
                {
                    continue;
                }

                group.Clear();
                group.Add(first);
                placed[first] = 1;
                int at = 0;
                while (at < group.Count)
                {
                    int cell = group[at];
                    at++;
                    foreach (int index in _touching[cell])
                    {
                        int other = _first[index] == cell ? _second[index] : _first[index];
                        if (other == Outside || _held[other] == 0 || placed[other] == 1)
                        {
                            continue;
                        }

                        double bottom = _bottom[index];
                        if (heads[cell] <= bottom && heads[other] <= bottom)
                        {
                            continue;
                        }

                        group.Add(other);
                        placed[other] = 1;
                    }

                    foreach (int other in _air.Members(cell))
                    {
                        if (_held[other] == 1 && placed[other] == 0)
                        {
                            group.Add(other);
                            placed[other] = 1;
                        }
                    }
                }

                found.Add(group.ToArray());
            }

            return found;
        }

        /// <summary>
        /// Solves the heads of the held cells together in heads — each, as in
        /// Balanced, where what the step of seconds passes into it is what
        /// lifts its water to that head — by Newton's method on all of them at once, the
        /// slopes measured by nudging each head, every step halved until it brings the largest
        /// surplus down: one held cell's head pins its neighbour's, so a pair joined wide under
        /// water moves as one, which solving them in turn would only creep towards. Where it
        /// stalls — a stiff group of full cells beside a squeezed pocket, its slopes lying — they
        /// creep: solved alone in turn up to InTurn times, then by Newton's method again from
        /// there (#632). Whether every surplus came within SurplusTolerance. A flow asked again
        /// at the same heads is not worked out again (Transfer).
        /// </summary>
        protected virtual bool SolveTogether(int[] held, FloodState state, double[] heads, double sea, double seconds)
        {
            _solves++;
            _solving = _solves;
            bool solved = Newton(held, state, heads, sea, seconds);
            int sweeps = solved ? 0 : InTurn;
            for (int sweep = 0; sweep < sweeps; sweep++)
            {
                foreach (int cell in held)
                {
                    heads[cell] = Balanced(cell, state.Water[cell], heads, sea, state.Seconds, seconds);
                }

                solved = LinearSystem.Largest(Surpluses(held, state, heads, sea, seconds)) <= SurplusTolerance;
                if (solved)
                {
                    break;
                }
            }

            solved = solved || Newton(held, state, heads, sea, seconds);
            _solving = 0;
            return solved;
        }

        /// <summary>The solve together itself (SolveTogether).</summary>
        private bool Newton(int[] held, FloodState state, double[] heads, double sea, double seconds)
        {
            int count = held.Length;
            double since = state.Seconds;
            if (_surplus.Length < count)
            {
                _slopes = new double[count * count];
                _surplus = new double[count];
                _tried = new double[count];
                _values = new double[count];
                _change = new double[count];
                _filled = new int[count];
                _started = new double[count];
            }

            int[] rows = _rows;
            Array.Fill(rows, -1);
            double highest = sea;
            for (int row = 0; row < count; row++)
            {
                rows[held[row]] = row;
                highest = SimMath.Max(highest, _shipped.Highest(held[row]));
            }

            foreach (double at in heads)
            {
                highest = SimMath.Max(highest, at);
            }

            double[] standing = _atStanding;
            double[] triedFlows = _atTried;
            double[] surplus = SurplusesInto(_surplus, held, state, heads, sea, seconds, standing);
            double[] tried = _tried;
            double worst = LinearSystem.Largest(surplus, count);
            double[] slopes = _slopes;
            double[] started = _started;
            double[] change = _change;
            for (int attempt = 0; attempt < NewtonTries; attempt++)
            {
                if (worst <= SurplusTolerance)
                {
                    return true;
                }

                Array.Clear(slopes, 0, count * count);
                for (int column = 0; column < count; column++)
                {
                    int cell = held[column];
                    double was = heads[cell];
                    heads[cell] = was + Nudge;
                    NextPass();
                    slopes[(column * count) + column] =
                        (Surplus(cell, heads[cell], state.Water[cell], heads, sea, since, seconds, _atNudged)
                            - surplus[column])
                        / Nudge;
                    if (_alone[cell] == 0)
                    {
                        // Its pocket's pressure, which another cell shares (SinkAir.Alone), moves the
                        // water at every opening the pocket's cells touch: every surplus it reaches
                        // (SinkAir.Reached) by nudging — any other stands as it was, to the last bit.
                        byte[] reached = _air.Reached(cell);
                        for (int row = 0; row < count; row++)
                        {
                            if (row == column || reached[held[row]] == 0)
                            {
                                continue;
                            }

                            int other = held[row];
                            double nudged = Surplus(other, heads[other], state.Water[other], heads, sea, since, seconds);
                            slopes[(row * count) + column] = (nudged - surplus[row]) / Nudge;
                        }

                        heads[cell] = was;
                        continue;
                    }

                    foreach (int index in _touching[cell])
                    {
                        int other = _first[index] == cell ? _second[index] : _first[index];
                        if (other == Outside || rows[other] < 0)
                        {
                            continue;
                        }

                        // Only what passes between the two moves the other's surplus: as the
                        // surpluses found it, nudged and standing.
                        double nudged = _atNudged[index];
                        double before = standing[index];
                        double intoOther = _second[index] == other ? 1.0 : -1.0;
                        slopes[(rows[other] * count) + column] += intoOther * (nudged - before) / Nudge;
                    }

                    heads[cell] = was;
                }

                Array.Copy(surplus, _values, count);
                LinearSystem.Solve(slopes, _values, count, _filled, change);
                for (int row = 0; row < count; row++)
                {
                    started[row] = heads[held[row]];
                }

                double share = 1.0;
                bool improved = false;
                for (int halving = 0; halving < Halvings; halving++)
                {
                    for (int row = 0; row < count; row++)
                    {
                        int cell = held[row];
                        heads[cell] = SimMath.Clamp(started[row] - (share * change[row]), _floor[cell], highest);
                    }

                    SurplusesInto(tried, held, state, heads, sea, seconds, triedFlows);
                    double triedWorst = LinearSystem.Largest(tried, count);
                    if (triedWorst < worst)
                    {
                        // The surpluses tried, and their flows, are those it stands at now, and the
                        // last ones' places the next try's.
                        double[] left = surplus;
                        surplus = tried;
                        tried = left;
                        double[] flowsLeft = standing;
                        standing = triedFlows;
                        triedFlows = flowsLeft;
                        worst = triedWorst;
                        improved = true;
                        break;
                    }

                    share *= 0.5;
                }

                if (!improved)
                {
                    for (int row = 0; row < count; row++)
                    {
                        heads[held[row]] = started[row];
                    }

                    return false;
                }
            }

            return worst <= SurplusTolerance;
        }

        /// <summary>Every held cell's surplus (Surplus) at the heads in heads.</summary>
        private double[] Surpluses(int[] held, FloodState state, double[] heads, double sea, double seconds)
        {
            return SurplusesInto(new double[held.Length], held, state, heads, sea, seconds);
        }

        /// <summary>
        /// Surpluses() into found, its first place per held cell: found. Given flows, each
        /// opening's flow goes into it, in a pass of its own (Surplus).
        /// </summary>
        private double[] SurplusesInto(
            double[] found, int[] held, FloodState state, double[] heads, double sea, double seconds, double[]? flows = null)
        {
            if (flows != null)
            {
                NextPass();
            }

            for (int at = 0; at < held.Length; at++)
            {
                int cell = held[at];
                found[at] = Surplus(cell, heads[cell], state.Water[cell], heads, sea, state.Seconds, seconds, flows);
            }

            return found;
        }

        /// <summary>
        /// The next pass of surpluses (_flowPass): no flow found before it is one of it.
        /// </summary>
        private void NextPass()
        {
            _pass++;
            if (_pass == int.MaxValue)
            {
                Array.Clear(_flowPass, 0, _flowPass.Length);
                _pass = 1;
            }
        }

        /// <summary>
        /// The head of a held cell, holding water m³, at which what the step
        /// passes into it over its openings, its neighbours' heads in heads, is what
        /// lifts its own water to that head: its level stepped backwards (R22), so a full cell
        /// passes on what it is given. Found by false position (the Illinois kind) between its
        /// floor, where nothing leaves it, and the highest head about it, where nothing comes in,
        /// starting from where heads holds it and as far as its slope there says.
        /// </summary>
        private double Balanced(int cell, double water, double[] heads, double sea, double since, double seconds)
        {
            double low = _floor[cell];
            double high = SimMath.Max(Head(cell, water), _shipped.Highest(cell));
            foreach (int index in _touching[cell])
            {
                int other = _first[index] == cell ? _second[index] : _first[index];
                high = SimMath.Max(high, other == Outside ? sea : heads[other]);
            }

            double start = SimMath.Clamp(heads[cell], low, high);
            double atStart = Surplus(cell, start, water, heads, sea, since, seconds);
            if (SimMath.Abs(atStart) <= SurplusTolerance)
            {
                return start;
            }

            // First as far as its slope there says the surplus runs out, then out from where it
            // stood, further each time, until the surplus turns.
            bool rising = atStart > 0.0;
            double end = rising ? high : low;
            double slope = (Surplus(cell, start + Nudge, water, heads, sea, since, seconds) - atStart) / Nudge;
            double reach = slope < 0.0 ? SimMath.Abs(atStart / slope) : Reach;
            double near = start;
            double atNear = atStart;
            double far = start;
            double atFar = atStart;
            while (atFar * atStart > 0.0)
            {
                if (far == end)
                {
                    return end;
                }

                near = far;
                atNear = atFar;
                far = rising ? SimMath.Min(near + reach, high) : SimMath.Max(near - reach, low);
                atFar = Surplus(cell, far, water, heads, sea, since, seconds);
                if (SimMath.Abs(atFar) <= SurplusTolerance)
                {
                    return far;
                }

                reach *= 4.0;
            }

            double atLow = rising ? atNear : atFar;
            double atHigh = rising ? atFar : atNear;
            low = rising ? near : far;
            high = rising ? far : near;
            int kept = 0;
            for (int attempt = 0; attempt < Tries; attempt++)
            {
                if (high - low <= HeadTolerance)
                {
                    break;
                }

                double at = low + ((high - low) * atLow / (atLow - atHigh));
                double surplus = Surplus(cell, at, water, heads, sea, since, seconds);
                if (SimMath.Abs(surplus) <= SurplusTolerance)
                {
                    return at;
                }

                // Illinois: an end kept twice running counts for half, so both ends close in.
                if (surplus > 0.0)
                {
                    low = at;
                    atLow = surplus;
                    if (kept == 1)
                    {
                        atHigh *= 0.5;
                    }

                    kept = 1;
                }
                else
                {
                    high = at;
                    atHigh = surplus;
                    if (kept == -1)
                    {
                        atLow *= 0.5;
                    }

                    kept = -1;
                }
            }

            return low + ((high - low) * atLow / (atLow - atHigh));
        }

        /// <summary>
        /// What a step of seconds would pass into a cell, its head held at
        /// at, beyond lifting its water m³ to that head: positive while more
        /// comes in than at holds. Given flows, each of its openings' flows goes into it — 0 where
        /// both sides stand under its sill, as Transfer has it — and a flow the pass under way
        /// has found already, from the opening's other side at the same heads, is that one.
        /// </summary>
        private double Surplus(
            int cell, double at, double water, double[] heads, double sea, double since, double seconds, double[]? flows = null)
        {
            double was = heads[cell];
            heads[cell] = at;
            double into = 0.0;
            foreach (int index in _touching[cell])
            {
                int other = _first[index] == cell ? _second[index] : _first[index];
                double bottom = _bottom[index];
                if (at <= bottom && (other == Outside ? sea : heads[other]) <= bottom)
                {
                    if (flows != null)
                    {
                        flows[index] = 0.0;
                    }

                    continue;
                }

                double amount;
                if (flows == null)
                {
                    amount = Transfer(index, heads, sea, since, seconds);
                }
                else if (_flowPass[index] == _pass)
                {
                    amount = flows[index];
                }
                else
                {
                    amount = Transfer(index, heads, sea, since, seconds);
                    flows[index] = amount;
                    _flowPass[index] = _pass;
                }

                into += _second[index] == cell ? amount : -amount;
            }

            // A full well is the sea's own: nothing comes over its edges (ShippedWater.Ship).
            if (water < _capacity[cell])
            {
                into += _shipped.Into(cell, at) * seconds;
            }

            heads[cell] = was;
            return into - (_boxes[cell].Volume(at) - water);
        }

        /// <summary>
        /// How high the water of a cell holding water m³ stands: from its
        /// floor up while it has a surface; once it is full, over its ceiling as though it had
        /// a thin surface there of full_surface of its own (§5b.1), so the push of the water
        /// behind it passes on.
        /// </summary>
        public double Head(int cell, double water)
        {
            return _boxes[cell].Height(water);
        }

        /// <summary>The water a cell holds with its head at a height, in m³.</summary>
        public double VolumeAt(int cell, double height)
        {
            return _boxes[cell].Volume(height);
        }

        /// <summary>
        /// The sea's height up her at rest with no water in her, and the top of everything
        /// enclosed: wholly under once the sea stands over it.
        /// </summary>
        public double Rest()
        {
            return _rest;
        }

        public double Top()
        {
            return _hull.Top();
        }

        public string CellName(int cell)
        {
            return _cellNames[cell];
        }

        public double FloorOf(int cell)
        {
            return _floor[cell];
        }

        public double CeilingOf(int cell)
        {
            return _ceiling[cell];
        }

        /// <summary>
        /// Every cell's floor, ceiling (FloorOf, CeilingOf) and capacity, and every opening's
        /// sill (SillOf), by index, at the attitude it stands turned to: what a loop over them
        /// all reads (SinkFailures, BakePiece.gaps_of).
        /// </summary>
        public double[] Floors()
        {
            return _floor;
        }

        public double[] Ceilings()
        {
            return _ceiling;
        }

        public double[] Capacities()
        {
            return _capacity;
        }

        public double[] Sills()
        {
            return _bottom;
        }

        /// <summary>The water a cell holds full, at any attitude, in m³.</summary>
        public double CapacityOf(int cell)
        {
            return _capacity[cell];
        }

        /// <summary>
        /// Every cell's pocket's pressure at a state, in metres of sea over nothing, or 0
        /// for a cell holding none (SinkAir.Pressures).
        /// </summary>
        public double[] Pressures(FloodState state)
        {
            Turn(state.Rotation);
            _air.Begin(state, 0.0);
            return _air.Pressures(state);
        }

        /// <summary>
        /// The highest top of a cell's openings at the attitude last turned to: once its
        /// water passes it, its air is trapped (SinkAir.HighestTop).
        /// </summary>
        public double HighestTop(int cell)
        {
            return _air.HighestTop(cell);
        }

        /// <summary>What gives way in her, or null without the failures stage.</summary>
        public SinkFailures? Failures()
        {
            return _failures;
        }

        /// <summary>
        /// Whether a state's hull rests on the bottom (Seabed); never without the
        /// attitude stage.
        /// </summary>
        public bool Grounded(FloodState state)
        {
            return _motion != null && _motion.Grounded(state.Rotation, state.Sea);
        }

        /// <summary>The physics second the last door the ship shuts is shut.</summary>
        public double LastDoor()
        {
            double last = 0.0;
            foreach (double shutTime in _shutTime)
            {
                last = SimMath.Max(last, shutTime);
            }

            return last;
        }

        /// <summary>Her lifeboats, in her fittings' order.</summary>
        public List<ShipFitting> Lifeboats()
        {
            return _lifeboats;
        }

        /// <summary>The openings water can pass, in the order the stepper sweeps them, by name.</summary>
        public List<string> OpeningNames()
        {
            return _names;
        }

        public ShipOpening.OpeningKind OpeningKind(int index)
        {
            return (ShipOpening.OpeningKind)_kinds[index];
        }

        /// <summary>
        /// An opening's two sides, each a cell or Outside, and its sill: its bottom's
        /// height at the attitude last turned to.
        /// </summary>
        public Vec2i OpeningSides(int index)
        {
            return new Vec2i(_first[index], _second[index]);
        }

        public double SillOf(int index)
        {
            return _bottom[index];
        }

        /// <summary>
        /// The water that passes an opening in seconds from since
        /// seconds after the hit, with the cells' heads heads and the sea at
        /// sea: positive from its first side to its second. A side whose air is trapped
        /// pushes as though its water stood higher by its pocket's pressure (SinkAir.Lift) —
        /// its water covers the opening, or its air would not be trapped. Solved over the step
        /// where the flow has a closed form with the two sides' surfaces held — under water on
        /// both sides, over a sill, falling through a floor — else the flow now times the step;
        /// and never more than levels the two sides, nor — from a held side into a cell not held
        /// — fills that cell past its box higher than they level as following, the
        /// sweep's heads, stands them. Within a solve together, a flow asked again at the same two
        /// heads is the one worked out the first time (_flows).
        /// </summary>
        protected virtual double Transfer(
            int index, double[] heads, double sea, double since, double seconds, double[]? following = null)
        {
            int first = _first[index];
            int second = _second[index];
            double firstHead = first == Outside ? sea : heads[first];
            double secondHead = second == Outside ? sea : heads[second];
            double bottom = _bottom[index];
            if (firstHead <= bottom && secondHead <= bottom)
            {
                return 0.0;
            }

            // A pocket's push hangs on every head of its cells: worked out again each time.
            bool kept = _solving != 0 && (first == Outside || _alone[first] == 1);
            kept = kept && (second == Outside || _alone[second] == 1);
            if (kept)
            {
                for (int at = index * 2; at < (index * 2) + 2; at++)
                {
                    if (_flowFrom[at] == firstHead && _flowTo[at] == secondHead)
                    {
                        if (_flowSolve[at] == _solving)
                        {
                            _flowLast[index] = (byte)(at - (index * 2));
                            return _flows[at];
                        }
                    }
                }
            }

            double from = firstHead;
            double to = secondHead;
            if (since != _sharesAt)
            {
                ShareOut(since);
            }

            double share = _shares[index];
            if (share <= 0.0)
            {
                return 0.0;
            }

            double size = _size[index] * share;

            // Only a pocket holding its water lifts a push (SinkAir.Lift).
            double firstLift = 0.0;
            if (first != Outside && _holding[first] == 1)
            {
                firstLift = _air.Lift(first, second, heads);
            }

            double secondLift = 0.0;
            if (second != Outside && _holding[second] == 1)
            {
                secondLift = _air.Lift(second, first, heads);
            }

            firstHead += firstLift;
            secondHead += secondLift;
            if (firstHead <= bottom && secondHead <= bottom)
            {
                // A pocket's suction holds both pushes under the sill.
                return 0.0;
            }

            if (_inFloor[index] == 1)
            {
                // Over the hole, water stands no lower than the hole.
                secondHead = SimMath.Max(secondHead, bottom);
            }

            bool forward = firstHead > secondHead;
            int up = forward ? first : second;
            int down = forward ? second : first;
            double high = SimMath.Max(firstHead, secondHead);
            double low = SimMath.Min(firstHead, secondHead);

            // How much each side's head moves per m³ it gives or takes while it has a surface:
            // the sea's never moves, nor a held full cell's within its step.
            bool upHeld = up == Outside || _held[up] == 1;
            bool downHeld = down == Outside || _held[down] == 1;
            double give = upHeld ? 0.0 : 1.0 / _area[up];
            double amount = 0.0;
            if (_inFloor[index] == 1)
            {
                if (firstHead >= bottom)
                {
                    // The cell under the hole reaches it: an orifice between the two sides.
                    double gives = give + (downHeld ? 0.0 : 1.0 / _area[down]);
                    amount = _law.Orifice(size, high - low, gives, seconds);
                }
                else
                {
                    // Water falls through it at the rate the depth over it drives.
                    amount = _law.Orifice(size, high - bottom, give, seconds);
                }
            }
            else
            {
                double top = _top[index];
                if (low >= top)
                {
                    double gives = give + (downHeld ? 0.0 : 1.0 / _area[down]);
                    amount = _law.Orifice(size * (top - bottom), high - low, gives, seconds);
                }
                else if (low <= bottom && high <= top)
                {
                    amount = _law.Weir(size, high - bottom, give, seconds);
                }
                else
                {
                    amount = _law.WallFlow(size, bottom, top, high, low) * seconds;
                }
            }

            if (upHeld && downHeld)
            {
                // Between two held sides the step's flow is the whole answer (Levelling).
                amount = SimMath.Min(amount, double.PositiveInfinity);
            }
            else
            {
                double lifted = firstLift - secondLift;
                lifted = forward ? lifted : -lifted;
                double most = Levelling(up, down, heads, sea, bottom, lifted);
                if (upHeld && following != null)
                {
                    // Past its box, no higher than the held side's push where the sweep brought it.
                    double room = _capacity[down] - _boxes[down].Volume(following[down]);
                    most = SimMath.Min(most, SimMath.Max(Levelling(up, down, following, sea, bottom, lifted), room));
                }

                amount = SimMath.Min(amount, most);
            }

            double passed = forward ? amount : -amount;
            if (kept)
            {
                // Over the one not asked last: a nudge keeps the flow at the solve's heads.
                _flowLast[index] = (byte)(1 - _flowLast[index]);
                int at = (index * 2) + _flowLast[index];
                _flows[at] = passed;
                _flowFrom[at] = from;
                _flowTo[at] = to;
                _flowSolve[at] = _solving;
            }

            return passed;
        }

        /// <summary>
        /// Every opening's share open (SinkOpenings.OpenShare) since seconds after the hit, as
        /// Transfer reads it.
        /// </summary>
        private void ShareOut(double since)
        {
            _sharesAt = since;
            for (int index = 0; index < _names.Count; index++)
            {
                _shares[index] = SinkOpenings.OpenShare(_shutTime[index], since, _opened[index]);
            }
        }

        /// <summary>
        /// The most that can pass from up to down over an edge at
        /// sill, the cells' heads at heads and the sea at sea,
        /// up's push lifted lifted over down's by their pockets: what brings
        /// the two to one level, or up down to the edge where that level would be under
        /// it. A held side stands where it is held, as the sea does: between two of them the
        /// step's flow is the whole answer.
        /// </summary>
        private double Levelling(int up, int down, double[] heads, double sea, double sill, double lifted)
        {
            bool upHeld = up == Outside || _held[up] == 1;
            bool downHeld = down == Outside || _held[down] == 1;
            if (upHeld && downHeld)
            {
                return double.PositiveInfinity;
            }

            if (upHeld)
            {
                double high = (up == Outside ? sea : heads[up]) + lifted;
                return SimMath.Max(_boxes[down].Volume(high) - _boxes[down].Volume(heads[down]), 0.0);
            }

            double water = _boxes[up].Volume(heads[up]);
            double level = (down == Outside ? sea : heads[down]) - lifted;
            if (!downHeld)
            {
                double[] breaks = _breaks;
                breaks[0] = _floor[up];
                breaks[1] = _ceiling[up];
                breaks[2] = _floor[down];
                breaks[3] = _ceiling[down];
                double total = water + _boxes[down].Volume(heads[down]);
                level = TiltedBox.CommonLevel(_boxes[up], _boxes[down], breaks, total);
            }

            return SimMath.Max(water - _boxes[up].Volume(SimMath.Max(level, sill)), 0.0);
        }

        /// <summary>
        /// Whether two arrays hold the same numbers, one for one: how the Godot game's packed
        /// arrays compare with ==.
        /// </summary>
        private static bool Same(double[] a, double[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int index = 0; index < a.Length; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
