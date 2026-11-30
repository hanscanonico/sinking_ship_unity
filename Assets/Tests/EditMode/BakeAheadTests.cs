using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>A match's sinking made ahead on a worker thread (MatchLoop.MadeAhead) is the very match made where the scene loads: the same bake, only run elsewhere.</summary>
    public class BakeAheadTests
    {
        [Test]
        public void AMatchMadeOnAWorkerIsTheMatchMadeHere()
        {
            string data = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"));
            MatchChoices choices = new MatchChoices { Ship = "trawler" }.WithSeed("7");
            Task<MatchSim?> ahead = Task.Run(() => MatchLoop.MadeAhead(choices, data));
            MatchSim here = MatchSim.Create(choices.Config(MatchRules.Load(data))!);
            Assert.That(ahead.Wait(120000), Is.True, "made within two minutes");
            MatchSim? made = ahead.Result;
            Assert.That(made, Is.Not.Null);
            Assert.That(made!.Schedule.EndTick(), Is.EqualTo(here.Schedule.EndTick()), "the same sinking");
            Assert.That(SnapshotDigest.Quantized(made.Snapshot()), Is.EqualTo(SnapshotDigest.Quantized(here.Snapshot())), "the same match");
        }

        [Test]
        public void ChoicesWithAProblemMakeNothing()
        {
            string data = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"));
            Assert.That(MatchLoop.MadeAhead(new MatchChoices { Ship = "no_such_ship" }.WithSeed("7"), data), Is.Null);
        }
    }
}
