using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the HUD says, from the snapshot and nothing else (D5): the Godot game's Hud and
    /// its match scene's words, ported as they stand — seats left, the match clock, the
    /// countdown and its "Go!", what the match is played for, the keys while play begins,
    /// and the line along the bottom once the local seat is out. Pure, so the edit-mode
    /// tests hold it to the Godot game's.
    /// </summary>
    public static class HudText
    {
        /// <summary>How long "Go!" stays up once the countdown is over, in seconds.</summary>
        public const double GoSeconds = 0.8;

        /// <summary>How long the keys' hints stay up once the countdown is over, in seconds.</summary>
        public const double HintSeconds = 6.0;

        /// <summary>The seat the local player plays (MatchLoop.LocalSeat).</summary>
        public const int LocalSeat = 0;

        /// <summary>The keys for play, as the game reads them (LocalInputSource): keyboard and mouse, then a pad.</summary>
        public const string Controls =
            "WASD move  ·  Space jump  ·  F / left click shove  ·  Shift / right click brace  ·  G grab  ·  Esc pause";

        /// <summary>What moves the view to another seat's eyes (LocalInputSource.CyclePressed).</summary>
        public const string Switch = "Q / E to switch";

        /// <summary>The seats still in, of how many.</summary>
        public static string SeatsLeft(List<Dictionary<string, object>> seats)
        {
            int left = 0;
            foreach (Dictionary<string, object> seat in seats)
            {
                if (!(bool)seat["out"])
                {
                    left++;
                }
            }

            return "Seats left " + left + " / " + seats.Count;
        }

        /// <summary>The countdown at a tick of a match counted down over so many ticks: whole seconds left, then "Go!" for a moment, else nothing.</summary>
        public static string Countdown(int tick, int countdown)
        {
            int left = countdown - tick;
            if (left > 0)
            {
                return ((int)Math.Ceiling(Ticks.ToSeconds(left))).ToString();
            }

            if (countdown > 0 && -left < Ticks.FromSeconds(GoSeconds))
            {
                return "Go!";
            }

            return string.Empty;
        }

        /// <summary>Whether the keys' hints are up at a tick: through the countdown and HintSeconds past it; never with no countdown.</summary>
        public static bool Hinting(int tick, int countdown)
        {
            return countdown > 0 && tick < countdown + Ticks.FromSeconds(HintSeconds);
        }

        /// <summary>
        /// What a seat plays for: to be the last one dry, or to last as long as she does —
        /// asked of the player, or, not playing, told a watcher.
        /// </summary>
        public static string Goal(MatchRules.MatchGoal goal, bool playing = true)
        {
            if (goal == MatchRules.MatchGoal.Survival)
            {
                return playing ? "Stay aboard as long as she floats." : "They stay aboard as long as she floats.";
            }

            return playing ? "Be the last one dry. Shove rivals into the sea." : "The last one dry wins.";
        }

        /// <summary>
        /// How a seat out of the match went: sunk inside her as she went, drowned with its
        /// head under, frozen where the cold put it out aboard, else overboard.
        /// </summary>
        public static string OutWord(PlayerState.Cause cause, bool aboard = false)
        {
            if (cause == PlayerState.Cause.WithHer)
            {
                return "Sunk";
            }

            if (cause == PlayerState.Cause.Drowned)
            {
                return "Drowned";
            }

            return aboard ? "Frozen" : "Overboard";
        }

        /// <summary>A place as English writes it: 1st, 2nd, 3rd, 4th, 11th, 12th, 13th, 21st.</summary>
        public static string Ordinal(int place)
        {
            int tens = place % 100;
            string suffix = tens >= 11 && tens <= 13
                ? "th"
                : (place % 10) switch
                {
                    1 => "st",
                    2 => "nd",
                    3 => "rd",
                    _ => "th",
                };
            return place + suffix;
        }

        /// <summary>A seat's name: You on the local seat, and Bot 1 on, by seat, for the bots after it.</summary>
        public static string SeatName(int seat)
        {
            return seat == LocalSeat ? "You" : "Bot " + seat;
        }

        /// <summary>Whose view it is: the local seat's own, or another's eyes.</summary>
        public static string WhoseView(int seat)
        {
            return seat == LocalSeat ? "through your own eyes" : "through " + SeatName(seat) + "'s eyes";
        }

        /// <summary>
        /// The line along the bottom while the local seat is out and the match goes on: how
        /// it went, its place of so many seats, and whose eyes the view is in; under it what
        /// moves to another's.
        /// </summary>
        public static string Spectating(PlayerState.Cause cause, int place, int seats, int eyes, bool aboard = false)
        {
            return OutWord(cause, aboard) + " — " + Ordinal(place) + " of " + seats + "   ·   " + WhoseView(eyes)
                + "\n" + Switch;
        }

        /// <summary>The keys into the free camera and to have it follow (LocalInputSource.FreePressed, FollowPressed).</summary>
        public const string FreeKey = "C";
        public const string FollowKey = "V";

        /// <summary>Whose view it names from the free camera: nobody's.</summary>
        public const string FreeView = "free camera";

        /// <summary>Whose view it is from the observer camera (--observer): watching the local seat, or another.</summary>
        public static string Observing(int seat)
        {
            return seat == LocalSeat ? "watching you" : "watching " + SeatName(seat);
        }

        /// <summary>What the follow key does from the free camera: has it follow the seat watched, or lets go of it while it follows.</summary>
        public static string Follow(bool following)
        {
            return FollowKey + " " + (following ? "let go" : "follow");
        }

        /// <summary>
        /// The spectating line with the detached views (the Godot game's spectating_text): as
        /// Spectating, the view named the free camera's while it is, or the observer's; the
        /// switch line ends on the key into the free camera — or back to the eyes from it —
        /// unless the observer's is the view, and from the free camera a last line says what
        /// the follow key does.
        /// </summary>
        public static string Spectating(
            PlayerState.Cause cause, int place, int seats, int eyes, bool aboard, bool observer, bool free, bool following)
        {
            string whose = free ? FreeView : observer ? Observing(eyes) : WhoseView(eyes);
            string text = OutWord(cause, aboard) + " — " + Ordinal(place) + " of " + seats + "   ·   " + whose + "\n" + Switch;
            if (!observer)
            {
                text += "   ·   " + FreeKey + " " + (free ? "eyes" : FreeView);
            }

            return free ? text + "\n" + Follow(following) : text;
        }

        /// <summary>
        /// The watcher's line while the match goes on (the Godot game's watching_text): whose
        /// eyes the view is in — the free camera's, or following a seat from it —, what
        /// switches the view and the key into the free camera or back, and from it what the
        /// follow key does. The seat is named as the results name it for a watcher. From the
        /// observer's (--observer) it names the seat the rig watches, and offers no free camera.
        /// </summary>
        public static string Watching(int seat, bool free, bool following, bool observer = false)
        {
            string named = ResultsText.SeatName(seat, true);
            if (observer)
            {
                return "Watching   ·   watching " + named + "\n" + Switch;
            }

            string whose = free ? (following ? "following " + named : FreeView) : "through " + named + "'s eyes";
            string text = "Watching   ·   " + whose + "\n" + Switch + "   ·   " + FreeKey + " " + (free ? "eyes" : FreeView);
            return free ? text + "\n" + Follow(following) : text;
        }

        /// <summary>The key Grab is pressed with, and the one held to climb out (LocalInputSource).</summary>
        public const string GrabKey = "G";
        public const string ClimbKey = "Space";

        /// <summary>
        /// Where a seat is, as the plate over its readouts names it (the Godot game's
        /// SeatRoom.named): the room it is in, else the deck it stands on, in words; "" for
        /// neither — a stair, a crate's lid, the air or the sea.
        /// </summary>
        public static string Place(ShipLayout layout, int room, int surface)
        {
            if (room >= 0 && room < layout.Rooms.Count)
            {
                return ResultsText.Titled(layout.Rooms[room].Name);
            }

            return surface >= 0 && surface < layout.Platforms.Count ? ResultsText.Titled(layout.Platforms[surface].Name) : string.Empty;
        }

        /// <summary>
        /// What the prompt under the crosshair says a Grab press would do (the Godot game's
        /// grab_words): take a bonus in reach, by its kind's title; let go of the prop in the
        /// hands; or grab one; empty for nothing.
        /// </summary>
        public static string Grab(GrabReach.Pressed press, Dictionary<string, object> snapshot, ShipLayout layout, BonusRules? bonusRules)
        {
            if (press.Aboard != -1 && bonusRules != null)
            {
                List<Dictionary<string, object>> bonuses = (List<Dictionary<string, object>>)snapshot["bonuses"];
                int kind = (int)bonuses[press.Aboard]["kind"];
                return GrabKey + " — take " + bonusRules.Kinds[kind].Title;
            }

            if (press.LetGo != -1)
            {
                return GrabKey + " — let go of the " + PropName(layout, press.LetGo);
            }

            return press.Prop != -1 ? GrabKey + " — grab the " + PropName(layout, press.Prop) : string.Empty;
        }

        /// <summary>
        /// The bonuses a seat holds, a run of one kind counted as one (the Godot game's
        /// held_bonuses): each kind in the order held, with how many of it in a row.
        /// </summary>
        public static List<(BonusKind Kind, int Count)> Held(List<BonusKind> bonuses)
        {
            List<(BonusKind Kind, int Count)> held = new List<(BonusKind Kind, int Count)>();
            foreach (BonusKind kind in bonuses)
            {
                if (held.Count != 0 && held[held.Count - 1].Kind == kind)
                {
                    held[held.Count - 1] = (kind, held[held.Count - 1].Count + 1);
                }
                else
                {
                    held.Add((kind, 1));
                }
            }

            return held;
        }

        /// <summary>The prompt while pressing on would climb out of the water.</summary>
        public static string Climb() => "Hold " + ClimbKey + " to climb";

        /// <summary>A prop's name in words: its kind's ("lifebuoy", "deck chair").</summary>
        public static string PropName(ShipLayout layout, int prop)
        {
            return layout.Props[prop].Kind.Replace('_', ' ');
        }
    }
}
