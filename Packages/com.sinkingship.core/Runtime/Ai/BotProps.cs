using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// A bot and her props (#273) as its delayed view shows them (D10) — every prop seen,
    /// walls or not, as the cargo is: what it holds; the lifebuoy it goes for, once
    /// buoy_from of her decks are under water and its hands are empty — the nearest it can
    /// walk to within buoy_range_m, hung on its span, lying loose or afloat at hand — and the
    /// Grab press that takes it once a press would (GrabReach), never a second before its
    /// view shows the first; whether, of a profile that steals, it would charge a seat for the
    /// ring in its hands, once it would go for one itself; and the rules as they stand for it
    /// with what it holds and its bonus (SeatRules) — whether it may brace, how fast its cold
    /// drains in the sea, how high it climbs out of it, the slope it holds on. Nothing here
    /// rolls the bot's stream.
    /// </summary>
    public sealed class BotProps
    {
        private readonly int _seat;
        private readonly BotProfile _profile;
        private readonly BrawlRules _rules;
        private readonly ShipLayout _layout;

        /// <summary>The match's bonus rules (MatchConfig.BonusRules), null for a match without bonuses.</summary>
        private readonly BonusRules? _bonusRules;

        /// <summary>The props a hand may hold (GrabReach.HoldableOf): all a bot asks of, among the many.</summary>
        private readonly List<int> _holdable;

        /// <summary>
        /// The lifebuoy it goes for, by its index in the layout's props, as the last think chose
        /// it; -1 for none.
        /// </summary>
        public int Buoy = -1;

        /// <summary>The tick of its last Grab press, or -1.</summary>
        private int _pressedAt = -1;

        /// <summary>
        /// Whether, at the last think, it would go for a ring: buoy_from of her decks under water
        /// and its hands empty.
        /// </summary>
        private bool _wanting = false;

        /// <summary>
        /// The props of a seat's bot in a match on a layout under the rules, played
        /// with bonusRules (null for none).
        /// </summary>
        public BotProps(int seat, BotProfile profile, BrawlRules rules, ShipLayout layout, BonusRules? bonusRules)
        {
            _seat = seat;
            _profile = profile;
            _rules = rules;
            _layout = layout;
            _bonusRules = bonusRules;
            _holdable = GrabReach.HoldableOf(layout);
        }

        /// <summary>
        /// The rules as they stand for it in a snapshot (SeatRules), by what it holds there and
        /// its bonus: as the sim has them for its seat as of its view.
        /// </summary>
        public SeatRules Rules(Dictionary<string, object> seen)
        {
            return SeatRules.InSnapshot(seen, _seat, _layout, _rules, _bonusRules, _holdable);
        }

        /// <summary>
        /// Whether, its profile stealing and wanting a ring as its last think found it, it would
        /// charge a victim — a seat in a snapshot — for the prop in its hands a charge
        /// knocks loose.
        /// </summary>
        public bool StealsFrom(Dictionary<string, object> seen, Dictionary<string, object> victim)
        {
            if (!_profile.Steals || !_wanting || PropState.HeldIn(seen, _seat, _holdable) != -1)
            {
                return false;
            }

            int prop = PropState.HeldIn(seen, (int)victim["seat"], _holdable);
            return prop != -1 && _layout.Props[prop].PropKind()!.LooseOnCharge;
        }

        /// <summary>
        /// Picks the lifebuoy to go for at a think, from a seat in a snapshot with
        /// under of her decks under water under a pose, among those found — a
        /// search of the graph from where it stands — reaches, but for any a body's height or
        /// more nearer the sea than its own feet: it never goes down a deck toward the water for
        /// one. Returns its score, buoy_weight by under, or 0 with none to go for.
        /// </summary>
        public double Choose(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            WalkSearch found,
            WalkGraph graph,
            double under,
            ShipPose pose)
        {
            Buoy = -1;
            _wanting = under >= _profile.BuoyFrom && PropState.HeldIn(seen, _seat, _holdable) == -1;
            if (!_wanting || (int)me["state"] != (int)PlayerState.PlayerBody.Grounded || found.IsEmpty())
            {
                return 0.0;
            }

            Vec3 myPos = (Vec3)me["pos"];
            double lowest = pose.AboveWater(myPos) - _rules.BodyHeight;
            double nearest = _profile.BuoyRangeM;
            List<Dictionary<string, object>> props = (List<Dictionary<string, object>>)seen["props"];
            foreach (int index in _holdable)
            {
                Dictionary<string, object> entry = props[index];
                if (!PropState.WithinGrasp((PropState.PropBody)(int)entry["state"]))
                {
                    continue;
                }

                if (!_layout.Props[(int)entry["prop"]].PropKind()!.Afloat)
                {
                    continue;
                }

                Vec3 stand = StandBy(entry);
                if (pose.AboveWater(stand) < lowest)
                {
                    continue;
                }

                int zone = graph.ZoneAt(stand, graph.Surfaces().Under(stand, _rules.StepHeight));
                if (zone == WalkGraph.None)
                {
                    continue;
                }

                // Further than the nearest yet, it need not know how far: the search stops there.
                double walked = found.CostTo(zone, nearest);
                if (double.IsPositiveInfinity(walked))
                {
                    continue;
                }

                double far = walked + new Vec2(stand.X - myPos.X, stand.Z - myPos.Z).Length();
                if (far <= nearest)
                {
                    nearest = far;
                    Buoy = (int)entry["prop"];
                }
            }

            return Buoy != -1 ? _profile.BuoyWeight * under : 0.0;
        }

        /// <summary>
        /// Where a body stands to take the prop an entry — a prop of a snapshot — describes:
        /// where it lies, or for one hung on a span, a body's radius in from it on its deck.
        /// </summary>
        public Vec3 StandBy(Dictionary<string, object> entry)
        {
            Vec3 pos = (Vec3)entry["pos"];
            if ((int)entry["state"] != (int)PropState.PropBody.Hung)
            {
                return pos;
            }

            Vec2 inboard = -_layout.RailingOutward(_layout.Props[(int)entry["prop"]].Railing);
            return pos + (new Vec3(inboard.X, 0.0, inboard.Y) * _rules.BodyRadius);
        }

        /// <summary>
        /// Where it stands to take the lifebuoy it goes for (StandBy), then where that lies, as
        /// a snapshot has it; empty, the ring gone (Target).
        /// </summary>
        public Vec3[] Aim(Dictionary<string, object> seen)
        {
            Dictionary<string, object>? ring = Target(seen);
            if (ring == null)
            {
                return Array.Empty<Vec3>();
            }

            return new[] { StandBy(ring), (Vec3)ring["pos"] };
        }

        /// <summary>
        /// The prop a snapshot has as the lifebuoy it goes for, or none: gone from where it
        /// was, taken by another, or none chosen.
        /// </summary>
        public Dictionary<string, object>? Target(Dictionary<string, object> seen)
        {
            if (Buoy == -1)
            {
                return null;
            }

            Dictionary<string, object> entry = ((List<Dictionary<string, object>>)seen["props"])[Buoy];
            return PropState.WithinGrasp((PropState.PropBody)(int)entry["state"]) ? entry : null;
        }

        /// <summary>
        /// A Grab press on a tick when a press by the bot — a seat in a snapshot,
        /// carried to a point and looking a yaw — would take the lifebuoy it goes
        /// for, as the surfaces have her; else nothing. None while its view predates its last.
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

            PlayerState player = PlayerState.FromDict(me);
            player.Pos = nowPos;
            player.Facing = InputFrame.YawAngle(look);
            double height = _rules.HeightAt(surfaces, nowPos);
            List<PropState?> props = PropState.SomeOf(seen, _holdable);
            int takes = GrabReach.Take(
                player, (int)Faces.Up.Deck, height, props, _layout, _rules, surfaces, _holdable);
            if (takes != Buoy)
            {
                return 0;
            }

            _pressedAt = tick;
            return InputFrame.Grab;
        }
    }
}
