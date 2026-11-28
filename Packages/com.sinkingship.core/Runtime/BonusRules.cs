using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// How bonuses come aboard (#307), the match data's (MatchRules.BonusRules): the kinds a
    /// bonus may be and their odds, when the first comes, how far apart the next ones come and
    /// by how much that varies, and the most aboard at once. A seat takes any number of them,
    /// of any kind (BonusKind.StackShare). Every time is on her sinking's clock, quickened with
    /// her on the fast clock (BonusPlan). A match without bonuses has none.
    /// </summary>
    public sealed class BonusRules
    {
        /// <summary>
        /// The kinds a bonus may be, and per kind its odds: a weight, each kind's chance its
        /// share of their sum.
        /// </summary>
        public List<BonusKind> Kinds = new List<BonusKind>();

        public double[] Odds = System.Array.Empty<double>();

        /// <summary>
        /// When the first bonus comes, in seconds after the start; then the seconds from one to
        /// the next, give or take up to jitter.
        /// </summary>
        public double First;

        public double Interval;
        public double Jitter;

        /// <summary>
        /// The most bonuses aboard at once: one the plan brings while as many are aboard never
        /// comes.
        /// </summary>
        public int MostAboard;

        /// <summary>
        /// A copy of the rules, their kinds the same ones, for a test to change without changing
        /// the loaded data.
        /// </summary>
        public BonusRules Copy()
        {
            BonusRules made = (BonusRules)MemberwiseClone();
            made.Kinds = new List<BonusKind>(Kinds);
            made.Odds = (double[])Odds.Clone();
            return made;
        }

        /// <summary>
        /// The kinds of the bonuses held names among the rules' kinds — a seat's
        /// (PlayerState.Bonuses), two of a kind listed twice — in its order; none in a match
        /// without bonuses (null rules).
        /// </summary>
        public static List<BonusKind> KindsOf(BonusRules? rules, IReadOnlyList<int> held)
        {
            List<BonusKind> found = new List<BonusKind>();
            if (rules != null)
            {
                foreach (int index in held)
                {
                    found.Add(rules.Kinds[index]);
                }
            }

            return found;
        }

        /// <summary>
        /// The kinds of the bonuses a seat has in a snapshot — whose seats are listed by id,
        /// maybe only some of them (SH22) — of a match played with the rules (KindsOf); none for
        /// a seat with none, or one the snapshot does not list.
        /// </summary>
        public static List<BonusKind> OfSeat(BonusRules? rules, Dictionary<string, object> snapshot, int seat)
        {
            Dictionary<string, object>? entry =
                MatchState.EntryOf((List<Dictionary<string, object>>)snapshot["seats"], seat);
            return entry != null ? KindsOf(rules, (List<int>)entry["bonuses"]) : new List<BonusKind>();
        }

        /// <summary>
        /// Every reason these rules cannot be played — their kinds' beside brawlRules, the
        /// match's, when they are given, for one of each and for any number
        /// (BonusKind.Problems), and those of a seat holding any number of every kind at once
        /// (SeatRules.AtMost); empty when they can.
        /// </summary>
        public List<string> Problems(BrawlRules? brawlRules = null)
        {
            List<string> found = new List<string>();
            if (Kinds.Count == 0 || Odds.Length != Kinds.Count)
            {
                found.Add("bonus rules: a kind or more, and odds for each");
            }

            double total = 0.0;
            foreach (double odd in Odds)
            {
                if (odd < 0.0)
                {
                    found.Add("bonus rules: odds are 0 or more");
                }

                total += odd;
            }

            if (total <= 0.0)
            {
                found.Add("bonus rules: odds that sum to more than 0");
            }

            if (First < 0.0)
            {
                found.Add("bonus rules: the first bonus comes at the start or later");
            }

            if (Interval <= 0.0 || Jitter < 0.0 || Jitter >= Interval)
            {
                found.Add("bonus rules: a positive interval, its jitter 0 or more and under it");
            }

            if (MostAboard < 1)
            {
                found.Add("bonus rules: at least one aboard at once");
            }

            List<BonusKind> everything = new List<BonusKind>();
            foreach (BonusKind kind in Kinds)
            {
                if (kind == null)
                {
                    found.Add("bonus rules: a kind is missing");
                    continue;
                }

                found.AddRange(kind.Problems(brawlRules));
                everything.Add(kind);
            }

            if (brawlRules != null && found.Count == 0)
            {
                foreach (string problem in SeatRules.AtMost(brawlRules, everything).Problems(brawlRules))
                {
                    found.Add("bonus rules: a seat with any number of every kind: " + problem);
                }
            }

            return found;
        }
    }
}
