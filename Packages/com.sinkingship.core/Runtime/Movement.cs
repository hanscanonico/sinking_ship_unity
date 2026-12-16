using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// How bodies move (D8), one tick's steps of it as MatchSim calls them in §4's order:
    /// walking, friction and gravity as velocity; the move itself, met by blockers,
    /// railings and the other bodies; what each body stands on after it; and in the sea,
    /// how a swimmer floats, rests on a bottom, ducks under a ceiling and climbs out. What
    /// stands where it asks Surfaces (D6, D13); a railing a vault damages, Hazards. The
    /// stamina, the shoves and the cold stay MatchSim's.
    ///
    /// Bodies push bodies (§6): their circles separate, and two meeting part along the line
    /// between them as bodies of one mass do, with body_restitution of the speed they met
    /// at — a fast body hands over part of its speed to the one it hits. A staggered body
    /// running into one still on its feet at body_impact_speed or more bowls it over:
    /// shoving into a crowd is a bowling ball.
    ///
    /// A tick moves its bodies on whichever of her faces are floors then (SH32, §5b.3): the
    /// match stands in the frame of the axis Faces finds up — every body's points turned
    /// into it for the tick, its heights along that up, its plane that of the floors — and
    /// a body is upright to the world on any face. A floor tilted past a body's stand limit
    /// (SeatRules) is in the band where it does not walk: braced, it holds where it is, up
    /// to brace_holds_to; else it slides down it into the corner and rests there, free to
    /// move along the corner, never away from it.
    ///
    /// Once she has broken (SH33) a Movement moves the bodies on one piece of her (Pieces):
    /// in the frame of that piece's own faces, its points in that piece's space.
    ///
    /// Moving water moves bodies in it (Currents, #616): a swimmer swims relative to the
    /// water, and a wader is pushed by it, the more the deeper, and swept off its feet into
    /// the water once its depth times the current's speed reaches topple_hv (Swept). Water
    /// falling through a hole in a floor knocks a body under it off its feet, and dunks a
    /// swimmer and throws it outward; air going free out of a pocket blows a swimmer by its
    /// way out clear (Falls, #631).
    ///
    /// A ghost's Movement (GhostWalk, #655) moves one body that is in no match by the same
    /// steps: water neither slows nor grips it less, no slope pulls it downhill, and it holds
    /// to a crate or a railing as to a wall — it shoves, slams, vaults and damages nothing — so
    /// it needs no Hazards.
    ///
    /// The Godot game reads the grid's cell from its data wherever it makes a grid; here the
    /// match's index rules are handed in as it is made (MatchConfig.Grid).
    /// </summary>
    public sealed class Movement
    {
        /// <summary>
        /// How many times a tick's contacts are resolved, at most. In one pass each contact
        /// is met where the body stood before it, so a body pushed two ways — into a corner,
        /// between a doorway's jambs, against a wall by a crowd — can end inside one wall or
        /// slip through a gap narrower than itself. Four passes settle a body wedged between
        /// two walls and another body; they stop as soon as nothing moves. A body they leave
        /// pressed into walls or railings by more than it gives had no room where it went
        /// (Unsqueeze).
        /// </summary>
        public const int ContactPasses = 4;

        /// <summary>
        /// How far one pass of Bodies may push a body before the pairs it took from the grid
        /// at its start may miss one (Pairs): a pair it skipped was more than four of these
        /// farther apart than touching then, and once it has pushed any body this far it scans
        /// every pair left instead, so such a pair ends it at least two of these out of touch.
        /// </summary>
        public const double CrowdDrift = 0.1;

        /// <summary>
        /// How far over its feet a body in the air steps (Blockers): nothing but a hair, so a
        /// deck it stood on — its height a 64-bit float, its feet a 32-bit one in the Godot
        /// game — is under it.
        /// </summary>
        public const double AirStep = 0.001;

        /// <summary>
        /// A little more than a float32's relative step (2^-23): taken off a value, at least
        /// one float32 step down from it (Ceilings).
        /// </summary>
        public const double Float32Step = 1.2e-7;

        private readonly BrawlRules _rules;
        private readonly Hazards? _hazards;
        private readonly Faces _faces;
        private readonly IndexRules _grid;

        /// <summary>The piece of her whose bodies it moves: 0, the whole ship, until she breaks.</summary>
        private readonly int _piece;

        /// <summary>The Surfaces of the frame the tick stands in.</summary>
        private Surfaces _surfaces;

        /// <summary>
        /// The bodies of the piece on a grid of the frame the tick stands in (SpatialIndex),
        /// each numbered by its place in the list last put on it; and that frame.
        /// </summary>
        private SpatialIndex _crowd;
        private int _crowdUp = (int)Faces.Up.Deck;
        private readonly int _climbTicks;
        private readonly int _staggerTicks;
        private readonly int _creditWindowTicks;

        /// <summary>
        /// The currents of the piece (Currents), or null for none; the piece's own pose the
        /// tick stands under, and the frame it stands in (Face).
        /// </summary>
        private readonly Currents? _currents;
        private ShipPose? _piecePose;
        private int _up = (int)Faces.Up.Deck;

        /// <summary>
        /// Per seat, the current forces found where it was this tick, x/z in the tick's frame:
        /// none for a body out of the water, in the air, climbing or frozen.
        /// </summary>
        private readonly List<Vec2> _flowing = new List<Vec2>();

        /// <summary>
        /// The pours and blasts of the piece (Falls), or null for none; the tick it stands at;
        /// and per seat, 1 where a pour knocked it off its feet this tick.
        /// </summary>
        private readonly Falls? _falls;
        private int _tick = 0;
        private readonly List<byte> _knocked = new List<byte>();

        /// <summary>
        /// Per seat, its rules as the tick's forces read them (SeatRules): what its pace adds to
        /// the speed that vaults it over a railing, and its slide tackle (the Rust game's ADR 0109).
        /// </summary>
        private readonly List<SeatRules> _seatRules = new List<SeatRules>();

        /// <summary>Whether the bodies it moves are a ghost's (GhostWalk): set once, as it is made.</summary>
        public bool Ghost = false;

        public Movement(
            BrawlRules rules,
            Faces faces,
            Hazards? hazards,
            IndexRules grid,
            int piece = 0,
            Currents? currents = null,
            Falls? falls = null)
        {
            _rules = rules;
            _currents = currents;
            _falls = falls;
            _faces = faces;
            _grid = grid;
            _piece = piece;
            _surfaces = faces.Surfaces((int)Faces.Up.Deck);
            _crowd = CrowdIn((int)Faces.Up.Deck);
            _hazards = hazards;
            _climbTicks = Ticks.FromSeconds(rules.ClimbTime);
            _staggerTicks = Ticks.FromSeconds(rules.Stagger);
            _creditWindowTicks = Ticks.FromSeconds(rules.CreditWindow);
        }

        /// <summary>
        /// Stands a state's match on the faces of its piece that are floors under a pose — the
        /// piece's — for a tick: in the frame Faces finds up, the points of every seat on the
        /// piece turned into it — a body standing as it turns to another loses its footing, its
        /// fall measured from there, and a climb lets go. Returns the pose as that frame reads
        /// it.
        /// </summary>
        public ShipPose Face(MatchState state, ShipPose pose, int tick, List<SimEvent> events)
        {
            int was = state.Up[_piece];
            int up = _faces.UpAt(pose, was);
            ShipPose framed = _faces.Framed(pose, up);
            _surfaces = _faces.Surfaces(up, framed);
            if (up != (int)Faces.Up.Deck)
            {
                _surfaces.Honour(framed);
            }

            if (up != _crowdUp)
            {
                _crowd = CrowdIn(up);
                _crowdUp = up;
            }

            bool turned = up != was;
            Vec3 middle = Faces.Axis(was) * _rules.BodyHeight * 0.5;
            foreach (PlayerState player in state.Seats)
            {
                if (player.Piece != _piece)
                {
                    continue;
                }

                bool reseated = turned && !player.IsOut();
                if (reseated)
                {
                    player.Pos += middle;
                }

                if (up != (int)Faces.Up.Deck)
                {
                    Faces.Into(player, up);
                }

                if (reseated)
                {
                    Reseat(player, tick, events);
                }
            }

            state.Up[_piece] = up;
            _piecePose = pose;
            _up = up;
            _tick = tick;
            return framed;
        }

        /// <summary>
        /// The points of every seat on its piece back from the tick's frame into the piece's
        /// space, as a snapshot keeps them (D5).
        /// </summary>
        public void Unface(MatchState state)
        {
            int up = state.Up[_piece];
            if (up == (int)Faces.Up.Deck)
            {
                return;
            }

            foreach (PlayerState player in state.Seats)
            {
                if (player.Piece == _piece)
                {
                    Faces.OutOf(player, up);
                }
            }
        }

        /// <summary>The Surfaces of the frame the tick stands in: what every rule of the tick asks.</summary>
        public Surfaces Surfaces()
        {
            return _surfaces;
        }

        /// <summary>
        /// How tall a player is where it is now, in the frame the tick stands in
        /// (BrawlRules.HeightAt): crawl_height in a crawl space, body_height anywhere else.
        /// </summary>
        public double HeightOf(PlayerState player)
        {
            return _rules.HeightAt(_surfaces, player.Pos);
        }

        /// <summary>A grid for bodies over the layout of a frame, of the data's cells.</summary>
        private SpatialIndex CrowdIn(int up)
        {
            Rect2 bounds = SpatialIndex.BoundsOf(_faces.Layout(up));
            return new SpatialIndex(bounds, _grid.BodyCell);
        }

        /// <summary>
        /// The seats of live whose circles a body's at any of the points (x/z) could reach
        /// across reach, in seat order: every one that comes that near, and some a little
        /// farther, off the grid — who a shove from there could land on.
        /// </summary>
        public List<PlayerState> Around(List<PlayerState> live, List<Vec2> points, double reach)
        {
            Gather(live);
            byte[] marked = new byte[live.Count];
            Vec2 grow = Vec2.One * (_rules.BodyRadius + reach + CrowdDrift);
            foreach (Vec2 point in points)
            {
                foreach (int index in _crowd.Near(new Rect2(point - grow, grow * 2.0)))
                {
                    marked[index] = 1;
                }
            }

            List<PlayerState> found = new List<PlayerState>();
            for (int index = 0; index < live.Count; index++)
            {
                if (marked[index] == 1)
                {
                    found.Add(live[index]);
                }
            }

            return found;
        }

        /// <summary>
        /// Puts bodies on the grid, each the square its circle fits in, numbered by its place in
        /// the list.
        /// </summary>
        private void Gather(List<PlayerState> bodies)
        {
            _crowd.Clear();
            Vec2 half = Vec2.One * _rules.BodyRadius;
            for (int index = 0; index < bodies.Count; index++)
            {
                Vec2 at = new Vec2(bodies[index].Pos.X, bodies[index].Pos.Z);
                _crowd.Insert(index, new Rect2(at - half, half * 2.0));
            }
        }

        /// <summary>
        /// A player in a frame new to it, its Pos the middle of its body: upright again about
        /// that middle, its feet on the highest face within half its height under it, or
        /// hanging that far under it. What it stood on is gone from under it, so a body
        /// standing comes down from there, and a climber lets go.
        /// </summary>
        private void Reseat(PlayerState player, int tick, List<SimEvent> events)
        {
            Vec3 middle = player.Pos;
            player.Pos = player.Pos.WithY(player.Pos.Y - (_rules.BodyHeight * 0.5));
            int under = _surfaces.Landing(middle);
            if (under != Core.Surfaces.None)
            {
                player.Pos = player.Pos.WithY(SimMath.Max(player.Pos.Y, _surfaces.HeightAt(under, middle)));
            }

            player.Surface = Core.Surfaces.None;
            player.ClimbLeft = 0;
            player.Hang = 0;
            if (player.Body == PlayerState.PlayerBody.Grounded)
            {
                player.Body = PlayerState.PlayerBody.Airborne;
                player.Jumped = false;
                events.Add(SimEvent.Fell(tick, player.Seat));
            }

            if (player.Body == PlayerState.PlayerBody.Airborne)
            {
                player.FallFrom = player.Pos.Y;
            }
        }

        /// <summary>
        /// Walking, friction and gravity, as velocity, each body by its own rules: its seat's of
        /// rulesBySeat, indexed by seat (SeatRules). Gravity is the world's, turned into ship
        /// space by the pose; a grounded body feels its downhill part only once it has lost its
        /// grip — staggered, or idle on a deck steeper than its grip angle. On a floor tilted
        /// past its stand limit it does not walk — both angles lower for a body standing in
        /// water (BrawlRules.WetAngle): a brace holds where it is up to brace_holds_to, the
        /// same for everyone, and a body that does not brace slides into the corner and walks
        /// only along it (Slid). Wading slows a walk, the more the deeper (WadeSpeed), crawling
        /// to crawl_speed, and what a body holds to its walk cap (#273); the current there
        /// pushes a wader's walk by current_wade_share of it in water wade_depth deep, less in
        /// shallower (Currents). A pour landing on a grounded body pour_topple or harder
        /// staggers it fall_stagger_per_m for every metre it fell, and knocks it into water
        /// deep enough to swim (Swept). Swimming is Swim's. A body frozen in a hit-stop feels
        /// none of it, and its stagger waits; one hanging by a hold neither (Hang). Holding Grab
        /// in the band, up to the brace's hold, a body scrambles rather than slides
        /// (ScramblePace, the Rust game's ADR 0106).
        /// </summary>
        public void Forces(List<PlayerState> live, ShipPose poseNow, List<SeatRules> rulesBySeat)
        {
            double dt = Ticks.SecondsPerTick;
            Vec3 gravity = poseNow.ShipGravity(_rules.Gravity);
            Vec2 downhill = new Vec2(gravity.X, gravity.Z) * dt;
            double slope = poseNow.SlopeDeg();
            bool holds = slope <= _rules.BraceHoldsTo;
            _seatRules.Clear();
            _seatRules.AddRange(rulesBySeat);
            foreach (PlayerState player in live)
            {
                while (player.Seat >= _flowing.Count)
                {
                    _flowing.Add(Vec2.Zero);
                    _knocked.Add(0);
                }

                _flowing[player.Seat] = Vec2.Zero;
                _knocked[player.Seat] = 0;
                player.Scrambling = false;
                if (player.IsFrozen() || player.IsHanging())
                {
                    continue;
                }

                double pace = rulesBySeat[player.Seat].Pace;
                if (player.Body == PlayerState.PlayerBody.Airborne)
                {
                    // Held as Godot holds a falling body's speed: see Move.
                    player.Vel = (player.Vel + (gravity.Held() * SimMath.RoundToSingle(dt)).Held()).Held();
                    SteerInAir(player, pace);
                    continue;
                }

                if (player.Body == PlayerState.PlayerBody.Swimming)
                {
                    Swim(player, poseNow, rulesBySeat[player.Seat].SwimPace);
                    continue;
                }

                Falls.Hit? poured = Pour(player);
                if (poured != null && poured.Force >= _rules.PourTopple)
                {
                    int down = Ticks.FromSeconds(poured.Drop * _rules.FallStaggerPerM);
                    player.StaggerTicks = SimMath.Max(player.StaggerTicks, down);
                    _knocked[player.Seat] = 1;
                }

                SeatRules mine = rulesBySeat[player.Seat];
                Vec2 planar = new Vec2(player.Vel.X, player.Vel.Z);
                // Every pace of its own, and how fast it reaches and turns it, at its pace (Sprint,
                // the Rust game's ADR 0109): a charge's walk is not, nor a scramble's climb.
                Vec2 wish = player.LastMove.ToVec2() / InputFrame.AxisMax * _rules.WalkSpeed * pace;
                if (player.Action == PlayerState.PlayerAction.Charge)
                {
                    wish = wish.LimitLength(_rules.ChargeWalk);
                }
                else if (player.Bracing)
                {
                    wish = Vec2.Zero;
                }

                Vec2 push = Vec2.Zero;
                double depth = 0.0;
                if (!Ghost && _surfaces.Wet(player.Pos, poseNow))
                {
                    depth = SeaOver(player.Surface, player.Pos, poseNow);
                    wish = wish.LimitLength(WadeSpeed(depth) * pace);
                    Vec2 flowing = Current(player);
                    if (depth > 0.0 && flowing != Vec2.Zero)
                    {
                        _flowing[player.Seat] = flowing;
                        push = flowing * SimMath.Min(depth / _rules.WadeDepth, 1.0) * _rules.CurrentWadeShare;
                    }
                }

                if (HeightOf(player) < _rules.BodyHeight)
                {
                    wish = wish.LimitLength(_rules.CrawlSpeed * pace);
                }

                wish = wish.LimitLength(mine.WalkCap * pace);
                // A brace is rooted: the deck past the grip angle does not pull it. Standing in
                // water, a body grips less (BrawlRules.WetAngle). A ghost is never pulled: it
                // stands and walks on any slope as on a level deck.
                double grip = _rules.WetAngle(mine.GripAngleDeg, depth);
                bool pulled = !Ghost && slope > grip && !(player.Bracing && holds);
                if (player.IsStaggered())
                {
                    // Knocked down under a pour, the water washes it out from under it, as it throws
                    // a swimmer (Swim): never left lying in the cascade for as long as it falls.
                    Vec2 washed = Vec2.Zero;
                    if (_knocked[player.Seat] == 1)
                    {
                        washed = poured!.Out * poured.Speed * _rules.CurrentWadeShare;
                    }

                    planar = (planar + downhill).MoveToward(washed, _rules.StaggerFriction * dt);
                    player.StaggerTicks -= 1;
                }
                else if (wish == Vec2.Zero && pulled)
                {
                    planar = (planar + downhill).MoveToward(Vec2.Zero, _rules.SlideFriction * dt);
                }
                else if (slope > _rules.WetAngle(mine.StandLimitDeg, depth) && pulled)
                {
                    double stand = _rules.WetAngle(mine.StandLimitDeg, depth);
                    double climb = ScramblePace(player, slope, stand, depth);
                    if (climb >= 0.0)
                    {
                        // On hands and feet the way it walks, held from sliding (ADR 0106).
                        Vec2 pressed = player.LastMove.ToVec2() / InputFrame.AxisMax;
                        Vec2 toward = wish.Normalized() * (climb * SimMath.Min(pressed.Length(), 1.0));
                        planar = planar.MoveToward(toward, _rules.GroundAccel * dt);
                        player.Scrambling = true;
                    }
                    else
                    {
                        planar = Slid(planar, wish, downhill, pace);
                    }
                }
                else
                {
                    if (pulled)
                    {
                        planar += downhill;
                    }

                    double rate = wish != Vec2.Zero ? _rules.GroundAccel * pace : _rules.GroundFriction;
                    planar = planar.MoveToward(wish + push, rate * dt);
                    // The shove is spent once the body moves as its own input says; until then
                    // a slide that outlasts the stagger is still the shover's.
                    if (planar == wish + push)
                    {
                        player.ForgetHit();
                    }
                }

                player.Vel = new Vec3(planar.X, player.Vel.Y, planar.Y);
            }
        }

        /// <summary>
        /// The pace a player holding Grab scrambles at on a face tilted slope past its stand limit
        /// stand (the Rust game's ADR 0106): scramble_pace_low there to scramble_pace_high at the
        /// brace's hold, both as wet as the floor; -1 past the hold, with no stamina, without
        /// Grab held, and where the rules play no scrambling.
        /// </summary>
        private double ScramblePace(PlayerState player, double slope, double stand, double depth)
        {
            double hold = _rules.WetAngle(_rules.BraceHoldsTo, depth);
            if (!_rules.ScrambleAndHang
                || (player.LastButtons & InputFrame.Grab) == 0
                || player.Exhausted
                || player.Stamina <= 0.0
                || slope > hold)
            {
                return -1.0;
            }

            double steep = hold > stand ? SimMath.Clamp((slope - stand) / (hold - stand), 0.0, 1.0) : 1.0;
            return SimMath.Lerp(_rules.ScramblePaceLow, _rules.ScramblePaceHigh, steep);
        }

        /// <summary>
        /// A body's velocity on a floor in the band, slid on down downhill — this tick's pull —
        /// against slide_friction, and turned across the slope toward the share of wish that
        /// runs along it: it walks along the corner it slides into, never up away from it, as
        /// quickly as its pace has it.
        /// </summary>
        private Vec2 Slid(Vec2 planar, Vec2 wish, Vec2 downhill, double pace)
        {
            double dt = Ticks.SecondsPerTick;
            Vec2 down = downhill.Normalized();
            double sliding = planar.Dot(down);
            Vec2 across = planar - (down * sliding);
            Vec2 along = wish - (down * wish.Dot(down));
            sliding = SimMath.MoveToward(sliding + downhill.Length(), 0.0, _rules.SlideFriction * dt);
            across = across.MoveToward(along, _rules.GroundAccel * pace * dt);
            return across + (down * sliding);
        }

        /// <summary>
        /// The speed a jump so high leaves the ground at, gravity pulling fall down the frame it
        /// rises in: the take-off whose apex, stepped tick by tick as Forces and Move step it,
        /// is that height — v² − g·dt·v − 2·g·h = 0.
        /// </summary>
        public static double TakeOff(double fall, double height)
        {
            double drop = fall * Ticks.SecondsPerTick;
            return (drop + SimMath.Sqrt((drop * drop) + (8.0 * fall * height))) * 0.5;
        }

        /// <summary>
        /// Whether a player may leave the ground in a jump under a pose: on its feet, gravity
        /// pulling down the frame, and standing — a crawler never jumps.
        /// </summary>
        public bool CanLeap(PlayerState player, ShipPose poseNow)
        {
            return player.Body == PlayerState.PlayerBody.Grounded
                && poseNow.ShipGravity(_rules.Gravity).Y < 0.0
                && HeightOf(player) >= _rules.BodyHeight;
        }

        /// <summary>
        /// A player leaves the ground in a jump so high under a pose: the take-off speed up the
        /// frame whose apex is that height (TakeOff); along the world's up, gravity's own way
        /// back, it carries the share across the face that goes with it.
        /// </summary>
        public void Leap(PlayerState player, ShipPose poseNow, double height)
        {
            Vec3 gravity = poseNow.ShipGravity(_rules.Gravity);
            double rise = TakeOff(-gravity.Y, height);
            player.Vel += new Vec3(gravity.X * rise / gravity.Y, 0.0, gravity.Z * rise / gravity.Y);
            player.Vel = player.Vel.WithY(rise);
            player.Body = PlayerState.PlayerBody.Airborne;
            player.Surface = Core.Surfaces.None;
            player.FallFrom = player.Pos.Y;
            player.Jumped = true;
        }

        /// <summary>
        /// A jumper steers toward its input at air_control of ground_accel, and keeps its speed
        /// when it gives none; a fall, a vault or a jumper staggered by a shove flies where it
        /// was sent. Both at its pace (Sprint).
        /// </summary>
        private void SteerInAir(PlayerState player, double pace)
        {
            if (!player.Jumped || player.IsStaggered() || player.LastMove == Vec2i.Zero)
            {
                return;
            }

            Vec2 wish = player.LastMove.ToVec2() / InputFrame.AxisMax * _rules.WalkSpeed * pace;
            double rate = _rules.GroundAccel * pace * _rules.AirControl * Ticks.SecondsPerTick;
            Vec2 planar = new Vec2(player.Vel.X, player.Vel.Z).MoveToward(wish, rate);
            player.Vel = new Vec3(planar.X, player.Vel.Y, planar.Y);
        }

        /// <summary>The seats of live that move as bodies do: all but the climbers and those hanging by a hold.</summary>
        private List<PlayerState> MovingSeats(List<PlayerState> live)
        {
            List<PlayerState> moving = new List<PlayerState>();
            foreach (PlayerState player in live)
            {
                if (!player.IsClimbing() && !player.IsHanging())
                {
                    moving.Add(player);
                }
            }

            return moving;
        }

        /// <summary>
        /// Integration, then contacts: blockers, then railings, then bodies pushing each other
        /// apart and parting pair by pair in seat order (Bodies), pass after pass until nothing
        /// moves. Walls and rails have the last word — the last pass stops before bodies push —
        /// so a crowd may end a tick pressed together, never inside a wall: a body they cannot
        /// both hold out, squeezed between them, goes back to where its step began (Unsqueeze).
        /// A climber is where its climb has it, and takes no part. A tick in which any body moves
        /// past fast_radii of its radius, any way, falls too, goes fine (the Rust game's ADR 0110):
        /// steps of fine_step of a radius, each meeting ceilings and the ground from its own start
        /// as a tick does. Returns each seat's feet height before it moved — in a fine tick, before
        /// its last step — by seat of the state.
        /// </summary>
        public double[] Move(
            MatchState state, List<PlayerState> liveSeats, ShipPose poseNow, int tick, List<SimEvent> events)
        {
            List<PlayerState> live = MovingSeats(liveSeats);
            double[] feetBefore = new double[state.Seats.Count];
            Vec2[] cameFrom = new Vec2[state.Seats.Count];
            // A body that would cross more than its own radius in one move could land past a
            // thin wall's middle and be pushed out of its far side — two shovers on one
            // staggered body reach twice the restagger knockback, two-thirds of a metre a tick.
            // So the tick's move is cut into as many equal steps as the fastest body needs to
            // cross at most its radius in each, every step met by the contacts; at walking and
            // single-shove speeds it is one step, the move exactly as it always was.
            int steps = 1;
            double fastest = 0.0;
            foreach (PlayerState player in live)
            {
                feetBefore[player.Seat] = player.Pos.Y;
                cameFrom[player.Seat] = new Vec2(player.Pos.X, player.Pos.Z);
                double reach = new Vec2(player.Vel.X, player.Vel.Z).Length() * Ticks.SecondsPerTick;
                steps = SimMath.Max(steps, SimMath.CeilToInt(reach / _rules.BodyRadius));
                fastest = SimMath.Max(fastest, player.Vel.Length() * Ticks.SecondsPerTick);
            }

            // A move past fast_radii of a radius, any way, falls too, could cross a thin wall's
            // top, a deck's edge or a box's corner inside one tick: each step is then fine_step
            // of a radius and meets walls at its own feet, stops a head and lands as a tick does.
            double radius = _rules.BodyRadius;
            bool fine = fastest > radius * _rules.FastRadii;
            if (fine)
            {
                steps = SimMath.CeilToInt(fastest / (radius * _rules.FineStep));
            }

            double dt = Ticks.SecondsPerTick / steps;
            // Where each body last met no blocker, and no railing: nothing that holds a body
            // moves while bodies do, and a railing only breaks, so a body still there meets
            // nothing again and is not asked.
            Dictionary<int, Vec3> clearOfBlockers = new Dictionary<int, Vec3>();
            Dictionary<int, Vec3> clearOfRailings = new Dictionary<int, Vec3>();
            Vec3[] steppedFrom = new Vec3[live.Count];
            for (int step = 0; step < steps; step++)
            {
                for (int index = 0; index < live.Count; index++)
                {
                    steppedFrom[index] = live[index].Pos;
                    if (fine)
                    {
                        feetBefore[live[index].Seat] = live[index].Pos.Y;
                    }

                    if (live[index].Body == PlayerState.PlayerBody.Airborne
                        || live[index].Body == PlayerState.PlayerBody.Swimming)
                    {
                        // A body in the air is moved as Godot's 32-bit vectors move it (Held, and
                        // in Forces): a fall that ends level with a deck to the last digit — eight
                        // ticks from under the steamer's deck head — lands on the tick the floats
                        // say (MatchSimGoldens). A swimmer too (Swim, ComeToRest): one lifted off
                        // its rest stands, a tick on, at the very height ComeToRest still puts it
                        // back from, and the float says which side of it (test_swimming).
                        live[index].Pos =
                            (live[index].Pos + (live[index].Vel * SimMath.RoundToSingle(dt)).Held()).Held();
                    }
                    else
                    {
                        live[index].Pos += live[index].Vel * dt;
                    }
                }

                for (int contactPass = 0; contactPass < ContactPasses; contactPass++)
                {
                    bool held = Blockers(state, live, feetBefore, poseNow, tick, clearOfBlockers);
                    held = Railings(state, live, poseNow, tick, events, cameFrom, clearOfRailings) || held;
                    if (contactPass == ContactPasses - 1)
                    {
                        break;
                    }

                    if (!Bodies(live, tick, events) && !held)
                    {
                        break;
                    }
                }

                for (int index = 0; index < live.Count; index++)
                {
                    PlayerState player = live[index];
                    if (!StillAt(clearOfBlockers, player) || !StillAt(clearOfRailings, player))
                    {
                        Unsqueeze(player, steppedFrom[index], feetBefore, poseNow, cameFrom);
                    }
                }

                if (fine)
                {
                    Ceilings(live, feetBefore);
                    Ground(live, tick, events, feetBefore);
                }
            }

            Ceilings(live, feetBefore);
            return feetBefore;
        }

        /// <summary>Whether a player still stands where clear last found it held by nothing.</summary>
        private static bool StillAt(Dictionary<int, Vec3> clear, PlayerState player)
        {
            return clear.TryGetValue(player.Seat, out Vec3 at) && at == player.Pos;
        }

        /// <summary>
        /// A player where its step's contacts have left it, its step begun at from: squeezed
        /// there — pressed between walls and railings into less room than its width by more
        /// than it gives (body_give), held out of one into the other in a gap narrower than
        /// itself (#591) — it had no room there, so it goes back in the deck plane to from and
        /// stops, its speed spent against them. Where it began its step squeezed as well, it
        /// stays where it was left.
        /// </summary>
        private void Unsqueeze(PlayerState player, Vec3 from, double[] feetBefore, ShipPose poseNow, Vec2[] cameFrom)
        {
            if (!Squeezed(player, player.Pos, feetBefore, poseNow, cameFrom))
            {
                return;
            }

            if (Squeezed(player, from, feetBefore, poseNow, cameFrom))
            {
                return;
            }

            player.Pos = new Vec3(from.X, player.Pos.Y, from.Z);
            player.Vel = new Vec3(0.0, player.Vel.Y, 0.0);
        }

        /// <summary>
        /// Whether a player with its centre at a point is squeezed (Unsqueeze): the blockers and
        /// railings Blockers and Railings meet it by there — never a railing it goes over at
        /// vault_speed or more — leave it less room than its width by more than body_give: one
        /// of them pressing that far into it, or two from opposite sides together.
        /// </summary>
        private bool Squeezed(PlayerState player, Vec3 at, double[] feetBefore, ShipPose poseNow, Vec2[] cameFrom)
        {
            Vec3 feet = new Vec3(at.X, feetBefore[player.Seat], at.Z);
            List<Surfaces.Contact> pressing = HeldBy(player, feet, poseNow);
            Vec2 planar = new Vec2(player.Vel.X, player.Vel.Z);
            foreach (Surfaces.Contact contact in RailedBy(player, at, cameFrom[player.Seat]))
            {
                if (-planar.Dot(contact.Normal) < VaultOf(player.Seat))
                {
                    pressing.Add(contact);
                }
            }

            for (int first = 0; first < pressing.Count; first++)
            {
                double depth = pressing[first].Depth;
                if (depth > _rules.BodyGive)
                {
                    return true;
                }

                for (int second = first + 1; second < pressing.Count; second++)
                {
                    Surfaces.Contact other = pressing[second];
                    if (other.Normal.Dot(pressing[first].Normal) < 0.0 && depth + other.Depth > _rules.BodyGive)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// A rising body stops with its head — at its height there (HeightOf) — against the
        /// lowest underside over it — a deck, a stair, a lintel — and loses its upward speed.
        /// It is looked for from where the feet stood before this tick's move, so a fast rise
        /// cannot pass through a deck. In the Godot game the feet are a float32 that may round
        /// up past highest, leaving the head a hair inside the underside: the next tick would
        /// hold the body as in that deck or slab and throw it out past its nearest edge, through
        /// every wall between. So they go down a float32 step until the head is clear. The feet
        /// are held here as Godot holds them (Held): the height a body hangs at under a deck
        /// says which tick it lands on — from 0.8 m under the steamer's it falls to her deck in
        /// eight ticks to the last digit, and MatchSimGoldens has it down in the eighth.
        /// </summary>
        private void Ceilings(List<PlayerState> live, double[] feetBefore)
        {
            foreach (PlayerState player in live)
            {
                if (player.Body != PlayerState.PlayerBody.Airborne || player.Vel.Y <= 0.0)
                {
                    continue;
                }

                Vec3 feet = new Vec3(player.Pos.X, feetBefore[player.Seat], player.Pos.Z);
                double highest = _surfaces.Ceiling(feet, _rules.StepHeight) - HeightOf(player);
                if (player.Pos.Y > highest)
                {
                    player.Pos = player.Pos.WithY(highest).Held();
                    while (player.Pos.Y > highest)
                    {
                        player.Pos = player.Pos.WithY(
                            player.Pos.Y - (SimMath.Max(SimMath.Abs(highest), 1.0) * Float32Step)).Held();
                    }

                    player.Vel = player.Vel.WithY(0.0);
                }
            }
        }

        /// <summary>
        /// Whatever stops a body — a blocker, a wall, a deck edge too high to step onto —
        /// pushes it back out in the deck plane and takes the velocity into it. It is met at
        /// the height the feet stood at before this tick's move, so a fall lands on a deck
        /// in Ground rather than being pushed off its edge. A body in the air steps onto
        /// nothing (AirStep): an edge over its feet holds it off from outside, rather than
        /// letting its middle in over the edge and pushing it back out a tick later (#472). A
        /// swimmer steps as a swimmer does (SwimStep). A body on its feet ducks under
        /// whatever it has a floor to crawl under (Surfaces.ObstacleContacts), and crawls there
        /// (HeightOf); a body off them is held by what its height there meets. A crate is
        /// held to as a wall is, unless the body slams into it (Hazards.Slams): out of it then,
        /// it goes on at the speed the two part at — or it gives way, pushed before the body
        /// (Hazards.Gives). A body still where clear last found it held by nothing is not asked
        /// again. True when it moved anyone.
        /// </summary>
        private bool Blockers(
            MatchState state,
            List<PlayerState> live,
            double[] feetBefore,
            ShipPose poseNow,
            int tick,
            Dictionary<int, Vec3> clear)
        {
            bool moved = false;
            foreach (PlayerState player in live)
            {
                if (StillAt(clear, player))
                {
                    continue;
                }

                Vec3 feet = new Vec3(player.Pos.X, feetBefore[player.Seat], player.Pos.Z);
                List<Surfaces.Contact> contacts = HeldBy(player, feet, poseNow);
                if (contacts.Count == 0)
                {
                    clear[player.Seat] = player.Pos;
                }

                foreach (Surfaces.Contact contact in contacts)
                {
                    if (contact.Prop != -1 && !Ghost && _hazards!.Slams(state, player, contact, tick))
                    {
                        player.Pos = player.Pos + (new Vec3(contact.Normal.X, 0.0, contact.Normal.Y) * contact.Depth);
                    }
                    else if (contact.Prop == -1 || Ghost || !_hazards!.Gives(state, player, contact))
                    {
                        Hold(player, contact);
                    }

                    moved = true;
                }
            }

            return moved;
        }

        /// <summary>
        /// What holds back a player with its feet at a point — its height before this tick's
        /// move — as Blockers meets it.
        /// </summary>
        private List<Surfaces.Contact> HeldBy(PlayerState player, Vec3 feet, ShipPose poseNow)
        {
            double swimStep = 0.0;
            if (player.Body == PlayerState.PlayerBody.Swimming)
            {
                swimStep = SwimStep(feet, BodyWater.Height(_surfaces, _rules, poseNow, feet));
            }

            return BodyHold.Contacts(_surfaces, _rules, player, feet, swimStep);
        }

        /// <summary>
        /// A railing stops a grounded body crossing it slower than vault_speed — it loses the
        /// velocity into the rail — and tips one at or above it over, into the air, damaging
        /// the span by vault_damage (Hazards.Damage). On its feet a body meets the railings of
        /// the surface it stood on, of the one it stands over now, and any it crossed on its
        /// way, held on the side it came from (Surfaces.RailContacts, #592). In the air, a body
        /// that came from a rail's side with its feet below the rail's top is held the same
        /// way, unless it crosses at vault_speed or more: a vaulter is never pulled back. A
        /// body still where clear last found it held by none is not asked again. True when it
        /// moved anyone.
        /// </summary>
        private bool Railings(
            MatchState state,
            List<PlayerState> live,
            ShipPose poseNow,
            int tick,
            List<SimEvent> events,
            Vec2[] cameFrom,
            Dictionary<int, Vec3> clear)
        {
            bool moved = false;
            foreach (PlayerState player in live)
            {
                if (StillAt(clear, player))
                {
                    continue;
                }

                double vault = VaultOf(player.Seat);
                bool airborne = player.Body == PlayerState.PlayerBody.Airborne;
                List<Surfaces.Contact> contacts = RailedBy(player, player.Pos, cameFrom[player.Seat]);
                if (contacts.Count == 0)
                {
                    clear[player.Seat] = player.Pos;
                }

                foreach (Surfaces.Contact contact in contacts)
                {
                    Vec2 planar = new Vec2(player.Vel.X, player.Vel.Z);
                    double into = -planar.Dot(contact.Normal);
                    if (into >= vault && !Ghost)
                    {
                        if (airborne)
                        {
                            continue;
                        }

                        player.Body = PlayerState.PlayerBody.Airborne;
                        player.Surface = Core.Surfaces.None;
                        player.FallFrom = player.Pos.Y;
                        player.Vel = player.Vel.WithY(_rules.VaultLift);
                        events.Add(SimEvent.Vaulted(tick, player.Seat));
                        _hazards!.Damage(
                            state,
                            _hazards.Rail(contact.Railing),
                            _rules.VaultDamage,
                            poseNow,
                            tick,
                            events,
                            player.Seat);
                        // In the air it meets other railings than on its feet: where it stood clear
                        // before is no answer for it now.
                        clear.Remove(player.Seat);
                        break;
                    }

                    Hold(player, contact);
                    moved = true;
                }
            }

            return moved;
        }

        /// <summary>
        /// The speed into a railing that tips a seat over it: vault_speed raised by what its pace
        /// adds to a walk (SeatRules.VaultSpeed), so its own run never vaults it.
        /// </summary>
        private double VaultOf(int seat)
        {
            return seat < _seatRules.Count && _seatRules[seat] != null ? _seatRules[seat].VaultSpeed : _rules.VaultSpeed;
        }

        /// <summary>
        /// The railings that hold back a player with its centre at a point, come from cameFrom
        /// (x/z) this tick, as Railings meets them: none for a swimmer.
        /// </summary>
        private List<Surfaces.Contact> RailedBy(PlayerState player, Vec3 at, Vec2 cameFrom)
        {
            if (player.Body == PlayerState.PlayerBody.Airborne)
            {
                return _surfaces.AirborneRailContacts(
                    at, cameFrom, _rules.BodyRadius, HeightOf(player), _rules.RailingHeight);
            }

            if (player.Body == PlayerState.PlayerBody.Grounded)
            {
                return _surfaces.RailContacts(
                    at, _rules.BodyRadius, player.Surface, _rules.StepHeight, _rules.RailingHeight, cameFrom);
            }

            return new List<Surfaces.Contact>();
        }

        /// <summary>
        /// Bodies whose heights overlap push each other apart, pair by pair in seat order, each
        /// moving half the overlap, and part as they meet (Part): the pairs the grid finds near
        /// enough (Pairs), and every pair left once a body has been pushed CrowdDrift. True
        /// when it moved anyone.
        /// </summary>
        private bool Bodies(List<PlayerState> live, int tick, List<SimEvent> events)
        {
            bool moved = false;
            List<int> pairs = Pairs(live);
            double[] pushed = new double[live.Count];
            for (int at = 0; at < pairs.Count; at += 2)
            {
                int first = pairs[at];
                int second = pairs[at + 1];
                double push = PushApart(live[first], live[second], tick, events);
                if (push == 0.0)
                {
                    continue;
                }

                moved = true;
                pushed[first] += push;
                pushed[second] += push;
                if (pushed[first] >= CrowdDrift || pushed[second] >= CrowdDrift)
                {
                    for (int a = first; a < live.Count; a++)
                    {
                        for (int b = a == first ? second + 1 : a + 1; b < live.Count; b++)
                        {
                            PushApart(live[a], live[b], tick, events);
                        }
                    }

                    return true;
                }
            }

            return moved;
        }

        /// <summary>
        /// Every pair of live whose squares, one grown by four drifts, share a cell of the grid,
        /// as (first, second) by place in the list, first before second, in seat order.
        /// </summary>
        private List<int> Pairs(List<PlayerState> live)
        {
            Gather(live);
            List<int> pairs = new List<int>();
            Vec2 grow = Vec2.One * (_rules.BodyRadius + (CrowdDrift * 4.0));
            for (int first = 0; first < live.Count; first++)
            {
                Vec2 at = new Vec2(live[first].Pos.X, live[first].Pos.Z);
                foreach (int second in _crowd.Near(new Rect2(at - grow, grow * 2.0)))
                {
                    if (second > first)
                    {
                        pairs.Add(first);
                        pairs.Add(second);
                    }
                }
            }

            return pairs;
        }

        /// <summary>
        /// Pushes two bodies apart, each half the overlap, when their heights overlap — the
        /// higher one's feet under the lower one's head, a crawler's as low as it is — and
        /// their circles do, and parts them (Part); how far each moved, or 0.
        /// </summary>
        private double PushApart(PlayerState a, PlayerState b, int tick, List<SimEvent> events)
        {
            double reach = _rules.BodyRadius * 2.0;
            Vec3 aPos = a.Pos;
            Vec3 bPos = b.Pos;
            double apart = SimMath.Abs(aPos.Y - bPos.Y);
            if (apart >= _rules.BodyHeight)
            {
                return 0.0;
            }

            Vec2 offset = new Vec2(bPos.X - aPos.X, bPos.Z - aPos.Z);
            double distance = offset.Length();
            if (distance >= reach)
            {
                return 0.0;
            }

            if (apart > 0.0 && apart >= HeightOf(aPos.Y <= bPos.Y ? a : b))
            {
                return 0.0;
            }

            Vec2 normal = distance > 0.0 ? offset / distance : Vec2.Right;
            Vec2 push = normal * ((reach - distance) * 0.5);
            a.Pos -= new Vec3(push.X, 0.0, push.Y);
            b.Pos += new Vec3(push.X, 0.0, push.Y);
            Part(a, b, normal, tick, events);
            return (reach - distance) * 0.5;
        }

        /// <summary>
        /// Two bodies touching along a normal, from a to b: meeting, they part along it as
        /// bodies of one mass do, with body_restitution of the speed they met at — what one
        /// hands the other, the other gains, and the speed across the line between them is
        /// theirs. A staggered one running into one still on its feet, the two meeting at
        /// body_impact_speed or more and it as fast of itself, bowls it over (Bowl): a walker
        /// running into a body still staggered is only stopped by it, and two bodies already
        /// off their feet only part. A body frozen in a hit-stop holds the speed it will go on
        /// with (D12), and parts with nobody until the stop ends.
        /// </summary>
        private void Part(PlayerState a, PlayerState b, Vec2 normal, int tick, List<SimEvent> events)
        {
            if (a.IsFrozen() || b.IsFrozen())
            {
                return;
            }

            double toward = new Vec2(a.Vel.X, a.Vel.Z).Dot(normal);
            double back = -new Vec2(b.Vel.X, b.Vel.Z).Dot(normal);
            double meeting = toward + back;
            if (meeting <= 0.0)
            {
                return;
            }

            Vec2 handed = normal * (meeting * (1.0 + _rules.BodyRestitution) * 0.5);
            a.Vel -= new Vec3(handed.X, 0.0, handed.Y);
            b.Vel += new Vec3(handed.X, 0.0, handed.Y);
            if (Tackle(a, b, normal, toward, tick, events) || Tackle(b, a, -normal, back, tick, events))
            {
                return;
            }

            if (meeting < _rules.BodyImpactSpeed || a.IsStaggered() == b.IsStaggered())
            {
                return;
            }

            if (a.IsStaggered() && toward >= _rules.BodyImpactSpeed)
            {
                Bowl(b, a, normal, tick, events);
            }
            else if (b.IsStaggered() && back >= _rules.BodyImpactSpeed)
            {
                Bowl(a, b, -normal, tick, events);
            }
        }

        /// <summary>
        /// A seat off the water running or sliding into another at its tackle speed or more along
        /// the line between them (Slide tackle, the Rust game's ADR 0109): the other, unless braced
        /// against it, knocked over and sent on along it at the tackler's share of that speed, to
        /// the tackler's credit. Never from a staggered tackler nor from the water. True when so.
        /// </summary>
        private bool Tackle(PlayerState by, PlayerState pin, Vec2 along, double speed, int tick, List<SimEvent> events)
        {
            if (by.Seat >= _seatRules.Count || _seatRules[by.Seat] == null)
            {
                return false;
            }

            SeatRules mine = _seatRules[by.Seat];
            if (!mine.Tackles()
                || speed < mine.TackleFrom
                || by.IsStaggered()
                || by.Body == PlayerState.PlayerBody.Swimming
                || pin.BracedAgainst(along, _rules.BraceArcDeg))
            {
                return false;
            }

            Vec2 sent = along * (speed * mine.TackleShare);
            pin.Vel += new Vec3(sent.X, 0.0, sent.Y);
            pin.StaggerTicks = SimMath.Max(pin.StaggerTicks, _staggerTicks);
            pin.Bracing = false;
            pin.LastHitBy = by.Seat;
            pin.LastHitCrate = -1;
            pin.LastHitAt = tick;
            events.Add(SimEvent.Tackled(tick, pin.Seat, by.Seat));
            return true;
        }

        /// <summary>
        /// A pin bowled over by a body, which ran into it along a direction: staggered as by a
        /// shove — unless it braces against it, a front brace rooting it — and the shove or the
        /// crate that sent that body, within credit_window, is what put it there — never the
        /// pin's own.
        /// </summary>
        private void Bowl(PlayerState pin, PlayerState by, Vec2 along, int tick, List<SimEvent> events)
        {
            if (pin.BracedAgainst(along, _rules.BraceArcDeg))
            {
                return;
            }

            pin.StaggerTicks = SimMath.Max(pin.StaggerTicks, _staggerTicks);
            pin.Bracing = false;
            events.Add(SimEvent.Bowled(tick, pin.Seat, by.Seat));
            if (tick - by.LastHitAt >= _creditWindowTicks || by.LastHitBy == pin.Seat)
            {
                return;
            }

            if (by.LastHitBy == -1 && by.LastHitCrate == -1)
            {
                return;
            }

            pin.LastHitBy = by.LastHitBy;
            pin.LastHitCrate = by.LastHitCrate;
            pin.LastHitAt = tick;
        }

        /// <summary>Moves a player out of a contact in the deck plane and takes the velocity into it.</summary>
        private void Hold(PlayerState player, Surfaces.Contact contact)
        {
            // Held as Godot's Vector3 holds it: the point moved out of a wall stands just touching
            // it, and where that is a deck's seam the float's last digit says which deck is under it.
            player.Pos = (player.Pos + (new Vec3(contact.Normal.X, 0.0, contact.Normal.Y) * contact.Depth)).Held();
            Vec2 planar = new Vec2(player.Vel.X, player.Vel.Z);
            double into = -planar.Dot(contact.Normal);
            if (into > 0.0)
            {
                planar += contact.Normal * into;
                player.Vel = new Vec3(planar.X, player.Vel.Y, planar.Y);
            }
        }

        /// <summary>
        /// What each body stands on. A grounded body follows its surface up and down within
        /// step_height; past an edge deeper than that it falls. A falling body lands on the
        /// highest surface it comes down onto, staggered by the drop — a jump's by the drop
        /// below where it left, so its own height costs nothing. A swimmer's height is the
        /// water's (ComeToRest).
        /// </summary>
        public void Ground(List<PlayerState> live, int tick, List<SimEvent> events, double[] feetBefore)
        {
            foreach (PlayerState player in live)
            {
                if (player.Body == PlayerState.PlayerBody.Swimming || player.IsHanging())
                {
                    continue;
                }

                if (player.Body == PlayerState.PlayerBody.Grounded)
                {
                    int surface = _surfaces.Under(player.Pos, _rules.StepHeight);
                    player.Surface = surface;
                    if (surface == Core.Surfaces.None)
                    {
                        player.Body = PlayerState.PlayerBody.Airborne;
                        player.FallFrom = player.Pos.Y;
                        events.Add(SimEvent.Fell(tick, player.Seat));
                        continue;
                    }

                    // Held as a Godot Vector3 holds it: a body standing on a deck 2.6 m down
                    // stands at the 32-bit float nearest it, as where it was put, and never
                    // moves by standing (test_surfaces: three bodies one over another).
                    player.Pos = player.Pos.WithY(_surfaces.HeightAt(surface, player.Pos)).Held();
                    continue;
                }

                if (!player.Jumped)
                {
                    player.FallFrom = SimMath.Max(player.FallFrom, player.Pos.Y);
                }

                if (player.Vel.Y > 0.0)
                {
                    continue;
                }

                int below = _surfaces.Landing(new Vec3(player.Pos.X, feetBefore[player.Seat], player.Pos.Z));
                if (below == Core.Surfaces.None)
                {
                    continue;
                }

                double ground = _surfaces.HeightAt(below, player.Pos);
                if (player.Pos.Y > ground)
                {
                    continue;
                }

                double drop = SimMath.Max(player.FallFrom - ground, 0.0);
                int stagger = Ticks.FromSeconds(drop * _rules.FallStaggerPerM);
                player.Body = PlayerState.PlayerBody.Grounded;
                player.Jumped = false;
                player.Surface = below;
                player.Pos = player.Pos.WithY(ground);
                player.Vel = player.Vel.WithY(0.0);
                player.StaggerTicks = SimMath.Max(player.StaggerTicks, stagger);
                events.Add(SimEvent.Landed(tick, player.Seat, below, stagger));
            }
        }

        /// <summary>
        /// A swimmer moves across the sea at swim_speed relative to the water — carried by the
        /// current where it is (Currents), thrown outward from under a pour at
        /// current_wade_share of its landing speed and blown clear by air going free (Falls) —
        /// and drifts with it without control while staggered. A body above the sea falls into
        /// it; in it, the water takes a dive's speed — a pour's on it as if it dived from the
        /// hole — no more than dunk_drag stops within dunk_depth, and floats it back to where
        /// it rests (RestAt), faster where a blast lifts it. A climber hangs where its climb
        /// has it (ComeToRest). It swims, and reaches its swim as quickly, at its swim's pace
        /// (SeatRules.SwimPace: Sprint and Undertow).
        /// </summary>
        private void Swim(PlayerState player, ShipPose poseNow, double pace)
        {
            if (player.IsClimbing())
            {
                return;
            }

            double dt = Ticks.SecondsPerTick;
            Vec2 planar = new Vec2(player.Vel.X, player.Vel.Z);
            bool wet = BodyWater.Wet(_surfaces, _rules, poseNow, player.Pos);
            Vec2 flowing = wet ? Current(player) : Vec2.Zero;
            _flowing[player.Seat] = flowing;
            double dive = 0.0;
            Vec3 blast = Vec3.Zero;
            if (wet && _falls != null)
            {
                Falls.Hit? poured = Pour(player);
                if (poured != null)
                {
                    flowing += poured.Out * poured.Speed * _rules.CurrentWadeShare;
                    dive = SimMath.Sqrt(2.0 * _rules.Gravity * poured.Drop);
                }

                blast = Blast(player);
                flowing += new Vec2(blast.X, blast.Z);
            }

            if (player.IsStaggered())
            {
                planar = planar.MoveToward(flowing, _rules.StaggerFriction * dt);
                player.StaggerTicks -= 1;
            }
            else
            {
                Vec2 wish = player.LastMove.ToVec2() / InputFrame.AxisMax * _rules.SwimSpeed * pace;
                planar = planar.MoveToward(wish + flowing, _rules.GroundAccel * pace * dt);
            }

            double rise = dive <= 0.0 ? player.Vel.Y : SimMath.Min(player.Vel.Y, -dive);
            if (wet)
            {
                double rest = RestAt(player.Pos, player.Pos.Y, poseNow, Heading(player));
                double toward = SimMath.Sign(rest - player.Pos.Y);
                rise = SimMath.Max(rise, -SimMath.Sqrt(2.0 * _rules.DunkDrag * _rules.DunkDepth));
                rise = SimMath.MoveToward(rise, toward * _rules.FloatSpeed, _rules.DunkDrag * dt);
                if (blast.Y > 0.0)
                {
                    rise = SimMath.Max(rise, blast.Y);
                }
            }
            else
            {
                rise -= _rules.Gravity * dt;
            }

            // Held as Godot holds a swimmer's speed: see Move.
            player.Vel = new Vec3(planar.X, rise, planar.Y).Held();
        }

        /// <summary>
        /// Where a swimmer's feet rest at a point's x/z, coming from feetBefore's height and
        /// swimming a heading: swim_depth under the water it is in — its cell's, so it surfaces
        /// in a pocket (SH29) — or a crawler's, in a crawl space (BrawlRules.SwimDepthOf); or
        /// on the bottom there when that is higher.
        /// </summary>
        private double RestAt(Vec3 feet, double feetBefore, ShipPose poseNow, Vec2 heading)
        {
            double sea = BodyWater.Height(_surfaces, _rules, poseNow, feet);
            double bottom = Bottom(feet, feetBefore, sea);
            double height = _rules.HeightAt(_surfaces, feet);
            double rest = SimMath.Max(sea - _rules.SwimDepthOf(height), bottom);
            Vec3 from = new Vec3(feet.X, feetBefore, feet.Z);
            return SimMath.Min(rest, BodyHeadroom.Swimming(_surfaces, _rules, from, heading, sea, bottom, height));
        }

        /// <summary>
        /// The way a swimmer presses, x/z, a unit vector — none while it presses none or is
        /// staggered.
        /// </summary>
        private Vec2 Heading(PlayerState player)
        {
            if (player.IsStaggered())
            {
                return Vec2.Zero;
            }

            return player.LastMove.ToVec2().Normalized();
        }

        /// <summary>
        /// The height of the sea's bottom under a swimmer at a point that came from
        /// feetBefore's height: the surface it would come down on — within a swimmer's step
        /// over its feet (SwimStep), so a ramp it swims up carries it and a flooded deck it
        /// swims over lifts it — when that is under the sea; minus infinity otherwise. A
        /// surface above the sea is never its bottom: a climber shoved back falls past the edge
        /// it was climbing.
        /// </summary>
        private double Bottom(Vec3 feet, double feetBefore, double sea)
        {
            Vec3 from = new Vec3(feet.X, SimMath.Max(feet.Y, feetBefore), feet.Z);
            from = from.WithY(from.Y + SwimStep(from, sea));
            int bottom = _surfaces.Landing(from);
            if (bottom == Core.Surfaces.None)
            {
                return double.NegativeInfinity;
            }

            double height = _surfaces.HeightAt(bottom, feet);
            return height < sea ? height : double.NegativeInfinity;
        }

        /// <summary>
        /// How far up a swimmer with its feet at a point steps: over any edge it can float
        /// across, as high as stand_depth under the sea — water it does not stand in — but never
        /// so high that its head — a crawler's, in a crawl space — would meet a deck over it; a
        /// step_height at the least. A deck's edge it swims onto stands below its head and a
        /// deck it swims under above it, within a step: the first is no wall to someone
        /// swimming in from deeper water, the second no floor.
        /// </summary>
        private double SwimStep(Vec3 feet, double sea)
        {
            double height = _rules.HeightAt(_surfaces, feet);
            double clearance = height - _rules.StepHeight;
            double overhead = _surfaces.Ceiling(feet, clearance) - height;
            return SimMath.Max(_rules.StepHeight, SimMath.Min(sea - _rules.StandDepth, overhead) - feet.Y);
        }

        /// <summary>
        /// Whether a player, not swimming, is in the sea: in the air, its feet under it over a
        /// bottom wade_depth deep or more — it lands on a shallower one; on a surface,
        /// wade_depth under it or more.
        /// </summary>
        public bool InTheSea(PlayerState player, ShipPose poseNow)
        {
            if (player.Body == PlayerState.PlayerBody.Airborne)
            {
                double sea = BodyWater.Height(_surfaces, _rules, poseNow, player.Pos);
                double depth = sea - Bottom(player.Pos, player.Pos.Y, sea);
                return BodyWater.Wet(_surfaces, _rules, poseNow, player.Pos) && depth >= _rules.WadeDepth;
            }

            return SeaOver(player.Surface, player.Pos, poseNow) >= _rules.WadeDepth;
        }

        /// <summary>How deep the sea stands over a surface under a point's x/z.</summary>
        public double SeaOver(int surface, Vec3 feet, ShipPose poseNow)
        {
            return poseNow.WaterHeight(feet) - _surfaces.HeightAt(surface, feet);
        }

        /// <summary>
        /// The fastest a body wades in water so deep over its surface: wade_speed in a film of
        /// water, easing to wade_speed_deep as the water deepens to wade_depth.
        /// </summary>
        private double WadeSpeed(double depth)
        {
            double deep = SimMath.Clamp(depth / _rules.WadeDepth, 0.0, 1.0);
            return SimMath.Lerp(_rules.WadeSpeed, _rules.WadeSpeedDeep, deep);
        }

        /// <summary>
        /// The current at a player under the piece's pose (Currents), x/z in the tick's frame:
        /// none without currents.
        /// </summary>
        private Vec2 Current(PlayerState player)
        {
            if (_currents == null || _piecePose == null)
            {
                return Vec2.Zero;
            }

            if (_up == (int)Faces.Up.Deck)
            {
                return _currents.At(_piecePose, player.Pos);
            }

            Vec2 flowing = _currents.At(_piecePose, Faces.ToShip(_up) * player.Pos);
            Vec3 turned = Faces.ToFrame(_up) * new Vec3(flowing.X, 0.0, flowing.Y);
            return new Vec2(turned.X, turned.Z);
        }

        /// <summary>
        /// Whether a player, in water so deep over the floor under it, is swept off its feet:
        /// that depth times the speed of the current Forces found it in this tick reaches
        /// topple_hv, or a pour knocked it down there (Forces) in water stand_depth deep or
        /// more. A swimmer there finds no footing; a wader goes into the water.
        /// </summary>
        public bool Swept(PlayerState player, double depth)
        {
            if (depth <= 0.0 || player.Seat >= _flowing.Count)
            {
                return false;
            }

            if (_knocked[player.Seat] == 1 && depth >= _rules.StandDepth)
            {
                return true;
            }

            return depth * _flowing[player.Seat].Length() >= _rules.ToppleHv;
        }

        /// <summary>
        /// The pour landing on a player under the piece's pose (Falls.PourOn), its way out of
        /// the footprint in the tick's frame; null for none.
        /// </summary>
        private Falls.Hit? Pour(PlayerState player)
        {
            if (_falls == null || _piecePose == null)
            {
                return null;
            }

            if (_up == (int)Faces.Up.Deck)
            {
                return _falls.PourOn(_piecePose, player.Pos);
            }

            Falls.Hit? hit = _falls.PourOn(_piecePose, Faces.ToShip(_up) * player.Pos);
            if (hit != null)
            {
                Vec3 turned = Faces.ToFrame(_up) * new Vec3(hit.Out.X, 0.0, hit.Out.Y);
                hit.Out = new Vec2(turned.X, turned.Z);
            }

            return hit;
        }

        /// <summary>
        /// The air going free's push on a player under the piece's pose (Falls.BlastOn), in the
        /// tick's frame.
        /// </summary>
        private Vec3 Blast(PlayerState player)
        {
            if (_falls == null || _piecePose == null)
            {
                return Vec3.Zero;
            }

            if (_up == (int)Faces.Up.Deck)
            {
                return _falls.BlastOn(_piecePose, _tick, player.Pos);
            }

            Vec3 push = _falls.BlastOn(_piecePose, _tick, Faces.ToShip(_up) * player.Pos);
            return Faces.ToFrame(_up) * push;
        }

        /// <summary>
        /// After this tick's move: on the bottom, if it went under it; at rest, if it rose to
        /// it, or sank onto it no faster than the water floats a body. The water it is in is
        /// its own (BodyWater): the one over the floor it went under, never the cell's under
        /// that floor, and the sea's outside her walls. Over water standing far under it — past
        /// an edge, another cell's — it has not risen to where it floats: it falls there, never
        /// put down. Rising past where it floats — air going free lifts it faster than the
        /// water does (Swim) — it stops with its head under the deck over it, as a body in the
        /// air does (Ceilings), and loses its upward speed.
        /// </summary>
        public void ComeToRest(PlayerState player, double feetBefore, ShipPose poseNow)
        {
            Vec3 over = BodyWater.OverFloor(_surfaces, player.Pos, feetBefore);
            double sea = BodyWater.Height(_surfaces, _rules, poseNow, over);
            double bottom = Bottom(player.Pos, feetBefore, sea);
            double height = HeightOf(player);
            Vec3 from = new Vec3(player.Pos.X, feetBefore, player.Pos.Z);
            Vec2 heading = Heading(player);
            double headroom = BodyHeadroom.Swimming(_surfaces, _rules, from, heading, sea, bottom, height);
            double afloat = SimMath.Max(sea - _rules.SwimDepthOf(height), bottom);
            double rest = SimMath.Min(afloat, headroom);
            double rise = player.Vel.Y;
            if (player.Pos.Y < bottom)
            {
                // Held as a Godot Vector3 holds it: a room's floor is the floor of its cell as
                // the ship's 32-bit data has it, and feet put on it at the double's height, a
                // hair lower, lay in the cell under it and read that cell's water — none, so a
                // swimmer in a room 0.4 m deep stood up dry (test_swimming, the ferry's crew
                // quarters over their bilge).
                player.Pos = player.Pos.WithY(bottom).Held();
                rise = SimMath.Max(rise, 0.0);
            }

            double speed = _rules.FloatSpeed;
            double dt = Ticks.SecondsPerTick;
            bool risen = rise > 0.0 && player.Pos.Y >= rest;
            risen = risen && player.Pos.Y <= afloat + (SimMath.Max(rise, speed) * dt);
            bool settled = rise <= 0.0
                && rise >= -speed
                && player.Pos.Y <= rest
                && player.Pos.Y >= rest - (speed * dt);
            if (risen || settled)
            {
                // Held, as its bottom above and its move (Move): where it rests is a height
                // its next tick's rise is measured from to the last digit.
                player.Pos = player.Pos.WithY(rest).Held();
                rise = 0.0;
            }
            else if (rise > 0.0)
            {
                double under = BodyHeadroom.Swimming(_surfaces, _rules, from, Vec2.Zero, sea, bottom, height);
                if (player.Pos.Y > under)
                {
                    player.Pos = player.Pos.WithY(under).Held();
                    rise = 0.0;
                }
            }

            player.Vel = player.Vel.WithY(rise).Held();
        }

        /// <summary>
        /// A swimmer whose feet, come from feetBefore's height, are out of the water over a
        /// floor of hers (BodyWater.DryFloor) is in the sea no more: it stands on that floor
        /// within a step of it, and falls to it from higher, as any body in the air. True when
        /// so.
        /// </summary>
        public bool LeavesWater(PlayerState player, double feetBefore, ShipPose poseNow, int tick, List<SimEvent> events)
        {
            int dry = BodyWater.DryFloor(_surfaces, _rules, poseNow, player.Pos, feetBefore);
            if (dry == Core.Surfaces.None)
            {
                return false;
            }

            double floorHeight = _surfaces.HeightAt(dry, player.Pos);
            if (player.Pos.Y - floorHeight <= _rules.StepHeight)
            {
                Stand(player, dry, tick, events);
                return true;
            }

            player.Body = PlayerState.PlayerBody.Airborne;
            player.Jumped = false;
            player.FallFrom = player.Pos.Y;
            return true;
        }

        /// <summary>
        /// A swimmer pressing toward a way out that Surfaces finds (ClimbOut) within its climb
        /// reach starts up it: climb_time, or longer up a ladder at its ladder speed — both its
        /// rules', mine (SeatRules).
        /// </summary>
        public void StartClimb(PlayerState player, ShipPose poseNow, SeatRules mine)
        {
            if (player.IsStaggered() || player.LastMove == Vec2i.Zero)
            {
                return;
            }

            Surfaces.Climb? climb = _surfaces.ClimbOut(
                player.Pos, player.LastMove.ToVec2().Normalized(), poseNow, _rules, mine.ClimbReach);
            if (climb == null)
            {
                return;
            }

            double rise = climb.Stand.Y - poseNow.WaterHeight(climb.Stand);
            player.ClimbLeft = SimMath.Max(_climbTicks, Ticks.FromSeconds(rise / mine.LadderSpeed));
            player.ClimbTo = climb.Stand;
            player.Vel = Vec3.Zero;
            player.Jumped = false;
        }

        /// <summary>
        /// A climb rises an equal share of the rest of the way each tick, hanging at the edge —
        /// up her side, outside her shell (ShipStructure.OffHull) — and steps over it at
        /// walk_speed at the end, to stand where it was going. Where that is gone — the deck
        /// collapsed under it — the climber lets go, back into the sea.
        /// </summary>
        public void Climb(PlayerState player, int tick, List<SimEvent> events)
        {
            int ground = _surfaces.Under(player.ClimbTo, _rules.StepHeight);
            if (ground == Core.Surfaces.None)
            {
                player.ClimbLeft = 0;
                return;
            }

            Vec3 before = player.Pos;
            player.Pos = player.Pos.WithY(player.Pos.Y + ((player.ClimbTo.Y - player.Pos.Y) / player.ClimbLeft));
            Vec2 across = new Vec2(player.ClimbTo.X - player.Pos.X, player.ClimbTo.Z - player.Pos.Z);
            double later = _rules.WalkSpeed * Ticks.SecondsPerTick * (player.ClimbLeft - 1);
            Vec2 stride = across.LimitLength(SimMath.Max(across.Length() - later, 0.0));
            player.Pos += new Vec3(stride.X, 0.0, stride.Y);
            ShipStructure? structure = _faces.Layout(_crowdUp).Structure;
            if (stride == Vec2.Zero && structure != null)
            {
                player.Pos = structure.OffHull(before, player.Pos, _rules.BodyRadius);
            }

            player.ClimbLeft -= 1;
            if (player.ClimbLeft == 0)
            {
                Stand(player, ground, tick, events);
            }
        }

        /// <summary>
        /// Whether a player slides or falls so that a Grab press catches a hold in reach (the Rust
        /// game's ADR 0106): in the air but for a jump still rising; on its feet, unbraced, past
        /// its stand limit, sliding hang_slide or faster.
        /// </summary>
        public bool Loose(PlayerState player, ShipPose poseNow, SeatRules mine)
        {
            if (player.Body == PlayerState.PlayerBody.Airborne)
            {
                return !(player.Jumped && player.Vel.Y > 0.0);
            }

            if (player.Body != PlayerState.PlayerBody.Grounded || Ghost || player.Bracing)
            {
                return false;
            }

            if (new Vec2(player.Vel.X, player.Vel.Z).Length() < _rules.HangSlide)
            {
                return false;
            }

            double depth = 0.0;
            if (_surfaces.Wet(player.Pos, poseNow))
            {
                depth = SeaOver(player.Surface, player.Pos, poseNow);
            }

            return poseNow.SlopeDeg() > _rules.WetAngle(mine.StandLimitDeg, depth);
        }

        /// <summary>
        /// A Grab press by a player sliding or falling (Loose) catches the hold nearest in reach
        /// (HangHolds.Find): in the air it hangs off it, its hands on it; on its feet it holds on
        /// from where it stands. Whatever it was doing stops. True when it caught one; never where
        /// the rules play no holds, nor with its arms run dry.
        /// </summary>
        public bool Catch(PlayerState player, ShipPose poseNow, SeatRules mine)
        {
            if (!_rules.ScrambleAndHang
                || player.IsHanging()
                || player.IsClimbing()
                || player.Exhausted
                || !Loose(player, poseNow, mine))
            {
                return false;
            }

            bool aloft = player.Body == PlayerState.PlayerBody.Airborne;
            int hang = HangHolds.Find(_surfaces, _rules, player.Pos, HeightOf(player), aloft);
            HangHolds.Hold? hold = HangHolds.Of(_surfaces, _rules, hang);
            if (hold == null)
            {
                return false;
            }

            player.Hang = hang;
            if (aloft)
            {
                Vec2 spot = HangHolds.Beside(hold, hold.Nearest(new Vec2(player.Pos.X, player.Pos.Z)), -1.0, _rules.BodyRadius);
                player.Pos = new Vec3(spot.X, hold.Hands - _rules.BodyHeight, spot.Y);
            }

            player.Vel = Vec3.Zero;
            player.ClimbLeft = 0;
            player.Bracing = false;
            player.Scrambling = false;
            player.Action = PlayerState.PlayerAction.Idle;
            player.ActionTicks = 0;
            player.Charge = 0;
            if (aloft)
            {
                player.Surface = Core.Surfaces.None;
                player.Jumped = false;
                player.FallFrom = player.Pos.Y;
            }

            return true;
        }

        /// <summary>A player lets go of what it hangs by: in the air, it falls from where it hung.</summary>
        public static void LetGo(PlayerState player)
        {
            player.Hang = 0;
            player.ClimbLeft = 0;
            if (player.Body == PlayerState.PlayerBody.Airborne)
            {
                player.Jumped = false;
                player.FallFrom = player.Pos.Y;
            }
        }

        /// <summary>
        /// A player hanging off a hold starts to pull itself up onto its platform, where a
        /// swimmer's climb could stand it past the hold (Surfaces.Standing): climb_time. True when
        /// it starts.
        /// </summary>
        public bool PullUp(PlayerState player, ShipPose poseNow)
        {
            if (!player.IsHanging() || player.IsClimbing() || player.Body != PlayerState.PlayerBody.Airborne)
            {
                return false;
            }

            HangHolds.Hold? hold = HangHolds.Of(_surfaces, _rules, player.Hang);
            if (hold == null)
            {
                return false;
            }

            Vec2 over = hold.Nearest(new Vec2(player.Pos.X, player.Pos.Z)) + (hold.Onto * _rules.BodyRadius * 2.0);
            double deck = _surfaces.Platforms[hold.Platform].Height;
            Surfaces.Climb? climb = _surfaces.Standing(player.Pos, over, deck, poseNow, _rules);
            if (climb == null)
            {
                return false;
            }

            player.ClimbLeft = _climbTicks;
            player.ClimbTo = climb.Stand;
            player.Vel = Vec3.Zero;
            return true;
        }

        /// <summary>
        /// Every hanger of live by its hold (the Rust game's ADR 0106): letting go where its hold is
        /// gone, pulling itself up while it does or as it presses onto the platform, else hand
        /// over hand along the hold as its walk runs along it, at hang_speed — off her beside its
        /// hands, on her deck where it stands, its arm reaching, no further than her deck runs.
        /// </summary>
        public void Hang(List<PlayerState> live, ShipPose poseNow, int tick, List<SimEvent> events)
        {
            double dt = Ticks.SecondsPerTick;
            foreach (PlayerState player in live)
            {
                if (!player.IsHanging() || player.IsFrozen())
                {
                    continue;
                }

                HangHolds.Hold? hold = HangHolds.Of(_surfaces, _rules, player.Hang);
                if (hold == null)
                {
                    LetGo(player);
                    continue;
                }

                if (player.IsClimbing())
                {
                    Pulled(player, tick, events);
                    continue;
                }

                Vec2 pressed = (player.LastMove.ToVec2() / InputFrame.AxisMax).LimitLength(1.0);
                bool aloft = player.Body == PlayerState.PlayerBody.Airborne;
                if (aloft
                    && pressed.Length() >= _rules.PullUpPress
                    && pressed.Normalized().Dot(hold.Onto) >= _rules.PullUpOnto
                    && PullUp(player, poseNow))
                {
                    continue;
                }

                Vec2 point = new Vec2(player.Pos.X, player.Pos.Z);
                double by = pressed.Dot(hold.Along()) * _rules.HangSpeed * dt;
                Vec2 at = HangHolds.MovedAlong(hold, point, by);

                // Off her it hangs beside its hands; on her deck it stands where it is, its arm reaching.
                Vec2 spot = aloft ? HangHolds.Beside(hold, at, -1.0, _rules.BodyRadius) : point + (at - hold.Nearest(point));
                Vec3 next = new Vec3(spot.X, hold.Hands - _rules.BodyHeight, spot.Y);
                if (!aloft)
                {
                    double step = _rules.StepHeight;
                    double height = _rules.HeightAt(_surfaces, player.Pos);
                    Vec3 feet = next.WithY(player.Pos.Y);
                    int under = _surfaces.Under(feet, step);

                    // Its leading foot on her deck too: hand over hand takes it to her edge, not over.
                    Vec2 lead = hold.Along() * (SimMath.Sign(by) * _rules.BodyRadius);
                    Vec3 ahead = feet + new Vec3(lead.X, 0.0, lead.Y);
                    if (under == Core.Surfaces.None
                        || _surfaces.Under(ahead, step) == Core.Surfaces.None
                        || _surfaces.Blocked(player.Pos, next, height, step))
                    {
                        next = player.Pos;
                        if (_surfaces.Under(next, step) == Core.Surfaces.None)
                        {
                            LetGo(player);
                            continue;
                        }
                    }
                    else
                    {
                        next = next.WithY(_surfaces.HeightAt(under, next));
                        player.Surface = under;
                    }
                }

                Vec3 moved = next - player.Pos;
                player.Vel = new Vec3(moved.X / dt, 0.0, moved.Z / dt);
                player.Pos = next;
            }
        }

        /// <summary>
        /// A pull up a hold rises an equal share of the rest of the way each tick and steps over at
        /// walk_speed, as a climb out of the sea does; it lands on the deck where it ends, and lets
        /// go where that deck is gone.
        /// </summary>
        private void Pulled(PlayerState player, int tick, List<SimEvent> events)
        {
            int ground = _surfaces.Under(player.ClimbTo, _rules.StepHeight);
            if (ground == Core.Surfaces.None)
            {
                player.ClimbLeft = 0;
                return;
            }

            player.Pos = player.Pos.WithY(player.Pos.Y + ((player.ClimbTo.Y - player.Pos.Y) / player.ClimbLeft));
            Vec2 across = new Vec2(player.ClimbTo.X - player.Pos.X, player.ClimbTo.Z - player.Pos.Z);
            double later = _rules.WalkSpeed * Ticks.SecondsPerTick * (player.ClimbLeft - 1);
            Vec2 stride = across.LimitLength(SimMath.Max(across.Length() - later, 0.0));
            player.Pos += new Vec3(stride.X, 0.0, stride.Y);
            player.ClimbLeft -= 1;
            if (player.ClimbLeft > 0)
            {
                return;
            }

            player.Hang = 0;
            player.Body = PlayerState.PlayerBody.Grounded;
            player.Surface = ground;
            player.Pos = player.Pos.WithY(_surfaces.HeightAt(ground, player.Pos));
            player.Vel = Vec3.Zero;
            player.Jumped = false;
            player.ForgetHit();
            events.Add(SimEvent.Landed(tick, player.Seat, ground, 0));
        }

        /// <summary>
        /// Out of the sea, standing on a surface: the shove or the crate that put it there no
        /// longer counts.
        /// </summary>
        public void Stand(PlayerState player, int surface, int tick, List<SimEvent> events)
        {
            player.Body = PlayerState.PlayerBody.Grounded;
            player.Surface = surface;
            player.Pos = player.Pos.WithY(_surfaces.HeightAt(surface, player.Pos));
            player.Vel = player.Vel.WithY(0.0);
            player.Jumped = false;
            player.ClimbLeft = 0;
            player.ForgetHit();
            events.Add(SimEvent.ClimbedOut(tick, player.Seat, surface));
        }
    }
}
