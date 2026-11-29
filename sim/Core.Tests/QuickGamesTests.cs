using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_quick_games.gd. Quick games (QUICK): no code
    /// needed — everyone asking waits in one room, which starts on its own once its wait is
    /// over or it is full, bots on the empty seats. Over loopbacks, as RoomClients a menu would
    /// drive.
    /// </summary>
    [Category("Matches")]
    public class QuickGamesTests
    {
        /// <summary>
        /// A quick game (QUICK): everyone asking is put in one room, no code needed, which starts
        /// on its own once its wait is over — the players seated in the order they asked, bots
        /// on the rest — and whoever asks once it is on finds a new one waiting.
        /// </summary>
        [Test]
        public void AQuickGameSeatsEveryoneWaitingTogether()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = new List<RoomClient>();
            for (int index = 0; index < 3; index++)
            {
                players.Add(fixture.ConnectClient("Quick " + index));
            }

            fixture.Beat();
            List<int> seats = new List<int>();
            foreach (RoomClient player in players)
            {
                player.Began += (config, seat) => seats.Add(seat);
                player.QuickGame();
            }

            fixture.Beat();
            string code = players[0].Roster!.Code;
            int wait = ServerRules.Beats(fixture.Rules.QuickWait);
            foreach (RoomClient player in players)
            {
                Assert.That(player.State, Is.EqualTo(RoomClient.ClientState.Room));
                Assert.That(player.Roster!.Code, Is.EqualTo(code), "one room for everyone waiting");
                Assert.That(player.Roster.Quick, Is.True, "and it is a quick game");
                Assert.That(player.Roster.StartsIn, Is.InRange(1, wait), "counting down to its start");
            }

            Assert.That(fixture.Server.RoomCount(), Is.EqualTo(1));
            fixture.Beat(wait - 1);
            Room room = fixture.Room(players[0]);
            Assert.That(room.Phase, Is.EqualTo(Room.RoomPhase.Waiting), "it waits out its wait");
            fixture.Beat();
            Assert.That(room.Phase, Is.EqualTo(Room.RoomPhase.Playing), "then starts with nobody pressing Start");
            Assert.That(seats, Is.EqualTo(new List<int> { 0, 1, 2 }), "the players take the first seats, in order");
            for (int seat = 0; seat < room.Host!.Runner.Sim.Config.Seats; seat++)
            {
                Assert.That(room.IsBot(seat), Is.EqualTo(seat >= 3), "seat " + seat);
            }

            RoomClient late = fixture.ConnectClient("Late");
            fixture.Beat();
            late.QuickGame();
            fixture.Beat();
            Assert.That(late.State, Is.EqualTo(RoomClient.ClientState.Room));
            Assert.That(late.Roster!.Code, Is.Not.EqualTo(code), "a quick game on is not joined: a new one waits");
            Assert.That(late.Roster.Quick, Is.True);
        }

        /// <summary>A quick game that fills starts at once, its wait cut short.</summary>
        [Test]
        public void AFullQuickGameStartsAtOnce()
        {
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.PlayersPerRoom = 2));
            List<RoomClient> players = new List<RoomClient> { fixture.ConnectClient("Ada"), fixture.ConnectClient("Bea") };
            fixture.Beat();
            foreach (RoomClient player in players)
            {
                player.QuickGame();
            }

            fixture.Beat();
            Assert.That(fixture.Room(players[0]).Phase, Is.EqualTo(Room.RoomPhase.Playing), "full, it starts");
            Assert.That(players[1].Roster!.Code, Is.EqualTo(players[0].Roster!.Code));
            Assert.That(fixture.Logged("is a quick game"), Is.True);
        }

        /// <summary>
        /// A quick game where everyone watches has nobody to play: it waits again rather than
        /// start, and starts once someone plays.
        /// </summary>
        [Test]
        public void AQuickGameOfWatchersWaitsForAPlayer()
        {
            RoomFixtures fixture = new RoomFixtures();
            RoomClient watcher = fixture.ConnectClient("Ada");
            fixture.Beat();
            watcher.QuickGame();
            fixture.Beat();
            watcher.Watch(true);
            int wait = ServerRules.Beats(fixture.Rules.QuickWait);
            fixture.Beat(wait);
            Room room = fixture.Room(watcher);
            Assert.That(room.Phase, Is.EqualTo(Room.RoomPhase.Waiting), "nobody plays: nothing starts");
            Assert.That(watcher.Roster!.StartsIn, Is.InRange(wait - 1, wait), "it waits again, and says so");
            watcher.Watch(false);
            fixture.Beat(wait);
            Assert.That(room.Phase, Is.EqualTo(Room.RoomPhase.Playing));
        }
    }
}
