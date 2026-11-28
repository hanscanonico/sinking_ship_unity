using System;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_input_log.gd: the input log keeps every
    /// frame as received, packed: each comes back field for field, a frame that never came
    /// comes back as none, and a match replayed from it is the same match, digest for digest
    /// (D4). The Godot test's replayed match is the bots'; until they are ported (#12) its
    /// seats are scripted (ScriptedSeat).
    /// </summary>
    [Category("Long")]
    public class InputLogTests
    {
        private const long Seed = 1701;

        private static void Same(InputFrame? back, InputFrame given, string what)
        {
            Assert.That(back, Is.Not.Null, what);
            Assert.That(
                new[] { back!.Value.Seat, back.Value.Tick, back.Value.Move.X, back.Value.Move.Y, back.Value.Buttons, back.Value.LookYaw },
                Is.EqualTo(new[] { given.Seat, given.Tick, given.Move.X, given.Move.Y, given.Buttons, given.LookYaw }),
                what);
        }

        [Test]
        public void EveryFrameComesBackAsItCame()
        {
            MatchConfig config = TestData.Config(3, TestData.FixtureScenario("flat"), Seed);
            InputLog recorded = new InputLog(config, 40);

            // As received: a seat that sent nothing, and numbers a frame never validated.
            InputFrame?[] sent =
            {
                new InputFrame(0, 40, new Vec2i(127, -127), InputFrame.Shove | InputFrame.Jump | InputFrame.Grab, 65535),
                null,
                new InputFrame(5, 39, new Vec2i(-300, 900), 0xFF, -12),
            };
            recorded.Record(40, sent);
            recorded.Record(41, new InputFrame?[] { null, null, null });
            Assert.That(new[] { recorded.FirstTick, recorded.LastTick() }, Is.EqualTo(new[] { 40, 41 }));
            for (int seat = 0; seat < 3; seat++)
            {
                InputFrame? back = recorded.Frame(40, seat);
                if (sent[seat] == null)
                {
                    Assert.That(back, Is.Null, "seat " + seat + " sent nothing");
                    continue;
                }

                Same(back, sent[seat]!.Value, "seat " + seat);
            }

            Assert.That(recorded.Frame(41, 0), Is.Null, "a tick of no frames");
            Assert.That(recorded.Frame(42, 0), Is.Null, "a tick not yet stepped");
            Assert.That(recorded.Frame(39, 0), Is.Null, "a tick before the log");
            Assert.That(recorded.Frame(40, 3), Is.Null, "a seat the match does not have");
        }

        [Test]
        public void TheLogComesBackFromBytesFieldForField()
        {
            MatchConfig config = TestData.Config(3, TestData.FixtureScenario("flat"), Seed);
            InputLog recorded = new InputLog(config, 40);
            InputFrame?[] sent =
            {
                new InputFrame(0, 40, new Vec2i(127, -127), InputFrame.Shove | InputFrame.Jump, 65535),
                null,
                new InputFrame(2, 40, new Vec2i(-3, 9), 0xFF, -12),
            };
            recorded.Record(40, sent);
            recorded.Record(41, new InputFrame?[] { null, null, null });
            InputLog? back = InputLog.FromBytes(recorded.ToBytes());
            Assert.That(back, Is.Not.Null);
            Assert.That(back!.MatchSeed, Is.EqualTo(Seed), "the header");
            Assert.That(back.Seats, Is.EqualTo(3), "the header");
            Assert.That(back.DataHash, Is.EqualTo(config.DataHash()), "the header");
            Assert.That(new[] { back.FirstTick, back.LastTick() }, Is.EqualTo(new[] { 40, 41 }), "the header");
            foreach (int tick in new[] { 40, 41 })
            {
                for (int seat = 0; seat < 3; seat++)
                {
                    InputFrame? came = recorded.Frame(tick, seat);
                    InputFrame? read = back.Frame(tick, seat);
                    if (came == null)
                    {
                        Assert.That(read, Is.Null, "tick " + tick + " seat " + seat + " sent nothing");
                        continue;
                    }

                    Same(read, came.Value, "tick " + tick + " seat " + seat);
                }
            }

            byte[] cut = new byte[20];
            Array.Copy(recorded.ToBytes(), cut, 20);
            Assert.That(InputLog.FromBytes(cut), Is.Null, "a log cut short");
        }

        [Test]
        public void AMatchReplayedFromItsLogIsTheSameMatch()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), Seed);
            MatchRunner played = new MatchRunner(MatchSim.Create(config), ScriptedSeat.Fill(config));
            played.Run(30 * Ticks.Rate);
            MatchRunner replay = new MatchRunner(MatchSim.Create(config), played.InputLog.ReplaySources());
            replay.Run(30 * Ticks.Rate);
            Assert.That(replay.Digest.Hex(), Is.EqualTo(played.Digest.Hex()), "digest for digest");
        }
    }
}
