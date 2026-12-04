using System;
using System.IO;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The player's settings (the Godot game's AudioSettings and ViewSettings): the master,
    /// music and effects volumes; the look's mouse sensitivity, invert Y and field of view;
    /// the window mode, VSync, a frame-rate cap and whether the frame rate shows; the graphics
    /// preset (GraphicsQuality) and the 3D view's render scale, each the game's own until the
    /// player picks one; the language the game speaks (Language), the system's until
    /// the player picks one; the time of day matches are seen in (TimeOfDay). Each is kept to its range however it is set or read, saved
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

        /// <summary>A graphics choice the player has not made: the game's own stands in.</summary>
        public const int Automatic = -1;

        /// <summary>The frame-rate caps on offer, 0 for none (the Godot game's).</summary>
        public static readonly int[] MaxFpsChoices = { 0, 60, 120, 144, 240 };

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

        /// <summary>The most frames a second the game draws, one of MaxFpsChoices, 0 for no cap.</summary>
        public int maxFps;

        /// <summary>Whether the match shows how many frames a second it draws, along the HUD's top.</summary>
        public bool showFps = true;

        /// <summary>The graphics preset (GraphicsQuality.Preset), or Automatic until the player picks one: then the game's own (Preset()).</summary>
        public int quality = Automatic;

        /// <summary>The share of the window's pixels, across and down, the 3D view is drawn at, or Automatic until the player picks one: then the preset's (RenderScale()).</summary>
        public float renderScale = Automatic;

        /// <summary>The language the player picked (Language), by its code, or empty until they pick one: the system's then.</summary>
        public string language = "";

        /// <summary>The time of day matches are seen in (Dusk.Codes): the afternoon until the player picks the dusk.</summary>
        public string timeOfDay = "afternoon";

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
            maxFps = Array.IndexOf(MaxFpsChoices, maxFps) >= 0 ? maxFps : 0;
            quality = quality < 0 ? Automatic : (int)GraphicsQuality.Of(quality);
            renderScale = renderScale <= 0f || float.IsNaN(renderScale) ? Automatic : GraphicsQuality.Scale(renderScale);
            if (!Enum.IsDefined(typeof(Window), window))
            {
                window = Window.Borderless;
            }

            timeOfDay = Dusk.Code(Dusk.Parse(timeOfDay) ?? TimeOfDay.Afternoon);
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

        /// <summary>The preset the game draws with: the player's, else the game's own until they pick one.</summary>
        public GraphicsQuality.Preset Preset()
        {
            return quality == Automatic ? GraphicsQuality.Automatic : GraphicsQuality.Of(quality);
        }

        /// <summary>The render scale the game draws its 3D at: the player's, else the preset's until they pick one.</summary>
        public float RenderScale()
        {
            return renderScale <= 0f ? GraphicsQuality.Of(Preset()).RenderScale : GraphicsQuality.Scale(renderScale);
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
                ApplyWindow(this.window);
            }
        }

        /// <summary>
        /// Puts the window in a mode. A full screen takes the display's own resolution, since
        /// a mode alone keeps the size the window had (a capture's 1280×720 stretched over the
        /// screen); a window left from a full screen is three quarters of the display.
        /// </summary>
        public static void ApplyWindow(Window mode)
        {
            int width = Display.main.systemWidth;
            int height = Display.main.systemHeight;
            switch (mode)
            {
                case Window.Windowed:
                    if (Screen.fullScreenMode != FullScreenMode.Windowed)
                    {
                        Screen.SetResolution(width * 3 / 4, height * 3 / 4, FullScreenMode.Windowed);
                    }

                    break;
                case Window.Exclusive:
                    Screen.SetResolution(width, height, FullScreenMode.ExclusiveFullScreen, Screen.currentResolution.refreshRateRatio);
                    break;
                default:
                    Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
                    break;
            }
        }

        /// <summary>The mode the window is in now, which a command line or Alt+Enter may have set apart from the saved one.</summary>
        public static Window Showing()
        {
            return Screen.fullScreenMode switch
            {
                FullScreenMode.Windowed or FullScreenMode.MaximizedWindow => Window.Windowed,
                FullScreenMode.ExclusiveFullScreen => Window.Exclusive,
                _ => Window.Borderless,
            };
        }

        /// <summary>Whether a command line set the window (`make play`, a capture, a bench): then it, not the saved mode, holds at start.</summary>
        public static bool WindowFromCommandLine(string[] arguments)
        {
            foreach (string argument in arguments)
            {
                if (argument.StartsWith("-screen-", StringComparison.Ordinal) || argument == "-popupwindow" || argument == "-window-mode")
                {
                    return true;
                }
            }

            return false;
        }
    }
}
