using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Match;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The census of how her sinkings go (the Rust game's ADR 0146, its bots::sink_variety and
    /// tests/sink_variety.rs): every one sinks her, and no one way takes over them.
    /// </summary>
    public class SinkVarietyTests
    {
        /// <summary>A few of the steamer's: each sinks her, classified, her wounds told.</summary>
        [Test]
        public void EverySinkingOfTheCensusSinksHer()
        {
            List<SinkVariety> found = SinkVariety.Census(TestData.Root, "steamer", null, new List<long> { 1, 2, 3, 4, 5, 6 });
            Assert.That(found.Count, Is.EqualTo(6));
            foreach (SinkVariety sinking in found)
            {
                Assert.That(sinking.How, Is.Not.EqualTo(SinkVariety.Way.Afloat), sinking.Line());
                Assert.That(sinking.Told, Is.Not.Empty, sinking.Line());
                Assert.That(sinking.GoneAt, Is.LessThan(double.PositiveInfinity), sinking.Line());
            }

            Assert.That(SinkVariety.TopShare(found), Is.InRange(1.0 / 6.0, 1.0));
        }

        /// <summary>
        /// The Titanic's 200 seeds: no one way of going down takes more than 40% of them, and she
        /// always sinks. Minutes of bakes, so run on asking (make census SHIP=titanic does the same).
        /// </summary>
        [Test]
        [Explicit("200 of the Titanic's bakes: make census")]
        public void NoOneWayTakesOverHerSinkings()
        {
            List<long> seeds = new List<long>();
            for (long seed = 1; seed <= 200; seed++)
            {
                seeds.Add(seed);
            }

            List<SinkVariety> found = SinkVariety.Census(TestData.Root, "titanic", null, seeds);
            Assert.That(SinkVariety.TopShare(found), Is.LessThanOrEqualTo(0.4));
            foreach (SinkVariety sinking in found)
            {
                Assert.That(sinking.How, Is.Not.EqualTo(SinkVariety.Way.Afloat), "she always sinks");
            }
        }
    }
}
