using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The settings screen (the Godot game's SettingsMenu), from the menu or the pause, in
    /// four pages a row of tabs picks: Sound — master, music and effects; Controls — mouse
    /// sensitivity, invert Y, field of view; Keys — the key or mouse button of each action of
    /// play and of spectating (KeyBindings), picked by clicking its row and pressing it, Escape
    /// leaving it as it was; Graphics — the window mode, VSync, a frame-rate cap, whether the
    /// frame rate shows, the preset (GraphicsQuality) with what it changes, the 3D view's
    /// render scale, which a preset brings until the player moves it, and the time of day
    /// matches are seen in (SkyClock); and under every page the
    /// language the game speaks (Language), each under its own name. Each change applies as it
    /// is made (GameSettings.Current, KeyBindings.Local); Back saves them and hands the screen
    /// back to the one that opened it. --settings=keys opens it on a page over the menu
    /// (MatchArguments).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SettingsMenu : MonoBehaviour
    {
        private static readonly string[] Pages = { "sound", "controls", "keys", "graphics" };
        public static readonly string[] Windows = { "Windowed", "Borderless fullscreen", "Exclusive fullscreen" };

        private VisualElement? _root;
        private Action? _closed;
        private UiWords? _words;

        /// <summary>Each action's row: its name and the button showing its key (KeyBindings.Actions).</summary>
        private readonly Dictionary<string, (Label Title, Button Key)> _keyRows = new Dictionary<string, (Label, Button)>();

        /// <summary>The action whose row waits for the next key or mouse button, or none; and whether the last one pressed was refused for being a replay's.</summary>
        private string _rebinding = "";
        private bool _refused;

        /// <summary>The frames the waiting began and last ended on: the press that began or ended it binds nothing, and starts no new wait.</summary>
        private int _listenedFrame = -1;
        private int _stoppedFrame = -10;

        /// <summary>Whether the command line's page (--settings) was looked for yet.</summary>
        private bool _argued;

        /// <summary>Whether a settings screen is up: Escape is then its, not the pause's.</summary>
        public static bool Up { get; private set; }

        /// <summary>Whether the screen is up.</summary>
        public bool Shown
        {
            get => Up;
            private set => Up = value;
        }

        /// <summary>Shows the screen over whatever opened it, which is told when it closes.</summary>
        public void Open(Action closed, int page = 0)
        {
            _closed = closed;
            Fill(GameSettings.Current);
            Page(Math.Max(0, Math.Min(Pages.Length - 1, page)));
            _root!.RemoveFromClassList("hidden");
            Shown = true;
            _root.Q<Button>("back").Focus();
        }

        private void OnEnable()
        {
            Up = false;
            _root = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("settings");
            _words = new UiWords(_root);
            Language.Changed += Reword;
            for (int page = 0; page < Pages.Length; page++)
            {
                int picked = page;
                _root.Q<Button>(Pages[page] + "Tab").clicked += () => Page(picked);
            }

            Bind("master", value => GameSettings.Current.master = value, Percent);
            Bind("music", value => GameSettings.Current.music = value, Percent);
            Bind("effects", value => GameSettings.Current.effects = value, Percent);
            Bind("mouse", value => GameSettings.Current.mouseDegPerPixel = value, Sensitivity);
            Bind("fov", value => GameSettings.Current.fovDeg = Mathf.Round(value), value => Mathf.Round(value) + "°");
            Bind("viewKick", value => GameSettings.Current.viewKick = value, Percent);
            _root.Q<Toggle>("invertY").RegisterValueChangedCallback(change => Change(() => GameSettings.Current.invertY = change.newValue));
            _root.Q<Toggle>("vsync").RegisterValueChangedCallback(change => Change(() => GameSettings.Current.vsync = change.newValue));
            DropdownField window = _root.Q<DropdownField>("window");
            window.choices = Said(Windows);
            window.RegisterValueChangedCallback(_ =>
            {
                GameSettings.Current.window = (GameSettings.Window)Math.Max(0, window.index);
                GameSettings.Current.Apply(true);
            });
            DropdownField maxFps = _root.Q<DropdownField>("maxFps");
            maxFps.choices = FpsChoices();
            maxFps.RegisterValueChangedCallback(_ => Change(() => GameSettings.Current.maxFps = GameSettings.MaxFpsChoices[Math.Max(0, maxFps.index)]));
            _root.Q<Toggle>("showFps").RegisterValueChangedCallback(change => Change(() => GameSettings.Current.showFps = change.newValue));
            DropdownField quality = _root.Q<DropdownField>("quality");
            quality.choices = Presets();
            quality.RegisterValueChangedCallback(_ =>
            {
                // The player's choice from then on; a scale left to the preset follows it.
                Change(() => GameSettings.Current.quality = Math.Max(0, quality.index));
                Fill(GameSettings.Current);
            });
            DropdownField time = _root.Q<DropdownField>("timeOfDay");
            time.choices = Said(Dusk.Names);
            time.RegisterValueChangedCallback(_ => SkyClock.Picked((TimeOfDay)Math.Max(0, time.index)));
            _root.Q<Slider>("renderScale").RegisterValueChangedCallback(change =>
            {
                Change(() => GameSettings.Current.renderScale = GraphicsQuality.Scale(change.newValue));
                _root.Q<Label>("renderScaleValue").text = Percent(GraphicsQuality.Scale(change.newValue));
            });
            DropdownField language = _root.Q<DropdownField>("language");
            List<string> names = new List<string>();
            foreach (KeyValuePair<string, string> named in Language.Names)
            {
                names.Add(named.Value);
            }

            language.choices = names;
            language.RegisterValueChangedCallback(_ =>
            {
                // The player's choice from then on, over the system's (the Godot game's _on_language).
                List<string> codes = Language.Codes();
                string code = codes[Math.Max(0, Math.Min(codes.Count - 1, language.index))];
                GameSettings.Current.language = code;
                Language.Use(code, MatchLoop.DataRoot());
            });
            _root.Q<Button>("defaults").text = Language.T("Reset to defaults", "settings");
            _root.Q<Button>("defaults").clicked += () =>
            {
                // The language stays as it was chosen: a reset of the look and the sound does not unsay the menu.
                GameSettings defaults = new GameSettings { language = GameSettings.Current.language };
                Fill(defaults);
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(defaults), GameSettings.Current);
                GameSettings.Current.Apply(true);
            };
            _root.Q<Button>("back").clicked += Close;
            MakeKeyRows();
        }

        private void OnDisable()
        {
            Language.Changed -= Reword;
        }

        /// <summary>The screen said again in the language now in use, every setting as it stands.</summary>
        private void Reword()
        {
            if (_root == null)
            {
                return;
            }

            _words?.Reword();
            _root.Q<Button>("defaults").text = Language.T("Reset to defaults", "settings");
            _root.Q<DropdownField>("window").choices = Said(Windows);
            _root.Q<DropdownField>("maxFps").choices = FpsChoices();
            _root.Q<DropdownField>("quality").choices = Presets();
            _root.Q<DropdownField>("timeOfDay").choices = Said(Dusk.Names);
            Fill(GameSettings.Current);
            foreach (KeyValuePair<string, (Label Title, Button Key)> row in _keyRows)
            {
                row.Value.Title.text = Language.T(KeyBindings.Titles[row.Key]);
            }

            ShowKeys();
        }

        private void Update()
        {
            OpenAsArgued();
            if (Shown && _rebinding.Length != 0)
            {
                Listening();
            }
            else if (Shown && LocalInputSource.BackPressed())
            {
                // Escape or Start backs out of the screen, as Back does — before the pause takes it.
                Close();
            }
        }

        /// <summary>The page the command line names (--settings=keys), opened once over the menu.</summary>
        private void OpenAsArgued()
        {
            if (_argued)
            {
                return;
            }

            _argued = true;
            MatchLoop? loop = FindAnyObjectByType<MatchLoop>();
            int page = loop != null && loop.InMenu ? Array.IndexOf(Pages, loop.Arguments.Settings) : -1;
            if (page >= 0)
            {
                Open(() => { }, page);
            }
        }

        /// <summary>The Keys page's rows, an action to each in KeyBindings.Actions' order, and its reset.</summary>
        private void MakeKeyRows()
        {
            VisualElement rows = _root!.Q<VisualElement>("keyRows");
            rows.Clear();
            _keyRows.Clear();
            foreach (string action in KeyBindings.Actions)
            {
                VisualElement cell = new VisualElement();
                cell.AddToClassList("key-cell");
                Label title = new Label(Language.T(KeyBindings.Titles[action]));
                title.AddToClassList("choice-name");
                Button key = new Button { name = "key_" + action };
                key.AddToClassList("button");
                key.AddToClassList("key-button");
                string listened = action;
                key.clicked += () => Listen(listened);
                cell.Add(title);
                cell.Add(key);
                rows.Add(cell);
                _keyRows[action] = (title, key);
            }

            _root.Q<Button>("resetKeys").clicked += ResetKeys;

            // While a row waits, a click anywhere is the mouse button to bind, and nothing else hears it.
            _root.RegisterCallback<PointerDownEvent>(
                pressed =>
                {
                    if (_rebinding.Length == 0 || Time.frameCount <= _listenedFrame)
                    {
                        return;
                    }

                    pressed.StopImmediatePropagation();
                    UnityEngine.InputSystem.LowLevel.MouseButton? button = pressed.button switch
                    {
                        0 => UnityEngine.InputSystem.LowLevel.MouseButton.Left,
                        1 => UnityEngine.InputSystem.LowLevel.MouseButton.Right,
                        2 => UnityEngine.InputSystem.LowLevel.MouseButton.Middle,
                        3 => UnityEngine.InputSystem.LowLevel.MouseButton.Back,
                        4 => UnityEngine.InputSystem.LowLevel.MouseButton.Forward,
                        _ => null,
                    };
                    if (button != null)
                    {
                        Press(KeyInput.Click(button.Value));
                    }
                },
                TrickleDown.TrickleDown);
            ShowKeys();
        }

        /// <summary>
        /// While a row waits, the next key binds its action — Escape, or a pad's East, leaving it as
        /// it was — and nothing else hears it.
        /// </summary>
        private void Listening()
        {
            if (Time.frameCount <= _listenedFrame)
            {
                return;
            }

            if (LocalInputSource.BackPressed())
            {
                StopListening();
                return;
            }

            KeyInput? key = LocalInputSource.KeyWentDown();
            if (key != null)
            {
                Press(key.Value);
            }
        }

        /// <summary>
        /// A key or mouse button pressed for the waiting row: bound, or refused — the row still
        /// waiting, and saying why when it was a replay's key.
        /// </summary>
        public void Press(KeyInput input)
        {
            if (_rebinding.Length == 0)
            {
                return;
            }

            if (KeyBindings.Local.Bind(_rebinding, input))
            {
                StopListening();
            }
            else
            {
                _refused = KeyBindings.Local.ClashesInReplays(_rebinding, input);
                ShowKeys();
            }
        }

        /// <summary>An action's row waits for the key or mouse button to bind to it; nothing has the focus meanwhile, so no key presses a button.</summary>
        public void Listen(string action)
        {
            if (Time.frameCount <= _stoppedFrame + 1 || !_keyRows.ContainsKey(action))
            {
                return;
            }

            _rebinding = action;
            _refused = false;
            _listenedFrame = Time.frameCount;
            _root!.focusController?.focusedElement?.Blur();
            ShowKeys();
        }

        /// <summary>The waiting row given up: Escape's, as the Godot game's.</summary>
        public void StopListening()
        {
            string action = _rebinding;
            _rebinding = "";
            _refused = false;
            _stoppedFrame = Time.frameCount;
            ShowKeys();
            if (_keyRows.TryGetValue(action, out (Label Title, Button Key) row))
            {
                row.Key.Focus();
            }
        }

        /// <summary>The Keys page's reset: every action back to the game's keys.</summary>
        public void ResetKeys()
        {
            _rebinding = "";
            _refused = false;
            KeyBindings.Local.Reset();
            ShowKeys();
        }

        /// <summary>Each row's key, named as the hints name it, or the call to press one — or why the last one pressed was refused.</summary>
        private void ShowKeys()
        {
            foreach (KeyValuePair<string, (Label Title, Button Key)> row in _keyRows)
            {
                bool waiting = row.Key == _rebinding;
                row.Value.Key.text = waiting
                    ? (_refused ? Language.T("Replay's key") : Language.T("Press a key…"))
                    : KeyBindings.Local.Word(row.Key);
                row.Value.Key.EnableInClassList("key-waiting", waiting);
            }
        }

        /// <summary>What an action's row shows now.</summary>
        public string KeyShown(string action) => _keyRows.TryGetValue(action, out (Label Title, Button Key) row) ? row.Key.text : string.Empty;

        private void Close()
        {
            if (!Shown)
            {
                return;
            }

            _rebinding = "";
            _refused = false;
            try
            {
                GameSettings.Current.Save(GameSettings.Path());
                KeyBindings.Local.Save(KeyBindings.Path());
            }
            catch (System.IO.IOException failed)
            {
                Debug.LogWarning("settings: not saved: " + failed.Message);
            }

            _root!.AddToClassList("hidden");
            Shown = false;
            Action? closed = _closed;
            _closed = null;
            closed?.Invoke();
        }

        /// <summary>Shows one page, its tab lit.</summary>
        private void Page(int shown)
        {
            _rebinding = "";
            _refused = false;
            ShowKeys();
            for (int page = 0; page < Pages.Length; page++)
            {
                _root!.Q<VisualElement>(Pages[page] + "Page").EnableInClassList("hidden", page != shown);
                _root.Q<Button>(Pages[page] + "Tab").EnableInClassList("tab-on", page == shown);
            }
        }

        /// <summary>The controls as settings have them, without each one's change applying.</summary>
        private void Fill(GameSettings settings)
        {
            Set("master", settings.master, Percent);
            Set("music", settings.music, Percent);
            Set("effects", settings.effects, Percent);
            Set("mouse", settings.mouseDegPerPixel, Sensitivity);
            Set("fov", settings.fovDeg, value => Mathf.Round(value) + "°");
            Set("viewKick", settings.viewKick, Percent);
            _root!.Q<Toggle>("invertY").SetValueWithoutNotify(settings.invertY);
            _root.Q<Toggle>("vsync").SetValueWithoutNotify(settings.vsync);
            DropdownField window = _root.Q<DropdownField>("window");
            window.SetValueWithoutNotify(window.choices[(int)(settings == GameSettings.Current ? GameSettings.Showing() : settings.window)]);
            DropdownField maxFps = _root.Q<DropdownField>("maxFps");
            maxFps.SetValueWithoutNotify(maxFps.choices[Math.Max(0, Array.IndexOf(GameSettings.MaxFpsChoices, settings.maxFps))]);
            _root.Q<Toggle>("showFps").SetValueWithoutNotify(settings.showFps);
            DropdownField quality = _root.Q<DropdownField>("quality");
            quality.SetValueWithoutNotify(quality.choices[(int)settings.Preset()]);
            _root.Q<Label>("qualityHint").text = Language.T(GraphicsQuality.Of(settings.Preset()).Summary);
            Set("renderScale", settings.RenderScale(), Percent);
            DropdownField time = _root.Q<DropdownField>("timeOfDay");
            time.SetValueWithoutNotify(time.choices[(int)(Dusk.Parse(settings.timeOfDay) ?? TimeOfDay.Afternoon)]);
            _root.Q<DropdownField>("language").SetValueWithoutNotify(Language.Names[Math.Max(0, Language.Codes().IndexOf(Language.Current))].Value);
        }

        private void Bind(string named, Action<float> apply, Func<float, string> said)
        {
            Slider slider = _root!.Q<Slider>(named);
            slider.RegisterValueChangedCallback(change =>
            {
                Change(() => apply(change.newValue));
                _root.Q<Label>(named + "Value").text = said(change.newValue);
            });
        }

        private void Set(string named, float value, Func<float, string> said)
        {
            _root!.Q<Slider>(named).SetValueWithoutNotify(value);
            _root.Q<Label>(named + "Value").text = said(value);
        }

        private static void Change(Action change)
        {
            change();
            GameSettings.Current.Clamp();
            GameSettings.Current.Apply(false);
        }

        private static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

        private static string Sensitivity(float value) => Language.Decimal(value, 2) + "°";

        /// <summary>The frame-rate caps as the settings offer them, none first.</summary>
        private static List<string> FpsChoices() =>
            new List<string>(Array.ConvertAll(GameSettings.MaxFpsChoices, fps => fps == 0 ? Language.T("Unlimited") : fps.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        /// <summary>The presets by name, in their order.</summary>
        private static List<string> Presets() => new List<string>(Array.ConvertAll(GraphicsQuality.Rows, row => Language.T(row.Name)));

        private static List<string> Said(string[] english) => new List<string>(Array.ConvertAll(english, text => Language.T(text)));
    }
}
