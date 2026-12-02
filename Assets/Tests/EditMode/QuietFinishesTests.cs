using NUnit.Framework;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Finishes that shouted (#234): a porthole's deadlight in white paint, a pale disc floating
    /// over each port on a saloon's panelling; her shell's blotches against tiling at a strength
    /// that read as camouflage; a bonus glowing so bright a dark room's exposure blew it white; her plating's inside a mirror.
    /// </summary>
    public class QuietFinishesTests
    {
        [Test]
        public void APortholesDeadlightIsBrassLikeItsFrame()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null);
            Assert.That(kit!.Part(PortFittings.Inner), Is.Not.Empty);
            foreach (ModelKit.Piece piece in kit.Part(PortFittings.Inner))
            {
                Assert.That(piece.Finish, Is.Not.EqualTo(Finish.White), "a white deadlight over the port");
            }
        }

        [TestCase("Hull")]
        [TestCase("HullBottom")]
        public void HerShellsPaintIsBlotchedFaintly(string paint)
        {
            Material? material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/" + paint + ".mat");
            Assert.That(material, Is.Not.Null, paint);
            Assert.That(material!.GetFloat("_DetailAlbedoScale"), Is.LessThanOrEqualTo(0.3f), paint + " blotched as camouflage");
        }

        [Test]
        public void HerPlatingsInsideIsNoMirror()
        {
            Material? material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Ceiling.mat");
            Assert.That(material, Is.Not.Null);
            Assert.That(material!.GetFloat("_SmoothnessRemapMax"), Is.LessThanOrEqualTo(0.5f), "a bulwark's inside mirroring the sea");
        }

        [Test]
        public void ABonusGlowsInItsColourNotWhite()
        {
            Assert.That(LooseView.BonusGlow, Is.LessThanOrEqualTo(10f), "a bonus blown white in a dark room");
        }
    }
}
