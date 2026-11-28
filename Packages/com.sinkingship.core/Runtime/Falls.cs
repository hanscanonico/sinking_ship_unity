using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// Water falling and air going free hit the bodies under and beside them (#631, D12): one
    /// per piece of her, beside its currents (Currents), read under that piece's pose, its
    /// points that piece's ship space. Movement asks it of every body.
    ///
    /// A pour: water through a hole in a floor (Currents.Pours) lands on the deck below under
    /// the hole — its footprint carried along the world's down to the body's height. It lands
    /// at v = √(u0² + 2 g drop), the drop from the hole to the body's surface or the water over
    /// it, and pushes a body under it with F = ρ Q v × share, the share of the footprint the
    /// body's circle covers (taken as the square of its area). A grounded body pushed
    /// pour_topple or harder is knocked down; a swimmer under it is dunked as if it had dived
    /// from the hole and thrown outward from the footprint's middle (Movement).
    ///
    /// A blast: as a pocket's air goes free (SinkTimeline.EventKind.Vented) it bursts out of
    /// the opening it leaves by (AirVents, InnerWater's burst's too). For blast_time from then
    /// a swimmer within blast_reach of that opening, on its outer side, is pushed away from it
    /// and up at blast_speed × (1 − r / blast_reach), scaled by the pocket's air at its last
    /// state as a share of blast_full_air, at most 1.
    ///
    /// All of it is the timeline's and the point's: nothing here is match state, so a snapshot
    /// and the digest hold none of it (D5), and it replays and runs online alike (D4, D11).
    /// </summary>
    public sealed class Falls
    {
        /// <summary>
        /// How near flat a hole's water must fall for a footprint to be carried: past this the
        /// world's down runs too far along her decks for a hole to be over anything.
        /// </summary>
        public const double Steepest = 0.2;

        /// <summary>How far over a point its cell is looked for (Currents.Lift).</summary>
        public const double Lift = 0.05;

        private readonly BrawlRules _rules;
        private readonly Currents _currents;
        private readonly SeaPhysics _sea;
        private readonly SinkSchedule _schedule;
        private readonly ShipStructure _structure;
        private readonly int _piece;
        private readonly AirVents? _vents;

        /// <summary>
        /// The pockets of this piece that go free, each once: the tick, the cell, and — found
        /// the first time a tick of its blast asks — the opening it goes out by (-1 for none)
        /// and how hard it blows, 0…1.
        /// </summary>
        private readonly List<int> _blastTicks = new List<int>();
        private readonly List<int> _blastCells = new List<int>();
        private readonly List<int> _blastWays = new List<int>();
        private readonly List<double> _blastScales = new List<double>();
        private readonly List<byte> _blastFound = new List<byte>();
        private readonly int _blastLasts = 1;

        /// <summary>The pose the world's down was last found under, and that down in its ship space.</summary>
        private ShipPose? _downed;
        private Vec3 _down = Vec3.Down;

        /// <summary>What a pour does to a body under it (PourOn).</summary>
        public sealed class Hit
        {
            /// <summary>
            /// The push, in newtons; how fast its water lands, in m/s; the height it fell, in
            /// metres; and the way out of its footprint's middle the body stands, x/z, a unit
            /// long (none at the middle).
            /// </summary>
            public double Force;
            public double Speed;
            public double Drop;
            public Vec2 Out = Vec2.Zero;
        }

        /// <summary>
        /// The falls of the piece whose structure is given, its holes' water as the currents
        /// find it, its pockets' air as the schedule's timeline has it go free — that piece's
        /// events — out by the schedule's passages and failing walls, under the rules and a sea.
        /// </summary>
        public Falls(
            BrawlRules rules,
            Currents currents,
            ShipStructure structure,
            SinkSchedule schedule,
            int piece,
            SeaPhysics sea)
        {
            _rules = rules;
            _currents = currents;
            _sea = sea;
            _schedule = schedule;
            _structure = structure;
            _piece = piece;
            _blastLasts = SimMath.Max(Ticks.FromSeconds(rules.BlastTime), 1);
            SinkTimeline? timeline = schedule.Timeline();
            if (timeline == null)
            {
                return;
            }

            // Its ways out as InnerWater's draw them: the whole ship's, or once she breaks, the
            // piece's own (ShipPieces).
            List<ShipOpening> passages = schedule.Passages();
            List<ShipOpening> failing = schedule.Failing();
            if (piece != 0)
            {
                passages = AirVents.Kept(passages, structure, schedule.SpanOf(piece));
                failing = AirVents.Kept(failing, structure, schedule.SpanOf(piece));
            }

            _vents = new AirVents(structure, passages, failing);
            foreach (SinkTimeline.Event timelineEvent in timeline.Events)
            {
                if (timelineEvent.Kind != SinkTimeline.EventKind.Vented || timelineEvent.Piece != piece)
                {
                    continue;
                }

                int cell = structure.CellNamed(timelineEvent.Name);
                if (cell == -1)
                {
                    continue;
                }

                _blastTicks.Add(schedule.PhysicsTick(timelineEvent.Seconds));
                _blastCells.Add(cell);
                _blastWays.Add(-1);
                _blastScales.Add(0.0);
                _blastFound.Add(0);
            }
        }

        /// <summary>
        /// The falls of a piece of a config's match, under a schedule, its holes' water as the
        /// currents find it: null without currents.
        /// </summary>
        public static Falls? OfPiece(MatchConfig config, SinkSchedule schedule, int piece, Currents? currents)
        {
            if (currents == null)
            {
                return null;
            }

            ShipStructure structure = piece == 0 ? config.Ship.Structure! : schedule.StructureOf(piece);
            return new Falls(config.Rules, currents, structure, schedule, piece, config.Sea());
        }

        /// <summary>
        /// What the water pouring through the holes over it does to a body with its feet at a
        /// point, in a circle body_radius round, under a pose: the hardest-hitting pour whose
        /// footprint it stands under, or null for none.
        /// </summary>
        public Hit? PourOn(ShipPose pose, Vec3 feet)
        {
            List<Currents.Pour> pours = _currents.Pours(pose);
            if (pours.Count == 0)
            {
                return null;
            }

            Vec3 down = DownOf(pose);
            if (-down.Y < Steepest)
            {
                return null;
            }

            int cell = pose.CellAt(feet + (Vec3.Up * Lift));
            double surface = pose.WorldHeight(feet);
            double water = pose.WaterHeight(feet);
            if (water > feet.Y)
            {
                surface = pose.WorldHeight(new Vec3(feet.X, water, feet.Z));
            }

            double side = _rules.BodyRadius * SimMath.Sqrt(SimMath.Pi) * 0.5;
            Hit? found = null;
            foreach (Currents.Pour pour in pours)
            {
                ShipOpening opening = pour.Opening;
                if (pour.Lower == -1 || cell != pour.Lower || opening.Centre.Y <= feet.Y)
                {
                    continue;
                }

                Vec3 middle = opening.Centre + (down * ((opening.Centre.Y - feet.Y) / -down.Y));
                Vec2 half = new Vec2(opening.Size.X, opening.Size.Z) * 0.5;
                double across = SimMath.Max(
                    SimMath.Min(middle.X + half.X, feet.X + side) - SimMath.Max(middle.X - half.X, feet.X - side), 0.0);
                double along = SimMath.Max(
                    SimMath.Min(middle.Z + half.Y, feet.Z + side) - SimMath.Max(middle.Z - half.Y, feet.Z - side), 0.0);
                double share = across * along / (4.0 * half.X * half.Y);
                double drop = pose.WorldHeight(opening.Centre) - surface;
                if (share <= 0.0 || drop <= 0.0)
                {
                    continue;
                }

                double speed = SimMath.Sqrt((pour.Speed * pour.Speed) + (2.0 * _sea.Gravity * drop));
                double force = _sea.SeaDensity * pour.Flow * speed * share;
                if (found != null && force <= found.Force)
                {
                    continue;
                }

                found = new Hit();
                found.Force = force;
                found.Speed = speed;
                found.Drop = drop;
                found.Out = new Vec2(feet.X - middle.X, feet.Z - middle.Z).Normalized();
            }

            return found;
        }

        /// <summary>
        /// The push, in m/s, the air going free blows a swimmer at a point with at a tick under
        /// a pose: away from the opening it goes out by and up, the sum of every blast under
        /// way; none outside them.
        /// </summary>
        public Vec3 BlastOn(ShipPose pose, int tick, Vec3 point)
        {
            Vec3 push = Vec3.Zero;
            for (int blast = 0; blast < _blastTicks.Count; blast++)
            {
                int since = tick - _blastTicks[blast];
                if (since < 0 || since >= _blastLasts)
                {
                    continue;
                }

                if (_blastFound[blast] == 0)
                {
                    Find(blast);
                }

                int way = _blastWays[blast];
                if (way == -1 || _blastScales[blast] <= 0.0)
                {
                    continue;
                }

                int cell = _blastCells[blast];
                if (pose.CellAt(point + (Vec3.Up * Lift)) == cell)
                {
                    continue;
                }

                ShipOpening opening = _vents!.Openings()[way];
                Vec3 half = opening.Size * 0.5;
                Vec3 near = opening.Centre + (point - opening.Centre).Clamp(-half, half);
                double r = point.DistanceTo(near);
                if (r >= _rules.BlastReach || !Outside(opening, cell, point))
                {
                    continue;
                }

                double speed = _rules.BlastSpeed * (1.0 - (r / _rules.BlastReach)) * _blastScales[blast];
                Vec3 away = point - near;
                Vec3 up = -DownOf(pose);
                Vec3 flat = away - (up * away.Dot(up));
                Vec3 heading = flat.Length() <= Currents.AtIt ? up : (flat.Normalized() + up).Normalized();
                push += heading * speed;
            }

            return push;
        }

        /// <summary>Whether a point lies on the side of an opening away from a cell.</summary>
        private bool Outside(ShipOpening opening, int cell, Vec3 point)
        {
            int axis = opening.Facing();
            if (axis == -1)
            {
                return true;
            }

            FloodCell box = _structure.Cells[cell];
            double inward = SimMath.Sign(((box.Low[axis] + box.High[axis]) * 0.5) - opening.Centre[axis]);
            return (point[axis] - opening.Centre[axis]) * inward < 0.0;
        }

        /// <summary>
        /// Finds the way a blast's air goes out (AirVents.WayOut) as its pocket goes free, and
        /// how hard it blows: the pocket's air the tick before, as the m³ it would fill at the
        /// atmosphere's pressure, over blast_full_air.
        /// </summary>
        private void Find(int blast)
        {
            _blastFound[blast] = 1;
            int tick = _blastTicks[blast];
            int cell = _blastCells[blast];
            _blastWays[blast] = _vents!.WayOut(cell, _schedule.PoseAt(tick).OfPiece(_piece));
            ShipPose before = _schedule.PoseAt(SimMath.Max(tick - 1, 0)).OfPiece(_piece);
            if (before.Levels.Length <= cell)
            {
                return;
            }

            TiltedBox box = TiltedBox.Of(_structure.Cells[cell], _sea);
            Basis basis = before.Transform.Basis;
            box.Turn(basis.X.Y, basis.Y.Y, basis.Z.Y);
            double room = box.Capacity() - box.Volume(before.Levels[cell] - before.Transform.Origin.Y);
            double atmosphere = _sea.AirPressure / (_sea.SeaDensity * _sea.Gravity);
            double pressure = before.Pockets.Length > cell ? before.Pockets[cell] : 0.0;
            double air = SimMath.Max(room, 0.0) * SimMath.Max(pressure, atmosphere) / atmosphere;
            _blastScales[blast] = SimMath.Min(air / _rules.BlastFullAir, 1.0);
        }

        /// <summary>The world's down in a pose's ship space.</summary>
        private Vec3 DownOf(ShipPose pose)
        {
            if (!ReferenceEquals(pose, _downed))
            {
                _downed = pose;
                Basis basis = pose.Transform.Basis;
                _down = -new Vec3(basis.X.Y, basis.Y.Y, basis.Z.Y).Normalized();
            }

            return _down;
        }

        /// <summary>How many times a pocket of the piece goes free, each a blast (BlastAt, WayOutOf).</summary>
        public int Blasts()
        {
            return _blastTicks.Count;
        }

        /// <summary>The tick a blast's pocket goes free at, and its cell.</summary>
        public Vec2i BlastAt(int blast)
        {
            return new Vec2i(_blastTicks[blast], _blastCells[blast]);
        }

        /// <summary>The opening a blast's air goes out by (AirVents.WayOut), or null for none.</summary>
        public ShipOpening? WayOutOf(int blast)
        {
            if (_blastFound[blast] == 0)
            {
                Find(blast);
            }

            int way = _blastWays[blast];
            return way == -1 ? null : _vents!.Openings()[way];
        }
    }
}
