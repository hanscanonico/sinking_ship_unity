namespace SinkingShip.Core
{
    /// <summary>
    /// How long, in ticks, a bonus knocked loose lies before anyone may take it, and before the
    /// seat it was knocked from and its shover may (BonusRules.LooseSettle, LoserWaits,
    /// KnockerWaits; Rust ADR 0113).
    /// </summary>
    public readonly struct LooseWaits
    {
        public readonly int Settle;
        public readonly int Loser;
        public readonly int Knocker;

        public LooseWaits(int settle, int loser, int knocker)
        {
            Settle = settle;
            Loser = loser;
            Knocker = knocker;
        }

        /// <summary>The waits of a match's bonus rules; none without.</summary>
        public static LooseWaits Of(BonusRules? rules)
        {
            if (rules == null)
            {
                return new LooseWaits(0, 0, 0);
            }

            return new LooseWaits(
                Ticks.FromSeconds(rules.LooseSettle), Ticks.FromSeconds(rules.LoserWaits), Ticks.FromSeconds(rules.KnockerWaits));
        }
    }
}
