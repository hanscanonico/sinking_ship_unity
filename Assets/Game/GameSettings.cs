using System;
using System.IO;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The player's settings (the Godot game's AudioSettings and ViewSettings): the master,
    /// music and effects volumes; the look's mouse sensitivity, invert Y and field of view;
    /// the window mode and VSync; the language the game speaks (Language), the system's until
    /// the player picks one. Each is kept to its range however it is set or read, saved
    /// as JSON under the player's data folder (Path) and read once a run (Current). None of
    /// it is the sim's: nothing here reaches a frame but the look's turn per pixel, which
    /// LocalInputSource quantizes like any other.
    /// </summary>
    [Serializable]
    public sealed class GameSettings
    {
        public const string FileName = "settings.json";
        public const float FovMin = 75f;
        public const float FovMax = 110f;
        public const float MouseMin = 0.01f;
        public const float MouseMax = 1f;

        public enum Window
        {
            Windowed,
            Borderless,
            Exclusive,
        }

        private static GameSettings? _current;

        public float master = 0.8f;
        public float music = 0.6f;
        public float effects = 1f;

        /// <summary>Degrees the look turns per pixel of mouse motion.</summary>
        public float mouseDegPerPixel = 0.12f;
        public bool invertY;

        /// <summary>Horizontal field of view, in degrees.</summary>
        public float fovDeg = 90f;

        /// <summary>How hard a hit and the sinking kick and shake the view (ViewKick), 0…1: 0 for none, against motion sickness.</summary>
        public float viewKick = 1f;
        public Window window = Window.Borderless;
        public bool vsync = true;

        /// <summary>The language the player picked (Language), by its code, or empty until they pick one: the system's then.</summary>
        public string language = "";

        /// <summary>The settings this run plays with: the saved ones, or the defaults when none are saved or they cannot be read.</summary>
        public static GameSettings Current
        {
            get
            {
                _current ??= Read(Path());
                return _current;
            }
        }

        /// <summary>Where the settings are saved: the player's data folder.</summary>
        public static string Path() => System.IO.Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>The settings saved at a path; the defaults when there are none, or they cannot be read.</summary>
        public static GameSettings Read(string path)
        {
            GameSettings settings = new GameSettings();
            try
            {
                if (File.Exists(path))
                {
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(path), settings);
                }
            }
            catch (ArgumentException)
            {
                settings = new GameSettings();
            }

            settings.Clamp();
            return settings;
        }

        /// <summary>Saves the settings at a path, each kept to its range first.</summary>
        public void Save(string path)
        {
            Clamp();
            File.WriteAllText(path, JsonUtility.ToJson(this, true));
        }

        /// <summary>Keeps every setting to its range.</summary>
        public void Clamp()
        {
            master = Mathf.Clamp01(master);
            music = Mathf.Clamp01(music);
            effects = Mathf.Clamp01(effects);
            mouseDegPerPixel = Mathf.Clamp(mouseDegPerPixel, MouseMin, MouseMax);
            fovDeg = Mathf.Clamp(fovDeg, FovMin, FovMax);
            viewKick = Mathf.Clamp01(viewKick);
            if (!Enum.IsDefined(typeof(Window), window))
            {
                window = Window.Borderless;
            }

            if (language == null || !Language.Offered(language))
            {
                language = "";
            }
        }

        /// <summary>
        /// The system's language as a code Language.Pick reads — "fr", "es", "en" — and English
        /// in batch mode, so a run with no display reads the same on every machine (the Godot
        /// game's Language.of_system).
        /// </summary>
        public static string SystemCode()
        {
            if (Application.isBatchMode)
            {
                return Language.Source;
            }

            return Application.systemLanguage switch
            {
                SystemLanguage.French => "fr",
                SystemLanguage.Spanish => "es",
                _ => Language.Source,
            };
        }

        /// <summary>The look's turn per pixel of the mouse, in radians, and which way up moves it.</summary>
        public double MouseRadians() => mouseDegPerPixel * Math.PI / 180.0;

        /// <summary>The master volume, and VSync, as the engine takes them; the window only when asked, since a command line may have set it.</summary>
        public void Apply(bool window)
        {
            AudioListener.volume = master;
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            if (window)
            {
                Screen.fullScreenMode = this.window switch
                {
                    Window.Windowed => FullScreenMode.Windowed,
                    Window.Exclusive => FullScreenMode.ExclusiveFullScreen,
                    _ => FullScreenMode.FullScreenWindow,
                };
            }
        }
    }
}
