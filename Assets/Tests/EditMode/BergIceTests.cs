using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The iceberg up close reads as ice, not scribbled plaster with a seam (#281): the snow
    /// scan's dark marks are out of its colour, and the ice is laid from the three planes of
    /// the berg's frame, not face by face on whichever plane a face lies nearest.
    /// </summary>
    public class BergIceTests
    {
        [Test]
        public void TheIceIsLaidFromThreePlanes()
        {
            Material? ice = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Ice.mat");
            Assert.That(ice, Is.Not.Null);
            Assert.That(ice!.GetFloat("_UVBase"), Is.EqualTo(5f), "not triplanar: a seam wherever two faces lie nearest two planes");
            Assert.That(ice.GetFloat("_ObjectSpaceUVMapping"), Is.EqualTo(1f), "laid in the world: the ice would slide over a rocking berg");
            Assert.That(ice.IsKeywordEnabled("_MAPPING_TRIPLANAR"), Is.True);
        }

        [Test]
        public void TheIceHasNoScribbles()
        {
            Texture2D map = new Texture2D(2, 2);
            Assert.That(map.LoadImage(File.ReadAllBytes("Assets/Art/Textures/ice/ice_base.jpg")), Is.True);
            Color[] pixels = map.GetPixels();
            double sum = 0.0;
            float darkest = 1f;
            foreach (Color pixel in pixels)
            {
                sum += pixel.grayscale;
                darkest = Mathf.Min(darkest, pixel.grayscale);
            }

            double mean = sum / pixels.Length;
            Assert.That(darkest, Is.GreaterThan(mean * 0.8), "a mark on the snow darker than four fifths of it reads as a scribble");
            Object.DestroyImmediate(map);
        }
    }
}
