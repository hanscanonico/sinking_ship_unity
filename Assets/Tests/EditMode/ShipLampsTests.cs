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

        /// <summary>
        /// Every lamp's room gives back some of its light (#181): a box of light thrown up from
        /// its floor, casting no shadow, lighting only what is inside her, as bright as its share
        /// of what the lamp sends out, and dark once its room's power is gone.
        /// </summary>
        [Test]
        public void ALampsRoomGivesBackItsLightAndGoesDarkWithIt()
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
                int bounces = 0;
                int lit = 0;
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    if (light.name != "Bounce")
                    {
                        continue;
                    }

                    bounces++;
                    UnityEngine.Rendering.HighDefinition.HDAdditionalLightData data = light.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
                    UnityEngine.Light lamp = light.transform.parent.GetComponent<UnityEngine.Light>();
                    Assert.That(light.enabled, Is.EqualTo(lamp.enabled), "a room gives back its lamp's light while the lamp burns");
                    lit += light.enabled ? 1 : 0;
                    Assert.That(light.shadows, Is.EqualTo(UnityEngine.LightShadows.None));
                    Assert.That(data.affectSpecular, Is.False, "bounced light leaves no highlight");
                    Assert.That((uint)data.lightlayersMask, Is.EqualTo(MatchView.Inside), "it lights only what is inside her");
                    Assert.That(light.type, Is.EqualTo(UnityEngine.LightType.Box), "a box of light the size of its room's floor");
                    Assert.That(light.lightUnit, Is.EqualTo(UnityEngine.Rendering.LightUnit.Lux));
                    Assert.That(light.intensity, Is.GreaterThan(0f));
                    Assert.That(UnityEngine.Vector3.Dot(holder.transform.InverseTransformDirection(light.transform.forward), UnityEngine.Vector3.up), Is.GreaterThan(0.999f), "thrown straight up from the floor");
                    Assert.That(light.areaSize.x * light.areaSize.y, Is.GreaterThan(1f));
                    Assert.That(light.transform.localPosition.y, Is.LessThan(-1.0f), "on its room's floor, under its lamp");
                }

                Assert.That(bounces, Is.GreaterThan(10), "a bounced light under each of her lamps");
                Assert.That(lit, Is.GreaterThan(10), "her lit rooms give back their light");

                SinkingShip.Core.Sinking.ShipStructure structure = sim.Config.Ship.Structure!;
                int cells = structure.Cells.Count;
                SinkingShip.Core.ShipPose dark = new SinkingShip.Core.ShipPose(0.0, 0.0, 0.0, SinkingShip.Core.Transform3D.Identity)
                {
                    Levels = new double[cells],
                    Lit = new byte[cells],
                    Cells = new SinkingShip.Core.Sinking.CellMap(structure),
                };
                for (int cell = 0; cell < cells; cell++)
                {
                    dark.Levels[cell] = -100.0;
                }

                lamps.Show(dark);
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    if (light.name == "Bounce")
                    {
                        Assert.That(light.enabled, Is.False, "a dark room gives back nothing");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>A room's floor throws back up its share of its lamp's lumens over its area, in lux: a cabin's more than a saloon's.</summary>
        [Test]
        public void AFloorGivesBackItsShareOfTheLampOverItsArea()
        {
            Assert.That(ShipLamps.BounceLux(ShipLamps.Lumens, 9f), Is.EqualTo(ShipLamps.Bounce * ShipLamps.Lumens / 9f).Within(1e-4f));
            Assert.That(ShipLamps.BounceLux(ShipLamps.Lumens, 9f), Is.GreaterThan(ShipLamps.BounceLux(ShipLamps.Lumens, 90f)));
            Assert.That(ShipLamps.BounceLux(ShipLamps.EmergencyLumens, 9f), Is.LessThan(ShipLamps.BounceLux(ShipLamps.Lumens, 9f)), "dim on her emergency power");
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
                        Assert.That((Axes.ToSim(holder.transform.InverseTransformPoint(light.transform.position)) - at).Length(), Is.LessThan(ShipLamps.Reach + 3.0), "a lamp, or the light its room gives back under it");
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
