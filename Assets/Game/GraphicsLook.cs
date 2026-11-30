using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The graphics settings put on the eyes' camera as they are made (the Godot game's
    /// ViewSettings.apply_graphics and apply_window's cap, and the Hud's frame-rate readout):
    /// the preset's parts of the look off or on in the camera's frame settings
    /// (GraphicsQuality), the 3D view drawn at its render scale by HDRP's dynamic resolution,
    /// the frame-rate cap, and how many frames a second the match draws, along the HUD's top,
    /// while the settings show it. A capture keeps its own: the look as tuned, at the full
    /// resolution, uncapped and with no readout, whatever the player saved. Presentation only.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class GraphicsLook : MonoBehaviour
    {
        /// <summary>How often the readout says the frame rate again, in seconds.</summary>
        public const float FpsEvery = 0.5f;

        private Camera? _camera;
        private HDAdditionalCameraData? _data;
        private MatchLoop? _loop;
        private Label? _fps;

        /// <summary>What was last put on the camera: the preset, the scale and the cap; none before the first.</summary>
        private (GraphicsQuality.Preset Preset, float Scale, int Cap)? _applied;

        /// <summary>The render scale HDRP's dynamic resolution asks for, in percent.</summary>
        private static float _percent = 100f;

        private float _fpsWait;
        private int _fpsFrames;

        /// <summary>The readout for so many frames a second (the Godot game's Hud.fps_text).</summary>
        public static string FpsText(float fps)
        {
            return Language.F("%d FPS", Mathf.RoundToInt(fps));
        }

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            _data = GetComponent<HDAdditionalCameraData>();
            _camera.allowDynamicResolution = true;
            DynamicResolutionHandler.SetDynamicResScaler(() => _percent, DynamicResScalePolicyType.ReturnsPercentage);
            _applied = null;
        }

        private void LateUpdate()
        {
            _loop ??= FindAnyObjectByType<MatchLoop>();
            bool capture = _loop != null && _loop.Arguments.Capture.Length != 0;
            GameSettings settings = GameSettings.Current;
            (GraphicsQuality.Preset, float, int) wanted = capture
                ? (GraphicsQuality.Preset.High, 1f, 0)
                : (settings.Preset(), settings.RenderScale(), settings.maxFps);
            if (_applied != wanted)
            {
                _applied = wanted;
                Apply(wanted.Item1, wanted.Item2, wanted.Item3, capture);
            }

            ShowFps(!capture && settings.showFps && _loop != null && !_loop.InMenu);
        }

        /// <summary>Puts a preset, a render scale and a cap on the camera; a capture's cap is its own (CaptureRun).</summary>
        private void Apply(GraphicsQuality.Preset preset, float scale, int cap, bool capture)
        {
            if (_data != null)
            {
                FrameSettingsOverrideMask mask = _data.renderingPathCustomFrameSettingsOverrideMask;
                foreach (FrameSettingsField field in GraphicsQuality.Governed())
                {
                    mask.mask[(uint)field] = true;
                    _data.renderingPathCustomFrameSettings.SetEnabled(field, !GraphicsQuality.TurnsOff(preset, field));
                }

                _data.renderingPathCustomFrameSettingsOverrideMask = mask;
            }

            _percent = GraphicsQuality.Scale(scale) * 100f;
            if (!capture)
            {
                Application.targetFrameRate = cap > 0 ? cap : -1;
            }
        }

        /// <summary>The frame-rate readout, shown or hidden, said again every FpsEvery seconds.</summary>
        private void ShowFps(bool shown)
        {
            if (_fps == null)
            {
                MatchHud? hud = FindAnyObjectByType<MatchHud>();
                _fps = hud != null ? hud.GetComponent<UIDocument>().rootVisualElement.Q<Label>("fps") : null;
                if (_fps == null)
                {
                    return;
                }
            }

            _fps.EnableInClassList("hidden", !shown);
            if (!shown)
            {
                _fpsWait = 0f;
                _fpsFrames = 0;
                return;
            }

            _fpsFrames++;
            _fpsWait += Time.unscaledDeltaTime;
            if (_fpsWait >= FpsEvery)
            {
                _fps.text = FpsText(_fpsFrames / _fpsWait);
                _fpsWait = 0f;
                _fpsFrames = 0;
            }
        }
    }
}
