using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>What the results say (ResultsText), held to the Godot game's EndOverlay under survival.</summary>
    public class ResultsTextTests
    {
        /// <summary>A match of so many seats ended: a winner, -1 for none.</summary>
        private static MatchStats Ended(int seats, int winner)
        {
            MatchStats stats = new MatchStats(seats, 0) { Ended = true, Winner = winner, EndedTick = 3000 };
            for (int seat = 0; seat < seats; seat++)
            {
                stats.Seats[seat].Place = seat + 1;
                stats.Seats[seat].DryTicks = 3000 - (seat * 300);
                stats.Seats[seat].OutCause = seat == winner ? PlayerState.Cause.None : PlayerState.Cause.Cold;
            }

            return stats;
        }

        [Test]
        public void ASeatIsToldHowLongItLasted()
        {
            MatchStats stats = Ended(4, -1);
            Assert.That(ResultsText.Title(stats, 1), Is.EqualTo("Survived 01:30.0 · 2nd"));
            stats.Seats[1].OutCause = PlayerState.Cause.WithHer;
            Assert.That(ResultsText.Title(stats, 1), Is.EqualTo("Survived 01:30.0 · 2nd — sunk with her"));
        }

        [Test]
        public void AWatcherIsToldWhoLastedLongest()
        {
            Assert.That(ResultsText.Title(Ended(4, -1), -1), Is.EqualTo("Lasted longest: Bot 1 · 01:40.0"));
        }

        [Test]
        public void ARowIsPlaceNameTimeShovesAndKnockouts()
        {
            MatchStats stats = Ended(3, 0);
            stats.Seats[1].ShovesLanded = 4;
            stats.Seats[1].Knockouts = 1;
            Assert.That(ResultsText.Row(stats.Seats[1], false), Is.EqualTo(new[] { "2nd", "Bot 1", "01:30.0", "4", "1" }));
            Assert.That(ResultsText.Row(stats.Seats[0], false)[1], Is.EqualTo("You"));
            Assert.That(ResultsText.Row(stats.Seats[0], true)[1], Is.EqualTo("Bot 1"));
        }

        [Test]
        public void AShipIsNamedAsAHeading()
        {
            Assert.That(ResultsText.Titled("trawler"), Is.EqualTo("Trawler"));
            Assert.That(ResultsText.Titled("titanic_britannic"), Is.EqualTo("Titanic Britannic"));
        }

        [Test]
        public void AHeadingKeepsItsSmallWordsSmall()
        {
            Assert.That(
                ResultsText.Titled("two-berth third-class room, G deck, aft of O"), Is.EqualTo("Two-berth Third-class Room, G Deck, Aft of O"),
                "the Titanic's rooms, as a bonus's notice names them");
            Assert.That(ResultsText.Titled("the bridge and wheelhouse"), Is.EqualTo("The Bridge and Wheelhouse"), "but as its first word");
        }
    }
}
