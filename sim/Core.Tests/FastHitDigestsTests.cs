using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_battle_royale_digests.gd, its matches played
    /// for survival since the battle royale went: a fixed set of bots-only matches on the
    /// default data, struck by the fast explicit hit, played to a fixed stop keep the digests
    /// recorded. Recorded once for every platform, as the golden match is (R6, Goldens):
    ///   sim/Core.Tests/Golden/fast_hit_digests.txt, one "seed stop digest" line per
    ///   match, written by make goldens.
    /// The digests are this build's own, never Godot's.
    /// </summary>
    [Category("Matches")]
    public class FastHitDigestsTests
    {
        private const int Seats = 8;

        /// <summary>Seed and stop, in seconds of match time: seed 1's battle royale ended at 1:46 in the Godot game.</summary>
        private static readonly (long Seed, double Stop)[] Matches = { (1, 120.0), (2, 30.0), (3, 30.0) };

        private static string Digest(long seed, double stop)
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), seed, Seats);
            SinkScenario struck = config.Scenario.Copy();
            struck.ExplicitHit = TestData.Hit("fast");
            config.Scenario = struck;
            MatchRunner runner = TestData.BotsOnly(config);
            runner.Run(Ticks.FromSeconds(stop));
            return seed.ToString(CultureInfo.InvariantCulture) + " "
                + ((int)stop).ToString(CultureInfo.InvariantCulture) + " " + runner.Digest.Hex();
        }

        [Test]
        [Category("Golden")]
        public void FastHitDigestsAreUnchanged()
        {
            List<string> played = new List<string>();
            foreach ((long seed, double stop) in Matches)
            {
                played.Add(Digest(seed, stop));
            }

            Goldens.Check("fast_hit_digests", string.Join("\n", played) + "\n", "fast hit digests");
        }
    }
}
