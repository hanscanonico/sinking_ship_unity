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

        /// <summary>A lamp is written to only when what it shows changes: a large ship has thousands, and rewriting each every tick cost milliseconds.</summary>
        [Test]
        public void ALampIsWrittenOnlyWhenItChanges()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.MatchRules rules = SinkingShip.Core.MatchRules.Load(System.IO.Path.Combine(root, "Data"));
            SinkingShip.Core.MatchSim sim = SinkingShip.Core.MatchSim.Create(new SinkingShip.Core.MatchChoices().WithSeed("1701").Config(rules)!);
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(sim.Config.Ship, holder.transform, null!, null!, null);
                SinkingShip.Core.ShipPose pose = sim.Schedule.PoseAt(1);
                lamps.Show(pose, 1.0);
                Assert.That(lamps.Written, Is.GreaterThan(0), "the first showing sets every lamp");
                lamps.Show(pose, 1.0 + (1.0 / 30.0));
                Assert.That(lamps.Written, Is.EqualTo(0), "nothing changed, nothing written");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>A lamp further than Reach from the eye, which HDRP would fade to nothing, is off; one within it is on again.</summary>
        [Test]
        public void ALampOutOfReachOfTheEyeIsOff()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.MatchRules rules = SinkingShip.Core.MatchRules.Load(System.IO.Path.Combine(root, "Data"));
            SinkingShip.Core.MatchSim sim = SinkingShip.Core.MatchSim.Create(new SinkingShip.Core.MatchChoices().WithSeed("1701").Config(rules)!);
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(sim.Config.Ship, holder.transform, null!, null!, null);
                lamps.Show(sim.Schedule.PoseAt(1), 1.0);
                UnityEngine.Light[] lights = holder.GetComponentsInChildren<UnityEngine.Light>(true);
                int lit = System.Array.FindAll(lights, light => light.enabled).Length;
                Assert.That(lit, Is.GreaterThan(0), "her lamps burn on her generator");

                lamps.Shade(new SinkingShip.Core.Vec3(1e4, 0.0, 0.0));
                Assert.That(System.Array.FindAll(lights, light => light.enabled), Is.Empty, "none is within reach of an eye far off her");

                UnityEngine.Light first = System.Array.Find(lights, light => light.type == UnityEngine.LightType.Point);
                SinkingShip.Core.Vec3 at = Axes.ToSim(first.transform.localPosition);
                lamps.Shade(at);
                Assert.That(first.enabled, Is.True, "the lamp the eye stands under is on again");
                foreach (UnityEngine.Light light in lights)
                {
                    if (light.type == UnityEngine.LightType.Point && light.enabled)
                    {
                        Assert.That((Axes.ToSim(light.transform.localPosition) - at).Length(), Is.LessThan(ShipLamps.Reach));
                    }
                }

                // Shown again on the next tick, a lamp within reach stays on.
                lamps.Show(sim.Schedule.PoseAt(1), 1.0 + (1.0 / 30.0));
                Assert.That(first.enabled, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>An electrolier's globes carry a third of its bulbs, lighting its deckhead and walls; the rest are shaded down onto its floor; a cabin's lamp is its one globe.</summary>
        [Test]
        public void AnElectroliersBulbsAreSharedBetweenItsGlobesAndItsShades()
        {
            Assert.That(ShipLamps.Upward(1), Is.EqualTo(1), "a cabin's lamp, all globe");
            for (int bulbs = 2; bulbs <= LampPlaces.MostBulbs; bulbs++)
            {
                int up = ShipLamps.Upward(bulbs);
                Assert.That(up, Is.GreaterThanOrEqualTo(1), bulbs + " bulbs");
                Assert.That(up, Is.LessThanOrEqualTo((bulbs + 1) / 2), bulbs + " bulbs: most shaded down");
                Assert.That(up, Is.GreaterThanOrEqualTo(bulbs / 4), bulbs + " bulbs: its deckhead not left dark");
            }
        }
    }
}
