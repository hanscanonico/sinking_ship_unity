using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>The bots deciding a beat ahead on a worker thread (BotsAhead; the Godot game's test_bots_ahead).</summary>
    public class BotsAheadTests
    {
        private static MatchRunner Runner(bool ahead, out BotsAhead? group)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchConfig config = new MatchChoices().WithSeed("1701").Config(rules)!;
            MatchSim sim = MatchSim.Create(config);
            BotProfile profile = BotProfile.ForTier(config.DataRoot, config.BotTier)!;
            List<InputSource> sources = BotInputSource.Fill(config, profile);
            group = null;
            if (ahead)
            {
                sources = BotsAhead.Of(sources, out BotsAhead made);
                group = made;
            }

            return new MatchRunner(sim, sources);
        }

        /// <summary>Nothing a bot decides changes, nor when: the match played with its bots deciding ahead is the match played without, digest for digest.</summary>
        [Test]
        public void DecidingAheadDecidesTheSame()
        {
            MatchRunner plain = Runner(false, out _);
            MatchRunner ahead = Runner(true, out BotsAhead? group);
            for (int step = 0; step < 3000; step++)
            {
                plain.Step();
                ahead.Step();
                Assert.That(ahead.Digest.Hex(), Is.EqualTo(plain.Digest.Hex()), "the same at tick " + plain.Tick());
            }

            group!.Finish();
            Assert.That(group.Beats, Is.GreaterThanOrEqualTo(2999), "every beat decided ahead");
        }
    }
}
