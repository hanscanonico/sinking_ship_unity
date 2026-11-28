using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_ticks.gd, test for test
    /// (SecondsConvertOnceRoundingHalfAway), with the port's own of Ticks beside it.
    /// </summary>
    public class TicksTests
    {
        [Test]
        public void SecondsConvertOnceRoundingHalfAway()
        {
            Assert.That(Ticks.FromSeconds(0.25), Is.EqualTo(8), "7.5 ticks rounds up");
            Assert.That(Ticks.FromSeconds(-0.25), Is.EqualTo(-8), "-7.5 ticks rounds down");
            Assert.That(Ticks.FromSeconds(0.75), Is.EqualTo(23));
            Assert.That(Ticks.FromSeconds(0.0), Is.EqualTo(0));
            Assert.That(Ticks.FromSeconds(0.10), Is.EqualTo(3), "a shove's windup");
            Assert.That(Ticks.FromSeconds(0.27), Is.EqualTo(8), "a shove's recovery");
            Assert.That(Ticks.FromSeconds(0.40), Is.EqualTo(12), "a stagger");

            // Once per match: the sim converts when it is created, not every time it reads.
            MatchConfig config = TestData.Config(1);
            config.Rules = config.Rules.Copy();
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, Vec3.Zero);
            config.Rules.ShoveWindup = 1.0;
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Shove));
            Sims.Step(sim, Sims.Frame(0), 3);
            Assert.That(sim.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Active));
        }

        [TestCase(1.0, 30)]
        [TestCase(0.25, 8)]
        [TestCase(-0.25, -8)]
        [TestCase(0.0, 0)]
        [TestCase(0.016, 0)]
        public void FromSecondsRoundsHalfAwayFromZero(double seconds, int ticks)
        {
            Assert.That(Ticks.FromSeconds(seconds), Is.EqualTo(ticks));
        }

        [Test]
        public void ToSecondsIsTheInverseOnWholeTicks()
        {
            for (int ticks = -90; ticks <= 90; ticks++)
            {
                Assert.That(Ticks.FromSeconds(Ticks.ToSeconds(ticks)), Is.EqualTo(ticks));
            }
        }

        [Test]
        public void ATickIsAThirtiethOfASecond()
        {
            Assert.That(Ticks.Rate, Is.EqualTo(30));
            Assert.That(Ticks.SecondsPerTick * Ticks.Rate, Is.EqualTo(1.0));
        }
    }
}
