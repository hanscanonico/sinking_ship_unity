using System;
using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The one water-and-air authority (D7, D13): the ship's pose at any tick, the water in
    /// every cell and the air trapped over it, which watertight doors are shut, what the
    /// sinking has announced, and the iceberg hit — where it struck and when. A physical
    /// scenario's sinking is baked once, at match start, from the hit the must-sink rule
    /// chose (MustSink) or the explicit one the scenario gives — or received baked, from the
    /// host (D11): SinkBake's timeline (SinkTimeline), read between its kept states — her
    /// attitude blended from one to the next as the timeline blends it, the sea, each cell's
    /// water and each cell's pocket carried between them —
    /// her trim and heel read off it for the HUD and every reader, its lurches warned, and
    /// the phase she is in named from where she stands; what lights each cell, what has given
    /// way, and her funnels' falls (SH31) — a funnel landing on a roof too light for it
    /// collapses it, and breaks the railings it lands across, as the authored collapses and
    /// railing failures did (PlaceFalls). A hull that breaks (SH33) has a pose per piece:
    /// each piece of her the bake followed is her structure cut to its stretch
    /// (PieceStructure), turning about its own centre of mass, which keeps the place across the
    /// world it had under the pose of the piece it broke from as it broke; its cells' water
    /// and air are the timeline's for the piece of her they were part of then. Its physics
    /// seconds become match ticks once, through her paced clock (Q20, SinkPacing) — quickened
    /// by the scenario's clock — and Ticks (D2). An authored fixture plays its keyframes
    /// and events. Either
    /// way, once built it is a pure function of (ship, scenario, seed, tick) — nothing a
    /// player does moves it, and it is never stored in a snapshot (D5).
    ///
    /// The Godot game's walk of a piece's cells in the game's extension (NativePose) is not
    /// ported: the GDScript it stands in for is the one path here.
    /// </summary>
    public class SinkSchedule
    {
        /// <summary>
        /// The phases the physics names, from where she stands (§5b.4) — Breaking while a hinge
        /// forms in her (SH33) — past these many degrees
        /// of list she is capsizing, past these listing; past these of trim she is by the head
        /// or the stern — whichever lean is the more of its own mark (est.).
        /// </summary>
        public const double CapsizingDeg = 30.0;
        public const double ListingDeg = 5.0;
        public const double TrimmedDeg = 2.0;

        /// <summary>How many ticks' poses are kept to be handed out again (PoseAt).</summary>
        public const int KeptPoses = 8;

        /// <summary>
        /// Every phase the physics names (PhysicalPhase), as the banner words them: what the
        /// catalogs each hold a line for.
        /// </summary>
        public static readonly IReadOnlyList<string> Phases = new[]
        {
            "Holed",
            "Flooding",
            "Listing",
            "By the head",
            "By the stern",
            "Capsizing",
            "Breaking",
            "Afloat",
            "Aground",
        };

        /// <summary>One of an authored scenario's events, placed on this match's ticks.</summary>
        public sealed class Scheduled
        {
            public SinkEvent Event;

            /// <summary>The tick its telegraph starts: At, for what is not telegraphed.</summary>
            public int WarnedAt;

            /// <summary>The tick it happens.</summary>
            public int At;

            /// <summary>The tick it is over: a lurch's swing is back; anything else, At.</summary>
            public int EndsAt;

            public Scheduled(SinkEvent scheduledEvent, int tick)
            {
                Event = scheduledEvent;
                At = tick;
                WarnedAt = tick;
                EndsAt = tick;
                if (Event.Kind == SinkEvent.EventKind.Lurch || Event.Kind == SinkEvent.EventKind.Collapse)
                {
                    WarnedAt = tick - Ticks.FromSeconds(Event.Warning);
                }

                if (Event.Kind == SinkEvent.EventKind.Lurch)
                {
                    EndsAt = tick + Ticks.FromSeconds(Event.Duration);
                }
            }
        }

        private readonly double _freeboard;
        private readonly Vec3 _pivot;
        private readonly int _startTick;
        private readonly List<int> _keyframeTicks = new List<int>();
        private readonly List<SinkKeyframe> _keyframes;

        /// <summary>In the scenario's order.</summary>
        private readonly List<Scheduled> _events = new List<Scheduled>();
        private readonly IcebergHit? _hit;
        private readonly HitDamage? _damage;
        private readonly int _hitTick = -1;

        /// <summary>
        /// The physics' sinking: how the hit was chosen, the bake, her cells, and the doors the
        /// ship shuts with the seconds each takes.
        /// </summary>
        private readonly MustSink.Choice? _choice;
        private readonly SinkTimeline? _timeline;
        private readonly CellMap? _cells;

        /// <summary>
        /// Her cells, when she has a structure but is never struck and rides at rest — no hit,
        /// no keyframes: every one of them dry, as her cells are before any hit; else null.
        /// </summary>
        private readonly CellMap? _dryCells;
        private readonly List<string> _doors = new List<string>();
        private readonly List<double> _doorTimes = new List<double>();
        private readonly List<ShipOpening> _passages = new List<ShipOpening>();
        private readonly List<ShipOpening> _failing = new List<ShipOpening>();
        private readonly double _clock = 1.0;

        /// <summary>
        /// Physics seconds after the hit to match seconds, by how far she has flooded (Q20): the
        /// physics' own, one to one, until a timeline paces it.
        /// </summary>
        private readonly PacedClock _paced = PacedClock.Even();

        /// <summary>
        /// What the physics announces, on its ticks, in the timeline's order; and the tick she
        /// is gone, or -1.
        /// </summary>
        private readonly List<SimEvent> _physicsEvents = new List<SimEvent>();
        private readonly int _goneTick = -1;
        private readonly int _plungeTick = -1;

        /// <summary>
        /// Per piece of her (SinkTimeline.Spans): its structure, its cells, its centre of mass,
        /// the place across the world that centre keeps (its pivot's while she is whole), every
        /// one of its cells' place among the timeline's — a leaf's that it was part of — and the
        /// tick it goes, -1 for never; and per hinge, the tick it started and the tick it parted
        /// the piece — or its time ran out, for one that held — and the piece it formed in.
        /// </summary>
        private readonly List<ShipStructure> _structures = new List<ShipStructure>();
        private readonly List<CellMap> _pieceCells = new List<CellMap>();
        private readonly List<Vec3> _pivots = new List<Vec3>();
        private readonly List<Vec3> _anchors = new List<Vec3>();
        private readonly List<int[]> _cellOf = new List<int[]>();
        private readonly List<int> _goneTicks = new List<int>();
        private readonly List<int> _hingeTicks = new List<int>();
        private readonly List<int> _hingePieces = new List<int>();

        /// <summary>
        /// The physics' lurches — the ticks each is warned, swings and is over, and the list it
        /// swings her by; the tick a cell first takes water, or -1; the tick the water stopped
        /// with her afloat, or -1; and the tick she first touches the bottom, or -1.
        /// </summary>
        private readonly List<int> _lurchTicks = new List<int>();
        private readonly List<double> _lurchHeels = new List<double>();
        private readonly int _floodingTick = -1;
        private readonly int _afloatTick = -1;

        /// <summary>
        /// What has given way, in the timeline's order: each failure's tick, what it names and
        /// how far it has gone (ShipPose.Opened); and her funnels' falls, in the same order.
        /// </summary>
        private readonly List<int> _failedTicks = new List<int>();
        private readonly List<string> _failedNames = new List<string>();
        private readonly List<byte> _failedStates = new List<byte>();
        private readonly List<FunnelFall> _falls = new List<FunnelFall>();
        private readonly int _agroundTick = -1;

        /// <summary>
        /// The poses last asked for and their ticks, the latest first (PoseAt): the ticks a
        /// frame asks about — the host's and the client's, the tick shown and the one before
        /// it, the sound's a second back, the contact watch's ahead — each built once. Never
        /// match state: no snapshot or digest holds them.
        /// </summary>
        private readonly List<int> _keptTicks = new List<int>();

        /// <summary>
        /// The sea's constants it was baked under, and where each cell's first water has run to
        /// (WaterFronts): made as the schedule is, from the timeline as it has come — again
        /// once more of it has (a timeline received a page at a time) — null for none.
        /// </summary>
        private readonly SeaPhysics? _sea;
        private WaterFronts? _fronts;
        private int _frontsOf = -1;
        private readonly List<ShipPose> _keptPoses = new List<ShipPose>();

        /// <summary>How many rows of flows Physical keeps to hand on (_sharedRows).</summary>
        private const int SharedRows = 4;

        /// <summary>
        /// What the poses Physical made last hold that the next share while it is the same to
        /// the bit, a pose being a value nobody changes (PoseAt): the last SharedRows rows their
        /// flows were read from, with those flows, the slot the next row made takes; how many
        /// failures the last pose had opened and that Opened; and each door's share shut and that
        /// DoorsShut, with a second set of shares to work the next tick's into. Rows, for the
        /// ticks a frame asks about read a few of them by turns. Each is made afresh when it
        /// differs and never changed after, so a reader that keeps one past its tick keeps what
        /// it was handed. Only PoseAt's thread touches them: PlacedAt, asked off it, makes its
        /// own. Never match state.
        /// </summary>
        private readonly int[] _sharedRows = { -1, -1, -1, -1 };
        private readonly double[][] _sharedFlows =
            { Array.Empty<double>(), Array.Empty<double>(), Array.Empty<double>(), Array.Empty<double>() };
        private int _nextRow;
        private int _sharedFailures = -1;
        private Dictionary<string, int> _sharedOpened = new Dictionary<string, int>();
        private Dictionary<string, double>? _sharedShut;
        private double[] _sharedShares = Array.Empty<double>();
        private double[] _shares = Array.Empty<double>();

        /// <summary>
        /// The sink stream is the sinking stream, SeedStreams' (match seed, "sink"), and this
        /// is the only place it is drawn (D4): the must-sink rule draws every hit it tries from
        /// it, on a structure — the hit, then its unevenness, the doors that jam and the
        /// openings left open — before the accepted bake, under a sea's physics; or, given a
        /// choice — a bake already made, or received — it draws and bakes nothing. Without a
        /// structure — the menu's backdrop — no hit is struck. A physical scenario given no
        /// sea, or no pacing of its own, reads the Data folder at dataRoot for them, as the
        /// Godot game loads its data's.
        /// </summary>
        public SinkSchedule(
            SinkScenario scenario,
            double freeboard,
            SimRng? sinkStream,
            ShipStructure? structure = null,
            SeaPhysics? sea = null,
            MustSink.Choice? chosen = null,
            string? dataRoot = null)
        {
            _freeboard = freeboard;
            _pivot = scenario.Pivot;
            _startTick = Ticks.FromSeconds(scenario.StartsAt);
            _keyframes = new List<SinkKeyframe>(scenario.Keyframes);
            foreach (SinkKeyframe keyframe in _keyframes)
            {
                _keyframeTicks.Add(Ticks.FromSeconds(keyframe.At));
            }

            foreach (SinkEvent sinkEvent in scenario.Events)
            {
                _events.Add(new Scheduled(sinkEvent, _startTick + Ticks.FromSeconds(sinkEvent.At)));
                if (sinkEvent.Kind == SinkEvent.EventKind.Plunge && _plungeTick == -1)
                {
                    _plungeTick = _events[_events.Count - 1].At;
                }
            }

            if (structure != null && !scenario.IsPhysical() && _keyframes.Count == 0)
            {
                _dryCells = new CellMap(structure);
            }

            if (structure == null || !scenario.IsPhysical())
            {
                return;
            }

            SeaPhysics physics = sea ?? SeaPhysics.LoadDefault(Needed(dataRoot));
            _sea = physics;
            if (chosen != null)
            {
                _choice = chosen;
            }
            else if (scenario.ExplicitHit != null)
            {
                _choice = MustSink.Given(structure, scenario, physics);
            }
            else
            {
                _choice = MustSink.Choose(structure, scenario, sinkStream!, physics);
            }

            _hit = _choice.Hit;
            _damage = _choice.Damage;
            _timeline = _choice.Timeline!;
            _hitTick = _startTick + Ticks.FromSeconds(_hit!.Moment);
            _clock = scenario.Clock;
            SinkPacing pacing = scenario.Pacing ?? scenario.Paced(Needed(dataRoot));
            _paced = pacing.ClockWith(_timeline.Sunk, scenario.SinksTypically);
            _cells = new CellMap(structure);
            Cut(structure);
            foreach (ShipOpening opening in structure.Openings)
            {
                if (opening.ShutsAtHit && !_damage!.Jammed.Contains(opening.Name))
                {
                    _doors.Add(opening.Name);
                    _doorTimes.Add(opening.ShutTime);
                }

                if (opening.Starts == ShipOpening.OpeningStart.Open || _damage!.LeftOpen.Contains(opening.Name))
                {
                    _passages.Add(opening);
                }
            }

            _passages.AddRange(_damage!.Openings);
            if (physics.Failures)
            {
                _failing = SinkFailures.Shut(structure, _damage);
            }

            foreach (SinkTimeline.Event timelineEvent in _timeline.Events)
            {
                int tick = TickOf(timelineEvent.Seconds);
                _physicsEvents.Add(
                    SimEvent.Physics(tick, (int)timelineEvent.Kind, timelineEvent.Name, timelineEvent.HeelDeg));
                switch (timelineEvent.Kind)
                {
                    case SinkTimeline.EventKind.Plunging:
                        _plungeTick = tick;
                        break;
                    case SinkTimeline.EventKind.Flooding:
                        _floodingTick = _floodingTick == -1 ? tick : _floodingTick;
                        break;
                    case SinkTimeline.EventKind.Lurching:
                        _lurchTicks.Add(tick);
                        break;
                    case SinkTimeline.EventKind.Lurched:
                        _lurchTicks.Add(tick);
                        _lurchTicks.Add(TickOf(timelineEvent.Seconds + timelineEvent.Lasts));
                        _lurchHeels.Add(timelineEvent.HeelDeg);
                        break;
                    case SinkTimeline.EventKind.Leaking:
                    case SinkTimeline.EventKind.GaveWay:
                        _failedTicks.Add(tick);
                        _failedNames.Add(timelineEvent.Name);
                        _failedStates.Add((byte)(timelineEvent.Kind == SinkTimeline.EventKind.GaveWay ? 2 : 1));
                        break;
                    case SinkTimeline.EventKind.FunnelFalling:
                        _falls.Add(FallOf(structure, timelineEvent, tick));
                        break;
                    case SinkTimeline.EventKind.Grounded:
                        _agroundTick = tick;
                        break;
                    case SinkTimeline.EventKind.Gone:
                        _goneTicks[timelineEvent.Piece] = tick;
                        break;
                    case SinkTimeline.EventKind.Hinging:
                        _hingeTicks.Add(tick);
                        _hingeTicks.Add(TickOf(timelineEvent.Seconds + timelineEvent.Lasts));
                        _hingePieces.Add(timelineEvent.Piece);
                        break;
                    case SinkTimeline.EventKind.Parted:
                        _hingeTicks[(_hingePieces.LastIndexOf(timelineEvent.Piece) * 2) + 1] = tick;
                        break;
                }
            }

            if (_timeline.GoneAt >= 0.0)
            {
                _goneTick = TickOf(_timeline.GoneAt);
            }

            if (_timeline.End == SinkTimeline.TimelineEnd.Afloat)
            {
                _afloatTick = EndTick();
            }

            // Made as her match loads, not at the first pose after the hit: half a second on the
            // Titanic would be a hitch mid-match.
            if (_timeline.IsWhole())
            {
                WaterFronts();
            }
        }

        /// <summary>The Data folder a physical schedule given no sea or pacing reads them from.</summary>
        private static string Needed(string? dataRoot)
        {
            return dataRoot ?? throw new ArgumentNullException(
                nameof(dataRoot), "a physical schedule needs its sea and its pacing, or the Data folder to read them from");
        }

        /// <summary>
        /// Every piece of her the timeline has, cut from a structure (PieceStructure): its
        /// structure, cells and centre of mass, where each of its cells' numbers lie in the
        /// timeline — the first leaf of it that has the cell — and where across the world its
        /// centre keeps its place: under the pose of the piece it broke from at the second it did.
        /// </summary>
        private void Cut(ShipStructure structure)
        {
            SinkTimeline timeline = _timeline!;
            int[] leaves = timeline.Leaves;
            List<int> firsts = new List<int>();
            int first = 0;
            foreach (int countOf in timeline.LeafCells)
            {
                firsts.Add(first);
                first += countOf;
            }

            for (int piece = 0; piece < timeline.Parents.Length; piece++)
            {
                Vec2 span = timeline.SpanOf(piece);
                ShipStructure made = piece == 0 ? structure : PieceStructure.Cut(structure, span.X, span.Y);
                _structures.Add(made);
                _pieceCells.Add(piece == 0 ? _cells! : new CellMap(made));
                double[] centre = made.MassCentre();
                _pivots.Add(new Vec3(centre[0], centre[1], centre[2]));
                _goneTicks.Add(-1);
            }

            for (int piece = 0; piece < _structures.Count; piece++)
            {
                Vec2 span = timeline.SpanOf(piece);
                List<int> at = new List<int>();
                foreach (FloodCell cell in _structures[piece].Cells)
                {
                    for (int leaf = 0; leaf < leaves.Length; leaf++)
                    {
                        Vec2 leafSpan = timeline.SpanOf(leaves[leaf]);
                        int index = _structures[leaves[leaf]].CellNamed(cell.Name);
                        if (leafSpan.X >= span.X && leafSpan.Y <= span.Y && index != -1)
                        {
                            at.Add(firsts[leaf] + index);
                            break;
                        }
                    }
                }

                _cellOf.Add(at.ToArray());
                if (piece == 0)
                {
                    _anchors.Add(_pivots[0]);
                    continue;
                }

                double born = timeline.Born[piece];
                int frame = timeline.FrameAt(born);
                int next = SimMath.Min(frame + 1, timeline.Count() - 1);
                double length = timeline.Times[next] - timeline.Times[frame];
                double weight = length > 0.0 ? SimMath.Clamp((born - timeline.Times[frame]) / length, 0.0, 1.0) : 0.0;
                ShipPose parent = PiecePose(timeline.Parents[piece], frame, next, weight, born);
                _anchors.Add(parent.Transform * _pivots[piece]);
            }
        }

        /// <summary>
        /// What makes a schedule of a tool's own (ForMatch, MatchConfig.ScheduleAs): its
        /// constructor, where the Godot game is handed its class.
        /// </summary>
        public delegate SinkSchedule Maker(
            SinkScenario scenario,
            double freeboard,
            SimRng? sinkStream,
            ShipStructure? structure,
            SeaPhysics? sea,
            MustSink.Choice? chosen,
            string? dataRoot);

        /// <summary>
        /// The schedule of a config's match: its scenario on its ship, its sinking as the
        /// config has it baked or received (MatchConfig.Sinking), its funnels' falls placed on
        /// her decks (PlaceFalls). Built as madeAs, a SinkSchedule of a tool's own
        /// (MatchConfig.ScheduleAs), when one is given — the same schedule, its class another.
        /// Its sea and its pacing are the config's Data folder's.
        /// </summary>
        public static SinkSchedule ForMatch(MatchConfig config, Maker? madeAs = null)
        {
            SimRng sinkStream = SeedStreams.Derive(config.MatchSeed, "sink");
            Maker kind = madeAs != null
                ? madeAs
                : (scenario, freeboard, stream, structure, sea, chosen, dataRoot) =>
                    new SinkSchedule(scenario, freeboard, stream, structure, sea, chosen, dataRoot);
            bool sinks = config.Ship.Structure != null && config.Scenario.IsPhysical();
            SinkSchedule schedule = kind(
                config.Scenario,
                config.Ship.Freeboard,
                sinkStream,
                config.Ship.Structure,
                sinks ? config.Sea() : null,
                config.Sinking(),
                config.DataRoot);
            schedule.PlaceFalls(config.Ship, config.Rules.RailingHeight, config.Grid());
            return schedule;
        }

        /// <summary>
        /// Places what each funnel's fall does on a layout as the authored collapses and
        /// railing failures were placed: the roofs too light for it that it lands on collapse
        /// on its landing tick, telegraphed from its creak, and the railings it lands across,
        /// so tall, fail then — what lies under it Surfaces' to say, on a grid of the rules'
        /// cells.
        /// </summary>
        public void PlaceFalls(ShipLayout layout, double railingHeight, IndexRules grid)
        {
            if (_falls.Count == 0)
            {
                return;
            }

            Surfaces surfaces = new Surfaces(layout, grid);
            foreach (FunnelFall fall in _falls)
            {
                foreach (string platformName in fall.LandsOn(layout, surfaces))
                {
                    SinkEvent collapse = new SinkEvent();
                    collapse.Kind = SinkEvent.EventKind.Collapse;
                    collapse.Platform = platformName;
                    collapse.Warning = Ticks.ToSeconds(fall.LandsAt - fall.WarnedAt);
                    _events.Add(new Scheduled(collapse, fall.LandsAt));
                }

                foreach (int railing in fall.Crosses(surfaces, railingHeight))
                {
                    SinkEvent failing = new SinkEvent();
                    failing.Kind = SinkEvent.EventKind.RailingFail;
                    failing.Railing = railing;
                    _events.Add(new Scheduled(failing, fall.LandsAt));
                }
            }
        }

        /// <summary>
        /// The fall an event — a FunnelFalling on a tick — places of the funnel of a structure
        /// it names: creaking from its warning, landing its fall's time on.
        /// </summary>
        private FunnelFall FallOf(ShipStructure structure, SinkTimeline.Event timelineEvent, int tick)
        {
            ShipFitting? funnel = null;
            foreach (ShipFitting fitting in structure.Fittings)
            {
                if (fitting.Name == timelineEvent.Name)
                {
                    funnel = fitting;
                }
            }

            int lands = TickOf(timelineEvent.Seconds + timelineEvent.Lasts);
            return new FunnelFall(funnel!, timelineEvent.Along, TickOf(timelineEvent.Warned), tick, lands);
        }

        /// <summary>
        /// The match tick so many seconds of physics after the hit is, through her paced clock,
        /// quickened by the scenario's (Q20), and Ticks: the one conversion.
        /// </summary>
        private int TickOf(double seconds)
        {
            return _hitTick + Ticks.FromSeconds(_paced.MatchOf(seconds) / _clock);
        }

        /// <summary>
        /// The match tick so many seconds of physics after the hit, or -1 without a physical
        /// sinking: where a tool jumps to a moment of the sinking (MatchJump), and by which a
        /// page of a timeline sent a page at a time is due at a client.
        /// </summary>
        public virtual int PhysicsTick(double seconds)
        {
            return _timeline != null ? TickOf(seconds) : -1;
        }

        /// <summary>
        /// The physics second after the hit a match tick stands at: Ticks' answer, through the
        /// scenario's clock and her paced clock — the one mapping, read the other way.
        /// </summary>
        private double SecondsAt(int tick)
        {
            return _paced.PhysicsOf(Ticks.ToSeconds(tick - _hitTick) * _clock);
        }

        /// <summary>
        /// The physics second after the hit a match tick stands at, or 0 without a physical
        /// sinking: what a transcript tells of how far the sinking had come.
        /// </summary>
        public double PhysicsAt(int tick)
        {
            return _timeline != null ? SecondsAt(tick) : 0.0;
        }

        /// <summary>How far, 0…1, a tick's physics second stands from a kept state to the next.</summary>
        private double Weight(int frame, int tick)
        {
            int next = SimMath.Min(frame + 1, _timeline!.Count() - 1);
            double span = _timeline.Times[next] - _timeline.Times[frame];
            if (span <= 0.0)
            {
                return 0.0;
            }

            return SimMath.Clamp((SecondsAt(tick) - _timeline.Times[frame]) / span, 0.0, 1.0);
        }

        /// <summary>
        /// Her pose at a tick: built the first time it is asked for and handed out again to
        /// everyone who asks for that tick while it is kept — a value nobody changes
        /// (ShipPose), the same answer a fresh schedule builds (D7).
        /// </summary>
        public ShipPose PoseAt(int tick)
        {
            int kept = _keptTicks.IndexOf(tick);
            ShipPose pose;
            if (kept == -1)
            {
                pose = Posed(tick);
                if (_keptTicks.Count == KeptPoses)
                {
                    _keptTicks.RemoveAt(KeptPoses - 1);
                    _keptPoses.RemoveAt(_keptPoses.Count - 1);
                }
            }
            else
            {
                pose = _keptPoses[kept];
                if (kept == 0)
                {
                    return pose;
                }

                _keptTicks.RemoveAt(kept);
                _keptPoses.RemoveAt(kept);
            }

            _keptTicks.Insert(0, tick);
            _keptPoses.Insert(0, pose);
            return pose;
        }

        /// <summary>
        /// Her pose at a tick, built afresh: the one place a pose is made (PoseAt), and what a
        /// schedule of a tool's or a test's own overrides to make its poses.
        /// </summary>
        protected virtual ShipPose Posed(int tick)
        {
            if (_timeline != null)
            {
                ShipPose physical = Physical(tick);
                Happened(physical, tick);
                physical.ShareWithPieces();
                return physical;
            }

            ShipPose pose = Keyframed(tick);
            if (_dryCells != null)
            {
                Dry(pose);
            }

            double swing = Happened(pose, tick);
            if (swing != 0.0)
            {
                pose.HeelDeg += swing;
                pose.Transform = TransformOf(pose.Sink, pose.TrimDeg, pose.HeelDeg);
            }

            return pose;
        }

        /// <summary>
        /// A pose with her cells, each dry: its water at its floor's lowest corner, as the bake
        /// has a cell before any hit — not the sea, which an authored pose's points read in her
        /// where it has no cells.
        /// </summary>
        private void Dry(ShipPose pose)
        {
            pose.Cells = _dryCells;
            pose.Levels = new double[_dryCells!.Count()];
            for (int cell = 0; cell < _dryCells.Count(); cell++)
            {
                Aabb box = _dryCells.BoxOf(cell);
                double lowest = double.PositiveInfinity;
                Vec3[] corners =
                {
                    box.Position,
                    box.Position + new Vec3(box.Size.X, 0.0, 0.0),
                    box.Position + new Vec3(0.0, 0.0, box.Size.Z),
                    box.Position + new Vec3(box.Size.X, 0.0, box.Size.Z),
                };
                foreach (Vec3 corner in corners)
                {
                    lowest = SimMath.Min(lowest, pose.WorldHeight(corner));
                }

                pose.Levels[cell] = lowest;
            }
        }

        /// <summary>
        /// What the scheduled events have done to a pose by a tick — the telegraphs running, the
        /// collapses and railing failures that have happened — and the heel the lurch under way
        /// adds to it, which it gives.
        /// </summary>
        private double Happened(ShipPose pose, int tick)
        {
            double swing = 0.0;
            foreach (Scheduled scheduled in _events)
            {
                SinkEvent sinkEvent = scheduled.Event;
                if (tick >= scheduled.WarnedAt && tick < scheduled.At)
                {
                    if (sinkEvent.Kind == SinkEvent.EventKind.Lurch)
                    {
                        pose.LurchWarning = sinkEvent.HeelDeg;
                    }
                    else if (sinkEvent.Kind == SinkEvent.EventKind.Collapse)
                    {
                        pose.Collapsing.Add(sinkEvent.Platform);
                    }
                }

                if (tick < scheduled.At)
                {
                    continue;
                }

                switch (sinkEvent.Kind)
                {
                    case SinkEvent.EventKind.Lurch:
                        if (tick < scheduled.EndsAt)
                        {
                            pose.Lurch = sinkEvent.HeelDeg;
                            double swung = (double)(tick - scheduled.At) / (scheduled.EndsAt - scheduled.At);
                            swing += sinkEvent.HeelDeg * SimMath.Sin(SimMath.Pi * swung);
                        }

                        break;
                    case SinkEvent.EventKind.Collapse:
                        pose.Collapsed.Add(sinkEvent.Platform);
                        break;
                    case SinkEvent.EventKind.RailingFail:
                        pose.BrokenRailings.Add(sinkEvent.Railing);
                        break;
                }
            }

            return swing;
        }

        /// <summary>
        /// The pose the bake has at a tick, read between the two kept states either side of its
        /// physics second: her rotation blended from one to the other (SinkTimeline.Blend), the
        /// sea's height up her and every cell's water carried between them, and every cell's
        /// pocket as the timeline reads it (SinkTimeline.Pocket); at rest before the hit and as
        /// last kept after the end. She turns about her centre of mass, which keeps its place
        /// across the world, and stands as high as the sea up her says — at rest at her
        /// freeboard, as an authored pose does. Her trim and heel are read off the rotation.
        /// </summary>
        private ShipPose Physical(int tick)
        {
            SinkTimeline timeline = _timeline!;
            int frame = 0;
            double weight = 0.0;
            if (tick > _hitTick)
            {
                frame = timeline.FrameAt(SecondsAt(tick));
                weight = Weight(frame, tick);
            }

            int next = SimMath.Min(frame + 1, timeline.Count() - 1);
            double seconds = tick > _hitTick ? SecondsAt(tick) : 0.0;
            ShipPose pose = PiecePose(0, frame, next, weight, seconds);
            if (_structures.Count > 1)
            {
                pose.Standing = timeline.PiecesAt(seconds);
                for (int piece = 0; piece < _structures.Count; piece++)
                {
                    ShipPose own = piece == 0 ? pose : PiecePose(piece, frame, next, weight, seconds);
                    pose.Pieces.Add(own);
                }
            }

            if (tick > _hitTick && timeline.Passages.Count != 0)
            {
                pose.Passages = timeline.Passages;

                // Each passage's flow as SinkTimeline.Flow reads it, its stretch of flows at once:
                // a pose's before it read from the same row of a timeline that only grows.
                int row = SimMath.Max(frame, next) * timeline.Passages.Count;
                double[]? flows = null;
                for (int slot = 0; slot < SharedRows && flows == null; slot++)
                {
                    if (_sharedRows[slot] == row && _sharedFlows[slot].Length == timeline.Passages.Count)
                    {
                        flows = _sharedFlows[slot];
                    }
                }

                if (flows == null)
                {
                    flows = new double[timeline.Passages.Count];
                    timeline.Flows.CopyTo(row, flows, 0, flows.Length);
                    _sharedRows[_nextRow] = row;
                    _sharedFlows[_nextRow] = flows;
                    _nextRow = (_nextRow + 1) % SharedRows;
                }

                pose.Flows = flows;
                WaterFronts? fronts = WaterFronts();
                if (fronts != null)
                {
                    fronts.Pose(pose, seconds);
                }
            }

            DoorsShared(pose, tick, seconds);
            foreach (FunnelFall fall in _falls)
            {
                if (fall.WarnedAt <= tick)
                {
                    pose.Falls.Add(fall);
                }

                if (fall.LandsAt <= tick)
                {
                    pose.Felled.Add(fall);
                }
            }

            for (int lurch = 0; lurch < _lurchHeels.Count; lurch++)
            {
                if (tick >= _lurchTicks[lurch * 3] && tick < _lurchTicks[(lurch * 3) + 1])
                {
                    pose.LurchWarning = _lurchHeels[lurch];
                }
                else if (tick >= _lurchTicks[(lurch * 3) + 1] && tick < _lurchTicks[(lurch * 3) + 2])
                {
                    pose.Lurch = _lurchHeels[lurch];
                }
            }

            return pose;
        }

        /// <summary>
        /// Where each cell's first water has run to (WaterFronts, #642): a pure function of the
        /// timeline, made once — again as more of a timeline still coming comes — null without a
        /// physical sinking or with no cell spreading. Her whole ship's cells: a piece she breaks
        /// into keeps its water as before.
        /// </summary>
        public WaterFronts? WaterFronts()
        {
            if (_timeline == null || _timeline.Passages.Count == 0)
            {
                return null;
            }

            if (_frontsOf == _timeline.Count())
            {
                return _fronts;
            }

            _frontsOf = _timeline.Count();
            ShipStructure structure = _structures[0];
            byte[] wet = new byte[structure.Cells.Count];
            for (int cell = 0; cell < structure.Cells.Count; cell++)
            {
                wet[cell] = (byte)(HoldsWater(cell, 0) ? 1 : 0);
            }

            double[] rises = new double[_timeline.Count()];
            for (int frame = 0; frame < _timeline.Count(); frame++)
            {
                int leaf = _timeline.LeafOf(StandingAt(0, _timeline.Times[frame]));
                rises[frame] = _freeboard - (_timeline.SeaOf(frame, leaf) - _timeline.Rest);
            }

            List<ShipOpening> more = new List<ShipOpening>();
            if (_damage != null)
            {
                more.AddRange(_damage.Openings);
            }

            more.AddRange(_failing);
            _fronts = new WaterFronts(
                _timeline, structure, more, _cellOf[0], wet, _sea!.SpreadFroude, _sea.Gravity, rises);

            // A cell holding water already as its first front starts — through a leak or a deck's
            // gaps, which start none — keeps it everywhere.
            foreach (int cell in new List<int>(_fronts.SpreadingCells()))
            {
                if (HoldsWater(cell, _timeline.FrameAt(_fronts.SpanOf(cell).X)))
                {
                    _fronts.Drop(cell);
                }
            }

            if (_fronts.IsEmpty())
            {
                _fronts = null;
            }

            return _fronts;
        }

        /// <summary>
        /// Whether a cell of her whole ship holds water at a kept state: more than CellMap.Dry
        /// over its floor's lowest corner as she lies then.
        /// </summary>
        private bool HoldsWater(int cell, int frame)
        {
            SinkTimeline timeline = _timeline!;
            double seconds = timeline.Times[frame];
            Basis turn = new Basis(timeline.Blend(frame, frame, 0.0, timeline.LeafOf(StandingAt(0, seconds))));
            Aabb box = _cells!.BoxOf(cell);
            double lowest = double.PositiveInfinity;
            Vec3[] corners =
            {
                box.Position,
                box.Position + new Vec3(box.Size.X, 0.0, 0.0),
                box.Position + new Vec3(0.0, 0.0, box.Size.Z),
                box.Position + new Vec3(box.Size.X, 0.0, box.Size.Z),
            };
            foreach (Vec3 corner in corners)
            {
                lowest = SimMath.Min(lowest, (turn * corner).Y);
            }

            return timeline.Heads[(frame * timeline.Cells) + _cellOf[0][cell]] > lowest + CellMap.Dry;
        }

        /// <summary>
        /// Her trim and heel at a tick, in degrees, as her bake has them (LeansOf): her first
        /// piece's, which her pose at the tick has (Physical), read the same way but without the
        /// rest of the pose — what the HUD's phase banner asks each frame (#410).
        /// </summary>
        public double[] LeansAt(int tick)
        {
            SinkTimeline timeline = _timeline!;
            int frame = 0;
            double weight = 0.0;
            if (tick > _hitTick)
            {
                frame = timeline.FrameAt(SecondsAt(tick));
                weight = Weight(frame, tick);
            }

            int next = SimMath.Min(frame + 1, timeline.Count() - 1);
            double seconds = tick > _hitTick ? SecondsAt(tick) : 0.0;
            int leaf = timeline.LeafOf(StandingAt(0, seconds));
            return LeansOf(new Basis(timeline.Blend(frame, next, weight, leaf)));
        }

        /// <summary>
        /// A piece's pose some weight of the way from a kept state to the next, so many seconds
        /// of physics after the hit (Physical): where the piece of her standing then that it is
        /// part of — or, once it has broken, the first it broke into — stands, with its rotation
        /// and sea, turned about its centre of mass, which keeps its place across the world, as
        /// high as the sea up it says; its own cells' water and air as the timeline has them.
        /// </summary>
        private ShipPose PiecePose(int piece, int frame, int next, double weight, double seconds)
        {
            SinkTimeline timeline = _timeline!;
            ShipPose pose = Placed(piece, frame, next, weight, seconds);
            Vec3 origin = pose.Transform.Origin;
            pose.Cells = _pieceCells[piece];
            int[] cells = _cellOf[piece];
            int count = timeline.Cells;
            pose.Levels = new double[cells.Length];
            pose.Pockets = new double[cells.Length];
            pose.Lit = new byte[cells.Length];
            for (int cell = 0; cell < cells.Length; cell++)
            {
                int at = cells[cell];
                double head = SimMath.Lerp(
                    timeline.Heads[(frame * count) + at], timeline.Heads[(next * count) + at], weight);
                pose.Levels[cell] = head + origin.Y;
                pose.Pockets[cell] = timeline.Pocket(frame, next, weight, at);
                pose.Lit[cell] = (byte)timeline.Lit(frame, at);
            }

            return pose;
        }

        /// <summary>A piece's pose as PiecePose has it, but for its cells: where it stands.</summary>
        private ShipPose Placed(int piece, int frame, int next, double weight, double seconds)
        {
            SinkTimeline timeline = _timeline!;
            int standing = StandingAt(piece, seconds);
            int leaf = timeline.LeafOf(standing);
            double sea = SimMath.Lerp(timeline.SeaOf(frame, leaf), timeline.SeaOf(next, leaf), weight);
            Basis turn = new Basis(timeline.Blend(frame, next, weight, leaf));
            double sink = sea - timeline.Rest;
            Vec3 origin = (turn * -_pivots[standing]) + _anchors[standing];
            origin = origin.WithY(_freeboard - sink);
            double[] leans = LeansOf(turn);
            return new ShipPose(sink, leans[0], leans[1], new Transform3D(turn, origin));
        }

        /// <summary>
        /// Her watertight doors on a pose, at a tick, so many seconds after the hit: those
        /// failed, jammed or open (Opened), and how far each the ship shuts is shut.
        /// </summary>
        private void DoorsOf(ShipPose pose, int tick, double seconds)
        {
            for (int failed = 0; failed < _failedTicks.Count; failed++)
            {
                if (_failedTicks[failed] > tick)
                {
                    break;
                }

                pose.Opened[_failedNames[failed]] = _failedStates[failed];
            }

            if (tick >= _hitTick)
            {
                for (int door = 0; door < _doors.Count; door++)
                {
                    pose.DoorsShut[_doors[door]] = 1.0 - SinkOpenings.OpenShare(_doorTimes[door], seconds);
                }
            }
        }

        /// <summary>
        /// Her watertight doors on a pose Physical makes, as DoorsOf has them, but the last
        /// pose's Opened and DoorsShut handed on while they hold the same: Opened while no more
        /// failures have come by the tick, DoorsShut while every door's share shut is the same
        /// to the bit — once they have all shut, to the end.
        /// </summary>
        private void DoorsShared(ShipPose pose, int tick, double seconds)
        {
            int failures = 0;
            while (failures < _failedTicks.Count && _failedTicks[failures] <= tick)
            {
                failures++;
            }

            if (failures != _sharedFailures)
            {
                Dictionary<string, int> opened = new Dictionary<string, int>();
                for (int failed = 0; failed < failures; failed++)
                {
                    opened[_failedNames[failed]] = _failedStates[failed];
                }

                _sharedOpened = opened;
                _sharedFailures = failures;
            }

            pose.Opened = _sharedOpened;
            if (tick < _hitTick)
            {
                return;
            }

            if (_shares.Length != _doors.Count)
            {
                _shares = new double[_doors.Count];
            }

            bool same = _sharedShut != null && _sharedShares.Length == _doors.Count;
            for (int door = 0; door < _doors.Count; door++)
            {
                _shares[door] = 1.0 - SinkOpenings.OpenShare(_doorTimes[door], seconds);
                same = same && BitConverter.DoubleToInt64Bits(_shares[door]) == BitConverter.DoubleToInt64Bits(_sharedShares[door]);
            }

            if (!same)
            {
                Dictionary<string, double> shut = new Dictionary<string, double>(_doors.Count);
                for (int door = 0; door < _doors.Count; door++)
                {
                    shut[_doors[door]] = _shares[door];
                }

                _sharedShut = shut;
                double[] worked = _shares;
                _shares = _sharedShares;
                _sharedShares = worked;
            }

            pose.DoorsShut = _sharedShut!;
        }

        /// <summary>
        /// Her pose at a tick as PoseAt has it but for what is in her — where she and each piece
        /// of her standing then stand, and her watertight doors — read off the timeline alone,
        /// never kept: the frames a ShapeWarmer foresees her pieces turning onto, asked off the
        /// main thread. Null without a physical sinking.
        /// </summary>
        public ShipPose? PlacedAt(int tick)
        {
            if (_timeline == null)
            {
                return null;
            }

            int frame = 0;
            double weight = 0.0;
            if (tick > _hitTick)
            {
                frame = _timeline.FrameAt(SecondsAt(tick));
                weight = Weight(frame, tick);
            }

            int next = SimMath.Min(frame + 1, _timeline.Count() - 1);
            double seconds = tick > _hitTick ? SecondsAt(tick) : 0.0;
            ShipPose pose = Placed(0, frame, next, weight, seconds);
            DoorsOf(pose, tick, seconds);
            if (_structures.Count > 1)
            {
                pose.Standing = _timeline.PiecesAt(seconds);
                for (int piece = 0; piece < _structures.Count; piece++)
                {
                    ShipPose own = piece == 0 ? pose : Placed(piece, frame, next, weight, seconds);
                    own.DoorsShut = pose.DoorsShut;
                    own.Opened = pose.Opened;
                    pose.Pieces.Add(own);
                }
            }

            return pose;
        }

        /// <summary>
        /// The piece of her standing so many seconds after the hit that a piece is part of —
        /// itself, or a piece it broke from that had not broken by then — or, once it has
        /// broken by then, the first it broke into: whose place in the world it has.
        /// </summary>
        private int StandingAt(int piece, double seconds)
        {
            SinkTimeline timeline = _timeline!;
            int at = piece;
            while (timeline.Born[at] > seconds)
            {
                at = timeline.Parents[at];
            }

            int first = Array.IndexOf(timeline.Parents, at);
            while (first != -1 && timeline.Born[first] < seconds)
            {
                at = first;
                first = Array.IndexOf(timeline.Parents, at);
            }

            return at;
        }

        /// <summary>
        /// Her trim and heel in degrees — positive bow down and starboard down — under a turn,
        /// the world's axes of her ship's: the one reading of a physics attitude's leans, for a
        /// pose and for every label read off a timeline (OutcomeClassifier).
        /// </summary>
        public static double[] LeansOf(Basis turn)
        {
            double trim = SimMath.RadToDeg(SimMath.Atan2(-turn.X.Y, turn.X.X));
            return new[] { trim, SimMath.RadToDeg(SimMath.Atan2(turn.Y.Z, turn.Z.Z)) };
        }

        /// <summary>
        /// Every event of an authored scenario, and every collapse and railing failure a
        /// funnel's fall brings (PlaceFalls), that has happened by a tick, in its order.
        /// </summary>
        public List<Scheduled> Fired(int tick)
        {
            List<Scheduled> found = new List<Scheduled>();
            foreach (Scheduled scheduled in _events)
            {
                if (scheduled.At <= tick)
                {
                    found.Add(scheduled);
                }
            }

            return found;
        }

        /// <summary>
        /// What the sinking announces on a tick: the iceberg striking, then every telegraph that
        /// starts, then every event that happens, each in the scenario's order.
        /// </summary>
        public List<SimEvent> EventsAt(int tick)
        {
            List<SimEvent> found = new List<SimEvent>();
            if (tick == _hitTick)
            {
                found.Add(SimEvent.Holed(tick));
            }

            foreach (SimEvent physicsEvent in _physicsEvents)
            {
                if (physicsEvent.Tick == tick)
                {
                    found.Add(physicsEvent);
                }
            }

            foreach (Scheduled scheduled in _events)
            {
                if (scheduled.WarnedAt == tick && scheduled.WarnedAt < scheduled.At)
                {
                    found.Add(SimEvent.Sinking(tick, scheduled.Event, true));
                }
            }

            foreach (Scheduled scheduled in _events)
            {
                if (scheduled.At == tick)
                {
                    found.Add(SimEvent.Sinking(tick, scheduled.Event, false));
                }
            }

            return found;
        }

        /// <summary>
        /// The tick the sinking ends on: the bake's last kept second, or an authored fixture's
        /// last keyframe. What was the cap, before the physics (§5b.4).
        /// </summary>
        public int EndTick()
        {
            if (_timeline != null)
            {
                return TickOf(_timeline.Length());
            }

            if (_keyframes.Count == 0)
            {
                return -1;
            }

            return _startTick + _keyframeTicks[_keyframeTicks.Count - 1];
        }

        /// <summary>
        /// The tick she is wholly under the sea and going down, or -1 when she never is: an
        /// authored fixture, or an explicit hit she floats on.
        /// </summary>
        public int GoneTick()
        {
            return _goneTick;
        }

        /// <summary>
        /// The tick a piece of her (SinkTimeline.Spans) is wholly under the sea and going down,
        /// or -1 when it never is: what puts out whoever is still in it then — the whole ship's,
        /// GoneTick, without a physical sinking.
        /// </summary>
        public virtual int PieceGoneTick(int piece)
        {
            return _goneTicks.Count != 0 ? _goneTicks[piece] : _goneTick;
        }

        /// <summary>
        /// Her structure cut to a piece of her (PieceStructure): her own for the whole ship.
        /// </summary>
        public ShipStructure StructureOf(int piece)
        {
            return _structures[piece];
        }

        /// <summary>
        /// How many pieces of her the timeline has (SinkTimeline.Spans): 1 while she does not
        /// break, or without a physical sinking.
        /// </summary>
        public int PieceCount()
        {
            return SimMath.Max(_structures.Count, 1);
        }

        /// <summary>
        /// Where a piece runs along her, and the piece it broke from (SinkTimeline.SpanOf,
        /// SinkTimeline.Parents).
        /// </summary>
        public Vec2 SpanOf(int piece)
        {
            return _timeline != null
                ? _timeline.SpanOf(piece)
                : new Vec2(double.NegativeInfinity, double.PositiveInfinity);
        }

        public int ParentOf(int piece)
        {
            return _timeline != null ? _timeline.Parents[piece] : -1;
        }

        /// <summary>
        /// The tick the plunge begins — her main deck under the sea, or an authored fixture's
        /// Plunge — or -1 for never.
        /// </summary>
        public int PlungeTick()
        {
            return _plungeTick;
        }

        /// <summary>How the match's hit was chosen and baked, or null without a physical sinking.</summary>
        public MustSink.Choice? Choice()
        {
            return _choice;
        }

        /// <summary>
        /// The openings water can pass after the hit, as the physics has them (SinkStepper):
        /// those that start open or were left open, and the gash's — a door the ship shuts,
        /// while the pose has it open. Empty without a physical sinking.
        /// </summary>
        public virtual List<ShipOpening> Passages()
        {
            return _passages;
        }

        /// <summary>
        /// What is shut until it fails, with the failures stage on (SinkFailures.Shut): water
        /// passes it while the pose has it leaking or given way (ShipPose.Opened).
        /// </summary>
        public List<ShipOpening> Failing()
        {
            return _failing;
        }

        /// <summary>
        /// Every event of an authored scenario, and every collapse and railing failure a
        /// funnel's fall brings (PlaceFalls), whenever it happens: what a scene builds for.
        /// (The Godot game's scheduled(): a class and a function cannot share a name here.)
        /// </summary>
        public List<Scheduled> ScheduledEvents()
        {
            return _events;
        }

        /// <summary>The bake, or null without a physical sinking.</summary>
        public virtual SinkTimeline? Timeline()
        {
            return _timeline;
        }

        /// <summary>The match's iceberg hit as drawn, or null for none.</summary>
        public IcebergHit? Hit()
        {
            return _hit;
        }

        /// <summary>
        /// What the hit does to the ship — its gash and the fittings it finds — or null for
        /// none.
        /// </summary>
        public HitDamage? Damage()
        {
            return _damage;
        }

        /// <summary>The tick the iceberg strikes, or -1 for none.</summary>
        public int HitTick()
        {
            return _hitTick;
        }

        /// <summary>
        /// The name of the phase the sinking is in at a tick, or "" before it has one. The
        /// physics' is named from where she stands then (§5b.4): Holed until a cell takes
        /// water, then Flooding; Listing, By the head or By the stern once she leans past their
        /// marks; Capsizing past its list; Aground once she has touched the bottom; Afloat once
        /// the water has stopped. An authored fixture's is the last keyframe's by then that
        /// names one.
        /// </summary>
        public string PhaseAt(int tick)
        {
            if (_timeline != null)
            {
                return PhysicalPhase(tick);
            }

            int elapsed = tick - _startTick;
            string phase = "";
            for (int index = 0; index < _keyframes.Count; index++)
            {
                if (_keyframeTicks[index] > elapsed)
                {
                    break;
                }

                if (_keyframes[index].Phase != "")
                {
                    phase = _keyframes[index].Phase;
                }
            }

            return phase;
        }

        private string PhysicalPhase(int tick)
        {
            if (tick < _hitTick)
            {
                return "";
            }

            for (int hinge = 0; hinge < _hingeTicks.Count; hinge += 2)
            {
                if (tick >= _hingeTicks[hinge] && tick < _hingeTicks[hinge + 1])
                {
                    return "Breaking";
                }
            }

            if (_afloatTick != -1 && tick >= _afloatTick)
            {
                return "Afloat";
            }

            return _agroundTick != -1 && tick >= _agroundTick ? "Aground" : LeaningPhase(tick);
        }

        /// <summary>The phase a tick has from how she leans — or else from her water.</summary>
        private string LeaningPhase(int tick)
        {
            double[] leans = LeansAt(tick);
            double trim = leans[0];
            double heel = leans[1];
            double listing = SimMath.Abs(heel) / ListingDeg;
            double trimmed = SimMath.Abs(trim) / TrimmedDeg;
            if (SimMath.Abs(heel) >= CapsizingDeg)
            {
                return "Capsizing";
            }

            if (listing >= 1.0 && listing >= trimmed)
            {
                return "Listing";
            }

            if (trimmed >= 1.0)
            {
                return trim > 0.0 ? "By the head" : "By the stern";
            }

            return _floodingTick != -1 && tick >= _floodingTick ? "Flooding" : "Holed";
        }

        /// <summary>The keyframes' pose at a tick, before any event.</summary>
        private ShipPose Keyframed(int tick)
        {
            int elapsed = tick - _startTick;
            if (elapsed < 0 || _keyframes.Count == 0)
            {
                return Pose(0.0, 0.0, 0.0);
            }

            int last = _keyframes.Count - 1;
            if (elapsed >= _keyframeTicks[last])
            {
                SinkKeyframe held = _keyframes[last];
                return Pose(held.Sink, held.TrimDeg, held.HeelDeg);
            }

            if (elapsed <= _keyframeTicks[0])
            {
                SinkKeyframe first = _keyframes[0];
                return Pose(first.Sink, first.TrimDeg, first.HeelDeg);
            }

            int next = 1;
            while (_keyframeTicks[next] <= elapsed)
            {
                next += 1;
            }

            SinkKeyframe from = _keyframes[next - 1];
            SinkKeyframe to = _keyframes[next];
            int span = _keyframeTicks[next] - _keyframeTicks[next - 1];
            double weight = (double)(elapsed - _keyframeTicks[next - 1]) / span;
            return Pose(
                SimMath.Lerp(from.Sink, to.Sink, weight),
                SimMath.Lerp(from.TrimDeg, to.TrimDeg, weight),
                SimMath.Lerp(from.HeelDeg, to.HeelDeg, weight));
        }

        private ShipPose Pose(double sink, double trimDeg, double heelDeg)
        {
            return new ShipPose(sink, trimDeg, heelDeg, TransformOf(sink, trimDeg, heelDeg));
        }

        /// <summary>
        /// Positive trim turns the bow (+x) down and positive heel turns starboard (+z)
        /// down, both about the scenario's pivot; then the ship drops by the sink.
        /// </summary>
        private Transform3D TransformOf(double sink, double trimDeg, double heelDeg)
        {
            Basis tilt = new Basis(Vec3.Back, -SimMath.DegToRad(trimDeg)) * new Basis(Vec3.Right, SimMath.DegToRad(heelDeg));

            // How far she has dropped is held as a Godot Vector3 holds it: a deck an authored
            // sinking puts a rule's depth under the sea (stand_depth, 0.4 m) stands that depth
            // under it as the 32-bit float has it, a hair over, and a swimmer over it swims
            // on where the double, a hair under, stood it up (test_swimming's submerged edge).
            Vec3 origin = new Vec3(0.0, _freeboard - sink, 0.0).Held() + _pivot - (tilt * _pivot);
            return new Transform3D(tilt, origin);
        }
    }
}
