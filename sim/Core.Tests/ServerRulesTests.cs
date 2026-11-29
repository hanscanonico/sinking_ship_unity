using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_server_rules.gd. A server's limits (SH12, R9)
    /// are checked before it listens: the shipped ones hold, and a silence too short for a
    /// ping's round trip, or a load shorter than the silence, is refused.
    /// </summary>
    public class ServerRulesTests
    {
        /// <summary>RoomFixtures.rules_with: a server's rules as shipped, but for what a change sets.</summary>
        public static ServerRules RulesWith(Action<ServerRules> change)
        {
            ServerRules changed = ServerRules.LoadDefault(TestData.Root).Copy();
            change(changed);
            return changed;
        }

        [Test]
        public void TheShippedRulesHaveNoProblems()
        {
            Assert.That(ServerRules.LoadDefault(TestData.Root).Problems(), Is.Empty);
            Assert.That(NetRules.LoadDefault(TestData.Root).Problems(), Is.Empty, "nor the net rules");
        }

        /// <summary>
        /// A healthy client in a waiting room is heard only through its pongs, at most a
        /// ping_interval apart plus the round trip: silence_timeout must outlast two pings and
        /// a second more.
        /// </summary>
        [Test]
        public void SilenceOutlastsTwoPingsAndASecond()
        {
            foreach (double silence in new[] { 1.1, 2.0, 2.9 })
            {
                ServerRules refused = RulesWith(rules =>
                {
                    rules.PingInterval = 1.0;
                    rules.SilenceTimeout = silence;
                });
                Assert.That(Names(refused.Problems(), "silence_timeout"), Is.True, silence + " s is refused");
            }

            ServerRules rules = RulesWith(changed =>
            {
                changed.PingInterval = 1.0;
                changed.SilenceTimeout = 3.0;
            });
            Assert.That(rules.Problems(), Is.Empty, "3 s is enough");
        }

        /// <summary>
        /// A player loading its match is a player in a room too: load_timeout never gives it
        /// less than silence_timeout.
        /// </summary>
        [Test]
        public void LoadingIsGivenAtLeastTheSilence()
        {
            ServerRules rules = RulesWith(changed =>
            {
                changed.SilenceTimeout = 10.0;
                changed.LoadTimeout = 9.0;
            });
            Assert.That(Names(rules.Problems(), "load_timeout"), Is.True, "less than the silence is refused");
            rules = RulesWith(changed =>
            {
                changed.SilenceTimeout = 10.0;
                changed.LoadTimeout = 10.0;
            });
            Assert.That(rules.Problems(), Is.Empty, "as long is enough");
        }

        private static bool Names(List<string> problems, string field)
        {
            foreach (string problem in problems)
            {
                if (problem.Contains(field))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
