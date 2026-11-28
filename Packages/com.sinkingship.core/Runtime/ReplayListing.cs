using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SinkingShip.Core
{
    /// <summary>
    /// What a list of saved replays says of each one (R6, #214), read off the file's
    /// summary — its ship, seed, seats, length and who won — and why one can no longer be
    /// played. Engine-free: the menu only lays the words out, and dates them itself.
    /// </summary>
    public static class ReplayListing
    {
        public const string Midway = "started mid-way, which no replay can rebuild";
        public const string Changed = "the match data has changed since";
        public const string Unreadable = "not a replay the game can read";

        /// <summary>
        /// The words for a file: its ship, seed, seats, length as a clock and who won,
        /// and — when reason says why it cannot be played — that reason, else "".
        /// </summary>
        public static Dictionary<string, string> Row(ReplayFile file, string reason = "")
        {
            return new Dictionary<string, string>
            {
                { "ship", Capitalized(file.Ship) },
                { "seed", "Seed " + file.MatchSeed.ToString(CultureInfo.InvariantCulture) },
                { "seats", file.Seats.ToString(CultureInfo.InvariantCulture) + SeatsText(file.Seats).Substring(2) },
                { "length", MatchTranscript.Clock(file.Ticks) },
                { "winner", WinnerText(file.Winner, file.Ended, file.Choices!.Watch) },
                { "reason", reason },
            };
        }

        /// <summary>
        /// Who won: the local seat is "you", the rest bots by their number (BotNumber); the
        /// sea when the match ended with nobody dry; nobody yet when it was left before its
        /// end. In a match only watched no seat is "you".
        /// </summary>
        public static string WinnerText(int winner, bool ended, bool watched = false)
        {
            if (!ended)
            {
                return "Left unfinished";
            }

            if (winner < 0)
            {
                return "The sea won";
            }

            int bot = BotNumber(winner, watched);
            return bot == 0 ? "You won" : "Bot " + bot.ToString(CultureInfo.InvariantCulture) + " won";
        }

        /// <summary>
        /// The number the bot on a seat goes by, as the match named it: its seat after
        /// the local one, and in a match only watched Bot 1 on from the first seat.
        /// 0 for the local seat, which is no bot.
        /// </summary>
        public static int BotNumber(int seat, bool watched)
        {
            return watched ? seat + 1 : seat;
        }

        /// <summary>The words for so many seats, the count still to be put in.</summary>
        public static string SeatsText(int seats)
        {
            return seats == 1 ? "%d seat" : "%d seats";
        }

        /// <summary>Why a file cannot be played under the match rules, or "" when it can.</summary>
        public static string Reason(ReplayFile? file, MatchRules matchRules)
        {
            if (file == null || file.Log == null || file.Choices == null)
            {
                return Unreadable;
            }

            if (file.Log.FirstTick != 0)
            {
                return Midway;
            }

            if (!file.Playable(matchRules))
            {
                return Changed;
            }

            return "";
        }

        /// <summary>
        /// A ship's name as a title, as the Godot engine capitalizes one: each word between
        /// underscores its own, its first letter a capital.
        /// </summary>
        private static string Capitalized(string name)
        {
            StringBuilder text = new StringBuilder(name.Length);
            bool first = true;
            foreach (char glyph in name)
            {
                if (glyph == '_')
                {
                    text.Append(' ');
                    first = true;
                    continue;
                }

                text.Append(first ? char.ToUpperInvariant(glyph) : glyph);
                first = false;
            }

            return text.ToString();
        }
    }
}
