using NUnit.Framework;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>What the first-person dials and readouts say (DialText), held to the Godot game's FirstPersonHud.</summary>
    public class DialTextTests
    {
        [Test]
        public void DegreesAreSignedToATenthAndLevelIsNeverNegative()
        {
            Assert.That(DialText.Degrees(3.14), Is.EqualTo("+3.1°"));
            Assert.That(DialText.Degrees(-12.06), Is.EqualTo("-12.1°"));
            Assert.That(DialText.Degrees(-0.04), Is.EqualTo("+0.0°"));
        }

        [Test]
        public void TheDialsNameTheLowSide()
        {
            Assert.That(DialText.Heel(17.2), Is.EqualTo("Heel +17.2°\nstarboard low"));
            Assert.That(DialText.Heel(-2.0), Is.EqualTo("Heel -2.0°\nport low"));
            Assert.That(DialText.Trim(12.2), Is.EqualTo("Trim +12.2°\nbow low"));
            Assert.That(DialText.Trim(-0.01), Is.EqualTo("Trim +0.0°\nlevel"));
        }

        [Test]
        public void TheHeightReadoutSaysAboveUnderOrAtTheWaterline()
        {
            Assert.That(DialText.Height(5.04), Is.EqualTo("5.0 m above the sea"));
            Assert.That(DialText.Height(-0.4), Is.EqualTo("0.4 m under the sea"));
            Assert.That(DialText.Height(0.02), Is.EqualTo("At the waterline"));
            Assert.That(DialText.Swimming(true), Is.EqualTo("In the water"));
            Assert.That(DialText.Swimming(false), Is.EqualTo("In the sea"));
        }

        [Test]
        public void ALurchsChipNamesTheKeyToBraceOnOnlyWhereAPressWould()
        {
            Assert.That(DialText.Lurch(0.5, "Shift"), Is.EqualTo("LURCH TO STARBOARD — BRACE (Shift)"));
            Assert.That(DialText.Lurch(-0.5, ""), Is.EqualTo("LURCH TO PORT"));
        }
    }
}
