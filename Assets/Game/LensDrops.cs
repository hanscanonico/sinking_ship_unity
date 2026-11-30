using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// The water running off the lens once the eye comes up out of it (the Godot game's
    /// LensDrops): for a moment after it surfaces, a dozen drops and their short streaks slide
    /// down the view, each bending what is behind it (Resources/LensDrops.shader, a full-screen
    /// custom pass), and dry off over DrySeconds. Nothing is drawn under the water — the view
    /// there is the sea's or her cell's alone — nor once the lens is dry. Presentation only: it
    /// is told which eye is shown and whether that eye is under, frame by frame, and nothing
    /// else. Only that same eye coming up wets the lens: a cut to another seat or camera finds
    /// it dry.
    /// </summary>
    public sealed class LensDrops : MonoBehaviour
    {
        /// <summary>How many seconds after surfacing the last of the water is gone off the lens.</summary>
        public const float DrySeconds = 2.5f;

        private static readonly int WetId = Shader.PropertyToID("_Wet");
        private static readonly int SinceId = Shader.PropertyToID("_Since");

        private CustomPassVolume? _volume;
        private Material? _overlay;

        /// <summary>Seconds since the eye last came up out of the water; DrySeconds or more, dry.</summary>
        private float _since = DrySeconds;
        private bool _under;

        /// <summary>Which eye the lens is on (a seat, or a camera's own number): a change of it is a cut.</summary>
        private int _eye = int.MinValue;

        /// <summary>Whether a capture holds the lens at a time after surfacing, never drying.</summary>
        private bool _held;

        /// <summary>How wet the lens is, 1 to 0, so many seconds after the eye came up: all of it at once, eased away to none at DrySeconds.</summary>
        public static float Wetness(float secondsSinceSurfacing)
        {
            float t = Mathf.Clamp01(secondsSinceSurfacing / DrySeconds);
            return 1f - (t * t * (3f - (2f * t)));
        }

        /// <summary>Whether any water is drawn on the lens.</summary>
        public bool Wet => _volume != null && _volume.enabled;

        /// <summary>How wet the lens is now, 1 to 0.</summary>
        public float Shown => _under ? 0f : Wetness(_since);

        /// <summary>The lens's drops as a pass before the post effects, on the shader Resources carries into the build; null where the shader is not there.</summary>
        public static LensDrops? Make(Transform parent)
        {
            Shader? shader = Resources.Load<Shader>("LensDrops");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("lens drops: no shader");
                return null;
            }

            GameObject made = new GameObject("Lens drops");
            made.transform.SetParent(parent, false);
            LensDrops drops = made.AddComponent<LensDrops>();
            drops._overlay = new Material(shader) { name = "Lens drops" };
            CustomPassVolume volume = made.AddComponent<CustomPassVolume>();
            volume.isGlobal = true;
            volume.injectionPoint = CustomPassInjectionPoint.BeforePostProcess;
            volume.customPasses.Add(new FullScreenCustomPass
            {
                name = "Lens drops",
                fullscreenPassMaterial = drops._overlay,
                materialPassName = "Custom Pass 0",
                fetchColorBuffer = true,
                targetColorBuffer = CustomPass.TargetBuffer.Camera,
                targetDepthBuffer = CustomPass.TargetBuffer.None,
            });
            drops._volume = volume;
            drops.Draw();
            return drops;
        }

        /// <summary>
        /// The view from an eye (a seat, or a camera's own number), under the water or not, this
        /// frame: that eye coming up out of it wets the lens afresh; going under dries it at once;
        /// a cut to another eye finds the lens dry, whichever side it is.
        /// </summary>
        public void ShowEye(int eye, bool under)
        {
            if (eye != _eye)
            {
                _eye = eye;
                _under = under;
                if (!_held)
                {
                    _since = DrySeconds;
                }

                Draw();
                return;
            }

            if (under == _under)
            {
                return;
            }

            _under = under;
            if (!under && !_held)
            {
                _since = 0f;
            }

            Draw();
        }

        /// <summary>Holds the lens as it is so many seconds after surfacing, never drying: a capture's, there being no surfacing in a still shot.</summary>
        public void HoldWet(float seconds)
        {
            _held = true;
            _since = seconds;
            Draw();
        }

        /// <summary>Lets the lens dry again: a capture's next shot.</summary>
        public void Release()
        {
            _held = false;
            _since = DrySeconds;
            Draw();
        }

        /// <summary>Dries the lens on so many seconds.</summary>
        public void Dry(float seconds)
        {
            if (_held || _under || _since >= DrySeconds)
            {
                return;
            }

            _since += seconds;
            Draw();
        }

        private void Update()
        {
            Dry(Time.unscaledDeltaTime);
        }

        private void Draw()
        {
            float wet = Shown;
            if (_volume != null)
            {
                _volume.enabled = wet > 0f;
            }

            if (_overlay != null)
            {
                _overlay.SetFloat(WetId, wet);
                _overlay.SetFloat(SinceId, _since);
            }
        }

        private void OnDestroy()
        {
            if (_overlay != null)
            {
                Destroy(_overlay);
            }
        }
    }
}
