using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_replay_timeline.gd: a replay timeline
    /// sought to a tick stands exactly where stepping straight to it stands (D5), steps on
    /// from there with the match's own events, and clamps to the replay (R2, #210). The
    /// keyframe interval is the replay data's, not a constant. The Godot tests' matches are
    /// the bots'; until they are ported (#12) their seats are scripted (ScriptedSeat).
    /// </summary>
    [Category("Long")]
    public class ReplayTimelineTests
    {
        private const int PlayedSeconds = 25;

        /// <summary>A tick in the countdown, one in play, and the end.</summary>
        private static readonly int[] Sought = { 45, 400, PlayedSeconds * Ticks.Rate };

        private static readonly Lazy<(ReplayFile File, MatchRules Rules)> Recorded =
            new Lazy<(ReplayFile File, MatchRules Rules)>(
                () =>
                {
                    MatchRules rules = TestData.MatchRules();
                    MatchChoices chosen = new MatchChoices();
                    chosen.SeedText = "1701";
                    MatchConfig config = chosen.Config(rules)!;
                    MatchRunner played = new MatchRunner(MatchSim.Create(config), ScriptedSeat.Fill(config));
                    played.Run(PlayedSeconds * Ticks.Rate);
                    return (ReplayFile.Record(chosen, played.InputLog, 1_760_000_000, rules), rules);
                });

        private static ReplayTimeline Timeline()
        {
            (ReplayFile file, MatchRules rules) = Recorded.Value;
            return new ReplayTimeline(file, ReplayRules.LoadDefault(TestData.Root), file.Config(rules)!);
        }

        private static List<SimEvent> SteppedTo(ReplayTimeline timeline, int to)
        {
            List<SimEvent> events = new List<SimEvent>();
            while (timeline.Tick() < to)
            {
                events.AddRange(timeline.Step());
            }

            return events;
        }

        private static List<Dictionary<string, object>> Dicts(List<SimEvent> events)
        {
            List<Dictionary<string, object>> dicts = new List<Dictionary<string, object>>();
            foreach (SimEvent simEvent in events)
            {
                dicts.Add(simEvent.ToDict());
            }

            return dicts;
        }

        [Test]
        public void TheKeyframeIntervalIsTheReplayData()
        {
            Assert.That(ReplayRules.LoadDefault(TestData.Root).KeyframeEvery, Is.GreaterThan(0));
        }

        [Test]
        public void SoughtBackFromTheEndItStandsWhereSteppingStraightStands()
        {
            ReplayTimeline straight = Timeline();
            ReplayTimeline sought = Timeline();
            sought.Seek(sought.LastTick());
            Assert.That(sought.AtEnd(), Is.True, "at the end");
            foreach (int to in Sought)
            {
                SteppedTo(straight, to);
                sought.Seek(to);
                Assert.That(sought.Tick(), Is.EqualTo(to), "at " + to);
                Assert.That(
                    SnapshotDigest.Quantized(sought.Snapshot()),
                    Is.EqualTo(SnapshotDigest.Quantized(straight.Snapshot())),
                    "digest at " + to);
                Assert.That(
                    Snapshots.Differs(sought.Snapshot(), straight.Snapshot()), Is.EqualTo(""), "snapshot at " + to);
            }
        }

        [Test]
        public void SoughtBackItStepsOnWithTheMatchsOwnEvents()
        {
            ReplayTimeline timeline = Timeline();
            int from = Sought[1];
            SteppedTo(timeline, from);
            List<Dictionary<string, object>> firstTime = Dicts(SteppedTo(timeline, from + (2 * Ticks.Rate)));
            timeline.Seek(from);
            List<Dictionary<string, object>> again = Dicts(SteppedTo(timeline, from + (2 * Ticks.Rate)));
            Assert.That(again.Count, Is.EqualTo(firstTime.Count), "the same events again");
            for (int index = 0; index < again.Count; index++)
            {
                Assert.That(Snapshots.Differs(again[index], firstTime[index]), Is.EqualTo(""), "the same events again");
            }

            timeline.Seek(0);
            Assert.That(Dicts(SteppedTo(timeline, from)).Count > 0, Is.True, "events from the start");
        }

        [Test]
        public void ALogRunningPastTheMatchsEndStopsWhereTheMatchDid()
        {
            // A two-seat fast match to its end, its log padded with frames after it ended — a
            // file no recorder writes, but one a seek must not hang on.
            MatchRules rules = TestData.MatchRules();
            MatchChoices chosen = new MatchChoices();
            chosen.SeedText = "7";
            chosen.Seats = 2;
            chosen.Fast = true;
            MatchConfig config = chosen.Config(rules)!;
            MatchRunner played = new MatchRunner(MatchSim.Create(config), ScriptedSeat.Fill(config));
            played.Run(20 * 60 * Ticks.Rate);
            Assert.That(played.IsOver(), Is.True, "the match ended");
            int endedAt = played.Tick();
            for (int tick = endedAt; tick < endedAt + (2 * Ticks.Rate); tick++)
            {
                played.InputLog.Record(tick, new InputFrame?[] { null, null });
            }

            ReplayFile file = ReplayFile.Record(chosen, played.InputLog, 1_760_000_000, rules);
            ReplayTimeline timeline = new ReplayTimeline(file, ReplayRules.LoadDefault(TestData.Root), file.Config(rules)!);
            timeline.Seek(timeline.LastTick());
            Assert.That(timeline.AtEnd(), Is.True, "at its end");
            Assert.That(timeline.Tick(), Is.EqualTo(endedAt), "where the match ended, not where the log does");
            Assert.That(timeline.Step(), Is.Empty, "nothing more to step");
        }

        [Test]
        public void SeekingPastEitherEndClamps()
        {
            ReplayTimeline timeline = Timeline();
            timeline.Seek(timeline.LastTick() + 500);
            Assert.That(timeline.Tick(), Is.EqualTo(timeline.LastTick()), "no further than the end");
            Assert.That(timeline.Step(), Is.Empty, "nothing to step at the end");
            timeline.Seek(-50);
            Assert.That(timeline.Tick(), Is.EqualTo(timeline.FirstTick()), "no earlier than the start");
        }
    }
}
