using System;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// How much a frame of the look may cost (the Godot game's GraphicsQuality): one of three
    /// presets the settings' Graphics page offers, each a row of Rows. High is the look as it
    /// was tuned — HDRP's high-fidelity tier, every part of it on —, whatever it costs, and
    /// the default on the desktops this game targets; Medium and Low turn the costliest parts
    /// of it off on the eyes' camera (its frame settings: never the HDRP assets or global
    /// settings), and each brings the 3D view's render scale until the player picks one beside
    /// it (GameSettings.renderScale), drawn by HDRP's dynamic resolution: neither reaches the
    /// HUD or the menus, which the window draws at its own resolution. Presentation only: no
    /// rule reads any of it.
    /// </summary>
    public static class GraphicsQuality
    {
        public enum Preset
        {
            Low,
            Medium,
            High,
        }

        /// <summary>The render scales the settings offer, a share of the window's pixels across and down.</summary>
        public const float ScaleMin = 0.5f;
        public const float ScaleMax = 1f;

        /// <summary>The preset a player who has not chosen one gets: the look as tuned, on the desktops the game is built for.</summary>
        public const Preset Automatic = Preset.High;

        /// <summary>A preset's knobs: what the settings call it and say it changes, the parts of the look it turns off, and its render scale.</summary>
        public sealed class Row
        {
            public readonly string Name;
            public readonly string Summary;
            public readonly FrameSettingsField[] Off;
            public readonly float RenderScale;

            public Row(string name, string summary, FrameSettingsField[] off, float renderScale)
            {
                Name = name;
                Summary = summary;
                Off = off;
                RenderScale = renderScale;
            }
        }

        /// <summary>Every preset's knobs, in the order of Preset, read nowhere else.</summary>
        public static readonly Row[] Rows =
        {
            new Row(
                "Low",
                "Half the 3D resolution, and none of the light bounced between surfaces, the reflections worked out on the screen, the clouds and fog with depth, the shadows where things touch or the glow.",
                new[]
                {
                    FrameSettingsField.SSGI, FrameSettingsField.SSR, FrameSettingsField.TransparentSSR,
                    FrameSettingsField.VolumetricClouds, FrameSettingsField.Volumetrics,
                    FrameSettingsField.ReprojectionForVolumetrics, FrameSettingsField.ContactShadows,
                    FrameSettingsField.Bloom,
                },
                0.5f),
            new Row(
                "Medium",
                "Every part of the look but the light bounced between surfaces and the shadows where things touch, at the full resolution.",
                new[] { FrameSettingsField.SSGI, FrameSettingsField.ContactShadows },
                1f),
            new Row(
                "High",
                "The look as tuned, whatever it costs: light bounced between surfaces, reflections, clouds and fog with depth, shadows where things touch and glow.",
                Array.Empty<FrameSettingsField>(),
                1f),
        };

        /// <summary>Every part of the look any preset turns off: what a preset turns on again when it keeps it.</summary>
        public static FrameSettingsField[] Governed()
        {
            return Rows[(int)Preset.Low].Off;
        }

        /// <summary>A preset by its number, held to the ones there are.</summary>
        public static Preset Of(int chosen)
        {
            return (Preset)Math.Max((int)Preset.Low, Math.Min((int)Preset.High, chosen));
        }

        /// <summary>A preset's row.</summary>
        public static Row Of(Preset preset)
        {
            return Rows[(int)Of((int)preset)];
        }

        /// <summary>Whether a preset turns a part of the look off.</summary>
        public static bool TurnsOff(Preset preset, FrameSettingsField field)
        {
            return Array.IndexOf(Of(preset).Off, field) >= 0;
        }

        /// <summary>A render scale held to the ones offered, to the nearest 5 %.</summary>
        public static float Scale(float scale)
        {
            float held = Math.Max(ScaleMin, Math.Min(ScaleMax, scale));
            return (float)Math.Round(held * 20f) / 20f;
        }
    }
}
