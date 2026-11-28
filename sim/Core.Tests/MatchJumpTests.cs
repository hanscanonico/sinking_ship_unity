using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_match_jump.gd: a match jumped to a moment
    /// of its sinking (MatchJump): a snapshot at that tick, live, every seat on footing the
    /// sea has not reached — and a match like any other from there, continued exactly from
    /// its own snapshot (D5). The Godot test plays the jumped match with bots; until they are
    /// ported (#12) its seats are scripted (ScriptedSeat).
    /// </summary>
    [Category("Long")]
    public class MatchJumpTests
    {
        /// <summary>A seed whose match sinks her slowly by the head (seed 9, gone in 43 minutes of physics).</summary>
        private const long Seed = 9;

        /// <summary>Physics seconds after the hit: well into her slow sinking, her bow low.</summary>
        private const double Phys = 1800.0;

        [Test]
        public void SeatsStandDryAtTheMomentJumpedTo()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), Seed);
            SinkSchedule schedule = config.Schedule();
            int tick = schedule.PhysicsTick(Phys);
            Assert.That(schedule.PhysicsAt(tick), Is.EqualTo(Phys).Within(1.0), "that moment, on her paced clock");
            Dictionary<string, object> snapshot = MatchJump.Snapshot(config, tick);
            Assert.That(snapshot["tick"], Is.EqualTo(tick));
            Assert.That(snapshot["phase"], Is.EqualTo((int)MatchState.MatchPhase.Live));
            MatchSim sim = MatchSim.FromSnapshot(snapshot, config);
            ShipPose pose = sim.Pose();
            Assert.That(Math.Abs(pose.TrimDeg), Is.GreaterThan(2.0), "she leans by then");
            int dry = 0;
            foreach (PlayerState player in sim.State.Seats)
            {
                Assert.That(player.Surface, Is.Not.EqualTo(Surfaces.None), "seat " + player.Seat + " stands on something");
                if (!sim.Surfaces.Wet(player.Pos, pose))
                {
                    dry += 1;
                }
            }

            Assert.That(dry, Is.EqualTo(config.Seats), "every seat out of the water");
        }

        [Test]
        public void AJumpedMatchContinuesExactly()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), Seed);
            int tick = config.Schedule().PhysicsTick(Phys);
            MatchSim jumped = MatchSim.FromSnapshot(MatchJump.Snapshot(config, tick), config);
            MatchRunner played = new MatchRunner(jumped, ScriptedSeat.Fill(config));
            Dictionary<string, object> start = played.Sim.Snapshot();
            played.Run(Ticks.Rate * 3);
            Dictionary<string, object> midway = played.Sim.Snapshot();
            played.Run(Ticks.Rate * 3);
            MatchSim resumed = MatchSim.FromSnapshot(midway, config);
            while (resumed.State.Tick < played.Sim.State.Tick)
            {
                InputFrame?[] row = new InputFrame?[config.Seats];
                for (int seat = 0; seat < config.Seats; seat++)
                {
                    row[seat] = played.InputLog.Frame(resumed.State.Tick, seat);
                }

                resumed.Step(row);
            }

            Assert.That(
                Snapshots.Differs(resumed.Snapshot(), played.Sim.Snapshot()), Is.EqualTo(""), "from its own snapshot, the same");
            Assert.That(start["tick"], Is.EqualTo(tick));
        }
    }
}
