using System;
using System.Collections.Generic;
using System.Globalization;
using SinkingShip.Core;
using SinkingShip.Core.Net;

namespace SinkingShip.Game
{
    /// <summary>
    /// What a room on a server says while its players wait (the Godot game's RoomScreen's
    /// words): what it waits for under its code, and a quick game's count down, from its
    /// roster and nothing else.
    /// </summary>
    public static class RoomText
    {
        /// <summary>
        /// When a roster's waiting quick game starts, in milliseconds on the clock that heard the
        /// roster at heardMs; -1 for a room that starts nothing on its own, or whose match is on.
        /// </summary>
        public static long QuickEndsMs(RoomRoster? roster, long heardMs)
        {
            if (roster == null || !roster.Quick || roster.Playing)
            {
                return -1;
            }

            return heardMs + (long)(Ticks.ToSeconds((int)roster.StartsIn) * 1000.0);
        }

        /// <summary>The whole seconds from now to an end, none once it has passed.</summary>
        public static int SecondsUntil(long endsMs, long nowMs)
        {
            long left = endsMs - nowMs;
            return left <= 0 ? 0 : (int)((left + 999) / 1000);
        }

        /// <summary>
        /// What the room waits for: ended when the match it shows as on is the one this player
        /// just saw end, begun when it is this player's next, being made; a quick game's seconds
        /// left, or -1 for none.
        /// </summary>
        public static string Status(RoomRoster roster, bool ended, bool begun, int secondsLeft)
        {
            bool nobodyPlays = roster.Seated().Count == 0;
            string said;
            if (ended)
            {
                said = Language.T("That match is over: the room opens again in a moment.");
            }
            else if (begun)
            {
                said = Language.T("The match begins: it shows in a moment.");
            }
            else if (roster.Playing)
            {
                said = Language.T("A match is on in this room: it waits for that one to end.");
            }
            else if (nobodyPlays)
            {
                said = Language.T("Everyone here watches: someone has to play.");
            }
            else if (roster.Quick && secondsLeft > 0)
            {
                said = Language.F("Quick game: it starts in %d s with everyone aboard. Bots take the rest.", secondsLeft);
            }
            else if (roster.Quick)
            {
                said = Language.T("Quick game: starting…");
            }
            else if (roster.YouHost())
            {
                said = Language.T("You host: start when everyone is aboard. Bots take the empty seats.");
            }
            else
            {
                said = Language.T("Waiting for the host to start.");
            }

            if (roster.YouWatch() && !roster.Playing && !nobodyPlays)
            {
                said += Language.T(" You watch: you take no seat.");
            }

            return said;
        }

        /// <summary>The count of the room's seats held by players, as its list heads it.</summary>
        public static string Aboard(int players, int seats)
        {
            return Language.F("Aboard · %d of %d", players, seats);
        }

        /// <summary>
        /// The room's match as those who cannot change it read it (the Rust port's
        /// room_text::choices): a line to each choice, its name and what was chosen — the ship,
        /// her scenario when one is named, the seats, the bots, the time of day, and the rules.
        /// </summary>
        public static List<KeyValuePair<string, string>> Choices(RoomChoices choices)
        {
            List<KeyValuePair<string, string>> lines = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>(Language.T("Ship"), MenuText.Shown(choices.Ship)),
            };
            if (choices.Scenario.Length != 0)
            {
                lines.Add(new KeyValuePair<string, string>(Language.T("Scenario"), MenuText.Shown(choices.Scenario)));
            }

            int time = Array.IndexOf(RoomChoices.Times, choices.Time);
            string pace = choices.Fast ? Language.T("Fast sinking") : Language.T("Steady sinking");
            string bonuses = choices.Bonuses ? Language.T("Bonuses") : Language.T("No bonuses");
            lines.Add(new KeyValuePair<string, string>(Language.T("Seats"), choices.Seats.ToString(CultureInfo.InvariantCulture)));
            lines.Add(new KeyValuePair<string, string>(Language.T("Bots"), MenuText.Shown(choices.BotTier)));
            lines.Add(new KeyValuePair<string, string>(Language.T("Time of day"), time >= 0 && time < Dusk.Names.Length ? Language.T(Dusk.Names[time]) : choices.Time));
            lines.Add(new KeyValuePair<string, string>(Language.T("Rules"), pace + " · " + bonuses));
            return lines;
        }
    }
}
