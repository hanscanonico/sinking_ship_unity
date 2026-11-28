using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// A bot and the bonuses aboard (#307) as its delayed view shows them (D10) — every one,
    /// walls or not, as the props are: the feed has told every player each one's kind and room.
    /// The bonus it goes for, chosen at a think: of a kind worth something to it — each it takes
    /// adds to those it has, one more of a kind it has worth as much less as it gives less
    /// (BonusKind.NextShare) — a walk of its range or less away — bonus_range_m, grown on a
    /// hull longer than the steamer's
    /// (BotProfile.BonusRange) — while the floor it lies on and the lowest point of its
    /// way there stand bonus_margin_m or more above the water as its view has the water now —
    /// never as the timeline has it next; the best for its worth, less the farther it lies.
    /// Unlike a lifebuoy, it goes down toward the water for one by design. Then the Grab press
    /// that takes it once a press would (GrabReach), never a second before its view shows the
    /// first. And the spare cold meters its own bonuses give it, unspent (Double life): more
    /// time in the sea, which its swim counts on. Nothing here rolls the bot's
    /// stream.
    /// </summary>
    public sealed class BotBonuses
    {
        /// <summary>
        /// The bonus spot of the bonus it goes for, by its index in the layout's, as the last think
        /// chose it; -1 for none.
        /// </summary>
        public int Spot = -1;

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
        /// Picks the bonus to go for at a think, from a seat in a snapshot, among those
        /// found — a search of the graph from where it stands — reaches under
        /// a pose: of a kind worth something to it (Worth), less for each of the kind it has
        /// (BonusKind.NextShare), a walk of its range or less away, its floor and its way there
        /// its margin above the
        /// water (Clear) — the best by its worth, less by up to bonus_walk_share of that
        /// the farther away it lies. Returns its score, that by bonus_weight, or 0 with none to go
        /// for: none, too, off her decks, where a body takes nothing (GrabReach) and her spots are
        /// no points of the frame it finds its way in.
        /// </summary>
        public double Choose(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            WalkSearch found,
            WalkGraph graph,
            ShipPose pose)
        {
            Spot = -1;
            if (_reach == null || (int)me["state"] != (int)PlayerState.PlayerBody.Grounded || found.IsEmpty())
            {
                return 0.0;
            }

            if (((List<int>)seen["up"])[(int)me["piece"]] != (int)Faces.Up.Deck)
            {
                return 0.0;
            }

            Vec3 myPos = (Vec3)me["pos"];
            List<int> held = (List<int>)me["bonuses"];
            double best = 0.0;
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["bonuses"])
            {
                int kind = (int)entry["kind"];
                int has = 0;
                foreach (int mine in held)
                {
                    has += mine == kind ? 1 : 0;
                }

                double gain = Worth(kind) * _kinds[kind].NextShare(has);
                Vec3 at = _layout.BonusSpots[(int)entry["spot"]].Point;
                int zone = graph.ZoneAt(at, graph.Surfaces().Under(at, _rules.StepHeight));
                if (gain <= 0.0 || zone == WalkGraph.None)
                {
                    continue;
                }

                // Past its range, it need not know how far: the search stops there.
                double walked = found.CostTo(zone, _range);
                if (double.IsPositiveInfinity(walked))
                {
                    continue;
                }

                double far = walked + new Vec2(at.X - myPos.X, at.Z - myPos.Z).Length();
                if (far > _range || !Clear(graph, found, zone, at, pose))
                {
                    continue;
                }

                double walk = _profile.BonusWalkShare * far / _range;
                double score = _profile.BonusWeight * gain * (1.0 - walk);
                if (score > best)
                {
                    best = score;
                    Spot = (int)entry["spot"];
                }
            }

            return best;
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

        /// <summary>
        /// The bonus a snapshot has aboard at the spot it goes for, or none: taken, lost, or
        /// none chosen.
        /// </summary>
        public Dictionary<string, object>? Target(Dictionary<string, object> seen)
        {
            if (Spot != -1)
            {
                foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["bonuses"])
                {
                    if ((int)entry["spot"] == Spot)
                    {
                        return entry;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Where it stands to take the bonus it goes for and where that lies, as a snapshot has
        /// it — the one spot: it walks onto it — or empty, the bonus gone.
        /// </summary>
        public Vec3[] Aim(Dictionary<string, object> seen)
        {
            if (Target(seen) == null)
            {
                return Array.Empty<Vec3>();
            }

            Vec3 at = _layout.BonusSpots[Spot].Point;
            return new[] { at, at };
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
            if (Target(seen) == null || (int)seen["tick"] <= _pressedAt)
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
                int takes = _reach!.BonusTaken(player, (int)Faces.Up.Deck, height, aboard, surfaces);
                if (takes == -1 || aboard[takes].Spot != Spot)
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
