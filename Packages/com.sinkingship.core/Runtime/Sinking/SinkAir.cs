using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The air in her cells (§5b.1): SinkStepper's air stage. A cell's air is free while an
    /// opening gives it a way to the sky — one whose top stands at or over the cell's water,
    /// out to the sea or the sky, the air bubbling up through any water there, or into a
    /// cell not full, whose air it joins, free in turn. Air only rises: through an opening
    /// lying flatter than steep with the cell over it, it passes only into air standing
    /// there, never down into water. Once none does it is trapped, and trapped cells that
    /// touch through a dry opening — its top over the water on both sides — share one
    /// pocket and one pressure.
    /// Both are read from world heights — the openings' tops, the cells' water — so a hull
    /// upside down traps air against its old floors with no special case. A pocket keeps its
    /// air as the m³ it would fill at the atmosphere's pressure: in the room its cells leave
    /// over their water it is squeezed to a pressure (Boyle's law, at one temperature) that
    /// pushes back on the water coming in (Lift), and it leaks out through each of its cells'
    /// leak areas — rivets, seams — by the orifice law, at what the pocket stands over the
    /// sea outside the cell's highest corner. The research's simple form for a step of
    /// seconds: free or trapped, plus one slow leak. Pressures are metres of sea, as heads
    /// are. Only +, −, ×, ÷ and square roots on 64-bit floats run here (D4, R21).
    /// Ship-local metres along the world's up from her origin, as SinkStepper's.
    /// What the Godot game keeps only to hand the extension (SinkNative) — turned_all, faces,
    /// pockets and the one list of every pocket's cells — is not here. The class is open, as
    /// the Godot game's is, to the test that puts a pocket of its own pushing in its place
    /// (Lift).
    /// </summary>
    public class SinkAir
    {
        /// <summary>FloodState.Air of a cell whose air is free.</summary>
        public const double Free = -1.0;

        /// <summary>The other side of an opening to the sea or the sky (SinkStepper.Outside).</summary>
        public const int Outside = -1;

        /// <summary>
        /// The sine of 45°: an opening whose face turns further than this toward the world's up
        /// lies flat, and air passes it only upward.
        /// </summary>
        public const double SqrtHalf = 0.7071067811865476;

        private readonly bool _on;

        /// <summary>
        /// The atmosphere's pressure as metres of sea; the free air a square metre of leak
        /// passes a second per root metre of sea it is pushed by, at the atmosphere's
        /// pressure; and the least air a pocket holds.
        /// </summary>
        private readonly double _atmosphere;
        private readonly double _speed;
        private readonly double _least;

        /// <summary>
        /// Per cell: its water at any attitude (the stepper's, turned with it), the water it
        /// holds full, the area its air leaks through, and the openings that touch it.
        /// Added cell by cell, and read as arrays once Close has been called.
        /// </summary>
        private readonly List<TiltedBox> _addedBoxes = new List<TiltedBox>();
        private readonly List<double> _addedCapacity = new List<double>();
        private readonly List<double> _addedLeaks = new List<double>();
        private TiltedBox[] _boxes = Array.Empty<TiltedBox>();
        private double[] _capacity = Array.Empty<double>();
        private double[] _leaks = Array.Empty<double>();
        private int[][] _touching = Array.Empty<int[]>();

        /// <summary>
        /// Per opening, in the stepper's order: its sides, the seconds it takes to shut from the
        /// hit (0 for one that stays as it is, under 0 for one shut until it fails), the ship
        /// axis it is flat across and which way along it its first side lies (1 or -1); and at
        /// the attitude last turned to its top,
        /// and the way air passes it — 1 up from its first side only, -1 up from its second
        /// only, 0 either way. Added opening by opening, and read as arrays once Close has
        /// been called.
        /// </summary>
        private readonly List<int> _addedFirst = new List<int>();
        private readonly List<int> _addedSecond = new List<int>();
        private readonly List<double> _addedShutTime = new List<double>();
        private readonly List<int> _addedAxis = new List<int>();
        private readonly List<double> _addedFacing = new List<double>();
        private int[] _first = Array.Empty<int>();
        private int[] _second = Array.Empty<int>();
        private double[] _shutTime = Array.Empty<double>();
        private int[] _axis = Array.Empty<int>();
        private double[] _facing = Array.Empty<double>();
        private double[] _top = Array.Empty<double>();
        private int[] _upward = Array.Empty<int>();

        /// <summary>
        /// For the step begun (Begin): each cell's pocket — its first cell — or -1 for free air;
        /// and by its first cell, each pocket's air once the step's leak is out, and its cells.
        /// </summary>
        private int[] _pocket = Array.Empty<int>();
        private double[] _air = Array.Empty<double>();
        private int[][] _members = Array.Empty<int[]>();

        /// <summary>
        /// The push each pocket was last worked out at, by its first cell, and the heads of its
        /// cells it was worked out from: a solve asks it again at every opening of a cell.
        /// </summary>
        private double[] _pushed = Array.Empty<double>();
        private double[] _pushedAt = Array.Empty<double>();

        /// <summary>
        /// Per cell, for the step begun: 1 where its water is held by a pocket (Holding), and 1
        /// where no head but its own moves its push (Alone).
        /// </summary>
        private byte[] _holding = Array.Empty<byte>();
        private byte[] _alone = Array.Empty<byte>();

        public SinkAir(SeaPhysics sea)
        {
            _on = sea.Air;
            _atmosphere = sea.AirPressure / (sea.SeaDensity * sea.Gravity);
            _speed = sea.Discharge * SimMath.Sqrt(2.0 * sea.Gravity * sea.SeaDensity / sea.AirDensity);
            _least = sea.PocketLeast;
        }

        /// <summary>
        /// Adds a cell: its water's box, the water it holds full, and the area its air
        /// leaks through.
        /// </summary>
        public void AddCell(TiltedBox box, double capacity, double leakArea)
        {
            _addedBoxes.Add(box);
            _addedCapacity.Add(capacity);
            _addedLeaks.Add(leakArea);
        }

        /// <summary>
        /// Adds an opening between a first and a second side — a cell each, or Outside —
        /// that the ship shuts over shutTime seconds from the hit, 0 for never: flat
        /// across a ship axis, the first lying along it the way of facing's
        /// sign.
        /// </summary>
        public void AddOpening(int first, int second, double shutTime, int axis, double facing)
        {
            _addedFirst.Add(first);
            _addedSecond.Add(second);
            _addedShutTime.Add(shutTime);
            _addedAxis.Add(axis);
            _addedFacing.Add(facing);
        }

        /// <summary>
        /// Done adding: each cell's openings, by index, as touching has them — the stepper's
        /// own rows, which it fills anew as openings give way.
        /// </summary>
        public void Close(int[][] touching)
        {
            _boxes = _addedBoxes.ToArray();
            _capacity = _addedCapacity.ToArray();
            _leaks = _addedLeaks.ToArray();
            _first = _addedFirst.ToArray();
            _second = _addedSecond.ToArray();
            _shutTime = _addedShutTime.ToArray();
            _axis = _addedAxis.ToArray();
            _facing = _addedFacing.ToArray();
            _touching = touching;
            _top = new double[_first.Length];
            _upward = new int[_first.Length];
            _pocket = new int[_boxes.Length];
            Array.Fill(_pocket, -1);
            _air = new double[_boxes.Length];
            _members = new int[_boxes.Length][];
            _pushed = new double[_boxes.Length];
            _pushedAt = new double[_boxes.Length];
            _holding = new byte[_boxes.Length];
            _alone = new byte[_boxes.Length];
        }

        /// <summary>
        /// An opening turned to the attitude where the world's up is up in
        /// the ship's axes: its highest corner at top.
        /// </summary>
        public void Turned(int index, double top, double[] up)
        {
            _top[index] = top;
            double rise = _axis[index] >= 0 ? up[_axis[index]] * _facing[index] : 0.0;
            _upward[index] = rise > SqrtHalf ? -1 : (rise < -SqrtHalf ? 1 : 0);
        }

        /// <summary>
        /// The air of every cell of a state, whose water is where it starts: free, or
        /// all its room's air at the atmosphere's pressure, trapped.
        /// </summary>
        public void Start(FloodState state)
        {
            byte[] free = FreeCells(state);
            state.Air = new double[_boxes.Length];
            for (int cell = 0; cell < _boxes.Length; cell++)
            {
                state.Air[cell] = free[cell] == 1 ? Free : Room(cell, state.Water[cell]);
            }
        }

        /// <summary>
        /// Begins a step of seconds from a state, the boxes turned to its
        /// attitude: its trapped cells cut into pockets, each with its air less what it leaks
        /// over the step at the pressure it starts it under — out first, so the water the step
        /// moves comes in behind it rather than a step late.
        /// </summary>
        public void Begin(FloodState state, double seconds)
        {
            Array.Fill(_pocket, -1);
            Array.Fill(_pushedAt, double.NaN);
            Array.Fill(_holding, (byte)0);
            Array.Fill(_alone, (byte)1);
            if (!_on)
            {
                return;
            }

            List<int> members = new List<int>();
            for (int first = 0; first < _boxes.Length; first++)
            {
                if (state.Air[first] < 0.0 || _pocket[first] != -1)
                {
                    continue;
                }

                members.Clear();
                members.Add(first);
                _pocket[first] = first;
                int at = 0;
                while (at < members.Count)
                {
                    int cell = members[at];
                    at++;
                    foreach (int index in _touching[cell])
                    {
                        int other = _first[index] == cell ? _second[index] : _first[index];
                        if (other == Outside || state.Air[other] < 0.0 || _pocket[other] != -1)
                        {
                            continue;
                        }

                        if (Reaches(cell, other, index, state) && Reaches(other, cell, index, state))
                        {
                            members.Add(other);
                            _pocket[other] = first;
                        }
                    }
                }

                double air = 0.0;
                foreach (int cell in members)
                {
                    air += state.Air[cell];
                }

                _members[first] = members.ToArray();
                _air[first] = air;
                if (members.Count > 1)
                {
                    foreach (int cell in members)
                    {
                        _alone[cell] = 0;
                    }
                }

                if (seconds > 0.0)
                {
                    _air[first] = SimMath.Max(air - (Leak(first, state) * seconds), 0.0);

                    // Its push was worked out with the air it had before the leak.
                    foreach (int cell in members)
                    {
                        _pushedAt[cell] = double.NaN;
                    }
                }
            }

            for (int cell = 0; cell < _boxes.Length; cell++)
            {
                _holding[cell] = Holds(cell) ? (byte)1 : (byte)0;
            }
        }

        /// <summary>
        /// Per cell, 1 where its water is held by a pocket in the step begun (Holds) — only
        /// then does its pocket lift its push (Lift) — else 0: read, never written.
        /// </summary>
        public byte[] Holding()
        {
            return _holding;
        }

        /// <summary>
        /// Per cell, 1 where in the step begun no head but its own moves the push lifting its
        /// water (Lift) — its air free, or a pocket of its own — 0 where another cell of its
        /// pocket's does: read, never written.
        /// </summary>
        public byte[] Alone()
        {
            return _alone;
        }

        /// <summary>
        /// The step begun's pockets as FloodWatch reads them: each cell's pocket, by its
        /// first cell, -1 for none; and each pocket's air by its first cell. The first two of
        /// what the Godot game's pockets() hands its extension.
        /// </summary>
        public int[] PocketOf()
        {
            return _pocket;
        }

        public double[] PocketAir()
        {
            return _air;
        }

        /// <summary>The atmosphere's pressure as metres of sea, and the least air a pocket holds.</summary>
        public double Atmosphere()
        {
            return _atmosphere;
        }

        public double Least()
        {
            return _least;
        }

        /// <summary>Whether a cell's water is held by a pocket in the step begun.</summary>
        public bool Holds(int cell)
        {
            return _pocket[cell] != -1 && _air[_pocket[cell]] > _least;
        }

        /// <summary>Whether a and b are cells of one pocket in the step begun.</summary>
        public bool Shared(int a, int b)
        {
            return a != Outside && b != Outside && _pocket[a] != -1 && _pocket[a] == _pocket[b];
        }

        /// <summary>The cells of a cell's pocket, itself among them; none for free air.</summary>
        public int[] Members(int cell)
        {
            return _pocket[cell] != -1 ? _members[_pocket[cell]] : Array.Empty<int>();
        }

        /// <summary>
        /// Per cell, 1 where the water's flow can move with the pressure of a cell's
        /// pocket in the step begun: a cell of the pocket, or one an opening joins to one of
        /// them. Every other cell's flows stand as they were.
        /// </summary>
        public byte[] Reached(int cell)
        {
            byte[] found = new byte[_boxes.Length];
            foreach (int member in Members(cell))
            {
                found[member] = 1;
                foreach (int index in _touching[member])
                {
                    int other = _first[index] == member ? _second[index] : _first[index];
                    if (other != Outside)
                    {
                        found[other] = 1;
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// How far over a cell's water its pocket's pressure stands, in metres of sea,
        /// across an opening to another — none to a cell of the same pocket — with the
        /// cells' heads at heads: what lifts its water's push.
        /// </summary>
        public virtual double Lift(int cell, int other, double[] heads)
        {
            if (cell == Outside)
            {
                return 0.0;
            }

            int pocket = _pocket[cell];

            // None, or one it shares with the other side (Shared).
            if (pocket == -1 || (other != Outside && _pocket[other] == pocket))
            {
                return 0.0;
            }

            return Push(pocket, heads);
        }

        /// <summary>
        /// Every cell's pocket's pressure with a state's heads, the boxes turned to its
        /// attitude and a step of none begun from it: in metres of sea over nothing — the
        /// atmosphere's and the push of its squeezed air — or 0 for a cell holding none.
        /// </summary>
        public double[] Pressures(FloodState state)
        {
            double[] found = new double[_boxes.Length];
            for (int cell = 0; cell < _boxes.Length; cell++)
            {
                if (Holds(cell))
                {
                    found[cell] = _atmosphere + Push(_pocket[cell], state.Heads);
                }
            }

            return found;
        }

        /// <summary>
        /// Settles the next state's air once the step begun has moved the water and turned her:
        /// each pocket's air shared out over the room its cells have left; then which cells are
        /// free, and those newly trapped holding their room's air at the atmosphere's pressure.
        /// </summary>
        public void Settle(FloodState next)
        {
            if (!_on)
            {
                return;
            }

            double[] rooms = new double[_boxes.Length];
            for (int cell = 0; cell < _boxes.Length; cell++)
            {
                if (_pocket[cell] != -1)
                {
                    rooms[_pocket[cell]] += Room(cell, next.Water[cell]);
                }
            }

            byte[] free = FreeCells(next);
            for (int cell = 0; cell < _boxes.Length; cell++)
            {
                int first = _pocket[cell];
                if (free[cell] == 1)
                {
                    next.Air[cell] = Free;
                }
                else if (first == -1)
                {
                    next.Air[cell] = Room(cell, next.Water[cell]);
                }
                else if (rooms[first] > _least)
                {
                    next.Air[cell] = _air[first] * Room(cell, next.Water[cell]) / rooms[first];
                }
                else
                {
                    // Squeezed to no room: what the solve's slip left of it got out.
                    next.Air[cell] = 0.0;
                }
            }
        }

        /// <summary>
        /// The highest top of a cell's openings at the attitude last turned to: once its
        /// water passes it, nothing lets its air out; minus infinity for a cell with none.
        /// </summary>
        public double HighestTop(int cell)
        {
            double highest = double.NegativeInfinity;
            foreach (int index in _touching[cell])
            {
                highest = SimMath.Max(highest, _top[index]);
            }

            return highest;
        }

        /// <summary>
        /// The free air a pocket leaks a second at a state: through each of its
        /// cells' leak area, by what the pocket stands over the sea outside the cell's highest
        /// corner — the sea's over it, or the atmosphere's where it stands clear — at the
        /// density of the air squeezed to its pressure.
        /// </summary>
        private double Leak(int first, FloodState state)
        {
            double push = Push(first, state.Heads);
            double squeezed = (_atmosphere + push) / _atmosphere;
            double leaked = 0.0;
            foreach (int cell in _members[first])
            {
                double over = push - SimMath.Max(state.Sea - _boxes[cell].Top(), 0.0);
                if (over > 0.0 && _leaks[cell] > 0.0)
                {
                    leaked += _speed * _leaks[cell] * SimMath.Sqrt(over * squeezed);
                }
            }

            return leaked;
        }

        /// <summary>
        /// How far a pocket's pressure stands over the atmosphere's, in metres of
        /// sea, its cells' heads at heads: its air over the room they leave it, times
        /// the atmosphere's; none for a pocket that has all but leaked away.
        /// </summary>
        private double Push(int first, double[] heads)
        {
            double air = _air[first];
            if (air <= _least)
            {
                return 0.0;
            }

            int[] members = _members[first];
            bool same = true;
            foreach (int cell in members)
            {
                same = same && heads[cell] == _pushedAt[cell];
            }

            if (same)
            {
                return _pushed[first];
            }

            double room = 0.0;
            foreach (int cell in members)
            {
                room += SimMath.Max(_capacity[cell] - _boxes[cell].Volume(heads[cell]), 0.0);
                _pushedAt[cell] = heads[cell];
            }

            _pushed[first] = _atmosphere * ((air / SimMath.Max(room, _least)) - 1.0);
            return _pushed[first];
        }

        /// <summary>The room a cell holding water m³ leaves its air, in m³.</summary>
        private double Room(int cell, double water)
        {
            return SimMath.Max(_capacity[cell] - water, 0.0);
        }

        /// <summary>
        /// Per cell of a state, 1 where its air is free: an opening lets it out to the
        /// sea or the sky, or into a cell whose air is free — found until nothing changes.
        /// The Godot game's _free.
        /// </summary>
        private byte[] FreeCells(FloodState state)
        {
            byte[] free = new byte[_boxes.Length];
            if (!_on)
            {
                Array.Fill(free, (byte)1);
                return free;
            }

            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int cell = 0; cell < _boxes.Length; cell++)
                {
                    if (free[cell] == 1)
                    {
                        continue;
                    }

                    foreach (int index in _touching[cell])
                    {
                        int other = _first[index] == cell ? _second[index] : _first[index];
                        if ((other == Outside || free[other] == 1) && Reaches(cell, other, index, state))
                        {
                            free[cell] = 1;
                            changed = true;
                            break;
                        }
                    }
                }
            }

            return free;
        }

        /// <summary>
        /// Whether a cell's air passes an opening into another at
        /// a state: the opening not shut — nor only leaking — its top at or over the
        /// cell's water; through a flat one only rising — from over it, only into air standing
        /// under it, the sea or the other cell's water under its top; and on the other side the
        /// sea, the sky or a cell not full.
        /// </summary>
        private bool Reaches(int cell, int other, int index, FloodState state)
        {
            // Through what only weeps — a seal leaking (SinkFailures) — no air goes free.
            double given = state.Opened[index] >= SinkFailures.GaveWay ? state.Opened[index] : 0.0;
            if (SinkOpenings.OpenShare(_shutTime[index], state.Seconds, given) <= 0.0)
            {
                return false;
            }

            double top = _top[index];
            if (state.Heads[cell] > top)
            {
                return false;
            }

            int upward = _upward[index];
            if (upward != 0 && (upward == 1) != (cell == _first[index]))
            {
                if ((other == Outside ? state.Sea : state.Heads[other]) > top)
                {
                    return false;
                }
            }

            return other == Outside || state.Water[other] < _capacity[other];
        }
    }
}
