using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core
{
    /// <summary>
    /// How a match is set up (Data/match/*.json): seats, the bot fill, the countdown, and
    /// which rules, ship and sinking scenario it plays, and how bonuses come aboard — the
    /// menu's default; the seat counts a match takes are its ship's (ShipLayout).
    /// </summary>
    public sealed class MatchRules
    {
        /// <summary>The default match, under the Data folder.</summary>
        public const string DefaultPath = "match/default.json";

        /// <summary>
        /// What a seat plays for (#60): to be the last one in — the battle royale, over once one
        /// seat is left — or to stay in as long as she lasts — survival, over once none is left,
        /// or one is and her sinking is over (MatchVerdict.place).
        /// </summary>
        public enum MatchGoal
        {
            LastStanding,
            Survival,
        }

        /// <summary>How many goals there are.</summary>
        public const int GoalCount = 2;

        public int Seats;

        /// <summary>Seats 0…humans-1 are played locally; the rest are bots of bot_tier.</summary>
        public int Humans;

        /// <summary>A BotProfile under Data/bots/, by file name.</summary>
        public string BotTier = "";

        /// <summary>Seconds the sim stays frozen before the brawl starts.</summary>
        public double Countdown;

        public BrawlRules? Rules;
        public ShipLayout? Ship;
        public SinkScenario? Sinking;

        /// <summary>
        /// The scenario clock a fast match plays at (Q20): her paced clock that many times
        /// quicker, its limits too — the same sinking played sooner.
        /// </summary>
        public double FastClock = 2.0;

        /// <summary>What the match is played for: the battle royale unless the data says survival.</summary>
        public MatchGoal Goal = MatchGoal.LastStanding;

        /// <summary>
        /// How bonuses come aboard (#307), the match config's to check (MatchConfig.Problems);
        /// null for matches without bonuses.
        /// </summary>
        public BonusRules? BonusRules;

        /// <summary>
        /// The Data folder these were loaded from, which a match made of them reads the rest of
        /// its data in (MatchConfig.DataRoot): no number of the match's. The Godot game's data
        /// is its project's, wherever it is asked.
        /// </summary>
        public string DataRoot = "";

        /// <summary>
        /// The match rules at a path under the Data folder at dataRoot, the default match's
        /// when none is given.
        /// </summary>
        public static MatchRules Load(string dataRoot, string relative = DefaultPath)
        {
            string file = Path.Combine(dataRoot, relative);
            return RulesLoaders.ReadMatchRules(Json.Parse(File.ReadAllText(file)), relative, dataRoot);
        }

        /// <summary>A copy of the rules, what they play the same ones, for a test to change.</summary>
        public MatchRules Copy()
        {
            return (MatchRules)MemberwiseClone();
        }

        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Seats < 1)
            {
                found.Add("match: at least one seat");
            }

            if (Humans < 0 || Humans > Seats)
            {
                found.Add("match: humans must be within 0…seats");
            }

            if (Countdown < 0.0)
            {
                found.Add("match: countdown must not be negative");
            }

            if (FastClock <= 1.0)
            {
                found.Add("match: fast_clock must be over 1");
            }

            if (Rules == null || Ship == null || Sinking == null)
            {
                found.Add("match: rules, ship and sinking are all required");
            }
            else if (Seats < Ship.MinSeats || Seats > Ship.MaxSeats)
            {
                found.Add("match: seats must be within the ship's min_seats…max_seats");
            }

            return found;
        }
    }
}
