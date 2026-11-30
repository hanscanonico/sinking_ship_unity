using System;
using System.Collections.Generic;

namespace SinkingShip.Game
{
    /// <summary>
    /// Names the button behind an action on the device last used — the keyboard and mouse, or a
    /// pad — so a hint says what to press on the one in hand (the Godot game's InputPrompts).
    /// The keyboard's and mouse's words are the bindings' (KeyBindings.Local), so a rebinding
    /// renames its prompt with it; a pad's are its own buttons for the action
    /// (LocalInputSource.PadOf), named as that pad labels them: Xbox's A and LB, or — where the
    /// Godot game says A on every pad — a PlayStation's Cross and L1 (PadFamily).
    ///
    /// Which device was last used is LocalInputSource's to notice, the one place input is read
    /// (Use); a stick pushed less than StickDrift or a mouse moved less than MouseDrift pixels
    /// in a frame is drift, not a player picking it up. Changed tells the screens that name
    /// keys to say themselves again.
    /// </summary>
    public static class InputPrompts
    {
        /// <summary>The context the catalogs know a pad's button under: a pad's Back is not a menu's.</summary>
        public const string PadContext = "pad";

        /// <summary>A stick pushed less than this is drift, not a player picking the pad up.</summary>
        public const double StickDrift = 0.5;

        /// <summary>A mouse moved fewer pixels than this in a frame is a nudged desk, not a player taking it up.</summary>
        public const double MouseDrift = 4.0;

        /// <summary>Whether a pad was the last device used.</summary>
        public static bool Pad { get; private set; }

        /// <summary>How the pad last used labels its buttons.</summary>
        public static PadFamily Family { get; private set; }

        /// <summary>The device last used changed: every hint naming a key is said again.</summary>
        public static event Action? Changed;

        /// <summary>The Xbox pad's names for its controls.</summary>
        private static readonly Dictionary<PadButton, string> XboxWords = new Dictionary<PadButton, string>
        {
            [PadButton.South] = "A",
            [PadButton.East] = "B",
            [PadButton.West] = "X",
            [PadButton.North] = "Y",
            [PadButton.LeftShoulder] = "LB",
            [PadButton.RightShoulder] = "RB",
            [PadButton.LeftTrigger] = "LT",
            [PadButton.RightTrigger] = "RT",
            [PadButton.Start] = "Start",
            [PadButton.Select] = "Back",
            [PadButton.LeftStickPress] = "L3",
            [PadButton.RightStickPress] = "R3",
        };

        /// <summary>The PlayStation pad's names for its controls, where they are not Xbox's.</summary>
        private static readonly Dictionary<PadButton, string> PlayStationWords = new Dictionary<PadButton, string>
        {
            [PadButton.South] = "Cross",
            [PadButton.East] = "Circle",
            [PadButton.West] = "Square",
            [PadButton.North] = "Triangle",
            [PadButton.LeftShoulder] = "L1",
            [PadButton.RightShoulder] = "R1",
            [PadButton.LeftTrigger] = "L2",
            [PadButton.RightTrigger] = "R2",
            [PadButton.Start] = "Options",
            [PadButton.Select] = "Share",
        };

        /// <summary>Every pad's names for the d-pad's ways, under PadContext, and for its sticks, as the Godot game's catalogs have them.</summary>
        private static readonly Dictionary<PadButton, string> SharedWords = new Dictionary<PadButton, string>
        {
            [PadButton.DpadUp] = "d-pad up",
            [PadButton.DpadDown] = "d-pad down",
            [PadButton.DpadLeft] = "d-pad left",
            [PadButton.DpadRight] = "d-pad right",
            [PadButton.LeftStick] = "Left stick",
            [PadButton.RightStick] = "Right stick",
        };

        /// <summary>Takes a device as the last used, telling Changed when that is news.</summary>
        public static void Use(bool pad, PadFamily family)
        {
            if (pad == Pad && (!pad || family == Family))
            {
                return;
            }

            Pad = pad;
            if (pad)
            {
                Family = family;
            }

            Changed?.Invoke();
        }

