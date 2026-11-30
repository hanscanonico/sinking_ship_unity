using NUnit.Framework;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The eye under its cell's water (EyeWater, the Godot game's Underwater for a flooded cell)
    /// and the fill its sight lends a room whose lamps have failed (EyeFill).
    /// </summary>
    public class EyeWaterTests
    {
        private static readonly double[] Levels = { -3.0, -1.0, double.NegativeInfinity };

        [Test]
        public void TheEyeIsUnderItsCellsWaterOnlyBelowThatCellsLevel()
        {
            Assert.That(EyeWater.UnderCell(1, -1.2, Levels), Is.True, "under the level of its own cell");
            Assert.That(EyeWater.UnderCell(1, -0.8, Levels), Is.False, "over it");
            Assert.That(EyeWater.UnderCell(0, -1.2, Levels), Is.False, "another cell's water is not its");
            Assert.That(EyeWater.UnderCell(2, -50.0, Levels), Is.False, "a dry cell has none");
        }

        [Test]
        public void AnEyeInNoCellOrOneThePoseHasNoLevelForIsNotUnderACellsWater()
        {
            Assert.That(EyeWater.UnderCell(CellMap.None, -50.0, Levels), Is.False, "the sea's water is HDRP's");
            Assert.That(EyeWater.UnderCell(3, -50.0, Levels), Is.False);
            Assert.That(EyeWater.UnderCell(0, -50.0, new double[0]), Is.False, "a pose with no water in her");
        }

        [Test]
        public void TheMurkIsLitAsItsCellIs()
        {
            float main = Luminance(EyeWater.Murk(ShipPower.Power.Main));
            float emergency = Luminance(EyeWater.Murk(ShipPower.Power.Emergency));
            float dark = Luminance(EyeWater.Murk(ShipPower.Power.Dark));
            Assert.That(main, Is.GreaterThan(emergency));
            Assert.That(emergency, Is.GreaterThan(dark));
            Assert.That(dark, Is.GreaterThan(0f), "the fill lends the water before the eye a little");
            Color red = EyeWater.Murk(ShipPower.Power.Emergency);
            Assert.That(red.r, Is.GreaterThan(red.g), "her emergency lamps burn red");
        }

        [Test]
        public void TheFillComesUpAsTheEyesCellLosesItsPower()
        {
            Assert.That(EyeFill.Share(ShipPower.Power.Main), Is.EqualTo(0f), "a lamp-lit room, or the open air, needs none");
            Assert.That(EyeFill.Share(ShipPower.Power.Emergency), Is.EqualTo(EyeFill.EmergencyShare));
            Assert.That(EyeFill.Share(ShipPower.Power.Dark), Is.EqualTo(1f));
            Assert.That(EyeFill.EmergencyShare, Is.GreaterThan(0f).And.LessThan(1f));
        }

        [Test]
        public void TheFillFadesInAndOutOverFadeSeconds()
        {
            float share = 0f;
            int frames = 0;
            while (share < 1f && frames < 1000)
            {
                share = EyeFill.Faded(share, 1f, 1f / 60f);
                frames++;
            }

            Assert.That(frames / 60f, Is.EqualTo(EyeFill.Fade).Within(1f / 30f), "a whole share in Fade seconds");
            Assert.That(EyeFill.Faded(1f, 0.5f, 10f), Is.EqualTo(0.5f), "never past the share it comes to");
            Assert.That(EyeFill.LumensAt(0f), Is.EqualTo(0f));
            Assert.That(EyeFill.LumensAt(1f), Is.EqualTo(EyeFill.Lumens));
            Assert.That(EyeFill.LumensAt(0.1f), Is.LessThan(EyeFill.Lumens * 0.1f), "eased: it does not snap on");
        }

        [Test]
        public void TheFillIsFainterThanTheLampsItStandsInFor()
        {
            Assert.That(EyeFill.Lumens, Is.LessThan(ShipLamps.Lumens * 0.25f));
            Assert.That(EyeFill.Lumens * EyeFill.EmergencyShare, Is.GreaterThan(0f));
        }

        private static float Luminance(Color colour)
        {
            return (0.2126f * colour.r) + (0.7152f * colour.g) + (0.0722f * colour.b);
        }
    }
}
