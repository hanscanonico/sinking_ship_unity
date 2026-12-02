using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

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

        /// <summary>
        /// By day the pane shows its room as the day lights it, dim and neutral, not black
        /// glass (#275); at dusk its lamps' warmth over it; flooded, nothing.
        /// </summary>
        [Test]
        public void ARoomShowsThroughItsPaneByDayAndByItsLamps()
        {
            float afternoon = WindowDaylight.Nits(WindowDaylight.HighSun);
            float day = LitPanes.DayGlow(afternoon);
            Assert.That(day, Is.GreaterThan(LitPanes.Nits), "a room lit by the afternoon is brighter than by its lamps");
            Assert.That(day, Is.LessThan(afternoon * 0.2f), "but dim against the day through its glass");
            Color byDay = LitPanes.Light(ShipPower.Power.Dark, false, LitPanes.Glow(afternoon), day);
            Assert.That(byDay.maxColorComponent, Is.GreaterThan(0f), "an unlit room still shows by day");
            Color dusk = LitPanes.Light(ShipPower.Power.Main, false, LitPanes.Glow(0f), LitPanes.DayGlow(0f));
            Assert.That(dusk.b, Is.LessThan(dusk.r * 0.8f), "lamplit: warm");
            Assert.That(LitPanes.Light(ShipPower.Power.Emergency, false, LitPanes.Nits, 0f).maxColorComponent, Is.LessThan(dusk.maxColorComponent), "dim on her emergency power");
            Assert.That(LitPanes.Light(ShipPower.Power.Main, true, LitPanes.Nits, day), Is.EqualTo(Color.black), "flooded, nothing");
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
