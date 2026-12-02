using NUnit.Framework;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A pour's sheet (Pour.hlsl's PourSheet) reads as falling water: fine strands and white
    /// streaks over all of it, seen through only in narrow slits between them. Drawn a
    /// centimetre a pixel on the graphics card through a probe of the same file
    /// (PourSheetProbe.shader) and its alpha read back: with strands a tenth of a metre across
    /// and hard gaps between them, a fifth of a trickle was clear in gaps nine centimetres
    /// wide, and a pour through a hatch read as a stack of see-through bands (#227, barque 79).
    /// </summary>
    public class PourSheetTests
    {
        private const int Wide = 120;
        private const int High = 240;

        /// <summary>An alpha under which a sheet is seen through.</summary>
        private const float SeeThrough = 0.25f;

        /// <summary>How wide, in centimetres, its clear slits are on average at most, and how much of it they are.</summary>
        private const float SlitMost = 3f;
        private const float ClearMost = 0.1f;

        [TestCase(0.25f)]
        [TestCase(0.6f)]
        [TestCase(0.95f)]
        public void APourIsSeenThroughOnlyInSlits(float strength)
        {
            int slits = 0;
            int clear = 0;
            int tried = 0;
            double total = 0.0;
            foreach (float time in new[] { 5.3f, 21.7f, 33.2f })
            {
                float[] alpha = Draw(strength, time);

                // Across the middle of it, under its lip and over where it breaks up.
                for (int y = High / 10; y < High / 2; y++)
                {
                    bool inSlit = false;
                    for (int x = Wide * 2 / 10; x < Wide * 8 / 10; x++)
                    {
                        float here = alpha[(y * Wide) + x];
                        bool through = here < SeeThrough;
                        total += here;
                        tried++;
                        clear += through ? 1 : 0;
                        slits += through && !inSlit ? 1 : 0;
                        inSlit = through;
                    }
                }
            }

            float wide = slits > 0 ? (float)clear / slits : 0f;
            float share = (float)clear / tried;
            TestContext.WriteLine("strength " + strength + ": " + (share * 100f).ToString("F1") + "% clear, in slits " + wide.ToString("F2") + " cm wide on average");
            Assert.That(total / tried, Is.GreaterThan(0.3), "a sheet to see");
            Assert.That(share, Is.LessThan(ClearMost), "how much of it is clear");
            Assert.That(wide, Is.LessThan(SlitMost), "how wide its clear slits are");
        }

        /// <summary>A sheet a metre wide falling two, a centimetre a pixel, at a moment: its alpha, row by row from its lip.</summary>
        private static float[] Draw(float strength, float time)
        {
            Shader shader = Shader.Find("Hidden/SinkingShip/PourSheetProbe");
            Assert.That(shader, Is.Not.Null);
            Material material = new Material(shader);
            material.SetVector("_Extent", new Vector4(Wide / 100f, High / 100f, 0f, 0f));
            material.SetFloat("_Strength", strength);
            material.SetVector("_TimeParameters", new Vector4(time, Mathf.Sin(time), Mathf.Cos(time), 0f));
            material.SetVector("_WaterColour", new Vector4(0.1f, 0.2f, 0.2f, 1f));
            material.SetVector("_FoamColour", Vector4.one);
            RenderTexture target = new RenderTexture(Wide, High, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            Texture2D read = new Texture2D(Wide, High, TextureFormat.RGBAFloat, false, true);
            RenderTexture? was = RenderTexture.active;
            try
            {
                Graphics.Blit(null, target, material);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, Wide, High), 0, 0);
                read.Apply();
                Color[] pixels = read.GetPixels();
                float[] alpha = new float[pixels.Length];
                for (int index = 0; index < pixels.Length; index++)
                {
                    alpha[index] = pixels[index].r;
                }

                return alpha;
            }
            finally
            {
                RenderTexture.active = was;
                Object.DestroyImmediate(read);
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(material);
            }
        }
    }
}
