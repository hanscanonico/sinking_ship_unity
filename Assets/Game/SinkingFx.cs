using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the sinking shows, step by step: each tick the loop steps (MatchLoop.Stepped) turned
    /// into cues by its planners and played on the ship as MatchView draws her: the iceberg's
    /// strike seen from outside her (GashPlanner), and the sea round her as she sinks — splashes,
    /// a deck going under, the white water where the sea crosses her decks (SeaPlanner) —, all
    /// drawn by GashFx; and on her decks, a deck giving way and loose gear sliding as she
    /// lurches (CollapsePlanner), drawn by DeckDebris. Once her hull has parted, every cue is
    /// played on the piece of her it is on, as that piece is drawn (FxPieces.Of; the Godot
    /// game's FxPieces). The Godot game's SinkingFx; nothing here reaches the sim.
    /// </summary>
    public sealed class SinkingFx
    {
        private readonly GashPlanner _gash;
        private readonly SeaPlanner _sea;
        private readonly MachineryPlanner _machinery;
        private readonly FailurePlanner _failures;
        private readonly CollapsePlanner _collapses;
        private readonly SinkSchedule _schedule;
        private readonly GashFx _fx;
        private readonly List<FxCue> _cues = new List<FxCue>();
        private readonly Transform? _eye;

        public SinkingFx(SinkSchedule schedule, ShipLayout layout, Transform parent, Material spray, Material drops, WaterDecal? wash, Transform? eye, long seed, System.Func<Vector3, float>? seaAt = null, double atmosphere = 10.0, Material? puffs = null)
        {
            _gash = new GashPlanner(schedule, layout.Structure, layout, atmosphere);
            _sea = new SeaPlanner(layout, schedule);
            _machinery = new MachineryPlanner(layout, schedule);
            _failures = new FailurePlanner(layout, schedule, _machinery.FunnelFitting);
            _collapses = new CollapsePlanner(layout, schedule, _sea, _machinery);
            _schedule = schedule;
            _fx = GashFx.Make(parent, spray, drops, wash, unchecked((int)seed), seaAt, puffs);
            _eye = eye;
        }

        /// <summary>
        /// Whether a pose has her whole (the Godot game's PieceViews.whole): a hull that never
        /// breaks has no pieces, and one that can stands as its first piece alone till it parts.
        /// Her pieces are listed from the start on a hull that can break, so their count alone
        /// does not say she has.
        /// </summary>
        /// <summary>How long the spray goes on raining once told, in seconds: a tick's cue, and a little over.</summary>
        public const float RainHold = 0.25f;

        public static bool Whole(ShipPose pose)
        {
            return pose.Pieces.Count == 0 || (pose.Standing.Length == 1 && pose.Standing[0] == 0);
        }

        /// <summary>The cues of the last step, as they were played: for its tests.</summary>
        public IReadOnlyList<FxCue> Cues => _cues;

        public GashFx Fx => _fx;

        /// <summary>The wreckage she sheds onto the sea, where it is drawn; null for none.</summary>
        public Flotsam? Wreckage { get; set; }

        /// <summary>Her open decks soaked where the sea has been, and how they are drawn; null for none.</summary>
        public DeckWetness? Wetness { get; set; }

        public WetDecks? Wet { get; set; }

        /// <summary>Her plating wet over the sea where it meets her, and how it is drawn; null for none.</summary>
        public HullWetness? HullWetness { get; set; }

        public WetHull? WetHull { get; set; }

        /// <summary>The rents the iceberg tore in her plating, laid as their cues come; null for none.</summary>
        public GashRents? Rents { get; set; }

        /// <summary>Whether the eye is a first-person one out on deck — a seat's, or a capture's station —, which the plunge's spray rains before (the observer looks on from outside, and none rains indoors).</summary>
        public bool EyeOutOnDeck { get; set; }

        /// <summary>
        /// The bits of wreckage on her decks — a collapse's planks and its falling wreckage,
        /// loose gear sliding —, by piece of her (Schedule.PieceCount), each under what follows
        /// that piece's pose and on its own decks (the Godot game's FxPieces.debris_on): the
        /// first is the whole ship's. Empty for none.
        /// </summary>
        public DeckDebris[] Debris { get; set; } = System.Array.Empty<DeckDebris>();

        /// <summary>A collapse rains planks before the eye only when it is this near, in metres (the Godot game's RAIN_SEEN).</summary>
        public const float RainSeen = 30f;

        /// <summary>The eye stands on a deck a Slide cue names when its feet are this near the deck's height, in metres.</summary>
        public const double OnDeck = 0.6;

        /// <summary>The scuffs bracing bodies leave on her decks, cleared as a replay is sought; null for none.</summary>
        public BrawlMarks? Marks { get; set; }

        /// <summary>
        /// Plans a step's cues from its events and plays them on her as drawn at a transform —
        /// once she has parted, on the node of the piece each is on, as pieces hands it out
        /// (null for the whole ship's).
        /// </summary>
        public void Step(Dictionary<string, object> previous, Dictionary<string, object> current, IReadOnlyList<SimEvent> events, Transform? ship, int eyeSeat = -1, System.Func<int, Transform?>? pieces = null)
        {
            _cues.Clear();
            int tick = (int)current["tick"];

            // A step's grains start where it is first drawn from: the tick before it, which the
            // drawn match is at as it is stepped. Every tick a frame steps flies them on by one,
            // so a frame that steps many lets each go its own time.
            To((double)(tick - 1) / Ticks.Rate);
            foreach (SimEvent told in events)
            {
                if (told.Kind == SimEvent.EventKind.Holed)
                {
                    _gash.Strike(tick, _cues);
                }
            }

            _gash.Bursts(tick, _cues);
            _gash.Breach((int)previous["tick"], tick, _schedule.PoseAt(tick), _cues);
            _sea.Plan(previous, current, events, _cues);
            _machinery.Plan((int)previous["tick"], tick, events, _cues);
            _failures.Plan((int)previous["tick"], tick, events, _cues);
            _collapses.Plan((int)previous["tick"], tick, events, _cues);
            Wetness?.Step(tick);
            Wet?.Show();
            HullWetness?.Step(tick);
            WetHull?.Show(tick);
            if (ship == null)
            {
                return;
            }

            ShipPose pose = _schedule.PoseAt(tick);
            List<Dictionary<string, object>>? seats = current.TryGetValue("seats", out object? listed) ? listed as List<Dictionary<string, object>> : null;
            Transform hull = ship;
            foreach (FxCue cue in _cues)
            {
                // Each on the piece of her it is on, as that piece is drawn.
                int piece = FxPieces.Of(cue, pose, _schedule, seats);
                ship = pieces?.Invoke(piece) ?? hull;

                // Nobody sees their own splash: the eyes are in it.
                if (cue.Seat >= 0 && cue.Seat == eyeSeat)
                {
                    continue;
                }

                if (cue.What == FxCue.Kind.Rent)
                {
                    Rents?.Lay(cue);
                    continue;
                }

                if (cue.What == FxCue.Kind.Flotsam)
                {
                    if (Wreckage != null)
                    {
                        // A piece from under the sea starts from the sea.
                        Vector3 from = ship.TransformPoint(Axes.Point(cue.Position));
                        from.y = Mathf.Max(from.y, 0f);
                        Vector3 to = ship.TransformPoint(Axes.Point(cue.End));
                        Vector3 away = ship.TransformDirection(Axes.Point(cue.Toward));
                        Wreckage.Throw(cue.Wreck, from, to, new Vector2(away.x, away.z));
                    }

                    continue;
                }

                if (cue.What == FxCue.Kind.Planks || cue.What == FxCue.Kind.Slide || cue.What == FxCue.Kind.Chunks)
                {
                    OnDecks(cue, ship, piece);
                    continue;
                }

                if (cue.What == FxCue.Kind.Rain)
                {
                    if (EyeOutOnDeck && _eye != null)
                    {
                        _fx.Rain(_eye.position, _eye.forward, (float)cue.Strength, RainHold);
                    }

                    continue;
                }

                _fx.Play(cue, ship, _eye != null ? _eye.position : (Vector3?)null);
            }

            _fx.Hold();
        }

        /// <summary>
        /// A cue played on her decks (DeckDebris): a collapse's planks raining round it and before
        /// the eye when it is near enough; its wreckage falling; loose gear sliding down the deck
        /// the eye stands on — each on the piece of her it is on, with that piece's debris. The
        /// eye goes into her ship space as that debris hangs.
        /// </summary>
        private void OnDecks(FxCue cue, Transform ship, int piece)
        {
            if (piece < 0 || piece >= Debris.Length)
            {
                return;
            }

            DeckDebris debris = Debris[piece];
            debris.Fallen(_schedule.PoseAt(cue.Tick).Collapsed);
            Transform space = debris.transform;
            Vec3? eye = null;
            Vec2 looking = new Vec2(1.0, 0.0);
            if (_eye != null)
            {
                eye = Axes.ToSim(space.InverseTransformPoint(_eye.position));
                Vec3 ahead = Axes.ToSim(space.InverseTransformDirection(_eye.forward));
                Vec2 level = new Vec2(ahead.X, ahead.Z);
                looking = level.LengthSquared() > 0.0001 ? level.Normalized() : looking;
            }

            switch (cue.What)
            {
                case FxCue.Kind.Planks:
                    Vector3 from = ship.TransformPoint(Axes.Point(cue.Position));
                    bool near = eye != null && Vector3.Distance(from, _eye!.position) < RainSeen;
                    debris.RainFrom(cue.Position, cue.Radius, near ? eye : null, looking);

                    // Its grit blows on past an eye out on deck near it, from behind (FxAroundEye.drift).
                    if (near && EyeOutOnDeck)
                    {
                        _fx.Drift(from, _eye!.position);
                    }

                    break;
                case FxCue.Kind.Chunks:
                    debris.Fall(cue.Position, cue.End, cue.Radius);
                    break;
                case FxCue.Kind.Slide:
                    if (eye is Vec3 seen)
                    {
                        Vec2 half = new Vec2(cue.End.X, cue.End.Z);
                        Rect2 deck = new Rect2(new Vec2(cue.Position.X, cue.Position.Z) - half, half * 2.0);
                        double feet = seen.Y - MatchView.EyeHeight;
                        if (deck.HasPoint(new Vec2(seen.X, seen.Z)) && System.Math.Abs(feet - cue.Position.Y) < OnDeck)
                        {
                            Vec2 downhill = new Vec2(cue.Toward.X, cue.Toward.Z);
                            Vec3 run = debris.Slide(deck, cue.Position.Y, downhill, seen, looking);
                            Stream(space, run, cue.Position.Y, downhill);
                        }
                    }

                    break;
            }
        }

        /// <summary>A run of water shorter than this, in metres, streams down no deck; it streams on for a slide's beat (CollapsePlanner.SlideTicks), as long as the next cue's wait; and lies this far over the planks.</summary>
        public const double RunnelLeast = 1.0;
        public const float RunnelHold = (float)CollapsePlanner.SlideTicks / Ticks.Rate;
        public const double RunnelLift = 0.015;

        /// <summary>
        /// Water streaming down the clear run loose gear slides down (DeckDebris.Slide) the deck
        /// at a height of her ship space hung at a node, along a way down it (ship plane, unit):
        /// runnels on the planks before the eye (the Godot game's SinkingFx._stream).
        /// </summary>
        private void Stream(Transform space, Vec3 run, double height, Vec2 downhill)
        {
            if (run.Z < RunnelLeast)
            {
                return;
            }

            Vector3 start = space.TransformPoint(Axes.Point(run.X, height + RunnelLift, run.Y));
            Vector3 way = space.TransformDirection(Axes.Point(downhill.X, 0.0, downhill.Y)).normalized;
            _fx.Runnels(start, way, space.up, (float)run.Z, RunnelHold, space);
        }

        /// <summary>The match's time its grains have flown to, in seconds, or below nothing before the first.</summary>
        private double _at = -1.0;

        /// <summary>
        /// The match drawn at a time, in seconds of it (a tick and the share of the next): its
        /// grains fly on to it. They go by the match's clock, not the wall's: still while it
        /// stands still — paused, or held for a picture —, faster as a replay runs faster.
        /// </summary>
        public void Advance(double seconds)
        {
            To(seconds);
        }

        /// <summary>The grains flown on to a time of the match; a time back from theirs is a seek, and what was going is gone.</summary>
        private void To(double seconds)
        {
            double by = seconds - _at;

            // Back by more than half a tick is a seek; less is the rounding of a drawn time.
            if (_at < 0.0 || by < -0.5 * Ticks.SecondsPerTick)
            {
                if (_at >= 0.0)
                {
                    Clear();
                }

                _at = seconds;
                return;
            }

            if (by > 0.0)
            {
                _fx.Advance((float)by);
                Wreckage?.Advance((float)by);
                foreach (DeckDebris debris in Debris)
                {
                    debris.Advance((float)by);
                }

                _at = seconds;
            }

            _fx.Hold();
        }

        /// <summary>Forgets what is going: a replay sought.</summary>
        public void Clear()
        {
            _gash.Reset();
            _fx.Clear();
            Wreckage?.Clear();
            foreach (DeckDebris debris in Debris)
            {
                debris.Clear();
            }

            Wetness?.Clear();
            HullWetness?.Clear();
            Rents?.Clear();

            Marks?.Clear();
        }
    }
}
