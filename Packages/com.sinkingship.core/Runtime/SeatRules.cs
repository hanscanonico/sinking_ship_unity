using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// The rules as they stand for one seat (#307): those a bonus may change — how high it
    /// jumps, the slopes it holds on and stands on, the share of a shove's knockback it takes,
    /// how high it climbs out of the sea and how fast up a ladder — and what the prop in its
    /// hands costs it (#273). The brawl rules' own for a seat with empty hands and no bonus; a
    /// held prop's kind sets its carry costs, and each bonus it has adds the whole of what its
    /// kind gives (BonusKind) on top of the others' (Rust ADR 0104): any number of them, with
    /// no ceiling but where the physics needs one — a slope past any face (AnyFaceDeg), a
    /// shove's share under none. Derived from what the seat has, never in the snapshot: the
    /// props say who holds what (PropState.Holder) and each seat what bonuses it has
    /// (PlayerState.Bonuses), so a snapshot needs nothing more, and the sim, the bots and the
    /// HUD each derive it from what they read. One is shared by every seat it stands for, so
    /// read it, never write it. Every other rule — the brace's hold and the floor it flips to
    /// among them — is the brawl rules', the same for every seat.
    /// </summary>
    public sealed class SeatRules
    {
        /// <summary>How high a jump lifts its feet above where it left the ground (BrawlRules.JumpHeight).</summary>
        public double JumpHeight;

        /// <summary>
        /// The combined deck slope it holds at standing idle, and the tilt past which a face is
        /// no floor to it (BrawlRules.GripAngleDeg, BrawlRules.StandLimitDeg).
        /// </summary>
        public double GripAngleDeg;

        public double StandLimitDeg;

        /// <summary>The share of a shove's knockback it takes, before a brace takes its own share off; 0…1.</summary>
        public double KnockbackShare;

        /// <summary>
        /// The highest a ledge may stand above the sea for it to climb onto, and how fast it
        /// goes up a ladder, in m/s (BrawlRules.ClimbReach, BrawlRules.LadderSpeed).
        /// </summary>
        public double ClimbReach;

        public double LadderSpeed;

        /// <summary>How many fewer of its bonuses a shove knocks loose (BonusKind.KeepsHeld, Rust ADR 0139).</summary>
        public int KeepsHeld;

        /// <summary>The fastest it walks for what it holds (PropKind.CarryWalk); infinite with empty hands.</summary>
        public double WalkCap;

        /// <summary>
        /// Whether what it holds lets it brace, and charge a shove: one it may not charge it
        /// throws quick, as an exhausted one does.
        /// </summary>
        public bool MayBrace;

        public bool MayCharge;

        /// <summary>
        /// The share of the open water's rate its cold meter drains at in the sea: a held
        /// prop's sea_cold_rate where that keeps it afloat, else 1. In a pocket of trapped air
        /// the lower of this and pocket_cold_rate drains.
        /// </summary>
        public double SeaColdRate;

        /// <summary>The tilt past which a slope means any face at all, in degrees: where a stack of bonuses stops.</summary>
        public const double AnyFaceDeg = 90.0;

        /// <summary>
        /// The rules under the brawl rules for a seat holding held — a kind, or null for empty
        /// hands — with bonuses of bonuses — their kinds, two of a kind listed twice: each brings
        /// the whole of what its kind sets from the brawl rules' own, a ladder's pace by its share
        /// more of theirs, added to what the others bring (Rust ADR 0104); clamped only where the
        /// physics needs it, a grip angle and a stand limit at any face (AnyFaceDeg), a shove's
        /// share at none.
        /// </summary>
        public static SeatRules Of(BrawlRules rules, PropKind? held, List<BonusKind>? bonuses = null)
        {
            SeatRules seat = Bare(rules, held);
            if (bonuses == null)
            {
                return seat;
            }

            foreach (BonusKind bonus in bonuses)
            {
                seat.Give(rules, bonus);
            }

            seat.GripAngleDeg = SimMath.Min(seat.GripAngleDeg, AnyFaceDeg);
            seat.StandLimitDeg = SimMath.Min(seat.StandLimitDeg, AnyFaceDeg);
            seat.KnockbackShare = SimMath.Max(seat.KnockbackShare, 0.0);
            return seat;
        }

        /// <summary>The rules under the brawl rules for a seat holding held — a kind, or null — and no bonus.</summary>
        private static SeatRules Bare(BrawlRules rules, PropKind? held)
        {
            SeatRules seat = new SeatRules();
            seat.JumpHeight = rules.JumpHeight;
            seat.GripAngleDeg = rules.GripAngleDeg;
            seat.StandLimitDeg = rules.StandLimitDeg;
            seat.KnockbackShare = 1.0;
            seat.ClimbReach = rules.ClimbReach;
            seat.LadderSpeed = rules.LadderSpeed;
            seat.WalkCap = double.PositiveInfinity;
            seat.MayBrace = true;
            seat.MayCharge = true;
            seat.SeaColdRate = 1.0;
            if (held != null)
            {
                seat.WalkCap = held.CarryWalk;
                seat.MayBrace = held.CarryBrace;
                seat.MayCharge = held.CarryCharge;
                if (held.Afloat)
                {
                    seat.SeaColdRate = held.SeaColdRate;
                }
            }

            return seat;
        }

        /// <summary>
        /// Gives the seat what one bonus sets: each rule it sets as far from the brawl rules'
        /// own as one of it brings it, on top of what the seat has.
        /// </summary>
        private void Give(BrawlRules rules, BonusKind bonus)
        {
            if (bonus.JumpHeight > 0.0)
            {
                JumpHeight += bonus.JumpHeight - rules.JumpHeight;
            }

            if (bonus.GripAngleDeg > 0.0)
            {
                GripAngleDeg += bonus.GripAngleDeg - rules.GripAngleDeg;
            }

            if (bonus.StandLimitDeg > 0.0)
            {
                StandLimitDeg += bonus.StandLimitDeg - rules.StandLimitDeg;
            }

            KnockbackShare -= 1.0 - bonus.KnockbackShare;
            if (bonus.ClimbReach > 0.0)
            {
                ClimbReach += bonus.ClimbReach - rules.ClimbReach;
            }

            LadderSpeed += rules.LadderSpeed * (bonus.LadderSpeedMult - 1.0);
            KeepsHeld += bonus.KeepsHeld;
        }

        /// <summary>
        /// Every reason a seat on these rules cannot be played beside the brawl rules its
        /// bonuses changed them from (Of) — theirs are theirs to answer for
        /// (BrawlRules.Problems): a shove share outside 0…1 or a ladder at no pace; of the
        /// slopes, a grip angle past the stand limit, or a grip angle the deck would not pull a
        /// body past against their slide_friction (BrawlRules.PullsAt), each where it differs
        /// from theirs; or a climb reach lower than theirs. No speed is bounded and the stand
        /// limit may pass the brace's hold (Rust ADR 0104): a stack of High jumps may throw a
        /// body faster than the rules move anything else.
        /// </summary>
        public List<string> Problems(BrawlRules rules)
        {
            List<string> found = new List<string>();
            if (KnockbackShare < 0.0 || KnockbackShare > 1.0)
            {
                found.Add("bonus kind: a shove share within 0…1");
            }

            if (LadderSpeed <= 0.0)
            {
                found.Add("bonus kind: a ladder pace above 0");
            }

            bool gripSet = GripAngleDeg != rules.GripAngleDeg;
            bool setsSlopes = gripSet || StandLimitDeg != rules.StandLimitDeg;
            if (setsSlopes && GripAngleDeg > StandLimitDeg)
            {
                found.Add("bonus kind: a grip angle at most the stand limit its taker would have");
            }

            if (gripSet && !rules.PullsAt(GripAngleDeg))
            {
                found.Add("bonus kind: a grip angle the deck pulls past against slide_friction");
            }

            if (ClimbReach < rules.ClimbReach)
            {
                found.Add("bonus kind: a climb reach no lower than the brawl rules'");
            }

            return found;
        }

        /// <summary>
        /// The rules for a seat as a snapshot — of a match on a layout under the brawl rules,
        /// played with bonusRules (null for none) — has it: by the prop it holds there, asked
        /// only of holdable (GrabReach.holdable_of) when given, and by its bonuses
        /// (BonusRules.OfSeat).
        /// </summary>
        public static SeatRules InSnapshot(
            Dictionary<string, object> snapshot,
            int seat,
            ShipLayout layout,
            BrawlRules rules,
            BonusRules? bonusRules,
            List<int>? holdable = null)
        {
            int held = PropState.HeldIn(snapshot, seat, holdable);
            List<BonusKind> bonuses = BonusRules.OfSeat(bonusRules, snapshot, seat);
            return Of(rules, held != -1 ? layout.Props[held].PropKind() : null, bonuses);
        }
    }
}
