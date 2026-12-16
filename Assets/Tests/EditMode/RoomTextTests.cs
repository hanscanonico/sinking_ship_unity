using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Net;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>
    /// What a room says while its players wait (RoomText, the Godot game's RoomScreen's words):
    /// the host told to start, the others to wait, a quick game counting down whole seconds
    /// from when its roster came, a match on or just over, everyone watching, and a watcher
    /// told they take no seat.
    /// </summary>
    public sealed class RoomTextTests
    {
        private static RoomRoster Roster(bool youHost, bool youWatch = false, bool everyoneWatches = false)
        {
            RoomRoster roster = new RoomRoster { Code = "KXRT" };
            roster.Players = new List<RoomRoster.Player>
            {
                new RoomRoster.Player("Ada", true, false, everyoneWatches),
                new RoomRoster.Player("Bea", false, false, youWatch || everyoneWatches),
            };
            roster.You = youHost ? 0 : 1;
            return roster;
        }

        [Test]
        public void TheHostIsToldToStartAndTheOthersToWait()
        {
            Assert.That(RoomText.Status(Roster(true), false, false, -1), Does.StartWith("You host"));
            Assert.That(RoomText.Status(Roster(false), false, false, -1), Is.EqualTo("Waiting for the host to start."));
            Assert.That(RoomText.Status(Roster(false, true), false, false, -1), Does.EndWith("You watch: you take no seat."));
            Assert.That(RoomText.Status(Roster(true, false, true), false, false, -1), Is.EqualTo("Everyone here watches: someone has to play."));
        }

        [Test]
        public void AMatchOnJustOverOrBegunIsSaidSo()
        {
            RoomRoster playing = Roster(true);
            playing.Playing = true;
            Assert.That(RoomText.Status(playing, false, false, -1), Does.StartWith("A match is on"));
            Assert.That(RoomText.Status(playing, true, false, -1), Does.StartWith("That match is over"));
            Assert.That(RoomText.Status(playing, false, true, -1), Does.StartWith("The match begins"));
        }

        [Test]
        public void AQuickGameCountsDownFromWhenItsRosterCame()
        {
            RoomRoster quick = Roster(false);
            quick.Quick = true;
            quick.StartsIn = Ticks.Rate * 15;
            long ends = RoomText.QuickEndsMs(quick, 2000);
            Assert.That(ends, Is.EqualTo(17000));
            Assert.That(RoomText.SecondsUntil(ends, 2000), Is.EqualTo(15));
            Assert.That(RoomText.SecondsUntil(ends, 16001), Is.EqualTo(1), "a part of a second is a whole one");
            Assert.That(RoomText.SecondsUntil(ends, 18000), Is.Zero);
            Assert.That(RoomText.Status(quick, false, false, 15), Does.Contain("15 s"));
            Assert.That(RoomText.Status(quick, false, false, 0), Is.EqualTo("Quick game: starting…"));
            Assert.That(RoomText.QuickEndsMs(Roster(true), 2000), Is.EqualTo(-1), "a room its host starts counts nothing");
            Assert.That(RoomText.Aboard(2, 8), Is.EqualTo("Aboard · 2 of 8"));
        }

        /// <summary>A guest reads the room's match as lines (the Rust port's room_text::choices), the scenario's only when one is named.</summary>
        [Test]
        public void AGuestReadsTheRoomsMatchAsLines()
        {
            RoomChoices chosen = new RoomChoices { Ship = "trawler", Seats = 6, BotTier = "hard", Fast = true, Bonuses = false, Time = "dusk" };
            List<KeyValuePair<string, string>> lines = RoomText.Choices(chosen);
            Assert.That(lines.ConvertAll(line => line.Key + ": " + line.Value), Is.EqualTo(new[]
            {
                "Ship: Trawler",
                "Seats: 6",
                "Bots: Hard",
                "Time of day: Dusk",
                "Rules: Fast sinking · No bonuses",
            }));
            chosen.Scenario = "tug_coast";
            chosen.Fast = false;
            chosen.Bonuses = true;
            lines = RoomText.Choices(chosen);
            Assert.That(lines[1].Key, Is.EqualTo("Scenario"));
            Assert.That(lines[lines.Count - 1].Value, Is.EqualTo("Steady sinking · Bonuses"));
        }
    }
}
