using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>Her drawing's workers, begun as soon as her match is made (MatchView.BeginWorkers, #312).</summary>
    public class MatchViewTests
    {
        /// <summary>
        /// Begun on a match, her drawing's workers work out each piece of her; begun again on
        /// that match, nothing more is begun, so Start takes what MatchLoop began; begun on
        /// another, they are begun anew for it.
        /// </summary>
        [Test]
        public void HerDrawingsWorkersAreBegunOnceForHerMatch()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchSim sim = MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
            MatchSim other = MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
            GameObject node = new GameObject("Her view");
            try
            {
                MatchView view = node.AddComponent<MatchView>();
                Task begun = view.BeginWorkers(sim);
                Assert.That(view.BeginWorkers(sim), Is.SameAs(begun), "begun again on her match, nothing more is begun");
                Task anew = view.BeginWorkers(other);
                Assert.That(anew, Is.Not.SameAs(begun), "begun on another match, begun anew");
                Assert.That(Task.WhenAll(begun, anew).Wait(TimeSpan.FromMinutes(2)), Is.True, "her pieces worked out");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(node);
            }
        }
    }
}