        /// <summary>
        /// Whether a pad is the device last used after a frame in which, on the pad, a button
        /// went down and its sticks were pushed so far, and on the keyboard and mouse, a key or a
        /// button went down or the wheel turned and the mouse moved so many pixels: a pad's press
        /// or a stick past drift takes the pad up, a key, a click, a turn of the wheel or the
        /// mouse moved past drift the keyboard; with neither, the last stays.
        /// </summary>
        public static bool Next(bool pad, bool padPressed, double padStick, bool keyPressed, double mouseMoved)
        {
            if (keyPressed || mouseMoved >= MouseDrift)
            {
                return false;
            }

            return pad || padPressed || padStick >= StickDrift;
        }

        /// <summary>What a pad of a family calls one of its controls, in the language in use.</summary>
        public static string PadWord(PadButton button, PadFamily family)
        {
            if (family == PadFamily.PlayStation && PlayStationWords.TryGetValue(button, out string shape))
            {
                return Language.T(shape, PadContext);
            }

            if (XboxWords.TryGetValue(button, out string named))
            {
                return Language.T(named, PadContext);
            }

            string shared = SharedWords[button];
            return button == PadButton.LeftStick || button == PadButton.RightStick ? Language.T(shared) : Language.T(shared, PadContext);
        }

        /// <summary>Every English word a pad is named by, with the context it is looked up under: the catalogs' to hold.</summary>
        public static List<KeyValuePair<string, string>> PadWords()
        {
            List<KeyValuePair<string, string>> words = new List<KeyValuePair<string, string>>();
            foreach (Dictionary<PadButton, string> family in new[] { XboxWords, PlayStationWords, SharedWords })
            {
                foreach (KeyValuePair<PadButton, string> word in family)
                {
                    bool stick = word.Key == PadButton.LeftStick || word.Key == PadButton.RightStick;
                    words.Add(new KeyValuePair<string, string>(stick ? "" : PadContext, word.Value));
                }
            }

            return words;
        }

        /// <summary>What to press for an action on the device last used: its pad's first control, or its first key as bound.</summary>
        public static string Word(string action) => Word(action, Pad, Family, KeyBindings.Local);

        /// <summary>What to press for an action on a pad of a family when pad, else on the keyboard and mouse as bound; a dash for nothing.</summary>
        public static string Word(string action, bool pad, PadFamily family, KeyBindings bindings)
        {
            if (!pad)
            {
                return bindings.Word(action);
            }

            return LocalInputSource.PadOf.TryGetValue(action, out PadButton[] buttons) && buttons.Length != 0
                ? PadWord(buttons[0], family)
                : "—";
        }

        /// <summary>
        /// An action's two ways in, as the hints name them: on the keyboard and mouse its first
        /// key and first mouse button ("F / left click"), on a pad its first two controls
        /// ("X / RT"); the one alone where it has one.
        /// </summary>
        public static string Both(string action, bool pad, PadFamily family, KeyBindings bindings)
        {
            if (pad)
            {
                if (!LocalInputSource.PadOf.TryGetValue(action, out PadButton[] buttons) || buttons.Length == 0)
                {
                    return "—";
                }

                string first = PadWord(buttons[0], family);
                return buttons.Length > 1 ? first + " / " + PadWord(buttons[1], family) : first;
            }

            string key = string.Empty;
            string click = string.Empty;
            foreach (KeyInput input in bindings.KeysOf(action))
            {
                if (input.IsMouse && click.Length == 0)
                {
                    click = Language.Small(KeyBindings.WordOf(input));
                }
                else if (!input.IsMouse && key.Length == 0)
                {
                    key = KeyBindings.WordOf(input);
                }
            }

            return key.Length == 0 ? click : click.Length == 0 ? key : key + " / " + click;
        }
    }
}
