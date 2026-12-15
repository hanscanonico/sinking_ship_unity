using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the HUD says, from the snapshot and nothing else (D5): the Godot game's Hud and
    /// its match scene's words, ported as they stand — seats left, the match clock, the
    /// countdown and its "Go!", what the match is played for, the keys while play begins,
    /// and the line along the bottom once the local seat is out —, each in the language in
    /// use (Language), English unless one is chosen. Pure, so the edit-mode tests hold it to
    /// the Godot game's.
    /// </summary>
    public static class HudText
    {
        /// <summary>How long "Go!" stays up once the countdown is over, in seconds.</summary>
        public const double GoSeconds = 0.8;

        /// <summary>How long the keys' hints stay up once the countdown is over, in seconds.</summary>
        public const double HintSeconds = 6.0;

        /// <summary>The seat the local player plays (MatchLoop.LocalSeat): 0 offline, the server's seat online.</summary>
        public static int LocalSeat { get; set; }

        /// <summary>Every seat's name, where a match names them (online: the room's players); null for You and the bots.</summary>
        public static string[]? Names { get; set; }

        /// <summary>The keys that move the view to the seat before and after (LocalInputSource.CyclePressed), as bound (KeyBindings.Local) or on the pad last used (InputPrompts).</summary>
        public static string BeforeKey => InputPrompts.Word("spectate_previous");
        public static string AfterKey => InputPrompts.Word("spectate_next");

        /// <summary>The keys into the free camera and to have it follow (LocalInputSource.FreePressed, FollowPressed), as bound.</summary>
        public static string FreeKey => InputPrompts.Word("spectate_free");
        public static string FollowKey => InputPrompts.Word("spectate_follow");

        /// <summary>The key into the ghost and back (LocalInputSource.GhostPressed), as bound.</summary>
        public static string GhostKey => InputPrompts.Word("spectate_ghost");

        /// <summary>The key Grab is pressed with, as bound.</summary>
        public static string GrabKey => InputPrompts.Word("grab");

        /// <summary>The keys for play on the device last used (InputPrompts).</summary>
        public static string Controls() => Controls(InputPrompts.Pad, InputPrompts.Family);

        /// <summary>
        /// The keys for play, as the game reads them (LocalInputSource): on the keyboard and
        /// mouse as they are bound (KeyBindings.Local),
        /// "WASD move  ·  Space jump  ·  F / left click shove  ·  Shift / right click brace  ·  G grab  ·  Esc pause";
        /// on a pad when pad, "Left stick move  ·  A jump  ·  X / RT shove  ·  RB / LT brace  ·  LB grab  ·  Start pause".
        /// </summary>
        public static string Controls(bool pad, PadFamily family)
        {
            KeyBindings keys = KeyBindings.Local;
            static string Hint(string keys, string action) => keys + " " + Language.T(action);
            string Word(string action) => InputPrompts.Word(action, pad, family, keys);
            string[] ways = { Word("move_up"), Word("move_left"), Word("move_down"), Word("move_right") };
            bool letters = Array.TrueForAll(ways, way => way.Length == 1);
            return string.Join(
                "  ·  ",
                Hint(pad ? ways[0] : string.Join(letters ? "" : " ", ways), "move"),
                Hint(Word("jump"), "jump"),
                Hint(InputPrompts.Both("shove", pad, family, keys), "shove"),
                Hint(InputPrompts.Both("brace", pad, family, keys), "brace"),
                Hint(Word("grab"), "grab"),
                Hint(Word("pause"), "pause"));
        }

        /// <summary>What moves the view to another seat's eyes once out, said ahead, as the pause lists it: "Q / E to switch once you are out".</summary>
        public static string SwitchOnceOut() => Language.F("%s / %s to switch once you are out", BeforeKey, AfterKey);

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

            return Language.F("Seats left %d / %d", left, seats.Count);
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
                return Language.T("Go!");
            }

            return string.Empty;
        }

        /// <summary>Whether the keys' hints are up at a tick: through the countdown and HintSeconds past it; never with no countdown.</summary>
        public static bool Hinting(int tick, int countdown)
        {
            return countdown > 0 && tick < countdown + Ticks.FromSeconds(HintSeconds);
        }

        /// <summary>
        /// What a seat plays for — to last as long as she does, as every match is played —
        /// asked of the player, or, not playing, told a watcher.
        /// </summary>
        public static string Goal(bool playing = true)
        {
            return Language.T(playing ? "Stay aboard as long as she floats." : "They stay aboard as long as she floats.");
        }

        /// <summary>
        /// How a seat out of the match went: sunk inside her as she went, drowned with its
        /// head under, frozen where the cold put it out aboard, else overboard.
        /// </summary>
        public static string OutWord(PlayerState.Cause cause, bool aboard = false)
        {
            if (cause == PlayerState.Cause.WithHer)
            {
                return Language.T("Sunk");
            }

            if (cause == PlayerState.Cause.Drowned)
            {
                return Language.T("Drowned");
            }

            return Language.T(aboard ? "Frozen" : "Overboard");
        }

        /// <summary>A place as the language writes it (Language.Ordinal): in English 1st, 2nd, 3rd, 4th, 11th, 12th, 13th, 21st.</summary>
        public static string Ordinal(int place) => Language.Ordinal(place);

        /// <summary>A seat's name: You on the local seat, and Bot 1 on, by seat, for the bots after it.</summary>
        public static string SeatName(int seat)
        {
            if (Names != null && seat >= 0 && seat < Names.Length)
            {
                return Names[seat];
            }

            return seat == LocalSeat ? Language.T("You") : Language.F("Bot %d", seat);
        }

        /// <summary>Whose view it is: the local seat's own, or another's eyes.</summary>
        public static string WhoseView(int seat)
        {
            return seat == LocalSeat ? Language.T("through your own eyes") : Language.F("through %s's eyes", SeatName(seat));
        }

        /// <summary>
        /// The line along the bottom while the local seat is out and the match goes on: how
        /// it went, its place of so many seats, and whose eyes the view is in; under it what
        /// moves to another's.
        /// </summary>
        public static string Spectating(PlayerState.Cause cause, int place, int seats, int eyes, bool aboard = false)
        {
            return Language.F(
                "%s — %s of %d   ·   %s\n%s / %s to switch", OutWord(cause, aboard), Ordinal(place), seats, WhoseView(eyes), BeforeKey, AfterKey);
        }

        /// <summary>Whose view it names from the free camera: nobody's.</summary>
        public static string FreeView() => Language.T("free camera");

        /// <summary>Whose view it is from the observer camera (--observer): watching the local seat, or another.</summary>
        public static string Observing(int seat)
        {
            return seat == LocalSeat ? Language.T("watching you") : Language.F("watching %s", SeatName(seat));
        }

        /// <summary>What the follow key does from the free camera: has it follow the seat watched, or lets go of it while it follows.</summary>
        public static string Follow(bool following)
        {
            return FollowKey + " " + Language.T(following ? "let go" : "follow");
        }

        /// <summary>Whose view it names from the ghost (GhostWalk): nobody's.</summary>
        public static string GhostView() => Language.T("ghost");

        /// <summary>What the ghost's key does: into the ghost, or back to the eyes while the view is the ghost's.</summary>
        public static string Ghost(bool ghost)
        {
            return GhostKey + " " + Language.T(ghost ? "eyes" : "ghost");
        }

        /// <summary>
        /// The spectating line with the detached views (the Godot game's spectating_text): as
        /// Spectating, the view named the free camera's or the ghost's while it is, or the
        /// observer's; the switch line ends on the key into the free camera — or back to the
        /// eyes from it — unless the observer's is the view, and a last line says, from the free
        /// camera, what the follow key does and, but from the observer's, what the ghost's does.
        /// </summary>
        public static string Spectating(
            PlayerState.Cause cause, int place, int seats, int eyes, bool aboard, bool observer, bool free, bool following, bool ghost = false)
        {
            string whose = free ? FreeView() : ghost ? GhostView() : observer ? Observing(eyes) : WhoseView(eyes);
            string text = Language.F(
                "%s — %s of %d   ·   %s\n%s / %s to switch", OutWord(cause, aboard), Ordinal(place), seats, whose, BeforeKey, AfterKey);
            if (!observer)
            {
                text += "   ·   " + FreeKey + " " + (free ? Language.T("eyes") : FreeView());
            }

            return text + LastLine(free, following, !observer, ghost);
        }

        /// <summary>
        /// The watcher's line while the match goes on (the Godot game's watching_text): whose
        /// eyes the view is in — the free camera's, following a seat from it, or the ghost's —,
        /// what switches the view and the key into the free camera or back, and last what the
        /// follow key does from the free camera and what the ghost's key does. The seat is
        /// named as the results name it for a watcher. From the observer's (--observer) it
        /// names the seat the rig watches, and offers neither the free camera nor the ghost.
        /// </summary>
        public static string Watching(int seat, bool free, bool following, bool observer = false, bool ghost = false)
        {
            string named = ResultsText.SeatName(seat, true);
            if (observer)
            {
                return Language.F("Watching   ·   %s\n%s / %s to switch", Language.F("watching %s", named), BeforeKey, AfterKey);
            }

            string whose = free ? (following ? Language.F("following %s", named) : FreeView())
                : ghost ? GhostView() : Language.F("through %s's eyes", named);
            string text = Language.F(
                "Watching   ·   %s\n%s / %s to switch   ·   %s %s", whose, BeforeKey, AfterKey, FreeKey, free ? Language.T("eyes") : FreeView());
            return text + LastLine(free, following, true, ghost);
        }

        /// <summary>
        /// The spectating and the watcher's lines' last (the Godot game's _last_line): from the
        /// free camera what the follow key does, and where the ghost is offered what its key
        /// does; empty for neither, else on a line of its own.
        /// </summary>
        private static string LastLine(bool free, bool following, bool offered, bool ghost)
        {
            List<string> keys = new List<string>();
            if (free)
            {
                keys.Add(Follow(following));
            }

            if (offered)
            {
                keys.Add(Ghost(ghost));
            }

            return keys.Count == 0 ? string.Empty : "\n" + string.Join("   ·   ", keys);
        }

        /// <summary>
        /// Where a seat is, as the plate over its readouts names it (the Godot game's
        /// SeatRoom.named): the room it is in, else the deck it stands on, in words; "" for
        /// neither — a stair, a crate's lid, the air or the sea.
        /// </summary>
        public static string Place(ShipLayout layout, int room, int surface)
        {
            if (room >= 0 && room < layout.Rooms.Count)
            {
                return Language.Titled(layout.Rooms[room].Name);
            }

            return surface >= 0 && surface < layout.Platforms.Count ? Language.Titled(layout.Platforms[surface].Name) : string.Empty;
        }

        /// <summary>
        /// Where a seat of a snapshot is (Place): the room its feet are in, else the deck it
        /// stands on, while its piece of her floats on her keel; "" while that piece lies over.
        /// On whichever piece it walks — a piece's points are her ship space — as the Godot
        /// game's FirstPersonHud.place: asked of the first piece only, the plate went blank on
        /// her stern for the rest of a match once she broke in two.
        /// </summary>
        public static string SeatPlace(ShipLayout layout, RoomIndex rooms, Dictionary<string, object> snapshot, Dictionary<string, object> seat, double step)
        {
            if (MatchState.UpOf(snapshot, seat) != (int)Faces.Up.Deck)
            {
                return string.Empty;
            }

            return Place(layout, rooms.RoomAt((Vec3)seat["pos"], step), (int)seat["surface"]);
        }

        /// <summary>
        /// What the prompt under the crosshair says a Grab press would do (the Godot game's
        /// grab_words): take a bonus in reach, by its kind's title; let go of the prop in the
        /// hands; or grab one, the prop with its article; empty for nothing.
        /// </summary>
        public static string Grab(GrabReach.Pressed press, Dictionary<string, object> snapshot, ShipLayout layout, BonusRules? bonusRules)
        {
            if (press.Aboard != -1 && bonusRules != null)
            {
                List<Dictionary<string, object>> bonuses = (List<Dictionary<string, object>>)snapshot["bonuses"];
                int kind = (int)bonuses[press.Aboard]["kind"];
                return Language.F("%s — take %s", GrabKey, Language.T(bonusRules.Kinds[kind].Title));
            }

            if (press.LetGo != -1)
            {
                return Language.F("%s — let go of the %s", GrabKey, Language.WithArticle(PropName(layout, press.LetGo)));
            }

            return press.Prop != -1
                ? Language.F("%s — grab the %s", GrabKey, Language.WithArticle(PropName(layout, press.Prop)))
                : string.Empty;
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

        /// <summary>The prompt while pressing on would climb out of the water: forward held, as the Godot game names it.</summary>
        public static string Climb() => Language.F("Hold %s to climb", InputPrompts.Word("move_up"));

        /// <summary>The prompt on a face too steep to stand on, where Grab held scrambles (the Rust game's ADR 0106).</summary>
        public static string Scramble() => Language.F("Hold %s to scramble", InputPrompts.Word("grab"));

        /// <summary>The prompt while a Grab press would catch a railing or a deck edge (ADR 0106).</summary>
        public static string CatchHold() => Language.F("%s — catch hold", InputPrompts.Word("grab"));

        /// <summary>The prompt while hanging by a railing or a deck edge (ADR 0106).</summary>
        public static string LetGoHold() => Language.F("%s — let go", InputPrompts.Word("grab"));

        /// <summary>A prop's name in words: its kind's ("lifebuoy", "deck chair"), in English — the key its translation is found by.</summary>
        public static string PropName(ShipLayout layout, int prop)
        {
            return layout.Props[prop].Kind.Replace('_', ' ');
        }
    }
}
