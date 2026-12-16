using System;
using System.Collections.Generic;
using System.Globalization;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The match, as an engine-free fixed-tick simulation (D1, D2). Step() with one
    /// InputFrame per seat is the only way anything happens (D3); Snapshot() is the
    /// whole truth and FromSnapshot() continues it exactly (D5). Once she breaks (SH33) a
    /// tick runs piece by piece of her (Pieces), aft to fore: the bodies on each move, shove
    /// and swim in that piece's space and frame, under its pose; a body that leaves its
    /// piece in the air or the sea over another is carried across through the world.
    /// </summary>
    public sealed partial class MatchSim
    {
        /// <summary>
        /// 13: what a seat hangs by, and whether it scrambles (the Rust game's ADR 0106); 14: a
        /// bonus's id, piece, point, whether it floats, and when and by whom it was knocked loose
        /// (the Rust game's ADRs 0105, 0113).
        /// </summary>
        public const int SnapshotVersion = 14;

        public MatchConfig Config;
        public SinkSchedule Schedule;

        /// <summary>Her own Surfaces, the frame of her decks (D6): what presentation asks.</summary>
        public Surfaces Surfaces;

        /// <summary>Every face of her as a surface, frame by frame (SH32).</summary>
        public Faces Faces;

        /// <summary>Her pieces, the whole ship first (SH33).</summary>
        public Pieces Pieces;
        public MatchState State = null!;

        /// <summary>
        /// For tests: every crate stepped every tick, none passed over at rest, on every piece
        /// of her — handed to each piece's hazards as the tick stands on it (Hazards.NeverRest),
        /// where the Godot game keeps one switch for all of them.
        /// </summary>
        public bool NeverRest = false;

        private readonly BrawlRules _rules;

        /// <summary>
        /// The hazards and the movement of the piece the tick stands on now, and per piece
        /// each, made the first time a tick stands on it.
        /// </summary>
        private Hazards _hazards;
        private Movement _movement;
        private readonly Dictionary<int, Hazards> _hazardsOf = new Dictionary<int, Hazards>();
        private readonly Dictionary<int, Movement> _movements = new Dictionary<int, Movement>();
        private readonly int _windupTicks;
        private readonly int _activeTicks;
        private readonly int _recoveryTicks;
        private readonly int _staggerTicks;
        private readonly int _staggerGuardTicks;
        private readonly int _chargeThresholdTicks;
        private readonly int _chargeFullTicks;
        private readonly int _regenDelayTicks;
        private readonly int _hitstopTicks;
        private readonly int _hitstopChargedTicks;
        private readonly int _hitstopBracedTicks;
        private readonly int _creditWindowTicks;

        /// <summary>Per prop of the layout, its kind (#273); and what a Grab press does (GrabReach).</summary>
        private readonly List<PropKind?> _kinds = new List<PropKind?>();
        private readonly GrabReach _reach;

        /// <summary>
        /// Per seat, the prop it holds, or -1, and the rules as they stand for it with that in its
        /// hands and its bonuses (SeatRules): asked of the props and the seats as the tick starts and
        /// kept with them through it (PropState.Holder and PlayerState.Bonuses are the truth), the
        /// rules changed with either (Hold, Rerule).
        /// </summary>
        private int[] _hands = Array.Empty<int>();
        private readonly List<SeatRules> _rulesBySeat = new List<SeatRules>();

        /// <summary>
        /// The rules for a seat by what it has, made the first time a seat has it: keyed by the prop
        /// it holds (-1 for empty hands) and its bonuses' kinds, by their indices among the bonus
        /// rules' (Rerule).
        /// </summary>
        private readonly Dictionary<string, SeatRules> _madeRules = new Dictionary<string, SeatRules>();

        /// <summary>The seats of the piece the tick stands on that pressed Grab, in seat order.</summary>
        private readonly List<PlayerState> _grabbing = new List<PlayerState>();

        /// <summary>
        /// The bonuses the match plans to bring aboard (#307), drawn once from the config and the
        /// seed: none for a match without bonuses.
        /// </summary>
        private readonly BonusPlan _plan;

        /// <summary>Her footprint, x along her and z across (FootprintOf): what a bonus afloat drifts off.</summary>
        private readonly Rect2 _footprint;

        /// <summary>
        /// The bonuses knocked loose and dropped on this tick, landing as it ends (BonusesLoosed):
        /// empty between ticks.
        /// </summary>
        private readonly List<Loosened> _loosened = new List<Loosened>();
        private readonly List<KeyValuePair<int, List<int>>> _dropped = new List<KeyValuePair<int, List<int>>>();

        /// <summary>Whether the last honour (Honour) stood every crate on the whole ship, piece 0, alone.</summary>
        private bool _whole = false;

        public MatchSim(MatchConfig matchConfig)
        {
            Config = matchConfig;
            _rules = Config.Rules;
            Schedule = Config.Schedule();
            ShapeStock stock = Config.Shapes();
            Surfaces = new Surfaces(Config.Ship, Config.Grid(), ShapeStock.DeckOf(stock, Config.Ship, Config.Grid()));
            bool turns = Config.Sea().CapsizedMovement;
            Faces = new Faces(Config.Ship, Surfaces, _rules.BraceHoldsTo, turns, stock);
            Pieces = new Pieces(Config.Ship, Schedule, Faces, _rules.BraceHoldsTo, turns, Config.Sea(), stock);
            Currents? currents = Currents.OfPiece(Config, Schedule, 0);
            _hazards = new Hazards(Config, Surfaces, 0, Pieces, currents);
            Falls? falls = Falls.OfPiece(Config, Schedule, 0, currents);
            _movement = new Movement(_rules, Faces, _hazards, Config.Grid(), 0, currents, falls);
            _hazardsOf[0] = _hazards;
            _movements[0] = _movement;
            _windupTicks = Ticks.FromSeconds(_rules.ShoveWindup);
            _activeTicks = Ticks.FromSeconds(_rules.ShoveActive);
            _recoveryTicks = Ticks.FromSeconds(_rules.ShoveRecovery);
            _staggerTicks = Ticks.FromSeconds(_rules.Stagger);
            _staggerGuardTicks = Ticks.FromSeconds(_rules.StaggerGuard);
            _chargeThresholdTicks = Ticks.FromSeconds(_rules.ChargeThreshold);
            _chargeFullTicks = Ticks.FromSeconds(_rules.ChargeFull);
            _regenDelayTicks = Ticks.FromSeconds(_rules.StaminaRegenDelay);
            _hitstopTicks = Ticks.FromSeconds(_rules.Hitstop);
            _hitstopChargedTicks = Ticks.FromSeconds(_rules.HitstopCharged);
            _hitstopBracedTicks = Ticks.FromSeconds(_rules.HitstopBraced);
            _creditWindowTicks = Ticks.FromSeconds(_rules.CreditWindow);
            foreach (ShipProp prop in Config.Ship.Props)
            {
                _kinds.Add(prop.PropKind());
            }

            _reach = new GrabReach(Config.Ship, _rules, Config.BonusRules);
            _plan = BonusPlan.Drawn(Config.BonusRules, Config.MatchSeed, Config.Scenario.Clock, Schedule.EndTick())
                .Spilled(Config.BonusRules, Config.MatchSeed, Schedule);
            _footprint = FootprintOf(Config.Ship);
        }

        /// <summary>
        /// A new match: seats shuffled onto the layout's spawns by the match stream, each
        /// facing amidships.
        /// </summary>
        public static MatchSim Create(MatchConfig matchConfig)
        {
            MatchSim sim = new MatchSim(matchConfig);
            MatchState matchState = new MatchState();
            matchState.MatchSeed = matchConfig.MatchSeed;
            matchState.Rng = SeedStreams.Derive(matchConfig.MatchSeed, "match");
            matchState.Phase = matchConfig.CountdownTicks > 0
                ? MatchState.MatchPhase.Countdown
                : MatchState.MatchPhase.Live;
            List<Vec3> spawns = matchConfig.Ship.Spawns;
            int[] order = new int[spawns.Count];
            for (int index = 0; index < order.Length; index++)
            {
                order[index] = index;
            }

            for (int index = order.Length - 1; index > 0; index--)
            {
                int other = matchState.Rng.RandiRange(0, index);
                int swap = order[index];
                order[index] = order[other];
                order[other] = swap;
            }

            for (int seat = 0; seat < matchConfig.Seats; seat++)
            {
                PlayerState player = new PlayerState(seat);
                player.Pos = spawns[order[seat]];
                player.LastLook = InputFrame.QuantizeYaw(new Vec2(-player.Pos.X, -player.Pos.Z).Angle());
                player.Facing = InputFrame.YawAngle(player.LastLook);
                player.Surface = sim.Surfaces.Under(player.Pos, matchConfig.Rules.StepHeight);
                player.Stamina = matchConfig.Rules.StaminaMax;
                player.Cold = matchConfig.Rules.ColdMeter;
                player.Breath = matchConfig.Rules.BreathMeter;
                matchState.Seats.Add(player);
            }

            matchState.Props = PropState.FromLayout(matchConfig.Ship);
            matchState.RailingHp = new double[matchConfig.Ship.Railings.Count];
            for (int index = 0; index < matchState.RailingHp.Length; index++)
            {
                matchState.RailingHp[index] = matchConfig.Rules.RailingHp;
            }

            while (matchState.Up.Count < sim.Pieces.Count())
            {
                matchState.Up.Add(-1);
            }

            sim.State = matchState;
            return sim;
        }

        /// <summary>The match continued from a snapshot, which matchConfig started.</summary>
        public static MatchSim FromSnapshot(Dictionary<string, object> snapshot, MatchConfig matchConfig)
        {
            MatchSim sim = new MatchSim(matchConfig);
            sim.Restore(snapshot);
            return sim;
        }

        /// <summary>
        /// Resets this match to a snapshot, one of its own: what FromSnapshot continues
        /// from, without building the ship again — a client predicting does it every snapshot.
        /// A crate the snapshot has as this match has it is kept, not made again — and, while
        /// she is whole now and was at the last honour, stands where it stood: only the crates
        /// made anew are stood again. Every step stands them all first anyway (SinkingEvents).
        /// </summary>
        public void Restore(Dictionary<string, object> snapshot)
        {
            if ((int)snapshot["v"] != SnapshotVersion)
            {
                throw new InvalidOperationException(
                    "snapshot version " + ((int)snapshot["v"]).ToString(CultureInfo.InvariantCulture));
            }

            List<PropState> kept = new List<PropState>();
            if (State != null)
            {
                kept = State.Props;
            }

            List<PropState> made = new List<PropState>();
            State = MatchState.FromDict(snapshot, kept, made);
            ShipPose poseNow = Pose();
            if (kept.Count == 0 || !_whole || !IsWhole(poseNow))
            {
                Honour(poseNow);
                return;
            }

            Pieces.Honour(0, poseNow, State.BrokenRailings(), made, true);
        }

        public Dictionary<string, object> Snapshot()
        {
            return State.ToDict(SnapshotVersion);
        }

        /// <summary>The ship's pose now, as SinkSchedule answers it for this match.</summary>
        public ShipPose Pose()
        {
            return Schedule.PoseAt(State.Tick);
        }

        /// <summary>
        /// Whether nothing more is stepped: nobody left, her sinking over, or the winner out
        /// after its win (Rust ADR 0107).
        /// </summary>
        public bool IsOver()
        {
            return State.Phase == MatchState.MatchPhase.Ended;
        }

        /// <summary>
        /// Whether the match has its result (MatchState.Decided): won, though play may go on
        /// (Rust ADR 0107).
        /// </summary>
        public bool IsDecided()
        {
            return State.Decided();
        }

        /// <summary>
        /// One tick, in the fixed order of §4. frames is indexed by seat; a
        /// missing (null) frame repeats that seat's last one.
        /// </summary>
        public List<SimEvent> Step(IReadOnlyList<InputFrame?> frames)
        {
            List<SimEvent> events = new List<SimEvent>();
            State.Events = events;
            if (IsOver())
            {
                return events;
            }

            int tick = State.Tick;

            // Nobody goes out before Water: one list of the seats still in serves until then.
            List<PlayerState> live = LiveSeats();
            TakeFrames(frames, tick, live);
            CountHands();
            ShipPose poseNow = Schedule.PoseAt(tick);
            SinkingEvents(poseNow, tick, events);
            Rehome(poseNow, tick, events);
            bool playing = tick >= Config.CountdownTicks;
            List<PlayerState> exits = new List<PlayerState>();
            List<PlayerState> going = new List<PlayerState>();
            Dictionary<int, ShipPose> framedOf = new Dictionary<int, ShipPose>();
            foreach (int piece in poseNow.Standing)
            {
                StandOn(piece);
                List<PlayerState> here = On(live, piece);

                // From here to the piece's turn's end the points of every body on it are in the
                // frame of its faces that are floors (Movement.Face), and so is the pose every rule
                // reads.
                ShipPose framed = _movement.Face(State, poseNow.OfPiece(piece), tick, events);
                framedOf[piece] = framed;
                if (!playing)
                {
                    foreach (PlayerState player in State.Seats)
                    {
                        if (player.Piece == piece)
                        {
                            player.PrevButtons = player.LastButtons;
                        }
                    }
                }
                else
                {
                    Intent(here, framed);
                    Grabs(tick, events, framed);
                    BraceAndStamina(here);
                    _movement.Forces(here, framed, _rulesBySeat);
                    ScrambleStamina(here);
                    _movement.Hang(here, framed, tick, events);
                    double[] feetBefore = _movement.Move(State, here, framed, tick, events);
                    _movement.Ground(here, tick, events, feetBefore);
                    Thaw(here);
                    _hazards.Step(State, poseNow, tick, events);
                    Shoves(here, framed, tick, events);
                    exits.AddRange(Water(here, framed, tick, events, feetBefore));
                    int goneTick = Schedule.PieceGoneTick(piece);
                    going.AddRange(MatchVerdict.GoneWith(On(LiveSeats(), piece), framed, tick, goneTick));
                }

                _movement.Unface(State);
            }

            // The bonuses aboard as the tick leaves them are those the next tick's presses find, as
            // its snapshot shows them (D13): the sea takes its own and the plan brings what is due
            // once every press of this one is done.
            BonusesKept(poseNow, tick, events);
            BonusesCome(poseNow, tick, events);
            if (playing)
            {
                Carry(poseNow, live);
                List<PlayerState> left = new List<PlayerState>();
                foreach (PlayerState player in LiveSeats())
                {
                    if (!going.Contains(player))
                    {
                        left.Add(player);
                    }
                }

                // The spares of the seats the last swim may put out, as they stand before any goes out
                // — its bonuses go with a seat: one going down with her has none to count.
                double[] spares = Spares(left);
                int[] standing = poseNow.Standing;
                List<PlayerState> cold = MatchVerdict.ByTheCold(left, () => Sunk(standing, framedOf), spares);
                foreach (PlayerState player in going)
                {
                    Out(player, tick, events, PlayerState.Cause.WithHer);
                    exits.Add(player);
                }

                foreach (PlayerState player in cold)
                {
                    Out(player, tick, events);
                    exits.Add(player);
                }

                MatchVerdict.Place(State, exits, tick, events, Config.LastStanding, Schedule.EndTick(), spares);
            }

            BonusesLoosed(poseNow, tick, events);
            RideWithHolders();
            State.Tick += 1;
            if (State.Phase == MatchState.MatchPhase.Countdown && State.Tick >= Config.CountdownTicks)
            {
                State.Phase = MatchState.MatchPhase.Live;
            }

            return events;
        }

        /// <summary>
        /// The ship stands as the pose says from this tick on — a collapsed platform is no
        /// surface — with the railings the match has broken and its crates where they are,
        /// and the sinking's telegraphs and events for this tick go out.
        /// </summary>
        private void SinkingEvents(ShipPose poseNow, int tick, List<SimEvent> events)
        {
            Honour(poseNow);
            events.AddRange(Schedule.EventsAt(tick));
        }

        /// <summary>Every piece she stands in under a pose honours it (Pieces.Honour).</summary>
        private void Honour(ShipPose poseNow)
        {
            _whole = IsWhole(poseNow);
            foreach (int piece in poseNow.Standing)
            {
                Pieces.Honour(piece, poseNow, State.BrokenRailings(), State.Props);
            }
        }

        /// <summary>Whether she stands in one piece under a pose: the whole ship, piece 0.</summary>
        private static bool IsWhole(ShipPose pose)
        {
            return pose.Standing.Length == 1 && pose.Standing[0] == 0;
        }

        /// <summary>
        /// The tick's rules stand on a piece: its movement and hazards, made the first time.
        /// </summary>
        private void StandOn(int piece)
        {
            if (!_movements.ContainsKey(piece))
            {
                Surfaces deck = Pieces.Faces(piece).Surfaces((int)Faces.Up.Deck);
                Currents? currents = Currents.OfPiece(Config, Schedule, piece);
                _hazardsOf[piece] = new Hazards(Config, deck, piece, Pieces, currents);
                Falls? falls = Falls.OfPiece(Config, Schedule, piece, currents);
                _movements[piece] = new Movement(
                    _rules, Pieces.Faces(piece), _hazardsOf[piece], Config.Grid(), piece, currents, falls);
            }

            _movement = _movements[piece];
            _hazards = _hazardsOf[piece];
            _hazards.NeverRest = NeverRest;
        }

        /// <summary>The seats of seats on a piece.</summary>
        private static List<PlayerState> On(List<PlayerState> seats, int piece)
        {
            List<PlayerState> found = new List<PlayerState>();
            foreach (PlayerState player in seats)
            {
                if (player.Piece == piece)
                {
                    found.Add(player);
                }
            }

            return found;
        }

        /// <summary>
        /// Every seat on a piece that has broken by this tick goes to the piece of it under it
        /// (Pieces) — the aft one where it stands aft of the cut, torn ends and all — and each
        /// piece new by this tick stands in the frame of the piece it broke from. A body
        /// standing keeps its footing where the new piece has a floor under it, and falls where
        /// the deck is torn away; a climber lets go.
        /// </summary>
        private void Rehome(ShipPose poseNow, int tick, List<SimEvent> events)
        {
            int[] standing = poseNow.Standing;
            foreach (int piece in standing)
            {
                int from = piece;
                while (State.Up[from] == -1)
                {
                    from = Schedule.ParentOf(from);
                }

                State.Up[piece] = State.Up[from];
            }

            foreach (PlayerState player in State.Seats)
            {
                if (Array.IndexOf(standing, player.Piece) >= 0)
                {
                    continue;
                }

                while (Array.IndexOf(standing, player.Piece) < 0)
                {
                    int aft = ChildrenOf(player.Piece);
                    double x = player.Pos.X;
                    player.Piece = x < Schedule.SpanOf(aft).Y ? aft : aft + 1;
                }

                player.ClimbLeft = 0;
                player.Hang = 0;
                if (player.Body != PlayerState.PlayerBody.Grounded)
                {
                    continue;
                }

                int up = State.Up[player.Piece];
                Vec3 feet = Faces.ToFrame(up) * player.Pos;
                player.Surface = Pieces.Faces(player.Piece).Surfaces(up).Under(feet, _rules.StepHeight);
                if (player.Surface == Surfaces.None)
                {
                    player.Body = PlayerState.PlayerBody.Airborne;
                    player.Jumped = false;
                    player.FallFrom = feet.Y;
                    events.Add(SimEvent.Fell(tick, player.Seat));
                }
            }
        }

        /// <summary>
        /// The first of the two pieces a piece broke into, the aft one; the fore one is
        /// the next.
        /// </summary>
        private int ChildrenOf(int piece)
        {
            for (int other = 0; other < Pieces.Count(); other++)
            {
                if (Schedule.ParentOf(other) == piece)
                {
                    return other;
                }
            }

            return -1;
        }

        /// <summary>
        /// Every body of live in the air or the sea that has left its piece's stretch and
        /// is over another piece's, carried across into that piece through the world (Pieces.Carry).
        /// </summary>
        private void Carry(ShipPose poseNow, List<PlayerState> live)
        {
            int[] standing = poseNow.Standing;
            if (standing.Length == 1)
            {
                return;
            }

            foreach (PlayerState player in live)
            {
                bool loose = player.Body == PlayerState.PlayerBody.Airborne
                    || player.Body == PlayerState.PlayerBody.Swimming;
                if (!loose || player.IsClimbing() || player.IsHanging() || Pieces.PieceAt(standing, player.Pos.X) == player.Piece)
                {
                    continue;
                }

                Vec3 world = poseNow.OfPiece(player.Piece).Transform * player.Pos;
                foreach (int other in standing)
                {
                    Vec3 there = poseNow.OfPiece(other).Transform.AffineInverse() * world;
                    if (other != player.Piece && Pieces.PieceAt(standing, there.X) == other)
                    {
                        Pieces.Carry(player, player.Piece, other, poseNow);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Whether every surface still standing on every piece of standing is wade_depth
        /// under the sea, each read in the frame its tick stood in, framedOf its pose.
        /// </summary>
        private bool Sunk(int[] standing, Dictionary<int, ShipPose> framedOf)
        {
            foreach (int piece in standing)
            {
                if (!_movements[piece].Surfaces().Sunk(framedOf[piece], _rules.WadeDepth))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The Surfaces of the frame the tick stands in (Movement.Face).</summary>
        private Surfaces Here()
        {
            return _movement.Surfaces();
        }

        private List<PlayerState> LiveSeats()
        {
            List<PlayerState> live = new List<PlayerState>();
            foreach (PlayerState player in State.Seats)
            {
                if (!player.IsOut())
                {
                    live.Add(player);
                }
            }

            return live;
        }

        private static void TakeFrames(IReadOnlyList<InputFrame?> frames, int tick, List<PlayerState> live)
        {
            foreach (PlayerState player in live)
            {
                InputFrame? frame = player.Seat < frames.Count ? frames[player.Seat] : null;
                if (frame == null)
                {
                    continue;
                }

                InputFrame valid = frame.Value.Validated(player.Seat, tick);
                player.LastMove = valid.Move;
                player.LastLook = valid.LookYaw;
                player.LastButtons = valid.Buttons;

                // A seat's facing is its look, by any amount, every tick (D14).
                player.Facing = InputFrame.YawAngle(valid.LookYaw);
            }
        }

        /// <summary>
        /// Button edges and shove phases. A seat frozen in a hit-stop advances nothing,
        /// its button edges included: the first tick after the stop reads its buttons
        /// against those it held before it, so a press made in the stop and still held
        /// counts then, and one let go inside the stop never happened.
        /// </summary>
        private void Intent(List<PlayerState> live, ShipPose poseNow)
        {
            foreach (PlayerState player in live)
            {
                if (player.IsFrozen())
                {
                    continue;
                }

                // A stagger — a hit's, or a hard landing's — takes the shove being readied,
                // and its buttons are not read (D3). A charge is paid on release, so nothing
                // was spent and nothing comes back.
                bool readying = player.Action == PlayerState.PlayerAction.Windup
                    || player.Action == PlayerState.PlayerAction.Charge;
                if (readying && player.IsStaggered())
                {
                    Enter(player, PlayerState.PlayerAction.Idle);
                }

                if (player.Action != PlayerState.PlayerAction.Idle)
                {
                    player.ActionTicks += 1;
                    AdvanceAction(player, live);
                }

                int pressed = player.LastButtons & ~player.PrevButtons;
                player.PrevButtons = player.LastButtons;
                if (player.IsStaggered())
                {
                    continue;
                }

                if ((pressed & InputFrame.Grab) != 0)
                {
                    _grabbing.Add(player);
                }

                // A swimmer with Undertow shoves from the water (the Rust game's ADR 0109).
                bool swimsUp = player.Body == PlayerState.PlayerBody.Swimming
                    && !player.IsClimbing()
                    && SeatRulesOf(player).Undertow > 0.0;
                if ((pressed & InputFrame.Shove) != 0
                    && player.Action == PlayerState.PlayerAction.Idle
                    && (player.Body == PlayerState.PlayerBody.Grounded || swimsUp)
                    && !player.IsHanging())
                {
                    player.Action = PlayerState.PlayerAction.Windup;
                    player.ActionTicks = 0;
                    player.ShoveSpent = false;
                }

                if ((pressed & InputFrame.Jump) != 0)
                {
                    if (player.IsHanging())
                    {
                        // Hanging, a jump is a pull up onto the deck over the hold (ADR 0106).
                        _movement.PullUp(player, poseNow);
                    }
                    else
                    {
                        Jump(player, poseNow);
                    }
                }
            }
        }

        /// <summary>
        /// A jump is a press, never a hold, from the ground gravity holds it to: idle, its brace
        /// let go, standing — a crawler never jumps — and with jump_cost of stamina to spend. It
        /// goes up along the world's up (D8) until its feet are its jump height (SeatRules) above
        /// where it left along the frame's — whatever the face's tilt, never over a railing — and
        /// gravity, the world's turned by the pose, brings it down where it rose, on its way
        /// across the face as it was walking.
        /// </summary>
        private void Jump(PlayerState player, ShipPose poseNow)
        {
            if (player.Action != PlayerState.PlayerAction.Idle
                || (player.LastButtons & InputFrame.Brace) != 0
                || player.Exhausted
                || player.Stamina < _rules.JumpCost
                || !_movement.CanLeap(player, poseNow))
            {
                return;
            }

            Spend(player, _rules.JumpCost);
            _movement.Leap(player, poseNow, SeatRulesOf(player).JumpHeight);
        }

        /// <summary>
        /// Who holds what, from the props: each seat's prop, or -1, and its rules with it and its
        /// bonuses.
        /// </summary>
        private void CountHands()
        {
            if (_hands.Length != State.Seats.Count)
            {
                _hands = new int[State.Seats.Count];
            }

            for (int seat = 0; seat < _hands.Length; seat++)
            {
                _hands[seat] = -1;
            }

            foreach (PropState prop in State.Props)
            {
                if (prop.Holder != -1)
                {
                    _hands[prop.Holder] = prop.Prop;
                }
            }

            while (_rulesBySeat.Count < State.Seats.Count)
            {
                _rulesBySeat.Add(null!);
            }

            if (_rulesBySeat.Count > State.Seats.Count)
            {
                _rulesBySeat.RemoveRange(State.Seats.Count, _rulesBySeat.Count - State.Seats.Count);
            }

            foreach (PlayerState player in State.Seats)
            {
                Rerule(player);
            }
        }

        /// <summary>
        /// A seat's hands hold a prop from now — -1 for none — and its rules are as
        /// they stand for a seat holding that (Rerule).
        /// </summary>
        private void Hold(int seat, int prop)
        {
            _hands[seat] = prop;
            Rerule(State.Seats[seat]);
        }

        /// <summary>
        /// A player's rules as they stand now for a seat with what its hands hold and its
        /// bonuses (SeatRules): whenever either changes.
        /// </summary>
        private void Rerule(PlayerState player)
        {
            string has = _hands[player.Seat].ToString(CultureInfo.InvariantCulture) + " "
                + string.Join(",", player.Bonuses);
            if (!_madeRules.TryGetValue(has, out SeatRules? made))
            {
                List<BonusKind> bonuses = BonusRules.KindsOf(Config.BonusRules, player.Bonuses);
                made = SeatRules.Of(_rules, HeldKind(player), bonuses);
                _madeRules[has] = made;
            }

            _rulesBySeat[player.Seat] = made;
        }

        /// <summary>The kind of prop a player holds, or null for empty hands.</summary>
        private PropKind? HeldKind(PlayerState player)
        {
            int held = _hands[player.Seat];
            return held != -1 ? _kinds[held] : null;
        }

        /// <summary>
        /// The rules as they stand for a player now (SeatRules), by what its hands hold and
        /// its bonuses: the tick reads every rule that may differ from seat to seat here, never off
        /// the brawl rules.
        /// </summary>
        private SeatRules SeatRulesOf(PlayerState player)
        {
            return _rulesBySeat[player.Seat];
        }

        /// <summary>Every held prop where its holder's feet are now, as the snapshot draws it.</summary>
        private void RideWithHolders()
        {
            foreach (PropState prop in State.Props)
            {
                if (prop.Holder != -1)
                {
                    prop.Pos = State.Seats[prop.Holder].Pos;
                }
            }
        }

        /// <summary>
        /// The tick's Grab presses (#273), as Intent read them: a seat hanging by a hold lets go
        /// of it, and one sliding or falling catches a hold in reach (Movement.Catch, the Rust
        /// game's ADR 0106); any other press does what GrabReach says a press does: taking the
        /// bonus in reach, whatever the hands hold (#307); else letting go of the prop in the
        /// hands; else taking the prop in reach. Of two seats taking one bonus or one prop, the
        /// nearer takes it — of two as near, the lower — and the other takes nothing.
        /// </summary>
        private void Grabs(int tick, List<SimEvent> events, ShipPose poseNow)
        {
            Dictionary<int, PlayerState> claims = new Dictionary<int, PlayerState>();
            Dictionary<int, PlayerState> bonusClaims = new Dictionary<int, PlayerState>();
            foreach (PlayerState player in _grabbing)
            {
                if (player.IsHanging())
                {
                    Movement.LetGo(player);
                    continue;
                }

                if (_movement.Catch(player, poseNow, SeatRulesOf(player)))
                {
                    continue;
                }

                GrabReach.Pressed press = _reach.Press(
                    player,
                    State.Up[player.Piece],
                    _movement.HeightOf(player),
                    tick,
                    _hands[player.Seat],
                    State.Bonuses,
                    State.Props,
                    Here());
                if (press.Aboard != -1)
                {
                    Claim(bonusClaims, press.Aboard, player, State.Bonuses[press.Aboard].Point(Config.Ship));
                }
                else if (press.LetGo != -1)
                {
                    events.Add(SimEvent.PropLetGo(tick, player.Seat, press.LetGo));
                    LetGo(player, tick, events);
                }
                else if (press.Prop != -1)
                {
                    Claim(claims, press.Prop, player, State.Props[press.Prop].Pos);
                }
            }

            _grabbing.Clear();
            TakeBonuses(bonusClaims, tick, events);
            List<int> claimed = new List<int>(claims.Keys);
            claimed.Sort();
            foreach (int prop in claimed)
            {
                PropState taken = State.Props[prop];
                int seat = claims[prop].Seat;
                taken.Body = PropState.PropBody.Held;
                taken.Holder = seat;
                taken.Vel = Vec3.Zero;
                taken.Surface = Surfaces.None;
                Hold(seat, prop);
                events.Add(SimEvent.PropGrabbed(tick, seat, prop));
            }
        }

        /// <summary>
        /// A player claiming a thing — a bonus aboard, or a prop — lying at a point, in claims,
        /// each one's claimant so far: the claim is its with none made yet, or standing nearer
        /// than the seat that made it — so of two as near, the lower seat, which claims first,
        /// keeps it.
        /// </summary>
        private static void Claim(Dictionary<int, PlayerState> claims, int claimed, PlayerState player, Vec3 at)
        {
            if (!claims.ContainsKey(claimed) || Nearer(player, claims[claimed], at))
            {
                claims[claimed] = player;
            }
        }

        /// <summary>
        /// Each bonus aboard claims names a taker of — by its place among those aboard —
        /// used up at once: gone from aboard, and one more of its kind among its taker's bonuses,
        /// beside those it had, its rules giving what that kind gives once more from now.
        /// </summary>
        private void TakeBonuses(Dictionary<int, PlayerState> claims, int tick, List<SimEvent> events)
        {
            List<int> taken = new List<int>(claims.Keys);
            taken.Sort();
            foreach (int index in taken)
            {
                BonusState bonus = State.Bonuses[index];
                claims[index].AddBonus(bonus.Kind);
                Rerule(claims[index]);
                events.Add(SimEvent.BonusTaken(tick, claims[index].Seat, bonus.Kind, bonus.Spot));
            }

            taken.Reverse();
            foreach (int index in taken)
            {
                State.Bonuses.RemoveAt(index);
            }
        }

        /// <summary>
        /// A player lets go of the prop it holds: at its feet, falling from there — lost
        /// at once where its piece stands on any face but her decks, where nothing stays stowed
        /// (Hazards).
        /// </summary>
        private void LetGo(PlayerState player, int tick, List<SimEvent> events)
        {
            PropState held = State.Props[_hands[player.Seat]];
            Hold(player.Seat, -1);
            held.Holder = -1;
            held.Vel = Vec3.Zero;
            held.Surface = Surfaces.None;
            if (State.Up[player.Piece] != (int)Faces.Up.Deck)
            {
                LoseProp(held, tick, events);
                return;
            }

            held.Body = PropState.PropBody.Airborne;
            held.Pos = player.Pos;
        }

        /// <summary>A prop gone into the sea, for the rest of the match.</summary>
        private static void LoseProp(PropState prop, int tick, List<SimEvent> events)
        {
            prop.Body = PropState.PropBody.Lost;
            prop.Holder = -1;
            prop.Surface = Surfaces.None;
            prop.Vel = Vec3.Zero;
            events.Add(SimEvent.PropLost(tick, prop.Prop));
        }

        /// <summary>Whether a player stands nearer a point (x/z) than another does.</summary>
        private static bool Nearer(PlayerState player, PlayerState other, Vec3 point)
        {
            Vec2 at = new Vec2(point.X, point.Z);
            double mine = (new Vec2(player.Pos.X, player.Pos.Z) - at).LengthSquared();
            return mine < (new Vec2(other.Pos.X, other.Pos.Z) - at).LengthSquared();
        }

        /// <summary>
        /// Tap or hold is read here, from ticks held (D3): a shove released after its
        /// windup fires as a quick shove; one still held at charge_threshold becomes a
        /// charge, which fires, paid for, when it is let go.
        /// </summary>
        private void AdvanceAction(PlayerState player, List<PlayerState> live)
        {
            bool held = (player.LastButtons & InputFrame.Shove) != 0;
            switch (player.Action)
            {
                case PlayerState.PlayerAction.Windup:
                    if (held && player.ActionTicks >= _chargeThresholdTicks)
                    {
                        if (player.Exhausted || player.Stamina < _rules.ChargeCost || !SeatRulesOf(player).MayCharge)
                        {
                            Fire(player, live);
                        }
                        else
                        {
                            player.Charge = player.ActionTicks;
                            Enter(player, PlayerState.PlayerAction.Charge);
                        }
                    }
                    else if (!held && player.ActionTicks >= _windupTicks)
                    {
                        Fire(player, live);
                    }

                    break;
                case PlayerState.PlayerAction.Charge:
                    player.Charge = SimMath.Min(player.Charge + 1, _chargeFullTicks);
                    if (!held)
                    {
                        Spend(player, _rules.ChargeCost);
                        Fire(player, live);
                    }

                    break;
                case PlayerState.PlayerAction.Active:
                    if (player.ActionTicks >= _activeTicks)
                    {
                        Enter(player, PlayerState.PlayerAction.Recovery);
                    }

                    break;
                case PlayerState.PlayerAction.Recovery:
                    if (player.ActionTicks >= _recoveryTicks)
                    {
                        Enter(player, PlayerState.PlayerAction.Idle);
                    }

                    break;
            }
        }

        /// <summary>A charge lasts until its shove's active window is over, or it is cut short.</summary>
        private static void Enter(PlayerState player, PlayerState.PlayerAction action)
        {
            player.Action = action;
            player.ActionTicks = 0;
            if (action == PlayerState.PlayerAction.Idle || action == PlayerState.PlayerAction.Recovery)
            {
                player.Charge = 0;
            }
        }

        /// <summary>
        /// Every shove's active window starts here, quick or charged: it goes where its
        /// shover looks now, bent toward the nearest target the autoaim cone holds among
        /// live — the shove, never the view (D14) — and up out of the water as far as a
        /// swimmer's Undertow reaches.
        /// </summary>
        private void Fire(PlayerState player, List<PlayerState> live)
        {
            Enter(player, PlayerState.PlayerAction.Active);
            player.ShoveFacing = ShoveResolver.Autoaim(
                Candidate(player),
                player.Facing,
                Candidates(live, new List<Vec2> { new Vec2(player.Pos.X, player.Pos.Z) }),
                _rules.ShoveReach,
                _rules.AutoaimConeDeg,
                Here(),
                _rules.StepHeight,
                ReachUp(player));
        }

        /// <summary>
        /// How much higher than a body's height over its feet a seat's shove reaches: a
        /// swimmer's Undertow (the Rust game's ADR 0109), else none.
        /// </summary>
        private double ReachUp(PlayerState player)
        {
            return player.Body == PlayerState.PlayerBody.Swimming ? SeatRulesOf(player).Undertow : 0.0;
        }

        /// <summary>
        /// The knockback a seat's shove lands with now — by its charge, its Heavy hands and, from
        /// a braced stance (Brace held, a scramble, a deck sloped past its grip), its Brace kick
        /// (the Rust game's ADR 0109) — and whether it is a kick.
        /// </summary>
        private double ShoveSpeed(PlayerState shover, ShipPose poseNow, out bool kick)
        {
            SeatRules mine = SeatRulesOf(shover);
            bool braced = (shover.LastButtons & InputFrame.Brace) != 0
                || shover.Scrambling
                || poseNow.SlopeDeg() > mine.GripAngleDeg;
            kick = mine.Kick > 1.0 && shover.Body == PlayerState.PlayerBody.Grounded && braced;
            double speed = Knockback(shover) * mine.ShoveMult;
            return kick ? speed * mine.Kick : speed;
        }

        /// <summary>
        /// Who is braced this tick, and stamina: a brace holds while its button is, on the
        /// ground, idle, unstaggered and not exhausted, and spends as it holds; after
        /// stamina_regen_delay without spending, stamina comes back. A hit-stop holds a
        /// seat's brace and stamina as they are. A hold is kept by the arms (the Rust game's ADR
        /// 0106): a seat hanging by one braces not, spends hang_drain a second, and run dry lets go.
        /// </summary>
        private void BraceAndStamina(List<PlayerState> live)
        {
            foreach (PlayerState player in live)
            {
                if (player.IsFrozen())
                {
                    continue;
                }

                if (player.IsHanging())
                {
                    player.Bracing = false;
                    Spend(player, _rules.HangDrain * Ticks.SecondsPerTick);
                    if (player.Exhausted)
                    {
                        Movement.LetGo(player);
                    }

                    continue;
                }

                player.Bracing = (player.LastButtons & InputFrame.Brace) != 0
                    && SeatRulesOf(player).MayBrace
                    && player.Action == PlayerState.PlayerAction.Idle
                    && player.Body == PlayerState.PlayerBody.Grounded
                    && !player.IsStaggered()
                    && !player.Exhausted;
                if (player.Bracing)
                {
                    Spend(player, _rules.BraceDrain * Ticks.SecondsPerTick);
                    player.Bracing = !player.Exhausted;
                }
                else if (player.StaminaWait > 0)
                {
                    player.StaminaWait -= 1;
                }
                else
                {
                    player.Stamina = SimMath.Min(
                        player.Stamina + (_rules.StaminaRegen * Ticks.SecondsPerTick), _rules.StaminaMax);
                    if (player.Stamina == _rules.StaminaMax)
                    {
                        player.Exhausted = false;
                    }
                }
            }
        }

        /// <summary>
        /// Every seat that scrambled up a face this tick (Movement.Forces, the Rust game's ADR
        /// 0106) spends scramble_drain a second of it.
        /// </summary>
        private void ScrambleStamina(List<PlayerState> live)
        {
            double drain = _rules.ScrambleDrain * Ticks.SecondsPerTick;
            foreach (PlayerState player in live)
            {
                if (player.Scrambling)
                {
                    Spend(player, drain);
                }
            }
        }

        /// <summary>
        /// Takes an amount of stamina, never below zero — run dry, the seat is
        /// exhausted — and restarts the wait before it comes back.
        /// </summary>
        private void Spend(PlayerState player, double amount)
        {
            player.Stamina = SimMath.Max(player.Stamina - amount, 0.0);
            player.StaminaWait = _regenDelayTicks;
            if (player.Stamina == 0.0)
            {
                player.Exhausted = true;
            }
        }

        /// <summary>
        /// Counts every hit-stop down. One that runs out hands its body the velocity it
        /// held, to move with from the next tick.
        /// </summary>
        private static void Thaw(List<PlayerState> live)
        {
            foreach (PlayerState player in live)
            {
                if (!player.IsFrozen())
                {
                    continue;
                }

                player.Hitstop -= 1;
                if (!player.IsFrozen())
                {
                    player.Vel = player.HeldVel;
                    player.HeldVel = Vec3.Zero;
                }
            }
        }

        /// <summary>
        /// Every active shove against the bodies and the crates as they stand now; all of this
        /// tick's hits apply together, so simultaneous shoves both land. A landed shove freezes its
        /// shover and its target for a hit-stop, and the knockback — the share of it its target's
        /// rules take (SeatRules.KnockbackShare), before a brace takes its own off — and the recoil
        /// wait for it to end; a crate takes its share of the knockback at once (Hazards.Shove), and
        /// its shover rocks and stops as for a body; one Guarded is pushed but not staggered. A
        /// charged shove landing on a body holding a prop its kind lets a charge knock loose knocks
        /// it out of its hands at its feet (#273); a shove landing unbraced, or through a brace it
        /// broke, knocks the rules' knocked_loose of the bonuses its target holds out of its
        /// hands, less one for each it keeps (KnockLoose; the Rust game's ADRs 0105, 0116, 0139).
        /// The powers (the Rust game's ADR 0109): a shove lands at its ShoveSpeed — a Brace kick,
        /// Heavy hands — staggers ShoveStagger longer and knocks KnocksLoose more loose; a
        /// swimmer's Undertow reaches up out of the water, pulling a seat out of it toward the sea.
        /// </summary>
        private void Shoves(List<PlayerState> live, ShipPose poseNow, int tick, List<SimEvent> events)
        {
            List<ShoveResolver.Attempt> attempts = new List<ShoveResolver.Attempt>();
            List<Vec2> origins = new List<Vec2>();
            foreach (PlayerState player in live)
            {
                if (player.Action == PlayerState.PlayerAction.Active && !player.ShoveSpent && !player.IsStaggered())
                {
                    attempts.Add(
                        new ShoveResolver.Attempt(
                            player.Seat,
                            player.Pos,
                            _rules.BodyRadius,
                            Vec2.FromAngle(player.ShoveFacing),
                            ReachUp(player)));
                    origins.Add(new Vec2(player.Pos.X, player.Pos.Z));
                }
            }

            if (attempts.Count == 0)
            {
                return;
            }

            List<ShoveResolver.Hit> hits = ShoveResolver.Resolve(
                attempts, Candidates(live, origins), _rules.ShoveReach, _rules.ShoveConeDeg, Here(), _rules.StepHeight);
            int count = State.Seats.Count;
            Vec2[] knock = new Vec2[count];
            Vec2[] rock = new Vec2[count];
            int[] hitBy = new int[count];
            int[] chargedBy = new int[count];

            // Per seat, the shover of the first hit on it no brace took: what may knock its bonuses
            // loose (Rust ADR 0116).
            int[] openTo = new int[count];
            for (int seat = 0; seat < count; seat++)
            {
                hitBy[seat] = -1;
                chargedBy[seat] = -1;
                openTo[seat] = -1;
            }

            byte[] landed = new byte[count];
            // Per seat, 1 more than the ticks past stagger a shove landing on it staggers it (0, none).
            int[] staggers = new int[count];
            int[] stops = new int[count];
            foreach (ShoveResolver.Hit hit in hits)
            {
                PlayerState target = State.Seats[hit.Target];
                PlayerState shover = State.Seats[hit.Shover];
                double speed = ShoveSpeed(shover, poseNow, out bool kick);
                int stop = HitstopOf(shover);
                if (target.IsStaggered())
                {
                    speed *= _rules.RestaggerMult;
                }

                speed *= SeatRulesOf(target).KnockbackShare;
                if (BracedAgainst(target, shover, hit.Direction))
                {
                    speed *= 1.0 - _rules.BraceReduction;
                    stop = _hitstopBracedTicks;
                }
                else
                {
                    // Unbraced, it may knock bonuses loose; a brace keeps them (Rust ADR 0116).
                    if (openTo[hit.Target] == -1)
                    {
                        openTo[hit.Target] = hit.Shover;
                    }

                    if (!Guarded(target, tick))
                    {
                        int longer = Ticks.FromSeconds(SeatRulesOf(shover).ShoveStagger);
                        staggers[hit.Target] = SimMath.Max(staggers[hit.Target], 1 + longer);
                    }
                }

                // From the water, a shove at a seat out of it pulls that seat toward the sea.
                bool pulls = shover.Body == PlayerState.PlayerBody.Swimming
                    && target.Body != PlayerState.PlayerBody.Swimming;
                Vec2 way = pulls ? -hit.Direction : hit.Direction;
                knock[hit.Target] += way * speed;
                if (kick)
                {
                    events.Add(SimEvent.Kicked(tick, hit.Shover, hit.Target));
                }

                if (pulls)
                {
                    events.Add(SimEvent.PulledIn(tick, hit.Target, hit.Shover));
                }

                // Every hit of one shove shares its direction: one shove landing on two
                // bodies rocks its shover back once.
                rock[hit.Shover] = -hit.Direction * _rules.Recoil;
                shover.Shoves += 1 - landed[hit.Shover];
                landed[hit.Shover] = 1;
                stops[hit.Target] = SimMath.Max(stops[hit.Target], stop);
                stops[hit.Shover] = SimMath.Max(stops[hit.Shover], stop);
                events.Add(SimEvent.ShoveLanded(tick, hit.Shover, hit.Target));
                if (hitBy[hit.Target] == -1)
                {
                    hitBy[hit.Target] = hit.Shover;
                }

                if (shover.IsCharged() && chargedBy[hit.Target] == -1)
                {
                    chargedBy[hit.Target] = hit.Shover;
                }
            }

            List<ShoveResolver.Hit> crateHits = ShoveResolver.Resolve(
                attempts,
                _hazards.Candidates(State, count, origins, _rules.ShoveReach),
                _rules.ShoveReach,
                _rules.ShoveConeDeg,
                Here(),
                _rules.StepHeight);
            foreach (ShoveResolver.Hit hit in crateHits)
            {
                PlayerState shover = State.Seats[hit.Shover];
                _hazards.Shove(State, hit, count, ShoveSpeed(shover, poseNow, out _), tick);
                rock[hit.Shover] = -hit.Direction * _rules.Recoil;
                landed[hit.Shover] = 1;
                stops[hit.Shover] = SimMath.Max(stops[hit.Shover], HitstopOf(shover));
            }

            foreach (PlayerState player in live)
            {
                int seat = player.Seat;
                if (hitBy[seat] == -1 && landed[seat] == 0)
                {
                    continue;
                }

                if (landed[seat] == 1)
                {
                    player.ShoveSpent = true;
                }

                Vec3 moving = player.IsFrozen() ? player.HeldVel : player.Vel;
                Vec2 planar = new Vec2(moving.X, moving.Z);
                if (hitBy[seat] != -1)
                {
                    planar = knock[seat] + rock[seat];
                    player.LastHitBy = hitBy[seat];
                    player.LastHitCrate = -1;
                    player.LastHitAt = tick;
                    PropKind? kind = HeldKind(player);
                    if (chargedBy[seat] != -1 && kind != null && kind.LooseOnCharge)
                    {
                        events.Add(SimEvent.KnockedLoose(tick, seat, _hands[seat], chargedBy[seat]));
                        LetGo(player, tick, events);
                    }

                    if (openTo[seat] != -1)
                    {
                        int more = SeatRulesOf(State.Seats[openTo[seat]]).KnocksLoose;
                        KnockLoose(player, openTo[seat], more, knock[seat], tick, events);
                    }

                    if (player.IsHanging())
                    {
                        // Knocked off what it hangs by, pulling up or not (ADR 0106).
                        Movement.LetGo(player);
                    }
                    else if (player.IsClimbing())
                    {
                        KnockBackIn(player, tick, events);
                    }

                    if (staggers[seat] > 0)
                    {
                        player.StaggerTicks = _staggerTicks + staggers[seat] - 1;
                        player.StaggeredAt = tick;
                        player.Bracing = false;
                        Enter(player, PlayerState.PlayerAction.Idle);
                    }
                }
                else
                {
                    planar += rock[seat];
                }

                player.Freeze(new Vec3(planar.X, moving.Y, planar.Y), stops[seat]);
            }
        }

        /// <summary>Whether a target, its stagger run out, was staggered within stagger_guard (#776).</summary>
        private bool Guarded(PlayerState target, int tick)
        {
            if (target.IsStaggered() || target.StaggeredAt < 0)
            {
                return false;
            }

            return tick - target.StaggeredAt < _staggerGuardTicks;
        }

        /// <summary>
        /// A quick shove's knockback, or a charged one's: from knockback at the threshold
        /// to charged_knockback at a full charge.
        /// </summary>
        private double Knockback(PlayerState shover)
        {
            if (!shover.IsCharged())
            {
                return _rules.Knockback;
            }

            return SimMath.Lerp(_rules.Knockback, _rules.ChargedKnockback, ChargeWeight(shover));
        }

        /// <summary>
        /// A quick shove's hit-stop, or a charged one's: longer the fuller the charge, as
        /// its knockback is.
        /// </summary>
        private int HitstopOf(PlayerState shover)
        {
            if (!shover.IsCharged())
            {
                return _hitstopTicks;
            }

            return SimMath.RoundToInt(SimMath.Lerp(_hitstopTicks, _hitstopChargedTicks, ChargeWeight(shover)));
        }

        /// <summary>How full a shover's charge is: 0 at the threshold, 1 at a full charge.</summary>
        private double ChargeWeight(PlayerState shover)
        {
            return (double)(shover.Charge - _chargeThresholdTicks) / (_chargeFullTicks - _chargeThresholdTicks);
        }

        /// <summary>
        /// Whether a target's brace takes the edge off a shover's shove, sent
        /// along a direction: it must come into the front arc, and not be a full
        /// charge. A charge let go early is a stronger quick shove that a brace still
        /// reads, so breaking one takes the whole charge_full: the glow a brace sees
        /// coming, and a quick shove can cancel (§6, readable and punishable).
        /// </summary>
        private bool BracedAgainst(PlayerState target, PlayerState shover, Vec2 direction)
        {
            if (shover.Charge >= _chargeFullTicks)
            {
                return false;
            }

            return target.BracedAgainst(direction, _rules.BraceArcDeg);
        }

        /// <summary>
        /// The water is a countdown (SH5). A body whose feet go wade_depth into the sea, or that
        /// falls into it, or that the current sweeps off its feet (Movement.Swept), swims. A swimmer
        /// comes to rest (Movement.ComeToRest), is in the sea no more once out of the water over a
        /// dry floor (Movement.LeavesWater), stands up where the bottom rises within stand_depth of
        /// the sea and no current there would sweep it off its feet again, and climbs out where it
        /// can (Movement.StartClimb) — onto a dry face in a pocket as onto a deck edge; while it
        /// swims and does not climb, its cold meter drains — at pocket_cold_rate of the open water's
        /// with its head in trapped air (Q22), at the sea_cold_rate of a prop it holds that keeps it
        /// afloat (#273), the lower of the two where both do — and its breath runs with its head
        /// under (SwimMeters, #861). It is out when either is empty, by the cold or drowned, but for a
        /// seat with a bonus that gives a spare meter (Double life, #307): that fills both again,
        /// once, and the bonus is spent — one of them, of two. Out of the sea the cold meter
        /// refills at cold_regen. A seat frozen in a hit-stop holds its meters, and neither falls
        /// in, stands, climbs nor settles until the stop ends. Returns who went out.
        /// </summary>
        private List<PlayerState> Water(
            List<PlayerState> live, ShipPose poseNow, int tick, List<SimEvent> events, double[] feetBefore)
        {
            double dt = Ticks.SecondsPerTick;
            List<PlayerState> exits = new List<PlayerState>();
            foreach (PlayerState player in live)
            {
                if (player.Body == PlayerState.PlayerBody.Swimming)
                {
                    player.WetTicks += 1;
                }

                if (player.IsFrozen())
                {
                    continue;
                }

                SwimMeters.Breathe(player, _movement.HeightOf(player), Here(), _rules, poseNow);
                if (player.Body != PlayerState.PlayerBody.Swimming)
                {
                    if (!_movement.InTheSea(player, poseNow) && !Swept(player, poseNow))
                    {
                        player.Cold = SimMath.Min(player.Cold + (_rules.ColdRegen * dt), _rules.ColdMeter);
                        continue;
                    }

                    FallIn(player, tick, events);
                }

                if (player.IsClimbing())
                {
                    _movement.Climb(player, tick, events);
                    continue;
                }

                _movement.ComeToRest(player, feetBefore[player.Seat], poseNow);
                if (_movement.LeavesWater(player, feetBefore[player.Seat], poseNow, tick, events))
                {
                    continue;
                }

                int ground = Here().Under(player.Pos, _rules.StepHeight);
                double depth = 0.0;
                if (ground != Surfaces.None)
                {
                    depth = _movement.SeaOver(ground, player.Pos, poseNow);
                }

                if (ground != Surfaces.None
                    && Here().Wet(player.Pos, poseNow)
                    && depth < _rules.StandDepth
                    && !_movement.Swept(player, depth))
                {
                    _movement.Stand(player, ground, tick, events);
                    continue;
                }

                _movement.StartClimb(player, poseNow, SeatRulesOf(player));
                if (player.IsClimbing())
                {
                    continue;
                }

                SwimMeters.Chill(player, _movement.HeightOf(player), SeatRulesOf(player), _rules, poseNow);
                if (player.Cold > 0.0 && player.Breath > 0.0)
                {
                    continue;
                }

                List<int> spare = SparesOf(player);
                if (spare.Count != 0)
                {
                    SwimMeters.Refill(player, _rules);
                    events.Add(SimEvent.DoubleLifeSpent(tick, player.Seat, spare[0]));
                    player.SpendBonus(spare[0]);
                    Rerule(player);
                }
                else
                {
                    Out(player, tick, events, SwimMeters.Cause(player));
                    exits.Add(player);
                }
            }

            return exits;
        }

        /// <summary>
        /// A player's bonuses that give it a spare cold meter, unspent (BonusKind), by their
        /// kinds' indices in its order: one for each.
        /// </summary>
        private List<int> SparesOf(PlayerState player)
        {
            List<int> found = new List<int>();
            if (Config.BonusRules != null)
            {
                foreach (int kind in player.Bonuses)
                {
                    if (Config.BonusRules.Kinds[kind].SpareMeter)
                    {
                        found.Add(kind);
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// Per seat, the seconds of cold the unspent spare meters its bonuses give it add — a full
        /// meter each (MatchVerdict.ColdLeft) — counted for seats alone, none for any other;
        /// and none at all in a match without bonuses.
        /// </summary>
        private double[] Spares(List<PlayerState> seats)
        {
            if (Config.BonusRules == null)
            {
                return Array.Empty<double>();
            }

            double[] spares = new double[State.Seats.Count];
            foreach (PlayerState player in seats)
            {
                spares[player.Seat] = _rules.ColdMeter * SparesOf(player).Count;
            }

            return spares;
        }

        /// <summary>
        /// Whether a player, a wader, is swept off its feet by the current (Movement.Swept):
        /// on its feet in water over the floor under it.
        /// </summary>
        private bool Swept(PlayerState player, ShipPose poseNow)
        {
            if (player.Body != PlayerState.PlayerBody.Grounded || !Here().Wet(player.Pos, poseNow))
            {
                return false;
            }

            return _movement.Swept(player, _movement.SeaOver(player.Surface, player.Pos, poseNow));
        }

        /// <summary>
        /// Into the sea: whatever a player was readying is dropped, and a shove or a
        /// crate that hit it credit_window or longer ago no longer counts as what put it
        /// there.
        /// </summary>
        private void FallIn(PlayerState player, int tick, List<SimEvent> events)
        {
            player.Body = PlayerState.PlayerBody.Swimming;
            player.Surface = Surfaces.None;
            player.Jumped = false;
            player.Bracing = false;
            if (player.IsHanging())
            {
                player.Hang = 0;
                player.ClimbLeft = 0;
            }

            Enter(player, PlayerState.PlayerAction.Idle);
            if (tick - player.LastHitAt >= _creditWindowTicks)
            {
                player.ForgetHit();
            }

            events.Add(SimEvent.EnteredWater(tick, player.Seat));
        }

        /// <summary>A shove landing on a climber sends it back into the sea, colder by climb_penalty.</summary>
        private void KnockBackIn(PlayerState player, int tick, List<SimEvent> events)
        {
            player.ClimbLeft = 0;
            player.Cold = SimMath.Max(player.Cold - _rules.ClimbPenalty, 0.0);
            events.Add(SimEvent.KnockedBackIn(tick, player.Seat, player.LastHitBy));
        }

        /// <summary>
        /// Out of the match by a cause, and whatever it held into the sea with it; its bonuses
        /// dropped where it went out with drop_on_out (DropAll, the Rust game's ADR 0105), else
        /// gone with it (#307).
        /// </summary>
        private void Out(
            PlayerState player, int tick, List<SimEvent> events, PlayerState.Cause cause = PlayerState.Cause.Cold)
        {
            if (_hands[player.Seat] != -1)
            {
                LoseProp(State.Props[_hands[player.Seat]], tick, events);
                Hold(player.Seat, -1);
            }

            DropAll(player, tick, events);
            Rerule(player);
            player.Body = PlayerState.PlayerBody.Out;
            player.OutTick = tick;
            player.OutCause = cause;
            player.Vel = Vec3.Zero;
            player.StaggerTicks = 0;
            player.Hitstop = 0;
            player.HeldVel = Vec3.Zero;
            player.Bracing = false;
            player.ClimbLeft = 0;
            player.Hang = 0;
            Enter(player, PlayerState.PlayerAction.Idle);
        }

        /// <summary>
        /// The bodies of live a shove from any of origins (x/z) could land on,
        /// in seat order (Movement.Around): none farther could.
        /// </summary>
        private List<ShoveResolver.Candidate> Candidates(List<PlayerState> live, List<Vec2> origins)
        {
            List<ShoveResolver.Candidate> candidates = new List<ShoveResolver.Candidate>();
            foreach (PlayerState player in _movement.Around(live, origins, _rules.ShoveReach))
            {
                candidates.Add(Candidate(player));
            }

            return candidates;
        }

        /// <summary>
        /// A player as a shove reaches it: as tall as it is where it is — a crawler
        /// lower, out of reach of the deck over it.
        /// </summary>
        private ShoveResolver.Candidate Candidate(PlayerState player)
        {
            return new ShoveResolver.Candidate(player.Seat, player.Pos, _rules.BodyRadius, _movement.HeightOf(player));
        }
    }
}
