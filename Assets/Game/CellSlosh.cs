using System;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her cells' water swinging as she turns (the Godot game's CellSlosh, InnerWater): per
    /// cell, the first sloshing mode of the water in its box along her (her trim) and across
    /// her (her heel), driven by her angles as drawn — φ'' + 2ζω φ' + ω² φ = θ'' + 2ζω θ', φ
    /// the surface's tilt from the world's level and θ hers — so a slow turn leaves it level,
    /// and a sudden one carries it with her and it swings back past level and settles. Its
    /// surface is tilted by it about the water's middle, never more than Most at a box's end,
    /// and never so far it lays a dry floor bare or reaches the ceiling. Presentation only
    /// (D5): it reads the ship as drawn and the levels the poses give, frame by frame, and
    /// moves no water. Ship space, the sim's axes: x to her bow, y up, z to starboard.
    /// </summary>
    public sealed class CellSlosh
    {
        /// <summary>
        /// How damped the first mode is (ζ: it settles in a few swings); the furthest it lifts
        /// or drops at a box's end, in metres; the longest a frame may follow the last before
        /// its water starts from level again; the most of a swing's radian one step turns; the
        /// least depth its period is reckoned at; gravity.
        /// </summary>
        public const double Damping = 0.08;
        public const double Most = 0.3;
        public const double Gap = 0.5;
        public const double StepMost = 0.3;
        public const double Shallowest = 0.05;
        public const double Gravity = 9.81;

        /// <summary>A hull turning slower than this, in radians a second, leaves water within Rest radians of level lying level.</summary>
        public const double Calm = 2e-3;
        public const double Rest = 5e-4;

        /// <summary>How far under the ceiling a tilted sheet stays, and over a floor it stood over.</summary>
        public const double Shows = 0.02;
        public const double ClearOfFloor = 0.005;

        /// <summary>The most steps one frame's swing is worked out in, and the steepest swing drawn, in radians.</summary>
        public const int StepsMost = 16;
        public const double Steepest = 1.0;

        /// <summary>How long her way laid level must stay of a unit to slosh along: she stands too near on end, or on her side, otherwise.</summary>
        public const double FlatLeast = 0.3;

        private readonly CellMap _cells;

        /// <summary>Per cell, its water's swing against her — along her and how fast, across her and how fast, in radians.</summary>
        private readonly double[] _swings;

        private double _seconds = double.NaN;
        private double _step;
        private double _trim;
        private double _heel;
        private double _trimWas;
        private double _heelWas;
        private double _trimTurning;
        private double _heelTurning;
        private Vec3 _up = Vec3.Up;
        private Vec3 _along;
        private Vec3 _across;

        public CellSlosh(CellMap cells)
        {
            _cells = cells;
            _swings = new double[cells.Count() * 4];
        }

        /// <summary>Whether this frame sloshes at all: a frame drawn at no moment leaves her water level with the world.</summary>
        public bool On { get; private set; }

        /// <summary>
        /// Starts a frame of her drawn with the world's up in her space (unit) and her ways —
        /// her bow's and her starboard side's — risen so much along the world's up (the sines
        /// of her trim and heel), at so many seconds into the match; NaN for none, and nothing
        /// sloshes. A frame before the last, or more than Gap after it, starts every cell's
        /// water from level as she stands.
        /// </summary>
        public void Begin(Vec3 up, double bowRise, double starboardRise, double seconds)
        {
            On = !double.IsNaN(seconds);
            if (!On)
            {
                _seconds = double.NaN;
                return;
            }

            double trim = Math.Asin(Math.Clamp(bowRise, -1.0, 1.0));
            double heel = Math.Asin(Math.Clamp(starboardRise, -1.0, 1.0));
            double step = seconds - _seconds;
            bool going = step >= 0.0 && step <= Gap;
            _step = going ? step : 0.0;
            if (going && step > 0.0)
            {
                _trimTurning = (trim - _trim) / step;
                _heelTurning = (heel - _heel) / step;
            }
            else if (!going)
            {
                _trimTurning = 0.0;
                _heelTurning = 0.0;
                for (int cell = 0; cell < _swings.Length / 4; cell++)
                {
                    _swings[4 * cell] = -trim;
                    _swings[(4 * cell) + 1] = 0.0;
                    _swings[(4 * cell) + 2] = -heel;
                    _swings[(4 * cell) + 3] = 0.0;
                }

                _trimWas = trim;
                _heelWas = heel;
            }

            if (going)
            {
                _trimWas = _trim;
                _heelWas = _heel;
            }

            _trim = trim;
            _heel = heel;
            _seconds = seconds;
            _up = up;
            _along = Flat(new Vec3(1.0, 0.0, 0.0));
            _across = Flat(new Vec3(0.0, 0.0, 1.0));
        }

        /// <summary>
        /// A cell's water's slope this frame, its level standing so high along the world's up
        /// over her origin: how much higher the sheet stands, along the world's up, for each
        /// metre of her from the cell's middle — zero where it lies level. Worked out once a
        /// frame a cell.
        /// </summary>
        public Vec3 Slope(int cell, double level)
        {
            if (!On || cell * 4 >= _swings.Length)
            {
                return Vec3.Zero;
            }

            Aabb box = _cells.BoxOf(cell);
            Vec3 floor = new Vec3(box.Position.X + (box.Size.X * 0.5), box.Position.Y, box.Position.Z + (box.Size.Z * 0.5));
            double depth = Math.Max(level - _up.Dot(floor), Shallowest);
            int at = 4 * cell;
            if (_step > 0.0)
            {
                (_swings[at], _swings[at + 1]) = Swung(_swings[at], _swings[at + 1], _trimWas, _trim, _step, OmegaOf(box.Size.X, depth));
                (_swings[at + 2], _swings[at + 3]) = Swung(_swings[at + 2], _swings[at + 3], _heelWas, _heel, _step, OmegaOf(box.Size.Z, depth));
            }

            double along = _swings[at] + _trim;
            double across = _swings[at + 2] + _heel;
            bool calm = Math.Abs(_trimTurning) < Calm && Math.Abs(_heelTurning) < Calm;
            if (Math.Abs(along) < Rest && Math.Abs(across) < Rest)
            {
                if (calm)
                {
                    // Asleep: level, unswung.
                    _swings[at] = -_trim;
                    _swings[at + 1] = 0.0;
                    _swings[at + 2] = -_heel;
                    _swings[at + 3] = 0.0;
                }

                return Vec3.Zero;
            }

            Vec3 slope = (_along * Math.Tan(Math.Clamp(along, -Steepest, Steepest)))
                + (_across * Math.Tan(Math.Clamp(across, -Steepest, Steepest)));
            return slope * Room(box, level, slope);
        }

        /// <summary>The first sloshing mode's angular frequency, in radians a second, of water so deep in a box so long: ω² = (π g / L) · tanh(π h / L).</summary>
        public static double OmegaOf(double length, double depth)
        {
            if (length <= 0.0 || depth <= 0.0)
            {
                return 0.0;
            }

            double wave = Math.PI / length;
            return Math.Sqrt(Gravity * wave * Math.Tanh(wave * depth));
        }

        /// <summary>
        /// A swing — its angle against her and how fast it turns — so many seconds on, her angle
        /// going from one to another meanwhile, at an angular frequency: semi-implicitly, in
        /// steps of at most StepMost of a swing's radian.
        /// </summary>
        public static (double Against, double Turning) Swung(double against, double turning, double was, double angle, double step, double omega)
        {
            if (step <= 0.0 || omega <= 0.0)
            {
                return (against, turning);
            }

            int steps = Math.Clamp((int)Math.Ceiling(step * omega / StepMost), 1, StepsMost);
            double each = step / steps;
            double damping = 2.0 * Damping * omega;
            double spring = omega * omega;
            for (int at = 0; at < steps; at++)
            {
                double hull = was + ((angle - was) * (at + 1) / steps);
                turning += each * ((-spring * (against + hull)) - (damping * turning));
                against += each * turning;
            }

            return (against, turning);
        }

        /// <summary>
        /// How much of a slope a cell's water at a level may take, 0…1: at every corner of its
        /// box, never more than Most off its level, never under the floor there by ClearOfFloor
        /// — nor lower at all where the floor stands out of it already — nor within Shows of
        /// the top.
        /// </summary>
        private double Room(Aabb box, double level, Vec3 slope)
        {
            double room = 1.0;
            Vec3 middle = new Vec3(box.Position.X + (box.Size.X * 0.5), 0.0, box.Position.Z + (box.Size.Z * 0.5));
            for (int corner = 0; corner < 4; corner++)
            {
                double x = (corner & 1) == 0 ? box.Position.X : box.End.X;
                double z = (corner & 2) == 0 ? box.Position.Z : box.End.Z;
                double lift = slope.Dot(new Vec3(x - middle.X, 0.0, z - middle.Z));
                if (lift == 0.0)
                {
                    continue;
                }

                double most = lift > 0.0
                    ? Math.Min(Most, _up.Dot(new Vec3(x, box.End.Y, z)) - Shows - level)
                    : Math.Min(Most, level - _up.Dot(new Vec3(x, box.Position.Y + CellMap.Dry, z)) - ClearOfFloor);
                room = Math.Min(room, Math.Max(most, 0.0) / Math.Abs(lift));
            }

            return room;
        }

        /// <summary>A way of hers laid level with the world, a unit long; none where she stands too near on end, or on her side, for it to lie along the water.</summary>
        private Vec3 Flat(Vec3 direction)
        {
            Vec3 flat = direction - (_up * direction.Dot(_up));
            double length = flat.Length();
            return length >= FlatLeast ? flat * (1.0 / length) : Vec3.Zero;
        }
    }
}
