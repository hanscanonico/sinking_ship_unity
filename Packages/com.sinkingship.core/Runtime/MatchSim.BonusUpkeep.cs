using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The bonuses lying in a match, tick by tick (#307, #311; Rust ADR 0104, 0105): those the plan
    /// brings, at a spot of her rooms, on her open decks or afloat alongside her; those knocked
    /// loose, dropped and spilled, lying where they fall or riding the water; and those the sea
    /// takes. The Rust game's match_sim/bonus_upkeep.rs, as MatchSim's own.
    /// </summary>
    public sealed partial class MatchSim
    {
        /// <summary>How near to another a bonus on her decks may come, in metres: one per spawn.</summary>
        private const double DeckClear = 0.5;

        /// <summary>How little water under a bonus afloat sets it down on the floor there, in metres.</summary>
        private const double Aground = 0.05;

        /// <summary>How far over where a bonus falls from it looks for the floor it lands on, in metres.</summary>
        private const double FallLift = 0.5;

        /// <summary>The match's bonus plan: what comes when, and what her events spill (Rust ADR 0105).</summary>
        public BonusPlan Plan()
        {
            return _plan;
        }

        /// <summary>
        /// Her footprint, x along her and z across: every platform and room of her layout; an
        /// empty one at her middle for a layout with neither.
        /// </summary>
        private static Rect2 FootprintOf(ShipLayout layout)
        {
            Rect2? all = null;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                all = all == null ? platform.Area : all.Value.Merge(platform.Area);
            }

            foreach (ShipRoom room in layout.Rooms)
            {
                all = all == null ? room.Area : all.Value.Merge(room.Area);
            }

            return all ?? new Rect2(0.0, 0.0, 0.0, 0.0);
        }

        /// <summary>
        /// The sea takes the bonuses at a spot under it, or on no deck standing (#311); a bonus
        /// loose on a deck the sea reaches floats; one afloat drifts and rides the water, set down
        /// where it falls away under it, lost under a ceiling, far off her, or with her piece gone.
        /// </summary>
        private void BonusesKept(ShipPose poseNow, int tick, List<SimEvent> events)
        {
            if (State.Bonuses.Count == 0)
            {
                return;
            }

            BonusRules? rules = Config.BonusRules;
            List<BonusState> kept = new List<BonusState>();
            foreach (BonusState bonus in State.Bonuses)
            {
                bool stays;
                if (bonus.Spot >= 0)
                {
                    stays = KeptAtSpot(bonus, poseNow, tick);
                }
                else if (!bonus.Afloat)
                {
                    stays = KeptOnDeck(bonus, poseNow, tick);
                }
                else
                {
                    stays = rules != null && KeptAfloat(bonus, rules, poseNow, tick);
                }

                if (stays)
                {
                    kept.Add(bonus);
                }
                else
                {
                    events.Add(SimEvent.BonusLost(tick, bonus.Kind, bonus.Spot));
                }
            }

            State.Bonuses = kept;
        }

        /// <summary>
        /// A bonus at its spot, kept while the spot is on a deck standing (SpotPiece) and dry as
        /// the water stands now under the pose, its piece's (Surfaces.Wet).
        /// </summary>
        private bool KeptAtSpot(BonusState bonus, ShipPose poseNow, int tick)
        {
            Vec3 at = Config.Ship.BonusSpots[bonus.Spot].Point;
            int piece = SpotPiece(at, poseNow, tick);
            if (piece == -1 || Surfaces.Wet(at, poseNow.OfPiece(piece)))
            {
                return false;
            }

            bonus.Piece = piece;
            bonus.Pos = at;
            return true;
        }

        /// <summary>A bonus loose on a deck, kept while that deck stands: afloat once the water reaches it.</summary>
        private bool KeptOnDeck(BonusState bonus, ShipPose poseNow, int tick)
        {
            int piece = SpotPiece(bonus.Pos, poseNow, tick);
            if (piece == -1)
            {
                return false;
            }

            bonus.Piece = piece;
            ShipPose pose = poseNow.OfPiece(piece);
            if (Surfaces.Wet(bonus.Pos, pose))
            {
                bonus.Afloat = true;
                bonus.Pos = bonus.Pos.WithY(SimMath.Max(pose.WaterHeight(bonus.Pos), bonus.Pos.Y));
            }

            return true;
        }

        /// <summary>
        /// A bonus afloat: carried by her currents inside her, drifting away from her outside, on
        /// the water's top; set down on a floor the water leaves, lost under a ceiling or far off.
        /// </summary>
        private bool KeptAfloat(BonusState bonus, BonusRules rules, ShipPose poseNow, int tick)
        {
            int piece = AfloatPiece(bonus.Pos, bonus.Piece, poseNow, tick);
            if (piece == -1)
            {
                return false;
            }

            bonus.Piece = piece;
            ShipPose pose = poseNow.OfPiece(piece);
            BonusKind kind = rules.Kinds[bonus.Kind];
            Surfaces deck = DeckOf(piece);
            Vec2 flow = Vec2.Zero;
            if (pose.CellAt(bonus.Pos) != CellMap.None)
            {
                Currents? currents = _hazardsOf.ContainsKey(piece) ? _hazardsOf[piece].Flow : null;
                if (currents != null)
                {
                    flow = currents.At(pose, bonus.Pos);
                }
            }
            else
            {
                flow = AwayFromHer(bonus.Pos) * rules.SeaDrift;
            }

            if (flow != Vec2.Zero)
            {
                Vec3 to = bonus.Pos + (new Vec3(flow.X, 0.0, flow.Y) * Ticks.SecondsPerTick);
                if (!deck.Blocked(bonus.Pos, to, kind.Height, _rules.StepHeight))
                {
                    bonus.Pos = to;
                }
            }

            if (!_footprint.Grow(rules.AdriftAt).HasPoint(new Vec2(bonus.Pos.X, bonus.Pos.Z)))
            {
                return false;
            }

            double water = pose.WaterHeight(bonus.Pos);
            double? floor = FloorUnder(deck, bonus.Pos.WithY(water + Aground));
            if (floor != null && water - floor.Value <= Aground)
            {
                bonus.Afloat = false;
                bonus.Pos = bonus.Pos.WithY(floor.Value);
                return true;
            }

            bonus.Pos = bonus.Pos.WithY(water);
            return deck.Ceiling(bonus.Pos, 0.0) > water + kind.Height;
        }

        /// <summary>
        /// The piece a bonus afloat at a point floats by: the one standing over its x, else its own
        /// while it stands; -1 once that is gone.
        /// </summary>
        private int AfloatPiece(Vec3 at, int own, ShipPose poseNow, int tick)
        {
            int[] standing = poseNow.Standing;
            int piece = Pieces.PieceAt(standing, at.X);
            if (piece == -1 && System.Array.IndexOf(standing, own) >= 0)
            {
                piece = own;
            }

            if (piece == -1)
            {
                return -1;
            }

            int gone = Schedule.PieceGoneTick(piece);
            return gone != -1 && tick >= gone ? -1 : piece;
        }

        /// <summary>The way off her a point outside her drifts: across her, from her middle line.</summary>
        private Vec2 AwayFromHer(Vec3 at)
        {
            return at.Z >= _footprint.GetCenter().Y ? new Vec2(0.0, 1.0) : new Vec2(0.0, -1.0);
        }

        /// <summary>The deck surfaces of a piece of her, her own frame's.</summary>
        private Surfaces DeckOf(int piece)
        {
            return Pieces.Faces(piece).Surfaces((int)Faces.Up.Deck);
        }

        /// <summary>The height of the highest floor of hers — no crate's lid — at or under a point, or null.</summary>
        private static double? FloorUnder(Surfaces surfaces, Vec3 at)
        {
            int under = surfaces.HighestAtOrBelow(at, surfaces.Count());
            return under != Surfaces.None ? surfaces.HeightAt(under, at) : (double?)null;
        }

        /// <summary>
        /// The piece of her a bonus lying at a point lies in on a tick under a pose — or -1
        /// where none may lie any more: on a piece standing on any face but her decks (Faces),
        /// its floors no floors since she turned past them; on a piece gone
        /// (SinkSchedule.PieceGoneTick); or on none, its floor torn away between two
        /// (Pieces.PieceAt).
        /// </summary>
        private int SpotPiece(Vec3 at, ShipPose poseNow, int tick)
        {
            int piece = Pieces.PieceAt(poseNow.Standing, at.X);
            if (piece == -1 || State.Up[piece] != (int)Faces.Up.Deck)
            {
                return -1;
            }

            int gone = Schedule.PieceGoneTick(piece);
            return gone != -1 && tick >= gone ? -1 : piece;
        }

        /// <summary>
        /// The bonuses the plan brings on a tick (BonusPlan), with no ceiling on how many lie in
        /// the match (Rust ADR 0104): each at the open place its pick lands on (OpenPlaces) — or
        /// afloat alongside her, from sea_from of her sinking while fewer than sea_least float off
        /// her, or with no place open, when the rules keep any there (Rust ADR 0105); else that one
        /// never comes.
        /// </summary>
        private void BonusesCome(ShipPose poseNow, int tick, List<SimEvent> events)
        {
            List<int> due = _plan.Due(tick);
            if (due.Count == 0)
            {
                return;
            }

            BonusRules rules = Config.BonusRules!;
            foreach (int planned in due)
            {
                bool late = tick >= rules.SeaFrom * Schedule.EndTick();
                bool toSea = rules.SeaLeast > 0 && late && AfloatOff() < rules.SeaLeast;
                BonusState? made = null;
                if (!toSea)
                {
                    List<Place> open = OpenPlaces(poseNow, tick, rules.DeckSpots);
                    if (open.Count != 0)
                    {
                        Place place = open[Picked(_plan.Picks[planned], open.Count)];
                        if (place.Spot >= 0)
                        {
                            Vec3 at = Config.Ship.BonusSpots[place.Spot].Point;
                            made = new BonusState(planned, 0, place.Spot);
                            made.Piece = SpotPiece(at, poseNow, tick);
                            made.Pos = at;
                        }
                        else
                        {
                            made = BonusState.Loose(0, -1, SpotPiece(place.At, poseNow, tick), place.At, false);
                        }
                    }
                }

                if (made == null && rules.SeaLeast > 0)
                {
                    made = Alongside(rules, _plan.Seas[planned], poseNow, tick);
                }

                if (made == null)
                {
                    continue;
                }

                made.Planned = planned;
                made.Kind = _plan.Kinds[planned];
                made.Id = State.NextBonusId();
                events.Add(SimEvent.BonusCame(tick, made.Kind, made.Spot));
                State.Bonuses.Add(made);
            }
        }

        /// <summary>The place among count a pick, 0…1, lands on (BonusPlan.SpotOf's rule).</summary>
        private static int Picked(double pick, int count)
        {
            return SimMath.Min(SimMath.FloorToInt(pick * count), count - 1);
        }

        /// <summary>How many bonuses float off her: afloat outside her footprint.</summary>
        private int AfloatOff()
        {
            int count = 0;
            foreach (BonusState bonus in State.Bonuses)
            {
                if (bonus.Afloat && !_footprint.HasPoint(new Vec2(bonus.Pos.X, bonus.Pos.Z)))
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>A bonus afloat sea_off off her side: along her and on the side sea, 0…1, says.</summary>
        private BonusState? Alongside(BonusRules rules, double sea, ShipPose poseNow, int tick)
        {
            Rect2 her = _footprint;
            double twice = sea * 2.0;
            double along = SimMath.Lerp(her.Position.X, her.End.X, twice - SimMath.Floor(twice));
            double across = sea < 0.5 ? her.Position.Y - rules.SeaOff : her.End.Y + rules.SeaOff;
            Vec3 at = new Vec3(along, 0.0, across);
            int piece = AfloatPiece(at, -1, poseNow, tick);
            if (piece == -1)
            {
                return null;
            }

            return BonusState.Loose(0, -1, piece, at.WithY(poseNow.OfPiece(piece).WaterHeight(at)), true);
        }

        /// <summary>Where a planned bonus may come: a bonus spot of her rooms, or a point of her open decks.</summary>
        private readonly struct Place
        {
            /// <summary>The spot, by its index in her layout; -1 for a point of her decks.</summary>
            public readonly int Spot;
            public readonly Vec3 At;

            public Place(int spot, Vec3 at)
            {
                Spot = spot;
                At = at;
            }
        }

        /// <summary>
        /// The places a planned bonus may come on a tick under a pose: her bonus spots, by their
        /// index in her layout, in its order — those no bonus lies at, where one may still lie
        /// (SpotPiece), whose room has no water standing anywhere on its floor (Surfaces.FloorWet) —
        /// on the part of it on that piece, in that piece's water (Pieces.OnPiece) — as the water
        /// stands now, never as the timeline has it next (D10); then, with decks, her spawns, dry
        /// and clear of bonuses (Rust ADR 0104).
        /// </summary>
        private List<Place> OpenPlaces(ShipPose poseNow, int tick, bool decks)
        {
            List<Place> open = new List<Place>();
            for (int spot = 0; spot < Config.Ship.BonusSpots.Count; spot++)
            {
                bool lies = false;
                foreach (BonusState bonus in State.Bonuses)
                {
                    lies = lies || bonus.Spot == spot;
                }

                ShipBonusSpot at = Config.Ship.BonusSpots[spot];
                int piece = lies ? -1 : SpotPiece(at.Point, poseNow, tick);
                if (piece == -1)
                {
                    continue;
                }

                ShipRoom room = Config.Ship.Rooms[at.Room];
                Rect2 floor = Pieces.OnPiece(room.Area, piece);
                if (!Surfaces.FloorWet(floor, room.FloorHeight, poseNow.OfPiece(piece)))
                {
                    open.Add(new Place(spot, at.Point));
                }
            }

            if (!decks)
            {
                return open;
            }

            foreach (Vec3 at in Config.Ship.Spawns)
            {
                int piece = SpotPiece(at, poseNow, tick);
                bool near = false;
                foreach (BonusState bonus in State.Bonuses)
                {
                    near = near || bonus.Point(Config.Ship).DistanceTo(at) < DeckClear;
                }

                if (piece != -1 && !near && !Surfaces.Wet(at, poseNow.OfPiece(piece)))
                {
                    open.Add(new Place(-1, at));
                }
            }

            return open;
        }

        /// <summary>
        /// A bonus knocked out of a seat's hands on this tick, landing as the tick ends: which
        /// seat, by whose shove, the kind, and the way the shove sent it, in her space.
        /// </summary>
        private readonly struct Loosened
        {
            public readonly int Seat;
            public readonly int By;
            public readonly int Kind;
            public readonly Vec2 Way;

            public Loosened(int seat, int by, int kind, Vec2 way)
            {
                Seat = seat;
                By = by;
                Kind = kind;
                Way = way;
            }
        }

        /// <summary>
        /// Takes knocked_loose bonuses, fewer by those its Steadies keep (SeatRules.KeepsHeld,
        /// Rust ADR 0139), out of a seat's hands, which drawn from a stream of the tick and seat,
        /// for a shove by a seat sending it way in its piece's frame: each lands as the tick ends
        /// (BonusesLoosed).
        /// </summary>
        private void KnockLoose(PlayerState player, int by, Vec2 way, int tick, List<SimEvent> events)
        {
            BonusRules? rules = Config.BonusRules;
            if (rules == null)
            {
                return;
            }

            int count = rules.KnockedLoose - SeatRulesOf(player).KeepsHeld;
            if (count <= 0 || player.Bonuses.Count == 0)
            {
                return;
            }

            Vec3 turned = Faces.ToShip(UpOf(player.Piece)) * new Vec3(way.X, 0.0, way.Y);
            Vec2 inHer = new Vec2(turned.X, turned.Z).Normalized();
            SimRng stream = SeedStreams.Derive(Config.MatchSeed, "bonus loose " + tick + " " + player.Seat);
            for (int made = 0; made < count; made++)
            {
                if (player.Bonuses.Count == 0)
                {
                    break;
                }

                int at = stream.RandiRange(0, player.Bonuses.Count - 1);
                int kind = player.Bonuses[at];
                player.Bonuses.RemoveAt(at);
                events.Add(SimEvent.BonusKnockedLoose(tick, player.Seat, kind, by));
                _loosened.Add(new Loosened(player.Seat, by, kind, inHer));
            }

            Rerule(player);
        }

        /// <summary>
        /// A seat going out drops every bonus it has, where it is, as the tick ends (Rust ADR
        /// 0105); the rules without drops let them go with it.
        /// </summary>
        private void DropAll(PlayerState player, int tick, List<SimEvent> events)
        {
            bool drops = Config.BonusRules != null && Config.BonusRules.DropOnOut;
            List<int> held = new List<int>(player.Bonuses);
            player.Bonuses.Clear();
            if (!drops || held.Count == 0)
            {
                return;
            }

            foreach (int kind in held)
            {
                events.Add(SimEvent.BonusDropped(tick, player.Seat, kind));
            }

            _dropped.Add(new KeyValuePair<int, List<int>>(player.Seat, held));
        }

        /// <summary>
        /// A bonus falling as the tick ends: from where toward where, its kind, whether it comes
        /// aboard anew (spilled), and the seat it was knocked from and its shover, if knocked loose.
        /// </summary>
        private sealed class Fall
        {
            public readonly Vec3 From;
            public readonly Vec3 To;
            public readonly int Kind;
            public readonly bool Came;
            public int Loser = -1;
            public int Knocker = -1;

            public Fall(Vec3 from, Vec3 to, int kind, bool came)
            {
                From = from;
                To = to;
                Kind = kind;
                Came = came;
            }
        }

        /// <summary>
        /// Lands what came loose on the tick — knocked out of hands, flying their way; dropped by
        /// seats going out; spilled by her events, the plan's and lifted crates' — each on the
        /// floor it falls on, or afloat; one with no piece of her under it is lost.
        /// </summary>
        private void BonusesLoosed(ShipPose poseNow, int tick, List<SimEvent> events)
        {
            List<Loosened> loosened = new List<Loosened>(_loosened);
            List<KeyValuePair<int, List<int>>> dropped = new List<KeyValuePair<int, List<int>>>(_dropped);
            _loosened.Clear();
            _dropped.Clear();
            BonusRules? rules = Config.BonusRules;
            if (rules == null)
            {
                return;
            }

            List<Fall> falls = new List<Fall>();
            foreach (Loosened loose in loosened)
            {
                Vec3 from = SeatInHer(State.Seats[loose.Seat]);
                Vec3 to = from + (new Vec3(loose.Way.X, 0.0, loose.Way.Y) * rules.KnockFlight);
                Fall fall = new Fall(from, to, loose.Kind, false);
                fall.Loser = loose.Seat;
                fall.Knocker = loose.By;
                falls.Add(fall);
            }

            foreach (KeyValuePair<int, List<int>> drop in dropped)
            {
                Vec3 from = SeatInHer(State.Seats[drop.Key]);
                foreach (int kind in drop.Value)
                {
                    falls.Add(new Fall(from, from, kind, false));
                }
            }

            foreach (int index in _plan.SpillsDue(tick))
            {
                BonusPlan.Spill spill = _plan.Spills[index];
                falls.Add(new Fall(spill.From, spill.From, spill.Kind, true));
            }

            CargoSpills(rules, tick, events, falls);
            foreach (Fall fall in falls)
            {
                BonusState? bonus = FallTo(rules, fall.From, fall.To, fall.Kind, poseNow, tick);
                if (bonus == null)
                {
                    events.Add(SimEvent.BonusLost(tick, fall.Kind, -1));
                    continue;
                }

                bonus.Id = State.NextBonusId();
                if (fall.Came)
                {
                    events.Add(SimEvent.BonusCame(tick, fall.Kind, -1));
                }

                if (fall.Loser != -1)
                {
                    bonus.Loosed = tick;
                    bonus.Loser = fall.Loser;
                    bonus.Knocker = fall.Knocker;
                }

                State.Bonuses.Add(bonus);
            }
        }

        /// <summary>Where a seat stands in her space, out of its piece's frame while that piece is turned.</summary>
        private Vec3 SeatInHer(PlayerState player)
        {
            return Faces.ToShip(UpOf(player.Piece)) * player.Pos;
        }

        /// <summary>The way up a piece of her stands now (MatchState.Up); a deck's for none.</summary>
        private int UpOf(int piece)
        {
            return piece >= 0 && piece < State.Up.Count ? State.Up[piece] : (int)Faces.Up.Deck;
        }

        /// <summary>
        /// The bonuses spilled by the crates and furniture of hers the water lifted off their
        /// floors on the tick (PropAfloat) — none a hand may hold — each by spill_cargo, from a
        /// stream of the tick and crate.
        /// </summary>
        private void CargoSpills(BonusRules rules, int tick, List<SimEvent> events, List<Fall> falls)
        {
            if (rules.SpillCargo <= 0.0)
            {
                return;
            }

            double total = 0.0;
            foreach (double odd in rules.Odds)
            {
                total += odd;
            }

            foreach (SimEvent simEvent in events)
            {
                if (simEvent.Kind != SimEvent.EventKind.PropAfloat || simEvent.Tick != tick)
                {
                    continue;
                }

                PropKind? kind = _kinds[simEvent.Prop];
                bool holdable = kind != null && kind.Holdable;
                SimRng stream = SeedStreams.Derive(Config.MatchSeed, "bonus spill " + tick + " " + simEvent.Prop);
                if (holdable || stream.Randf() >= rules.SpillCargo)
                {
                    continue;
                }

                Vec3 at = State.Props[simEvent.Prop].Pos;
                int count = stream.RandiRange(1, rules.SpillMost);
                for (int made = 0; made < count; made++)
                {
                    int spilled = BonusPlan.Kind(rules.Odds, stream.Randf() * total);
                    double x = stream.RandfRange(-rules.SpillSpread, rules.SpillSpread);
                    double z = stream.RandfRange(-rules.SpillSpread, rules.SpillSpread);
                    falls.Add(new Fall(at, at + new Vec3(x, 0.0, z), spilled, true));
                }
            }
        }

        /// <summary>
        /// A bonus of a kind falling from a point toward another, short of a wall on the way: lying
        /// on the floor of hers it lands on, dry; else afloat on the water there. Null off every
        /// piece of her standing.
        /// </summary>
        private BonusState? FallTo(BonusRules rules, Vec3 from, Vec3 to, int kind, ShipPose poseNow, int tick)
        {
            int piece = AfloatPiece(to, -1, poseNow, tick);
            if (piece == -1)
            {
                return null;
            }

            Surfaces deck = DeckOf(piece);
            double tall = rules.Kinds[kind].Height;
            if (to != from && deck.Blocked(from, to, tall, _rules.StepHeight))
            {
                to = from;
            }

            ShipPose pose = poseNow.OfPiece(piece);
            Vec3 drop = to.WithY(SimMath.Max(from.Y, to.Y) + FallLift);
            double? floor = FloorUnder(deck, drop);
            if (floor != null)
            {
                Vec3 at = to.WithY(floor.Value);
                bool onDeck = State.Up[piece] == (int)Faces.Up.Deck;
                if (onDeck && !Surfaces.Wet(at, pose))
                {
                    return BonusState.Loose(kind, -1, piece, at, false);
                }

                double water = SimMath.Max(pose.WaterHeight(at), floor.Value);
                return BonusState.Loose(kind, -1, piece, at.WithY(water), true);
            }

            return BonusState.Loose(kind, -1, piece, to.WithY(pose.WaterHeight(drop)), true);
        }
    }
}
