using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The countdown held while a match's sinking is still being made (the Godot game's
    /// BakeHold, R20): its first number where the match's countdown shows it, in the HUD's
    /// style, with a bar under it filling as the bake goes on and a line saying why — over the
    /// menu's backdrop, the ship at rest, the menu's plate stepped aside. It shows only once
    /// the bake has run past GraceSeconds, so a bake that finishes sooner never flickers it up,
    /// and the match's countdown takes over in the same place.
    /// </summary>
    public sealed class BakeHold
    {
        /// <summary>How long a bake runs before the hold shows.</summary>
        public const float GraceSeconds = 0.3f;

        /// <summary>The bar's size under the number, in pixels.</summary>
        public const float BarWidth = 240f;
        public const float BarHeight = 6f;

        private readonly VisualElement _hold = new VisualElement { name = "bakeHold", pickingMode = PickingMode.Ignore };
        private readonly Label _number = new Label { name = "bakeNumber", pickingMode = PickingMode.Ignore };
        private readonly VisualElement _fill = new VisualElement { name = "bakeFill", pickingMode = PickingMode.Ignore };
        private readonly Label _line = new Label { name = "bakeLine", pickingMode = PickingMode.Ignore };
        private float _filled;

        /// <summary>The hold, hidden, over everything else under a document's root.</summary>
        public BakeHold(VisualElement root)
        {
            Style(_hold.style);
            _hold.style.position = Position.Absolute;
            _hold.style.left = 0;
            _hold.style.right = 0;
            _hold.style.top = 0;
            _hold.style.bottom = 0;
            _hold.style.alignItems = Align.Center;
            _hold.style.justifyContent = Justify.Center;
            _number.style.fontSize = 96;
            _number.style.unityFontStyleAndWeight = FontStyle.Bold;
            Style(_number.style);
            VisualElement track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.width = BarWidth;
            track.style.height = BarHeight;
            track.style.marginTop = 8;
            track.style.backgroundColor = new Color(0.06f, 0.09f, 0.13f, 0.6f);
            _fill.style.height = BarHeight;
            _fill.style.width = 0;
            _fill.style.backgroundColor = new Color(0.72f, 0.57f, 0.23f);
            track.Add(_fill);
            _line.style.fontSize = 22;
            _line.style.marginTop = 12;
            Style(_line.style);
            _hold.Add(_number);
            _hold.Add(track);
            _hold.Add(_line);
            _hold.style.display = DisplayStyle.None;
            root.Add(_hold);
        }

        /// <summary>Whether the hold is up.</summary>
        public bool Shown => _hold.style.display == DisplayStyle.Flex;

        /// <summary>
        /// A frame of the hold: the countdown's first number, held at so many seconds, the bake
        /// so long under way and so far on, 0…1 — the bar never going back; up only past the
        /// grace, and down once no bake runs (waited below zero). Its line says why, in English
        /// as Language.T asks for it: her sinking's working out unless told otherwise.
        /// </summary>
        public void Show(double countdownSeconds, float waited, double progress, string? line = null)
        {
            bool shown = Due(waited);
            _hold.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown)
            {
                _filled = 0f;
                return;
            }

            _number.text = Number(countdownSeconds);
            _line.text = Language.T(line ?? MainMenu.Working);
            _filled = Math.Max(_filled, Filled(progress));
            _fill.style.width = _filled;
        }

        /// <summary>Whether a bake so long under way shows the hold: past the grace, and none at all below zero.</summary>
        public static bool Due(float waited)
        {
            return waited >= GraceSeconds;
        }

        /// <summary>The countdown's first number, as the HUD shows it at its start.</summary>
        public static string Number(double countdownSeconds)
        {
            return Math.Max(0, (int)Math.Ceiling(countdownSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The bar's fill for a bake so far on, in pixels.</summary>
        public static float Filled(double progress)
        {
            return BarWidth * (float)Math.Max(0.0, Math.Min(1.0, progress));
        }

        private static void Style(IStyle style)
        {
            style.color = Color.white;
            style.unityTextAlign = TextAnchor.MiddleCenter;
            style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 3f, color = new Color(0f, 0f, 0f, 0.85f) };
        }
    }
}
