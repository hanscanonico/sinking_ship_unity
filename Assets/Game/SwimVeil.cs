using System;
using System.Collections.Generic;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the water does to a swimmer's eyes (the Godot game's SwimVeil): frost grown in
    /// from the screen's edges as its cold meter empties, thickest where two edges meet and
    /// broken into crystals at its front; and the dark closing in from the edges as its
    /// breath runs out. Each is a picture made here once for each of Levels steps of how far
    /// it has come, and laid over the whole screen under the HUD; the two never read as one —
    /// the cold is white, the breath dark with a bar of its own.
    /// </summary>
    public static class SwimVeil
    {
        /// <summary>How many steps each veil is drawn at, and the size its pictures are made at.</summary>
        public const int Levels = 24;
        public const int Wide = 320;
        public const int High = 180;

        /// <summary>How far in from an edge the frost reaches on an empty meter, its front's softness, and how far further it reaches into a corner, in screen heights.</summary>
        public const float Reach = 0.3f;
        public const float Feather = 0.06f;
        public const float Corner = 0.12f;
        public const float Opacity = 0.85f;

        /// <summary>The breath reads as air, pale until under BreathLow of a full one, then gasping.</summary>
        public const float BreathLow = 0.35f;
        public static readonly Color Air = new Color(0.78f, 0.93f, 1f);
        public static readonly Color Gasping = new Color(1f, 0.3f, 0.25f);

        private static readonly Color FrostColour = new Color(0.74f, 0.86f, 0.98f);
        private static readonly Color RimeColour = new Color(0.96f, 0.99f, 1f);
        private static readonly Dictionary<int, Texture2D> Frosts = new Dictionary<int, Texture2D>();
        private static readonly Dictionary<int, Texture2D> Darks = new Dictionary<int, Texture2D>();

        /// <summary>How far the frost has come over a seat's eyes, 0…1: the share of its cold meter gone while it swims; none on its feet or out.</summary>
        public static float ColdGone(bool swimming, bool isOut, double cold, double coldMeter)
        {
            return !swimming || isOut ? 0f : Mathf.Clamp01(1f - (float)(cold / coldMeter));
        }

        /// <summary>The share of a full breath a seat has left, 0…1; a full one for a seat that is out.</summary>
        public static float BreathLeft(bool isOut, double breath, double breathMeter)
        {
            return isOut ? 1f : Mathf.Clamp01((float)(breath / breathMeter));
        }

        /// <summary>The step of a veil that has come so far, 0 for none.</summary>
        public static int Step(float share) => Mathf.Clamp(Mathf.CeilToInt(share * Levels), 0, Levels);

        /// <summary>The frost's picture at a step.</summary>
        public static Texture2D Frost(int step)
        {
            if (!Frosts.TryGetValue(step, out Texture2D made))
            {
                made = Made(step, FrostAt);
                Frosts[step] = made;
            }

            return made;
        }

        /// <summary>The dark's picture at a step.</summary>
        public static Texture2D Dark(int step)
        {
            if (!Darks.TryGetValue(step, out Texture2D made))
            {
                made = Made(step, DarkAt);
                Darks[step] = made;
            }

            return made;
        }

        private static Texture2D Made(int step, Func<float, float, float, Color> at)
        {
            float share = step / (float)Levels;
            Texture2D picture = new Texture2D(Wide, High, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color[] pixels = new Color[Wide * High];
            for (int y = 0; y < High; y++)
            {
                for (int x = 0; x < Wide; x++)
                {
                    pixels[(y * Wide) + x] = at((x + 0.5f) / Wide, (y + 0.5f) / High, share);
                }
            }

            picture.SetPixels(pixels);
            picture.Apply();
            return picture;
        }

        /// <summary>The frost at a point of the screen, so far come: the nearest edge's, reaching further into a corner, crystals at its front.</summary>
        private static float Edge(float u, float v, out float cornered)
        {
            float aspect = Wide / (float)High;
            float across = Mathf.Min(u, 1f - u) * aspect;
            float down = Mathf.Min(v, 1f - v);
            cornered = Mathf.Max(0f, Corner - Mathf.Abs(across - down)) / Corner;
            return Mathf.Min(across, down);
        }

        private static Color FrostAt(float u, float v, float cold)
        {
            float edge = Edge(u, v, out float cornered);
            float reach = (Reach + (Corner * cornered * 0.5f)) * cold;
            float crystals = 0.75f + (0.25f * Mathf.PerlinNoise(u * 41f, v * 23f));
            float front = Mathf.Clamp01((reach - edge) / Feather) * crystals;
            float settled = Mathf.Clamp01((reach - edge - Feather) / (Reach * 0.4f));
            Color colour = Color.Lerp(FrostColour, RimeColour, settled);
            colour.a = front * Opacity * Mathf.Lerp(0.7f, 1f, settled);
            return colour;
        }

        private static Color DarkAt(float u, float v, float gone)
        {
            float edge = Edge(u, v, out _);
            float reach = 0.55f * gone;
            float shade = Mathf.Clamp01((reach - edge) / 0.25f);
            return new Color(0f, 0.02f, 0.05f, shade * Mathf.Lerp(0.6f, 0.97f, gone));
        }
    }
}
