using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// The bonuses a match plans to bring aboard (#307): for each, the tick it comes, its kind by
    /// the bonus rules' odds, and how far along the open spots its pick lands — drawn once at the
    /// start from a stream of its own (SeedStreams' "bonus"), so turning bonuses on or off moves
    /// no other draw: a pure function of the match's bonus rules, seed and sinking, as her
    /// sinking is (D4, D7). The first comes the rules' first seconds in, each next an interval
    /// on, give or take its jitter, until her sinking's end, every time on her sinking's clock:
    /// quickened with her on the fast clock. Nothing is drawn once it is made, so none of it is
    /// in the snapshot: a match continued from one draws it again.
    /// </summary>
    public sealed class BonusPlan
    {
        /// <summary>
        /// Per planned bonus, in the order they come: its tick, its kind — by its index among the
        /// bonus rules' kinds — and its pick, 0…1.
        /// </summary>
        public List<int> Ticks = new List<int>();
        public List<int> Kinds = new List<int>();
        public List<double> Picks = new List<double>();

        /// <summary>
        /// The plan of a match on rules — seeded matchSeed, her sinking played on clock
        /// (SinkScenario.Clock) and over on endTick — or none, for no rules, or rules with
        /// problems (BonusRules.Problems).
        /// </summary>
        public static BonusPlan Drawn(BonusRules? rules, long matchSeed, double clock, int endTick)
        {
            BonusPlan plan = new BonusPlan();
            if (rules == null || rules.Problems().Count != 0 || clock <= 0.0)
            {
                return plan;
            }

            SimRng stream = SeedStreams.Derive(matchSeed, "bonus");
            double total = 0.0;
            foreach (double odd in rules.Odds)
            {
                total += odd;
            }

            double seconds = rules.First;
            int tick = Core.Ticks.FromSeconds(seconds / clock);
            while (tick <= endTick)
            {
                plan.Ticks.Add(tick);
                plan.Kinds.Add(Kind(rules.Odds, stream.Randf() * total));
                plan.Picks.Add(stream.Randf());
                seconds += rules.Interval + stream.RandfRange(-rules.Jitter, rules.Jitter);
                tick = Core.Ticks.FromSeconds(seconds / clock);
            }

            return plan;
        }

        /// <summary>The planned bonuses due on a tick, by their index in the plan, in its order.</summary>
        public List<int> Due(int tick)
        {
            List<int> found = new List<int>();
            int at = 0;
            int end = Ticks.Count;
            while (at < end)
            {
                int middle = (at + end) / 2;
                if (Ticks[middle] < tick)
                {
                    at = middle + 1;
                }
                else
                {
                    end = middle;
                }
            }

            while (at < Ticks.Count && Ticks[at] == tick)
            {
                found.Add(at);
                at++;
            }

            return found;
        }

        /// <summary>
        /// The spot of open — spots by their index in her layout, none empty — that a planned
        /// bonus's pick lands on.
        /// </summary>
        public int SpotOf(int planned, List<int> open)
        {
            return open[SimMath.Min(SimMath.FloorToInt(Picks[planned] * open.Count), open.Count - 1)];
        }

        /// <summary>
        /// The kind among odds a roll over their sum lands on: the first whose odds, added to
        /// those before it, pass it — the last with any, for a roll of the whole sum.
        /// </summary>
        private static int Kind(double[] odds, double roll)
        {
            int landed = -1;
            double reached = 0.0;
            for (int index = 0; index < odds.Length; index++)
            {
                if (odds[index] <= 0.0)
                {
                    continue;
                }

                landed = index;
                reached += odds[index];
                if (roll < reached)
                {
                    break;
                }
            }

            return landed;
        }
    }
}
