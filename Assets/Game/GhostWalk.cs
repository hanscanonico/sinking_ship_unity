using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The ghost (the Godot game's GhostWalk, #655): a view a seat out of the match, a watcher
    /// and the replay viewer may take in place of a seat's eyes or the free camera, walking her
    /// decks as a seat in the match does. Its body moves by the living seat's own rules — the
    /// sim's Movement, step for step, on a body of its own in a match of its own, through
    /// Surfaces of its own (D6): it walks, jumps, takes the stairs, is held by walls, doors and
    /// railings and stands on the tilting deck, its eyes a seat's height over its feet. Its
    /// Movement is a ghost's (Movement.Ghost): water neither slows it nor drowns it, no heel or
    /// trim slides it, and it shoves, slams and breaks nothing.
    ///
    /// Presentation only, as the free camera is: it stands on its own Surfaces, honoured with
    /// the snapshot drawn — the sim's stay the sim's — and nothing of it is ever sent, kept in
    /// a snapshot, a digest or a replay; no rule and no bot reads it, nobody sees it. Its ticks
    /// are its own, one every Ticks.SecondsPerTick of the frames it is walked through, on her
    /// as the snapshot drawn has her. It cannot leave her: off her decks, or with the piece of
    /// her it stands on gone, Walk says so and the view goes to the free camera.
    ///
    /// Its ship — her Surfaces, faces and pieces — is made the first time it starts, from the
    /// match's stock of shapes (MatchConfig.Shapes), which the sim has filled already: what the
    /// Godot game makes ahead on a worker thread costs a stocked match little here, so it is
    /// made on the main thread. Its look is a LocalInputSource of its own, the keys, the mouse
    /// and the pad read there and nowhere else.
    /// </summary>
    public sealed class GhostWalk
    {
        /// <summary>The most ticks one frame walks it: a hitch never runs it far on its own.</summary>
        public const int MostTicks = 4;

        /// <summary>Whether the view is the ghost's.</summary>
        public bool Active;

        /// <summary>
        /// Its look and the frames it walks by, as the local seat's are: yaw in the plane of the
        /// face it stands on, pitch above the horizon, and the move relative to the look. Made as it starts.
        /// </summary>
        public LocalInputSource Look { get; private set; } = new LocalInputSource(0, 0.0);

        /// <summary>Its body, in the space of the piece of her it is on, as a snapshot keeps a seat's; null before it first starts.</summary>
        public PlayerState? Body { get; private set; }

        private readonly MatchConfig _config;
        private readonly BrawlRules _rules;
        private readonly SinkSchedule _schedule;

        /// <summary>Its rules: a seat's with empty hands and no bonus (SeatRules).</summary>
        private readonly List<SeatRules> _seatRules = new List<SeatRules>();

        /// <summary>Its own ship, made the first time it starts; and per piece of her the Movement it walks by there (a ghost's).</summary>
        private Pieces? _pieces;
        private readonly Dictionary<int, Movement> _movements = new Dictionary<int, Movement>();

        /// <summary>Its match of one: its body, and the frame each piece of her stands in for it.</summary>
        private MatchState _state = new MatchState();

        /// <summary>
        /// Where its feet were a tick ago, and how far into the next tick its frames have run, in
        /// seconds: what Feet draws between them.
        /// </summary>
        private Vec3 _from;
        private double _owed;

        /// <summary>The crates of the snapshot last honoured, and that snapshot, at its tick, on its piece: honoured again only for another.</summary>
        private List<PropState> _crates = new List<PropState>();
        private Dictionary<string, object>? _honoured;
        private int _honouredTick = -1;
        private int _honouredPiece = -1;

        private readonly List<SimEvent> _events = new List<SimEvent>();

        public GhostWalk(MatchConfig config, SinkSchedule schedule)
        {
            _config = config;
            _rules = config.Rules;
            _schedule = schedule;
            _seatRules.Add(SeatRules.Of(_rules, null));
        }

        /// <summary>Whether its ship has been made: once it has first started.</summary>
        public bool Made => _pieces != null;

        /// <summary>
        /// Stands it at a point — feet in the space of a piece of her — on the highest floor
        /// under it there as a snapshot has her, looking along a direction (in that piece's
        /// space), and makes the view its own. False, and the view left as it was, when nothing
        /// of her is under the point: in the sea off her, on a piece of her gone.
        /// </summary>
        public bool Start(Dictionary<string, object> snapshot, Vec3 at, int piece, Vec3 ahead)
        {
            if (snapshot.Count == 0)
            {
                return false;
            }

            Pieces pieces = Ship();
            PlayerState placed = new PlayerState(0)
            {
                Pos = at,
                Piece = piece,
                Body = PlayerState.PlayerBody.Airborne,
                Stamina = _rules.StaminaMax,
            };
            MatchState state = new MatchState();
            state.Seats.Add(placed);
            List<int> ups = (List<int>)snapshot["up"];
            state.Up = new List<int>();
            for (int index = 0; index < pieces.Count(); index++)
            {
                state.Up.Add(index < ups.Count ? ups[index] : -1);
            }

            int tick = (int)snapshot["tick"];
            ShipPose pose = _schedule.PoseAt(tick);
            if (piece < 0 || piece >= pieces.Count() || !Rehome(placed, state, pose, tick))
            {
                return false;
            }

            Honour(snapshot, pose, placed.Piece);
            Movement movement = MovementOf(placed.Piece);
            _events.Clear();
            movement.Face(state, pose.OfPiece(placed.Piece), tick, _events);
            Surfaces here = movement.Surfaces();
            int floor = here.Landing(placed.Pos + (Vec3.Up * _rules.StepHeight));
            if (floor != Surfaces.None)
            {
                placed.Pos = placed.Pos.WithY(here.HeightAt(floor, placed.Pos));
                placed.Body = PlayerState.PlayerBody.Grounded;
                placed.Surface = floor;
            }

            movement.Unface(state);
            if (floor == Surfaces.None)
            {
                return false;
            }

            Body = placed;
            _state = state;
            _from = placed.Pos;
            _owed = 0.0;
            Vec3 level = Faces.ToFrame(Up()) * ahead;
            Look = new LocalInputSource(0, Math.Atan2(level.Z, level.X));
            Active = true;
            return true;
        }

        /// <summary>Back to a seat's eyes, or on to another view.</summary>
        public void Leave()
        {
            Active = false;
        }

        /// <summary>Off once the view may not be a ghost's: the match over, or the local seat back in it.</summary>
        public void Keep(bool spectating)
        {
            Active = Active && spectating;
        }

        /// <summary>
        /// Walks it so many seconds on as a snapshot has her, one tick for every
        /// Ticks.SecondsPerTick of them (at most MostTicks), each by the frame its look makes of
        /// the keys and the pad. False once it is off her (Walk).
        /// </summary>
        public bool Advance(Dictionary<string, object> snapshot, double delta)
        {
            _owed += delta;
            int ticks = 0;
            while (_owed >= Ticks.SecondsPerTick)
            {
                _owed -= Ticks.SecondsPerTick;
                ticks++;
                if (ticks > MostTicks)
                {
                    _owed = 0.0;
                    break;
                }

                int tick = (int)snapshot["tick"];
                if (!Walk(snapshot, Look.NextFrame(tick)!.Value))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// One tick of its walk by a frame, on her as a snapshot has her: its move, its look and
        /// its buttons taken as a seat's are, a jump pressed taken as a seat's is, then
        /// Movement's forces, move and ground, as MatchSim steps a live seat. False — and the
        /// view no longer a ghost's — once it is off her: falling with nothing of her under it,
        /// or on a piece of her gone.
        /// </summary>
        public bool Walk(Dictionary<string, object> snapshot, InputFrame frame)
        {
            PlayerState body = Body!;
            int tick = (int)snapshot["tick"];
            ShipPose pose = _schedule.PoseAt(tick);
            _from = body.Pos;
            if (!Rehome(body, _state, pose, tick))
            {
                Active = false;
                return false;
            }

            Honour(snapshot, pose, body.Piece);
            Movement movement = MovementOf(body.Piece);
            _events.Clear();
            int was = Up();
            ShipPose framed = movement.Face(_state, pose.OfPiece(body.Piece), tick, _events);
            body.LastMove = frame.Move;
            body.LastLook = frame.LookYaw;
            body.Facing = InputFrame.YawAngle(frame.LookYaw);
            body.LastButtons = frame.Buttons;
            int pressed = body.LastButtons & ~body.PrevButtons;
            body.PrevButtons = body.LastButtons;
            if ((pressed & InputFrame.Jump) != 0 && movement.CanLeap(body, framed))
            {
                movement.Leap(body, framed, _seatRules[0].JumpHeight);
            }

            List<PlayerState> bodies = new List<PlayerState> { body };
            movement.Forces(bodies, framed, _seatRules);
            double[] feetBefore = movement.Move(_state, bodies, framed, tick, _events);
            movement.Ground(bodies, tick, _events, feetBefore);
            bool off = body.Body == PlayerState.PlayerBody.Airborne
                && movement.Surfaces().Landing(body.Pos) == Surfaces.None;
            movement.Unface(_state);
            if (Up() != was)
            {
                Look.TurnFace(was, Up());
                _from = body.Pos;
            }

            if (off)
            {
                Active = false;
            }

            return !off;
        }

        /// <summary>
        /// Its feet as drawn now, in the space of its piece: between where the last tick found
        /// them and where the one before did, as far as its frames have run into the next.
        /// </summary>
        public Vec3 Feet()
        {
            return _from.Lerp(Body!.Pos, Math.Max(0.0, Math.Min(1.0, _owed / Ticks.SecondsPerTick)));
        }

        /// <summary>The piece of her it stands on.</summary>
        public int Piece => Body!.Piece;

        /// <summary>The frame it stands in (Faces.Up): its piece's.</summary>
        public int Up()
        {
            return _state.Up[Body!.Piece];
        }

        /// <summary>Its own Surfaces of the frame it stands in on its piece: what its eye is held by (EyeHold).</summary>
        public Surfaces Here()
        {
            return MovementOf(Body!.Piece).Surfaces();
        }

        /// <summary>How tall it stands where it is, over a standing body's height: less in a crawl space.</summary>
        public double Stature()
        {
            Vec3 framed = Faces.ToFrame(Up()) * Body!.Pos;
            return _rules.HeightAt(Here(), framed) / _rules.BodyHeight;
        }

        /// <summary>
        /// Its own Surfaces, faces and pieces of her, made once as MatchSim makes hers, from the
        /// match's stock of shapes.
        /// </summary>
        private Pieces Ship()
        {
            if (_pieces != null)
            {
                return _pieces;
            }

            ShapeStock stock = _config.Shapes();
            Surfaces deck = new Surfaces(_config.Ship, _config.Grid(), ShapeStock.DeckOf(stock, _config.Ship, _config.Grid()));
            bool turns = _config.Sea().CapsizedMovement;
            Faces faces = new Faces(_config.Ship, deck, _rules.BraceHoldsTo, turns, stock);
            _pieces = new Pieces(_config.Ship, _schedule, faces, _rules.BraceHoldsTo, turns, _config.Sea(), stock);
            return _pieces;
        }

        /// <summary>The Movement it walks by on a piece of her, made the first time: a ghost's, with no hazards, currents or falls.</summary>
        private Movement MovementOf(int piece)
        {
            if (!_movements.TryGetValue(piece, out Movement made))
            {
                made = new Movement(_rules, _pieces!.Faces(piece), null, _config.Grid(), piece) { Ghost = true };
                _movements[piece] = made;
            }

            return made;
        }

        /// <summary>
        /// A body of a state on the piece of her under it once the one it stood on has broken by
        /// a tick under a pose, as MatchSim's Rehome moves a seat — each piece standing in the
        /// frame of the one it broke from where it has none of its own yet; false once that
        /// piece is gone, or none of her stands.
        /// </summary>
        private bool Rehome(PlayerState player, MatchState state, ShipPose pose, int tick)
        {
            int[] standing = pose.Standing;
            if (standing.Length == 0)
            {
                return false;
            }

            foreach (int piece in standing)
            {
                int from = piece;
                while (state.Up[from] == -1 && _schedule.ParentOf(from) >= 0)
                {
                    from = _schedule.ParentOf(from);
                }

                state.Up[piece] = state.Up[from] == -1 ? (int)Faces.Up.Deck : state.Up[from];
            }

            while (Array.IndexOf(standing, player.Piece) < 0)
            {
                int aft = -1;
                for (int other = 0; other < _pieces!.Count(); other++)
                {
                    if (_schedule.ParentOf(other) == player.Piece)
                    {
                        aft = other;
                        break;
                    }
                }

                if (aft == -1)
                {
                    return false;
                }

                player.Piece = player.Pos.X < _schedule.SpanOf(aft).Y ? aft : aft + 1;
                player.Surface = Surfaces.None;
                if (player.Body == PlayerState.PlayerBody.Grounded)
                {
                    player.Body = PlayerState.PlayerBody.Airborne;
                    player.Jumped = false;
                    player.FallFrom = (Faces.ToFrame(state.Up[player.Piece]) * player.Pos).Y;
                }
            }

            int gone = _schedule.PieceGoneTick(player.Piece);
            return gone == -1 || tick < gone;
        }

        /// <summary>
        /// Its own Surfaces of a piece of her honoured with her pose, the railings broken and the
        /// crates as a snapshot has them (Pieces.Honour).
        /// </summary>
        private void Honour(Dictionary<string, object> snapshot, ShipPose pose, int piece)
        {
            int tick = (int)snapshot["tick"];
            if (ReferenceEquals(snapshot, _honoured) && tick == _honouredTick && piece == _honouredPiece)
            {
                return;
            }

            _honoured = snapshot;
            _honouredTick = tick;
            _honouredPiece = piece;
            _crates = PropState.FromSnapshot(snapshot, _crates);
            List<int> broken = MatchState.BrokenIn((double[])snapshot["railing_hp"]);
            _pieces!.Honour(piece, pose, broken, _crates);
        }
    }
}
