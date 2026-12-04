using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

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

        /// <summary>The table's headings in the language in use: Headings, or SurvivalHeadings under survival.</summary>
        public static string[] Headed(bool survival)
        {
            string[] english = survival ? SurvivalHeadings : Headings;
            string[] said = new string[english.Length];
            for (int at = 0; at < english.Length; at++)
            {
                said[at] = Language.T(english[at]);
            }

            return said;
        }

        /// <summary>
        /// The results' hint line on the device last used: the keyboard's R or a pad's Start plays
        /// again and Q quits; on a pad, which has no quit of its own, only what plays again.
        /// </summary>
        public static string Hint(bool pad, PadFamily family)
        {
            return pad
                ? InputPrompts.Word("restart", true, family, KeyBindings.Local) + " — " + Language.T("play again")
                : Language.T("R or Start — play again   ·   Q — quit");
        }

        /// <summary>
        /// The out plate's hint line on the device last used: Esc watches on and R plays again;
        /// on a pad, whose Start does both and watches (the pause is heard first), only what
        /// watches — Rematch is its button's (the Godot game's OutPlate.hint_words).
        /// </summary>
        public static string OutHint(bool pad, PadFamily family)
        {
            return pad
                ? InputPrompts.Word("pause", true, family, KeyBindings.Local) + " — " + Language.T("watch")
                : Language.T("Esc — watch   ·   R — rematch");
        }

        /// <summary>A seat's name: You on the local seat and Bot 1 on for the bots after it; with no local seat, Bot 1 on from the first.</summary>
        public static string SeatName(int seat, bool watched)
        {
            return watched && HudText.Names == null ? Language.F("Bot %d", seat + 1) : HudText.SeatName(seat);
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
                return Language.T("Last one dry!");
            }

            if (stats.Seats.Count == 1)
            {
                return Language.F("%s — you stayed dry %s", gone, MatchTranscript.Clock(mine.DryTicks));
            }

            if (stats.Winner == -1 && mine.Place == 1)
            {
                return Language.T("The sea wins — nobody stays dry");
            }

            string title = Language.F("%s — %s of %d", gone, HudText.Ordinal(mine.Place), stats.Seats.Count);

            // A shove long before she went is no shove over the side.
            if (mine.OutBy >= 0 && mine.OutCause != PlayerState.Cause.WithHer)
            {
                title += Language.F(" — shoved by %s", SeatName(mine.OutBy, false));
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
                return stats.Winner == -1
                    ? Language.T("The sea wins — nobody stays dry")
                    : Language.F("Last one dry: %s", SeatName(stats.Winner, true));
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

            return Language.F("Lasted longest: %s · %s", string.Join(", ", first), MatchTranscript.Clock(lasted));
        }

        /// <summary>A seat's survival as its title says it, and " — sunk with her" after it where it went down inside her.</summary>
        public static string Survived(int ticks, int place, PlayerState.Cause cause)
        {
            string title = Language.F("Survived %s · %s", MatchTranscript.Clock(ticks), HudText.Ordinal(place));
            return cause == PlayerState.Cause.WithHer ? title + Language.T(" — sunk with her") : title;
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

        /// <summary>
        /// The fate line under the table (the Godot game's EndOverlay.fate_of): her name, how her
        /// sinking ends (MatchTranscript.Founders) and how much of it was played, in the language
        /// in use; "" while her sinking has no timeline.
        /// </summary>
        public static string Fate(string shipName, SinkSchedule schedule, int tick)
        {
            SinkTimeline? timeline = schedule.Timeline();
            if (timeline == null)
            {
                return string.Empty;
            }

            string share = SimText.Fixed(SimMath.Clamp(MatchTranscript.SharePlayed(schedule, tick), 0.0, 1.0) * 100.0, 0);
            return Language.F(
                "%s · %s · %.0f%% of her sinking played",
                Language.Titled(shipName.ToLowerInvariant()),
                Language.T(MatchTranscript.Founders(OutcomeClassifier.Labels(timeline))),
                share);
        }

        /// <summary>The small words a heading keeps small but as its first: "Aft of O", not the Godot game's "Aft Of O".</summary>
        public static readonly HashSet<string> SmallWords = new HashSet<string> { "a", "an", "and", "at", "by", "for", "in", "of", "on", "or", "the", "to", "with" };

        /// <summary>
        /// A name as a heading in English: each word's first letter up (the Godot game's
        /// String.capitalize), but a small word's (SmallWords) after the first — a room "E
        /// deck aft of O" in a bonus's notice read "Aft Of O".
        /// </summary>
        public static string Titled(string name)
        {
            string[] words = name.Replace('_', ' ').Split(' ');
            for (int at = 0; at < words.Length; at++)
            {
                if (words[at].Length != 0 && (at == 0 || !SmallWords.Contains(words[at])))
                {
                    words[at] = char.ToUpperInvariant(words[at][0]) + words[at].Substring(1);
                }
            }

            return string.Join(" ", words);
        }
    }
}
