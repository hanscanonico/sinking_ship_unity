using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The sim's own, of no Godot test: a pose the schedule makes (PoseAt) hands on the last
    /// pose's flows, failures and doors while they hold the same to the bit, makes them afresh
    /// when they differ, and never changes one it has handed out — so every pose holds what a
    /// schedule of its own, asked that tick alone, makes. Over the weak hull's match, whose
    /// bulkheads give way and which breaks in two (TestData.BreakingSchedule).
    /// </summary>
    public class SharedPosesTests
    {
        private static ShipLayout Weak()
        {
            return TestData.Fleet().Layout("steamer_weak")!;
        }

        /// <summary>
        /// Every tick from just before her hit through her first minute, then every seventh to
        /// past her end.
        /// </summary>
        private static List<int> Walk(SinkSchedule schedule)
        {
            List<int> ticks = new List<int>();
            int hit = schedule.HitTick();
            for (int tick = hit - 2; tick < schedule.EndTick() + Ticks.Rate; tick += tick < hit + (60 * Ticks.Rate) ? 1 : 7)
            {
                ticks.Add(tick);
            }

            return ticks;
        }

        /// <summary>
        /// What a pose holds of what it may share, to the bit and in its order: its flows, what
        /// has failed, its doors' shares shut, and its pieces' own.
        /// </summary>
        private static string Held(ShipPose pose)
        {
            StringBuilder text = new StringBuilder();
            foreach (double flow in pose.Flows)
            {
                text.Append(BitConverter.DoubleToInt64Bits(flow)).Append(' ');
            }

            text.Append('|');
            foreach (KeyValuePair<string, int> failed in pose.Opened)
            {
                text.Append(failed.Key).Append('=').Append(failed.Value).Append(' ');
            }

            text.Append('|');
            foreach (KeyValuePair<string, double> door in pose.DoorsShut)
            {
                text.Append(door.Key).Append('=').Append(BitConverter.DoubleToInt64Bits(door.Value)).Append(' ');
            }

            foreach (ShipPose piece in pose.Pieces)
            {
                if (!ReferenceEquals(piece, pose))
                {
                    text.Append("|piece ").Append(Held(piece));
                }
            }

            return text.ToString();
        }

        [Test]
        public void APoseHoldsWhatItsTickAloneMakesWhateverWasAskedBefore()
        {
            // Asked tick by tick and then from her end back, every pose holds the same to the bit
            // as one asked alone of a schedule of its own; and a pose kept from early on — her
            // doors still swinging, nothing failed — still holds what it was handed.
            ShipLayout layout = Weak();
            SinkSchedule forward = TestData.BreakingSchedule(layout);
            List<int> ticks = Walk(forward);
            Dictionary<int, string> held = new Dictionary<int, string>();
            int hit = forward.HitTick();
            ShipPose early = forward.PoseAt(hit + Ticks.Rate);
            string earlyHeld = Held(early);
            Assert.That(early.DoorsShut, Is.Not.Empty, "her doors swinging");
            int failedAt = -1;
            foreach (int tick in ticks)
            {
                ShipPose pose = forward.PoseAt(tick);
                held[tick] = Held(pose);
                failedAt = failedAt == -1 && pose.Opened.Count > 0 ? tick : failedAt;
            }

            Assert.That(failedAt, Is.GreaterThan(hit), "something of hers gives way");
            Assert.That(Held(early), Is.EqualTo(earlyHeld), "the early pose kept holds what it was handed");
            SinkSchedule backward = TestData.BreakingSchedule(layout);
            for (int at = ticks.Count - 1; at >= 0; at--)
            {
                Assert.That(Held(backward.PoseAt(ticks[at])), Is.EqualTo(held[ticks[at]]), "tick " + ticks[at] + " asked from her end back");
            }

            int failed = ticks.IndexOf(failedAt);
            foreach (int tick in new[] { ticks[1], ticks[2], ticks[3], ticks[Ticks.Rate], ticks[failed - 1], failedAt, ticks[ticks.Count / 2], ticks[ticks.Count - 1] })
            {
                Assert.That(Held(TestData.BreakingSchedule(layout).PoseAt(tick)), Is.EqualTo(held[tick]), "tick " + tick + " asked alone");
            }
        }

        [Test]
        public void APoseSharesWhatHoldsTheSameAndMakesAfreshWhatChanged()
        {
            // Two ticks between the same two kept states share one stretch of flows; her doors
            // swinging, each tick's are its own, and once all are shut one is handed on to her
            // end; what has failed is handed on until more gives way.
            ShipLayout layout = Weak();
            SinkSchedule schedule = TestData.BreakingSchedule(layout);
            SinkTimeline timeline = schedule.Timeline()!;
            int hit = schedule.HitTick();
            int sharedFlows = 0;
            int ownFlows = 0;
            ShipPose before = schedule.PoseAt(hit + 1);
            for (int tick = hit + 2; tick < hit + (60 * Ticks.Rate); tick++)
            {
                ShipPose pose = schedule.PoseAt(tick);
                int frame = timeline.FrameAt(schedule.PhysicsAt(tick));
                int last = timeline.FrameAt(schedule.PhysicsAt(tick - 1));
                bool sameRow = Math.Min(frame + 1, timeline.Count() - 1) == Math.Min(last + 1, timeline.Count() - 1);
                Assert.That(ReferenceEquals(pose.Flows, before.Flows), Is.EqualTo(sameRow), "tick " + tick + ": flows shared just while read off the same row");
                sharedFlows += sameRow ? 1 : 0;
                ownFlows += sameRow ? 0 : 1;
                before = pose;
            }

            Assert.That(sharedFlows, Is.GreaterThan(0), "ticks reading one kept state");
            Assert.That(ownFlows, Is.GreaterThan(0), "and ticks reading the next");
            ShipPose swinging = schedule.PoseAt(hit + Ticks.Rate);
            ShipPose swung = schedule.PoseAt(hit + Ticks.Rate + 1);
            Assert.That(ReferenceEquals(swinging.DoorsShut, swung.DoorsShut), Is.False, "her doors swinging, each tick's own");
            Assert.That(swung.DoorsShut, Is.Not.EqualTo(swinging.DoorsShut), "and so they differ");
            int end = schedule.EndTick();
            ShipPose shut = schedule.PoseAt(end - 1);
            Assert.That(shut.DoorsShut.Values, Is.All.EqualTo(1.0), "every door shut by her end");
            Assert.That(ReferenceEquals(schedule.PoseAt(end).DoorsShut, shut.DoorsShut), Is.True, "one handed on once all are shut");
            int failures = -1;
            ShipPose? failing = null;
            for (int tick = hit; tick < end && failing == null; tick += 7)
            {
                ShipPose pose = schedule.PoseAt(tick);
                if (failures != -1 && pose.Opened.Count > failures)
                {
                    failing = pose;
                }

                failures = pose.Opened.Count;
            }

            Assert.That(failing, Is.Not.Null, "more of her gives way");
            Assert.That(
                ReferenceEquals(schedule.PoseAt(end).Opened, schedule.PoseAt(end + 1).Opened), Is.True, "what has failed handed on");
        }
    }
}
