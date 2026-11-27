using System;
using System.Collections.Generic;
using System.Globalization;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The flooding's invariants (§5b.1, #619), checked at every step a WatchedStepper takes:
    /// it reads each step, never moves water, so a bake watched is the bake unwatched, step
    /// for step. Each breach is counted per invariant, with the worst and where it stood, for
    /// a test to assert and a probe to print — a step's once a step begins from where it
    /// came to, its own otherwise counted as tried and not kept (Tried):
    /// CONSERVED — each cell's change is what passed its openings (FloodState.Moved, signed
    /// from an opening's first side to its second), what came over its edges (ShippedWater)
    /// and what its pumps lifted out, and her water adds up to the sea's account, to
    /// Tolerance of the cell's capacity (of all of them, for her total);
    /// DOWNHILL — every opening that moved water moved it from the side whose push stood
    /// higher at the step's start: its head, a held pocket's pressure counted (SinkAir.Lift),
    /// the sea's for the sea, water over a hole in a floor standing no lower than the hole —
    /// or at its end, its head then: a step passes water on down a chain, the sweep's heads
    /// following and a held cell's solved for the step's end, so a side the step fills from
    /// higher up passes on what rises over the other within it (PassedOn counts those); and
    /// the openings are swept in turn, so a side that gave more away through others in the
    /// step may stand lower than its neighbour for the ones after (Swept counts those). The
    /// breaches of a step a bake took outside SinkStepper.Advance, cut to land on a level or
    /// to keep pace with another piece, are counted apart (DOWNHILL_CUT); and every breach of
    /// either through an opening of a cell held stiff whose solve together did not close, let
    /// go to the sweep (SinkStepper.Release), is counted again (RELEASED, #632);
    /// CAPACITY — no cell holds more than its box and the thin surface over its ceiling up to
    /// the highest push about at the step's start (full_surface), nor less than nothing;
    /// FED — a cell's water rises only where something higher feeds it — an opening from a
    /// side standing over it, at the step's start or its end, as DOWNHILL reads them — or a
    /// wave over its edges;
    /// BOYLE — a pocket's air, as the pressure its cells' heads give it (SinkAir) times the
    /// room their water leaves it, at the atmosphere's pressure, falls only by its leak: it
    /// neither gains nor, while all its cells stay trapped, loses more — but a pocket its
    /// cells leave no more room than pocket_least, which SinkAir works out at that room at
    /// least and lets go once under it, the model's floor (Squeezed counts those); one whose
    /// air leaks under pocket_least, which SinkAir counts gone (LetGo); and one whose room
    /// grows past pocket_least from under it, its air read again past what the floor's push
    /// left unread (Floored).
    /// Only the steps a stepper takes are checked: a bake's carrying water into the pieces she
    /// breaks into is not a step.
    /// </summary>
    public sealed class FloodWatch
    {
        public enum Law
        {
            Conserved,
            Downhill,
            DownhillCut,
            Capacity,
            Fed,
            Boyle,
            Released,
        }

        /// <summary>
        /// A breach this small, as a share of the cell's capacity (of a pocket's air), is the
        /// floats' rounding. A held cell's head is solved only until the step's water on it is
        /// out by SinkStepper.SurplusTolerance, a slip the sweep passes on: in a step holding
        /// cells, water no more than that tolerance times their number, moved through an opening
        /// of a held cell or of one beside it, risen in such a cell or held past its box — on a
        /// full cell, whose thin surface is a hundredth of its plan, centimetres of head, more
        /// with a pocket's push — is that slip, not judged.
        /// </summary>
        public const double Tolerance = 1e-6;

        /// <summary>The water an opening may pass, in m³, under which its way is not judged.</summary>
        public const double Slight = 1e-9;

        public static readonly IReadOnlyList<string> Names = new[]
        {
            "conserved", "downhill", "downhill_cut", "capacity", "fed", "boyle", "released",
        };

        /// <summary>How many breaches of each law are kept word for word.</summary>
        public const int KeptCount = 8;

        /// <summary>
        /// Whether the step under way is one SinkStepper.Advance chose, and the cells it let go
        /// (SinkStepper.Release): WatchedStepper sets both.
        /// </summary>
        public bool Advancing = false;
        public List<int> Released = new List<int>();

        /// <summary>
        /// Steps watched, and of them the ones taken outside advance; and the flows that ran
        /// against the step's start but with its end (DOWNHILL).
        /// </summary>
        public int Steps = 0;
        public int CutSteps = 0;
        public int PassedOn = 0;

        /// <summary>The flows against both that ran into a side the sweep had drawn down first (DOWNHILL).</summary>
        public int Swept = 0;

        /// <summary>
        /// Pockets squeezed into less room than pocket_least, their air let go; pockets leaked
        /// under pocket_least, let go; and pockets whose room grew past pocket_least from under
        /// it, the air its floor left unread read again (BOYLE).
        /// </summary>
        public int Squeezed = 0;
        public int LetGo = 0;
        public int Floored = 0;

        /// <summary>Per law: breaches, the worst one's size and the words of the first KeptCount and the worst.</summary>
        public int[] Counts;
        public double[] Worst;
        public List<string> WorstSaid = new List<string>();
        public List<List<string>> Said = new List<List<string>>();

        /// <summary>
        /// Per law, breaches by what breached it — an opening, a cell, a pocket's first cell —
        /// in the order each was first found.
        /// </summary>
        public List<List<KeyValuePair<string, int>>> Tallies = new List<List<KeyValuePair<string, int>>>();

        /// <summary>
        /// Per law, breaches in steps tried and not kept: a step SinkStepper.Advance halved, or a
        /// landing's guess the bake guessed again (they never become her state).
        /// </summary>
        public int[] Tried;

        /// <summary>
        /// Per stepper watched, by the state each of its steps since it last began one came to,
        /// the breaches that step found; and the last state it came to. In the order each
        /// stepper, and each state, was first seen.
        /// </summary>
        private readonly List<SinkStepper> _pendingOrder = new List<SinkStepper>();
        private readonly Dictionary<SinkStepper, List<KeyValuePair<FloodState, List<Breach>>>> _pending =
            new Dictionary<SinkStepper, List<KeyValuePair<FloodState, List<Breach>>>>();
        private readonly Dictionary<SinkStepper, FloodState> _lastOf = new Dictionary<SinkStepper, FloodState>();

        /// <summary>
        /// Of the step begun (Begun): per opening, each side's push at its start — its head, or
        /// the sea's, and its pocket's lift; per cell, its ceiling then; the highest push about;
        /// per pocket by its first cell, its air before the leak and as its pressure times its
        /// room reads it; and what Mark() noted of the cells' water since.
        /// </summary>
        private double[] _push = Array.Empty<double>();
        private double[] _lift = Array.Empty<double>();
        private double[] _ceilings = Array.Empty<double>();
        private double _highest = double.NegativeInfinity;
        private double[] _crests = Array.Empty<double>();
        private int[] _pockets = Array.Empty<int>();
        private double[] _airAfterLeak = Array.Empty<double>();
        private double[] _boyle = Array.Empty<double>();

        /// <summary>
        /// Per pocket begun, by its first cell, the free air its push leaves unread where its
        /// cells' heads leave it less room than pocket_least (FloorHides).
        /// </summary>
        private double[] _hidden = Array.Empty<double>();
        private readonly List<double[]> _marks = new List<double[]>();
        private double _least = 0.0;
        private double _atmosphere = 0.0;

        /// <summary>
        /// The stepper's own: per opening, 1 for a hole in a floor; per cell, its water at any
        /// attitude.
        /// </summary>
        private byte[] _inFloor = Array.Empty<byte>();
        private List<TiltedBox> _boxes = new List<TiltedBox>();

        /// <summary>The last step watched: its stepper, the state it came to and its openings' shares.</summary>
        private SinkStepper? _lastStepper;
        private FloodState? _last;
        private double[] _lastShares = Array.Empty<double>();

        /// <summary>
        /// The breaches the step under way has found; per cell, 1 where it is held or beside a
        /// held cell, and the water the step's solves may slip (Tolerance).
        /// </summary>
        private List<Breach> _stepBreaches = new List<Breach>();
        private byte[] _near = Array.Empty<byte>();
        private double _stepSlip = 0.0;

        public FloodWatch()
        {
            Counts = new int[Names.Count];
            Worst = new double[Names.Count];
            Tried = new int[Names.Count];
            for (int law = 0; law < Names.Count; law++)
            {
                WorstSaid.Add("");
                Said.Add(new List<string>());
                Tallies.Add(new List<KeyValuePair<string, int>>());
            }
        }

        /// <summary>
        /// The step from a state begun by a stepper, turned to it, its air
        /// begun and its wells shipped; its openings in a floor and its
        /// cells' boxes.
        /// </summary>
        public void Begun(
            SinkStepper stepper, SinkAir air, ShippedWater shipped, byte[] inFloor, List<TiltedBox> boxes, FloodState state)
        {
            _marks.Clear();
            _least = air.Least();
            _atmosphere = air.Atmosphere();
            Settle(stepper, state);
            _inFloor = inFloor;
            _boxes = boxes;
            int count = stepper.OpeningNames().Count;
            byte[] holding = air.Holding();
            if (_push.Length != count * 2)
            {
                _push = new double[count * 2];
                _lift = new double[count * 2];
            }

            _highest = state.Sea;
            for (int index = 0; index < count; index++)
            {
                Vec2i sides = stepper.OpeningSides(index);
                for (int side = 0; side < 2; side++)
                {
                    int cell = side == 0 ? sides.X : sides.Y;
                    int other = side == 0 ? sides.Y : sides.X;
                    double push = state.Sea;
                    double lift = 0.0;
                    if (cell != SinkStepper.Outside)
                    {
                        push = state.Heads[cell];
                        if (holding[cell] == 1)
                        {
                            lift = air.Lift(cell, other, state.Heads);
                        }
                    }

                    _push[(index * 2) + side] = push + lift;
                    _lift[(index * 2) + side] = lift;
                    _highest = SimMath.Max(_highest, push);
                }
            }

            if (_crests.Length != state.Heads.Length)
            {
                _crests = new double[state.Heads.Length];
            }

            for (int cell = 0; cell < state.Heads.Length; cell++)
            {
                _crests[cell] = shipped.Highest(cell);
                _highest = SimMath.Max(_highest, SimMath.Max(state.Heads[cell], _crests[cell]));
            }

            _ceilings = (double[])stepper.Ceilings().Clone();
            _pockets = (int[])air.PocketOf().Clone();
            _airAfterLeak = (double[])air.PocketAir().Clone();
            _boyle = PocketAir(stepper, state, state.Air, false);
            _hidden = FloorHides(stepper, state);
        }

        /// <summary>
        /// Notes the cells' water as the step stands: before its wells take the sea's, after, and
        /// before her pumps lift theirs out.
        /// </summary>
        public void Mark(double[] water)
        {
            _marks.Add((double[])water.Clone());
        }

        /// <summary>
        /// Checks the step of some seconds a stepper took from a state to the
        /// next, turned to it, holding some cells, each opening open by its share.
        /// </summary>
        public void Stepped(
            SinkStepper stepper, FloodState state, FloodState next, double seconds, List<int> held, double[] shares)
        {
            Steps += 1;
            if (!Advancing)
            {
                CutSteps += 1;
            }

            _lastStepper = stepper;
            _last = next;
            _lastShares = (double[])shares.Clone();
            _lastOf[stepper] = next;
            _stepBreaches = new List<Breach>();
            if (!_pending.TryGetValue(stepper, out List<KeyValuePair<FloodState, List<Breach>>>? stepsFound))
            {
                stepsFound = new List<KeyValuePair<FloodState, List<Breach>>>();
                _pending.Add(stepper, stepsFound);
                _pendingOrder.Add(stepper);
            }

            int already = stepsFound.FindIndex(entry => ReferenceEquals(entry.Key, next));
            if (already == -1)
            {
                stepsFound.Add(new KeyValuePair<FloodState, List<Breach>>(next, _stepBreaches));
            }
            else
            {
                stepsFound[already] = new KeyValuePair<FloodState, List<Breach>>(next, _stepBreaches);
            }

            string where = Fixed(state.Seconds, 3) + " s (+" + Fixed(seconds, 3) + (Advancing ? "" : ", cut") + ")";
            int cells = next.Water.Length;
            double[] capacity = stepper.Capacities();
            NearHeld(stepper, held, shares, cells);
            double[] shipped = new double[cells];
            double[] pumped = new double[cells];
            for (int cell = 0; cell < cells; cell++)
            {
                shipped[cell] = _marks[1][cell] - _marks[0][cell];
                pumped[cell] = _marks[2][cell] - next.Water[cell];
            }

            double[] into = new double[cells];
            for (int index = 0; index < next.Moved.Length; index++)
            {
                Vec2i sides = stepper.OpeningSides(index);
                if (sides.X != SinkStepper.Outside)
                {
                    into[sides.X] -= next.Moved[index];
                }

                if (sides.Y != SinkStepper.Outside)
                {
                    into[sides.Y] += next.Moved[index];
                }
            }

            byte[] fed = Downhill(stepper, next, held, shipped, shares, where);
            double total = 0.0;
            double totalCapacity = 0.0;
            for (int cell = 0; cell < cells; cell++)
            {
                string named = stepper.CellName(cell);
                double expected = state.Water[cell] + into[cell] + shipped[cell] - pumped[cell];
                double off = SimMath.Abs(next.Water[cell] - expected);
                double room = Tolerance * capacity[cell];
                if (off > room)
                {
                    AddBreach(
                        Law.Conserved,
                        off / capacity[cell],
                        where + ": " + named + " off by " + SimText.Num(off) + " m3 (" + SimText.Num(off / capacity[cell])
                        + " of its " + SimText.Num(capacity[cell]) + " m3; held " + Flag(held.Contains(cell)) + ")");
                }

                total += next.Water[cell] - state.Water[cell];
                totalCapacity += capacity[cell];
                double ceiling = SimMath.Min(_ceilings[cell], stepper.CeilingOf(cell));
                double fullArea = _boxes[cell].FullArea();
                double most = capacity[cell] + (fullArea * SimMath.Max(_highest - ceiling, 0.0));
                double slip = _near[cell] == 1 ? _stepSlip : room;
                if (next.Water[cell] > most + slip || next.Water[cell] < -slip)
                {
                    double past = next.Water[cell] > most ? next.Water[cell] - most : next.Water[cell];
                    AddBreach(
                        Law.Capacity,
                        SimMath.Abs(past) / capacity[cell],
                        where + ": " + named + " holds " + SimText.Num(next.Water[cell]) + " m3 of "
                        + SimText.Num(capacity[cell]) + " (" + SimText.Num(past) + " past; held "
                        + Flag(held.Contains(cell)) + ")");
                }

                double rise = next.Water[cell] - state.Water[cell];
                if (rise > slip && fed[cell] == 0 && shipped[cell] <= 0.0)
                {
                    AddBreach(
                        Law.Fed,
                        rise / capacity[cell],
                        where + ": " + named + " rose " + SimText.Num(rise) + " m3 with nothing higher feeding it (held "
                        + Flag(held.Contains(cell)) + ")");
                }
            }

            double account = next.SeaGiven - state.SeaGiven;
            if (SimMath.Abs(total - account) > Tolerance * totalCapacity)
            {
                AddBreach(
                    Law.Conserved,
                    SimMath.Abs(total - account) / totalCapacity,
                    where + ": her water moved " + SimText.Num(total) + " m3, the sea's account " + SimText.Num(account));
            }

            double[] after = PocketAir(stepper, next, next.Air, true);
            for (int first = 0; first < after.Length; first++)
            {
                if (_pockets.Length <= first || _pockets[first] != first || _boyle[first] <= 0.0)
                {
                    continue;
                }

                double leaked = BoyleBefore(state, first) - _airAfterLeak[first];
                double allowed = _boyle[first] - leaked;
                double gain = after[first] - allowed;
                if (gain < 0.0 && Freed(next, first))
                {
                    continue;
                }

                if (gain < 0.0 && IsSqueezed(stepper, next, first))
                {
                    Squeezed += 1;
                    continue;
                }

                if (gain < 0.0 && HeldAfter(next, first) <= _least)
                {
                    // Leaked under pocket_least: SinkAir counts such a pocket gone, its water moving
                    // as though its air were free — the model's floor, not air lost.
                    LetGo += 1;
                    continue;
                }

                if (gain > 0.0 && _hidden[first] > 0.0)
                {
                    // Its room stood under pocket_least at the step's start, its push worked out at
                    // that room (SinkAir): the air the floor's push left unread is read again once
                    // its room grows past it — air it held all along, not air made.
                    double readAgain = SimMath.Min(gain, _hidden[first]);
                    gain -= readAgain;
                    if (readAgain > Tolerance * SimMath.Max(_boyle[first], 1.0))
                    {
                        Floored += 1;
                    }
                }

                if (SimMath.Abs(gain) > Tolerance * SimMath.Max(_boyle[first], 1.0))
                {
                    AddBreach(
                        Law.Boyle,
                        SimMath.Abs(gain) / SimMath.Max(_boyle[first], 1.0),
                        where + ": " + stepper.CellName(first) + "'s pocket gained " + SimText.Num(gain)
                        + " m3 of free air beyond its leak (" + SimText.Num(_boyle[first]) + ", leak "
                        + SimText.Num(leaked) + ", to " + SimText.Num(after[first]) + ")");
                }
            }
        }

        /// <summary>
        /// Judges every opening that moved water in the step to the next state (DOWNHILL), telling
        /// where; gives per cell 1 where something higher fed it (FED). A flow is downhill
        /// where its side stood over the other at the step's start or end, or where what fed that
        /// side in the step — a wave over its edges, shipped, or a flow judged downhill,
        /// from as high as its own source — stood over the other: the sweep passes water on down
        /// a chain within a step, and a full cell's head is the push it passes on, not a level.
        /// </summary>
        private byte[] Downhill(
            SinkStepper stepper, FloodState next, List<int> held, double[] shipped, double[] shares, string where)
        {
            int cells = next.Water.Length;
            int count = next.Moved.Length;

            // Per opening that moved water: from and to, each side's push at the start and the end.
            double[] ends = new double[count * 4];
            double[] endPush = EndPushes(stepper, next);
            for (int index = 0; index < count; index++)
            {
                double amount = next.Moved[index];
                if (SimMath.Abs(amount) <= Slight)
                {
                    continue;
                }

                bool forward = amount > 0.0;
                Vec2i sides = stepper.OpeningSides(index);
                int fromSide = forward ? sides.X : sides.Y;
                int toSide = forward ? sides.Y : sides.X;
                int at = index * 4;
                ends[at] = forward ? _push[index * 2] : _push[(index * 2) + 1];
                ends[at + 1] = forward ? _push[(index * 2) + 1] : _push[index * 2];
                ends[at + 2] = fromSide == SinkStepper.Outside ? next.Sea : next.Heads[fromSide];
                ends[at + 3] = toSide == SinkStepper.Outside ? next.Sea : next.Heads[toSide];

                // At the step's end too a pocket lifts its water's push, as at its start.
                ends[at + 2] += EndLift(endPush, fromSide, toSide);
                ends[at + 3] += EndLift(endPush, toSide, fromSide);
                if (_inFloor[index] == 1)
                {
                    // Over the hole — its second side — water stands no lower than the hole.
                    double sill = stepper.SillOf(index);
                    int over = at + (forward ? 1 : 0);
                    ends[over] = SimMath.Max(ends[over], sill);
                    ends[over + 2] = SimMath.Max(ends[over + 2], sill);
                }
            }

            // What feeds each cell in the step, as high as it stood: a wave over its edges, and
            // every flow judged downhill into it, from as high as its side or what fed that.
            double[] feeds = new double[cells];
            Array.Fill(feeds, double.NegativeInfinity);
            for (int cell = 0; cell < cells; cell++)
            {
                if (shipped[cell] > 0.0)
                {
                    feeds[cell] = _crests[cell];
                }
            }

            // What each cell gave away through its openings in the step.
            double[] gave = new double[cells];
            for (int index = 0; index < count; index++)
            {
                double amount = next.Moved[index];
                Vec2i sides = stepper.OpeningSides(index);
                int giver = amount > 0.0 ? sides.X : sides.Y;
                if (giver != SinkStepper.Outside)
                {
                    gave[giver] += SimMath.Abs(amount);
                }
            }

            byte[] downhill = new byte[count];
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int index = 0; index < count; index++)
                {
                    double amount = next.Moved[index];
                    if (SimMath.Abs(amount) <= Slight || downhill[index] == 1)
                    {
                        continue;
                    }

                    Vec2i sides = stepper.OpeningSides(index);
                    if (SimMath.Abs(amount) <= Slip(sides))
                    {
                        continue;
                    }

                    int fromSide = amount > 0.0 ? sides.X : sides.Y;
                    int toSide = amount > 0.0 ? sides.Y : sides.X;
                    int at = index * 4;
                    double source = SimMath.Max(ends[at], ends[at + 2]);
                    if (fromSide != SinkStepper.Outside)
                    {
                        source = SimMath.Max(source, feeds[fromSide]);
                    }

                    if (ends[at] <= ends[at + 1] && ends[at + 2] <= ends[at + 3])
                    {
                        if (source <= SimMath.Min(ends[at + 1], ends[at + 3]))
                        {
                            continue;
                        }
                    }

                    downhill[index] = 1;
                    changed = true;
                    if (toSide != SinkStepper.Outside)
                    {
                        feeds[toSide] = SimMath.Max(feeds[toSide], source);
                    }
                }
            }

            byte[] fed = new byte[cells];
            for (int cell = 0; cell < cells; cell++)
            {
                fed[cell] = shipped[cell] > 0.0 ? (byte)1 : (byte)0;
            }

            for (int index = 0; index < count; index++)
            {
                double amount = next.Moved[index];
                if (SimMath.Abs(amount) <= Slight)
                {
                    continue;
                }

                bool forward = amount > 0.0;
                Vec2i sides = stepper.OpeningSides(index);
                int fromSide = forward ? sides.X : sides.Y;
                int toSide = forward ? sides.Y : sides.X;
                int at = index * 4;
                double fromPush = ends[at];
                double toPush = ends[at + 1];
                if (SimMath.Abs(amount) <= Slip(sides))
                {
                    // Not judged, and not a breach of FED where it feeds a cell.
                    if (toSide != SinkStepper.Outside)
                    {
                        fed[toSide] = 1;
                    }

                    continue;
                }

                if (downhill[index] == 1)
                {
                    if (toSide != SinkStepper.Outside)
                    {
                        fed[toSide] = 1;
                    }

                    if (fromPush <= toPush)
                    {
                        PassedOn += 1;
                    }

                    continue;
                }

                if (toSide != SinkStepper.Outside && gave[toSide] - SimMath.Abs(amount) >= SimMath.Abs(amount))
                {
                    // The sweep's order: the side it came to gave more away elsewhere in the step,
                    // standing lower for the openings swept after that.
                    fed[toSide] = 1;
                    Swept += 1;
                    continue;
                }

                string words = where + ": " + stepper.OpeningNames()[index] + " passed " + SimText.Num(SimMath.Abs(amount))
                    + " m3 from " + SideName(stepper, fromSide) + " to " + SideName(stepper, toSide) + ", up "
                    + SimText.Num(toPush - fromPush) + " m (share " + SimText.Num(index < shares.Length ? shares[index] : -1.0)
                    + "; " + SidesSaid(index, fromSide, toSide, forward, next, held) + ")";
                AddBreach(Advancing ? Law.Downhill : Law.DownhillCut, toPush - fromPush, words);
                if (Released.Contains(fromSide) || Released.Contains(toSide))
                {
                    AddBreach(Law.Released, toPush - fromPush, words);
                }
            }

            return fed;
        }

        /// <summary>
        /// Per cell, the push of the pocket begun that holds it at the next state, its air and its
        /// cells' heads as the step left them (SinkAir's push: its air over the room the heads
        /// leave it, at no less room than pocket_least, times the atmosphere's pressure); 0 for a
        /// cell in none, freed, or in a pocket whose air is under pocket_least.
        /// </summary>
        private double[] EndPushes(SinkStepper stepper, FloodState next)
        {
            int cells = next.Water.Length;
            double[] found = new double[cells];
            double[] capacity = stepper.Capacities();
            double[] held = new double[cells];
            double[] room = new double[cells];
            for (int cell = 0; cell < SimMath.Min(cells, _pockets.Length); cell++)
            {
                int first = _pockets[cell];
                if (first == -1 || next.Air[cell] < 0.0)
                {
                    continue;
                }

                held[first] += next.Air[cell];
                room[first] += SimMath.Max(capacity[cell] - stepper.VolumeAt(cell, next.Heads[cell]), 0.0);
            }

            for (int cell = 0; cell < SimMath.Min(cells, _pockets.Length); cell++)
            {
                int first = _pockets[cell];
                if (first == -1 || next.Air[cell] < 0.0 || held[first] <= _least)
                {
                    continue;
                }

                found[cell] = _atmosphere * ((held[first] / SimMath.Max(room[first], _least)) - 1.0);
            }

            return found;
        }

        /// <summary>
        /// The lift the end's push gives a side's water across an opening to
        /// the other: none to a cell of its own pocket, nor for the sea.
        /// </summary>
        private double EndLift(double[] endPush, int side, int other)
        {
            if (side == SinkStepper.Outside || side >= _pockets.Length || _pockets[side] == -1)
            {
                return 0.0;
            }

            if (other != SinkStepper.Outside && _pockets[other] == _pockets[side])
            {
                return 0.0;
            }

            return endPush[side];
        }

        /// <summary>
        /// The water a flow through an opening between two sides may pass either way as the
        /// solve's slip (Tolerance): the step's where a side is held or beside a held cell.
        /// </summary>
        private double Slip(Vec2i sides)
        {
            if (sides.X != SinkStepper.Outside && _near[sides.X] == 1)
            {
                return SimMath.Max(_stepSlip, Slight);
            }

            if (sides.Y != SinkStepper.Outside && _near[sides.Y] == 1)
            {
                return SimMath.Max(_stepSlip, Slight);
            }

            return Slight;
        }

        /// <summary>
        /// Marks for the step the cells held and those an opening open by its share
        /// joins to one of them, and the slip their solves may leave (Tolerance).
        /// </summary>
        private void NearHeld(SinkStepper stepper, List<int> held, double[] shares, int cells)
        {
            if (_near.Length != cells)
            {
                _near = new byte[cells];
            }

            Array.Fill(_near, (byte)0);
            _stepSlip = SinkStepper.SurplusTolerance * held.Count;
            foreach (int cell in held)
            {
                _near[cell] = 1;
            }

            for (int index = 0; index < shares.Length; index++)
            {
                Vec2i sides = stepper.OpeningSides(index);
                if (shares[index] <= 0.0 || sides.X == SinkStepper.Outside || sides.Y == SinkStepper.Outside)
                {
                    continue;
                }

                if (held.Contains(sides.X) || held.Contains(sides.Y))
                {
                    _near[sides.X] = 1;
                    _near[sides.Y] = 1;
                }
            }
        }

        /// <summary>Words for every law: one line each, its breaches, its worst and where.</summary>
        public List<string> Report(string prefix)
        {
            Close();
            List<string> lines = new List<string>();
            lines.Add(
                prefix + " steps: " + Whole(Steps) + " (" + Whole(CutSteps) + " cut), " + Whole(PassedOn)
                + " flows passed on down a chain, " + Whole(Swept) + " into a side swept lower, " + Whole(Squeezed)
                + " pockets squeezed, " + Whole(LetGo) + " let go, " + Whole(Floored) + " read past their floor");
            for (int law = 0; law < Names.Count; law++)
            {
                string also = Tried[law] > 0 ? "; " + Whole(Tried[law]) + " in steps tried and not kept" : "";
                if (Counts[law] == 0)
                {
                    lines.Add(prefix + " " + Names[law] + ": ok" + also);
                    continue;
                }

                lines.Add(
                    prefix + " " + Names[law] + ": " + Whole(Counts[law]) + " breaches" + also + ", worst "
                    + SimText.Num(Worst[law]) + " at " + WorstSaid[law]);
            }

            return lines;
        }

        /// <summary>
        /// At rest, the last step watched: every cell joined to the sea through openings open
        /// and wet — the sea, or a cell standing at it, over the sill — its air free, standing
        /// within some metres of the sea. One line: those that do not, the worst first.
        /// </summary>
        public List<string> AtRest(double keep)
        {
            List<string> lines = new List<string>();
            if (_last == null || _lastStepper == null)
            {
                return lines;
            }

            SinkStepper stepper = _lastStepper;
            FloodState state = _last;
            int cells = state.Water.Length;
            byte[] reached = new byte[cells];
            List<int> found = new List<int>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int index = 0; index < state.Moved.Length; index++)
                {
                    if (_lastShares[index] <= 0.0)
                    {
                        continue;
                    }

                    Vec2i sides = stepper.OpeningSides(index);
                    double sill = stepper.SillOf(index);
                    for (int side = 0; side < 2; side++)
                    {
                        int from = side == 0 ? sides.X : sides.Y;
                        int to = side == 0 ? sides.Y : sides.X;
                        if (to == SinkStepper.Outside || reached[to] == 1 || state.Air[to] >= 0.0)
                        {
                            continue;
                        }

                        if (from != SinkStepper.Outside && reached[from] == 0)
                        {
                            continue;
                        }

                        if (state.Sea <= sill || stepper.FloorOf(to) >= state.Sea)
                        {
                            continue;
                        }

                        reached[to] = 1;
                        found.Add(to);
                        changed = true;
                    }
                }
            }

            List<string> off = new List<string>();
            double worstOff = 0.0;
            foreach (int cell in found)
            {
                double apart = state.Heads[cell] - state.Sea;
                if (SimMath.Abs(apart) > keep)
                {
                    worstOff = SimMath.Max(worstOff, SimMath.Abs(apart));
                    off.Add(stepper.CellName(cell) + " " + (apart >= 0.0 ? "+" : "") + Fixed(apart, 3) + " m");
                }
            }

            if (off.Count == 0)
            {
                lines.Add("at_rest: ok (" + Whole(found.Count) + " cells open to the sea)");
            }
            else
            {
                lines.Add(
                    "at_rest: " + Whole(off.Count) + " of " + Whole(found.Count)
                    + " cells open to the sea stand off it, worst " + Fixed(worstOff, 3) + " m: "
                    + string.Join(", ", off.GetRange(0, SimMath.Min(off.Count, 12))));
            }

            return lines;
        }

        /// <summary>Every breach of a law in words: the first KeptCount and the worst.</summary>
        public List<string> Breaches(Law law)
        {
            Close();
            int at = (int)law;
            List<string> found = new List<string>(Said[at]);
            if (Counts[at] > KeptCount)
            {
                found.Add("worst: " + WorstSaid[at]);
            }

            if (Counts[at] > 0)
            {
                List<string> by = new List<string>();
                foreach (KeyValuePair<string, int> tally in Tallies[at])
                {
                    by.Add(tally.Key + " " + Whole(tally.Value));
                }

                found.Add("by: " + string.Join(", ", by));
            }

            return found;
        }

        private void AddBreach(Law law, double size, string words)
        {
            _stepBreaches.Add(new Breach(law, size, words));
        }

        /// <summary>
        /// Counts the breaches of the step of a stepper that came to a state — kept,
        /// as a step now begins from it — and those of its other steps since it last began one
        /// as tried.
        /// </summary>
        private void Settle(SinkStepper stepper, FloodState state)
        {
            if (!_pending.TryGetValue(stepper, out List<KeyValuePair<FloodState, List<Breach>>>? stepsFound))
            {
                return;
            }

            foreach (KeyValuePair<FloodState, List<Breach>> cameTo in stepsFound)
            {
                foreach (Breach found in cameTo.Value)
                {
                    if (ReferenceEquals(cameTo.Key, state))
                    {
                        Count(found.Law, found.Size, found.Words);
                    }
                    else
                    {
                        Tried[(int)found.Law] += 1;
                    }
                }
            }

            _pending.Remove(stepper);
            _pendingOrder.Remove(stepper);
        }

        /// <summary>Settles every stepper's last step as kept: the state it ended at.</summary>
        public void Close()
        {
            foreach (SinkStepper stepper in new List<SinkStepper>(_pendingOrder))
            {
                Settle(stepper, _lastOf[stepper]);
            }
        }

        private void Count(Law law, double size, string words)
        {
            int at = (int)law;
            Counts[at] += 1;
            string subject = Slice(Slice(words, ": ", 1), " ", 0);
            List<KeyValuePair<string, int>> tallies = Tallies[at];
            int tallied = tallies.FindIndex(entry => entry.Key == subject);
            if (tallied == -1)
            {
                tallies.Add(new KeyValuePair<string, int>(subject, 1));
            }
            else
            {
                tallies[tallied] = new KeyValuePair<string, int>(subject, tallies[tallied].Value + 1);
            }

            if (Said[at].Count < KeptCount)
            {
                Said[at].Add(words);
            }

            if (size > Worst[at])
            {
                Worst[at] = size;
                WorstSaid[at] = words;
            }
        }

        /// <summary>
        /// Both sides of an opening in words, from one to the other — its
        /// first to its second where forward: each's head and pocket's lift at the step's
        /// start, its head at the next state's and whether the step held it.
        /// </summary>
        private string SidesSaid(int index, int from, int to, bool forward, FloodState next, List<int> held)
        {
            List<string> words = new List<string>();
            for (int at = 0; at < 2; at++)
            {
                int side = at == 0 ? from : to;
                int slot = (index * 2) + (forward == (at == 0) ? 0 : 1);
                double lift = _lift[slot];
                double end = side == SinkStepper.Outside ? next.Sea : next.Heads[side];
                words.Add(
                    Fixed(_push[slot] - lift, 4) + "+" + Fixed(lift, 4) + " then " + Fixed(end, 4)
                    + (held.Contains(side) ? " held" : ""));
            }

            return string.Join(" -> ", words);
        }

        private static string SideName(SinkStepper stepper, int side)
        {
            return side == SinkStepper.Outside ? "the sea" : stepper.CellName(side);
        }

        /// <summary>
        /// Per pocket begun, by its first cell, its air as a state's heads squeeze it,
        /// times the room its cells' water leaves it, at the atmosphere's pressure: its free air
        /// as Boyle's law reads the push it gives (SinkAir) — over the cells of it that the air
        /// given still holds trapped, the air it gives them, or, where not ended,
        /// the pocket's air before its leak.
        /// </summary>
        private double[] PocketAir(SinkStepper stepper, FloodState state, double[] air, bool ended)
        {
            double[] found = new double[_pockets.Length];
            double[] capacity = stepper.Capacities();
            for (int first = 0; first < _pockets.Length; first++)
            {
                if (_pockets[first] != first)
                {
                    continue;
                }

                double held = 0.0;
                double byHeads = 0.0;
                double byWater = 0.0;
                for (int cell = 0; cell < _pockets.Length; cell++)
                {
                    if (_pockets[cell] != first || (ended && air[cell] < 0.0))
                    {
                        continue;
                    }

                    held += air[cell];
                    byHeads += SimMath.Max(capacity[cell] - stepper.VolumeAt(cell, state.Heads[cell]), 0.0);
                    byWater += SimMath.Max(capacity[cell] - state.Water[cell], 0.0);
                }

                if (held <= _least)
                {
                    continue;
                }

                found[first] = held * byWater / SimMath.Max(byHeads, _least);
            }

            return found;
        }

        /// <summary>
        /// Per pocket of a state begun, by its first cell, the free air its push leaves
        /// unread: SinkAir works a pocket's push out at no less room than pocket_least, so where
        /// its cells' heads leave it less, its air as that push reads it (PocketAir) is less
        /// than the air it holds by as much as the room falls short.
        /// </summary>
        private double[] FloorHides(SinkStepper stepper, FloodState state)
        {
            double[] found = new double[_pockets.Length];
            double[] capacity = stepper.Capacities();
            for (int first = 0; first < _pockets.Length; first++)
            {
                if (_pockets[first] != first || _boyle[first] <= 0.0)
                {
                    continue;
                }

                double held = 0.0;
                double byHeads = 0.0;
                for (int cell = 0; cell < _pockets.Length; cell++)
                {
                    if (_pockets[cell] == first)
                    {
                        held += state.Air[cell];
                        byHeads += SimMath.Max(capacity[cell] - stepper.VolumeAt(cell, state.Heads[cell]), 0.0);
                    }
                }

                if (byHeads < _least)
                {
                    found[first] = SimMath.Max(held - _boyle[first], 0.0);
                }
            }

            return found;
        }

        /// <summary>The air a pocket's cells still trapped at the next state hold.</summary>
        private double HeldAfter(FloodState next, int first)
        {
            double held = 0.0;
            for (int cell = 0; cell < _pockets.Length; cell++)
            {
                if (_pockets[cell] == first && next.Air[cell] >= 0.0)
                {
                    held += next.Air[cell];
                }
            }

            return held;
        }

        /// <summary>
        /// Whether a cell of a pocket has its air free at the next state: its share of
        /// the pocket's air let out, not lost.
        /// </summary>
        private bool Freed(FloodState next, int first)
        {
            for (int cell = 0; cell < _pockets.Length; cell++)
            {
                if (_pockets[cell] == first && next.Air[cell] < 0.0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a pocket's cells leave it no more room than pocket_least at
        /// the next state: SinkAir counts no pocket's room under that (its push is worked out at it
        /// at least) and lets go the air of one squeezed into less (SinkAir.Settle).
        /// </summary>
        private bool IsSqueezed(SinkStepper stepper, FloodState next, int first)
        {
            double[] capacity = stepper.Capacities();
            double room = 0.0;
            for (int cell = 0; cell < _pockets.Length; cell++)
            {
                if (_pockets[cell] == first)
                {
                    room += SimMath.Max(capacity[cell] - next.Water[cell], 0.0);
                }
            }

            return room <= _least;
        }

        private double BoyleBefore(FloodState state, int first)
        {
            double held = 0.0;
            for (int cell = 0; cell < _pockets.Length; cell++)
            {
                if (_pockets[cell] == first)
                {
                    held += state.Air[cell];
                }
            }

            return held;
        }

        /// <summary>A number with so many digits after its point: GDScript's %.3f.</summary>
        private static string Fixed(double value, int digits)
        {
            return value.ToString("F" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        private static string Whole(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A flag as GDScript's %s writes it.</summary>
        private static string Flag(bool value)
        {
            return value ? "true" : "false";
        }

        /// <summary>Godot's get_slice: the piece at an index of a text cut at a divider, or nothing.</summary>
        private static string Slice(string text, string divider, int index)
        {
            string[] pieces = text.Split(new[] { divider }, StringSplitOptions.None);
            return index < pieces.Length ? pieces[index] : "";
        }

        /// <summary>One breach a step found: its law, its size and its words.</summary>
        private readonly struct Breach
        {
            public readonly Law Law;
            public readonly double Size;
            public readonly string Words;

            public Breach(Law law, double size, string words)
            {
                Law = law;
                Size = size;
                Words = words;
            }
        }
    }
}
