using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// A bot and the bonuses aboard (#307) as its delayed view shows them (D10) — every one,
    /// walls or not, as the props are: the feed has told every player each one's kind and room.
    /// The bonus it goes for, chosen at a think: of a kind worth something to it — each it takes
    /// adds the whole of what one gives to those it has (Rust ADR 0104), so one more of a kind it
    /// has is worth as much as the first — a walk of its range or less away — bonus_range_m, grown on a
    /// hull longer than the steamer's
    /// (BotProfile.BonusRange) — while the floor it lies on and the lowest point of its
    /// way there stand bonus_margin_m or more above the water as its view has the water now —
    /// never as the timeline has it next; the best for its worth, less the farther it lies.
    /// Unlike a lifebuoy, it goes down toward the water for one by design. Then the Grab press
    /// that takes it once a press would (GrabReach), never a second before its view shows the
    /// first. A bonus knocked loose it closes in on as it settles, and lets lie a while rather
    /// than stand on one knocked from it or by it; one it gets no nearer to for bonus_give_up_s
    /// it lets be for bonus_forsake_s, with every other by it (Rust ADR 0113). In the sea it
    /// swims for a bonus afloat within bonus_swim_m (Rust ADR 0105). And the spare cold meters its
    /// own bonuses give it, unspent (Double life): more time in the sea, which its swim counts
    /// on. Nothing here rolls the bot's stream.
    /// </summary>
    public sealed class BotBonuses
    {
        /// <summary>
        /// The bonus it goes for on her decks, by its id (BonusState.Id), as the last think chose
        /// it; -1 for none.
        /// </summary>
        public int Target = -1;

        private readonly int _seat;
        private readonly BotProfile _profile;

        /// <summary>How far a walk it goes for a bonus on her hull (BotProfile.BonusRange).</summary>
        private readonly double _range;
        private readonly BrawlRules _rules;
        private readonly ShipLayout _layout;

        /// <summary>What a Grab press reaches, in a match played with bonuses; null in one without.</summary>
        private readonly GrabReach? _reach;

        /// <summary>The kinds of the match's bonuses (BonusRules.Kinds): none in a match without bonuses.</summary>
        private readonly List<BonusKind> _kinds = new List<BonusKind>();

        /// <summary>The props a hand may hold (GrabReach.HoldableOf).</summary>
        private readonly List<int> _holdable;

        /// <summary>The tick of its last Grab press, or -1.</summary>
        private int _pressedAt = -1;

        /// <summary>
        /// The bonus it is going for, the shortest way to it it has had and when it last got
        /// nearer; and the bonuses it lets be, each till a tick (Rust ADR 0113).
        /// </summary>
        private int _chasing = -1;
        private double _nearest = double.PositiveInfinity;
        private int _nearerAt;
        private readonly List<KeyValuePair<int, int>> _forsaken = new List<KeyValuePair<int, int>>();

        /// <summary>The way to the bonus the last pick chose, m.</summary>
        private double _targetFar = double.PositiveInfinity;

        /// <summary>
        /// The bonuses of a seat's bot in a match on a layout under the rules,
        /// played with bonusRules (null for none).
        /// </summary>
        public BotBonuses(int seat, BotProfile profile, BrawlRules rules, ShipLayout layout, BonusRules? bonusRules)
        {
            _seat = seat;
            _profile = profile;
            _rules = rules;
            _layout = layout;
            double hull = layout.Structure != null ? layout.Structure.Length() : 0.0;
            _range = profile.BonusRange(hull);
            if (bonusRules != null)
            {
                _reach = new GrabReach(layout, rules, bonusRules);
                _kinds.AddRange(bonusRules.Kinds);
            }

            _holdable = GrabReach.HoldableOf(layout);
        }

        /// <summary>
        /// Picks the bonus to go for at a think among those found reaches (ChooseAmong); going,
        /// whether it was going for one, holds its way to that to account: no nearer for
        /// bonus_give_up_s, it lets that one be, and every other lying by it, for bonus_forsake_s
        /// (Rust ADR 0113). Returns its score by bonus_weight, or 0 with none.
        /// </summary>
        public double Choose(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            WalkSearch found,
            WalkGraph graph,
            ShipPose pose,
            bool going)
        {
            int now = (int)seen["tick"];
            _forsaken.RemoveAll(entry => entry.Value <= now);
            double best = ChooseAmong(seen, me, found, graph, pose);
            if (Target == -1 || !going || Target != _chasing)
            {
                _chasing = going ? Target : -1;
                _nearest = _targetFar;
                _nearerAt = now;
                return best;
            }

            if (_targetFar < _nearest - _profile.BonusNearerM)
            {
                _nearest = _targetFar;
                _nearerAt = now;
            }
            else if (_profile.BonusGiveUpS > 0.0 && now - _nearerAt >= Ticks.FromSeconds(_profile.BonusGiveUpS))
            {
                // And every other lying by it: what kept it off one keeps it off them.
                int until = now + Ticks.FromSeconds(_profile.BonusForsakeS);
                List<Dictionary<string, object>> bonuses = (List<Dictionary<string, object>>)seen["bonuses"];
                Vec3? givenUp = null;
                foreach (Dictionary<string, object> entry in bonuses)
                {
                    if ((int)entry["id"] == Target)
                    {
                        givenUp = BonusState.PointOf(entry, _layout);
                        break;
                    }
                }

                foreach (Dictionary<string, object> entry in bonuses)
                {
                    Vec3? at = BonusState.PointOf(entry, _layout);
                    bool byIt = givenUp != null && at != null && at.Value.DistanceTo(givenUp.Value) <= _profile.BonusByItM;
                    int id = (int)entry["id"];
                    if (id == Target || byIt)
                    {
                        _forsaken.Add(new KeyValuePair<int, int>(id, until));
                    }
                }

                _chasing = -1;
                return ChooseAmong(seen, me, found, graph, pose);
            }

            return best;
        }

        /// <summary>
        /// The bonus to go for, from a seat in a snapshot, among those found — a search of the
        /// graph from where it stands — reaches under a pose: lying on its piece of her, not
        /// afloat, not one it lets be, of a kind worth something to it (Worth), one more of a kind
        /// it has worth as much as the first (Rust ADR 0104), a walk of its range or less away, not
        /// one knocked loose that opens to it long after it would get there (WaitsLong), its floor
        /// and its way there its margin above the water (Clear) — the best by its worth, less by up
        /// to bonus_walk_share of that the farther away it lies; the way to it in _targetFar.
        /// Returns its score, that by bonus_weight, or 0 with none to go for: none, too, off her
        /// decks, where a body takes nothing (GrabReach) and her spots are no points of the frame
        /// it finds its way in.
        /// </summary>
        private double ChooseAmong(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            WalkSearch found,
            WalkGraph graph,
            ShipPose pose)
        {
            Target = -1;
            _targetFar = double.PositiveInfinity;
            if (_reach == null || (int)me["state"] != (int)PlayerState.PlayerBody.Grounded || found.IsEmpty())
            {
                return 0.0;
            }

            if (((List<int>)seen["up"])[(int)me["piece"]] != (int)Faces.Up.Deck)
            {
                return 0.0;
            }

            Vec3 myPos = (Vec3)me["pos"];
            int myPiece = (int)me["piece"];
            double range = _range * Finding(me);
            double best = 0.0;
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["bonuses"])
            {
                if ((bool)entry["afloat"] || (int)entry["piece"] != myPiece)
                {
                    continue;
                }

                double gain = Worth((int)entry["kind"]);
                Vec3? lies = BonusState.PointOf(entry, _layout);
                if (lies == null)
                {
                    continue;
                }

                Vec3 at = lies.Value;
                int zone = graph.ZoneAt(at, graph.Surfaces().Under(at, _rules.StepHeight));
                int id = (int)entry["id"];
                if (gain <= 0.0 || zone == WalkGraph.None || LetsBe(id))
                {
                    continue;
                }

                // Past its range, it need not know how far: the search stops there.
                double walked = found.CostTo(zone, range);
                if (double.IsPositiveInfinity(walked))
                {
                    continue;
                }

                double far = walked + new Vec2(at.X - myPos.X, at.Z - myPos.Z).Length();
                if (far > range || WaitsLong(seen, entry, far / _rules.WalkSpeed) || !Clear(graph, found, zone, at, pose))
                {
                    continue;
                }

                double walk = _profile.BonusWalkShare * far / range;
                double score = _profile.BonusWeight * gain * (1.0 - walk);
                if (score > best)
                {
                    best = score;
                    Target = id;
                    _targetFar = far;
                }
            }

            return best;
        }

        /// <summary>Whether it lets a bonus be, by its id, for now (Choose).</summary>
        private bool LetsBe(int id)
        {
            foreach (KeyValuePair<int, int> forsaken in _forsaken)
            {
                if (forsaken.Key == id)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a bonus of a snapshot, knocked loose, opens to it (Rust ADR 0113) longer after it
        /// would get there, seconds off, than a settle: one knocked from it or by it, it lets lie a
        /// while rather than stand on it; one settling, it closes in on.
        /// </summary>
        private bool WaitsLong(Dictionary<string, object> seen, Dictionary<string, object> entry, double seconds)
        {
            if (_reach == null)
            {
                return false;
            }

            int opens = BonusState.FromDict(entry).OpenTo(_seat, _reach.Waits);
            return OpensLongAfter(opens, (int)seen["tick"], seconds);
        }

        /// <summary>
        /// Whether a bonus opening on a tick opens past a settle after the bot, seconds off on now,
        /// would reach it.
        /// </summary>
        private bool OpensLongAfter(int opens, int now, double seconds)
        {
            return _reach != null
                && opens > now
                && Ticks.ToSeconds(opens - now) - seconds > Ticks.ToSeconds(_reach.Waits.Settle);
        }

        /// <summary>
        /// How much farther than its own range it looks for bonuses, on her decks and afloat, by
        /// the Finders it holds (BotProfile.Finding; the Rust game's ADR 0111).
        /// </summary>
        public double Finding(Dictionary<string, object> me)
        {
            int finds = 0;
            foreach (int kind in (List<int>)me["bonuses"])
            {
                finds += _kinds[kind].Finds;
            }

            return _profile.Finding(finds);
        }

        /// <summary>
        /// What a bonus of a kind — by its index among the match's bonus kinds, -1 for none
        /// — is worth to the bot: its tier's worth for the kind (BotProfile.WorthOf), nothing
        /// for one it leaves out.
        /// </summary>
        public double Worth(int kind)
        {
            if (kind == -1)
            {
                return 0.0;
            }

            return _profile.WorthOf(_kinds[kind]);
        }

        /// <summary>Whether the last think chose a bonus to go for.</summary>
        public bool Goes()
        {
            return Target != -1;
        }

        /// <summary>
        /// The bonus a snapshot has lying on her decks that it goes for, or none: taken, lost,
        /// afloat or none chosen.
        /// </summary>
        public Dictionary<string, object>? TargetIn(Dictionary<string, object> seen)
        {
            if (Target != -1)
            {
                foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["bonuses"])
                {
                    if ((int)entry["id"] == Target && !(bool)entry["afloat"])
                    {
                        return entry;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Where it stands to take the bonus it goes for and where that lies, as a snapshot has
        /// it — the one point: it walks onto it — or empty, the bonus gone.
        /// </summary>
        public Vec3[] Aim(Dictionary<string, object> seen)
        {
            Dictionary<string, object>? entry = TargetIn(seen);
            Vec3? at = entry == null ? null : BonusState.PointOf(entry, _layout);
            if (at == null)
            {
                return Array.Empty<Vec3>();
            }

            return new[] { at.Value, at.Value };
        }

        /// <summary>
        /// In the sea: the bonus afloat on its piece worth the most to it within bonus_swim_m, less
        /// the farther it lies, that its cold lasts the swim to twice over, not one that opens to
        /// it long after it would get there (Rust ADR 0105, 0113) — where it lies, and the Grab press
        /// that takes it now, or 0 — or null, to make for a way out instead.
        /// </summary>
        public KeyValuePair<Vec3, int>? SwimFor(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            Vec3 nowPos,
            int look,
            Surfaces surfaces,
            double swimSpeed,
            int tick)
        {
            double range = _profile.BonusSwimM * Finding(me);
            int piece = (int)me["piece"];
            if (_reach == null || range <= 0.0 || ((List<int>)seen["up"])[piece] != (int)Faces.Up.Deck)
            {
                return null;
            }

            double cold = (double)me["cold"] + Spare(me);
            double best = 0.0;
            int chosen = -1;
            List<BonusState> aboard = new List<BonusState>();
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["bonuses"])
            {
                aboard.Add(BonusState.FromDict(entry));
            }

            for (int index = 0; index < aboard.Count; index++)
            {
                BonusState bonus = aboard[index];
                double worth = Worth(bonus.Kind);
                if (!bonus.Afloat || bonus.Piece != piece || worth <= 0.0)
                {
                    continue;
                }

                double far = new Vec2(bonus.Pos.X - nowPos.X, bonus.Pos.Z - nowPos.Z).Length();
                int opens = bonus.OpenTo(_seat, _reach.Waits);
                if (far > range || far / swimSpeed * 2.0 >= cold || OpensLongAfter(opens, (int)seen["tick"], far / swimSpeed))
                {
                    continue;
                }

                double score = worth * (1.0 - (_profile.BonusWalkShare * far / range));
                if (score > best)
                {
                    best = score;
                    chosen = index;
                }
            }

            if (chosen == -1)
            {
                return null;
            }

            Vec3 at = aboard[chosen].Pos;
            if ((int)seen["tick"] <= _pressedAt)
            {
                return new KeyValuePair<Vec3, int>(at, 0);
            }

            PlayerState player = PlayerState.FromDict(me);
            player.Pos = nowPos;
            player.Facing = InputFrame.YawAngle(look);
            if (_reach.BonusTaken(player, (int)Faces.Up.Deck, _rules.BodyHeight, tick, aboard, surfaces) != chosen)
            {
                return new KeyValuePair<Vec3, int>(at, 0);
            }

            _pressedAt = tick;
            return new KeyValuePair<Vec3, int>(at, InputFrame.Grab);
        }

        /// <summary>
        /// A Grab press on a tick when a press by the bot — a seat in a snapshot,
        /// carried to a point and looking a yaw — would take the bonus it goes for,
        /// as the surfaces have her; else nothing. None while its view predates its last. A
        /// press that reaches no bonus lets go of what the hands hold: holding a prop, it presses
        /// only once a press would take the bonus from where its view shows it, too.
        /// </summary>
        public int Grab(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            Vec3 nowPos,
            int look,
            Surfaces surfaces,
            int tick)
        {
            if (TargetIn(seen) == null || (int)seen["tick"] <= _pressedAt)
            {
                return 0;
            }

            List<BonusState> aboard = new List<BonusState>();
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["bonuses"])
            {
                aboard.Add(BonusState.FromDict(entry));
            }

            PlayerState player = PlayerState.FromDict(me);
            player.Facing = InputFrame.YawAngle(look);
            List<Vec3> from = new List<Vec3> { nowPos };
            if (PropState.HeldIn(seen, _seat, _holdable) != -1)
            {
                from.Add(player.Pos);
            }

            foreach (Vec3 at in from)
            {
                player.Pos = at;
                double height = _rules.HeightAt(surfaces, at);
                int takes = _reach!.BonusTaken(player, (int)Faces.Up.Deck, height, tick, aboard, surfaces);
                if (takes == -1 || aboard[takes].Id != Target)
                {
                    return 0;
                }
            }

            _pressedAt = tick;
            return InputFrame.Grab;
        }

        /// <summary>
        /// The seconds of cold the spare meters a seat's bonuses give it add while unspent
        /// (Double life): a whole cold meter more each, as the sim counts them
        /// (MatchVerdict.ColdLeft); none without one.
        /// </summary>
        public double Spare(Dictionary<string, object> me)
        {
            int spares = 0;
            foreach (int kind in (List<int>)me["bonuses"])
            {
                if (_kinds[kind].SpareMeter)
                {
                    spares += 1;
                }
            }

            return _rules.ColdMeter * spares;
        }

        /// <summary>
        /// How high above the water there is in her now under a pose the floor under a body
        /// at a point in the layout's room of an index — None on an open deck — stands
        /// (ShipPose.AboveWaterHeld): a room's by its lowest corner, where the water comes in
        /// first, an open deck's where the body stands. A dry room
        /// on dry cells stands clear of any water, however far below the sea outside her it lies
        /// (#340); a room with water in it, or in a cell under it, as far as its floor is over that.
        /// A room's corners are where a body's middle can come to, a body's radius in from the
        /// middle of its walls its area runs out to: at her shell that middle lies past her cells,
        /// where the sea outside her would read as water in the room (#491).
        /// </summary>
        public double FloorHeld(int roomIndex, Vec3 at, ShipPose pose)
        {
            if (roomIndex < 0 || roomIndex >= _layout.Rooms.Count)
            {
                return pose.AboveWaterHeld(at);
            }

            ShipRoom room = _layout.Rooms[roomIndex];
            Vec2 size = room.Area.Size;
            Vec2 inset = new Vec2(
                SimMath.Min(_rules.BodyRadius, size.X * 0.5), SimMath.Min(_rules.BodyRadius, size.Y * 0.5));
            Rect2 inside = new Rect2(room.Area.Position + inset, size - (inset * 2.0));
            double lowest = double.PositiveInfinity;
            Vec2[] corners =
            {
                inside.Position,
                new Vec2(inside.End.X, inside.Position.Y),
                inside.End,
                new Vec2(inside.Position.X, inside.End.Y),
            };
            foreach (Vec2 corner in corners)
            {
                Vec3 point = new Vec3(corner.X, room.FloorHeight, corner.Y);
                lowest = SimMath.Min(lowest, pose.AboveWaterHeld(point));
            }

            return lowest;
        }

        /// <summary>
        /// Whether the floor of a zone, where a bonus lies at a point, and the lowest point
        /// of the way found has to it — both ends of every portal on it, and the floor of
        /// every room it enters — stand bonus_margin_m or more above the water there is in her under
        /// a pose (FloorHeld): the water as it stands now, never as the timeline has it next.
        /// </summary>
        private bool Clear(WalkGraph graph, WalkSearch found, int zone, Vec3 at, ShipPose pose)
        {
            double margin = _profile.BonusMarginM;
            if (FloorHeld(graph.RoomOf(zone), at, pose) < margin)
            {
                return false;
            }

            foreach (WalkGraph.Portal leg in graph.RouteIn(found, zone))
            {
                int room = graph.RoomOf(leg.ToZone);
                if (room != WalkGraph.None && FloorHeld(room, Vec3.Zero, pose) < margin)
                {
                    return false;
                }

                Vec3[] ends = { leg.Entry, leg.Exit };
                foreach (Vec3 end in ends)
                {
                    if (pose.AboveWaterHeld(end) < margin)
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
