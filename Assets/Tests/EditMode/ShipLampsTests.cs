using NUnit.Framework;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>A lamp whose power drops flickers a moment between the two (ShipLamps.Glow; the Godot game's ShipLamp.glow).</summary>
    public class ShipLampsTests
    {
        private const ShipPower.Power Full = ShipPower.Power.Main;
        private const ShipPower.Power Dim = ShipPower.Power.Emergency;
        private const ShipPower.Power Out = ShipPower.Power.Dark;

        [Test]
        public void ALampFlickersAMomentAsItsPowerDrops()
        {
            int old = 0;
            int fresh = 0;
            for (double since = 0.0; since < ShipLamps.Failing; since += 1.0 / 30.0)
            {
                ShipPower.Power shown = ShipLamps.Glow(Dim, Full, since, 100.0 + since);
                Assert.That(shown, Is.EqualTo(Dim).Or.EqualTo(Full), "between the two");
                old += shown == Full ? 1 : 0;
                fresh += shown == Dim ? 1 : 0;
            }

            Assert.That(old, Is.GreaterThan(0), "holding the old a while");
            Assert.That(fresh, Is.GreaterThan(0), "and the new");
            Assert.That(ShipLamps.Glow(Out, Full, ShipLamps.Failing, 200.0), Is.EqualTo(Out), "settled once Failing has passed");
            Assert.That(ShipLamps.Glow(Out, Dim, -1.0, 200.0), Is.EqualTo(Out), "a drop yet to come, after a seek back, is none");
        }

        [Test]
        public void ALampComingUpComesUpAtOnce()
        {
            for (double since = 0.0; since < ShipLamps.Failing; since += 0.05)
            {
                Assert.That(ShipLamps.Glow(Full, Dim, since, 50.0 + since), Is.EqualTo(Full));
                Assert.That(ShipLamps.Glow(Dim, Out, since, 50.0 + since), Is.EqualTo(Dim));
            }
        }

        [Test]
        public void TheSameMomentFlickersTheSameWay()
        {
            for (double since = 0.0; since < ShipLamps.Failing; since += 0.1)
            {
                Assert.That(ShipLamps.Glow(Dim, Full, since, 7.0 + since), Is.EqualTo(ShipLamps.Glow(Dim, Full, since, 7.0 + since)));
            }
        }
    }
}
