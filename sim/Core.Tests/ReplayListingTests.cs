using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_replay_listing.gd: a replay's row in the
    /// list says its ship, seed, seats, length and who won, and why it can no longer be
    /// played (R6, #214). Left out: what the Godot tests ask of the scene's ReplaysMenu, which
    /// is no part of the sim.
    /// </summary>
    public class ReplayListingTests
    {
        private static ReplayFile File()
        {
            MatchChoices chosen = new MatchChoices();
            chosen.SeedText = "1701";
            MatchRules rules = TestData.MatchRules();
            ReplayFile file = ReplayFile.Record(chosen, new InputLog(MatchConfig.FromRules(rules, 1701)), 0, rules);
            file.Ticks = 134 * Ticks.Rate;
            return file;
        }

        [Test]
        public void TheRowReadsOffTheSummary()
        {
            ReplayFile file = File();
            file.Winner = 3;
            file.Ended = true;
            Assert.That(
                ReplayListing.Row(file),
                Is.EqualTo(
                    new Dictionary<string, string>
                    {
                        { "ship", "Steamer" },
                        { "seed", "Seed 1701" },
                        { "seats", "8 seats" },
                        { "length", "02:14.0" },
                        { "winner", "Bot 3 won" },
                        { "reason", "" },
                    }));
        }

        [Test]
        public void WhoWonIsWordedForTheLocalSeatTheSeaAndAMatchLeftEarly()
        {
            Assert.That(ReplayListing.WinnerText(0, true), Is.EqualTo("You won"));
            Assert.That(ReplayListing.WinnerText(-1, true), Is.EqualTo("The sea won"));
            Assert.That(ReplayListing.WinnerText(-1, false), Is.EqualTo("Left unfinished"));
        }

        [Test]
        public void AWatchedMatchNamesItsBotsAsTheMatchDid()
        {
            // Nobody played it: Bot 1 sat on the first seat, and no seat is "you".
            Assert.That(ReplayListing.WinnerText(0, true, true), Is.EqualTo("Bot 1 won"));
            Assert.That(ReplayListing.WinnerText(6, true, true), Is.EqualTo("Bot 7 won"));
            Assert.That(ReplayListing.WinnerText(-1, true, true), Is.EqualTo("The sea won"));
            ReplayFile file = File();
            file.Choices!.Watch = true;
            file.Winner = 6;
            file.Ended = true;
            Assert.That(ReplayListing.Row(file)["winner"], Is.EqualTo("Bot 7 won"));
        }

        [Test]
        public void OneSeatIsASeat()
        {
            ReplayFile file = File();
            file.Seats = 1;
            Assert.That(ReplayListing.Row(file)["seats"], Is.EqualTo("1 seat"));
        }

        [Test]
        public void AFileThatCannotBePlayedSaysWhy()
        {
            MatchRules rules = TestData.MatchRules();
            Assert.That(ReplayListing.Reason(File(), rules), Is.EqualTo(""), "as recorded");
            ReplayFile changed = File();
            changed.Log!.DataHash = "other numbers";
            Assert.That(ReplayListing.Reason(changed, rules), Is.EqualTo(ReplayListing.Changed));
            ReplayFile jumped = File();
            jumped.Log = new InputLog(MatchConfig.FromRules(rules, 1701), 40);
            Assert.That(ReplayListing.Reason(jumped, rules), Is.EqualTo(ReplayListing.Midway));
            Assert.That(ReplayListing.Reason(null, rules), Is.EqualTo(ReplayListing.Unreadable));
            Assert.That(ReplayListing.Row(jumped, ReplayListing.Midway)["reason"], Is.EqualTo(ReplayListing.Midway));
        }
    }
}
