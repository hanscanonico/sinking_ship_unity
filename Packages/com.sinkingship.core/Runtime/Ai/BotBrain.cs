using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// A bot is a player (D10): it reads a BotView and answers an InputFrame, nothing
    /// more, rolling only its own stream. It plays §7's intents. Every think_period ticks
    /// one arbiter picks what it does: the first of the urgent intents whose reason holds,
    /// else the best scored of the rest, the one it has kept unless another beats it by
    /// its profile's hysteresis. Every tick in between it steers toward that intent's goal
    /// and turns its look toward what matters, no faster than its turn rate. Urgent first:
    /// SwimOut, in the sea, for the nearest way out it can reach; Flee, its open deck giving
    /// way, for its refuge; ClimbOut, its floor within climb_margin_m of the sea or its way
    /// to its refuge dipping under, for its refuge (BotRefuge) — wading out when every dry
    /// way leads only to floors going under; Ride, a lurch telegraphed or under way; Recover,
    /// water or an open edge within its margin on a deck tilted past the grip angle toward
    /// it; Brace, a seat facing it that could be winding up a shove that would land, on the
    /// read brace_read gives; Guard, a seat in the sea within guard_range_m. Then scored —
    /// the hunt and the line-up for more, the more of the ship's decks are under water:
    /// SeekHigh, LineUp, Hunt, TakeBuoy (BotProps) and TakeBonus (BotBonuses).
    ///
    /// Its target is a seat it perceives and can reach (BotTargeting). Whatever the
    /// intent, every tick, a tier that dodges_cargo steps out of a sliding crate's path
    /// (SH10); then it keeps edge_margin_m from water and open edges, and shoves whoever a
    /// shove from where it looks would land on, charging a bracing one on its read. While
    /// the ship is level it spars (BotPacing). It presses only once its
    /// view shows its last press. A bot that has stood still for two thinks while walking,
    /// with nobody at hand moving to be holding it back, steps aside — or goes round
    /// (BotHeadway, BotFloorWay). Its stream also rolls, mistake_rate times a second, a
    /// lapse: mistake_seconds walking a heading of its choosing.
    /// </summary>
    public sealed class BotBrain
    {
        public enum Intent
        {
            SeekHigh,
            LineUp,
            Hunt,
            Guard,
            Brace,
            Recover,
            Ride,
            ClimbOut,
            Flee,
            SwimOut,
            TakeBuoy,
            TakeBonus,
        }

        /// <summary>How many intents there are.</summary>
        private const int Intents = 12;

        private static readonly Intent[] Scored =
        {
            Intent.SeekHigh, Intent.LineUp, Intent.Hunt, Intent.TakeBuoy, Intent.TakeBonus,
        };

        private static readonly int[] NoKeep = Array.Empty<int>();

        /// <summary>
        /// What one tick's intent asks for: a walk, a look, buttons, whether open drops may be
        /// ignored — the water never is — and whether no shove may be thrown.
        /// </summary>
        public sealed class Steer
        {
            public Vec2 Move = Vec2.Zero;
            public Vec2 Watch = Vec2.Zero;
            public int Buttons = 0;
            public bool Heedless = false;
            public bool HoldFire = false;
        }

        public int Seat;

        /// <summary>What the bot does, as its last think chose it.</summary>
        public Intent Does = Intent.SeekHigh;

        /// <summary>The seat it goes at, or -1 for none.</summary>
        public int Target = -1;

        private readonly BotProfile _profile;
        private readonly BrawlRules _rules;

        /// <summary>Its way out of a sliding crate's path (SH10).</summary>
        private readonly CargoDodge _dodge;

        /// <summary>Its props, and the lifebuoy it goes for as the last think scored it (#273).</summary>
        private readonly BotProps _props;
        private double _buoyScore = 0.0;

        /// <summary>The bonuses aboard and its own, and its score as the last think chose it (#307).</summary>
        private readonly BotBonuses _bonuses;
        private double _bonusScore = 0.0;

        /// <summary>The floors of the frame it stands in (BotFloors, SH32), and that frame's.</summary>
        private readonly BotFloors _floors;
        private int _up = -1;
        private Surfaces _surfaces = null!;
        private WalkGraph _walkGraph = null!;
        private BotFooting _footing = null!;
        private BotStair _stair = null!;
        private BotFloorWay _floorWay = null!;

        /// <summary>Whom it goes at, and the drop behind its target.</summary>
        private BotTargeting _targeting = null!;
        private readonly SimRng _rng;

        /// <summary>The zone its intent makes for, or WalkGraph.None.</summary>
        private int _goal = WalkGraph.None;

        /// <summary>The portals to it, as the last think found them; steered along until the next.</summary>
        private List<WalkGraph.Portal> _legs = new List<WalkGraph.Portal>();

        /// <summary>Whether it climbs because its floor was about to flood: on until it stands in its goal.</summary>
        private bool _climbing = false;

        /// <summary>Whether its way to where it climbs is a wade (BotRefuge.WadeOut), heedless of water.</summary>
        private bool _wading = false;

        /// <summary>The refuge it chose at the last think, or WalkGraph.None, and what chooses it.</summary>
        private int _refuge = WalkGraph.None;
        private BotRefuge _refuges = null!;

        private double _aimOffset = 0.0;
        private int _thinkIn = 0;
        private int _lastButtons = 0;

        /// <summary>
        /// The look this brain last sent, or -1 before its first: it turns from there no
        /// faster than its profile's turn rate (D10).
        /// </summary>
        private int _look = -1;

        /// <summary>Whether this think's reads came up: brace against a windup, charge a brace.</summary>
        private bool _readsBrace = false;
        private bool _readsCharge = false;

        /// <summary>Ticks this charge has been held for; 0 when not charging.</summary>
        private int _chargeHeld = 0;
        private readonly int _chargeFullTicks;

        /// <summary>
        /// The last tick it holds Brace for a kick it threw (Brace kick; the Rust game's ADR 0111),
        /// -1 for none; and a shove's windup and active ticks, which the hold lasts through.
        /// </summary>
        private int _kickUntil = -1;
        private readonly int _windupTicks;
        private readonly int _activeTicks;

        /// <summary>The tick of its last shove press, -1 for none.</summary>
        private int _pressedAt = -1;

        /// <summary>The tick a shove pressed sparring leaves its windup, -1 for none: its look is held till then (the Rust game's ADR 0081).</summary>
        private int _aimsUntil = -1;

        /// <summary>
        /// The tick of its last Grab press to catch or let go of a hold (the Rust game's ADR 0106),
        /// -1 for none; and whether that press let go, Grab then held to scramble on.
        /// </summary>
        private int _handedAt = -1;
        private bool _letGo = false;

        /// <summary>
        /// Which way along a level hold it goes hand over hand hanging off her, looking for room to
        /// pull up (ADR 0106): 1 along it, -1 back; turned at its end.
        /// </summary>
        private double _alongWay = 1.0;

        /// <summary>
        /// A lapse under way: ticks of it left, the heading it walks, and whether it is
        /// heedless of open drops.
        /// </summary>
        private int _lapse = 0;
        private Vec2 _lapseHeading = Vec2.Zero;
        private bool _lapseHeedless = false;

        /// <summary>
        /// Where it stood at the last think, whether it meant to walk since, and how many
        /// thinks running it has meant to and not moved.
        /// </summary>
        private Vec3 _stoodAt = Vec3.Inf;
        private bool _walking = false;
        private int _stuck = 0;

        /// <summary>The tick it set off walking on, this time.</summary>
        private int _walkedFrom = 0;

        /// <summary>Where it saw every seat at the last think, by seat.</summary>
        private readonly Dictionary<int, Vec3> _othersAt = new Dictionary<int, Vec3>();

        /// <summary>Whether its walking gets it anywhere: jiggling against a wall is no headway.</summary>
        private readonly BotHeadway _headway;

        /// <summary>
        /// Whether, at the last think, water or an open edge stood within the edge margin
        /// plus the walk to the next think: until then, nothing nearer needs looking for.
        /// </summary>
        private bool _edgesNear = true;

        /// <summary>In the sea, where it swims for.</summary>
        private BotSwim _swim = null!;

        /// <summary>Where it stands now, its view being reaction_ticks old.</summary>
        private readonly BotReckoning _reckoning;

        /// <summary>
        /// Where it keeps off the edges from this tick: reckoned by its walks, and past the
        /// grip angle by its seen velocity too — the same place on a deck that grips.
        /// </summary>
        private Vec3 _edgeFrom = Vec3.Zero;
        private Vec3 _edgeAlso = Vec3.Zero;

        /// <summary>
        /// The tick of its view, from which it steps its walks since nearing a stair
        /// (FollowRoute); -1 while it is seen held at its start, where no walk has moved it.
        /// </summary>
        private int _seenTick = 0;

        /// <summary>How hard it fights, as the last think found the match: how much it presses, its spar margin.</summary>
        private readonly BotPacing _pacing;

        /// <summary>
        /// How far ahead of its target it aims, as the last think found it: the share of where
        /// the target's seen velocity carries it over the bot's reaction time.
        /// </summary>
        private double _lead = 0.0;

        /// <summary>How many times it has searched the walk graph afresh, off the route it had.</summary>
        private int _replans = 0;

        /// <summary>
        /// Its think's search of the walk graph, searched into again at the next: nothing it is
        /// handed to keeps it past the think.
        /// </summary>
        private readonly WalkSearch _found = new WalkSearch();

        /// <summary>
        /// rng is this seat's own stream, SeedStreams' (match seed, seat); bonusRules
        /// the match's (MatchConfig.BonusRules), null for a match without bonuses.
        /// </summary>
        public BotBrain(
            int botSeat,
            BotProfile profile,
            BrawlRules rules,
            ShipLayout layout,
            BotFloors floors,
            SimRng rng,
            BonusRules? bonusRules = null)
        {
            Seat = botSeat;
            _profile = profile;
            _rules = rules;
            _dodge = new CargoDodge(profile, rules, layout.Props);
            _props = new BotProps(botSeat, profile, rules, layout, bonusRules);
            _bonuses = new BotBonuses(botSeat, profile, rules, layout, bonusRules);
            _reckoning = new BotReckoning(profile, rules);
            _headway = new BotHeadway(rules);
            _floors = floors;
            StandOn((int)Faces.Up.Deck);
            _pacing = new BotPacing(profile, _targeting.Carry);
            _rng = rng;
            _chargeFullTicks = Ticks.FromSeconds(rules.ChargeFull);
            _windupTicks = Ticks.FromSeconds(rules.ShoveWindup);
            _activeTicks = Ticks.FromSeconds(rules.ShoveActive);
        }

        /// <summary>
        /// How many times it has searched the walk graph afresh because it strayed off the
        /// route it had — every one a full search; only counted, never read by its play.
        /// </summary>
        public int Replans()
        {
            return _replans;
        }

        public InputFrame Decide(BotView view, int tick)
        {
            // Out, it has nothing left to decide: it does not look at the others either.
            if (view.IsEmpty() || view.Out())
            {
                return new InputFrame(Seat, tick, Vec2i.Zero);
            }

            Dictionary<string, object> seen = view.Snapshot();
            Dictionary<string, object>? me = view.Entry(Seat);
            if (me == null)
            {
                return new InputFrame(Seat, tick, Vec2i.Zero);
            }

            bool first = _look == -1;
            if (first)
            {
                _look = InputFrame.QuantizeYaw((double)me["facing"]);
            }

            ShipPose pose = view.Pose();
            StandOn(view.Up(), pose);
            _footing.SeatRules = _props.Rules(seen);

            // As a player sees them, for the footing's probes too: broken railings, crates.
            _floors.Honour(_up, pose, seen);

            // The route is followed from where its seen velocity carries it — nearing a stair, from
            // where its walks have stepped it; the edges are kept from where its own walks have,
            // which a turn toward one since cannot hide — and, past the grip angle, where it
            // slides wherever it walks, from both.
            int seenTick = (int)seen["tick"];
            Vec3 nowPos = _reckoning.Reckon(me);
            _footing.Stand(nowPos, (int)me["surface"], pose);
            bool slides = _footing.Slides(pose);
            _edgeFrom = _reckoning.ByWalks(me, seenTick, nowPos);
            _edgeAlso = slides ? nowPos : _edgeFrom;
            _seenTick = (int)seen["phase"] == (int)MatchState.MatchPhase.Countdown ? -1 : seenTick;
            if ((int)me["state"] == (int)PlayerState.PlayerBody.Swimming)
            {
                Does = Intent.SwimOut;
                return SwimOut(seen, me, nowPos, pose, tick);
            }

            if ((int)me["hang"] != 0)
            {
                return HangOn(seen, me, nowPos, pose, tick);
            }

            Dictionary<string, object>? mark = view.Entry(Target);
            if (Does == Intent.SwimOut)
            {
                // Out of the sea: a fresh look round on deck.
                _thinkIn = 0;
            }
            else if (mark != null
                && mark.ContainsKey(BotView.Remembered)
                && Flat(nowPos, (Vec3)mark["pos"]) < _rules.BodyRadius * 4.0)
            {
                // Where it last saw its target, and nobody there: time to think again.
                _thinkIn = 0;
            }

            if (_thinkIn <= 0)
            {
                Think(view, me, nowPos, pose);

                // After the first, each seat thinks on its own beat: never every bot at once.
                _thinkIn = _profile.ThinkPeriod - (first ? Seat % _profile.ThinkPeriod : 0);
                mark = view.Entry(Target);
            }

            _thinkIn -= 1;
            Steer steer = SteerFor(seen, me, mark, nowPos, pose);
            if (_lapse > 0)
            {
                _lapse -= 1;
                steer.Move = _lapseHeading;
                steer.Watch = Vec2.Zero;
                steer.Buttons = 0;
                steer.HoldFire = false;
                steer.Heedless = _lapseHeedless;
            }

            if (_stuck >= 2 && steer.Move != Vec2.Zero)
            {
                steer.Move = steer.Move.Rotated(_stuck % 4 < 2 ? SimMath.Pi * 0.5 : -SimMath.Pi * 0.5);
            }

            // Out of a crate's way, then off the edges: edge-keeping has the last word — wading
            // out, off the water only in a lapse. Standing still, it dodges none: a crate the slope
            // pins against it is coming for good, and dodging it held it there (the Rust game's
            // ADR 0059).
            if (!steer.Heedless && _stuck < 2)
            {
                OutOfCargo(steer, seen, nowPos, pose);
            }

            _footing.HeedWater = !_wading || _lapse > 0;
            KeepOffEdges(steer, me, mark, _edgeFrom, pose);
            int buttons = steer.Buttons;

            // A Grab press goes alone: a shove pressed with it would start its windup, and a body
            // winding up takes nothing.
            int grab = 0;
            if (Does == Intent.TakeBuoy)
            {
                grab = _props.Grab(seen, me, nowPos, _look, _surfaces, tick);
            }
            else if (Does == Intent.TakeBonus)
            {
                grab = _bonuses.Grab(seen, me, nowPos, _look, _surfaces, tick);
            }

            if (grab == 0 && Catches(seen, me, mark, nowPos, pose))
            {
                // Sliding or falling at the water or an edge, a hold in reach (ADR 0106).
                buttons = HandPress(seen, tick, false);
            }
            else
            {
                if (grab != 0)
                {
                    buttons = grab;
                }
                else if (_chargeHeld > 0)
                {
                    buttons = HoldCharge(seen, me);
                    if (Mine().Kick > 1.0)
                    {
                        _kickUntil = tick + _activeTicks;
                    }
                }
                else if (!steer.HoldFire)
                {
                    int shove = Shove(seen, me, mark, tick, pose);
                    if (shove != 0)
                    {
                        buttons = shove;
                        if (Mine().Kick > 1.0)
                        {
                            _kickUntil = tick + _windupTicks + _activeTicks;
                        }
                    }
                }

                if (grab == 0 && Scrambles(me, steer, pose, tick))
                {
                    buttons |= InputFrame.Grab;
                }

                // Holding a Brace kick, Brace held from the press till the shove lands makes it a
                // kick; a Grab press goes alone.
                if (grab == 0 && tick <= _kickUntil)
                {
                    buttons |= InputFrame.Brace;
                }
            }

            if (steer.Move != Vec2.Zero && !_walking)
            {
                _walkedFrom = tick;
            }

            _walking = steer.Move != Vec2.Zero;
            _lastButtons = buttons;

            // A shove goes where its thrower looks as its windup ends: sparring, the look it checked.
            if (tick > _aimsUntil)
            {
                TurnToward(steer.Watch != Vec2.Zero ? steer.Watch : steer.Move);
            }

            InputFrame frame = new InputFrame(Seat, tick, InputFrame.Quantize(steer.Move), buttons, _look);
            _reckoning.Sent(frame);
            return frame;
        }

        /// <summary>
        /// Whether it holds Grab to scramble (the Rust game's ADR 0106): on its feet with stamina,
        /// on a face past its stand limit and within the brace's hold, walking up it or across
        /// (climb_across), not down; and on, Grab held, once its last press let go of a hold,
        /// until its view shows that.
        /// </summary>
        private bool Scrambles(Dictionary<string, object> me, Steer steer, ShipPose pose, int tick)
        {
            if (!_rules.ScrambleAndHang
                || (int)me["state"] != (int)PlayerState.PlayerBody.Grounded
                || (bool)me["exhausted"]
                || steer.Move == Vec2.Zero
                || !_footing.Scrambles(pose))
            {
                return false;
            }

            if (_letGo && tick - _handedAt <= _profile.ReactionTicks + 1)
            {
                return true;
            }

            return steer.Move.Normalized().Dot(Uphill(pose)) > -_profile.ClimbAcross;
        }

        /// <summary>Up the deck under a pose, a unit vector in the deck plane.</summary>
        private Vec2 Uphill(ShipPose pose)
        {
            Vec3 gravity = pose.ShipGravity(_rules.Gravity);
            return -new Vec2(gravity.X, gravity.Z).Normalized();
        }

        /// <summary>
        /// Whether a Grab press now would catch a hold that keeps it from the water or an edge
        /// (the Rust game's ADR 0106): falling, not from a jump of its own, or sliding at the
        /// hold's least speed toward danger (Slipping), a railing or an open edge in its reach
        /// (HangHolds.Find), its arms not run dry; falling, only one it could pull itself up from.
        /// </summary>
        private bool Catches(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            Dictionary<string, object>? mark,
            Vec3 nowPos,
            ShipPose pose)
        {
            if (!_rules.ScrambleAndHang || (int)seen["tick"] <= _handedAt || (bool)me["exhausted"])
            {
                return false;
            }

            int state = (int)me["state"];
            Vec3 vel = (Vec3)me["vel"];
            bool aloft = state == (int)PlayerState.PlayerBody.Airborne;
            bool loose = aloft
                ? !(bool)me["jumped"]
                : state == (int)PlayerState.PlayerBody.Grounded
                    && new Vec2(vel.X, vel.Z).Length() >= _rules.HangSlide
                    && _footing.Scrambles(pose)
                    && Slipping(me, mark, nowPos, pose);
            if (!loose)
            {
                return false;
            }

            double height = _rules.HeightAt(_surfaces, nowPos);
            int hang = HangHolds.Find(_surfaces, _rules, nowPos, height, aloft);
            HangHolds.Hold? hold = HangHolds.Of(_surfaces, _rules, hang);
            if (hold == null)
            {
                return false;
            }

            if (!aloft)
            {
                return true;
            }

            // Off her, only a hold it could pull itself up from where it would catch it: else it
            // hangs till its arms run dry and falls all the same.
            Vec2 at = hold.Nearest(new Vec2(nowPos.X, nowPos.Z));
            Vec2 hangs = HangHolds.Beside(hold, at, -1.0, _rules.BodyRadius);
            Vec3 feet = new Vec3(hangs.X, hold.Hands - _rules.BodyHeight, hangs.Y);
            Vec2 over = at + (hold.Onto * _rules.BodyRadius * 2.0);
            double deck = _surfaces.Platforms[hold.Platform].Height;
            return _surfaces.Standing(feet, over, deck, pose, _rules) != null;
        }

        /// <summary>
        /// The buttons of a Grab press to catch a hold or, lettingGo, let go of one: none for a
        /// tick first where Grab is held already, so that it is a press.
        /// </summary>
        private int HandPress(Dictionary<string, object> seen, int tick, bool lettingGo)
        {
            if ((_lastButtons & InputFrame.Grab) != 0 || (int)seen["tick"] <= _handedAt)
            {
                _lastButtons = 0;
                return 0;
            }

            _handedAt = tick;
            _letGo = lettingGo;
            _lastButtons = InputFrame.Grab;
            return InputFrame.Grab;
        }

        /// <summary>
        /// Hanging by a hold (the Rust game's ADR 0106): off her, it presses onto the deck to pull
        /// itself up, along the hold uphill as it goes, or along a level one to its end and back,
        /// looking for room; on her deck, hand over hand up a hold that climbs, else it lets go to
        /// scramble on. Pulling itself up, it presses nothing.
        /// </summary>
        private InputFrame HangOn(
            Dictionary<string, object> seen, Dictionary<string, object> me, Vec3 nowPos, ShipPose pose, int tick)
        {
            _chargeHeld = 0;
            HangHolds.Hold? hold = HangHolds.Of(_surfaces, _rules, (int)me["hang"]);
            InputFrame idle = new InputFrame(Seat, tick, Vec2i.Zero, 0, _look);
            if (hold == null || (int)me["climb"] > 0)
            {
                _lastButtons = 0;
                return idle;
            }

            Vec2 uphill = Uphill(pose);
            Vec2 along = hold.Along();
            double climbs = along.Dot(uphill);
            Vec2 upAlong = climbs >= 0.0 ? along : -along;
            Vec2 point = new Vec2(nowPos.X, nowPos.Z);
            Vec2 move = Vec2.Zero;
            int buttons = 0;
            if ((int)me["state"] == (int)PlayerState.PlayerBody.Airborne)
            {
                // Onto her deck, and along the hold: up one that climbs, else on till its end and
                // back, so that where there is no room to pull up it finds some.
                Vec2 way;
                if (SimMath.Abs(climbs) >= _profile.ClimbAcross)
                {
                    way = upAlong;
                }
                else
                {
                    Vec2 ahead = HangHolds.MovedAlong(hold, point, 0.05 * _alongWay);
                    if (ahead.DistanceTo(hold.Nearest(point)) <= 0.01)
                    {
                        _alongWay = -_alongWay;
                    }

                    way = along * _alongWay;
                }

                move = (hold.Onto + (way * 0.6)).Normalized();
            }
            else if (SimMath.Abs(climbs) >= _profile.ClimbAcross
                && HangHolds.MovedAlong(hold, point, 0.05 * upAlong.Dot(along)).DistanceTo(hold.Nearest(point)) > 0.01)
            {
                move = upAlong;
            }
            else if (!(bool)me["exhausted"])
            {
                buttons = HandPress(seen, tick, true);
                move = uphill;
            }

            if (buttons == 0 && _letGo && tick - _handedAt <= _profile.ReactionTicks + 1)
            {
                buttons = InputFrame.Grab;
            }

            _lastButtons = buttons;
            if (move != Vec2.Zero)
            {
                TurnToward(move);
            }

            return new InputFrame(Seat, tick, InputFrame.Quantize(move), buttons, _look);
        }

        /// <summary>
        /// Finds its way on the floors of a footing under a pose (BotFloors)
        /// from now: a new walk graph, and all that reads it, with every way it was going dropped.
        /// </summary>
        private void StandOn(int up, ShipPose? pose = null)
        {
            WalkGraph graph = _floors.Graph(up, pose);
            if (up == _up && ReferenceEquals(graph, _walkGraph))
            {
                return;
            }

            _up = up;
            _walkGraph = graph;
            _surfaces = _walkGraph.Surfaces();
            double lag = (_profile.ReactionTicks + _profile.ThinkPeriod) * Ticks.SecondsPerTick;
            _footing = new BotFooting(_surfaces, _walkGraph, _rules, _profile.EdgeMarginM, lag);
            _stair = new BotStair(_walkGraph, _rules, _profile);
            _floorWay = new BotFloorWay(_walkGraph, _rules, _profile.ThinkPeriod);
            _reckoning.StandOn(_footing, _surfaces);
            _targeting = new BotTargeting(Seat, up / Faces.UpCount, _profile, _rules, _footing, _walkGraph);
            _swim = new BotSwim(_walkGraph, _rules, _profile);
            _refuges = new BotRefuge(_walkGraph, _profile);
            _legs.Clear();
            _goal = WalkGraph.None;
            _refuge = WalkGraph.None;
            _climbing = false;
            _wading = false;
        }

        /// <summary>
        /// In the sea: nothing to press while a climb is under way; else for the way out the
        /// last think found (BotSwim), through the open water or the portal on the way to it
        /// first, looking where it swims. It presses on into the edge that stops it, which is
        /// what starts the climb.
        /// </summary>
        private InputFrame SwimOut(
            Dictionary<string, object> seen, Dictionary<string, object> me, Vec3 nowPos, ShipPose pose, int tick)
        {
            if (_thinkIn <= 0)
            {
                // By its own rules: more time to swim, holding a ring that slows the cold, or with a
                // spare meter unspent.
                _swim.Find((double)me["cold"] + _bonuses.Spare(me), nowPos, pose, _footing.SeatRules);

                // With nowhere to make for, the next look round can wait a second.
                _thinkIn = _swim.Goal() != Vec3.Inf ? _profile.ThinkPeriod : Ticks.Rate;
            }

            _thinkIn -= 1;
            _lastButtons = 0;
            _chargeHeld = 0;

            // Holding Undertow, a seat standing over it within reach is pulled into the sea first.
            InputFrame? pull = Undertow(seen, me, nowPos, tick);
            if (pull != null)
            {
                return pull.Value;
            }

            // A bonus afloat near enough comes first: swum to, looked at, taken (Rust ADR 0105).
            if ((int)me["climb"] == 0)
            {
                KeyValuePair<Vec3, int>? afloat = _bonuses.SwimFor(
                    seen, me, nowPos, _look, _surfaces, _rules.SwimSpeed * Mine().SwimPace, tick);
                if (afloat != null)
                {
                    Vec3 at = afloat.Value.Key;
                    Vec2 toIt = new Vec2(at.X - nowPos.X, at.Z - nowPos.Z);
                    Vec2i walk = Vec2i.Zero;
                    if (toIt.Length() > _rules.BodyRadius)
                    {
                        TurnToward(toIt.Normalized());
                        walk = InputFrame.Quantize(toIt.Normalized());
                    }

                    _lastButtons = afloat.Value.Value;
                    return new InputFrame(Seat, tick, walk, afloat.Value.Value, _look);
                }
            }

            Vec3 toward = _swim.Goal();
            if ((int)me["climb"] > 0 || toward == Vec3.Inf)
            {
                return new InputFrame(Seat, tick, Vec2i.Zero, 0, _look);
            }

            Vec2 wish = new Vec2(toward.X - nowPos.X, toward.Z - nowPos.Z).Normalized();
            TurnToward(wish);
            return new InputFrame(Seat, tick, InputFrame.Quantize(wish), 0, _look);
        }

        /// <summary>
        /// In the sea holding Undertow (the Rust game's ADR 0111), not climbing and done sparring:
        /// at a seat out of the water its shove from here reaches up to, turned toward it, a Shove
        /// pressed once its look would land it; null while its view predates its last press or
        /// there is no such seat.
        /// </summary>
        private InputFrame? Undertow(
            Dictionary<string, object> seen, Dictionary<string, object> me, Vec3 nowPos, int tick)
        {
            double up = Mine().Undertow;
            if (up <= 0.0
                || _pacing.Spar > 0.0
                || (int)me["climb"] > 0
                || (int)me["action"] != (int)PlayerState.PlayerAction.Idle
                || (int)seen["tick"] <= _pressedAt)
            {
                return null;
            }

            double reach = _rules.ShoveReach + (_rules.BodyRadius * 2.0);
            Dictionary<string, object>? victim = null;
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
            {
                if ((int)entry["seat"] != Seat
                    && !(bool)entry["out"]
                    && (int)entry["state"] != (int)PlayerState.PlayerBody.Swimming
                    && !entry.ContainsKey(BotView.Remembered)
                    && Flat(nowPos, (Vec3)entry["pos"]) <= reach
                    && ((Vec3)entry["pos"]).Y - nowPos.Y < _rules.BodyHeight + up)
                {
                    victim = entry;
                    break;
                }
            }

            if (victim == null)
            {
                return null;
            }

            Vec3 at = (Vec3)victim["pos"];
            TurnToward(new Vec2(at.X - nowPos.X, at.Z - nowPos.Z).Normalized());
            bool lands = Lands(nowPos, victim, up);
            int press = lands ? InputFrame.Shove : 0;
            if (lands)
            {
                _pressedAt = tick;
            }

            _lastButtons = press;
            return new InputFrame(Seat, tick, Vec2i.Zero, press, _look);
        }

        /// <summary>
        /// The speed its quick shove lands at, as the sim's ShoveSpeed has it: by its Heavy hands,
        /// and a Brace kick where it has one, which it always holds Brace for (_kickUntil).
        /// </summary>
        private double ShoveKnock()
        {
            SeatRules mine = Mine();
            double knock = _rules.Knockback * mine.ShoveMult;
            return mine.Kick > 1.0 ? knock * mine.Kick : knock;
        }

        /// <summary>Its own rules as its view shows them (SeatRules): what it holds and its bonuses' powers.</summary>
        private SeatRules Mine()
        {
            return _footing.SeatRules;
        }

        /// <summary>
        /// Rolls this think's heading error, reads and lapse from the bot's own stream — the
        /// same draws, in the same order, every think — then picks its target, its intent and
        /// the route to the intent's goal.
        /// </summary>
        private void Think(BotView view, Dictionary<string, object> me, Vec3 nowPos, ShipPose pose)
        {
            Dictionary<string, object> seen = view.Snapshot();
            int seenTick = (int)seen["tick"];
            Vec3 myPos = (Vec3)me["pos"];
            int mySurface = (int)me["surface"];
            double error = _profile.AimErrorDeg;
            _aimOffset = SimMath.DegToRad(_rng.RandfRange(-error, error));
            _readsBrace = _rng.Randf() < _profile.BraceRead;
            _readsCharge = _rng.Randf() < _profile.ChargeRead;
            double lapseChance = _profile.MistakeRate * _profile.ThinkPeriod * Ticks.SecondsPerTick;
            double lapseRoll = _rng.Randf();
            Vec2 lapseHeading = Vec2.FromAngle(_rng.Randf() * SimMath.Tau);
            if (lapseRoll < lapseChance && _lapse == 0)
            {
                _lapse = Ticks.FromSeconds(_profile.MistakeSeconds);
                _lapseHeading = lapseHeading;

                // The same roll, under the heedless share of the chance: no draw of its own.
                _lapseHeedless = lapseRoll < lapseChance * _profile.HeedlessLapses;
            }

            bool moved = _stoodAt == Vec3.Inf || Flat(myPos, _stoodAt) >= _rules.BodyRadius * 0.1;
            bool held = (int)me["action"] != (int)PlayerState.PlayerAction.Idle
                || (int)me["stagger"] > 0
                || (int)me["hitstop"] > 0
                || Jostled(seen, myPos);

            // Not before its view could show it walking: until then, standing is no news.
            bool seenWalking = _walking && seenTick > _walkedFrom;
            _stuck = seenWalking && !moved && !held ? _stuck + 1 : 0;
            _stoodAt = myPos;
            _headway.Saw(myPos, seenWalking, seenTick);
            _othersAt.Clear();
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
            {
                _othersAt[(int)entry["seat"]] = (Vec3)entry["pos"];
            }

            WalkSearch found = _walkGraph.Search(myPos, mySurface, pose, false, false, _found);
            double under = _footing.FloodedShare(pose);
            int highest = _walkGraph.HighestIn(found, pose);

            // As the ship founders, the highest ground now may be where the water comes fastest.
            int refuge = highest;
            if (under >= _profile.RefugeFrom)
            {
                _refuge = _refuges.Choose(found, pose, seenTick, _refuge);
                refuge = _refuge;
            }

            int myZone = ZoneOf(me);
            double feet = pose.AboveWater(myPos);
            double floorHeight = _walkGraph.FloorHeight(myZone, myPos, pose);

            // Its floor going under, and every dry way from it too: it wades out (BotRefuge).
            List<WalkGraph.Portal> wade = _refuges.WadeOut(myZone, myPos, mySurface, pose, refuge, _goal, _wading);
            refuge = wade.Count == 0 ? refuge : wade[wade.Count - 1].ToZone;
            Target = _targeting.Choose(seen, me, found, pose, highest, Target, refuge, under);

            // Seen in the air, it keeps the ring or bonus it goes for, still there: a drop is no news.
            bool takes = Does == Intent.TakeBuoy || Does == Intent.TakeBonus;
            if ((int)me["state"] != (int)PlayerState.PlayerBody.Airborne || !takes || Aim(seen).Length == 0)
            {
                _buoyScore = _props.Choose(seen, me, found, _walkGraph, under, pose);
                _bonusScore = _bonuses.Choose(seen, me, found, _walkGraph, pose, Does == Intent.TakeBonus);
            }

            // Going for a bonus, it reads its floor as it read its way: by the water in her now.
            double low = !_bonuses.Goes()
                ? floorHeight
                : _bonuses.FloorHeld(_walkGraph.RoomOf(myZone), myPos, pose);
            Dictionary<string, object>? mark = view.Entry(Target);

            // It climbs until it stands where it was making for — off its feet, it stands
            // nowhere — or, the ship not yet foundering, on a floor a body's height out of the
            // sea's reach.
            bool clear = under < _profile.RefugeFrom && floorHeight > _rules.BodyHeight;
            bool there = myZone != WalkGraph.None && myZone == _goal;
            if (_climbing && (clear || (there && !_surfaces.IsRamp(mySurface))))
            {
                _climbing = false;
            }

            _climbing = _climbing
                || (myZone != WalkGraph.None
                    && refuge != myZone
                    && (low < _profile.ClimbMarginM
                        || (under >= _profile.RefugeFrom
                            && _refuges.GoingUnder(_walkGraph.RouteIn(found, refuge), pose, feet))));

            // On the perch with its target, it presses: it aims where the target goes.
            _lead = 0.0;
            if (mark != null
                && myZone != WalkGraph.None
                && (myZone == refuge || myZone == highest)
                && ZoneOf(mark) == myZone)
            {
                _lead = _profile.PerchLead;
            }

            // Late in the sinking, with few dry decks left, it presses: closer to the edges, and
            // keener to go at someone than to keep its ground.
            _footing.Margin = _profile.EdgeMarginM * (1.0 - (_profile.LateMarginShare * under));
            _pacing.Pace(under);
            if (_pacing.Spar == 0.0)
            {
                _targeting.LetNoneBe();
            }

            double walk = _rules.WalkSpeed * Mine().Pace * _profile.ThinkPeriod * Ticks.SecondsPerTick;
            double reach = _profile.EdgeMarginM + walk + _footing.SlideReach(pose, (Vec3)me["vel"]);
            _edgesNear = _footing.DangerWithin(_edgeFrom, pose, reach)
                || (_edgeAlso != _edgeFrom && _footing.DangerWithin(_edgeAlso, pose, reach));
            bool linesUp = _profile.LineupWeight > _profile.HuntWeight
                && mark != null
                && !mark.ContainsKey(BotView.Remembered)
                && Flat(myPos, (Vec3)mark["pos"]) < _targeting.Carry * 2.0;
            _targeting.FindDrop(linesUp ? mark : null, pose);
            int swimmer = _targeting.SwimmerNear(seen, myPos);
            Does = Arbitrate(seen, me, mark, nowPos, pose, swimmer, highest);
            if (Does == Intent.Guard)
            {
                Target = swimmer;
            }

            int keptGoal = _goal;
            switch (Does)
            {
                case Intent.SeekHigh:
                    _goal = highest;
                    break;
                case Intent.ClimbOut:
                case Intent.Flee:
                    _goal = refuge;
                    break;
                case Intent.Guard:
                    _goal = WalkGraph.None;
                    break;
                case Intent.TakeBuoy:
                case Intent.TakeBonus:
                    Vec3[] aim = Aim(seen);
                    _goal = _walkGraph.ZoneAt(aim[0], _surfaces.Under(aim[0], _rules.StepHeight));
                    break;
                default:
                    _goal = ZoneOf(view.Entry(Target));
                    break;
            }

            // The route it has, while its goal stands and every portal on it is open: two ways
            // of near one length do not swap it from one to the other at every think.
            _wading = wade.Count != 0 && _goal == refuge;
            List<WalkGraph.Portal> legs = _wading ? wade : _walkGraph.RouteIn(found, _goal);
            if (_goal != keptGoal || legs.Count == 0 || !_walkGraph.Open(_legs, pose))
            {
                _legs = legs;
            }

            if (_headway.StalledFor(seenTick) < Ticks.FromSeconds(_profile.DetourAfterS))
            {
                return;
            }

            bool byRooms = _headway.GoesRound(seenTick);
            if (byRooms && _legs.Count != 0 && _legs[0].Ramp != WalkGraph.None)
            {
                // No headway for a while on the way to a stair across its deck, nor round by
                // the floor: round through the rooms beside it.
                Vec3 way = _walkGraph.Toward(_legs[0], nowPos, mySurface);
                List<WalkGraph.Portal> roundBy = _walkGraph.Detour(nowPos, mySurface, way, pose);
                if (roundBy.Count != 0)
                {
                    roundBy.AddRange(_legs);
                    _legs = roundBy;
                    return;
                }
            }

            _floorWay.RoundAbout();
        }

        /// <summary>
        /// The arbiter: the first urgent intent whose reason holds, else the best of the scored
        /// ones by score — the one the bot has, unless another beats it by its profile's
        /// hysteresis — and with none scoring at all, SeekHigh: a lifebuoy or a bonus it went for
        /// gone, its intent goes too. Standing in highest already, there is no higher
        /// ground to seek: it goes at whoever it can — off its perch, survival_hunt_scale of it.
        /// </summary>
        private Intent Arbitrate(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            Dictionary<string, object>? mark,
            Vec3 nowPos,
            ShipPose pose,
            int swimmer,
            int highest)
        {
            int urgent = Urgent(seen, me, mark, nowPos, pose, swimmer);
            if (urgent != -1)
            {
                return (Intent)urgent;
            }

            double[] scores = new double[Intents];
            if (mark == null)
            {
                scores[(int)Intent.SeekHigh] = _profile.WanderWeight;
            }
            else if (ZoneOf(me) != highest && _footing.WaterNear(nowPos, pose))
            {
                scores[(int)Intent.SeekHigh] = 1.0;
            }

            if (_targeting.DropWay != Vec2.Zero && _targeting.DropDistance >= _pacing.Spar)
            {
                scores[(int)Intent.LineUp] = _profile.LineupWeight
                    * (1.0 - (0.5 * _targeting.DropDistance / _targeting.Carry))
                    * _pacing.Pressing;
            }

            if (mark != null)
            {
                scores[(int)Intent.Hunt] = _profile.HuntWeight * _pacing.Pressing;
            }

            scores[(int)Intent.TakeBuoy] = _buoyScore;
            scores[(int)Intent.TakeBonus] = _bonusScore;
            bool offPerch = _targeting.OffPerch(mark);
            if (offPerch)
            {
                scores[(int)Intent.LineUp] *= _profile.SurvivalHuntScale;
                scores[(int)Intent.Hunt] *= _profile.SurvivalHuntScale;
                scores[(int)Intent.SeekHigh] = SimMath.Max(scores[(int)Intent.SeekHigh], _profile.WanderWeight);
            }

            Intent kept = Does;
            if (offPerch || Array.IndexOf(Scored, kept) < 0)
            {
                kept = Intent.SeekHigh;
            }

            Intent best = kept;
            foreach (Intent candidate in Scored)
            {
                if (scores[(int)candidate] > scores[(int)best])
                {
                    best = candidate;
                }
            }

            if (scores[(int)kept] > 0.0 && scores[(int)best] <= scores[(int)kept] + _profile.Hysteresis)
            {
                return kept;
            }

            return scores[(int)best] > 0.0 ? best : Intent.SeekHigh;
        }

        /// <summary>The first of the urgent intents whose reason holds, in order of claim, or -1.</summary>
        private int Urgent(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            Dictionary<string, object>? mark,
            Vec3 nowPos,
            ShipPose pose,
            int swimmer)
        {
            int myZone = ZoneOf(me);

            // A brace, once read, is kept while the threat it answers is: it is not re-rolled.
            bool bracing = _readsBrace || Does == Intent.Brace;
            int urgent = -1;
            if (myZone != WalkGraph.None && _walkGraph.Doomed(myZone, pose))
            {
                urgent = (int)Intent.Flee;
            }
            else if (_climbing)
            {
                urgent = (int)Intent.ClimbOut;
            }
            else if (Rides(me, nowPos, pose))
            {
                urgent = (int)Intent.Ride;
            }
            else if (Slipping(me, mark, nowPos, pose))
            {
                urgent = (int)Intent.Recover;
            }
            else if (bracing
                && !(bool)me["exhausted"]
                && _footing.SeatRules.MayBrace
                && _targeting.Threat(seen, me) != null)
            {
                urgent = (int)Intent.Brace;
            }
            else if (swimmer != -1)
            {
                urgent = (int)Intent.Guard;
            }

            return urgent;
        }

        private Steer SteerFor(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            Dictionary<string, object>? mark,
            Vec3 nowPos,
            ShipPose pose)
        {
            Steer steer = new Steer();
            switch (Does)
            {
                case Intent.SeekHigh:
                case Intent.ClimbOut:
                case Intent.Flee:
                    MakeForGoal(steer, me, mark, nowPos, pose);
                    break;
                case Intent.LineUp:
                    LineUp(steer, me, mark, nowPos, pose);
                    break;
                case Intent.Guard:
                    WalkAt(steer, me, mark, nowPos, pose);
                    break;
                case Intent.Brace:
                    Brace(steer, seen, me, mark, nowPos, pose);
                    break;
                case Intent.Recover:
                    Recover(steer, me, mark, nowPos, pose);
                    break;
                case Intent.Ride:
                    Ride(steer, me, mark, nowPos, pose);
                    break;
                case Intent.TakeBuoy:
                case Intent.TakeBonus:
                    Take(steer, Aim(seen), me, mark, nowPos, pose);
                    break;
                default:
                    Hunt(steer, me, mark, nowPos, pose);
                    break;
            }

            return steer;
        }

        /// <summary>
        /// Along the route to its goal; there, at a target that has come up into its zone, or
        /// holding, looking at its target.
        /// </summary>
        private void MakeForGoal(
            Steer steer, Dictionary<string, object> me, Dictionary<string, object>? mark, Vec3 nowPos, ShipPose pose)
        {
            if (FollowRoute(steer, me, nowPos, pose))
            {
                return;
            }

            if (mark != null && ZoneOf(mark) == ZoneOf(me))
            {
                WalkAt(steer, me, mark, nowPos, pose);
            }
            else if (mark != null)
            {
                Vec3 markPos = (Vec3)mark["pos"];
                steer.Watch = new Vec2(markPos.X - nowPos.X, markPos.Z - nowPos.Z);
            }
        }

        /// <summary>
        /// Where it stands to take what its take intent goes for, then where that lies — the
        /// lifebuoy (BotProps) or the bonus (BotBonuses) — as a snapshot has it; empty once that
        /// is gone.
        /// </summary>
        private Vec3[] Aim(Dictionary<string, object> seen)
        {
            return Does == Intent.TakeBuoy ? _props.Aim(seen) : _bonuses.Aim(seen);
        }

        /// <summary>
        /// Along the route to what it goes to take, aim (Aim); there — down its last leg's
        /// stair within a step of its foot, too (BotStair.Through) — to where it stands
        /// to take it, by the floor (BotFloorWay: a manhole's ladder opens in the floor it crosses),
        /// at a pace that would bring it there in two of its view's lags — reckoned on by its seen
        /// velocity it stands a lag's walk off however it turns, so at a walk it would carry on round
        /// where it stands for good (#537) — looking at it; or, that gone from its view, hunting.
        /// </summary>
        private void Take(
            Steer steer,
            Vec3[] aim,
            Dictionary<string, object> me,
            Dictionary<string, object>? mark,
            Vec3 nowPos,
            ShipPose pose)
        {
            if (aim.Length == 0)
            {
                Hunt(steer, me, mark, nowPos, pose);
                return;
            }

            if (!_stair.Through(_legs, nowPos) && FollowRoute(steer, me, nowPos, pose))
            {
                return;
            }

            Vec3 stand = aim[0];
            Vec3 at = aim[1];
            steer.Watch = new Vec2(at.X - nowPos.X, at.Z - nowPos.Z);
            double off = Flat(nowPos, stand);
            if (off > _rules.BodyRadius * 0.5)
            {
                int on = _surfaces.Under(nowPos, _rules.StepHeight);
                int surface = on == Surfaces.None ? (int)me["surface"] : on;
                Vec3 way = _floorWay.Toward(nowPos, surface, null, stand);
                Vec2 wish = new Vec2(way.X - nowPos.X, way.Z - nowPos.Z).Normalized();
                double lags = _profile.ReactionTicks * Ticks.SecondsPerTick * _rules.WalkSpeed * 2.0;
                steer.Move = _footing.ClearHeading(nowPos, wish, NoKeep, NoKeep) * SimMath.Min(1.0, off / lags);
            }
        }

        /// <summary>Along the route to its target's zone; there, at it.</summary>
        private void Hunt(
            Steer steer, Dictionary<string, object> me, Dictionary<string, object>? mark, Vec3 nowPos, ShipPose pose)
        {
            if (!FollowRoute(steer, me, nowPos, pose))
            {
                WalkAt(steer, me, mark, nowPos, pose);
            }
        }

        /// <summary>
        /// Round its target, a shove's reach off it, toward the far side from the drop — at
        /// most a sixth of a turn round it at a time, so the circle keeps clear of the target
        /// and of the drop — holding its shove until the target stands between it and the
        /// drop; then at it.
        /// </summary>
        private void LineUp(
            Steer steer, Dictionary<string, object> me, Dictionary<string, object>? mark, Vec3 nowPos, ShipPose pose)
        {
            Vec2 dropWay = _targeting.DropWay;
            if (mark == null || dropWay == Vec2.Zero || FollowRoute(steer, me, nowPos, pose))
            {
                Hunt(steer, me, mark, nowPos, pose);
                return;
            }

            Vec3 myPos = (Vec3)me["pos"];
            Vec3 markPos = (Vec3)mark["pos"];
            Vec2 from = new Vec2(myPos.X, myPos.Z);
            Vec2 at = new Vec2(markPos.X, markPos.Z);
            if (SimMath.Abs((at - from).AngleTo(dropWay)) <= SimMath.DegToRad(_rules.ShoveConeDeg))
            {
                WalkAt(steer, me, mark, nowPos, pose);
                return;
            }

            double bearing = (from - at).Angle();
            double turn = SimMath.Clamp(
                SimMath.AngleDifference(bearing, (-dropWay).Angle()), -SimMath.Tau / 6.0, SimMath.Tau / 6.0);
            double standoff = (_rules.BodyRadius * 2.0) + _rules.ShoveReach;
            Vec2 point = at + (Vec2.FromAngle(bearing + turn) * standoff);
            steer.Move = _footing.ClearHeading(
                myPos,
                (point - from).Normalized(),
                new[] { (int)me["surface"], BotTargeting.SurfaceOn(mark, Piece()) },
                new[] { ZoneOf(me), ZoneOf(mark) });
            steer.Watch = at - from;
            steer.HoldFire = true;
        }

        /// <summary>
        /// Rooted, looking at the seat that could be winding up at it — and holding its own
        /// shove while that one is seen winding up — or, with no such seat now, hunting.
        /// </summary>
        private void Brace(
            Steer steer,
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            Dictionary<string, object>? mark,
            Vec3 nowPos,
            ShipPose pose)
        {
            Dictionary<string, object>? threat = _targeting.Threat(seen, me);
            if (threat == null || (bool)me["exhausted"])
            {
                Hunt(steer, me, mark, nowPos, pose);
                return;
            }

            Vec3 myPos = (Vec3)me["pos"];
            Vec3 threatPos = (Vec3)threat["pos"];
            steer.Watch = new Vec2(threatPos.X - myPos.X, threatPos.Z - myPos.Z);
            steer.Buttons = InputFrame.Brace;
            int action = (int)threat["action"];
            steer.HoldFire = action == (int)PlayerState.PlayerAction.Windup
                || action == (int)PlayerState.PlayerAction.Charge;
        }

        /// <summary>Uphill, and away from the water or the edge the slope would carry it to.</summary>
        private void Recover(
            Steer steer, Dictionary<string, object> me, Dictionary<string, object>? mark, Vec3 nowPos, ShipPose pose)
        {
            Vec3 gravity = pose.ShipGravity(_rules.Gravity);
            Vec2 uphill = -new Vec2(gravity.X, gravity.Z).Normalized();
            Vec2 away = BotFooting.Away(_footing.Dangers(nowPos, (int)me["surface"], pose, mark, Vec2.Zero));
            steer.Move = _footing.ClearHeading(nowPos, (uphill + away).Normalized(), NoKeep, NoKeep);
            if (mark != null)
            {
                Vec3 markPos = (Vec3)mark["pos"];
                steer.Watch = new Vec2(markPos.X - nowPos.X, markPos.Z - nowPos.Z);
            }
        }

        /// <summary>
        /// Told of a lurch: away from the side it will put down while that side is within
        /// ride_margin_m; else, with the deck swinging, a brace where it stands; else hunting.
        /// </summary>
        private void Ride(
            Steer steer, Dictionary<string, object> me, Dictionary<string, object>? mark, Vec3 nowPos, ShipPose pose)
        {
            double lurch = pose.LurchWarning != 0.0 ? pose.LurchWarning : pose.Lurch;
            if (lurch != 0.0 && NearLowSide(me, nowPos, pose, lurch))
            {
                steer.Move = _footing.ClearHeading(nowPos, -ShipPose.LowSide(lurch), NoKeep, NoKeep);
                return;
            }

            if (pose.Lurch != 0.0 && !(bool)me["exhausted"])
            {
                steer.Buttons = InputFrame.Brace;
                steer.HoldFire = true;
                if (mark != null)
                {
                    Vec3 markPos = (Vec3)mark["pos"];
                    steer.Watch = new Vec2(markPos.X - nowPos.X, markPos.Z - nowPos.Z);
                }

                return;
            }

            Hunt(steer, me, mark, nowPos, pose);
        }

        /// <summary>
        /// Toward the next point on the route — round by the floor where a walk straight there
        /// would not get through (BotFloorWay) — round what stands in the way; false when there
        /// is no portal left to go through.
        /// </summary>
        private bool FollowRoute(Steer steer, Dictionary<string, object> me, Vec3 nowPos, ShipPose pose)
        {
            // The route is followed from where the bot's seen velocity has carried it: a
            // doorway is narrower than what the reaction lag would overshoot. Nearing a stair, from
            // where its walks have stepped it (BotStair.Nears): turning at the head, it is where it
            // turned to, not where the walk it turned from would have taken it (#543). Off the
            // foot of a stair there, it is off the stair, whatever the view still says.
            bool stairs = _seenTick >= 0 && _legs.Count != 0 && _legs[0].Ramp != WalkGraph.None;
            if (stairs && !_footing.Slides(pose))
            {
                Vec3 stepped = _reckoning.BySteps(me, _seenTick, nowPos);
                if (_stair.Nears(_legs[0], stepped))
                {
                    nowPos = stepped;
                }
            }

            int seenSurface = (int)me["surface"];
            int mySurface = seenSurface;
            int under = _surfaces.Under(nowPos, _rules.StepHeight);
            if (under != Surfaces.None)
            {
                mySurface = under;
            }

            int nowZone = _walkGraph.ZoneAt(nowPos, mySurface);
            Vec3[] waypoint = Waypoint(nowPos, mySurface, nowZone, pose);
            if (waypoint.Length == 0)
            {
                return false;
            }

            WalkGraph.Portal leg = _legs[0];
            Vec3 aim = _floorWay.Toward(nowPos, mySurface, leg, waypoint[0]);
            Vec2 wish = new Vec2(aim.X - nowPos.X, aim.Z - nowPos.Z).Normalized();

            // Down a stair the route does not take is into another zone, whose route is back up
            // it: on one — as it sees itself or reckons — with the way on back across it, off it
            // first by its end in the leg's zone.
            Vec2 onStair = _stair.Heading(leg, seenSurface, _edgeFrom);
            if (onStair != Vec2.Zero)
            {
                // Onto and along a narrow stair's middle, by where its walks have taken it (BotStair).
                steer.Move = onStair;
                steer.Heedless = true;
                return true;
            }

            int stair = _surfaces.IsRamp(seenSurface) ? seenSurface : mySurface;
            bool onItsOwn = leg.Ramp != WalkGraph.None && stair == _surfaces.RampSurface(leg.Ramp);
            if (_surfaces.IsRamp(stair) && !onItsOwn)
            {
                WalkGraph.Portal? off = _walkGraph.WayOff(stair, leg.FromZone);
                if (off != null && wish.Dot(off.Along) < 0.0)
                {
                    Vec3 past = _walkGraph.Toward(off, nowPos, stair);
                    wish = new Vec2(past.X - nowPos.X, past.Z - nowPos.Z).Normalized();
                }
            }

            steer.Move = _footing.ClearHeading(nowPos, wish, NoKeep, NoKeep);
            return true;
        }

        /// <summary>
        /// At a mark — round by the floor where a walk straight at it would not get there
        /// (BotFloorWay) — off by this think's heading error, looking at it, keeping to its own zone
        /// and surface — the one it reckons it stands on now — and the mark's.
        /// </summary>
        private void WalkAt(
            Steer steer, Dictionary<string, object> me, Dictionary<string, object>? mark, Vec3 now, ShipPose pose)
        {
            if (mark == null)
            {
                return;
            }

            Vec3 myPos = (Vec3)me["pos"];
            Vec3 markPos = (Vec3)mark["pos"];
            if (!mark.ContainsKey(BotView.Remembered))
            {
                Vec3 markVel = (Vec3)mark["vel"];
                double ahead = _lead * _profile.ReactionTicks * Ticks.SecondsPerTick;
                markPos += new Vec3(markVel.X, 0.0, markVel.Z) * ahead;
            }

            Vec3 at = _footing.Approach(myPos, markPos, pose);
            Vec3 goal = _floorWay.Toward(myPos, (int)me["surface"], null, at);
            Vec2 wish = new Vec2(goal.X - myPos.X, goal.Z - myPos.Z).Normalized().Rotated(_aimOffset);
            int on = _surfaces.Under(now, _rules.StepHeight);
            steer.Move = _footing.ClearHeading(
                myPos,
                wish,
                new[] { on == Surfaces.None ? (int)me["surface"] : on, BotTargeting.SurfaceOn(mark, Piece()) },
                new[] { ZoneOf(me), ZoneOf(mark) });
            steer.Watch = new Vec2(markPos.X - myPos.X, markPos.Z - myPos.Z).Rotated(_aimOffset);
        }

        /// <summary>
        /// Turns a steer's walk away from water and open edges within edge_margin_m,
        /// slow enough that a reaction late, then stopping, stays inside the margin, and lets
        /// go of a brace there: rooted, the bot could not step back from it. A walk whose own
        /// way is clear keeps it and is only edged sideways, away from them — between the
        /// open sides of a stair's head, say; a walk headed for one keeps nothing of itself
        /// toward any of them, so two either side of a stair do not cancel out. A heedless
        /// walk keeps off the water alone.
        /// </summary>
        private void KeepOffEdges(
            Steer steer, Dictionary<string, object> me, Dictionary<string, object>? mark, Vec3 nowPos, ShipPose pose)
        {
            if (!_edgesNear)
            {
                return;
            }

            int mySurface = (int)me["surface"];
            Vec2 stairAhead = _stair.Ahead(_legs, mySurface, nowPos, pose);
            bool heedDrops = !steer.Heedless;
            List<Vec2> dangers = _footing.Dangers(nowPos, mySurface, pose, mark, stairAhead, heedDrops);
            if (_edgeAlso != nowPos)
            {
                foreach (Vec2 danger in _footing.Dangers(_edgeAlso, mySurface, pose, mark, stairAhead, heedDrops))
                {
                    if (!dangers.Contains(danger))
                    {
                        dangers.Add(danger);
                    }
                }
            }

            Vec2 move = steer.Move;
            bool headed = false;
            if (move != Vec2.Zero)
            {
                Vec2 heading = move.Normalized();
                headed = _footing.DangerToward(nowPos, mySurface, pose, mark, stairAhead, heading, heedDrops);
                if (!headed && _edgeAlso != nowPos)
                {
                    headed = _footing.DangerToward(_edgeAlso, mySurface, pose, mark, stairAhead, heading, heedDrops);
                }

                Vec3 ahead = nowPos + (new Vec3(heading.X, 0.0, heading.Y) * _footing.Margin);
                if (!headed && _surfaces.Railed(nowPos, ahead, mySurface, _rules))
                {
                    // Into a railing the walk slides along it: its probe vouches for nothing past it.
                    foreach (Vec2 danger in dangers)
                    {
                        headed = headed || move.Dot(danger) > 0.0;
                    }
                }
            }

            if (dangers.Count == 0 && !headed)
            {
                return;
            }

            if (steer.Buttons == InputFrame.Brace)
            {
                steer.Buttons = 0;
                steer.HoldFire = false;
            }

            Vec2 away = BotFooting.Away(dangers);
            if (headed)
            {
                dangers.Add(move.Normalized());
                foreach (Vec2 danger in dangers)
                {
                    move -= danger * SimMath.Max(move.Dot(danger), 0.0);
                }

                away = BotFooting.Away(dangers);
            }
            else if (move != Vec2.Zero)
            {
                away -= move.Normalized() * away.Dot(move.Normalized());
            }

            move = (away + move).Normalized();
            Vec2 cleared = _footing.ClearHeading(nowPos, move, NoKeep, NoKeep);

            // Round a wall, if not toward more; edged into one, its own clear walk (by a side rail, #587).
            if (!headed && !cleared.IsEqualApprox(move))
            {
                cleared = steer.Move.Normalized();
            }

            if (!_footing.DangerToward(nowPos, mySurface, pose, mark, stairAhead, cleared, heedDrops))
            {
                move = cleared;
            }

            double reactionS = _profile.ReactionTicks * Ticks.SecondsPerTick;
            double top = _rules.WalkSpeed * _footing.SeatRules.Pace;
            double stopS = top / _rules.GroundFriction;
            double escapeSpeed = _footing.Margin / (reactionS + stopS);
            steer.Move = move.LimitLength(escapeSpeed / top);
        }

        /// <summary>
        /// A shove at whoever one would land on, its target first — weighed as things stood in
        /// its view, from where it looks now: a charge at a bracing one on the read, else a
        /// tap. Nothing while its view predates its last press, nor while it sees itself busy,
        /// nor, sparring, while it would send anyone at an edge (BotTargeting.Spares), nor, when it
        /// minds its back, while another seat could land one on it.
        /// </summary>
        private int Shove(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            Dictionary<string, object>? mark,
            int tick,
            ShipPose pose)
        {
            if ((_lastButtons & InputFrame.Shove) != 0 || (int)seen["tick"] <= _pressedAt)
            {
                return 0;
            }

            if ((int)me["action"] != (int)PlayerState.PlayerAction.Idle || (int)me["stagger"] > 0)
            {
                return 0;
            }

            Vec3 myPos = (Vec3)me["pos"];
            Dictionary<string, object>? victim = null;
            if (Lands(myPos, mark))
            {
                victim = mark;
            }
            else
            {
                foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
                {
                    if ((int)entry["seat"] != Seat && Lands(myPos, entry))
                    {
                        victim = entry;
                        break;
                    }
                }
            }

            if (victim == null)
            {
                return 0;
            }

            if (_pacing.Spar > 0.0
                && _targeting.Spares(seen, myPos, InputFrame.YawAngle(_look), victim, _pacing.Spar, pose, ShoveKnock()))
            {
                return 0;
            }

            if (_profile.MindsItsBack)
            {
                Dictionary<string, object>? threat = _targeting.Threat(seen, me);
                if (threat != null && (int)threat["seat"] != (int)victim["seat"])
                {
                    // Another could be winding up behind it: a shove thrown now leaves it open.
                    return 0;
                }
            }

            _pressedAt = tick;
            if (_pacing.Spar > 0.0)
            {
                _aimsUntil = tick + _windupTicks;
            }

            // Sparring, it never charges: a charge sends a body over a railing from metres off.
            bool charge = ((bool)victim["bracing"] && _readsCharge) || _props.StealsFrom(seen, victim);
            if (charge && _pacing.Spar == 0.0)
            {
                _chargeHeld = 1;
            }

            return InputFrame.Shove;
        }

        /// <summary>
        /// A charge under way: held until it is full, then let go — or let go at once once
        /// its view, caught up with the press, shows the press went unheeded.
        /// </summary>
        private int HoldCharge(Dictionary<string, object> seen, Dictionary<string, object> me)
        {
            bool unheeded = (int)seen["tick"] > _pressedAt && (int)me["action"] == (int)PlayerState.PlayerAction.Idle;
            if (_chargeHeld >= _chargeFullTicks || unheeded)
            {
                _chargeHeld = 0;
                return 0;
            }

            _chargeHeld += 1;
            return InputFrame.Shove;
        }

        /// <summary>
        /// Whether a shove from a point, where the bot looks, lands on the seat
        /// an entry describes as it was seen: up higher by reachUp, a swimmer's Undertow.
        /// </summary>
        private bool Lands(Vec3 from, Dictionary<string, object>? entry, double reachUp = 0.0)
        {
            if (entry == null || (bool)entry["out"] || entry.ContainsKey(BotView.Remembered))
            {
                return false;
            }

            Vec3 pos = (Vec3)entry["pos"];
            ShoveResolver.Candidate candidate = new ShoveResolver.Candidate(
                (int)entry["seat"], pos, _rules.BodyRadius, _rules.HeightAt(_surfaces, pos));
            return ShoveResolver.Lands(
                from,
                _rules.BodyRadius,
                Vec2.FromAngle(InputFrame.YawAngle(_look)),
                candidate,
                _rules.ShoveReach,
                _rules.ShoveConeDeg,
                _surfaces,
                _rules.StepHeight,
                reachUp);
        }

        /// <summary>
        /// Whether another seat within a body's width of touching a point has moved
        /// since the last think: a walk it holds back is a crowd, not a wall. One standing as
        /// still as the bot is jammed with it, and stepping aside is the way out for both.
        /// </summary>
        private bool Jostled(Dictionary<string, object> seen, Vec3 myPos)
        {
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
            {
                int seat = (int)entry["seat"];
                Vec3 pos = (Vec3)entry["pos"];
                if (seat != Seat
                    && !(bool)entry["out"]
                    && myPos.DistanceTo(pos) < _rules.BodyRadius * 4.0
                    && (!_othersAt.ContainsKey(seat) || Flat(pos, _othersAt[seat]) >= _rules.BodyRadius * 0.1))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a lurch gives the bot a reason to ride it: the side it puts down within
        /// ride_margin_m, or the deck swinging and stamina to brace with.
        /// </summary>
        private bool Rides(Dictionary<string, object> me, Vec3 nowPos, ShipPose pose)
        {
            double lurch = pose.LurchWarning != 0.0 ? pose.LurchWarning : pose.Lurch;
            if (lurch == 0.0)
            {
                return false;
            }

            return NearLowSide(me, nowPos, pose, lurch) || (pose.Lurch != 0.0 && !(bool)me["exhausted"]);
        }

        /// <summary>
        /// Whether walking ride_margin_m — and a body's radius — toward the side
        /// a lurch puts down meets the water or a drop, railed or not.
        /// </summary>
        private bool NearLowSide(Dictionary<string, object> me, Vec3 nowPos, ShipPose pose, double lurch)
        {
            double reach = _profile.RideMarginM + _rules.BodyRadius;
            return _footing.EdgeToward(nowPos, (int)me["surface"], ShipPose.LowSide(lurch), reach, pose, true)
                < double.PositiveInfinity;
        }

        /// <summary>
        /// Whether the deck, tilted past the grip angle, would carry the bot toward water or
        /// an open edge within its edge margin and its slide's reach (BotFooting.Slipping).
        /// </summary>
        private bool Slipping(
            Dictionary<string, object> me, Dictionary<string, object>? mark, Vec3 nowPos, ShipPose pose)
        {
            return _edgesNear && _footing.Slipping(nowPos, (Vec3)me["vel"], (int)me["surface"], pose, mark);
        }

        /// <summary>
        /// The next point on the way to the goal: past the portals already gone through, or
        /// by a fresh route when the bot has strayed off the one it had — not on the way round
        /// by the floor it follows to the next portal, through whatever zones that way crosses;
        /// none when there is no portal left to go through.
        /// </summary>
        private Vec3[] Waypoint(Vec3 myPos, int mySurface, int myZone, ShipPose pose)
        {
            while (_legs.Count != 0)
            {
                WalkGraph.Portal leg = _legs[0];
                bool onItsRamp = leg.Ramp != WalkGraph.None && mySurface == _surfaces.RampSurface(leg.Ramp);
                if (onItsRamp || myZone == leg.FromZone || _stair.AtHead(leg, myPos))
                {
                    break;
                }

                if (myZone == leg.ToZone)
                {
                    _legs.RemoveAt(0);
                    continue;
                }

                if (_floorWay.Holds(leg, myPos))
                {
                    break;
                }

                _legs = _walkGraph.Route(myPos, mySurface, _goal, pose, _wading);
                _replans += 1;
                break;
            }

            if (_legs.Count == 0)
            {
                return Array.Empty<Vec3>();
            }

            return new[] { _walkGraph.Toward(_legs[0], myPos, mySurface) };
        }

        /// <summary>
        /// Turns a steer's walk out of the path of a crate seen sliding at the bot, and
        /// lets go of a brace: rooted, it would be knocked down. Edges are kept after it.
        /// </summary>
        private void OutOfCargo(Steer steer, Dictionary<string, object> seen, Vec3 nowPos, ShipPose pose)
        {
            Vec2 dodge = _dodge.WayOut(seen, nowPos, pose, _surfaces);
            if (dodge == Vec2.Zero)
            {
                return;
            }

            if (steer.Buttons == InputFrame.Brace)
            {
                steer.Buttons = 0;
                steer.HoldFire = false;
            }

            steer.Move = dodge;
        }

        /// <summary>
        /// Turns the look toward a heading by at most the profile's turn rate in one
        /// tick; no heading keeps it.
        /// </summary>
        private void TurnToward(Vec2 heading)
        {
            if (heading == Vec2.Zero)
            {
                return;
            }

            int most = SimMath.RoundToInt(
                _profile.TurnRateDeg / 360.0 * InputFrame.YawSteps * Ticks.SecondsPerTick);
            int turn = SimMath.PosMod(InputFrame.QuantizeYaw(heading.Angle()) - _look, InputFrame.YawSteps);
            if (turn * 2 > InputFrame.YawSteps)
            {
                turn -= InputFrame.YawSteps;
            }

            _look = SimMath.PosMod(_look + SimMath.Clamp(turn, -most, most), InputFrame.YawSteps);
        }

        /// <summary>The walk graph's zone for the seat an entry describes; WalkGraph.None for none.</summary>
        private int ZoneOf(Dictionary<string, object>? entry)
        {
            if (entry == null)
            {
                return WalkGraph.None;
            }

            return _walkGraph.ZoneAt((Vec3)entry["pos"], BotTargeting.SurfaceOn(entry, Piece()));
        }

        /// <summary>The piece of her its floors are of now.</summary>
        private int Piece()
        {
            return _up / Faces.UpCount;
        }

        private static double Flat(Vec3 a, Vec3 b)
        {
            return new Vec2(a.X - b.X, a.Z - b.Z).Length();
        }
    }
}
