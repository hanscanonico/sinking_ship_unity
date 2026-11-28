using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_battle_royale_digests.gd: the battle royale
    /// must not change while other goals join it (#60–#62): a fixed set of bots-only matches
    /// under the default data's goal, struck by the fast explicit hit, played to a fixed stop
    /// — seed 1 past its end — keep the digests recorded. Recorded once for every platform, as the
    /// golden match is (R6, Goldens):
    ///   sim/Core.Tests/Golden/battle_royale.txt, one "seed stop digest" line per
    ///   match, written by tools/goldens.py.
    /// The digests are this build's own, never Godot's.
    /// </summary>
    [Category("Matches")]
    public class BattleRoyaleDigestsTests
    {
        private const int Seats = 8;

        /// <summary>Seed and stop, in seconds of match time: seed 1 ends at 1:46 in the Godot game.</summary>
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
        public void BattleRoyaleDigestsAreUnchanged()
        {
            List<string> played = new List<string>();
            foreach ((long seed, double stop) in Matches)
            {
                played.Add(Digest(seed, stop));
            }

            Goldens.Check("battle_royale", string.Join("\n", played) + "\n", "battle royale digests");
        }
    }
}
