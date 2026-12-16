using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The Titanic's lights once a wound reaches her generators. Her emergency sets were guessed
    /// at a minute when the night's hit never reached them; once her wounds came from many
    /// causes (the Rust game's ADR 0146) a hit abaft her boiler rooms stopped her generators
    /// seconds after it and left every room of her dark for the rest of the match. They last the
    /// fleet's half hour.
    /// </summary>
    [Category("Slow")]
    public class TitanicPowerTests
    {
        /// <summary>Seconds of her sinking her decks stay lit on her emergency sets at least, once her generators stop.</summary>
        private const double LitFor = 600.0;

        /// <summary>
        /// Seeds whose wound drowns her generators within a minute of the hit: 898326806 struck
        /// on her port quarter over her electric room, 4 the same side further aft.
        /// </summary>
        [TestCase(898326806L)]
        [TestCase(4L)]
        public void HerDecksStayLitLongAfterHerGeneratorsStop(long seed)
        {
            Fleet fleet = new Fleet(TestData.Root);
            ShipLayout layout = fleet.Layout("titanic")!;
            SinkScenario scenario = fleet.Scenario("titanic")!;
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            MustSink.Choice choice = MustSink.Choose(layout.Structure!, scenario, SeedStreams.Derive(seed, "sink"), sea);

            double stopped = When(choice.Timeline!, SinkTimeline.EventKind.PowerLost);
            double dark = When(choice.Timeline!, SinkTimeline.EventKind.LightsOut);
            Assert.That(stopped, Is.GreaterThan(0.0).And.LessThan(300.0), "her generators stop early on this seed");
            Assert.That(dark < 0.0 || dark - stopped >= LitFor, Is.True, "lights out " + dark + " s, her generators stopped at " + stopped + " s");
        }

        private static double When(SinkTimeline timeline, SinkTimeline.EventKind kind)
        {
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Kind == kind)
                {
                    return happened.Seconds;
                }
            }

            return -1.0;
        }
    }
}
