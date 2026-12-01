using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game.Editor
{
    /// <summary>
    /// The letters of her door signs, baked (make scene): every character a room's name may
    /// need in English, French or Spanish rasterised from Playfair Display (OFL, Assets/UI/
    /// Fonts) by the editor's own font renderer, packed apart into one picture — white, its
    /// coverage in its alpha, so its mipmaps do not bleed one letter into the next —, written
    /// as Assets/Art/Signs/letters.png, with the SignFont that says where each glyph is and the
    /// Letters material that inks them: enamel paint cut out by the glyphs' alpha.
    /// </summary>
    public static class SignAuthoring
    {
        public const string Folder = "Assets/Art/Signs";
        public const string PicturePath = Folder + "/letters.png";
        public const string FontPath = Folder + "/SignFont.asset";
        public const string TypefacePath = "Assets/UI/Fonts/playfair_display.ttf";

        /// <summary>The size the glyphs are rasterised at, in pixels to an em, and the clear margin round each.</summary>
        private const int Size = 64;
        private const int Pad = 6;
        private const int Width = 1024;

        /// <summary>The ink: a near black, a little blue, as enamel signs were lettered.</summary>
        private static readonly Color Ink = new Color(0.035f, 0.04f, 0.06f, 1f);

        /// <summary>Every character a sign may be lettered in.</summary>
        public static string Characters()
        {
            System.Text.StringBuilder all = new System.Text.StringBuilder();
            for (char letter = ' '; letter <= '~'; letter++)
            {
                all.Append(letter);
            }

            for (char letter = (char)0xC0; letter <= (char)0xFF; letter++)
            {
                if (letter != (char)0xD7 && letter != (char)0xF7)
                {
                    all.Append(letter);
                }
            }

            all.Append("œŒ¿¡«»’‘“”–—·°");
            return all.ToString();
        }

        /// <summary>The letters baked again, their picture and their font written; the material that inks them.</summary>
        public static Material Letters(SignFont? into, out SignFont font)
        {
            Directory.CreateDirectory(Folder);
            Font typeface = AssetDatabase.LoadAssetAtPath<Font>(TypefacePath);
            if (typeface == null)
            {
                throw new FileNotFoundException("no typeface at " + TypefacePath);
            }

            string characters = Characters();
            typeface.RequestCharactersInTexture(characters, Size, FontStyle.Normal);
            Texture2D source = Readable(typeface.material.mainTexture);
            bool inAlpha = false;
            foreach (Color32 texel in source.GetPixels32())
            {
                inAlpha = inAlpha || texel.a < 255;
            }

            List<CharacterInfo> infos = new List<CharacterInfo>();
            string baked = string.Empty;
            int row = 0;
            foreach (char letter in characters)
            {
                if (typeface.GetCharacterInfo(letter, out CharacterInfo info, Size, FontStyle.Normal))
                {
                    infos.Add(info);
                    baked += letter;
                    row = Mathf.Max(row, info.glyphHeight + (2 * Pad));
                }
            }

            // Packed in rows, left to right.
            List<RectInt> slots = new List<RectInt>();
            int x = 0;
            int y = 0;
            foreach (CharacterInfo info in infos)
            {
                int wide = info.glyphWidth + (2 * Pad);
                if (x + wide > Width)
                {
                    x = 0;
                    y += row;
                }

                slots.Add(new RectInt(x, y, wide, row));
                x += wide;
            }

            int height = Mathf.NextPowerOfTwo(y + row);
            Color32[] texels = new Color32[Width * height];
            for (int index = 0; index < texels.Length; index++)
            {
                texels[index] = new Color32(255, 255, 255, 0);
            }

            Rect[] uvs = new Rect[infos.Count];
            Rect[] boxes = new Rect[infos.Count];
            float[] advances = new float[infos.Count];
            for (int index = 0; index < infos.Count; index++)
            {
                CharacterInfo info = infos[index];
                RectInt slot = slots[index];
                int gw = info.glyphWidth;
                int gh = info.glyphHeight;
                for (int py = 0; py < gh; py++)
                {
                    for (int px = 0; px < gw; px++)
                    {
                        // The glyph's own texel at (px, py) from its bottom left, through its four corners' places in the font's picture.
                        float u = (px + 0.5f) / gw;
                        float v = (py + 0.5f) / gh;
                        Vector2 bottom = Vector2.Lerp(info.uvBottomLeft, info.uvBottomRight, u);
                        Vector2 top = Vector2.Lerp(info.uvTopLeft, info.uvTopRight, u);
                        Vector2 at = Vector2.Lerp(bottom, top, v);
                        Color texel = source.GetPixelBilinear(at.x, at.y);
                        float cover = inAlpha ? texel.a : texel.r;
                        texels[((slot.y + Pad + py) * Width) + slot.x + Pad + px] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(cover) * 255f));
                    }
                }

                uvs[index] = new Rect(
                    (float)(slot.x + Pad) / Width, (float)(slot.y + Pad) / height, (float)gw / Width, (float)gh / height);
                boxes[index] = new Rect((float)info.minX / Size, (float)info.minY / Size, (float)gw / Size, (float)gh / Size);
                advances[index] = (float)info.advance / Size;
            }

            Texture2D picture = new Texture2D(Width, height, TextureFormat.RGBA32, false);
            picture.SetPixels32(texels);
            picture.Apply();
            File.WriteAllBytes(PicturePath, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(source);
            AssetDatabase.ImportAsset(PicturePath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(PicturePath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            font = into != null ? into : AssetDatabase.LoadAssetAtPath<SignFont>(FontPath);
            if (font == null)
            {
                font = ScriptableObject.CreateInstance<SignFont>();
                AssetDatabase.CreateAsset(font, FontPath);
            }

            float capital = typeface.GetCharacterInfo('H', out CharacterInfo h, Size, FontStyle.Normal) ? (float)h.maxY / Size : 0.7f;
            font.Fill(baked, uvs, boxes, advances, capital);
            EditorUtility.SetDirty(font);

            return Inked("Letters", Ink);
        }

        /// <summary>The letters in another ink, the same picture of their glyphs: a car deck's red NO SMOKING (Finish.RedLetters). Bake the letters first.</summary>
        public static Material Inked(string named, Color ink)
        {
            string path = SceneAuthoring.MaterialFolder + "/" + named + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", ink);
            material.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PicturePath));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.55f);
            HDMaterial.SetAlphaClipping(material, true);
            HDMaterial.SetAlphaCutoff(material, 0.5f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The red of a notice's warning letters: signal red, as the enamel of a fire bucket.</summary>
        public static readonly Color Red = new Color(0.5f, 0.04f, 0.035f, 1f);

        /// <summary>A picture the GPU holds, read back so its texels can be read.</summary>
        private static Texture2D Readable(Texture texture)
        {
            RenderTexture target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(texture, target);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D read = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, true);
            read.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            read.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            return read;
        }
    }
}
