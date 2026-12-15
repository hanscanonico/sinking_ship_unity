using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Game;
using UnityEngine.UIElements;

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

        [Test]
        public void TheFleetIsShownWholeAndAnyShipIsOneClickAway()
        {
            VisualElement holder = new VisualElement();
            TilePicker fleet = new TilePicker(holder);
            int told = 0;
            fleet.Picked += () => told++;
            fleet.Offer(new List<string> { "steamer", "small_titanic", "tug" }, 0);
            List<Button> tiles = holder.Query<Button>().ToList();
            Assert.That(tiles.ConvertAll(tile => tile.text), Is.EqualTo(new[] { "Steamer", "Small Titanic", "Tug" }), "every ship, in words");
            Assert.That(fleet.Value, Is.EqualTo("steamer"));
            Assert.That(told, Is.Zero, "what Offer picks is no pick of the player's");

            fleet.Pick(2, true);
            Assert.That(fleet.Value, Is.EqualTo("tug"), "two steps away at once");
            Assert.That(told, Is.EqualTo(1));
            Assert.That(tiles.ConvertAll(tile => tile.ClassListContains(TilePicker.On)), Is.EqualTo(new[] { false, false, true }), "the picked one in boot red");
            Assert.That(tiles.ConvertAll(tile => tile.focusable), Is.EqualTo(new[] { false, false, true }), "only the picked one takes the focus: the fleet is one stop");

            fleet.Pick(9, true);
            Assert.That(fleet.Value, Is.EqualTo("tug"), "held to the fleet");
            Assert.That(told, Is.EqualTo(1), "and no pick where nothing changed");
        }
    }
}
