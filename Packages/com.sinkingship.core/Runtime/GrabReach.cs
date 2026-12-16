using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// What a Grab press does (#273, #307), in a match on one layout under its rules: one
    /// question, which the sim's grabs and the HUD's prompt both ask (D13), so the prompt names
    /// what a press would do. A press takes the nearest bonus aboard it reaches, whatever its
    /// hands hold; else, holding a prop, it lets go of it; else it takes the nearest prop that can
    /// be held — loose on a deck, afloat at hand or hung on a railing. It reaches a thing within
    /// grab_reach beyond the body's edge and the thing's, inside grab_cone_deg of where the body
    /// faces, at a height it reaches — from step_height under its feet up to its own height, a
    /// ring on a railing among them — with no blocker between them; of two as near, the first:
    /// the lower prop, the bonus aboard first — whatever bonuses the body has: it takes any
    /// number, of any kind. Only a body on its feet on her decks, idle, neither staggered nor
    /// frozen, takes anything — but for a bonus afloat, which one swimming takes (Rust ADR 0105):
    /// one on its piece of her, a swimmer only one afloat, and one knocked loose only once it is
    /// open to the body's seat (BonusState.OpenTo, Rust ADR 0113).
    /// </summary>
    public sealed class GrabReach
    {
        /// <summary>What one Grab press does (Press): one of these at most; -1 for each it does not do.</summary>
        public sealed class Pressed
        {
            /// <summary>The bonus aboard it takes, by its place among the bonuses aboard.</summary>
            public int Aboard = -1;

            /// <summary>The prop it lets go of, the one in its hands, by its index in the layout's props.</summary>
            public int LetGo = -1;

            /// <summary>The prop it takes, by its index in the layout's props.</summary>
            public int Prop = -1;
        }

        /// <summary>
        /// The ship it reaches over, and the kinds of the match's bonuses (BonusRules.Kinds) —
        /// none in a match without bonuses: read them, never write them.
        /// </summary>
        public ShipLayout Ship;
        public List<BonusKind> Kinds = new List<BonusKind>();
        private readonly BrawlRules _rules;

        /// <summary>The props a hand may hold (HoldableOf).</summary>
        private readonly List<int> _holdable;

        /// <summary>How long a bonus knocked loose lies before whom may take it (Rust ADR 0113).</summary>
        public readonly LooseWaits Waits;

        /// <summary>The reach of a match on a layout under rules, played with bonus rules (null for none).</summary>
        public GrabReach(ShipLayout layout, BrawlRules rules, BonusRules? bonusRules = null)
        {
            Ship = layout;
            _rules = rules;
            Waits = LooseWaits.Of(bonusRules);
            if (bonusRules != null)
            {
                Kinds.AddRange(bonusRules.Kinds);
            }

            _holdable = HoldableOf(layout);
        }

        /// <summary>
        /// What a Grab press by a player does on a tick — it so tall where it stands, in the frame
        /// up, its hands holding the prop held (-1 for none) — with the bonuses aboard and
        /// props as the match has them, and her as surfaces has her.
        /// </summary>
        public Pressed Press(
            PlayerState player,
            int up,
            double height,
            int tick,
            int held,
            List<BonusState> aboard,
            IReadOnlyList<PropState?> props,
            Surfaces surfaces)
        {
            Pressed made = new Pressed();
            made.Aboard = BonusTaken(player, up, height, tick, aboard, surfaces);
            if (made.Aboard != -1)
            {
                return made;
            }

            if (held != -1)
            {
                made.LetGo = held;
            }
            else
            {
                made.Prop = Take(player, up, height, props, Ship, _rules, surfaces, _holdable);
            }

            return made;
        }

        /// <summary>
        /// What a Grab press by a seat would do as a snapshot stands, her as surfaces has her
        /// then: the HUD's question, answered as the sim answers it.
        /// </summary>
        public Pressed WouldPress(Dictionary<string, object> snapshot, int seat, Surfaces surfaces)
        {
            Dictionary<string, object>? entry = MatchState.EntryOf(
                (List<Dictionary<string, object>>)snapshot["seats"], seat);
            if (entry == null || (bool)entry["out"])
            {
                return new Pressed();
            }

            List<BonusState> aboard = new List<BonusState>();
            foreach (Dictionary<string, object> bonus in (List<Dictionary<string, object>>)snapshot["bonuses"])
            {
                aboard.Add(BonusState.FromDict(bonus));
            }

            PlayerState player = PlayerState.FromDict(entry);
            double height = _rules.HeightAt(surfaces, player.Pos);
            int held = PropState.HeldIn(snapshot, seat, _holdable);
            List<PropState?> props = PropState.SomeOf(snapshot, _holdable);
            int up = MatchState.UpOf(snapshot, entry);
            return Press(player, up, height, (int)snapshot["tick"], held, aboard, props, surfaces);
        }

        /// <summary>
        /// The props of a layout a Grab press may take (PropKind.Holdable), by index in
        /// order: the only ones a hand ever holds — a laid saloon's furniture none of them.
        /// </summary>
        public static List<int> HoldableOf(ShipLayout layout)
        {
            List<int> found = new List<int>();
            for (int index = 0; index < layout.Props.Count; index++)
            {
                if (layout.Props[index].PropKind()!.Holdable)
                {
                    found.Add(index);
                }
            }

            return found;
        }

        /// <summary>
        /// The prop a player — so tall where it stands, in the frame up — would take with a
        /// Grab press now, by its index in the layout's props, as props has them — only
        /// holdable's (HoldableOf) asked of, or of none given every one; -1 for none, as with
        /// its hands full. What a press does with no bonus in reach and nothing held (Press),
        /// and what a bot asks of the ring it goes for.
        /// </summary>
        public static int Take(
            PlayerState player,
            int up,
            double height,
            IReadOnlyList<PropState?> props,
            ShipLayout layout,
            BrawlRules rules,
            Surfaces surfaces,
            List<int>? holdable = null)
        {
            if (!Grabs(player, up))
            {
                return -1;
            }

            int best = -1;
            double bestGap = double.PositiveInfinity;
            foreach (int index in holdable != null && holdable.Count != 0 ? holdable : HoldableOf(layout))
            {
                PropState candidate = props[index]!;
                if (candidate.Holder == player.Seat)
                {
                    return -1;
                }

                if (!PropState.WithinGrasp(candidate.Body))
                {
                    continue;
                }

                ShipProp prop = layout.Props[candidate.Prop];
                double gap = Gap(player, height, candidate.Pos, prop.Height, prop.Radius, rules, surfaces, bestGap);
                if (gap < bestGap)
                {
                    best = candidate.Prop;
                    bestGap = gap;
                }
            }

            return best;
        }

        /// <summary>
        /// The bonus of aboard — its place among them — a Grab press by a player on a tick takes,
        /// whatever its hands hold and whatever bonuses it has, as Take() reaches a prop: one on
        /// its piece of her, a swimmer only one afloat, one knocked loose once it is open to the
        /// player's seat (Rust ADR 0113); -1 for none. What a press does first (Press), and what a
        /// bot asks of the bonus it goes for.
        /// </summary>
        public int BonusTaken(
            PlayerState player, int up, double height, int tick, List<BonusState> aboard, Surfaces surfaces)
        {
            if (aboard.Count == 0 || !TakesBonus(player, up))
            {
                return -1;
            }

            bool swims = player.Body == PlayerState.PlayerBody.Swimming;
            int best = -1;
            double bestGap = double.PositiveInfinity;
            for (int index = 0; index < aboard.Count; index++)
            {
                BonusState bonus = aboard[index];
                if (bonus.Piece != player.Piece || (swims && !bonus.Afloat) || tick < bonus.OpenTo(player.Seat, Waits))
                {
                    continue;
                }

                BonusKind kind = Kinds[bonus.Kind];
                Vec3 at = bonus.Point(Ship);
                double gap = Gap(player, height, at, kind.Height, kind.Radius, _rules, surfaces, bestGap);
                if (gap < bestGap)
                {
                    best = index;
                    bestGap = gap;
                }
            }

            return best;
        }

        /// <summary>
        /// Whether a player, standing in the frame up, takes anything with a Grab press: on
        /// its feet on her decks, idle, neither staggered nor frozen — never in the sea,
        /// climbing out of it, in the air or mid-shove.
        /// </summary>
        private static bool Grabs(PlayerState player, int up)
        {
            return up == (int)Faces.Up.Deck
                && player.Body == PlayerState.PlayerBody.Grounded
                && player.Action == PlayerState.PlayerAction.Idle
                && !player.IsStaggered()
                && !player.IsFrozen();
        }

        /// <summary>
        /// Whether a player, standing in the frame up, takes a bonus with a Grab press: idle on her
        /// decks, neither staggered nor frozen, on its feet or swimming for one afloat — not while
        /// it climbs out (Rust ADR 0105).
        /// </summary>
        private static bool TakesBonus(PlayerState player, int up)
        {
            return up == (int)Faces.Up.Deck
                && (player.Body == PlayerState.PlayerBody.Grounded
                    || (player.Body == PlayerState.PlayerBody.Swimming && !player.IsClimbing()))
                && player.Action == PlayerState.PlayerAction.Idle
                && !player.IsStaggered()
                && !player.IsFrozen();
        }

        /// <summary>
        /// How far beyond a player's edge — it so tall where it stands — the edge of a thing
        /// radius round and tall high, its underside at a point, stands, when a Grab press by
        /// it reaches the thing: within grab_reach and nearer than nearest, inside
        /// grab_cone_deg of where it faces, at a height it reaches — from step_height under its
        /// feet up to its own height — with no blocker between them; infinity when it does not.
        /// </summary>
        private static double Gap(
            PlayerState player,
            double height,
            Vec3 at,
            double tall,
            double radius,
            BrawlRules rules,
            Surfaces surfaces,
            double nearest)
        {
            Vec3 feet = player.Pos;
            if (at.Y + tall < feet.Y - rules.StepHeight || at.Y > feet.Y + height)
            {
                return double.PositiveInfinity;
            }

            Vec2 offset = new Vec2(at.X - feet.X, at.Z - feet.Z);
            double gap = offset.Length() - rules.BodyRadius - radius;
            if (gap > rules.GrabReach || gap >= nearest)
            {
                return double.PositiveInfinity;
            }

            Vec2 ahead = Vec2.FromAngle(player.Facing);
            if (!offset.IsZeroApprox() && SimMath.Abs(ahead.AngleTo(offset)) > SimMath.DegToRad(rules.GrabConeDeg))
            {
                return double.PositiveInfinity;
            }

            if (surfaces.Blocked(feet, at, height, rules.StepHeight))
            {
                return double.PositiveInfinity;
            }

            return gap;
        }
    }
}
