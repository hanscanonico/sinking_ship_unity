using NUnit.Framework;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Smoke reads as thinning grey-brown coal smoke, not an opaque black ball, and a drowned
    /// furnace's steam as a quick white burst, not a cotton puff (#276). HDRP's lit material
    /// takes no colour from a particle, so a puff thins only by the frames of the puffs' sheet.
    /// </summary>
    public class SmokeSteamTests
    {
        [Test]
        public void HerSmokeIsGreyBrownNotBlack()
        {
            Material? smoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Smoke.mat");
            Assert.That(smoke, Is.Not.Null);
            Color colour = smoke!.GetColor("_BaseColor");
            Assert.That(colour.grayscale, Is.GreaterThan(0.3f), "coal smoke drawn near black");
            Assert.That(colour.r, Is.GreaterThan(colour.b), "grey-brown, warmer than it is blue");
            Assert.That(StructureView.SmokeOpacity, Is.LessThanOrEqualTo(0.5f), "smoke as thick as a solid");
            Assert.That(GashFx.SootColour.grayscale, Is.GreaterThan(0.2f), "a belch of soot drawn as a black ball");
            Assert.That(smoke.GetColor("_EmissiveColor").grayscale, Is.GreaterThan(0.1f), "a card of smoke turned to the eye goes black with the sun beyond it");
            Assert.That(GashFx.SootGlow, Is.GreaterThan(0f), "soot goes black with the sun beyond it");
        }

        [Test]
        public void SteamIsAQuickBurst()
        {
            Assert.That(GashFx.SteamLife, Is.LessThanOrEqualTo(2f), "steam that hangs as a puff");
            Assert.That(GashFx.SteamGrown, Is.GreaterThanOrEqualTo(4f), "steam that does not spread");
        }

        [TestCase("Steam")]
        [TestCase("Soot")]
        [TestCase("Mist")]
        [TestCase("Churn")]
        public void APuffThinsAsItAges(string named)
        {
            Material? puffs = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Puffs.mat");
            Assert.That(puffs, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(puffs!.GetTexture("_BaseColorMap")), Is.EqualTo("Assets/Art/Textures/smoke/smoke_trail.png"));
            GameObject ship = new GameObject("ship");
            Material spray = new Material(Shader.Find("HDRP/Lit"));
            try
            {
                GashFx.Make(ship.transform, spray, spray, null, 7, null, puffs);
                ParticleSystem? found = null;
                foreach (ParticleSystem system in ship.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (system.name == named)
                    {
                        found = system;
                    }
                }

                Assert.That(found, Is.Not.Null, named);
                Assert.That(GashFx.Thins(found!), Is.True, named + " stands whole to the end of its life");
                Assert.That(found!.GetComponent<ParticleSystemRenderer>().sharedMaterial.GetTexture("_BaseColorMap"), Is.SameAs(puffs.GetTexture("_BaseColorMap")));
            }
            finally
            {
                Object.DestroyImmediate(ship);
                Object.DestroyImmediate(spray);
            }
        }
    }
}
