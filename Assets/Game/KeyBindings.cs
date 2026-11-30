using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SinkingShip.Core.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SinkingShip.Game
{
    /// <summary>
    /// The keys of play the player chose over the game's (the Godot game's KeyBindings): at
    /// most one key or mouse button for each of the move's four ways, jump, shove, brace, grab
    /// and pause, and for the switches of view, the free camera, its follow and the ghost once
    /// out — one set, so a key of play never also answers to watching. An action left unchosen
    /// keeps the game's keys (Defaults). A chosen one heads the action's keys in place of the
    /// game's first of its kind — a key for a key, a mouse button for a mouse button — so the
    /// arrows still move and a click still shoves; an alternate another action is given goes
    /// from this one. A pad's buttons are never touched. The switches of view, the free
    /// camera's keys and the ghost's act in replays too, which hear their own keys and Escape
    /// first (LocalInputSource.ReplayKeys), so a bind that would leave one of them on one of
    /// those is refused (InReplays).
    ///
    /// The settings screen edits Local and saves it at Path; LocalInputSource reads the keys
    /// each action answers to from it (KeysOf), and the frames it makes carry actions, never
    /// keys, so the sim sees none of it (D3). The file is one players pass round, and so read
    /// as plain JSON of at most MaxBytes, each entry kept only when it is one the settings
    /// screen could have saved.
    /// </summary>
    public sealed class KeyBindings
    {
        public const string FileName = "key_bindings.json";
        public const int MaxBytes = 4096;

        /// <summary>What may be rebound, in the settings screen's order, by the Godot game's names for them.</summary>
        public static readonly string[] Actions =
        {
            "move_up", "move_down", "move_left", "move_right", "jump", "shove", "brace", "grab", "pause",
            "spectate_previous", "spectate_next", "spectate_free", "spectate_follow", "spectate_ghost",
        };

        /// <summary>Each action's name on the settings screen, in English (Language.T says it).</summary>
        public static readonly IReadOnlyDictionary<string, string> Titles = new Dictionary<string, string>
        {
            ["move_up"] = "Forward",
            ["move_down"] = "Backward",
            ["move_left"] = "Left",
            ["move_right"] = "Right",
            ["jump"] = "Jump",
            ["shove"] = "Shove",
            ["brace"] = "Brace",
            ["grab"] = "Grab",
            ["pause"] = "Pause",
            ["spectate_previous"] = "Previous view",
            ["spectate_next"] = "Next view",
            ["spectate_free"] = "Free camera",
            ["spectate_follow"] = "Follow",
            ["spectate_ghost"] = "Ghost",
        };

        /// <summary>The actions that also act in replays, where a replay's own keys and Escape are heard before them.</summary>
        public static readonly string[] InReplays =
        {
            "spectate_previous", "spectate_next", "spectate_free", "spectate_follow", "spectate_ghost",
        };

        /// <summary>The game's keys and mouse buttons for each action, in the Godot game's project's order.</summary>
        private static readonly Dictionary<string, KeyInput[]> Defaults = new Dictionary<string, KeyInput[]>
        {
            ["move_up"] = new[] { KeyInput.Of(Key.W), KeyInput.Of(Key.UpArrow) },
            ["move_down"] = new[] { KeyInput.Of(Key.S), KeyInput.Of(Key.DownArrow) },
            ["move_left"] = new[] { KeyInput.Of(Key.A), KeyInput.Of(Key.LeftArrow) },
            ["move_right"] = new[] { KeyInput.Of(Key.D), KeyInput.Of(Key.RightArrow) },
            ["jump"] = new[] { KeyInput.Of(Key.Space) },
            ["shove"] = new[] { KeyInput.Click(MouseButton.Left), KeyInput.Of(Key.F) },
            ["brace"] = new[] { KeyInput.Of(Key.LeftShift), KeyInput.Click(MouseButton.Right) },
            ["grab"] = new[] { KeyInput.Of(Key.G) },
            ["pause"] = new[] { KeyInput.Of(Key.Escape) },
            ["spectate_previous"] = new[] { KeyInput.Of(Key.Q) },
            ["spectate_next"] = new[] { KeyInput.Of(Key.E) },
            ["spectate_free"] = new[] { KeyInput.Of(Key.C) },
            ["spectate_follow"] = new[] { KeyInput.Of(Key.V) },
            ["spectate_ghost"] = new[] { KeyInput.Of(Key.B) },
        };

        /// <summary>The names the keys go by that their place on the keyboard does not give, as the Godot game names them (Language.Key).</summary>
        private static readonly Dictionary<Key, string> KeyNames = new Dictionary<Key, string>
        {
            [Key.Escape] = "Esc",
            [Key.Space] = "Space",
            [Key.LeftShift] = "Shift",
            [Key.LeftCtrl] = "Ctrl",
            [Key.LeftAlt] = "Alt",
            [Key.LeftMeta] = "Meta",
            [Key.Enter] = "Enter",
            [Key.NumpadEnter] = "Kp Enter",
            [Key.Backspace] = "Backspace",
            [Key.Delete] = "Delete",
            [Key.Home] = "Home",
            [Key.End] = "End",
            [Key.PageUp] = "PageUp",
            [Key.PageDown] = "PageDown",
            [Key.Insert] = "Insert",
            [Key.CapsLock] = "CapsLock",
            [Key.Tab] = "Tab",
            [Key.UpArrow] = "Up",
            [Key.DownArrow] = "Down",
            [Key.LeftArrow] = "Left",
            [Key.RightArrow] = "Right",
            [Key.Comma] = ",",
            [Key.Period] = ".",
            [Key.Slash] = "/",
            [Key.Backslash] = "\\",
            [Key.Semicolon] = ";",
            [Key.Quote] = "'",
            [Key.Backquote] = "`",
            [Key.LeftBracket] = "[",
            [Key.RightBracket] = "]",
            [Key.Minus] = "-",
            [Key.Equals] = "=",
        };

        private static KeyBindings? _local;

        /// <summary>The player's key or mouse button for each action they rebound.</summary>
        private readonly Dictionary<string, KeyInput> _chosen = new Dictionary<string, KeyInput>();

        /// <summary>Each action's keys as they stand, worked out once a change.</summary>
        private readonly Dictionary<string, KeyInput[]> _keys = new Dictionary<string, KeyInput[]>();

        /// <summary>
        /// The bindings this run plays with: the saved ones, or none when none are saved; none in
        /// batch mode, so a run with no display reads the same on every machine.
        /// </summary>
        public static KeyBindings Local
        {
            get
            {
                _local ??= Application.isBatchMode ? new KeyBindings() : Read(Path());
                return _local;
            }
            set => _local = value;
        }

        /// <summary>The actions the player rebound, each to its key or mouse button.</summary>
        public IReadOnlyDictionary<string, KeyInput> Chosen => _chosen;

        /// <summary>Where the bindings are saved: the player's data folder.</summary>
        public static string Path() => System.IO.Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>The keys a replay hears before the switches of view: its own and Escape (LocalInputSource.ReplayKeys).</summary>
        public static IReadOnlyList<KeyInput> ReplayKeys()
        {
            List<KeyInput> keys = new List<KeyInput>();
            foreach ((Key key, LocalInputSource.ReplayKey _) in LocalInputSource.ReplayKeys)
            {
                keys.Add(KeyInput.Of(key));
            }

            return keys;
        }

        /// <summary>The game's keys and mouse buttons for an action, whatever is bound now; none for one that is no action of play.</summary>
        public static List<KeyInput> DefaultsOf(string action)
        {
            return Defaults.TryGetValue(action, out KeyInput[] keys) ? new List<KeyInput>(keys) : new List<KeyInput>();
        }

        /// <summary>
        /// The bindings saved at a path — anything in them that is not a key or mouse button for
        /// an action that may be rebound, that another entry already holds, or that puts a switch
        /// of view on a replay's key, left out — or none when there are none, the file is longer
        /// than MaxBytes or it is no JSON object.
        /// </summary>
        public static KeyBindings Read(string path)
        {
            try
            {
                FileInfo file = new FileInfo(path);
                if (!file.Exists || file.Length > MaxBytes)
                {
                    return new KeyBindings();
                }

                return Parse(File.ReadAllText(path));
            }
            catch (IOException)
            {
                return new KeyBindings();
            }
            catch (UnauthorizedAccessException)
            {
                return new KeyBindings();
            }
        }

        /// <summary>The bindings a file's text holds, as Read keeps them.</summary>
        public static KeyBindings Parse(string text)
        {
            KeyBindings bindings = new KeyBindings();
            if (text.Length > MaxBytes)
            {
                return bindings;
            }

            JsonValue saved;
            try
            {
                saved = Json.Parse(text);
            }
            catch (DataException)
            {
                return bindings;
            }

            if (saved.Kind != JsonValue.JsonKind.Object)
            {
                return bindings;
            }

            IReadOnlyList<KeyInput> replays = ReplayKeys();
            foreach (string action in Actions)
            {
                JsonValue? entry = saved.Field(action);
                KeyInput? input = entry == null ? null : FromJson(entry);
                if (input == null || bindings._chosen.ContainsValue(input.Value)
                    || (Array.IndexOf(InReplays, action) >= 0 && Holds(replays, input.Value)))
                {
                    continue;
                }

                bindings._chosen[action] = input.Value;
            }

            return bindings;
        }

        /// <summary>
        /// The keys and mouse buttons an action answers to: the player's one first, in place of
        /// the game's first of its kind (else its first), then the game's others that no other
        /// action was given.
        /// </summary>
        public IReadOnlyList<KeyInput> KeysOf(string action)
        {
            if (_keys.TryGetValue(action, out KeyInput[] known))
            {
                return known;
            }

            List<KeyInput> keys = new List<KeyInput>();
            List<KeyInput> others = DefaultsOf(action);
            if (_chosen.TryGetValue(action, out KeyInput mine))
            {
                keys.Add(mine);
                if (others.Count != 0)
                {
                    others.RemoveAt(FirstOfKind(others, mine));
                }
            }

            foreach (KeyInput key in others)
            {
                if (!GivenElsewhere(action, key) && !keys.Contains(key))
                {
                    keys.Add(key);
                }
            }

            KeyInput[] worked = keys.ToArray();
            _keys[action] = worked;
            return worked;
        }

        /// <summary>The key or mouse button shown for an action — the hints' — the first it answers to; none when it has none.</summary>
        public KeyInput? Shown(string action)
        {
            IReadOnlyList<KeyInput> keys = KeysOf(action);
            return keys.Count != 0 ? keys[0] : (KeyInput?)null;
        }

        /// <summary>
        /// Binds a key or mouse button to an action. An action shown with it takes the action's
        /// old key in exchange; one that only had it as an alternate lets it go. False when it
        /// cannot be a binding, the action may not be rebound, or it would leave a switch of view
        /// on a replay's key (ClashesInReplays).
        /// </summary>
        public bool Bind(string action, KeyInput input)
        {
            if (!Bindable(input) || Array.IndexOf(Actions, action) < 0 || ClashesInReplays(action, input))
            {
                return false;
            }

            Put(action, Normal(input));
            return true;
        }

        /// <summary>
        /// Whether binding a key or mouse button to an action — the swap it makes included —
        /// would leave an action InReplays on a key a replay hears first, a replay's own or
        /// Escape, where it could never switch the seat.
        /// </summary>
        public bool ClashesInReplays(string action, KeyInput input)
        {
            if (!Bindable(input) || Array.IndexOf(Actions, action) < 0)
            {
                return false;
            }

            KeyBindings trial = new KeyBindings();
            foreach (KeyValuePair<string, KeyInput> chosen in _chosen)
            {
                trial._chosen[chosen.Key] = chosen.Value;
            }

            trial.Put(action, Normal(input));
            IReadOnlyList<KeyInput> replays = ReplayKeys();
            foreach (string view in InReplays)
            {
                foreach (KeyInput key in trial.KeysOf(view))
                {
                    if (Holds(replays, key))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Back to the game's keys for every action.</summary>
        public void Reset()
        {
            _chosen.Clear();
            _keys.Clear();
        }

        /// <summary>The bindings as the file holds them: {"jump": {"key": "J"}, "shove": {"mouse": "Middle"}}.</summary>
        public string ToJson()
        {
            StringBuilder text = new StringBuilder("{");
            foreach (string action in Actions)
            {
                if (!_chosen.TryGetValue(action, out KeyInput input))
                {
                    continue;
                }

                if (text.Length > 1)
                {
                    text.Append(", ");
                }

                text.Append('"').Append(action).Append("\": {\"")
                    .Append(input.IsMouse ? "mouse" : "key").Append("\": \"")
                    .Append(input.IsMouse ? input.Button.ToString() : input.Key.ToString()).Append("\"}");
            }

            return text.Append('}').ToString();
        }

        public void Save(string path)
        {
            File.WriteAllText(path, ToJson());
        }

        /// <summary>The word for what an action answers to first, as the hints and the settings screen say it; a dash for nothing.</summary>
        public string Word(string action)
        {
            KeyInput? shown = Shown(action);
            return shown == null ? "—" : WordOf(shown.Value);
        }

        /// <summary>
        /// A key or mouse button as a word in the language in use (the Godot game's
        /// InputPrompts.word_for): the key's name, or what it types on this keyboard's layout —
        /// Z on AZERTY where QWERTY has W — except in batch mode, where there is no layout to ask.
        /// </summary>
        public static string WordOf(KeyInput input)
        {
            if (input.IsMouse)
            {
                return input.Button switch
                {
                    MouseButton.Left => Language.T("Left click"),
                    MouseButton.Right => Language.T("Right click"),
                    MouseButton.Middle => Language.T("Middle click"),
                    MouseButton.Back => Language.F("Mouse %d", 8),
                    _ => Language.F("Mouse %d", 9),
                };
            }

            if (KeyNames.TryGetValue(input.Key, out string named))
            {
                return Language.Key(named);
            }

            if (!Application.isBatchMode && Keyboard.current != null)
            {
                string shown = Keyboard.current[input.Key].displayName;
                if (!string.IsNullOrEmpty(shown))
                {
                    return shown.Length == 1 ? shown.ToUpperInvariant() : shown;
                }
            }

            string name = input.Key.ToString();
            if (name.StartsWith("Digit", StringComparison.Ordinal))
            {
                return name.Substring(5);
            }

            return name.StartsWith("Numpad", StringComparison.Ordinal) ? "Kp " + name.Substring(6) : name;
        }

        private static bool Bindable(KeyInput input) => input.IsMouse ? KeyInput.Bindable(input.Button) : KeyInput.Bindable(input.Key);

        private static KeyInput Normal(KeyInput input) => input.IsMouse ? input : KeyInput.Of(input.Key);

        /// <summary>A binding on an action, the action shown with it given the action's old key.</summary>
        private void Put(string action, KeyInput bound)
        {
            KeyInput? old = Shown(action);
            foreach (string other in Actions)
            {
                if (other != action && Shown(other) == bound)
                {
                    if (old != null)
                    {
                        _chosen[other] = old.Value;
                    }
                    else
                    {
                        _chosen.Remove(other);
                    }

                    break;
                }
            }

            _chosen[action] = bound;
            _keys.Clear();
        }

        private bool GivenElsewhere(string action, KeyInput key)
        {
            foreach (KeyValuePair<string, KeyInput> chosen in _chosen)
            {
                if (chosen.Key != action && chosen.Value == key)
                {
                    return true;
                }
            }

            return false;
        }

        private static int FirstOfKind(List<KeyInput> keys, KeyInput input)
        {
            for (int index = 0; index < keys.Count; index++)
            {
                if (keys[index].IsMouse == input.IsMouse)
                {
                    return index;
                }
            }

            return 0;
        }

        private static bool Holds(IReadOnlyList<KeyInput> keys, KeyInput key)
        {
            foreach (KeyInput held in keys)
            {
                if (held == key)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The binding an entry of the file holds — {"key": NAME} or {"mouse": NAME}, the name the Input System's own — or none.</summary>
        private static KeyInput? FromJson(JsonValue entry)
        {
            if (entry.Kind != JsonValue.JsonKind.Object || entry.Names.Count != 1)
            {
                return null;
            }

            string kind = entry.Names[0];
            JsonValue code = entry.Fields[kind];
            if (code.Kind != JsonValue.JsonKind.String)
            {
                return null;
            }

            if (kind == "key" && Array.IndexOf(Enum.GetNames(typeof(Key)), code.Text) >= 0)
            {
                Key key = (Key)Enum.Parse(typeof(Key), code.Text);
                return KeyInput.Bindable(key) ? KeyInput.Of(key) : (KeyInput?)null;
            }

            if (kind == "mouse" && Array.IndexOf(Enum.GetNames(typeof(MouseButton)), code.Text) >= 0)
            {
                return KeyInput.Click((MouseButton)Enum.Parse(typeof(MouseButton), code.Text));
            }

            return null;
        }
    }
}
