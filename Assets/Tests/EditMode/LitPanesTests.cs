using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her panes seen from outside with a lit room behind them (LitPanes, #217): dark glass in
    /// the afternoon, the room's glow coming up as the day goes, and none under the sea.
    /// </summary>
    public class LitPanesTests
    {
        [Test]
        public void ALitRoomsPaneGlowsOnlyAsTheDayGoes()
        {
            float afternoon = WindowDaylight.Nits(WindowDaylight.HighSun);
            Assert.That(LitPanes.Glow(afternoon), Is.Zero, "in the afternoon's full day the pane is dark glass");
            Assert.That(LitPanes.Glow(0f), Is.EqualTo(LitPanes.Nits), "once the sun is down, the room's own light");
            Assert.That(LitPanes.Glow(WindowDaylight.Nits(4f)), Is.GreaterThan(LitPanes.Glow(WindowDaylight.Nits(20f))), "brighter as the sun sets");
            Assert.That(LitPanes.Lining.b, Is.LessThan(LitPanes.Lining.r), "warm");
            Assert.That(LitPanes.Lining.b, Is.GreaterThan(0.5f), "but not the filament's orange");
        }

        [Test]
        public void APaneUnderTheSeaGoesOut()
        {
            ShipPose pose = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity)
            {
                Levels = new[] { -100.0 },
                Lit = new[] { (byte)ShipPower.Power.Main },
            };
            Assert.That(LitPanes.PowerOf(pose, 0, new Vec3(0.0, 3.0, 0.0)), Is.EqualTo(ShipPower.Power.Main), "over the sea, lit as its room");
            Assert.That(LitPanes.PowerOf(pose, 0, new Vec3(0.0, -0.5, 0.0)), Is.EqualTo(ShipPower.Power.Dark), "under the sea, out");
            pose.Levels[0] = 4.0;
            Assert.That(LitPanes.PowerOf(pose, 0, new Vec3(0.0, 3.0, 0.0)), Is.EqualTo(ShipPower.Power.Dark), "under its room's water, out");
        }
    }
}
