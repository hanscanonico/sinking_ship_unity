using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_ladders.gd. The Titanic's boarding
    /// ladders (SH5): her well decks stand ten metres out of the sea, past any edge's
    /// climb_reach, so a body shoved over her rail there climbs back aboard up a ladder down
    /// her side — one each side of both wells — or not at all.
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

        [Test]
        [Category("Bots")]
        public void ASwimmingBotFindsTheLadderAlongHerSide()
        {
            // Four metres forward of the after well's starboard ladder, where seat 0 came to
            // rest after its fall in seed 3's match: a bot swims to it and climbs.
            ShipLadder? ladder = Ladder("after well deck", false);
            Assert.That(ladder, Is.Not.Null, "the ladder");
            MatchConfig config = TestData.Config(2, TestData.Calm(), 3, _layout);
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 1, new Vec3(82.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(ladder!.From.X + 4.0, 0.0, ladder.From.Y + 1.5).Held());
            List<InputSource> sources = new List<InputSource> { new BotInputSource(0, TestData.Bot(), config), new InputSource() };
            List<SimEvent> events = new MatchRunner(sim, sources).Run(Ticks.FromSeconds(config.Rules.ColdMeter + 10.0));
            PlayerState bot = sim.State.Seats[0];
            Assert.That(bot.IsOut(), Is.False, "the cold did not take it");
            List<SimEvent> climbed = events.FindAll(found => found.Kind == SimEvent.EventKind.ClimbedOut);
            Assert.That(climbed.Count, Is.EqualTo(1), "it climbed out once");
            if (climbed.Count != 0)
            {
                Assert.That(TestData.NameOf(_layout, climbed[0].Surface), Is.EqualTo("after well deck"), "up the ladder");
            }
        }

        /// <summary>
        /// A two-seat match on her, held level at her freeboard: seat 1 standing on the
        /// forward well deck, out of the way.
        /// </summary>
        private MatchSim Sim()
        {
            MatchSim sim = Sims.Sim(2, TestData.Calm(), _layout);
            Sims.Place(sim, 1, new Vec3(82.0, 0.0, 0.0));
            return sim;
        }

        [Test]
        [Category("Long")]
        public void ASwimmerClimbsBackAboardUpALadder()
        {
            // Over the after well deck's port rail, where a body shoved over her side comes
            // down, ten metres under the deck: up the ladder, before the cold takes it.
            BrawlRules rules = TestData.Rules();
            ShipLadder? ladder = Ladder("after well deck", true);
            Assert.That(ladder, Is.Not.Null, "the ladder");
            if (ladder == null)
            {
                return;
            }

            MatchSim sim = Sim();
            Vec2 middle = ((ladder.From + ladder.To) * 0.5).Held();
            Sims.Swim(sim, 0, new Vec3(middle.X, 0.0, middle.Y - rules.BodyRadius - 0.2));
            PlayerState swimmer = sim.State.Seats[0];
            InputFrame starboard = Sims.Frame(0, new Vec2(0.0, 1.0));
            List<SimEvent> climbed = new List<SimEvent>();
            int ticks = Ticks.FromSeconds(rules.ColdMeter + 10.0);
            for (int tick = 0; tick < ticks; tick++)
            {
                foreach (SimEvent simEvent in Sims.Step(sim, starboard))
                {
                    if (simEvent.Kind == SimEvent.EventKind.ClimbedOut)
                    {
                        climbed.Add(simEvent);
                    }
                }

                if (climbed.Count != 0 || swimmer.IsOut())
                {
                    break;
                }
            }

            Assert.That(swimmer.IsOut(), Is.False, "the cold did not take it");
            Assert.That(climbed.Count, Is.EqualTo(1), "it climbed out");
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(TestData.NameOf(_layout, swimmer.Surface), Is.EqualTo("after well deck"), "up the ladder");
            Assert.That(swimmer.Pos.Y, Is.EqualTo(0.0), "standing on the deck");
        }
    }
}
