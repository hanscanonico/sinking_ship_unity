using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the results say once the match has ended (the Godot game's EndOverlay), from
    /// MatchStats and so from the events alone (D5): the local seat's verdict — "Last one
    /// dry!", "Overboard — 4th of 6 — shoved by Bot 3", "Sunk — 4th of 6", or under
    /// survival "Survived 02:14.0 · 3rd" — or, for a watcher, who won; then a row a seat:
    /// its place, its name, its time dry (survived, under survival), shoves landed and
    /// knock-outs credited. Pure, so the edit-mode tests hold it to the Godot game's.
    /// </summary>
    public static class ResultsText
    {
        public static readonly string[] Headings = { "Place", "Seat", "Time dry", "Shoves landed", "Knock-outs" };

        /// <summary>The same under survival, where a seat's time in is the score.</summary>
        public static readonly string[] SurvivalHeadings = { "Place", "Seat", "Survived", "Shoves landed", "Knock-outs" };

        /// <summary>A seat's name: You on the local seat and Bot 1 on for the bots after it; with no local seat, Bot 1 on from the first.</summary>
        public static string SeatName(int seat, bool watched)
        {
            return watched ? "Bot " + (seat + 1) : HudText.SeatName(seat);
        }

        /// <summary>
        /// The results' title: how the match ended for the local seat — under survival how
        /// long it lasted —, or for a watcher (-1) who won it.
        /// </summary>
        public static string Title(MatchStats stats, int localSeat, bool survival, bool aboard = false)
        {
            if (localSeat < 0)
            {
                return Watched(stats, survival);
            }

            MatchStats.SeatStats mine = stats.Seats[localSeat];
            string gone = HudText.OutWord(mine.OutCause, aboard);
            if (survival)
            {
                return Survived(mine.DryTicks, mine.Place, mine.OutCause);
            }

            if (stats.Winner == localSeat)
            {
                return "Last one dry!";
            }

            if (stats.Seats.Count == 1)
            {
                return gone + " — you stayed dry " + MatchTranscript.Clock(mine.DryTicks);
            }

            if (stats.Winner == -1 && mine.Place == 1)
            {
                return "The sea wins — nobody stays dry";
            }

            string title = gone + " — " + HudText.Ordinal(mine.Place) + " of " + stats.Seats.Count;

            // A shove long before she went is no shove over the side.
            if (mine.OutBy >= 0 && mine.OutCause != PlayerState.Cause.WithHer)
            {
                title += " — shoved by " + SeatName(mine.OutBy, false);
            }

            return title;
        }

        /// <summary>
        /// The title for a watcher: the last one dry, or that nobody stayed dry; under
        /// survival who lasted longest and how long — every seat placed first, when several did.
        /// </summary>
        public static string Watched(MatchStats stats, bool survival)
        {
            if (!survival)
            {
                return stats.Winner == -1 ? "The sea wins — nobody stays dry" : "Last one dry: " + SeatName(stats.Winner, true);
            }

            List<string> first = new List<string>();
            int lasted = 0;
            foreach (MatchStats.SeatStats line in stats.Standings())
            {
                if (line.Place == 1)
                {
                    first.Add(SeatName(line.Seat, true));
                    lasted = line.DryTicks;
                }
            }

            return "Lasted longest: " + string.Join(", ", first) + " · " + MatchTranscript.Clock(lasted);
        }

        /// <summary>A seat's survival as its title says it, and " — sunk with her" after it where it went down inside her.</summary>
        public static string Survived(int ticks, int place, PlayerState.Cause cause)
        {
            string title = "Survived " + MatchTranscript.Clock(ticks) + " · " + HudText.Ordinal(place);
            return cause == PlayerState.Cause.WithHer ? title + " — sunk with her" : title;
        }

        /// <summary>A seat's row: its place, its name, its time dry, shoves landed and knock-outs.</summary>
        public static string[] Row(MatchStats.SeatStats line, bool watched)
        {
            return new[]
            {
                HudText.Ordinal(line.Place),
                SeatName(line.Seat, watched),
                MatchTranscript.Clock(line.DryTicks),
                line.ShovesLanded.ToString(),
                line.Knockouts.ToString(),
            };
        }

        /// <summary>A ship's name as a heading: each word's first letter up (the Godot game's Language.titled).</summary>
        public static string Titled(string name)
        {
            string[] words = name.Replace('_', ' ').Split(' ');
            for (int at = 0; at < words.Length; at++)
            {
                if (words[at].Length != 0)
                {
                    words[at] = char.ToUpperInvariant(words[at][0]) + words[at].Substring(1);
                }
            }

            return string.Join(" ", words);
        }
    }
}
