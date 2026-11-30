using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>Her decks soaked where the sea has been (DeckWetness): soaked at once, drying over DrySeconds, and only out on deck.</summary>
    public class DeckWetnessTests
    {
        private static MatchSim Sim()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
        }

        [Test]
        public void APatchDriesOverDrySeconds()
        {
            int dry = (int)(DeckWetness.DrySeconds * Ticks.Rate);
            Assert.That(DeckWetness.Level(-1, 100), Is.EqualTo(0), "never wet");
            Assert.That(DeckWetness.Level(100, 100), Is.EqualTo(DeckWetness.Levels), "soaked");
            Assert.That(DeckWetness.Level(100, 100 + (dry / 2)), Is.InRange(DeckWetness.Levels / 2, (DeckWetness.Levels / 2) + 1), "half dry");
            Assert.That(DeckWetness.Level(100, 100 + dry), Is.EqualTo(0), "dry");
            Assert.That(DeckWetness.Level(100, 100 + dry + 500), Is.EqualTo(0));
        }

        [Test]
        public void OnlyHerOpenDecksAreTracked()
        {
            MatchSim sim = Sim();
            DeckWetness wetness = new DeckWetness(sim.Config.Ship, sim.Schedule);
            Assert.That(wetness.Decks.Count, Is.GreaterThan(0), "she has open decks");
            Assert.That(wetness.Decks.Count, Is.LessThan(sim.Config.Ship.Platforms.Count), "and decks under her deckheads");
            Assert.That(wetness.Decks, Has.None.Matches<DeckWetness.Deck>(deck => deck.Platform.Name == "lower hold"), "a hold's floor is not out on deck");
        }

        [Test]
        public void HerSinkingSoaksHerDecks()
        {
            MatchSim sim = Sim();
            DeckWetness wetness = new DeckWetness(sim.Config.Ship, sim.Schedule);
            int soaked = 0;
            for (int tick = 1; tick <= sim.Schedule.EndTick() && soaked == 0; tick++)
            {
                if (!SinkingFx.Whole(sim.Schedule.PoseAt(tick)))
                {
                    break;
                }

                wetness.Step(tick);
                foreach (DeckWetness.Deck deck in wetness.Decks)
                {
                    foreach (byte level in deck.Shown)
                    {
                        soaked += level > 0 ? 1 : 0;
                    }
                }
            }

            Assert.That(soaked, Is.GreaterThan(0), "the sea comes over her decks");
            wetness.Clear();
            foreach (DeckWetness.Deck deck in wetness.Decks)
            {
                Assert.That(deck.Shown, Has.All.EqualTo((byte)0), "and a seek dries them all");
            }
        }
    }
}
