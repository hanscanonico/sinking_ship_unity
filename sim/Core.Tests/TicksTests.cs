using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    public class TicksTests
    {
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
