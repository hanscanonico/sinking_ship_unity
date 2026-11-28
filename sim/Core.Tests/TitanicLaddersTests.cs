using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_ladders.gd. The Titanic's boarding
    /// ladders (SH5): her well decks stand ten metres out of the sea, past any edge's
    /// climb_reach, so a body shoved over her rail there climbs back aboard up a ladder down
    /// her side — one each side of both wells — or not at all.
    /// Left out until their units are ported: test_a_swimmer_climbs_back_aboard_up_a_ladder
    /// (MatchSim) and test_a_swimming_bot_finds_the_ladder_along_her_side (MatchSim,
    /// MatchRunner, BotInputSource).
    /// </summary>
    public class TitanicLaddersTests
    {
        private static readonly string[] Wells = { "after well deck", "forward well deck" };

        private ShipLayout _layout = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Fleet().Layout("titanic")!;
        }

        /// <summary>
        /// Her ladder up to a well on her port side (z &lt; 0) when port, else on her starboard
        /// side; null when she has none there.
        /// </summary>
        private ShipLadder? Ladder(string well, bool port)
        {
            foreach (ShipLadder ladder in _layout.Ladders)
            {
                if (_layout.Platforms[ladder.Platform].Name == well && (ladder.From.Y < 0.0) == port)
                {
                    return ladder;
                }
            }

            return null;
        }

        [Test]
        public void EachWellDeckHasALadderDownEitherSide()
        {
            foreach (string well in Wells)
            {
                foreach (bool port in new[] { true, false })
                {
                    ShipLadder? ladder = Ladder(well, port);
                    Assert.That(ladder, Is.Not.Null, well + ", " + (port ? "port" : "starboard"));
                    if (ladder == null)
                    {
                        continue;
                    }

                    ShipPlatform deck = _layout.Platforms[ladder.Platform];
                    Assert.That(deck.EdgeHolds(ladder.From, ladder.To), Is.True, "along its deck's edge");
                    double side = port ? deck.Area.Position.Y : deck.Area.End.Y;
                    Assert.That(ladder.From.Y, Is.EqualTo(side), "down her side, not into a hole");
                }
            }

            Assert.That(_layout.Problems(_layout.MinSeats), Is.Empty, "she lints clean");
        }
    }
}
