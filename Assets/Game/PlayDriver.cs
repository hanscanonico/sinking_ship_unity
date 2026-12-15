using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// Plays the game for someone who is not at the keys (`make drive`, --play=DIR; the Godot
    /// game's PlayDriver): an agent sat in the local seat, taking turns with the game. It reads
    /// batches of commands from DIR/in/NNNN.txt, one after another from 0001, runs each batch —
    /// keys and the mouse pressed on a keyboard and a mouse of its own, frames let run, frames
    /// saved — and answers each in DIR/out/NNNN.txt with what a player would know then: the
    /// text on the screen and its buttons, the local seat as the latest snapshot has it, what
    /// happened since, the frames saved (DIR/shots). Between batches nothing moves: the match is
    /// held (MatchLoop.Hold) until the next batch comes, so however long the player thinks, the
    /// match has not gone on without them; and while a batch runs, a frame is one tick, so
    /// `wait 30` is a second of the match.
    ///
    /// The window takes neither the keys nor the mouse of whoever is at the machine — those
    /// devices are switched off — and runs unfocused. A session nobody feeds for IdleSeconds
    /// quits, so a player gone leaves no window behind.
    ///
    /// Commands, one a line, `#` to the line's end a comment:
    ///   wait N                  let N frames run
    ///   shot [NAME]             save the next frame drawn as DIR/shots/NNNN_NAME.png
    ///   hold ACTION             press what the key bindings bind ACTION to, and keep it down
    ///   release ACTION | all    let it go; all, everything held
    ///   tap ACTION [FRAMES]     press it, FRAMES frames (2), let it go
    ///   key NAME [down|up]      a key by its name (Escape, Tab, Enter, A); tapped when neither
    ///   turn DEG [UP]           the mouse moved as far as turns the look DEG to the right and UP up
    ///   mouse DX DY             the mouse moved by that many pixels
    ///   click ["TEXT"]          a left click on the view; with TEXT, on the button showing it
    ///   pick LIST "CHOICE"      the list LIST (its label, else its name: seats) set to its choice CHOICE; a ship or a bot tier is a tile, clicked
    ///   until text "TEXT" [N]   frames run until TEXT shows on the screen, N at most (600)
    ///   until gone "TEXT" [N]   … until it no longer shows
    ///   until live|over|out [N] … until the match is live, has ended, the local seat is out
    ///   quit                    the game quits
    /// A command that cannot be run ends its batch there, and the answer says why.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class PlayDriver : MonoBehaviour
    {
        /// <summary>Seconds the game waits for a batch before it quits, and the frames an until runs at most.</summary>
        public const float IdleSeconds = 600f;
        public const int UntilMost = 600;

        /// <summary>The lines an answer keeps of the screen's text and of what happened.</summary>
        public const int TextLines = 60;
        public const int HappenedLines = 40;

        /// <summary>The driver playing this session; null when it is played at the keys.</summary>
        public static PlayDriver? Active { get; private set; }

        private string _dir = "";
        private int _batch = 1;
        private Queue<string> _commands = new Queue<string>();
        private bool _running;

        /// <summary>Whether the batch asked the game to quit: it quits once the batch is answered.</summary>
        private bool _quitting;
        private readonly StringBuilder _said = new StringBuilder();
        private readonly List<string> _shots = new List<string>();
        private readonly List<string> _happened = new List<string>();
        private string _error = "";

        private int _waiting;
        private string _until = "";
        private string _untilText = "";
        private int _untilLeft;
        private float _idle;
        private int _frames;

        private Keyboard _keys = null!;
        private Mouse _mouse = null!;
        private readonly HashSet<Key> _down = new HashSet<Key>();
        private readonly HashSet<UnityEngine.InputSystem.LowLevel.MouseButton> _pressed = new HashSet<UnityEngine.InputSystem.LowLevel.MouseButton>();
        private UnityEngine.Vector2 _moved;
        private bool _dirty;

        private MatchLoop? _loop;

        /// <summary>Starts the driver for a folder of batches, once a session; kept across the scene's reloads.</summary>
        public static void Begin(string dir)
        {
            if (Active != null || dir.Length == 0)
            {
                return;
            }

            GameObject made = new GameObject("Play driver");
            DontDestroyOnLoad(made);
            PlayDriver driver = made.AddComponent<PlayDriver>();
            driver._dir = Path.GetFullPath(dir);
            Directory.CreateDirectory(Path.Combine(driver._dir, "in"));
            Directory.CreateDirectory(Path.Combine(driver._dir, "out"));
            Directory.CreateDirectory(Path.Combine(driver._dir, "shots"));
            Active = driver;

            // A frame a tick, however long it takes to draw; and the window plays unfocused.
            Time.captureFramerate = Ticks.Rate;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice device in InputSystem.devices.ToArray())
            {
                if (device is Keyboard || device is Mouse || device is Gamepad)
                {
                    InputSystem.DisableDevice(device);
                }
            }

            driver._keys = InputSystem.AddDevice<Keyboard>("PlayDriverKeyboard");
            driver._mouse = InputSystem.AddDevice<Mouse>("PlayDriverMouse");
            driver._keys.MakeCurrent();
            driver._mouse.MakeCurrent();
            Debug.Log("play: driven from " + driver._dir);
        }

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
            }
        }

        private void Update()
        {
            _frames++;
            Attach();
            if (_loop != null)
            {
                // A live match is stepped a tick a frame by the driver itself (Tick); a replay
                // runs on its own clock, a tick a frame at 1×, only while a batch wants frames.
                _loop.Hold = !(_loop.Replay != null && _running && (_waiting > 0 || _until.Length > 0));
            }

            // What was pressed or moved last frame is sent before this one's commands.
            Send();
            if (_running)
            {
                Run();
                return;
            }

            string next = Path.Combine(_dir, "in", _batch.ToString("D4", CultureInfo.InvariantCulture) + ".txt");
            if (!File.Exists(next))
            {
                _idle += Time.unscaledDeltaTime;
                if (_idle > IdleSeconds)
                {
                    Debug.Log("play: no batch for " + IdleSeconds + " s; quitting");
                    Application.Quit(0);
                }

                return;
            }

            _idle = 0f;
            string text;
            try
            {
                text = File.ReadAllText(next);
            }
            catch (IOException)
            {
                // Still being written: next frame.
                return;
            }

            _commands.Clear();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw;
                int comment = line.IndexOf('#');
                if (comment >= 0)
                {
                    line = line.Substring(0, comment);
                }

                line = line.Trim();
                if (line.Length > 0)
                {
                    _commands.Enqueue(line);
                }
            }

            _running = true;
            _shots.Clear();
            _error = "";
            Run();
        }

        /// <summary>The match loop of the scene now showing, its events heard.</summary>
        private void Attach()
        {
            if (_loop != null)
            {
                return;
            }

            _loop = FindFirstObjectByType<MatchLoop>();
            if (_loop != null)
            {
                _loop.Counted += Heard;
            }
        }

        private void Heard(Dictionary<string, object> previous, Dictionary<string, object> current, List<SimEvent> events)
        {
            foreach (SimEvent told in events)
            {
                _happened.Add(Told(told));
            }

            while (_happened.Count > HappenedLines * 4)
            {
                _happened.RemoveAt(0);
            }
        }

        private static string Told(SimEvent told)
        {
            StringBuilder line = new StringBuilder(MatchTranscript.Clock(told.Tick) + " " + told.Kind);
            if (told.Seat >= 0)
            {
                line.Append(" seat " + told.Seat.ToString(CultureInfo.InvariantCulture));
            }

            if (told.Cell.Length > 0)
            {
                line.Append(" " + told.Cell);
            }

            return line.ToString();
        }

        /// <summary>Runs the batch on: a frame of a wait or an until, or its next commands, up to the next that wants frames; answered once it is done.</summary>
        private void Run()
        {
            // A batch waits, its frames uncounted, while her drawing is made (MatchLoop.Loading):
            // nothing of her stands to be seen or played on, and the match itself waits.
            if (_loop != null && _loop.Loading)
            {
                return;
            }

            if (_waiting > 0)
            {
                _waiting--;
                Tick();
                return;
            }

            if (_until.Length > 0)
            {
                if (Met())
                {
                    _until = "";
                }
                else if (_untilLeft-- > 0)
                {
                    Tick();
                    return;
                }
                else
                {
                    _error = "until " + _until + (_untilText.Length > 0 ? " \"" + _untilText + "\"" : "") + ": not so after its frames";
                    _until = "";
                    _commands.Clear();
                }
            }

            while (_commands.Count > 0 && _error.Length == 0)
            {
                string command = _commands.Dequeue();
                _said.Append("> " + command + "\n");
                if (!Command(command))
                {
                    _commands.Clear();
                    break;
                }

                if (_waiting > 0 || _until.Length > 0)
                {
                    return;
                }
            }

            Answer();
            _running = false;
            _batch++;
            if (_quitting)
            {
                Application.Quit(0);
            }
        }

        /// <summary>One frame of a wait: a tick of the match, while it is live and not paused.</summary>
        private void Tick()
        {
            if (_loop != null && _loop.Sim != null && !_loop.InMenu && !_loop.Paused && _loop.Replay == null && !_loop.Over)
            {
                _loop.Advance(1);
            }
        }

        private bool Command(string command)
        {
            List<string> words = Words(command);
            string verb = words[0];
            int Count(int at, int otherwise) => words.Count > at && int.TryParse(words[at], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : otherwise;
            switch (verb)
            {
                case "wait":
                    _waiting = Math.Max(1, Count(1, 1));
                    return true;
                case "shot":
                    string name = words.Count > 1 ? words[1] : "shot";
                    string file = Path.Combine(_dir, "shots", _batch.ToString("D4", CultureInfo.InvariantCulture) + "_" + name + ".png");
                    ScreenCapture.CaptureScreenshot(file);
                    _shots.Add(file);
                    _waiting = 2;
                    return true;
                case "hold":
                case "release":
                case "tap":
                    return Action(verb, words, Count(2, 2));
                case "key":
                    return KeyCommand(words);
                case "turn":
                    double right = Number(words, 1);
                    double up = Number(words, 2);
                    double radians = GameSettings.Current.MouseRadians();
                    _moved += new UnityEngine.Vector2((float)(right * Math.PI / 180.0 / radians), (float)(up * Math.PI / 180.0 / radians));
                    _dirty = true;
                    _waiting = 1;
                    return true;
                case "mouse":
                    _moved += new UnityEngine.Vector2((float)Number(words, 1), (float)Number(words, 2));
                    _dirty = true;
                    _waiting = 1;
                    return true;
                case "click":
                    if (words.Count > 1)
                    {
                        return Click(words[1]);
                    }

                    _pressed.Add(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
                    _dirty = true;
                    _commands = Clicked(_commands);
                    _waiting = 2;
                    return true;
                case "release-mouse":
                    _pressed.Clear();
                    _dirty = true;
                    return true;
                case "until":
                    if (words.Count < 2)
                    {
                        _error = "until what?";
                        return false;
                    }

                    _until = words[1];
                    _untilText = (_until == "text" || _until == "gone") && words.Count > 2 ? words[2] : "";
                    _untilLeft = Count(_untilText.Length > 0 ? 3 : 2, UntilMost);
                    if (Met())
                    {
                        _until = "";
                    }

                    return true;
                case "pick":
                    if (words.Count < 3)
                    {
                        _error = "pick what? pick LIST \"CHOICE\"";
                        return false;
                    }

                    return Pick(words[1], words[2]);
                case "quit":
                    // Answered as every batch is, then the game quits: nothing after it runs.
                    _quitting = true;
                    _commands.Clear();
                    return true;
                default:
                    _error = "no such command: " + verb;
                    return false;
            }
        }

        private static double Number(List<string> words, int at)
        {
            return words.Count > at && double.TryParse(words[at], NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : 0.0;
        }

        /// <summary>A command's words: a "quoted phrase" is one.</summary>
        public static List<string> Words(string line)
        {
            List<string> words = new List<string>();
            int at = 0;
            while (at < line.Length)
            {
                if (char.IsWhiteSpace(line[at]))
                {
                    at++;
                    continue;
                }

                if (line[at] == '"')
                {
                    int end = line.IndexOf('"', at + 1);
                    end = end < 0 ? line.Length : end;
                    words.Add(line.Substring(at + 1, end - at - 1));
                    at = end + 1;
                    continue;
                }

                int stop = at;
                while (stop < line.Length && !char.IsWhiteSpace(line[stop]))
                {
                    stop++;
                }

                words.Add(line.Substring(at, stop - at));
                at = stop;
            }

            return words;
        }

        /// <summary>hold, release or tap an action of the key bindings, by the first key or button bound to it.</summary>
        private bool Action(string verb, List<string> words, int frames)
        {
            if (words.Count < 2)
            {
                _error = verb + " what?";
                return false;
            }

            if (verb == "release" && words[1] == "all")
            {
                _down.Clear();
                _pressed.Clear();
                _dirty = true;
                return true;
            }

            IReadOnlyList<KeyInput> bound = KeyBindings.Local.KeysOf(words[1]);
            if (bound.Count == 0)
            {
                _error = "no key is bound to " + words[1] + " (actions: " + string.Join(", ", KeyBindings.Actions) + ")";
                return false;
            }

            KeyInput input = bound[0];
            bool press = verb != "release";
            if (input.IsMouse)
            {
                Toggle(_pressed, input.Button, press);
            }
            else
            {
                Toggle(_down, input.Key, press);
            }

            _dirty = true;
            if (verb == "tap")
            {
                _waiting = Math.Max(1, frames);
                _commands = Prepend(_commands, "release " + words[1]);
            }

            return true;
        }

        private bool KeyCommand(List<string> words)
        {
            if (words.Count < 2 || !Enum.TryParse(words[1] == "Enter" ? "Enter" : words[1], true, out Key key) || key == Key.None)
            {
                _error = "no such key: " + (words.Count > 1 ? words[1] : "");
                return false;
            }

            string how = words.Count > 2 ? words[2] : "";
            Toggle(_down, key, how != "up");
            _dirty = true;
            if (how.Length == 0)
            {
                _waiting = 2;
                _commands = Prepend(_commands, "key " + key + " up");
            }

            return true;
        }

        private static void Toggle<T>(HashSet<T> set, T item, bool on)
        {
            if (on)
            {
                set.Add(item);
            }
            else
            {
                set.Remove(item);
            }
        }

        /// <summary>
        /// The commands left once a bare click has pressed the button: its release first, the
        /// next frame, before anything else — a button left down through a batch's waits is
        /// a shove held, and charges.
        /// </summary>
        public static Queue<string> Clicked(Queue<string> rest)
        {
            return Prepend(rest, "release-mouse");
        }

        private static Queue<string> Prepend(Queue<string> queue, string first)
        {
            Queue<string> made = new Queue<string>();
            made.Enqueue(first);
            foreach (string each in queue)
            {
                made.Enqueue(each);
            }

            return made;
        }

        /// <summary>The keys held and the mouse as the commands left them, sent to the driver's own devices.</summary>
        private void Send()
        {
            if (!_dirty)
            {
                return;
            }

            Key[] keys = new Key[_down.Count];
            _down.CopyTo(keys);
            InputSystem.QueueStateEvent(_keys, new KeyboardState(keys));
            MouseState mouse = new MouseState { delta = _moved, position = new UnityEngine.Vector2(Screen.width * 0.5f, Screen.height * 0.5f) };
            foreach (UnityEngine.InputSystem.LowLevel.MouseButton button in _pressed)
            {
                mouse = mouse.WithButton(button, true);
            }

            InputSystem.QueueStateEvent(_mouse, mouse);
            _moved = UnityEngine.Vector2.zero;
            _dirty = _pressed.Count > 0 || mouse.delta != UnityEngine.Vector2.zero;
        }

        /// <summary>A click on the button of the screen's documents that shows a text: as a submit, the way a pad's press takes it.</summary>
        private bool Click(string text)
        {
            foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (document.rootVisualElement == null)
                {
                    continue;
                }

                Button? found = null;
                document.rootVisualElement.Query<Button>().ForEach(button =>
                {
                    if (found == null && Shown(button) && button.enabledInHierarchy
                        && string.Equals(button.text.Trim(), text, StringComparison.OrdinalIgnoreCase))
                    {
                        found = button;
                    }
                });
                if (found != null)
                {
                    using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
                    {
                        submit.target = found;
                        found.SendEvent(submit);
                    }

                    _waiting = 2;
                    return true;
                }
            }

            _error = "no button showing \"" + text + "\"";
            return false;
        }

        /// <summary>
        /// The shown list of the screen's documents labelled a text set to its choice of another,
        /// as a player picking it from the list opened would: what a click cannot open, since a
        /// list's choices open in a panel of their own.
        /// </summary>
        private bool Pick(string label, string choice)
        {
            foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (document.rootVisualElement == null)
                {
                    continue;
                }

                DropdownField? found = null;
                document.rootVisualElement.Query<DropdownField>().ForEach(list =>
                {
                    if (found == null && Shown(list) && list.enabledInHierarchy
                        && string.Equals(Named(list), label, StringComparison.OrdinalIgnoreCase))
                    {
                        found = list;
                    }
                });
                if (found == null)
                {
                    continue;
                }

                string? picked = found.choices.Find(one => string.Equals(one.Trim(), choice, StringComparison.OrdinalIgnoreCase));
                if (picked == null)
                {
                    _error = "\"" + label + "\" has no choice \"" + choice + "\": " + string.Join(", ", found.choices);
                    return false;
                }

                found.value = picked;
                _waiting = 2;
                return true;
            }

            _error = "no list \"" + label + "\" shown";
            return false;
        }

        /// <summary>What a list is picked by: its label, else its name in the document (the menu's "seats").</summary>
        private static string Named(DropdownField list)
        {
            string label = (list.label ?? string.Empty).Trim();
            return label.Length != 0 ? label : (list.name ?? string.Empty).Trim();
        }

        /// <summary>Whether an element is drawn: laid out, and neither it nor any it lies in hidden.</summary>
        private static bool Shown(VisualElement element)
        {
            if (element.layout.width <= 0f || element.layout.height <= 0f)
            {
                return false;
            }

            for (VisualElement? at = element; at != null; at = at.parent)
            {
                if (at.resolvedStyle.display == DisplayStyle.None || at.resolvedStyle.visibility == Visibility.Hidden || at.resolvedStyle.opacity <= 0.01f)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Every text on the screen, top to bottom, and the buttons among them; each list as its label, its choice and the others.</summary>
        private static void OnScreen(List<string> texts, List<string> buttons, List<string>? lists = null)
        {
            foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (document.rootVisualElement == null)
                {
                    continue;
                }

                document.rootVisualElement.Query<DropdownField>().ForEach(list =>
                {
                    string named = Named(list);
                    if (lists != null && named.Length != 0 && Shown(list))
                    {
                        lists.Add(named + " = " + list.value + " (" + string.Join(", ", list.choices) + ")");
                    }
                });

                document.rootVisualElement.Query<Toggle>().ForEach(toggle =>
                {
                    string named = (toggle.text ?? string.Empty).Trim();
                    if (named.Length == 0)
                    {
                        named = (toggle.label ?? string.Empty).Trim();
                    }

                    if (named.Length != 0 && Shown(toggle))
                    {
                        buttons.Add("[" + (toggle.value ? "x" : " ") + "] " + named);
                    }
                });
                document.rootVisualElement.Query<TextElement>().ForEach(element =>
                {
                    string text = element.text.Trim();
                    if (text.Length == 0 || !Shown(element))
                    {
                        return;
                    }

                    if (element is Button button)
                    {
                        buttons.Add(text + (button.enabledInHierarchy ? "" : " (off)"));
                    }
                    else
                    {
                        texts.Add(text.Replace("\n", " · "));
                    }
                });
            }
        }

        private bool Met()
        {
            List<string> texts = new List<string>();
            List<string> buttons = new List<string>();
            switch (_until)
            {
                case "text":
                case "gone":
                    OnScreen(texts, buttons);
                    texts.AddRange(buttons);
                    bool shows = texts.Exists(text => text.IndexOf(_untilText, StringComparison.OrdinalIgnoreCase) >= 0);
                    return _until == "text" ? shows : !shows;
                case "live":
                    return _loop != null && _loop.Sim != null && !_loop.InMenu && _loop.Replay == null;
                case "over":
                    return _loop != null && _loop.Sim != null && !_loop.InMenu && _loop.Over;
                case "out":
                    return Seat() is Dictionary<string, object> seat && (bool)seat["out"];
                default:
                    _error = "until what? text, gone, live, over or out";
                    return true;
            }
        }

        private Dictionary<string, object>? Seat()
        {
            if (_loop == null || _loop.Sim == null || _loop.InMenu || _loop.LocalSeat < 0)
            {
                return null;
            }

            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)_loop.Current["seats"];
            return _loop.LocalSeat < seats.Count ? seats[_loop.LocalSeat] : null;
        }

        /// <summary>The batch's answer: what a player would know now.</summary>
        private void Answer()
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            StringBuilder answer = new StringBuilder();
            string phase = _loop == null || _loop.Sim == null || _loop.Loading ? "loading"
                : _loop.InMenu ? "menu"
                : _loop.Replay != null ? "replay"
                : _loop.Over ? "over"
                : _loop.Paused ? "paused" : "live";
            int tick = _loop != null && _loop.Sim != null && !_loop.InMenu ? (int)_loop.Current["tick"] : 0;
            answer.Append("batch " + _batch.ToString("D4", plain) + " · frame " + _frames.ToString(plain) + " · " + phase
                + (phase == "menu" || phase == "loading" ? "" : " · tick " + tick.ToString(plain) + " (" + MatchTranscript.Clock(tick) + ")")
                + " · pointer " + (UnityEngine.Cursor.lockState == CursorLockMode.Locked ? "taken" : "free") + "\n");
            if (Seat() is Dictionary<string, object> seat)
            {
                Vec3 at = (Vec3)seat["pos"];
                answer.Append("seat " + _loop!.LocalSeat.ToString(plain) + " · at " + at.X.ToString("F2", plain) + " " + at.Y.ToString("F2", plain) + " " + at.Z.ToString("F2", plain)
                    + " on piece " + seat["piece"] + " surface " + seat["surface"]
                    + " · facing " + ((double)seat["facing"]).ToString("F2", plain)
                    + " · stamina " + ((double)seat["stamina"]).ToString("F2", plain)
                    + " · cold " + Convert.ToDouble(seat["cold"], plain).ToString("F2", plain)
                    + ((bool)seat["out"] ? " · OUT, place " + seat["place"] : "") + "\n");
            }

            answer.Append("happened:\n");
            int from = Math.Max(0, _happened.Count - HappenedLines);
            for (int line = from; line < _happened.Count; line++)
            {
                answer.Append("  " + _happened[line] + "\n");
            }

            _happened.Clear();
            List<string> texts = new List<string>();
            List<string> buttons = new List<string>();
            List<string> lists = new List<string>();
            OnScreen(texts, buttons, lists);
            answer.Append("screen:\n");
            for (int line = 0; line < texts.Count && line < TextLines; line++)
            {
                answer.Append("  " + texts[line] + "\n");
            }

            if (lists.Count > 0)
            {
                answer.Append("lists: " + string.Join(" | ", lists) + "\n");
            }

            answer.Append("buttons: " + string.Join(" | ", buttons) + "\n");
            foreach (string shot in _shots)
            {
                answer.Append("shot: " + shot + "\n");
            }

            if (_error.Length > 0)
            {
                answer.Append("error: " + _error + "\n");
            }

            answer.Append("ran:\n" + _said);
            _said.Clear();
            string path = Path.Combine(_dir, "out", _batch.ToString("D4", plain) + ".txt");
            File.WriteAllText(path + ".part", answer.ToString(), new UTF8Encoding(false));
            File.Move(path + ".part", path);
        }
    }
}
