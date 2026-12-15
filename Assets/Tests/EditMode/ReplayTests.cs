using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The replays around the sim's (ReplayStore, ReplayEyes, ReplayPlate): a match recorded and
    /// kept on disk, listed newest first and pruned to the newest so many, read back and played
    /// to the same snapshot; the eyes it is seen through; and the words of its plate.
    /// </summary>
    public class ReplayTests
    {
        private const int Played = 150;

        private string _folder = string.Empty;

        [SetUp]
        public void MakeFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "replay-tests-" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void DropFolder()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        private static MatchRules Rules()
        {
            return MatchRules.Load(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data"));
        }

        /// <summary>A bots' match of the data's ship on a seed, played so many ticks.</summary>
        private static (MatchChoices Chosen, MatchRunner Runner) Match(MatchRules rules, string seed)
        {
            MatchChoices chosen = new MatchChoices().WithSeed(seed);
            chosen.Watch = true;
            MatchConfig config = chosen.Config(rules)!;
            MatchRunner runner = new MatchRunner(
                MatchSim.Create(config),
                BotInputSource.Fill(config, BotProfile.ForTier(config.DataRoot, config.BotTier)!));
            runner.Run(Played);
            return (chosen, runner);
        }

        [Test]
        public void AMatchIsKeptAndPlaysBackToTheSameSnapshot()
        {
            MatchRules rules = Rules();
            (MatchChoices chosen, MatchRunner runner) = Match(rules, "1701");
            ReplayFile recorded = ReplayStore.Record(chosen, runner, rules);
            Assert.That(recorded.Playable(rules), Is.True, ReplayListing.Reason(recorded, rules));
            ReplayStore store = new ReplayStore(_folder);
            string path = store.Save(recorded, 20);
            Assert.That(File.Exists(path), Is.True);
            Assert.That(store.List(), Is.EqualTo(new List<string> { path }));

            ReplayFile read = store.Load(path)!;
            Assert.That(read, Is.Not.Null);
            Assert.That(read.MatchSeed, Is.EqualTo(1701));
            ReplayTimeline timeline = new ReplayTimeline(read, ReplayRules.LoadDefault(rules.DataRoot), read.Config(rules)!);
            while (!timeline.AtEnd())
            {
                timeline.Step();
            }

            Assert.That(timeline.Tick(), Is.EqualTo(runner.Tick()), "played to where the match stood");
            Assert.That(timeline.Runner().Digest.Hex(), Is.EqualTo(runner.Digest.Hex()), "the same match, tick for tick");

            timeline.Seek(40);
            Assert.That(timeline.Tick(), Is.EqualTo(40), "sought back");
            Assert.That(timeline.Runner().Sim, Is.SameAs(timeline.Sim()), "on the same sim");
        }

        [Test]
        public void TheStoreKeepsTheNewestSoManyAndForgetsWhatIsNoReplay()
        {
            MatchRules rules = Rules();
            (MatchChoices chosen, MatchRunner runner) = Match(rules, "7");
            ReplayFile recorded = ReplayStore.Record(chosen, runner, rules);
            ReplayStore store = new ReplayStore(_folder);
            Directory.CreateDirectory(_folder);
            foreach (string old in new[] { "2020-01-01_10-00-00_steamer_1", "2021-01-01_10-00-00_steamer_2", "2022-01-01_10-00-00_steamer_3" })
            {
                File.WriteAllBytes(Path.Combine(_folder, old + ReplayStore.Extension), recorded.ToBytes());
            }

            string saved = store.Save(recorded, 2);
            List<string> kept = store.List();
            Assert.That(kept.Count, Is.EqualTo(2), "pruned to the newest two");
            Assert.That(kept[0], Is.EqualTo(saved), "newest first");
            Assert.That(Path.GetFileName(kept[1]), Does.StartWith("2022-"));

            string junk = Path.Combine(_folder, "2023-01-01_10-00-00_steamer_4" + ReplayStore.Extension);
            File.WriteAllBytes(junk, new byte[] { 1, 2, 3 });
            Assert.That(store.Load(junk), Is.Null, "bytes that are no replay");
            Assert.That(ReplayListing.Reason(null, rules), Is.Not.Empty, "listed with a reason");
            Assert.That(store.Delete(junk), Is.True);
            Assert.That(store.List().Contains(junk), Is.False);
            Assert.That(new ReplayStore(Path.Combine(_folder, "none")).List(), Is.Empty, "no folder, nothing kept");
        }

        [Test]
        public void TheEyesAreTheChosenSeatsWhileItIsIn()
        {
            MatchStats stats = new MatchStats(4, 0);
            ReplayEyes eyes = new ReplayEyes(0, stats);
            Dictionary<string, object> snapshot = Seats(false, false, false, false);
            Assert.That(eyes.Target(snapshot), Is.EqualTo(0));
            eyes.Cycle(snapshot, 1);
            Assert.That(eyes.Target(snapshot), Is.EqualTo(1), "cycled while the chosen seat is in, too");
            eyes.Cycle(snapshot, -1);
            eyes.Cycle(snapshot, -1);
            Assert.That(eyes.Target(snapshot), Is.EqualTo(3), "round the seats still in");

            Dictionary<string, object> later = Seats(false, true, true, true);
            Assert.That(eyes.Target(later), Is.EqualTo(0), "once out, a seat still in");
            Assert.That(eyes.Target(snapshot), Is.EqualTo(3), "sought back, the chosen seat's again");
            Assert.That(eyes.Target(Seats(true, true, true, true)), Is.EqualTo(-1), "nobody in");
        }

        [Test]
        public void ThePlateSaysWhereTheReplayStands()
        {
            Assert.That(ReplayPlate.SpeedText(1.0), Is.EqualTo("1×"));
            Assert.That(ReplayPlate.SpeedText(0.25), Is.EqualTo("0.25×"));
            Assert.That(ReplayPlate.ClockText(30 * 75, 30 * 300), Is.EqualTo(MatchTranscript.Clock(2250) + " / " + MatchTranscript.Clock(9000)));
            Assert.That(ReplayPlate.SeatText(-1, false), Is.Empty);
            Assert.That(ReplayPlate.SeatText(3, false), Does.StartWith("T"), "a line of its own");
            Assert.That(ReplayPlate.SeatText(0, false), Is.EqualTo("Through your own eyes"));
            Assert.That(ReplayPlate.SeatText(0, true), Is.EqualTo("Through Bot 1's eyes"), "nobody played it");
            Assert.That(ReplaysMenu.When(0), Does.Contain("1970"));
        }

        [Test]
        public void ThePlatesPaceButtonStepsFasterThenBackToItsOwnPace()
        {
            ReplayClock clock = new ReplayClock(new[] { 0.25, 0.5, 1.0, 2.0, 4.0 });
            List<double> paces = new List<double>();
            for (int press = 0; press < 4; press++)
            {
                ReplayPlate.StepPace(clock);
                paces.Add(clock.Speed());
            }

            Assert.That(paces, Is.EqualTo(new[] { 2.0, 4.0, 1.0, 2.0 }));
            clock.SpeedDown();
            clock.SpeedDown();
            Assert.That(clock.Speed(), Is.EqualTo(0.5));
            ReplayPlate.StepPace(clock);
            Assert.That(clock.Speed(), Is.EqualTo(1.0), "slowed by the keys, the button goes on up from there");
            ReplayPlate.StepPace(null);
        }

        private static Dictionary<string, object> Seats(params bool[] outs)
        {
            List<Dictionary<string, object>> seats = new List<Dictionary<string, object>>();
            for (int seat = 0; seat < outs.Length; seat++)
            {
                seats.Add(new Dictionary<string, object> { { "seat", seat }, { "out", outs[seat] } });
            }

            return new Dictionary<string, object> { { "seats", seats } };
        }
    }
}
