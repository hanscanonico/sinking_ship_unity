using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The settings screen (the Godot game's SettingsMenu), from the menu or the pause, in
    /// three pages a row of tabs picks: Sound — master, music and effects; Controls — mouse
    /// sensitivity, invert Y, field of view; Graphics — the window mode and VSync. Each
    /// change applies as it is made (GameSettings.Current); Back saves them and hands the
    /// screen back to the one that opened it.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SettingsMenu : MonoBehaviour
    {
        private static readonly string[] Pages = { "sound", "controls", "graphics" };
        private static readonly string[] Windows = { "Windowed", "Borderless fullscreen", "Exclusive fullscreen" };

        private VisualElement? _root;
        private Action? _closed;

        /// <summary>Whether a settings screen is up: Escape is then its, not the pause's.</summary>
        public static bool Up { get; private set; }

        /// <summary>Whether the screen is up.</summary>
        public bool Shown
        {
            get => Up;
            private set => Up = value;
        }

        /// <summary>Shows the screen over whatever opened it, which is told when it closes.</summary>
        public void Open(Action closed)
        {
            _closed = closed;
            Fill(GameSettings.Current);
            Page(0);
            _root!.RemoveFromClassList("hidden");
            Shown = true;
            _root.Q<Button>("back").Focus();
        }

        private void OnEnable()
        {
            Up = false;
            _root = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("settings");
            for (int page = 0; page < Pages.Length; page++)
            {
                int picked = page;
                _root.Q<Button>(Pages[page] + "Tab").clicked += () => Page(picked);
            }

            Bind("master", value => GameSettings.Current.master = value, Percent);
            Bind("music", value => GameSettings.Current.music = value, Percent);
            Bind("effects", value => GameSettings.Current.effects = value, Percent);
            Bind("mouse", value => GameSettings.Current.mouseDegPerPixel = value, value => value.ToString("0.00", CultureInfo.InvariantCulture) + "°");
            Bind("fov", value => GameSettings.Current.fovDeg = Mathf.Round(value), value => Mathf.Round(value) + "°");
            Bind("viewKick", value => GameSettings.Current.viewKick = value, Percent);
            _root.Q<Toggle>("invertY").RegisterValueChangedCallback(change => Change(() => GameSettings.Current.invertY = change.newValue));
            _root.Q<Toggle>("vsync").RegisterValueChangedCallback(change => Change(() => GameSettings.Current.vsync = change.newValue));
            DropdownField window = _root.Q<DropdownField>("window");
            window.choices = new List<string>(Windows);
            window.RegisterValueChangedCallback(_ =>
            {
                GameSettings.Current.window = (GameSettings.Window)Math.Max(0, window.index);
                GameSettings.Current.Apply(true);
            });
            _root.Q<Button>("defaults").clicked += () =>
            {
                GameSettings defaults = new GameSettings();
                Fill(defaults);
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(defaults), GameSettings.Current);
                GameSettings.Current.Apply(false);
            };
            _root.Q<Button>("back").clicked += Close;
        }

        private void Update()
        {
            // Escape or Start backs out of the screen, as Back does — before the pause takes it.
            if (Shown && LocalInputSource.BackPressed())
            {
                Close();
            }
        }

        private void Close()
        {
            if (!Shown)
            {
                return;
            }

            try
            {
                GameSettings.Current.Save(GameSettings.Path());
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
            Set("mouse", settings.mouseDegPerPixel, value => value.ToString("0.00", CultureInfo.InvariantCulture) + "°");
            Set("fov", settings.fovDeg, value => Mathf.Round(value) + "°");
            Set("viewKick", settings.viewKick, Percent);
            _root!.Q<Toggle>("invertY").SetValueWithoutNotify(settings.invertY);
            _root.Q<Toggle>("vsync").SetValueWithoutNotify(settings.vsync);
            DropdownField window = _root.Q<DropdownField>("window");
            window.SetValueWithoutNotify(Windows[(int)settings.window]);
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
    }
}
