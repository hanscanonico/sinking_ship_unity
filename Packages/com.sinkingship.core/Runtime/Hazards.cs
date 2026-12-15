using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The hazards with state (SH10, §6): the ship's loose cargo, and the damage its
    /// railings take. Rules, never physics bodies (D1); their state is MatchState's and
    /// in the snapshot (D5).
    ///
    /// A crate is an upright circle on the deck, as a body is (D8). It holds while the
    /// deck is no steeper than its own grip angle; past it, the world's gravity turned by
    /// the pose pulls it downhill against its friction — the slope rule bodies follow. It
    /// meets walls, blockers, railings and the other crates through Surfaces (D6), and
    /// falls off an open edge or down a stair opening. Falling into the sea, it is lost once
    /// the water stands crate_lift_depth over its underside; standing, the water lifts it off
    /// its floor there, and it floats on its cell's water crate_draft deep, never under its
    /// floor, rising with it — a blocker still, as it stood, and its lid a surface a body may
    /// stand on, carried by nothing — until its top meets the ceiling over it or, with none,
    /// until the water over its floor is crate_adrift_depth deep and the sea sweeps it away:
    /// lost. As she heels and trims her water runs to her low side and carries it there,
    /// whatever its height in her: crate_float_pull of the deck-plane pull of gravity, with
    /// no grip angle to hold it and none on an even keel, into her walls, blockers and the
    /// other crates as a sliding crate meets them — and off an open edge or through a broken
    /// span into the sea, lost. Its planar speed keeps crate_float_drag of itself a tick,
    /// against a standing crate's friction — of itself over the water's, where the water
    /// moves (Currents, #616): afloat, it drifts with the current. The water falling back
    /// under crate_lift_depth over its floor sets it down there again. Running into a brawler
    /// at crate_impact_speed or more, it staggers it and knocks it back through a hit-stop, as
    /// a shove does (D12), and keeps going, slowed; slower, it pushes it. Either way the two
    /// part with the closing speed by their masses. A shove sends a crate at its knockback
    /// weighed by the two masses, never faster than the shove's own. Two crates meeting part
    /// the same way, by their masses — with crate_restitution of the speed they met at from
    /// crate_impact_speed, together below it — the one running into the other handing on its
    /// shover; and a staggered body slamming into a crate at crate_impact_speed or more sends
    /// it off so (Slams). A body on its feet leans on a crate as on a wall: a laden crate does
    /// not give to a walk.
    ///
    /// Furniture is a crate of a kind of its own (PropKind): its own draft is both the water
    /// that lifts it and how deep it rides — a table stands in the water until it nearly
    /// covers its top; floating aboard, it comes down afloat as it falls into the water and
    /// rides pressed under the ceiling, lost only to the open sea; a body moving into a piece
    /// that gives way pushes it before it (Gives); a harmless piece only ever pushes a body it
    /// runs into, and damages no railing.
    ///
    /// Every prop of hers is stepped as a crate is (#273) while it lies loose — not hung on a
    /// railing nor held — but only a solid one (PropKind) holds bodies back, stands a lid,
    /// takes a shove, runs into a body or damages a railing: bodies walk through any other.
    /// A prop hung on a span the sinking fails, the match breaks or a collapse takes is lost
    /// with it.
    ///
    /// A crate at rest — standing still on her own floor, clear of everything, since the last
    /// tick it was stepped — is passed over, as stepping it would leave it as it is, until
    /// anything runs into it, the deck tilts past its grip, the water reaches it, her shape
    /// changes (Surfaces.Shapes) or a door's leaf slides by it (DoorLeaves): a saloon of
    /// furniture costs a tick only what moves in it, however her doors shut elsewhere. What
    /// rests is never the match's state: stepped, it would come out the same.
    ///
    /// A vault damages the span it goes over by vault_damage, and a crate crossing one at
    /// railing_break_speed or more by crate_damage; a span with no hits left is broken,
    /// gone from Surfaces like a failed one, and holds nothing.
    ///
    /// A funnel falling (SH31) knocks down every body in the strip it lands across on the
    /// tick it lands (FunnelFall, from the pose): sent out of it to the side its centre is
    /// on at struck_knockback, staggered struck_stagger and held through a hit-stop, as a
    /// crate's impact is (D12) — no brace takes anything off it. What it lands on and the
    /// railings it breaks are the pose's (SinkSchedule.PlaceFalls).
    ///
    /// MatchSim steps the crates once a tick, after the bodies have moved, landed and
    /// thawed and before the shoves (§4); a funnel lands first. Once she has broken (SH33)
    /// there are hazards per piece of her (Pieces): each the crates over its stretch, the
    /// bodies on it and its railings, numbered among its own — a span's hits are hers.
    ///
    /// The Godot game hands its contact passes and its rest test to its extension where that
    /// is loaded; the GDScript they replace is the one path here.
    /// </summary>
    public sealed class Hazards
    {
        /// <summary>
        /// For tests: every crate stepped every tick, none passed over at rest — what proves
        /// that passing over changes nothing. One hazards' own here, where the Godot game
        /// keeps one switch for all of them: the sim has no static state, and a match hands
        /// its own to each piece's hazards (MatchSim.NeverRest).
        /// </summary>
        public bool NeverRest = false;

        /// <summary>
        /// How far, in world metres, a crate at rest stands clear of the water of its cell, and
        /// the water of its ceiling, before its own water is looked for as a crate stepped looks
        /// (ShipPose.WaterHeight): what no rounding of the two reaches across.
        /// </summary>
        public const double DryMargin = 0.01;

        /// <summary>A crate at rest's cell not yet looked for.</summary>
        public const int UnknownCell = -2;

        /// <summary>
        /// How far past a crate's reach, in metres, every body stands before it is not asked
        /// whether one is within it (RunIntoBodies): what no float32 rounding of the offset
        /// between the two reaches across.
        /// </summary>
        public const double ReachSlack = 0.001;

        /// <summary>How a tick takes a crate: none of its loose ones aboard, or at rest, or stepped.</summary>
        public enum Turn
        {
            None,
            Rests,
            Steps,
        }

        private readonly BrawlRules _rules;
        private readonly ShipLayout _layout;
        private readonly List<ShipProp> _props;

        /// <summary>
        /// Per prop, its kind; 1 for a solid one; its grip angle; and how deep the water lifts
        /// it (PropKind.Lift).
        /// </summary>
        private readonly List<PropKind> _kinds = new List<PropKind>();
        private readonly List<byte> _solid = new List<byte>();
        private readonly List<double> _grips = new List<double>();
        private readonly List<double> _lifts = new List<double>();
        private readonly Surfaces _surfaces;

        /// <summary>The piece of her these are, and her pieces; null for a ship that never breaks.</summary>
        private readonly int _piece = 0;
        private readonly Pieces? _pieces;

        /// <summary>The currents of the piece that drift its props afloat (Currents), or null for none.</summary>
        private readonly Currents? _currents;

        /// <summary>The currents of the piece, or null for none: what a bonus afloat in her drifts with (Rust ADR 0105).</summary>
        public Currents? Flow => _currents;

        /// <summary>Per crate, 1 while it is over this piece's stretch, as of this tick's step.</summary>
        private readonly byte[] _aboard;
        private readonly int _staggerTicks;
        private readonly int _hitstopTicks;
        private readonly int _hitstopBracedTicks;
        private readonly int _creditWindowTicks;
        private readonly int _struckTicks;

        /// <summary>
        /// The railings the match has broken, as of this tick's step or the last break since:
        /// the crates honour them many times a tick, and only a break changes them.
        /// </summary>
        private List<int> _broken = new List<int>();

        /// <summary>
        /// The crates at rest, where they came to rest, on a grid of their own (Settle): what a
        /// crate moving among them may wake. Per crate, the floor it rests on; and her shape
        /// changes as of the last step (Surfaces.Shapes), -1 before the first.
        /// </summary>
        private readonly PropStands _atRest;
        private readonly int[] _restedOn;
        private int _shapes = -1;

        /// <summary>Per door of her, how far shut it stood when last asked (ByMovedDoors).</summary>
        private readonly double[] _doorsShut;

        /// <summary>
        /// The lists a step fills at every tick, kept from tick to tick: the crates loose over
        /// this piece and those hung on a span gone (Stirring), the crates it steps and a copy
        /// of them to stir near, the crates at rest one may reach (StirNear), and the contacts a
        /// crate meets (Blockers, Railings, Touches). Nothing keeps one past the step, and none
        /// is filled again while it is read.
        /// </summary>
        private readonly List<PropState> _loose = new List<PropState>();
        private readonly List<PropState> _unhung = new List<PropState>();
        private readonly List<PropState> _stepped = new List<PropState>();
        private readonly List<PropState> _stirring = new List<PropState>();
        private readonly List<int> _reached = new List<int>();
        private readonly List<Surfaces.Contact> _blocking = new List<Surfaces.Contact>();
        private readonly List<Surfaces.Contact> _railing = new List<Surfaces.Contact>();

        /// <summary>
        /// Per crate at rest, the cell of her it rests in (CellMap, CellMap.None outside them,
        /// UnknownCell not yet looked for) and that cell's ceiling, in the cells they were
        /// looked for in; and the least grip of any crate: while the deck is no steeper, every
        /// crate at rest holds, unasked.
        /// </summary>
        private readonly int[] _restCells;
        private readonly double[] _restRoofs;
        private CellMap? _lookedIn;
        private readonly double _leastGrip = double.PositiveInfinity;

        /// <summary>
        /// Per crate, how this tick takes it (Turn); where its underside stood and its middle in
        /// the deck plane as the tick's move began.
        /// </summary>
        private readonly byte[] _turn;
        private readonly double[] _feetBefore;
        private readonly Vec2[] _cameFrom;

        /// <summary>
        /// The hazards of a config's ship asked of the surfaces — or of a piece of her pieces,
        /// its decks' own — its props afloat drifting with the currents, the piece's (none
        /// without).
        /// </summary>
        public Hazards(MatchConfig config, Surfaces surfaces, int piece = 0, Pieces? pieces = null, Currents? currents = null)
        {
            _rules = config.Rules;
            _currents = currents;
            _layout = config.Ship;
            _props = config.Ship.Props;
            _surfaces = surfaces;
            _piece = piece;
            _pieces = pieces;
            _aboard = new byte[_props.Count];
            for (int index = 0; index < _aboard.Length; index++)
            {
                _aboard[index] = 1;
            }

            foreach (ShipProp prop in _props)
            {
                PropKind kind = prop.PropKind()!;
                _kinds.Add(kind);
                _solid.Add(kind.Solid ? (byte)1 : (byte)0);
                _grips.Add(prop.GripAngleDeg);
                _lifts.Add(kind.Lift(_rules));
                _leastGrip = SimMath.Min(_leastGrip, prop.GripAngleDeg);
            }

            _atRest = new PropStands(config.Ship, SpatialIndex.BoundsOf(config.Ship));
            _restedOn = new int[_props.Count];
            _restCells = new int[_props.Count];
            for (int index = 0; index < _restCells.Length; index++)
            {
                _restCells[index] = UnknownCell;
            }

            _restRoofs = new double[_props.Count];
            _doorsShut = new double[surfaces.Doors.Count()];
            _turn = new byte[_props.Count];
            _feetBefore = new double[_props.Count];
            _cameFrom = new Vec2[_props.Count];
            _staggerTicks = Ticks.FromSeconds(_rules.Stagger);
            _hitstopTicks = Ticks.FromSeconds(_rules.Hitstop);
            _hitstopBracedTicks = Ticks.FromSeconds(_rules.HitstopBraced);
            _creditWindowTicks = Ticks.FromSeconds(_rules.CreditWindow);
            _struckTicks = Ticks.FromSeconds(_rules.StruckStagger);
        }

        /// <summary>
        /// One tick of the cargo, in a state, under a pose — the whole ship's — and before it,
        /// every funnel landing; a prop hung on a span gone by now goes with it. Once the match
        /// stands on any face but its decks (Faces), the piece has rolled past where cargo
        /// stays stowed: what is still aboard and not held breaks loose into the sea.
        /// </summary>
        public void Step(MatchState state, ShipPose pose, int tick, List<SimEvent> events)
        {
            ShipPose here = pose.OfPiece(_piece);
            // A funnel's strip lies on her decks: off them (SH32) its landing strikes nobody, and
            // the bodies' points are in another frame's.
            if (state.Up[_piece] == (int)Faces.Up.Deck)
            {
                Strike(state, here, tick, events);
            }

            _broken = state.BrokenRailings();
            bool rolled = state.Up[_piece] != (int)Faces.Up.Deck;
            if (_surfaces.Shapes != _shapes)
            {
                _shapes = _surfaces.Shapes;
                Unrest();
            }

            foreach (int index in ByMovedDoors())
            {
                _atRest.Take(index);
            }

            List<PropState> loose = _loose;
            List<PropState> unhung = _unhung;
            loose.Clear();
            unhung.Clear();
            List<PropState> crates = Stirring(state, pose, rolled, loose, unhung);
            Lose(unhung, tick, events);
            if (loose.Count == 0)
            {
                return;
            }

            if (rolled)
            {
                Lose(loose, tick, events);
                return;
            }

            Stand(state, pose);
            if (_surfaces.Shapes != _shapes)
            {
                // Her shape changed as the crates were told where they stand: none rests.
                _shapes = _surfaces.Shapes;
                Unrest();
                crates.Clear();
                crates.AddRange(loose);
                foreach (PropState crate in crates)
                {
                    _turn[crate.Prop] = (byte)Turn.Steps;
                }
            }

            foreach (int index in ByMovedDoors())
            {
                Wake(crates, state.Props[index]);
            }

            if (crates.Count < loose.Count)
            {
                List<PropState> stirring = _stirring;
                stirring.Clear();
                stirring.AddRange(crates);
                foreach (PropState crate in stirring)
                {
                    StirNear(state, crates, crate);
                }
            }

            Forces(crates, here);
            Move(state, crates, pose, tick, events);
            RunIntoBodies(state, crates, pose, tick, events);
            Ground(crates);
            Sea(crates, here, tick, events);
            foreach (PropState crate in crates)
            {
                StandOne(crate, pose);
            }

            Settle(crates);
        }

        /// <summary>
        /// The crates this tick steps, in their order, of a state's under a pose — the whole
        /// ship's: every one loose over this piece into loose, those of them at rest left out
        /// (Turn); every one hung on a span gone by now — or all, rolled — into unhung. A crate
        /// rests while it stands still where it came to rest and on the same floor (Settle),
        /// the deck no steeper than its grip and the water short of lifting it — as it surely
        /// is while the water of the cell it rests in stands lower than its lift over its
        /// underside, and lower than that cell's ceiling, past which ShipPose.WaterHeight reads
        /// a higher cell's, by DryMargin; where it may not, as WaterHeight tells. A pose
        /// keeping no cells reads the sea everywhere, as WaterHeight does: no cell is looked
        /// for in it, nor kept for the poses after.
        /// </summary>
        private List<PropState> Stirring(
            MatchState state, ShipPose pose, bool rolled, List<PropState> loose, List<PropState> unhung)
        {
            for (int index = 0; index < _turn.Length; index++)
            {
                _turn[index] = (byte)Turn.None;
            }

            ShipPose here = pose.OfPiece(_piece);
            double slope = here.SlopeDeg();
            bool allHold = slope <= _leastGrip;
            if (!ReferenceEquals(here.Cells, _lookedIn))
            {
                _lookedIn = here.Cells;
                for (int index = 0; index < _restCells.Length; index++)
                {
                    _restCells[index] = UnknownCell;
                }
            }

            bool broken = _pieces != null && _pieces.Count() > 1;
            int[] standing = pose.Standing;
            List<Vec2> spans = broken ? _pieces!.Walked(standing) : new List<Vec2>();
            // Read here once, not of _atRest per crate: a crate's own Take() changes only its own;
            // and the pose's numbers every crate at rest asks of.
            byte[] resting = _atRest.Gone;
            Vec3[] restedAt = _atRest.Feet;
            bool passing = !NeverRest;
            double up = here.Transform.Basis.Y.Y;
            bool upright = up > DryMargin;
            double alongX = here.Transform.Basis.X.Y;
            double alongZ = here.Transform.Basis.Z.Y;
            double origin = here.Transform.Origin.Y;
            double[] levels = here.Levels;
            bool celled = levels.Length != 0;
            List<PropState> crates = _stepped;
            crates.Clear();
            foreach (PropState crate in state.Props)
            {
                int prop = crate.Prop;
                if (broken)
                {
                    _aboard[prop] = Pieces.PieceIn(standing, spans, crate.Pos.X) == _piece ? (byte)1 : (byte)0;
                }

                PropState.PropBody body = crate.Body;
                bool looseHere = body != PropState.PropBody.Lost && body < PropState.PropBody.Hung;
                if (_aboard[prop] == 0 || !looseHere)
                {
                    // Held, hung or over another piece, it is not at rest here, wherever it comes back.
                    _atRest.Take(prop);
                    if (_aboard[prop] == 1 && body == PropState.PropBody.Hung)
                    {
                        if (rolled || SpanGone(crate, pose))
                        {
                            unhung.Add(crate);
                        }
                    }

                    continue;
                }

                loose.Add(crate);
                if (passing && resting[prop] == 0)
                {
                    Vec3 pos = crate.Pos;
                    if (body == PropState.PropBody.Grounded
                        && crate.Vel == Vec3.Zero
                        && pos == restedAt[prop]
                        && crate.Surface == _restedOn[prop]
                        && (allHold || slope <= _grips[prop]))
                    {
                        bool shortOf = false;
                        if (upright)
                        {
                            double level = 0.0;
                            double roof = double.PositiveInfinity;
                            if (celled)
                            {
                                int cell = _restCells[prop];
                                if (cell == UnknownCell)
                                {
                                    cell = RestCell(prop, pos, here);
                                }

                                if (cell != CellMap.None)
                                {
                                    level = levels[cell];
                                    roof = _restRoofs[prop];
                                }
                            }

                            double plane = (alongX * pos.X) + (alongZ * pos.Z) + origin;
                            shortOf = level < plane + (up * (pos.Y + _lifts[prop] - DryMargin))
                                && level < plane + (up * roof) - DryMargin;
                        }

                        if (shortOf || here.WaterHeight(pos) - pos.Y < _lifts[prop])
                        {
                            _turn[prop] = (byte)Turn.Rests;
                            continue;
                        }
                    }

                    _atRest.Take(prop);
                }

                _turn[prop] = (byte)Turn.Steps;
                crates.Add(crate);
            }

            return crates;
        }

        /// <summary>
        /// The cell of her a crate rests in at a point under a pose (CellMap, CellMap.None
        /// outside them), looked for once while it rests there, its ceiling kept.
        /// </summary>
        private int RestCell(int prop, Vec3 pos, ShipPose pose)
        {
            int looked = pose.CellAt(pos);
            _restCells[prop] = looked;
            _restRoofs[prop] = looked == CellMap.None ? double.PositiveInfinity : pose.Cells!.CeilingOf(looked);
            return looked;
        }

        /// <summary>
        /// Every crate of crates that came to rest this tick rests from the next: standing still
        /// on her own floor — not another crate's lid, which may move under it — touching
        /// nothing that would move it, so that stepping it would leave it as it is.
        /// </summary>
        private void Settle(List<PropState> crates)
        {
            foreach (PropState crate in crates)
            {
                _atRest.Take(crate.Prop);
                if (crate.Body != PropState.PropBody.Grounded
                    || crate.Vel != Vec3.Zero
                    || crate.Surface < 0
                    || crate.Surface >= _surfaces.Count()
                    || Touches(crate))
                {
                    continue;
                }

                _atRest.Put(crate.Prop, crate.Pos);
                _restedOn[crate.Prop] = crate.Surface;
                _restCells[crate.Prop] = UnknownCell;
            }
        }

        /// <summary>Every crate at rest stepped from the next tick on.</summary>
        private void Unrest()
        {
            _atRest.Clear();
        }

        /// <summary>
        /// The crates at rest by the doorway of every door whose leaf has slid since this was
        /// last asked — all a leaf of it reaches (DoorLeaves.Doorway) — maybe one twice.
        /// </summary>
        private List<int> ByMovedDoors()
        {
            List<int> found = new List<int>();
            DoorLeaves doors = _surfaces.Doors;
            for (int door = 0; door < _doorsShut.Length; door++)
            {
                double shut = doors.ShutOf(door);
                if (shut == _doorsShut[door])
                {
                    continue;
                }

                _doorsShut[door] = shut;
                Rect2 way = doors.Doorway(door);
                Vec2 middle = way.GetCenter();
                found.AddRange(_atRest.Near(middle.X, middle.Y, SimMath.Max(way.Size.X, way.Size.Y) * 0.5));
            }

            return found;
        }

        /// <summary>
        /// Whether a crate, grounded, touches anything that would move it were it stepped: a
        /// railing, or anything holding it back in the deck plane.
        /// </summary>
        private bool Touches(PropState crate)
        {
            ShipProp prop = _props[crate.Prop];
            List<Surfaces.Contact> railed = _surfaces.RailContacts(
                crate.Pos, prop.Radius, crate.Surface, _rules.StepHeight, _rules.RailingHeight, null, _railing);
            if (railed.Count != 0)
            {
                return true;
            }

            List<Surfaces.Contact> held = _surfaces.ObstacleContacts(
                crate.Pos,
                prop.Radius,
                prop.Height,
                _rules.StepHeight,
                crate.Prop,
                double.PositiveInfinity,
                -1.0,
                true,
                _blocking);
            return held.Count != 0;
        }

        /// <summary>
        /// Another crate, met this tick by a crate of crates while at rest: stepped from here on
        /// with them, in their order, as if it had been all along — it has not moved.
        /// </summary>
        private void Wake(List<PropState> crates, PropState other)
        {
            if (_turn[other.Prop] != (byte)Turn.Rests)
            {
                return;
            }

            _turn[other.Prop] = (byte)Turn.Steps;
            _atRest.Take(other.Prop);
            _feetBefore[other.Prop] = other.Pos.Y;
            _cameFrom[other.Prop] = new Vec2(other.Pos.X, other.Pos.Z);
            int at = crates.Count;
            while (at > 0 && crates[at - 1].Prop > other.Prop)
            {
                at -= 1;
            }

            crates.Insert(at, other);
        }

        /// <summary>
        /// Wakes every crate at rest — of any kind — that a crate's circle may reach where it
        /// stands now, among a state's, if it is solid: one a crate has moved into is stepped in
        /// its turn, in index order, whichever of the two is to move out of the other. Another
        /// kind meets no crate at rest that would move for it.
        /// </summary>
        private void StirNear(MatchState state, List<PropState> crates, PropState crate)
        {
            if (_solid[crate.Prop] == 0)
            {
                return;
            }

            double radius = _props[crate.Prop].Radius;
            _atRest.NearInto(_reached, crate.Pos.X, crate.Pos.Z, radius, crate.Prop);
            foreach (int index in _reached)
            {
                if (_turn[index] == (byte)Turn.Rests)
                {
                    Wake(crates, state.Props[index]);
                }
            }
        }

        /// <summary>
        /// Whether the span a crate hangs on is gone under a pose: failed by the sinking, broken
        /// by the match, or gone with its deck.
        /// </summary>
        private bool SpanGone(PropState crate, ShipPose pose)
        {
            int span = _props[crate.Prop].Railing;

            // A prop hung on no span (-1: only a test hangs one so, test_grab) reads her last
            // railing's deck, as GDScript's railings[-1] does: ported as it is.
            int hungOn = span < 0 ? _layout.Railings.Count + span : span;
            return _broken.Contains(span)
                || pose.BrokenRailings.Contains(span)
                || pose.Collapsed.Contains(_layout.Platforms[_layout.Railings[hungOn].Platform].Name);
        }

        /// <summary>
        /// The railing of hers that a railing of the Surfaces these are asked of is
        /// (Pieces.Rail).
        /// </summary>
        public int Rail(int railing)
        {
            return _pieces == null ? railing : _pieces.Rail(_piece, railing);
        }

        /// <summary>
        /// Every body on board — not out, climbing or swimming — in the strip of a funnel
        /// landing on a tick knocked down, seat by seat in ascending order.
        /// </summary>
        private void Strike(MatchState state, ShipPose pose, int tick, List<SimEvent> events)
        {
            foreach (FunnelFall fall in pose.Falls)
            {
                if (fall.LandsAt != tick)
                {
                    continue;
                }

                Vec2 fallBase = new Vec2(fall.Fitting.Base.X, fall.Fitting.Base.Z);
                foreach (PlayerState player in state.Seats)
                {
                    if (player.Piece != _piece)
                    {
                        continue;
                    }

                    if (player.IsOut() || player.IsClimbing() || player.Body == PlayerState.PlayerBody.Swimming)
                    {
                        continue;
                    }

                    if (!fall.Covers(player.Pos, _rules.BodyRadius))
                    {
                        continue;
                    }

                    Vec2 off = new Vec2(player.Pos.X, player.Pos.Z) - fallBase;
                    Vec2 aside = new Vec2(fall.Along.Y, -fall.Along.X);
                    Vec2 away = aside * (off.Dot(aside) >= 0.0 ? 1.0 : -1.0) * _rules.StruckKnockback;
                    Vec3 moving = player.IsFrozen() ? player.HeldVel : player.Vel;
                    player.StaggerTicks = SimMath.Max(player.StaggerTicks, _struckTicks);
                    player.Bracing = false;
                    player.Freeze(new Vec3(away.X, moving.Y, away.Y), _hitstopTicks);
                    events.Add(SimEvent.KnockedDown(tick, player.Seat, fall.Fitting.Name));
                }
            }
        }

        /// <summary>
        /// The solid props still on board — over this piece, as of this tick's step — as a shove
        /// may land on them, numbered from first: crate n is candidate first + n. Only those
        /// within reach of the edge of a body's circle about one of the origins — beyond it no
        /// shove from there lands (ShoveResolver.Lands).
        /// </summary>
        public List<ShoveResolver.Candidate> Candidates(MatchState state, int first, List<Vec2> origins, double reach)
        {
            List<int> near = new List<int>();
            foreach (Vec2 origin in origins)
            {
                near.AddRange(_surfaces.Stands.Near(origin.X, origin.Y, reach + _rules.BodyRadius));
            }

            near.Sort();
            List<ShoveResolver.Candidate> found = new List<ShoveResolver.Candidate>();
            int last = -1;
            foreach (int index in near)
            {
                PropState crate = state.Props[index];
                if (index == last || !crate.IsLoose() || _aboard[index] == 0 || _solid[index] == 0)
                {
                    continue;
                }

                last = index;
                ShipProp prop = _props[index];
                found.Add(new ShoveResolver.Candidate(first + index, crate.Pos, prop.Radius, prop.Height));
            }

            return found;
        }

        /// <summary>
        /// A shove of a speed landing on the crate a hit names, numbered from first as
        /// Candidates() numbered it: sent at that speed weighed by the two masses — never
        /// faster than the shove: a light one goes at its speed — and the shover's, for its
        /// credit.
        /// </summary>
        public void Shove(MatchState state, ShoveResolver.Hit hit, int first, double speed, int tick)
        {
            PropState crate = state.Props[hit.Target - first];
            double mass = _props[crate.Prop].Mass;

            // Worked as Godot's 32-bit vectors work it, each product and the quotient a float
            // of floats: the shove's speed times the body's mass over the crate's, in that
            // order, rounds a bit apart from the doubles' for some shoves, and a crate's speed
            // is held to the bit (test_furniture: a laden crate is sent to the bit).
            Vec2 sent = (hit.Direction * SimMath.RoundToSingle(speed)).Held();
            if (mass > _rules.BodyMass)
            {
                sent = (sent * SimMath.RoundToSingle(_rules.BodyMass)).Held();
                sent = (sent / SimMath.RoundToSingle(mass)).Held();
            }

            crate.Vel = new Vec3(sent.X, crate.Vel.Y, sent.Y);
            crate.ShovedBy = hit.Shover;
            crate.ShovedAt = tick;
        }

        /// <summary>
        /// Takes an amount off a span — by a seat's vault, or a crate — and breaks it when
        /// nothing is left: it is gone from Surfaces at once, under a pose. True when the span
        /// is broken.
        /// </summary>
        public bool Damage(
            MatchState state,
            int railing,
            double amount,
            ShipPose pose,
            int tick,
            List<SimEvent> events,
            int by = -1,
            int byCrate = -1)
        {
            if (state.RailingHp[railing] <= 0.0)
            {
                return true;
            }

            state.RailingHp[railing] = SimMath.Max(state.RailingHp[railing] - amount, 0.0);
            if (state.RailingHp[railing] > 0.0)
            {
                return false;
            }

            events.Add(SimEvent.RailingBroke(tick, railing, by, byCrate));
            _broken = state.BrokenRailings();
            Stand(state, pose);
            return true;
        }

        /// <summary>
        /// Gravity in the air; afloat, crate_float_pull of the downhill pull at any slope, and
        /// the water's drag toward the current there (Currents); on the deck, the downhill pull
        /// past its grip angle, and its friction.
        /// </summary>
        private void Forces(List<PropState> crates, ShipPose pose)
        {
            double dt = Ticks.SecondsPerTick;
            Vec3 gravity = pose.ShipGravity(_rules.Gravity);
            Vec2 downhill = new Vec2(gravity.X, gravity.Z) * dt;
            double slope = pose.SlopeDeg();
            foreach (PropState crate in crates)
            {
                if (crate.Body == PropState.PropBody.Airborne)
                {
                    crate.Vel += gravity * dt;
                    continue;
                }

                if (crate.Body == PropState.PropBody.Floating)
                {
                    Vec2 afloat = new Vec2(crate.Vel.X, crate.Vel.Z) + (downhill * _rules.CrateFloatPull);
                    Vec2 flowing = _currents == null ? Vec2.Zero : _currents.At(pose, crate.Pos);
                    if (flowing == Vec2.Zero)
                    {
                        afloat *= _rules.CrateFloatDrag;
                    }
                    else
                    {
                        afloat = flowing + ((afloat - flowing) * _rules.CrateFloatDrag);
                    }

                    crate.Vel = new Vec3(afloat.X, 0.0, afloat.Y);
                    continue;
                }

                ShipProp prop = _props[crate.Prop];
                Vec2 planar = new Vec2(crate.Vel.X, crate.Vel.Z);
                if (slope > prop.GripAngleDeg)
                {
                    planar += downhill;
                }

                planar = planar.MoveToward(Vec2.Zero, prop.Friction * dt);
                crate.Vel = new Vec3(planar.X, crate.Vel.Y, planar.Y);
            }
        }

        /// <summary>
        /// Integration, then contacts — blockers, walls, deck edges and the other crates, then
        /// railings — crate by crate, pass after pass until nothing moves, the tick cut into
        /// steps so that no crate crosses more than its radius in one, as bodies' moves are
        /// (Movement.Move). A crate at rest another runs into joins them (Wake). Keeps each
        /// crate's underside height before it moved, and its middle (_feetBefore, _cameFrom).
        /// </summary>
        private void Move(MatchState state, List<PropState> crates, ShipPose pose, int tick, List<SimEvent> events)
        {
            int steps = 1;
            foreach (PropState crate in crates)
            {
                _feetBefore[crate.Prop] = crate.Pos.Y;
                _cameFrom[crate.Prop] = new Vec2(crate.Pos.X, crate.Pos.Z);
                double reach = new Vec2(crate.Vel.X, crate.Vel.Z).Length() * Ticks.SecondsPerTick;
                steps = SimMath.Max(steps, SimMath.CeilToInt(reach / _props[crate.Prop].Radius));
            }

            double dt = Ticks.SecondsPerTick / steps;
            for (int step = 0; step < steps; step++)
            {
                int at = 0;
                while (at < crates.Count)
                {
                    PropState crate = crates[at];
                    crate.Pos += crate.Vel * dt;
                    if (crate.Vel != Vec3.Zero)
                    {
                        StandOne(crate, pose);
                        StirNear(state, crates, crate);
                    }

                    at = After(crates, at, crate);
                }

                // Each crate meets the others where they stand now, the earlier ones moved:
                // Surfaces is told of each as it moves.
                for (int contactPass = 0; contactPass < Movement.ContactPasses; contactPass++)
                {
                    bool held = false;
                    at = 0;
                    while (at < crates.Count)
                    {
                        PropState crate = crates[at];
                        bool blocked = Blockers(state, crates, crate, tick);
                        bool railed = Railings(state, crate, pose, tick, events);
                        if (blocked || railed)
                        {
                            StandOne(crate, pose);
                            StirNear(state, crates, crate);
                            held = true;
                        }

                        at = After(crates, at, crate);
                    }

                    if (!held)
                    {
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Where in crates the one after a crate is, which stood at a place before a crate
        /// woken in its turn may have come before it.
        /// </summary>
        private static int After(List<PropState> crates, int at, PropState crate)
        {
            return (ReferenceEquals(crates[at], crate) ? at : crates.IndexOf(crate)) + 1;
        }

        /// <summary>
        /// Whatever stops a crate in the deck plane, met at the height its underside stood at
        /// before this tick's move: another crate takes its share of the speed (Knock) — one at
        /// rest joins crates (Wake) — anything else holds it. True when it moved it.
        /// </summary>
        private bool Blockers(MatchState state, List<PropState> crates, PropState crate, int tick)
        {
            ShipProp prop = _props[crate.Prop];
            Vec3 feet = new Vec3(crate.Pos.X, _feetBefore[crate.Prop], crate.Pos.Z);
            List<Surfaces.Contact> contacts = _surfaces.ObstacleContacts(
                feet,
                prop.Radius,
                prop.Height,
                _rules.StepHeight,
                crate.Prop,
                double.PositiveInfinity,
                -1.0,
                true,
                _blocking);
            foreach (Surfaces.Contact contact in contacts)
            {
                if (contact.Prop == -1)
                {
                    Hold(crate, contact);
                }
                else
                {
                    PropState other = state.Props[contact.Prop];
                    Wake(crates, other);
                    Knock(crate, other, contact, tick);
                }
            }

            return contacts.Count != 0;
        }

        /// <summary>
        /// Moves a crate out of another, the crate a contact is with, and parts the two along it
        /// by their masses: with crate_restitution of the speed they met at from
        /// crate_impact_speed, going on together below it. At an impact the one that ran into
        /// the other — the faster of the two toward it — hands on its shover, within
        /// credit_window.
        /// </summary>
        private void Knock(PropState crate, PropState other, Surfaces.Contact contact, int tick)
        {
            Vec2 normal = contact.Normal;
            // Held as Godot's Vector3 holds it: moved out, the two crates just touch, and the
            // float's last digit says whether the next pass still finds them meeting.
            crate.Pos = (crate.Pos + (new Vec3(normal.X, 0.0, normal.Y) * contact.Depth)).Held();
            Vec2 mine = new Vec2(crate.Vel.X, crate.Vel.Z);
            Vec2 theirs = new Vec2(other.Vel.X, other.Vel.Z);
            double toward = -mine.Dot(normal);
            double back = theirs.Dot(normal);
            double meeting = toward + back;
            if (meeting <= 0.0)
            {
                return;
            }

            bool impact = meeting >= _rules.CrateImpactSpeed;
            double parting = 1.0 + (impact ? _rules.CrateRestitution : 0.0);
            double mass = _props[crate.Prop].Mass;
            double otherMass = _props[other.Prop].Mass;
            double total = mass + otherMass;
            mine += normal * (parting * otherMass / total * meeting);
            theirs -= normal * (parting * mass / total * meeting);
            crate.Vel = new Vec3(mine.X, crate.Vel.Y, mine.Y);
            other.Vel = new Vec3(theirs.X, other.Vel.Y, theirs.Y);
            if (!impact)
            {
                return;
            }

            PropState hitter = toward >= back ? crate : other;
            PropState struck = toward >= back ? other : crate;
            if (hitter.ShovedBy != -1 && tick - hitter.ShovedAt < _creditWindowTicks)
            {
                struck.ShovedBy = hitter.ShovedBy;
                struck.ShovedAt = tick;
            }
        }

        /// <summary>
        /// Whether a player slams into the crate a contact is with — off its feet, staggered, as
        /// no walker is, and meeting it at crate_impact_speed or more: the two then part along
        /// the contact by their masses with crate_restitution of the speed they met at, as a
        /// crate running into a body does, and the crate is credited to the shove that sent the
        /// body, within credit_window. Movement holds a body that does not, as a wall would, or
        /// is pushed by it (Gives); a body frozen in a hit-stop never does.
        /// </summary>
        public bool Slams(MatchState state, PlayerState player, Surfaces.Contact contact, int tick)
        {
            if (!player.IsStaggered() || player.IsFrozen())
            {
                return false;
            }

            PropState crate = state.Props[contact.Prop];
            Vec2 normal = contact.Normal;
            Vec2 body = new Vec2(player.Vel.X, player.Vel.Z);
            Vec2 cargo = new Vec2(crate.Vel.X, crate.Vel.Z);
            double meeting = (cargo - body).Dot(normal);
            if (meeting < _rules.CrateImpactSpeed)
            {
                return false;
            }

            double mass = _props[crate.Prop].Mass;
            double total = mass + _rules.BodyMass;
            double parting = 1.0 + _rules.CrateRestitution;
            body += normal * (parting * mass / total * meeting);
            cargo -= normal * (parting * _rules.BodyMass / total * meeting);
            player.Vel = new Vec3(body.X, player.Vel.Y, body.Y);
            crate.Vel = new Vec3(cargo.X, crate.Vel.Y, cargo.Y);
            if (player.LastHitBy != -1 && tick - player.LastHitAt < _creditWindowTicks)
            {
                crate.ShovedBy = player.LastHitBy;
                crate.ShovedAt = tick;
            }

            return true;
        }

        /// <summary>
        /// Whether a player, not slamming into the crate a contact is with, pushes it before it
        /// — a piece of furniture that gives way (PropKind.GivesWay), the body not held in a
        /// hit-stop: out of it, the two then share the speed into it by their masses, the crate
        /// going on at least at that speed and the body no faster. Movement holds a body
        /// against any other, as a wall would.
        /// </summary>
        public bool Gives(MatchState state, PlayerState player, Surfaces.Contact contact)
        {
            PropState crate = state.Props[contact.Prop];
            if (!_kinds[crate.Prop].GivesWay || player.IsFrozen())
            {
                return false;
            }

            Vec2 normal = contact.Normal;
            player.Pos = player.Pos + (new Vec3(normal.X, 0.0, normal.Y) * contact.Depth);
            Vec2 body = new Vec2(player.Vel.X, player.Vel.Z);
            Vec2 cargo = new Vec2(crate.Vel.X, crate.Vel.Z);
            double into = -body.Dot(normal);
            double ahead = -cargo.Dot(normal);
            if (into <= ahead)
            {
                return true;
            }

            double mass = _props[crate.Prop].Mass;
            double shared = ((_rules.BodyMass * into) + (mass * ahead)) / (_rules.BodyMass + mass);
            body += normal * (into - shared);
            cargo -= normal * (shared - ahead);
            player.Vel = new Vec3(body.X, player.Vel.Y, body.Y);
            crate.Vel = new Vec3(cargo.X, crate.Vel.Y, cargo.Y);
            return true;
        }

        /// <summary>
        /// A railing holds a crate as it holds a body — in the air, only from the side it came
        /// from — unless the crate crosses it at railing_break_speed or more and breaks it, as
        /// a harmless one never does. True when it moved it.
        /// </summary>
        private bool Railings(MatchState state, PropState crate, ShipPose pose, int tick, List<SimEvent> events)
        {
            ShipProp prop = _props[crate.Prop];
            List<Surfaces.Contact> contacts;
            if (crate.Body == PropState.PropBody.Airborne)
            {
                contacts = _surfaces.AirborneRailContacts(
                    crate.Pos, _cameFrom[crate.Prop], prop.Radius, prop.Height, _rules.RailingHeight, _railing);
            }
            else
            {
                contacts = _surfaces.RailContacts(
                    crate.Pos, prop.Radius, crate.Surface, _rules.StepHeight, _rules.RailingHeight, null, _railing);
            }

            bool held = false;
            foreach (Surfaces.Contact contact in contacts)
            {
                double into = -new Vec2(crate.Vel.X, crate.Vel.Z).Dot(contact.Normal);
                if (into >= _rules.RailingBreakSpeed
                    && _solid[crate.Prop] == 1
                    && !_kinds[crate.Prop].Harmless
                    && Damage(state, Rail(contact.Railing), _rules.CrateDamage, pose, tick, events, -1, crate.Prop))
                {
                    continue;
                }

                Hold(crate, contact);
                held = true;
            }

            return held;
        }

        /// <summary>Moves a crate out of a contact in the deck plane and takes the velocity into it.</summary>
        private void Hold(PropState crate, Surfaces.Contact contact)
        {
            // Held as Godot's Vector3 holds it: a crate pinned in a corner just touches both walls,
            // and the float's last digit says which of them the next pass finds it against.
            crate.Pos = (crate.Pos + (new Vec3(contact.Normal.X, 0.0, contact.Normal.Y) * contact.Depth)).Held();
            Vec2 planar = new Vec2(crate.Vel.X, crate.Vel.Z);
            double into = -planar.Dot(contact.Normal);
            if (into > 0.0)
            {
                planar += contact.Normal * into;
                crate.Vel = new Vec3(planar.X, crate.Vel.Y, planar.Y);
            }
        }

        /// <summary>
        /// Every crate against every body on board its circle and height overlap, crate by
        /// crate and seat by seat — a body standing on a crate's lid is not in its way, and a
        /// crate never comes down on a swimmer: it is lost or afloat as it reaches the water.
        /// The crates are crates, this tick's, and those at rest a body stands within reach of
        /// — none other could meet one — and a crate at rest a body meets joins crates (Wake).
        /// </summary>
        private void RunIntoBodies(MatchState state, List<PropState> crates, ShipPose pose, int tick, List<SimEvent> events)
        {
            List<PlayerState> bodies = new List<PlayerState>();
            foreach (PlayerState player in state.Seats)
            {
                if (player.Piece != _piece)
                {
                    continue;
                }

                if (player.IsOut() || player.IsClimbing() || player.Body == PlayerState.PlayerBody.Swimming)
                {
                    continue;
                }

                bodies.Add(player);
            }

            if (bodies.Count == 0)
            {
                return;
            }

            List<int> visit = new List<int>();
            // Once she is in pieces a crate may stand over one piece and be stood on another's
            // Surfaces: the crates at rest are asked of this piece's own, where every loose crate
            // over it not stepped this tick rests (Stirring), as it stood all along.
            bool broken = _pieces != null && _pieces.Count() > 1;
            PropStands grid = broken ? _atRest : _surfaces.Stands;
            foreach (PropState crate in crates)
            {
                visit.Add(crate.Prop);
            }

            foreach (PlayerState player in bodies)
            {
                WithinReach(visit, grid, player, -1);
            }

            visit.Sort();
            double[] box = BoxOf(bodies);
            int at = 0;
            while (at < visit.Count)
            {
                PropState crate = state.Props[visit[at]];
                at += 1;
                if (crate.Prop == (at > 1 ? visit[at - 2] : -1))
                {
                    continue;
                }

                if (_solid[crate.Prop] == 0 || !crate.IsLoose() || _aboard[crate.Prop] == 0)
                {
                    continue;
                }

                ShipProp prop = _props[crate.Prop];
                double reach = prop.Radius + _rules.BodyRadius;
                // Clear of the box round every body, as most crates are: no body within reach.
                double clear = reach + ReachSlack;
                Vec3 pos = crate.Pos;
                if (pos.X <= box[0] - clear
                    || pos.X >= box[1] + clear
                    || pos.Z <= box[2] - clear
                    || pos.Z >= box[3] + clear)
                {
                    continue;
                }

                foreach (PlayerState player in bodies)
                {
                    // Out of reach first: the cheapest test, and most pairs fail it.
                    Vec2 offset = new Vec2(player.Pos.X - crate.Pos.X, player.Pos.Z - crate.Pos.Z);
                    double distance = offset.Length();
                    if (distance >= reach)
                    {
                        continue;
                    }

                    if (player.Pos.Y + _rules.StepHeight >= crate.Pos.Y + prop.Height
                        || player.Pos.Y + _rules.BodyHeight <= crate.Pos.Y
                        // A crawler's head is lower: asked last, it is the dearest test.
                        || player.Pos.Y + _rules.HeightAt(_surfaces, player.Pos) <= crate.Pos.Y)
                    {
                        continue;
                    }

                    Vec2 normal = distance > 0.0 ? offset / distance : Vec2.Right;
                    Wake(crates, crate);
                    Collide(crate, player, normal, reach - distance, tick, events);
                    // Her walls hold the body the crate pushed, and the body the crate.
                    BodyHold.Walled(_surfaces, _rules, player, crate, reach);
                    box = BoxOf(bodies);
                    // The body moved: a later crate at rest it now reaches is asked in its turn.
                    WithinReach(visit, grid, player, crate.Prop);
                }
            }

            foreach (PropState crate in crates)
            {
                StandOne(crate, pose);
            }
        }

        /// <summary>The least and most x and z of bodies' middles.</summary>
        private static double[] BoxOf(List<PlayerState> bodies)
        {
            double[] box =
            {
                double.PositiveInfinity, double.NegativeInfinity, double.PositiveInfinity, double.NegativeInfinity,
            };
            foreach (PlayerState player in bodies)
            {
                box[0] = SimMath.Min(box[0], player.Pos.X);
                box[1] = SimMath.Max(box[1], player.Pos.X);
                box[2] = SimMath.Min(box[2], player.Pos.Z);
                box[3] = SimMath.Max(box[3], player.Pos.Z);
            }

            return box;
        }

        /// <summary>
        /// Adds to visit every crate standing on a grid within reach of a player's circle whose
        /// index is above after, unless it is there already, keeping its order from after on.
        /// </summary>
        private void WithinReach(List<int> visit, PropStands grid, PlayerState player, int after)
        {
            foreach (int index in grid.Near(player.Pos.X, player.Pos.Z, _rules.BodyRadius))
            {
                if (index <= after)
                {
                    continue;
                }

                int at = LowerBound(visit, index);
                if (at < visit.Count && visit[at] == index)
                {
                    continue;
                }

                visit.Insert(at, index);
            }
        }

        /// <summary>
        /// Godot's bsearch over a list: the first place a value could go in keeping the order —
        /// as Godot's binary search steps, whatever order the list is in.
        /// </summary>
        private static int LowerBound(List<int> values, int value)
        {
            int low = 0;
            int high = values.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (values[middle] < value)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        /// <summary>
        /// A crate and a player, an overlap into each other along a normal (from the crate to
        /// the body), part by their masses. Closing at crate_impact_speed or more, a crate not
        /// harmless staggers the body and the two part with crate_restitution of the closing
        /// speed — the body sent away at crate_knockback at the least, held through a hit-stop,
        /// a front brace taking crate_brace_reduction off that; slower, or harmless, it pushes
        /// the body and they go on together. A hit credits the crate, and through it the seat
        /// that shoved it within credit_window — else the seat its own hit within credit_window
        /// credited; a push does the same only over no other credit within credit_window — a
        /// crate drifting into a body a seat has just shoved takes nothing from that seat.
        /// </summary>
        private void Collide(PropState crate, PlayerState player, Vec2 normal, double overlap, int tick, List<SimEvent> events)
        {
            double mass = _props[crate.Prop].Mass;
            double total = mass + _rules.BodyMass;
            Vec3 apart = new Vec3(normal.X, 0.0, normal.Y) * overlap;
            player.Pos += apart * (mass / total);

            // Held as a Godot Vector3 holds it: a body leaning on a laden crate at rest presses
            // it back a few billionths of a metre a tick, which a 32-bit point never takes and
            // a double adds up — the crate crept a tenth of a micron a second under a walker
            // (test_cargo_momentum: a walk does not move a laden crate).
            crate.Pos = (crate.Pos - (apart * (_rules.BodyMass / total))).Held();
            Vec3 moving = player.IsFrozen() ? player.HeldVel : player.Vel;
            Vec2 bodyPlanar = new Vec2(moving.X, moving.Z);
            Vec2 cratePlanar = new Vec2(crate.Vel.X, crate.Vel.Z);
            double closing = (cratePlanar - bodyPlanar).Dot(normal);
            if (closing <= 0.0)
            {
                return;
            }

            bool impact = closing >= _rules.CrateImpactSpeed && !_kinds[crate.Prop].Harmless;
            double parting = 1.0 + (impact ? _rules.CrateRestitution : 0.0);
            cratePlanar -= normal * (parting * _rules.BodyMass / total * closing);
            crate.Vel = new Vec3(cratePlanar.X, crate.Vel.Y, cratePlanar.Y);
            double along = bodyPlanar.Dot(normal);
            double away = along + (parting * mass / total * closing);
            int stop = 0;
            if (impact)
            {
                away = SimMath.Max(away, _rules.CrateKnockback);
                stop = _hitstopTicks;
                if (player.BracedAgainst(normal, _rules.BraceArcDeg))
                {
                    away *= 1.0 - _rules.CrateBraceReduction;
                    stop = _hitstopBracedTicks;
                }

                player.StaggerTicks = SimMath.Max(player.StaggerTicks, _staggerTicks);
                player.Bracing = false;
                events.Add(SimEvent.PropHit(tick, player.Seat, crate.Prop));
            }

            bodyPlanar += normal * (away - along);
            player.Freeze(new Vec3(bodyPlanar.X, moving.Y, bodyPlanar.Y), stop);
            if (!impact && CreditedElsewhere(player, crate.Prop, tick))
            {
                return;
            }

            if (crate.ShovedBy != -1 && tick - crate.ShovedAt < _creditWindowTicks)
            {
                player.LastHitBy = crate.ShovedBy;
            }
            else if (!CreditedTo(player, crate.Prop, tick))
            {
                player.LastHitBy = -1;
            }

            player.LastHitCrate = crate.Prop;
            player.LastHitAt = tick;
        }

        /// <summary>
        /// Whether a player's last hit, within credit_window of a tick, is credited to anything
        /// but a crate.
        /// </summary>
        private bool CreditedElsewhere(PlayerState player, int prop, int tick)
        {
            if (tick - player.LastHitAt >= _creditWindowTicks || player.LastHitCrate == prop)
            {
                return false;
            }

            return player.LastHitBy != -1 || player.LastHitCrate != -1;
        }

        /// <summary>Whether a player's last hit, within credit_window of a tick, is a crate's.</summary>
        private bool CreditedTo(PlayerState player, int prop, int tick)
        {
            return tick - player.LastHitAt < _creditWindowTicks && player.LastHitCrate == prop;
        }

        /// <summary>
        /// What each crate stands on: a grounded one follows its surface within step_height and
        /// goes over an edge deeper than that; a falling one comes down on the highest surface
        /// under it. Never on its own lid. A floating one is the water's (Float).
        /// </summary>
        private void Ground(List<PropState> crates)
        {
            foreach (PropState crate in crates)
            {
                if (crate.Body == PropState.PropBody.Floating)
                {
                    continue;
                }

                if (crate.Body == PropState.PropBody.Grounded)
                {
                    int surface = _surfaces.Under(crate.Pos, _rules.StepHeight, crate.Prop);
                    crate.Surface = surface;
                    if (surface == Surfaces.None)
                    {
                        crate.Body = PropState.PropBody.Airborne;
                        continue;
                    }

                    crate.Pos = crate.Pos.WithY(_surfaces.HeightAt(surface, crate.Pos));
                    continue;
                }

                if (crate.Vel.Y > 0.0)
                {
                    continue;
                }

                Vec3 from = new Vec3(crate.Pos.X, _feetBefore[crate.Prop], crate.Pos.Z);
                int below = _surfaces.Landing(from, crate.Prop);
                if (below == Surfaces.None || crate.Pos.Y > _surfaces.HeightAt(below, crate.Pos))
                {
                    continue;
                }

                crate.Body = PropState.PropBody.Grounded;
                crate.Surface = below;
                crate.Pos = crate.Pos.WithY(_surfaces.HeightAt(below, crate.Pos));
                crate.Vel = crate.Vel.WithY(0.0);
            }
        }

        /// <summary>
        /// A crate with its cell's water deep enough over its underside to lift it
        /// (PropKind.Lift): standing, it floats off its floor; falling, it is lost — or comes
        /// down afloat, if it floats aboard. One afloat rides the water (Float).
        /// </summary>
        private void Sea(List<PropState> crates, ShipPose pose, int tick, List<SimEvent> events)
        {
            List<PropState> lost = new List<PropState>();
            foreach (PropState crate in crates)
            {
                if (crate.Body != PropState.PropBody.Floating)
                {
                    PropKind kind = _kinds[crate.Prop];
                    if (pose.WaterHeight(crate.Pos) - crate.Pos.Y < kind.Lift(_rules))
                    {
                        continue;
                    }

                    if (crate.Body == PropState.PropBody.Airborne && !kind.FloatsAboard)
                    {
                        lost.Add(crate);
                        continue;
                    }

                    crate.Body = PropState.PropBody.Floating;
                    events.Add(SimEvent.PropAfloat(tick, crate.Prop));
                }

                if (Float(crate, pose))
                {
                    lost.Add(crate);
                }
            }

            Lose(lost, tick, events);
        }

        /// <summary>
        /// Floats a crate on its cell's water under a pose: its underside its ride under the
        /// water over its x/z (PropKind.Ride), never under the floor beneath it. Set down on
        /// that floor once the water over it is crate_aground_slack short of lifting it. True
        /// when it is lost: its top at the ceiling over it — for one that floats aboard, never:
        /// pressed under it — or, with none, the water over its floor crate_adrift_depth deep —
        /// or nothing under it at all.
        /// </summary>
        private bool Float(PropState crate, ShipPose pose)
        {
            ShipProp prop = _props[crate.Prop];
            PropKind kind = _kinds[crate.Prop];
            int floorSurface = _surfaces.Landing(crate.Pos, crate.Prop);
            if (floorSurface == Surfaces.None)
            {
                return true;
            }

            double floorHeight = _surfaces.HeightAt(floorSurface, crate.Pos);
            double water = pose.WaterHeight(crate.Pos);
            crate.Surface = floorSurface;
            crate.Vel = crate.Vel.WithY(0.0);
            if (water - floorHeight < kind.Lift(_rules) - _rules.CrateAgroundSlack)
            {
                crate.Body = PropState.PropBody.Grounded;
                crate.Pos = crate.Pos.WithY(floorHeight);
                return false;
            }

            crate.Pos = crate.Pos.WithY(SimMath.Max(water - kind.Ride(_rules, prop.Height), floorHeight));
            Vec3 floorPoint = new Vec3(crate.Pos.X, floorHeight, crate.Pos.Z);
            double roof = _surfaces.Ceiling(floorPoint, _rules.StepHeight);
            if (double.IsPositiveInfinity(roof))
            {
                return water - floorHeight >= _rules.CrateAdriftDepth;
            }

            if (kind.FloatsAboard)
            {
                crate.Pos = crate.Pos.WithY(SimMath.Max(SimMath.Min(crate.Pos.Y, roof - prop.Height), floorHeight));
                return false;
            }

            return crate.Pos.Y + prop.Height >= roof;
        }

        /// <summary>Crates gone into the sea.</summary>
        private void Lose(List<PropState> crates, int tick, List<SimEvent> events)
        {
            foreach (PropState crate in crates)
            {
                crate.Body = PropState.PropBody.Lost;
                crate.Surface = Surfaces.None;
                crate.Vel = Vec3.Zero;
                _atRest.Take(crate.Prop);
                events.Add(SimEvent.PropLost(tick, crate.Prop));
            }
        }

        /// <summary>Hands Surfaces the railings the match has broken and where its crates stand.</summary>
        private void Stand(MatchState state, ShipPose pose)
        {
            if (_pieces == null)
            {
                _surfaces.Honour(pose, _broken, state.Props);
            }
            else
            {
                _pieces.Honour(_piece, pose, _broken, state.Props);
            }
        }

        /// <summary>
        /// Tells Surfaces where a crate alone stands now, under a pose, as Stand would tell it
        /// with the rest.
        /// </summary>
        private void StandOne(PropState crate, ShipPose pose)
        {
            if (_pieces == null)
            {
                _surfaces.Stands.Stand(crate);
            }
            else
            {
                _pieces.Stand(_piece, pose, crate);
            }
        }
    }
}
