using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>What the HUD says (HudText), held to the Godot game's Hud and match scene.</summary>
    public class HudTextTests
    {
        [Test]
        public void TheCountdownCountsWholeSecondsThenSaysGo()
        {
            int countdown = Ticks.FromSeconds(3.0);
            Assert.That(HudText.Countdown(0, countdown), Is.EqualTo("3"));
            Assert.That(HudText.Countdown(countdown - Ticks.FromSeconds(2.0) + 1, countdown), Is.EqualTo("2"));
            Assert.That(HudText.Countdown(countdown - 1, countdown), Is.EqualTo("1"));
            Assert.That(HudText.Countdown(countdown, countdown), Is.EqualTo("Go!"));
            Assert.That(HudText.Countdown(countdown + Ticks.FromSeconds(HudText.GoSeconds), countdown), Is.Empty);
            Assert.That(HudText.Countdown(0, 0), Is.Empty, "no countdown, no Go!");
        }

        [Test]
        public void TheKeysShowThroughTheCountdownAndSixSecondsPastIt()
        {
            int countdown = Ticks.FromSeconds(3.0);
            Assert.That(HudText.Hinting(0, countdown), Is.True);
            Assert.That(HudText.Hinting(countdown + Ticks.FromSeconds(HudText.HintSeconds) - 1, countdown), Is.True);
            Assert.That(HudText.Hinting(countdown + Ticks.FromSeconds(HudText.HintSeconds), countdown), Is.False);
            Assert.That(HudText.Hinting(0, 0), Is.False);
        }

        [Test]
        public void SeatsLeftCountsTheSeatsNotOut()
        {
            List<Dictionary<string, object>> seats = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { { "out", false } },
                new Dictionary<string, object> { { "out", true } },
                new Dictionary<string, object> { { "out", false } },
            };
            Assert.That(HudText.SeatsLeft(seats), Is.EqualTo("Seats left 2 / 3"));
        }

        [Test]
        public void PlacesAreWrittenAsEnglishWritesThem()
        {
            Assert.That(HudText.Ordinal(1), Is.EqualTo("1st"));
            Assert.That(HudText.Ordinal(2), Is.EqualTo("2nd"));
            Assert.That(HudText.Ordinal(3), Is.EqualTo("3rd"));
            Assert.That(HudText.Ordinal(4), Is.EqualTo("4th"));
            Assert.That(HudText.Ordinal(11), Is.EqualTo("11th"));
            Assert.That(HudText.Ordinal(12), Is.EqualTo("12th"));
            Assert.That(HudText.Ordinal(13), Is.EqualTo("13th"));
            Assert.That(HudText.Ordinal(21), Is.EqualTo("21st"));
            Assert.That(HudText.Ordinal(112), Is.EqualTo("112th"));
        }

        [Test]
        public void TheGoalIsAskedOfAPlayerAndToldAWatcher()
        {
            Assert.That(HudText.Goal(MatchRules.MatchGoal.LastStanding), Is.EqualTo("Be the last one dry. Shove rivals into the sea."));
            Assert.That(HudText.Goal(MatchRules.MatchGoal.LastStanding, false), Is.EqualTo("The last one dry wins."));
            Assert.That(HudText.Goal(MatchRules.MatchGoal.Survival), Is.EqualTo("Stay aboard as long as she floats."));
            Assert.That(HudText.Goal(MatchRules.MatchGoal.Survival, false), Is.EqualTo("They stay aboard as long as she floats."));
        }

        [Test]
        public void TheSpectatingLineSaysHowTheSeatWentAndWhoseEyesTheViewIsIn()
        {
            Assert.That(
                HudText.Spectating(PlayerState.Cause.Cold, 5, 8, 3),
                Is.EqualTo("Overboard — 5th of 8   ·   through Bot 3's eyes\nQ / E to switch"));
            Assert.That(HudText.Spectating(PlayerState.Cause.WithHer, 8, 8, 2), Does.StartWith("Sunk — 8th of 8"));
            Assert.That(HudText.Spectating(PlayerState.Cause.Drowned, 2, 8, 0), Does.Contain("through your own eyes"));
            Assert.That(HudText.OutWord(PlayerState.Cause.Cold, true), Is.EqualTo("Frozen"));
        }
    }
}
