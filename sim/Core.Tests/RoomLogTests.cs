using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_room_log.gd. What the server's log says of a
    /// room: the lines an operator reads to know who plays, who hosts, and who the bots stand
    /// in for.
    /// </summary>
    [Category("Matches")]
    public class RoomLogTests
    {
        [Test]
        public void AMatchEverySeatOfWhichAPlayerTakesHasNoBots()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<Net.RoomClient> players = fixture.RoomOf(fixture.MatchRules.Seats);
            players[0].StartMatch();
            fixture.Beat();
            Assert.That(fixture.Logged("match begins"), Is.True);
            Assert.That(fixture.Logged("bots on the rest"), Is.False, "no seat is left for a bot");
        }

        [Test]
        public void AMatchWithSeatsToSpareSaysBotsTakeThem()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<Net.RoomClient> players = fixture.RoomOf(2);
            players[0].StartMatch();
            fixture.Beat();
            Assert.That(fixture.Logged("Player 1 seat 1 · bots on the rest"), Is.True);
        }

        [Test]
        public void TheHostLeavingNamesWhoHostsNow()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<Net.RoomClient> players = fixture.RoomOf(3);
            players[0].LeaveRoom();
            fixture.Beat();
            Assert.That(fixture.Logged("Player 0 left"), Is.True);
            Assert.That(fixture.Logged("Player 1 hosts now"), Is.True, "the new host named");
            Assert.That(players[1].Roster!.YouHost(), Is.True, "as the room says");
        }

        [Test]
        public void APlayerLeavingLeavesTheHostUnnamed()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<Net.RoomClient> players = fixture.RoomOf(3);
            players[2].LeaveRoom();
            fixture.Beat();
            Assert.That(fixture.Logged("Player 2 left"), Is.True);
            Assert.That(fixture.Logged("hosts now"), Is.False, "the host is the same");
        }
    }
}
