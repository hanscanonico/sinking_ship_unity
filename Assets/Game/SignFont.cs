using System;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The letters her door signs are lettered in: each glyph of Playfair Display that a room's
    /// name may need, in English, French or Spanish, baked once into one picture (the Letters
    /// finish's map) by SceneAuthoring, with where each is in it and how it stands on its line.
    /// A sign's words are laid out from it as so many little quads, gathered with her fittings,
    /// so the Titanic's two thousand signs cost a few meshes and one material.
    /// </summary>
    public sealed class SignFont : ScriptableObject
    {
        /// <summary>The characters baked, a glyph each in the order of the arrays.</summary>
        [SerializeField]
        private string characters = string.Empty;

        /// <summary>Each glyph's place in the picture, in its UV.</summary>
        [SerializeField]
        private Rect[] uvs = Array.Empty<Rect>();

        /// <summary>Each glyph's box on its line, in ems: left, bottom over the baseline, width, height.</summary>
        [SerializeField]
        private Rect[] boxes = Array.Empty<Rect>();

        /// <summary>How far each glyph moves the pen along the line, in ems.</summary>
        [SerializeField]
        private float[] advances = Array.Empty<float>();

        /// <summary>How high a capital stands over the baseline, in ems.</summary>
        [SerializeField]
        private float capital = 0.7f;

        public float Capital => capital;

        public bool Empty => characters.Length == 0;

        public void Fill(string baked, Rect[] places, Rect[] glyphs, float[] moves, float capitalHeight)
        {
            characters = baked;
            uvs = places;
            boxes = glyphs;
            advances = moves;
            capital = capitalHeight;
        }

        /// <summary>A glyph's place in the picture, its box on the line and its advance, in ems; false for one not baked.</summary>
        public bool Glyph(char letter, out Rect uv, out Rect box, out float advance)
        {
            int index = characters.IndexOf(letter);
            if (index < 0)
            {
                uv = default;
                box = default;
                advance = 0f;
                return false;
            }

            uv = uvs[index];
            box = boxes[index];
            advance = advances[index];
            return true;
        }

        /// <summary>How long a line of words is, in ems: a character not baked counts as a space.</summary>
        public float Width(string words)
        {
            float width = 0f;
            foreach (char letter in words)
            {
                width += Glyph(letter, out _, out _, out float advance) ? advance : Space;
            }

            return width;
        }

        /// <summary>The advance of a character that is not baked, in ems.</summary>
        public const float Space = 0.25f;
    }
}
