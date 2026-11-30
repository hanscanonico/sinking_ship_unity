using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// What things giving way show (the Godot game's FailureFx, SH31), as the other planners
    /// plan the rest of the sinking: a door, a hatch, a window, a porthole or a wall's panel
    /// bursting — white water thrown through it into the side it gives way into, splinters
    /// off it; a funnel straining at its stays and falling — soot coughed from its top — and
    /// landing: dust and soot billowing up along it, wreckage raining round, and where its
    /// top goes over the side, the sea thrown up. The pour that follows is InnerWater's, the
    /// funnel's fall StructureView's. Presentation only: it reads the events a step raised
    /// and the poses the schedule answers, and moves nothing. Once her hull has parted, each
    /// as the piece of her it is on stands (FxPieces), an opening's two sides read from that
    /// piece's own cells.
    /// </summary>
    public sealed class FailurePlanner
    {
        /// <summary>
        /// How high a burst through an opening throws its white water, in metres, at the least
        /// and at a head of BurstHead or more across it; how hard its splinters fly, as the
        /// ticks of stagger a landing that hard costs (GashFx.Kicked).
        /// </summary>
        public const double LeastRise = 0.6;
        public const double MostRise = 1.8;
        public const double BurstHead = 2.0;
        public const double BurstSplinters = 16.0;

        /// <summary>How far a funnel landing's dust spreads and its wreckage rains round, and how high it throws the sea up over the side, in metres.</summary>
        public const double LandingDust = 2.5;
        public const double LandingDebris = 4.0;
        public const double LandingSpray = 3.0;

        private readonly ShipStructure? _structure;
        private readonly SinkSchedule _schedule;

        /// <summary>Every opening that can give way, by name: the schedule's failing ones and those shut at the hit.</summary>
        private readonly Dictionary<string, ShipOpening> _failing = new Dictionary<string, ShipOpening>();

        /// <summary>The funnel MachineryPlanner already has cough as it is torn loose; null for none.</summary>
        private readonly ShipFitting? _covered;

        public FailurePlanner(ShipLayout layout, SinkSchedule schedule, ShipFitting? covered = null)
        {
            _structure = layout.Structure;
            _schedule = schedule;
            _covered = covered;
            foreach (ShipOpening opening in schedule.Failing())
            {
                _failing[opening.Name] = opening;
            }

            if (_structure == null)
            {
                return;
            }

            foreach (ShipOpening opening in _structure.Openings)
            {
                if (opening.ShutsAtHit)
                {
                    _failing[opening.Name] = opening;
                }
            }
        }

        /// <summary>The cues of the step from one tick to another, whose events that step raised.</summary>
        public void Plan(int fromTick, int tick, IReadOnlyList<SimEvent> events, List<FxCue> cues)
        {
            ShipPose now = _schedule.PoseAt(tick);
            foreach (SimEvent told in events)
            {
                if (told.Kind == SimEvent.EventKind.OpeningGaveWay && _failing.TryGetValue(told.Cell, out ShipOpening? opening))
                {
                    Burst(opening, now, tick, cues);
                }
                else if (told.Kind == SimEvent.EventKind.FunnelStraining || told.Kind == SimEvent.EventKind.FunnelFalling)
                {
                    foreach (FunnelFall fall in now.Falls)
                    {
                        bool coughed = told.Kind == SimEvent.EventKind.FunnelFalling && fall.Fitting == _covered;
                        if (fall.Fitting.Name == told.Cell && !coughed)
                        {
                            Vec3 top = fall.Fitting.Base + (Vec3.Up * fall.Fitting.Height);
                            cues.Add(new FxCue(FxCue.Kind.Belch, tick, top) { Strength = told.Kind == SimEvent.EventKind.FunnelStraining ? 0.5 : 0.8 });
                        }
                    }
                }
            }

            foreach (FunnelFall fall in now.Falls)
            {
                if (fall.LandsAt > fromTick && fall.LandsAt <= tick)
                {
                    Landing(fall, now, tick, cues);
                }
            }
        }

        /// <summary>An opening bursting under a pose: white water thrown out of it into the side whose water stands lower — the higher the more head across it — and splinters off it.</summary>
        private void Burst(ShipOpening opening, ShipPose pose, int tick, List<FxCue> cues)
        {
            if (opening.Joins.Count < 2)
            {
                return;
            }

            // Its two sides as the piece it is on has them: that piece's own cells, by name.
            ShipStructure? structure = _structure;
            if (!SinkingFx.Whole(pose))
            {
                int piece = FxPieces.Along(pose.Standing, _schedule, opening.Centre.X);
                pose = pose.OfPiece(piece);
                structure = piece == 0 ? _structure : _schedule.StructureOf(piece);
            }

            double[] levels = new double[2];
            Vec3?[] middles = new Vec3?[2];
            for (int side = 0; side < 2; side++)
            {
                int cell = structure != null ? structure.CellNamed(opening.Joins[side]) : -1;
                levels[side] = cell == -1 || cell >= pose.Levels.Length ? 0.0 : pose.Levels[cell];
                middles[side] = cell == -1 ? (Vec3?)null : (structure!.Cells[cell].Low + structure.Cells[cell].High) * 0.5;
            }

            int into = levels[0] >= levels[1] ? 1 : 0;
            int axis = opening.Facing();
            double sign = middles[into] is Vec3 room
                ? System.Math.Sign(room[axis] - opening.Centre[axis])
                : middles[1 - into] is Vec3 other ? System.Math.Sign(opening.Centre[axis] - other[axis]) : 1.0;
            Vec3 toward = axis == 1
                ? (into == 0 ? Vec3.Down : Vec3.Up)
                : axis == 0 ? new Vec3(sign, 0.0, 0.0) : new Vec3(0.0, 0.0, sign);

            Vec3 half = opening.Size * 0.5;
            half = new Vec3(axis == 0 ? 0.0 : half.X, axis == 1 ? 0.0 : half.Y, axis == 2 ? 0.0 : half.Z);
            Vec3 along = axis != 0 ? new Vec3(1.0, 0.0, 0.0) : new Vec3(0.0, 0.0, 1.0);
            double reach = half.Dot(along);
            Vec3 foot = opening.Centre - (Vec3.Up * half.Y);
            double head = System.Math.Abs(levels[0] - levels[1]);
            cues.Add(new FxCue(FxCue.Kind.Spray, tick, foot - (along * reach))
            {
                End = foot + (along * reach),
                Toward = (toward + (Vec3.Up * 0.3)).Normalized(),
                Strength = 1.0,
                Inside = middles[into] != null,
                Rise = LeastRise + ((MostRise - LeastRise) * System.Math.Clamp(head / BurstHead, 0.0, 1.0)),
            });
            cues.Add(new FxCue(FxCue.Kind.Splinters, tick, opening.Centre) { Strength = BurstSplinters });
        }

        /// <summary>A funnel coming down under a pose: dust and soot billowing up along it, wreckage raining round where it lands, and — where its top goes over her side, no water of hers or deck under it — the sea thrown up there.</summary>
        private void Landing(FunnelFall fall, ShipPose pose, int tick, List<FxCue> cues)
        {
            Vec3 foot = fall.Fitting.Base;
            Vec3 way = new Vec3(fall.Along.X, 0.0, fall.Along.Y);
            Vec3 middle = foot + (way * (fall.Fitting.Height * 0.5));
            cues.Add(new FxCue(FxCue.Kind.Cloud, tick, middle) { Radius = LandingDust });
            cues.Add(new FxCue(FxCue.Kind.Debris, tick, middle) { Radius = LandingDebris });
            cues.Add(new FxCue(FxCue.Kind.Splinters, tick, middle) { Strength = SeaPlanner.LandingSplinters });
            Vec3 top = foot + (way * fall.Fitting.Height);
            pose = FxPieces.At(_schedule, pose, top);
            if (pose.CellAt(top) == CellMap.None && pose.WorldHeight(top) < LandingSpray)
            {
                cues.Add(new FxCue(FxCue.Kind.Spray, tick, top) { OnSea = true, Toward = Vec3.Up, Rise = LandingSpray });
                cues.Add(new FxCue(FxCue.Kind.Splash, tick, top) { OnSea = true, Rise = LandingSpray * 0.6 });
            }
        }
    }
}
