using System.IO;
using NUnit.Framework;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her funnel's smoke is a long trail thinning downwind, not a puff on a stalk (#234): its
    /// puffs live long enough to stream well off her, and fade as they age by the frames of the
    /// trail sheet they are drawn as, since HDRP's lit material takes no fade from a particle.
    /// </summary>
    public class SmokeTrailTests
    {
        private const string Sheet = "Assets/Art/Textures/smoke/smoke_trail.png";

        [Test]
        public void HerSmokeStreamsWellDownwind()
        {
            Assert.That(StructureView.SmokeDrift * StructureView.SmokeLife, Is.GreaterThanOrEqualTo(60f), "a trail shorter than a steamer");
            Assert.That(StructureView.SmokeGrown, Is.GreaterThan(StructureView.SmokeBorn), "a trail that does not spread");
        }

        [Test]
        public void ItsSheetThinsAFrameAtATime()
        {
            Texture2D sheet = new Texture2D(2, 2);
            Assert.That(sheet.LoadImage(File.ReadAllBytes(Sheet)), Is.True, Sheet);
            int side = StructureView.SmokeFrames;
            int size = sheet.width / side;
            Assert.That(sheet.height, Is.EqualTo(sheet.width));
            double last = double.MaxValue;
            for (int frame = 0; frame < side * side; frame++)
            {
                // Unity's sheet runs from its top left; a picture's rows from its bottom.
                Color[] pixels = sheet.GetPixels((frame % side) * size, (side - 1 - (frame / side)) * size, size, size);
                double alpha = 0.0;
                foreach (Color pixel in pixels)
                {
                    alpha += pixel.a;
                }

                Assert.That(alpha, Is.LessThan(last), "frame " + frame + " no fainter than the one before");
                last = alpha;
            }

            Assert.That(last, Is.LessThan(1.0), "a trail that never fades out");
            Object.DestroyImmediate(sheet);
        }

        [Test]
        public void HerSmokeIsDrawnAsItsTrail()
        {
            Material? smoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Smoke.mat");
            Assert.That(smoke, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(smoke!.GetTexture("_BaseColorMap")), Is.EqualTo(Sheet));
        }
    }
}
