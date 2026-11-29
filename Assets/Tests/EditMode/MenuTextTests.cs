using NUnit.Framework;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>What the menu says and keeps (MenuText), held to the Godot game's MainMenu.</summary>
    public class MenuTextTests
    {
        [Test]
        public void ANameIsShownInWords()
        {
            Assert.That(MenuText.Shown("small_titanic"), Is.EqualTo("Small Titanic"));
            Assert.That(MenuText.Shown("normal"), Is.EqualTo("Normal"));
        }

        [Test]
        public void AShipOffersEverySeatCountSheTakes()
        {
            Assert.That(MenuText.SeatCounts(2, 5), Is.EqualTo(new[] { 2, 3, 4, 5 }));
            Assert.That(MenuText.SeatCounts(4, 4), Is.EqualTo(new[] { 4 }));
        }

        [Test]
        public void TheSeedFieldKeepsDigitsOnly()
        {
            Assert.That(MenuText.SeedTyped("17a01 "), Is.EqualTo("1701"));
            Assert.That(MenuText.SeedTyped("-5"), Is.EqualTo("5"));
            Assert.That(MenuText.SeedTyped(""), Is.EqualTo(""));
            Assert.That(MenuText.SeedTyped(new string('9', 25)), Has.Length.EqualTo(MenuText.SeedDigits));
        }

        [Test]
        public void TheVersionIsDevWhenTheBuildSetsNone()
        {
            Assert.That(MenuText.Version(" "), Is.EqualTo("dev"));
            Assert.That(MenuText.Version("0.1"), Is.EqualTo("v0.1"));
        }

        [Test]
        public void TheFoldSaysWhetherItIsOpen()
        {
            Assert.That(MenuText.Fold(false), Is.EqualTo("+ Custom match"));
            Assert.That(MenuText.Fold(true), Is.EqualTo("− Custom match"));
        }
    }
}
