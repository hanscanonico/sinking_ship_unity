using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// How the ship moves as a whole (§5b.1): her sinkage, trim and list together — heave,
    /// pitch and roll; she never yaws or drifts. Her lift is the sea's weight her sections
    /// push aside, cut by the sea at whatever attitude she has, acting at their centre;
    /// her weight is her own at her centre of mass, and her water's at the centre of each
    /// cell's water, level with the world — so water running to the low side of a wide cell
    /// takes its weight with it, the free-surface effect. One implicit step moves her: the
    /// push on her and how it changes as she moves — her stiffness: her lift's from her
    /// waterplane, her water's found by turning her a little each way — with her inertia,
    /// the water moving with her and her damping (ShipStructure), solved for where she is
    /// heading, so a long step settles her rather than overshooting, and a capsize carries
    /// on from where she was. In shallow water the bottom pushes back on her lowest points
    /// and drags on them as they slide (Seabed, SH32). Only +, −, ×, ÷ and square roots on
    /// 64-bit floats run here (D4, R21). Ship-local metres, seconds; forces as volumes of
    /// sea, moments as volumes times metres.
    /// The Godot game's NativeMotion, the boxes handed to it and native_off are not here:
    /// this is the path they stood in for.
    /// </summary>
    public sealed class ShipMotion
    {
        /// <summary>How far she is turned to learn how her water's push changes, in radians.</summary>
        public const double Nudge = 1e-3;

        /// <summary>Below this a length, an area or a stiffness is none.</summary>
        public const double Epsilon = 1e-12;

        /// <summary>What LiftUnder gives, by place.</summary>
        public enum Lift
        {
            Volume,
            X,
            Y,
            Z,
            Highest,
            Area,
            Ahead,
            Abeam,
            AheadAhead,
            AheadAbeam,
            AbeamAbeam,
        }

        /// <summary>How many places LiftUnder gives.</summary>
        public const int LiftCount = 11;

        private const int LiftVolume = (int)Lift.Volume;
        private const int LiftX = (int)Lift.X;
        private const int LiftY = (int)Lift.Y;
        private const int LiftZ = (int)Lift.Z;
        private const int LiftHighest = (int)Lift.Highest;
        private const int LiftArea = (int)Lift.Area;
        private const int LiftAhead = (int)Lift.Ahead;
        private const int LiftAbeam = (int)Lift.Abeam;
        private const int LiftAheadAhead = (int)Lift.AheadAhead;
        private const int LiftAheadAbeam = (int)Lift.AheadAbeam;
        private const int LiftAbeamAbeam = (int)Lift.AbeamAbeam;

        private readonly double _g;

        /// <summary>
        /// Per section: where along her and how long; and its outline's points, z then y, from
        /// its first point's place in the run of all of them, so many.
        /// </summary>
        private readonly double[] _x;
        private readonly double[] _length;
        private readonly int[] _first;
        private readonly int[] _count;
        private readonly double[] _points;

        /// <summary>
        /// Per section: its whole outline's shoelace sums — twice its area, and its moments in
        /// z and y times six — and its outline's convex corners, z then y, from their first's
        /// place in the run of all of them, so many: whichever of its points stands highest or
        /// lowest along any up is one of these.
        /// </summary>
        private readonly double[] _whole;
        private readonly int[] _cornerFirst;
        private readonly int[] _cornerCount;
        private readonly double[] _corners;

        /// <summary>
        /// Per point of every outline, three to a point in the run of all of them: the
        /// shoelace's terms for its edge from the point before it round its outline — twice the
        /// area it sweeps, and that times the two points' z and y added — as Lifted works them out
        /// where both stand under the sea.
        /// </summary>
        private readonly double[] _edges;

        /// <summary>How many points of an outline make a stretch (_stretches).</summary>
        private const int Stretch = 8;

        /// <summary>
        /// Per section, its outline's points in stretches of Stretch from its first, the last
        /// shorter: the box about each stretch's points, its least and most z then y, four to a
        /// stretch from the first's place in the run of all of them. Lifted takes a stretch
        /// wholly over or under the sea's line whole.
        /// </summary>
        private readonly int[] _stretchFirst;
        private readonly double[] _stretches;

        /// <summary>
        /// Per section, the box about its whole outline: its least and most z then y, four to a
        /// section. Lifted leaves a section's corners unasked where the box stands it wholly over
        /// or under the sea's line, no higher over it than a section before it stands.
        /// </summary>
        private readonly double[] _outlineBoxes;

        /// <summary>How many of a section's convex corners make a run of them (_cornerRuns).</summary>
        private const int CornerRun = 4;

        /// <summary>
        /// Per section, its convex corners in runs of CornerRun from its first, the last shorter:
        /// the box about each run's corners, its least and most z then y, four to a run from the
        /// first's place in the run of all of them. Lifted tells a section the sea's line cuts by
        /// them (Across).
        /// </summary>
        private readonly int[] _cornerRunFirst;
        private readonly double[] _cornerRuns;

        /// <summary>
        /// Her centre of mass, x, y, z; her own weight as a volume of sea; her inertia for
        /// pitch and roll as that volume times the radius of gyration squared, and the share of
        /// it the water moving with her adds; her damping, heave, pitch, roll: its share of
        /// critical as she rests intact, times her stiffness there; how hard a hull going down is
        /// dragged, and the waterplane it is dragged by.
        /// </summary>
        private readonly double[] _centre;
        private readonly double _own;
        private readonly double _pitchInertia;
        private readonly double _rollInertia;
        private readonly double _added;
        private readonly double[] _damping;
        private readonly double[] _resting;
        private readonly double _drag;
        private readonly double _plan;

        /// <summary>
        /// Where a section's outline crosses the sea's line, along the line then z and y, while
        /// it is cut — more than two only where the line crosses a deckhouse too — and how many
        /// numbers of it are in: never more than three for each of its points.
        /// </summary>
        private readonly double[] _crossings;
        private int _crossed = 0;

        /// <summary>
        /// The last LiftUnder() worked out — the bake asks it again of each state it keeps, to
        /// move her on from it and to measure her bending: the bits of the rotation and the sea
        /// it was asked of, and its answer with each section's share; and the one worked out
        /// before it, asked again where a step is taken over from the state it left, once the
        /// state it came to is measured (SinkStepper.Advance's halvings, SinkBake's landings).
        /// The one let go has the next worked into its arrays, the bits asked are read into
        /// _asking, and the waterplane is summed in _plane: nothing is made as she is stepped.
        /// </summary>
        private long[] _liftAsked = Array.Empty<long>();
        private double[] _liftMade = Array.Empty<double>();
        private double[] _liftShares = Array.Empty<double>();
        private long[] _liftAskedBefore = Array.Empty<long>();
        private double[] _liftMadeBefore = Array.Empty<double>();
        private double[] _liftSharesBefore = Array.Empty<double>();
        private long[] _asking = Array.Empty<long>();
        private readonly double[] _plane = new double[6];

        /// <summary>Where a cell's water has its centre, as Loaded reads each in turn.</summary>
        private readonly double[] _middle = new double[3];

        /// <summary>The bottom under her, or null where the sea is too deep for her to reach it.</summary>
        private readonly Seabed? _seabed;

        /// <summary>
        /// The motion of a structure under the sea's constants, resting intact with the sea
        /// rest up her, level, over a bottom depth under the still sea.
        /// </summary>
        public ShipMotion(ShipStructure structure, SeaPhysics sea, double rest, double depth = double.PositiveInfinity)
        {
            _g = sea.Gravity;
            List<double> xs = new List<double>();
            List<double> lengths = new List<double>();
            List<int> first = new List<int>();
            List<int> count = new List<int>();
            List<double> points = new List<double>();
            List<double> whole = new List<double>();
            List<int> cornerFirst = new List<int>();
            List<int> cornerCount = new List<int>();
            List<double> allCorners = new List<double>();
            foreach (HullSection section in structure.Sections)
            {
                xs.Add(section.X);
                lengths.Add(section.Length);
                first.Add(points.Count);
                count.Add(section.Outline.Length);
                foreach (Vec2 point in section.Outline)
                {
                    points.Add(point.X);
                    points.Add(point.Y);
                }

                Shoelace(section.Outline, whole);
                cornerFirst.Add(allCorners.Count);
                double[] corners = Convex(section.Outline);
                cornerCount.Add(corners.Length / 2);
                allCorners.AddRange(corners);
            }

            _x = xs.ToArray();
            _length = lengths.ToArray();
            _first = first.ToArray();
            _count = count.ToArray();
            _points = points.ToArray();
            _whole = whole.ToArray();
            _cornerFirst = cornerFirst.ToArray();
            _cornerCount = cornerCount.ToArray();
            _corners = allCorners.ToArray();
            _edges = new double[_points.Length / 2 * 3];
            for (int section = 0; section < _first.Length; section++)
            {
                int from = _first[section];
                int outline = _count[section];
                if (outline == 0)
                {
                    continue;
                }

                double z0 = _points[from + ((outline - 1) * 2)];
                double y0 = _points[from + ((outline - 1) * 2) + 1];
                for (int index = 0; index < outline; index++)
                {
                    double z1 = _points[from + (index * 2)];
                    double y1 = _points[from + (index * 2) + 1];
                    double cross = (z0 * y1) - (z1 * y0);
                    int at = ((from / 2) + index) * 3;
                    _edges[at] = cross;
                    _edges[at + 1] = (z0 + z1) * cross;
                    _edges[at + 2] = (y0 + y1) * cross;
                    z0 = z1;
                    y0 = y1;
                }
            }

            _stretchFirst = new int[_first.Length];
            _outlineBoxes = new double[_first.Length * 4];
            List<double> stretches = new List<double>();
            for (int section = 0; section < _first.Length; section++)
            {
                _outlineBoxes[section * 4] = double.PositiveInfinity;
                _outlineBoxes[(section * 4) + 1] = double.NegativeInfinity;
                _outlineBoxes[(section * 4) + 2] = double.PositiveInfinity;
                _outlineBoxes[(section * 4) + 3] = double.NegativeInfinity;
                _stretchFirst[section] = stretches.Count;
                int from = _first[section];
                for (int start = 0; start < _count[section]; start += Stretch)
                {
                    double zLow = double.PositiveInfinity;
                    double zHigh = double.NegativeInfinity;
                    double yLow = double.PositiveInfinity;
                    double yHigh = double.NegativeInfinity;
                    int end = SimMath.Min(start + Stretch, _count[section]);
                    for (int index = start; index < end; index++)
                    {
                        double z = _points[from + (index * 2)];
                        double y = _points[from + (index * 2) + 1];
                        zLow = SimMath.Min(zLow, z);
                        zHigh = SimMath.Max(zHigh, z);
                        yLow = SimMath.Min(yLow, y);
                        yHigh = SimMath.Max(yHigh, y);
                    }

                    _outlineBoxes[section * 4] = SimMath.Min(_outlineBoxes[section * 4], zLow);
                    _outlineBoxes[(section * 4) + 1] = SimMath.Max(_outlineBoxes[(section * 4) + 1], zHigh);
                    _outlineBoxes[(section * 4) + 2] = SimMath.Min(_outlineBoxes[(section * 4) + 2], yLow);
                    _outlineBoxes[(section * 4) + 3] = SimMath.Max(_outlineBoxes[(section * 4) + 3], yHigh);
                    stretches.Add(zLow);
                    stretches.Add(zHigh);
                    stretches.Add(yLow);
                    stretches.Add(yHigh);
                }
            }

            _stretches = stretches.ToArray();
            _cornerRunFirst = new int[_first.Length];
            List<double> cornerRuns = new List<double>();
            for (int section = 0; section < _first.Length; section++)
            {
                _cornerRunFirst[section] = cornerRuns.Count;
                int from = _cornerFirst[section];
                for (int start = 0; start < _cornerCount[section]; start += CornerRun)
                {
                    double zLow = double.PositiveInfinity;
                    double zHigh = double.NegativeInfinity;
                    double yLow = double.PositiveInfinity;
                    double yHigh = double.NegativeInfinity;
                    int end = SimMath.Min(start + CornerRun, _cornerCount[section]);
                    for (int index = start; index < end; index++)
                    {
                        double z = _corners[from + (index * 2)];
                        double y = _corners[from + (index * 2) + 1];
                        zLow = SimMath.Min(zLow, z);
                        zHigh = SimMath.Max(zHigh, z);
                        yLow = SimMath.Min(yLow, y);
                        yHigh = SimMath.Max(yHigh, y);
                    }

                    cornerRuns.Add(zLow);
                    cornerRuns.Add(zHigh);
                    cornerRuns.Add(yLow);
                    cornerRuns.Add(yHigh);
                }
            }

            _cornerRuns = cornerRuns.ToArray();
            int most = 0;
            foreach (int outline in _count)
            {
                most = SimMath.Max(most, outline);
            }

            _crossings = new double[most * 3];
            _centre = structure.MassCentre();
            _own = structure.TotalMass() / sea.SeaDensity;
            _added = structure.AddedMass;
            _pitchInertia = _own * structure.PitchRadius * structure.PitchRadius;
            _rollInertia = _own * structure.RollRadius * structure.RollRadius;
            _damping = new double[] { structure.HeaveDamping, structure.PitchDamping, structure.RollDamping };
            _drag = sea.SinkDrag;
            double[] resting = LiftUnder(Attitude.Level(), rest);
            _plan = resting[LiftArea];
            double[] stiffness = Stiffness(Attitude.Level(), resting);
            _resting = new double[3];
            for (int axis = 0; axis < 3; axis++)
            {
                _resting[axis] = SimMath.Abs(stiffness[axis * 4]);
            }

            if (depth < double.PositiveInfinity)
            {
                List<double> contacts = new List<double>();
                for (int section = 0; section < _x.Length; section++)
                {
                    int from = _cornerFirst[section];
                    for (int index = 0; index < _cornerCount[section]; index++)
                    {
                        contacts.Add(_x[section]);
                        contacts.Add(_corners[from + (index * 2) + 1]);
                        contacts.Add(_corners[from + (index * 2)]);
                    }
                }

                _seabed = new Seabed(depth, _own, sea, contacts.ToArray(), _centre);
            }
        }

        /// <summary>Her centre of mass, x, y, z.</summary>
        public double[] Centre()
        {
            return _centre;
        }

        /// <summary>
        /// Whether her hull rests on the bottom with her rotation and the sea
        /// sea up her.
        /// </summary>
        public bool Grounded(double[] rotation, double sea)
        {
            return _seabed != null && _seabed.Touches(rotation, SeaAt(rotation, 0.0) - sea);
        }

        /// <summary>
        /// How far the highest point of her outline stands over the sea standing sea up
        /// her under a rotation, along the world's up: under it when negative.
        /// </summary>
        public double Highest(double[] rotation, double sea)
        {
            double ux = rotation[3];
            double uy = rotation[4];
            double uz = rotation[5];
            double most = double.NegativeInfinity;
            for (int section = 0; section < _x.Length; section++)
            {
                double along = (ux * _x[section]) - sea;
                int from = _cornerFirst[section];
                for (int index = 0; index < _cornerCount[section]; index++)
                {
                    double height = along + (uz * _corners[from + (index * 2)]) + (uy * _corners[from + (index * 2) + 1]);
                    if (height > most)
                    {
                        most = height;
                    }
                }
            }

            return most;
        }

        /// <summary>
        /// The sea's height up her, along the world's up from her origin, with her rotation
        /// and her centre of mass rise over the sea.
        /// </summary>
        public double SeaAt(double[] rotation, double rise)
        {
            return (rotation[3] * _centre[0]) + (rotation[4] * _centre[1]) + (rotation[5] * _centre[2]) - rise;
        }

        /// <summary>
        /// Moves next — state's water already moved over seconds —
        /// to where she is at the step's end: her rotation, the sea's height up her, her
        /// motion's rates and her roll stiffness. The boxes are her cells' water at any
        /// attitude, left turned to the new one.
        /// </summary>
        public void Move(FloodState state, FloodState next, List<TiltedBox> boxes, double seconds)
        {
            const int Push = (int)Seabed.Pressed.Push;
            const int GroundStiffness = (int)Seabed.Pressed.Stiffness;
            const int GroundDamping = (int)Seabed.Pressed.Damping;
            double[] rotation = state.Rotation;
            double rise = SeaAt(rotation, 0.0) - state.Sea;
            double[] water = next.Water;
            double[] lift = LiftKept(rotation, state.Sea);
            double[] loaded = Loaded(rotation, water, boxes);
            double[] stiffness = Stiffness(rotation, lift);
            double[] held = Held(rotation, loaded);

            // Her water's part: how its push changes as she pitches and rolls a little and it
            // runs within its cells.
            for (int column = 1; column <= 2; column++)
            {
                double[] nudged = column == 1 ? Attitude.Pitched(rotation, Nudge) : Attitude.Rolled(rotation, Nudge);
                double[] moved = Held(nudged, Loaded(nudged, water, boxes));
                for (int row = 0; row < 3; row++)
                {
                    stiffness[(row * 3) + column] -= _g * (moved[row] - held[row]) / Nudge;
                }
            }

            double[] push = Pushed(rotation, lift, held);
            double total = 0.0;
            foreach (double volume in water)
            {
                total += volume;
            }

            double[] inertia =
            {
                (_own + total) * (1.0 + _added),
                _pitchInertia * (1.0 + _added),
                _rollInertia * (1.0 + _added),
            };
            double[] rates = { state.HeaveRate, state.PitchRate, state.RollRate };
            double[] ground = new double[(int)Seabed.Pressed.Size];
            if (_seabed != null)
            {
                ground = _seabed.Press(rotation, rise, rates, _g);
            }

            for (int index = 0; index < 3; index++)
            {
                push[index] += ground[Push + index];
            }

            for (int index = 0; index < 9; index++)
            {
                stiffness[index] += ground[GroundStiffness + index];
            }

            // (inertia + step × damping + step² × stiffness) × rates after = inertia × rates
            // before + step × push: the implicit step.
            double[] system = new double[9];
            double[] given = new double[3];
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    system[(row * 3) + column] =
                        (seconds * seconds * stiffness[(row * 3) + column])
                        + (seconds * ground[GroundDamping + (row * 3) + column]);
                }

                double damping = 2.0 * _damping[row] * SimMath.Sqrt(_resting[row] * inertia[row]);
                double heldBy = ground[GroundStiffness + (row * 4)];
                damping += 2.0 * Seabed.Damping * SimMath.Sqrt(heldBy * inertia[row]);
                if (row == 0)
                {
                    damping += 0.5 * _drag * _plan * SimMath.Abs(rates[0]);
                }

                system[row * 4] += inertia[row] + (seconds * damping);
                given[row] = (inertia[row] * rates[row]) + (seconds * _g * push[row]);
            }

            double[] after = Solved(system, given);
            next.HeaveRate = after[0];
            next.PitchRate = after[1];
            next.RollRate = after[2];
            next.RollStiffness = stiffness[8];
            double[] turned = Attitude.Pitched(rotation, after[1] * seconds);
            next.Rotation = Attitude.Squared(Attitude.Rolled(turned, after[2] * seconds));
            next.Sea = SeaAt(next.Rotation, rise + (after[0] * seconds));
            double[] up = Attitude.Up(next.Rotation);
            foreach (TiltedBox box in boxes)
            {
                box.Turn(up[0], up[1], up[2]);
            }
        }

        /// <summary>
        /// The rise, pitch and roll that would bring her to rest from a rotation with
        /// lift (LiftUnder) and no water of her own, to first order: her push solved
        /// against her stiffness.
        /// </summary>
        public double[] RestTurn(double[] rotation, double[] lift)
        {
            double[] push = Pushed(rotation, lift, new double[] { 0.0, 0.0, 0.0 });
            for (int row = 0; row < 3; row++)
            {
                push[row] *= _g;
            }

            return Solved(Stiffness(rotation, lift), push);
        }

        /// <summary>
        /// The longest step a state can take without her lost stability running away
        /// within it, in seconds, from her roll stiffness: infinite while she is stable.
        /// </summary>
        public double SteadyStep(FloodState state)
        {
            if (state.RollStiffness >= 0.0)
            {
                return double.PositiveInfinity;
            }

            return SimMath.Sqrt(0.5 * _rollInertia * (1.0 + _added) / -state.RollStiffness);
        }

        /// <summary>
        /// Her water in boxes, each cell's water level with the world under
        /// a rotation (each box turned to it here): its volume and its moments about her
        /// origin, x, y, z, as volume times metres.
        /// </summary>
        private double[] Loaded(double[] rotation, double[] water, List<TiltedBox> boxes)
        {
            double[] up = Attitude.Up(rotation);
            double[] loaded = { 0.0, 0.0, 0.0, 0.0 };
            double[] middle = _middle;
            for (int cell = 0; cell < water.Length; cell++)
            {
                double volume = water[cell];
                if (volume <= 0.0)
                {
                    continue;
                }

                TiltedBox box = boxes[cell];

                // Full, it turns with her as a solid: its middle wherever she points.
                if (volume < box.Capacity())
                {
                    box.Turn(up[0], up[1], up[2]);
                }

                box.CentreInto(box.Height(volume), middle);
                loaded[0] += volume;
                for (int axis = 0; axis < 3; axis++)
                {
                    loaded[axis + 1] += volume * middle[axis];
                }
            }

            return loaded;
        }

        /// <summary>
        /// The push of her water, loaded (Loaded), under a rotation: its weight
        /// down, as a volume of sea, and its moments about her centre of mass the way she
        /// pitches — bow up — and rolls — starboard down.
        /// </summary>
        private double[] Held(double[] rotation, double[] loaded)
        {
            double weight = loaded[0];
            double wx = loaded[1] - (weight * _centre[0]);
            double wy = loaded[2] - (weight * _centre[1]);
            double wz = loaded[3] - (weight * _centre[2]);
            double ahead = Attitude.Ahead(rotation, wx, wy, wz);
            double abeam = Attitude.Abeam(rotation, wx, wy, wz);
            return new double[] { -weight, -ahead, (rotation[0] * abeam) - (rotation[6] * ahead) };
        }

        /// <summary>
        /// The whole push on her under a rotation: lift (LiftUnder) up and her
        /// own weight down, as a volume of sea, and the lift's moments about her centre of mass
        /// the way she pitches and rolls; held, her water's (Held), added.
        /// </summary>
        private double[] Pushed(double[] rotation, double[] lift, double[] held)
        {
            double volume = lift[LiftVolume];
            double bx = lift[LiftX] - _centre[0];
            double by = lift[LiftY] - _centre[1];
            double bz = lift[LiftZ] - _centre[2];

            // A force up at a point ahead of her centre lifts her bow; abeam to starboard, it
            // lifts her starboard side.
            double pitching = volume * Attitude.Ahead(rotation, bx, by, bz);
            double heeling = -volume * Attitude.Abeam(rotation, bx, by, bz);
            return new double[]
            {
                volume - _own + held[0],
                pitching + held[1],
                (rotation[0] * heeling) + (rotation[6] * pitching) + held[2],
            };
        }

        /// <summary>
        /// How her lift's push changes as she rises, pitches and rolls, three by three, times
        /// g, negated — her hull's stiffness — under a rotation with lift
        /// (LiftUnder): from the volume she pushes aside, its centre and her waterplane's area
        /// and its first and second moments about her centre of mass. As she turns, her
        /// waterplane gains or loses a wedge and the volume under it swings about her centre.
        /// </summary>
        private double[] Stiffness(double[] rotation, double[] lift)
        {
            double volume = lift[LiftVolume];
            double bx = lift[LiftX] - _centre[0];
            double by = lift[LiftY] - _centre[1];
            double bz = lift[LiftZ] - _centre[2];
            double ahead = Attitude.Ahead(rotation, bx, by, bz);
            double abeam = Attitude.Abeam(rotation, bx, by, bz);
            double high = (rotation[3] * bx) + (rotation[4] * by) + (rotation[5] * bz);
            double area = lift[LiftArea];
            double sAhead = lift[LiftAhead];
            double sAbeam = lift[LiftAbeam];
            double iAhead = lift[LiftAheadAhead];
            double iBoth = lift[LiftAheadAbeam];
            double iAbeam = lift[LiftAbeamAbeam];

            // Her length in the world: forward (aX) and up (aY); she never yaws.
            double aX = rotation[0];
            double aY = rotation[3];
            double[] changes =
            {
                -area,
                -sAhead,
                aX * sAbeam,
                -sAhead,
                (-volume * high) - iAhead,
                (aY * volume * abeam) + (aX * iBoth),
                aX * sAbeam,
                (aX * iBoth) + (aY * volume * abeam),
                -aX * ((aX * volume * high) - (aY * volume * ahead) + (aX * iAbeam)),
            };
            for (int index = 0; index < 9; index++)
            {
                changes[index] *= -_g;
            }

            return changes;
        }

        /// <summary>
        /// Her sections under the sea standing sea up her, under a rotation
        /// (Lift's places): the volume they push aside and its centre, x, y, z; how far the
        /// highest point of her outline stands over the sea — under it when negative; and her
        /// waterplane — each section's chord along the sea swept along her as a strip — its
        /// area and, about her centre of mass along the world's forward and athwartships axes,
        /// its first moments and its second. Each section's own share of the volume goes into
        /// bySection when it has a place for each (HullGirder).
        /// </summary>
        public double[] LiftUnder(double[] rotation, double sea, double[]? bySection = null)
        {
            return (double[])LiftKept(rotation, sea, bySection).Clone();
        }

        /// <summary>
        /// LiftUnder() as its memo keeps it, not copied: read at once and never written — it is
        /// worked into again once two others have been asked (Move, HullGirder.Measure).
        /// </summary>
        internal double[] LiftKept(double[] rotation, double sea, double[]? bySection = null)
        {
            if (_asking.Length != rotation.Length + 1)
            {
                _asking = new long[rotation.Length + 1];
            }

            long[] asked = _asking;
            for (int index = 0; index < rotation.Length; index++)
            {
                asked[index] = BitConverter.DoubleToInt64Bits(rotation[index]);
            }

            asked[rotation.Length] = BitConverter.DoubleToInt64Bits(sea);
            bool wanted = bySection != null && bySection.Length == _x.Length;
            if (!SameBits(asked, _liftAsked) && SameBits(asked, _liftAskedBefore))
            {
                // The one worked out before the last, asked again: the last now, the last before it.
                long[] lastAsked = _liftAsked;
                double[] lastMade = _liftMade;
                double[] lastShares = _liftShares;
                _liftAsked = _liftAskedBefore;
                _liftMade = _liftMadeBefore;
                _liftShares = _liftSharesBefore;
                _liftAskedBefore = lastAsked;
                _liftMadeBefore = lastMade;
                _liftSharesBefore = lastShares;
            }

            if (SameBits(asked, _liftAsked))
            {
                if (wanted)
                {
                    for (int section = 0; section < _x.Length; section++)
                    {
                        bySection![section] = _liftShares[section];
                    }
                }

                return _liftMade;
            }

            // Each section's share, kept with the answer whether asked for or not: worked into the
            // arrays of the one before the last, which is let go.
            long[] keptAsked = _liftAskedBefore.Length == asked.Length ? _liftAskedBefore : new long[asked.Length];
            double[] keptMade = _liftMadeBefore.Length == LiftCount ? _liftMadeBefore : new double[LiftCount];
            double[] keptShares = _liftSharesBefore.Length == _x.Length ? _liftSharesBefore : new double[_x.Length];
            Lifted(rotation, sea, wanted ? bySection! : keptShares, keptMade);
            if (wanted)
            {
                Array.Copy(bySection!, keptShares, _x.Length);
            }

            Array.Copy(asked, keptAsked, asked.Length);
            _liftAskedBefore = _liftAsked;
            _liftMadeBefore = _liftMade;
            _liftSharesBefore = _liftShares;
            _liftAsked = keptAsked;
            _liftMade = keptMade;
            _liftShares = keptShares;
            return keptMade;
        }

        /// <summary>
        /// LiftUnder() worked out, past its memo, into made, whatever it held: each section's
        /// share of the volume into bySection.
        /// </summary>
        private void Lifted(double[] rotation, double sea, double[] bySection, double[] made)
        {
            // Her arrays read once: this runs for every state the bake keeps, over every point
            // of every section's outline.
            double[] xs = _x;
            double[] lengths = _length;
            double[] wholes = _whole;
            int[] firsts = _first;
            int[] counts = _count;
            double[] points = _points;
            int[] cornerFirsts = _cornerFirst;
            int[] cornerCounts = _cornerCount;
            double[] corners = _corners;
            double[] crossings = _crossings;
            double[] edges = _edges;
            int[] stretchFirsts = _stretchFirst;
            double[] stretches = _stretches;
            double[] boxes = _outlineBoxes;
            double ux = rotation[3];
            double uy = rotation[4];
            double uz = rotation[5];
            double across = (uy * uy) + (uz * uz);
            double volume = 0.0;
            double mx = 0.0;
            double my = 0.0;
            double mz = 0.0;
            double highest = double.NegativeInfinity;
            double[] plane = _plane;
            Array.Clear(plane, 0, plane.Length);
            for (int section = 0; section < xs.Length; section++)
            {
                double x = xs[section];
                double level = sea - (ux * x);

                // The box about its outline stands it wholly over the sea's line, or wholly under
                // it, and no higher over the line than a section before it stood: its corners,
                // each standing between the box's to the last bit as rounding keeps order, would
                // say the same and leave the highest as it is.
                int box = section * 4;
                double boxUnder = (uz * (uz >= 0.0 ? boxes[box] : boxes[box + 1]))
                    + (uy * (uy >= 0.0 ? boxes[box + 2] : boxes[box + 3]));
                double boxOver = (uz * (uz >= 0.0 ? boxes[box + 1] : boxes[box]))
                    + (uy * (uy >= 0.0 ? boxes[box + 3] : boxes[box + 2]));
                bool wholly;
                if (boxOver - level < highest && (boxUnder > level || boxOver <= level))
                {
                    bySection[section] = 0.0;
                    if (boxUnder > level)
                    {
                        continue;
                    }

                    wholly = true;
                }
                else if (boxOver - level < highest && Across(section, uz, uy, level))
                {
                    // Corners of it wholly over the line and corners wholly under: the line cuts
                    // it, as all its corners would say.
                    bySection[section] = 0.0;
                    wholly = false;
                }
                else
                {
                    // Wholly over the sea's line, or wholly under it: nothing to cut.
                    double low = double.PositiveInfinity;
                    double high = double.NegativeInfinity;
                    int corner = cornerFirsts[section];
                    int cornerCount = cornerCounts[section];
                    for (int at = 0; at < cornerCount; at++)
                    {
                        double off = (uz * corners[corner + (at * 2)]) + (uy * corners[corner + (at * 2) + 1]);
                        low = SimMath.Min(low, off);
                        high = SimMath.Max(high, off);
                    }

                    highest = SimMath.Max(highest, high - level);
                    bySection[section] = 0.0;
                    if (low > level)
                    {
                        continue;
                    }

                    wholly = high <= level;
                }

                if (wholly)
                {
                    double whole = wholes[section * 3];
                    double piece = whole * 0.5 * lengths[section];
                    bySection[section] = piece;
                    volume += piece;
                    mx += piece * x;
                    mz += piece * wholes[(section * 3) + 1] / (3.0 * whole);
                    my += piece * wholes[(section * 3) + 2] / (3.0 * whole);
                    continue;
                }

                int from = firsts[section];
                int count = counts[section];
                int edge = from / 2 * 3;

                // The outline's part under the sea's line, walked round once: its area and its
                // moments, by the shoelace over the points kept and where the line cuts it.
                double twice = 0.0;
                double sumZ = 0.0;
                double sumY = 0.0;
                double firstZ = 0.0;
                double firstY = 0.0;
                double lastZ = 0.0;
                double lastY = 0.0;
                bool started = false;
                int crossed = 0;
                double z0 = points[from + ((count - 1) * 2)];
                double y0 = points[from + ((count - 1) * 2) + 1];
                double f0 = (uz * z0) + (uy * y0) - level;
                int stretch = stretchFirsts[section];
                int ends = 0;
                int lies = 0;
                int index = 0;
                while (index < count)
                {
                    if (index == ends)
                    {
                        // A stretch of the outline begins: wholly over the sea's line (1), wholly
                        // under it (-1) or across it (0), by the corners of the box about its
                        // points — each point's height over the line, worked out as below, lies
                        // between theirs to the last bit, rounding keeping their order.
                        ends = SimMath.Min(index + Stretch, count);
                        double zLow = stretches[stretch];
                        double zHigh = stretches[stretch + 1];
                        double yLow = stretches[stretch + 2];
                        double yHigh = stretches[stretch + 3];
                        stretch += 4;
                        double under = (uz * (uz >= 0.0 ? zLow : zHigh)) + (uy * (uy >= 0.0 ? yLow : yHigh)) - level;
                        double over = (uz * (uz >= 0.0 ? zHigh : zLow)) + (uy * (uy >= 0.0 ? yHigh : yLow)) - level;
                        lies = under > 0.0 ? 1 : (over <= 0.0 ? -1 : 0);
                    }
                    else if (lies != 0)
                    {
                        // Past its first point, taken as any: wholly over the line, no edge of it
                        // crosses the line nor is kept; wholly under, every edge of it is kept
                        // whole, from the point kept before it (_edges).
                        if (lies < 0)
                        {
                            for (; index < ends; index++)
                            {
                                int whole = edge + (index * 3);
                                twice += edges[whole];
                                sumZ += edges[whole + 1];
                                sumY += edges[whole + 2];
                            }
                        }

                        index = ends;
                        z0 = points[from + ((index - 1) * 2)];
                        y0 = points[from + ((index - 1) * 2) + 1];
                        f0 = (uz * z0) + (uy * y0) - level;
                        if (lies < 0)
                        {
                            lastZ = z0;
                            lastY = y0;
                        }

                        continue;
                    }

                    double z1 = points[from + (index * 2)];
                    double y1 = points[from + (index * 2) + 1];
                    double f1 = (uz * z1) + (uy * y1) - level;
                    if (f0 <= 0.0 && f1 <= 0.0 && started)
                    {
                        // An edge wholly under the sea from the point kept last: its own terms,
                        // as the shoelace below works them out (_edges).
                        int at = edge + (index * 3);
                        twice += edges[at];
                        sumZ += edges[at + 1];
                        sumY += edges[at + 2];
                        lastZ = z1;
                        lastY = y1;
                        z0 = z1;
                        y0 = y1;
                        f0 = f1;
                        index++;
                        continue;
                    }

                    if ((f0 <= 0.0) != (f1 <= 0.0))
                    {
                        double t = f0 / (f0 - f1);
                        double cz = z0 + ((z1 - z0) * t);
                        double cy = y0 + ((y1 - y0) * t);
                        crossings[crossed] = (uy * cz) - (uz * cy);
                        crossings[crossed + 1] = cz;
                        crossings[crossed + 2] = cy;
                        crossed += 3;
                        if (started)
                        {
                            double cross = (lastZ * cy) - (cz * lastY);
                            twice += cross;
                            sumZ += (lastZ + cz) * cross;
                            sumY += (lastY + cy) * cross;
                        }
                        else
                        {
                            firstZ = cz;
                            firstY = cy;
                            started = true;
                        }

                        lastZ = cz;
                        lastY = cy;
                    }

                    if (f1 <= 0.0)
                    {
                        if (started)
                        {
                            double cross = (lastZ * y1) - (z1 * lastY);
                            twice += cross;
                            sumZ += (lastZ + z1) * cross;
                            sumY += (lastY + y1) * cross;
                        }
                        else
                        {
                            firstZ = z1;
                            firstY = y1;
                            started = true;
                        }

                        lastZ = z1;
                        lastY = y1;
                    }

                    z0 = z1;
                    y0 = y1;
                    f0 = f1;
                    index++;
                }

                if (!started)
                {
                    continue;
                }

                double closing = (lastZ * firstY) - (firstZ * lastY);
                twice += closing;
                sumZ += (lastZ + firstZ) * closing;
                sumY += (lastY + firstY) * closing;
                if (twice > Epsilon)
                {
                    double part = twice * 0.5 * lengths[section];
                    bySection[section] = part;
                    volume += part;
                    mx += part * x;
                    mz += part * sumZ / (3.0 * twice);
                    my += part * sumY / (3.0 * twice);
                }

                if (crossed >= 6 && across > Epsilon)
                {
                    _crossed = crossed;
                    Strips(rotation, section, across, plane);
                }
            }

            Array.Clear(made, 0, LiftCount);
            made[LiftHighest] = highest;
            for (int index = 0; index < 6; index++)
            {
                made[LiftArea + index] = plane[index];
            }

            if (volume > Epsilon)
            {
                made[LiftVolume] = volume;
                made[LiftX] = mx / volume;
                made[LiftY] = my / volume;
                made[LiftZ] = mz / volume;
            }
        }

        /// <summary>
        /// Whether a run of a section's corners (_cornerRuns) stands wholly over the sea's line,
        /// level up her where the section stands, and another wholly under it, the world's up's
        /// z and y uz and uy: each corner standing between its run's box's corners to the last
        /// bit, as rounding keeps order, her highest corner then stands over the line and her
        /// lowest under it — the line cuts her, as Lifted would find asking every corner.
        /// </summary>
        private bool Across(int section, double uz, double uy, double level)
        {
            double[] runs = _cornerRuns;
            int run = _cornerRunFirst[section];
            int end = run + ((_cornerCount[section] + CornerRun - 1) / CornerRun * 4);
            bool over = false;
            bool under = false;
            for (; run < end; run += 4)
            {
                double lowest = (uz * (uz >= 0.0 ? runs[run] : runs[run + 1]))
                    + (uy * (uy >= 0.0 ? runs[run + 2] : runs[run + 3]));
                double topmost = (uz * (uz >= 0.0 ? runs[run + 1] : runs[run]))
                    + (uy * (uy >= 0.0 ? runs[run + 3] : runs[run + 2]));
                over = over || lowest > level;
                under = under || topmost <= level;
                if (over && under)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Into plane, a section's strips of waterplane under
        /// a rotation — its chords along the sea, paired off where the sea's line crosses
        /// its outline (_crossings), each swept along her by the section's length — their area,
        /// and their first and second moments along the world's forward and athwartships axes
        /// about her centre of mass. across is the world's up's square reach in the
        /// section's plane.
        /// </summary>
        private void Strips(double[] rotation, int section, double across, double[] plane)
        {
            int pairs = _crossed / 3;
            if (pairs > 2)
            {
                SortCrossings();
            }

            double x = _x[section] - _centre[0];
            double length = _length[section];

            // Along her by the section's length, staying on the sea: its world forward and
            // athwartships reach.
            double sweep = -rotation[3] * length / across;
            double sweepY = sweep * rotation[4];
            double sweepZ = sweep * rotation[5];
            double sAhead = Attitude.Ahead(rotation, length, sweepY, sweepZ);
            double sAbeam = Attitude.Abeam(rotation, length, sweepY, sweepZ);
            for (int pair = 0; pair < pairs / 2; pair++)
            {
                double y1 = _crossings[(pair * 6) + 2] - _centre[1];
                double z1 = _crossings[(pair * 6) + 1] - _centre[2];
                double y2 = _crossings[(pair * 6) + 5] - _centre[1];
                double z2 = _crossings[(pair * 6) + 4] - _centre[2];
                double cAhead = Attitude.Ahead(rotation, 0.0, y2 - y1, z2 - z1);
                double cAbeam = Attitude.Abeam(rotation, 0.0, y2 - y1, z2 - z1);
                double area = SimMath.Abs((cAhead * sAbeam) - (cAbeam * sAhead));
                double mAhead = Attitude.Ahead(rotation, x, (y1 + y2) * 0.5, (z1 + z2) * 0.5);
                double mAbeam = Attitude.Abeam(rotation, x, (y1 + y2) * 0.5, (z1 + z2) * 0.5);
                plane[0] += area;
                plane[1] += area * mAhead;
                plane[2] += area * mAbeam;
                plane[3] += area * ((mAhead * mAhead) + (((cAhead * cAhead) + (sAhead * sAhead)) / 12.0));
                plane[4] += area * ((mAhead * mAbeam) + (((cAhead * cAbeam) + (sAhead * sAbeam)) / 12.0));
                plane[5] += area * ((mAbeam * mAbeam) + (((cAbeam * cAbeam) + (sAbeam * sAbeam)) / 12.0));
            }
        }

        /// <summary>
        /// Sorts _crossings along the sea's line, so that each chord pairs off in turn: an
        /// insertion sort, the crossings few.
        /// </summary>
        private void SortCrossings()
        {
            int count = _crossed / 3;
            for (int index = 1; index < count; index++)
            {
                int at = index;
                while (at > 0 && _crossings[(at - 1) * 3] > _crossings[at * 3])
                {
                    for (int field = 0; field < 3; field++)
                    {
                        double swap = _crossings[(at * 3) + field];
                        _crossings[(at * 3) + field] = _crossings[((at - 1) * 3) + field];
                        _crossings[((at - 1) * 3) + field] = swap;
                    }

                    at -= 1;
                }
            }
        }

        /// <summary>
        /// Keeps an outline's shoelace sums in whole: twice its area, and its moments in
        /// z and y times six.
        /// </summary>
        private static void Shoelace(Vec2[] outline, List<double> whole)
        {
            double twice = 0.0;
            double sumZ = 0.0;
            double sumY = 0.0;
            for (int index = 0; index < outline.Length; index++)
            {
                Vec2 a = outline[index];
                Vec2 b = outline[(index + 1) % outline.Length];
                double cross = (a.X * b.Y) - (b.X * a.Y);
                twice += cross;
                sumZ += (a.X + b.X) * cross;
                sumY += (a.Y + b.Y) * cross;
            }

            whole.Add(twice);
            whole.Add(sumZ);
            whole.Add(sumY);
        }

        /// <summary>
        /// The corners of an outline's convex hull, z then y: a monotone chain, by cross
        /// products alone.
        /// </summary>
        private static double[] Convex(Vec2[] outline)
        {
            List<Vec2> points = new List<Vec2>(outline);
            points.Sort(ComparePoints);
            List<Vec2> chain = new List<Vec2>();
            for (int roundTrip = 0; roundTrip < 2; roundTrip++)
            {
                int start = chain.Count;
                foreach (Vec2 point in points)
                {
                    while (chain.Count >= start + 2)
                    {
                        Vec2 o = chain[chain.Count - 2];
                        Vec2 a = chain[chain.Count - 1];
                        double turn = ((a.X - o.X) * (point.Y - o.Y)) - ((a.Y - o.Y) * (point.X - o.X));
                        if (turn > 0.0)
                        {
                            break;
                        }

                        chain.RemoveAt(chain.Count - 1);
                    }

                    chain.Add(point);
                }

                chain.RemoveAt(chain.Count - 1);
                points.Reverse();
            }

            double[] corners = new double[chain.Count * 2];
            for (int index = 0; index < chain.Count; index++)
            {
                corners[index * 2] = chain[index].X;
                corners[(index * 2) + 1] = chain[index].Y;
            }

            return corners;
        }

        /// <summary>
        /// Points by z, then by y: a total order, two that compare equal being the same
        /// point, so the sort's ties cannot tell.
        /// </summary>
        private static int ComparePoints(Vec2 a, Vec2 b)
        {
            if (a.X < b.X || (a.X == b.X && a.Y < b.Y))
            {
                return -1;
            }

            if (b.X < a.X || (b.X == a.X && b.Y < a.Y))
            {
                return 1;
            }

            return 0;
        }

        /// <summary>
        /// A system (three by three, row by row) solved for given: Gaussian
        /// elimination in a fixed order.
        /// </summary>
        private static double[] Solved(double[] system, double[] given)
        {
            double[] a = (double[])system.Clone();
            double[] b = (double[])given.Clone();
            for (int pivot = 0; pivot < 3; pivot++)
            {
                double at = a[pivot * 4];
                if (SimMath.Abs(at) <= Epsilon)
                {
                    continue;
                }

                for (int row = pivot + 1; row < 3; row++)
                {
                    double factor = a[(row * 3) + pivot] / at;
                    for (int column = pivot; column < 3; column++)
                    {
                        a[(row * 3) + column] -= factor * a[(pivot * 3) + column];
                    }

                    b[row] -= factor * b[pivot];
                }
            }

            double[] found = { 0.0, 0.0, 0.0 };
            for (int row = 2; row > -1; row--)
            {
                double sum = b[row];
                for (int column = row + 1; column < 3; column++)
                {
                    sum -= a[(row * 3) + column] * found[column];
                }

                double at = a[row * 4];
                found[row] = SimMath.Abs(at) > Epsilon ? sum / at : 0.0;
            }

            return found;
        }

        private static bool SameBits(long[] a, long[] b)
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
