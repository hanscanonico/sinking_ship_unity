using NUnit.Framework;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>The water on the lens (LensDrops; the Godot game's test_lens_drops): wet as the eye comes up, drying over DrySeconds, dry under the water and after a cut.</summary>
    public class LensDropsTests
    {
        [Test]
        public void TheLensDriesOffOverItsSeconds()
        {
            Assert.That(LensDrops.Wetness(0f), Is.EqualTo(1f));
            Assert.That(LensDrops.Wetness(LensDrops.DrySeconds * 0.5f), Is.EqualTo(0.5f).Within(1e-6));
            Assert.That(LensDrops.Wetness(LensDrops.DrySeconds), Is.EqualTo(0f));
            Assert.That(LensDrops.Wetness(LensDrops.DrySeconds * 2f), Is.EqualTo(0f));
            for (float s = 0f; s < LensDrops.DrySeconds; s += 0.1f)
            {
                Assert.That(LensDrops.Wetness(s + 0.1f), Is.LessThanOrEqualTo(LensDrops.Wetness(s)), "only ever drying");
            }
        }

        [Test]
        public void ComingUpWetsTheLensAndACutFindsItDry()
        {
            GameObject made = new GameObject("lens");
            try
            {
                LensDrops lens = made.AddComponent<LensDrops>();
                lens.ShowEye(3, false);
                Assert.That(lens.Shown, Is.EqualTo(0f), "a first look finds it dry");
                lens.ShowEye(3, true);
                Assert.That(lens.Shown, Is.EqualTo(0f), "nothing on it under the water");
                lens.ShowEye(3, false);
                Assert.That(lens.Shown, Is.EqualTo(1f), "coming up wets it");
                lens.Dry(LensDrops.DrySeconds * 0.5f);
                Assert.That(lens.Shown, Is.EqualTo(0.5f).Within(1e-6), "and it dries");
                lens.ShowEye(3, true);
                Assert.That(lens.Shown, Is.EqualTo(0f), "going under dries it at once");
                lens.ShowEye(3, false);
                lens.ShowEye(5, false);
                Assert.That(lens.Shown, Is.EqualTo(0f), "a cut to another eye finds it dry");
                lens.HoldWet(0.5f);
                lens.Dry(10f);
                Assert.That(lens.Shown, Is.EqualTo(LensDrops.Wetness(0.5f)), "held, it never dries");
            }
            finally
            {
                Object.DestroyImmediate(made);
            }
        }
    }
}
