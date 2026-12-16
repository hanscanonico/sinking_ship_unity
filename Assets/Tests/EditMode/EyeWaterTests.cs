using NUnit.Framework;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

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
            float lamp = EyeFill.Lux(EyeFill.Wall, ShipLamps.Lumens, 0f);
            Assert.That(EyeFill.Lux(EyeFill.Wall), Is.LessThan(lamp * 0.25f), "on a wall across the room, under a quarter of a lamp as far off");
            Assert.That(EyeFill.Lumens * EyeFill.EmergencyShare, Is.GreaterThan(0f));
        }

        /// <summary>
        /// The fill hangs behind the eye, so the eye's own hands at arm's length are not lit
        /// many times the room before them and stand white in the dark; and the room's walls
        /// take as much of it as they took of the Godot game's 200 lumens at the eye.
        /// </summary>
        [Test]
        public void TheFillLightsTheHandsNotMuchMoreThanTheRoom()
        {
            float hands = EyeFill.Lux(0.5f);
            float wall = EyeFill.Lux(EyeFill.Wall);
            Assert.That(hands / wall, Is.LessThan(12f), "a hand half a metre before the eye, against a wall across the room");
            Assert.That(EyeFill.Lux(0.5f, 200f, 0f) / EyeFill.Lux(EyeFill.Wall, 200f, 0f), Is.GreaterThan(50f), "at the eye, as it was");
            Assert.That(wall, Is.EqualTo(EyeFill.Lux(EyeFill.Wall, 200f, 0f)).Within(0.02f), "the room as bright as before");
        }

        /// <summary>
        /// Under the water the eye is held from opening wide on the dark, its fill is fainter and
        /// the light dulled toward a grey green, not flat cyan beside black (#280); under the sea
        /// it opens no further than the day's, the volume's murk and filter left to HDRP's own.
        /// </summary>
        [Test]
        public void UnderTheWaterTheEyeIsHeldFromOpeningWide()
        {
            Assert.That(EyeWater.CellExposure, Is.GreaterThan(4.4f), "less open than her lamp-lit rooms let it");
            Assert.That(EyeWater.SeaExposure, Is.GreaterThan(9f), "less open than the dusk lets it");
            Assert.That(EyeFill.UnderShare, Is.GreaterThan(0f).And.LessThan(0.5f));
            Assert.That(EyeWater.Saturation, Is.LessThan(-30f), "dulled");
            Assert.That(EyeWater.Filter.b, Is.LessThan(EyeWater.Filter.g), "green, not cyan");

            GameObject made = new GameObject("under her water");
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            try
            {
                Volume volume = made.AddComponent<Volume>();
                volume.sharedProfile = profile;
                Fog fog = profile.Add<Fog>(true);
                ColorAdjustments filter = profile.Add<ColorAdjustments>(true);
                Exposure exposure = profile.Add<Exposure>(true);
                exposure.limitMin.value = EyeWater.CellExposure;
                EyeWater water = new EyeWater(volume);

                water.Show(false, ShipPower.Power.Main, underSea: true);
                volume.profile.TryGet(out Exposure held);
                volume.profile.TryGet(out Fog murk);
                Assert.That(water.UnderSea, Is.True);
                Assert.That(volume.weight, Is.EqualTo(1f), "on under the sea");
                Assert.That(held.limitMin.value, Is.EqualTo(EyeWater.SeaExposure));
                Assert.That(murk.active, Is.False, "the sea's own murk is HDRP's");

                water.Show(true, ShipPower.Power.Main);
                Assert.That(held.limitMin.value, Is.EqualTo(EyeWater.CellExposure));
                Assert.That(murk.active, Is.True);

                water.Show(false, ShipPower.Power.Main);
                Assert.That(volume.weight, Is.EqualTo(0f), "off out of the water");
            }
            finally
            {
                Object.DestroyImmediate(made);
                Object.DestroyImmediate(profile);
            }
        }

        private static float Luminance(Color colour)
        {
            return (0.2126f * colour.r) + (0.7152f * colour.g) + (0.0722f * colour.b);
        }
    }
}
