using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the results say once the match has ended (the Godot game's EndOverlay), from
    /// MatchStats and so from the events alone (D5): how long the local seat lasted and its
    /// place — "Survived 02:14.0 · 3rd" — or, for a watcher, who lasted longest; then a row a
    /// seat: its place, its name, how long it survived, shoves landed and knock-outs credited.
    /// Every match is played for survival: the Godot game's battle royale's words ("Last one
    /// dry!", "Overboard — 4th of 6") are gone with it. Pure, so the edit-mode tests hold it
    /// to the Godot game's survival words.
    /// </summary>
    public static class ResultsText
    {
        /// <summary>The table's headings, a seat's time in its score.</summary>
        public static readonly string[] Headings = { "Place", "Seat", "Survived", "Shoves landed", "Knock-outs" };

        /// <summary>The table's headings in the language in use.</summary>
        public static string[] Headed()
        {
            string[] english = Headings;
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

        /// <summary>
        /// The win's plate's hint line on the device last used (the Rust game's ADR 0107): Esc
        /// plays on and R goes to the results; on a pad, whose Start plays on (the pause is heard
        /// first), only that — Results is its button's.
        /// </summary>
        public static string WinHint(bool pad, PadFamily family)
        {
            return pad
                ? InputPrompts.Word("pause", true, family, KeyBindings.Local) + " — " + Language.T("continue")
                : Language.T("Esc — continue   ·   R — results");
        }

        /// <summary>The line over a match played on past its win: won, and the key that brings its plate back for the results.</summary>
        public static string WonLine(bool pad, PadFamily family)
        {
            string key = pad
                ? InputPrompts.Word("pause", true, family, KeyBindings.Local) + " — " + Language.T("results")
                : Language.T("Esc — results");
            return Language.T("You won") + "   ·   " + key;
        }

        /// <summary>The out plate's line while the match is skipped to its result: how far it has got.</summary>
        public static string Skipping(int tick)
        {
            return Language.F("Skipping to the result · %s", MatchTranscript.Clock(tick));
        }

        /// <summary>A seat's name: You on the local seat and Bot 1 on for the bots after it; with no local seat, Bot 1 on from the first.</summary>
        public static string SeatName(int seat, bool watched)
        {
            return watched && HudText.Names == null ? Language.F("Bot %d", seat + 1) : HudText.SeatName(seat);
        }

        /// <summary>
        /// The results' title: how long the local seat lasted and its place, or for a watcher
        /// (-1) who lasted longest.
        /// </summary>
        public static string Title(MatchStats stats, int localSeat)
        {
            if (localSeat < 0)
            {
                return Watched(stats);
            }

            MatchStats.SeatStats mine = stats.Seats[localSeat];
            return Survived(mine.DryTicks, mine.Place, mine.OutCause);
        }

        /// <summary>
        /// The title for a watcher: who lasted longest and how long — every seat placed first,
        /// when several did.
        /// </summary>
        public static string Watched(MatchStats stats)
        {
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

        /// <summary>A seat's row: its place, its name, how long it survived, shoves landed and knock-outs.</summary>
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

        /// <summary>
        /// The damage line over her fate (the Rust game's ADR 0146): what struck her and how many
        /// compartments it opened — "Struck head-on, her bow crushed; her seams sprang: 3
        /// compartments open." — in the language in use; "" while her sinking has no hit. Nothing
        /// tells it during the match: the players learn it here.
        /// </summary>
        public static string Wounds(SinkSchedule schedule)
        {
            if (!MatchTranscript.WoundsTold(schedule, out List<string> told, out int compartments))
            {
                return string.Empty;
            }

            return Wounds(told, compartments);
        }

        /// <summary>The damage line of some wounds' words, in their order, and the compartments they opened.</summary>
        public static string Wounds(List<string> told, int compartments)
        {
            // Each cause after the first joined on as each language does: French spaces its semicolon.
            string joined = "";
            foreach (string words in told)
            {
                joined = joined.Length == 0 ? Language.T(words) : Language.F("%s; %s", joined, Language.T(words));
            }

            string causes = Language.Capital(joined);
            return compartments == 1
                ? Language.F("%s: 1 compartment open.", causes)
                : Language.F("%s: %d compartments open.", causes, compartments);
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
