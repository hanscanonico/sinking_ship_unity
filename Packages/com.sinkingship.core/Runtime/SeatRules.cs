using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// The rules as they stand for one seat (#307): those a bonus may change — how high it
    /// jumps, the slopes it holds on and stands on, the share of a shove's knockback it takes,
    /// how high it climbs out of the sea and how fast up a ladder — and what the prop in its
    /// hands costs it (#273). The brawl rules' own for a seat with empty hands and no bonus; a
    /// held prop's kind sets its carry costs, and each bonus it has what its kind gives
    /// (BonusKind) on top of the others': the first of a kind brings the rule it changes as far
    /// from the brawl rules' as its kind sets it, and each further one of the kind a share of
    /// what the one before it did (BonusKind.StackShare) — any number of them, every one
    /// further, never past what the kind's most comes to (AtMost). Derived from what the seat
    /// has, never in the snapshot: the props say who holds what (PropState.Holder) and each
    /// seat what bonuses it has (PlayerState.Bonuses), so a snapshot needs nothing more, and
    /// the sim, the bots and the HUD each derive it from what they read. One is shared by
    /// every seat it stands for, so read it, never write it. Every other rule — the brace's
    /// hold and the floor it flips to among them — is the brawl rules', the same for every
    /// seat.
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

        /// <summary>
        /// The rules under the brawl rules for a seat holding held — a kind, or null for empty
        /// hands — with bonuses of bonuses — their kinds, two of a kind listed twice: each kind
        /// brings what it sets from the brawl rules' own, a ladder's pace by its share more of
        /// theirs, as many times as that many of it give together (BonusKind.Stacked). The
        /// kinds are counted in the order each first comes, as Godot's dictionary keeps them.
        /// </summary>
        public static SeatRules Of(BrawlRules rules, PropKind? held, List<BonusKind>? bonuses = null)
        {
            SeatRules seat = Bare(rules, held);
            if (bonuses == null)
            {
                return seat;
            }

            List<BonusKind> kinds = new List<BonusKind>();
            List<int> counts = new List<int>();
            foreach (BonusKind bonus in bonuses)
            {
                int at = IndexOf(kinds, bonus);
                if (at == -1)
                {
                    kinds.Add(bonus);
                    counts.Add(1);
                }
                else
                {
                    counts[at] += 1;
                }
            }

            for (int at = 0; at < kinds.Count; at++)
            {
                seat.Give(rules, kinds[at], kinds[at].Stacked(counts[at]));
            }

            return seat;
        }

        /// <summary>
        /// The rules under the brawl rules for a seat with empty hands and as many bonuses of
        /// every kind of kinds as it could ever take: the furthest they bring its rules
        /// (BonusKind.StackedMost), which any number of them stays short of. What the bonus
        /// rules are checked by.
        /// </summary>
        public static SeatRules AtMost(BrawlRules rules, List<BonusKind> kinds)
        {
            SeatRules seat = Bare(rules, null);
            List<BonusKind> given = new List<BonusKind>();
            foreach (BonusKind bonus in kinds)
            {
                if (IndexOf(given, bonus) == -1 && bonus.SetsARule())
                {
                    given.Add(bonus);
                    seat.Give(rules, bonus, bonus.StackedMost());
                }
            }

            return seat;
        }

        /// <summary>Where a kind — the very one — stands in a list, or -1.</summary>
        private static int IndexOf(List<BonusKind> kinds, BonusKind kind)
        {
            for (int at = 0; at < kinds.Count; at++)
            {
                if (ReferenceEquals(kinds[at], kind))
                {
                    return at;
                }
            }

            return -1;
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
        /// Gives the seat what a bonus sets, times over: each rule it sets that many times as
        /// far from the brawl rules' own as one of it brings it.
        /// </summary>
        private void Give(BrawlRules rules, BonusKind bonus, double times)
        {
            if (bonus.JumpHeight > 0.0)
            {
                JumpHeight += (bonus.JumpHeight - rules.JumpHeight) * times;
            }

            if (bonus.GripAngleDeg > 0.0)
            {
                GripAngleDeg += (bonus.GripAngleDeg - rules.GripAngleDeg) * times;
            }

            if (bonus.StandLimitDeg > 0.0)
            {
                StandLimitDeg += (bonus.StandLimitDeg - rules.StandLimitDeg) * times;
            }

            KnockbackShare -= (1.0 - bonus.KnockbackShare) * times;
            if (bonus.ClimbReach > 0.0)
            {
                ClimbReach += (bonus.ClimbReach - rules.ClimbReach) * times;
            }

            LadderSpeed += rules.LadderSpeed * (bonus.LadderSpeedMult - 1.0) * times;
        }

        /// <summary>
        /// Every reason a seat on these rules cannot be played beside the brawl rules its
        /// bonuses changed them from (Of) — theirs are theirs to answer for
        /// (BrawlRules.Problems): a shove share outside 0…1 or a ladder at no pace; of the
        /// slopes, a grip angle past the stand limit, a stand limit not under the brace's hold,
        /// which stays theirs for every seat, or a grip angle the deck would not pull a body
        /// past against their slide_friction (BrawlRules.PullsAt), each where it differs from
        /// theirs; a climb reach lower than theirs; or a speed it gives — its jump's take-off
        /// from a level deck (Movement.TakeOff), its pace up a ladder — as fast as the fastest
        /// the rules move anything (BrawlRules.FastestSpeed), which the online prediction
        /// bounds everything that moves by (ContactWatch).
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

            if (StandLimitDeg != rules.StandLimitDeg && StandLimitDeg >= rules.BraceHoldsTo)
            {
                found.Add("bonus kind: a stand limit under the brace's hold");
            }

            if (gripSet && !rules.PullsAt(GripAngleDeg))
            {
                found.Add("bonus kind: a grip angle the deck pulls past against slide_friction");
            }

            if (ClimbReach < rules.ClimbReach)
            {
                found.Add("bonus kind: a climb reach no lower than the brawl rules'");
            }

            double fastest = rules.FastestSpeed();
            double takeOff = Movement.TakeOff(rules.Gravity, JumpHeight);
            if (takeOff >= fastest || LadderSpeed >= fastest)
            {
                found.Add("bonus kind: no speed it gives as fast as the fastest the rules move anything");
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
