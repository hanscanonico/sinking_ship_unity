using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her furnaces' fires (Furnaces, FurnaceFires' rules, MachineryPlanner's puff): one to each
    /// boiler front, its grate low in the front and its light before it in its stokehold; a fire
    /// burns till the water of its cell is at its grate and is out from then, as the pose has
    /// it, wavering within its share; and it steams as it goes out.
    /// </summary>
    public class FurnacesTests
    {
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static ShipLayout Ship(string name)
        {
            ShipLayout? layout = new Fleet(Path.Combine(Root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static MatchSim Sim()
        {
            MatchRules rules = MatchRules.Load(Path.Combine(Root, "Data"));
            return MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
        }

        [TestCase("steamer")]
        [TestCase("titanic")]
        public void EveryBoilerFrontHasItsFireBeforeIt(string ship)
        {
            ShipLayout layout = Ship(ship);
            int fronts = 0;
            foreach (MachineryFittings.Placed placed in MachineryFittings.Placements(layout))
            {
                fronts += placed.Part == MachineryFittings.Front ? 1 : 0;
            }

            List<Furnaces.Fire> fires = Furnaces.Of(layout);
            Assert.That(fires.Count, Is.EqualTo(fronts).And.GreaterThan(0), ship + " has a fire to each front");
            foreach (Furnaces.Fire fire in fires)
            {
                string named = fire.Room.Name;
                double floor = fire.Room.FloorHeight;
                Assert.That(fire.Grate.Y, Is.GreaterThan(floor + 0.15).And.LessThan(floor + 1.2), named + ": its grate low in the front, over its foot");
                Assert.That(fire.Mouth.Y, Is.GreaterThan(fire.Grate.Y).And.LessThan(floor + 2.0), named + ": its mouth over its grate");
                Assert.That(fire.Out.Length(), Is.EqualTo(1.0).Within(1e-4), named);
                Assert.That(fire.Out.Y, Is.EqualTo(0.0).Within(1e-6), named + ": thrown level out of the front");
                Vec3 before = fire.Mouth + fire.Out;
                Assert.That(fire.Room.Area.Grow(0.05).HasPoint(new Vec2(before.X, before.Z)), Is.True, named + ": the light is thrown into its stokehold");
            }
        }

        [Test]
        public void AFireBurnsTillTheWaterIsAtItsGrate()
        {
            MatchSim sim = Sim();
            List<Furnaces.Fire> fires = Furnaces.Of(sim.Config.Ship);
            Assert.That(fires, Is.Not.Empty, "the steamer's boilers are fired");
            ShipPose first = sim.Schedule.PoseAt(0);
            foreach (Furnaces.Fire fire in fires)
            {
                Assert.That(Furnaces.Burning(first, fire.Grate), Is.EqualTo(1.0), "every fire burns as she is struck");
            }

            int outs = 0;
            double[] was = new double[fires.Count];
            for (int index = 0; index < was.Length; index++)
            {
                was[index] = 1.0;
            }

            for (int tick = 0; tick <= sim.Schedule.EndTick(); tick += Ticks.Rate)
            {
                ShipPose pose = sim.Schedule.PoseAt(tick);
                if (!SinkingFx.Whole(pose))
                {
                    break;
                }

                for (int index = 0; index < fires.Count; index++)
                {
                    Vec3 grate = fires[index].Grate;
                    double burning = Furnaces.Burning(pose, grate);
                    Assert.That(burning, Is.InRange(0.0, 1.0));
                    if (burning <= 0.0)
                    {
                        Assert.That(pose.WetAt(grate, pose.WorldHeight(grate), pose.CellAt(grate)), Is.True, "a fire is out only under its cell's water, tick " + tick);
                    }

                    outs += burning <= 0.0 && was[index] > 0.0 ? 1 : 0;
                    was[index] = burning;
                }
            }

            Assert.That(outs, Is.GreaterThan(0), "the sea puts her fires out as she sinks");
        }

        [Test]
        public void AFireWaversWithinItsShare()
        {
            double least = 1.0;
            double most = 0.0;
            for (int step = 0; step < 300; step++)
            {
                double clock = step * 0.05;
                double flame = Furnaces.Flame(clock);
                Assert.That(flame, Is.EqualTo(Furnaces.Flame(clock)), "the same at the same moment");
                least = System.Math.Min(least, flame);
                most = System.Math.Max(most, flame);
            }

            Assert.That(least, Is.GreaterThanOrEqualTo(1.0 - Furnaces.Waver));
            Assert.That(most, Is.LessThanOrEqualTo(1.0));
            Assert.That(most - least, Is.GreaterThan(0.1), "it wavers");
        }

        [Test]
        public void AFireGoingOutPuffsSteamOutOfItsFront()
        {
            MatchSim sim = Sim();
            MachineryPlanner planner = new MachineryPlanner(sim.Config.Ship, sim.Schedule);
            Assert.That(planner.Fires, Is.GreaterThan(0));
            List<Vec3> mouths = new List<Vec3>();
            foreach (Furnaces.Fire fire in Furnaces.Of(sim.Config.Ship))
            {
                mouths.Add(fire.Mouth);
            }

            int puffs = 0;
            List<FxCue> cues = new List<FxCue>();
            for (int tick = 1; tick <= sim.Schedule.EndTick(); tick++)
            {
                if (!SinkingFx.Whole(sim.Schedule.PoseAt(tick)))
                {
                    break;
                }

                cues.Clear();
                planner.Plan(tick - 1, tick, new List<SimEvent>(), cues);
                foreach (FxCue cue in cues)
                {
                    if (cue.What == FxCue.Kind.Steam && cue.Inside && mouths.Contains(cue.Position))
                    {
                        puffs++;
                        Assert.That(cue.Seconds, Is.EqualTo(MachineryPlanner.FireOut));
                    }
                }
            }

            Assert.That(puffs, Is.GreaterThan(0), "steam out of a front as its fire goes out");
        }

        /// <summary>Her fire's shots, placed from her sinking, take numbers of their own among the rest of a sweep's (CaptureOrderTests).</summary>
        [TestCase("steamer")]
        [TestCase("titanic")]
        public void AFrontStandsInItsOwnFiresLight(string ship)
        {
            // Lit only from before it into its stokehold, a front was black round its slots (#231).
            ShipLayout layout = Ship(ship);
            GameObject holder = new GameObject("ship");
            try
            {
                FurnaceFires drawn = new FurnaceFires(layout, holder.transform, null);
                List<Furnaces.Fire> fires = Furnaces.Of(layout);
                Assert.That(drawn.Count, Is.EqualTo(fires.Count).And.GreaterThan(0));
                for (int index = 0; index < fires.Count; index++)
                {
                    Furnaces.Fire fire = fires[index];
                    Light wash = drawn.Wash(index);
                    Assert.That(wash.type, Is.EqualTo(LightType.Spot));
                    Assert.That(Vector3.Dot(wash.transform.forward, Axes.Point(fire.Out)), Is.LessThan(-0.99f), fire.Room.Name + ": thrown back onto its front");
                    Vec3 front = fire.Mouth - (fire.Out * Furnaces.Proud);
                    Vector3 from = wash.transform.localPosition;
                    Assert.That(Vector3.Distance(from, Axes.Point(front)), Is.LessThan(wash.range * 0.6f), fire.Room.Name + ": the front well within its reach");
                    Vec3 stands = FurnaceFires.Washes(fire);
                    Assert.That(fire.Room.Area.Grow(0.05).HasPoint(new Vec2(stands.X, stands.Z)), Is.True, fire.Room.Name + ": standing in its stokehold");
                }
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void AnEngineCylinderIsNeverPanelled()
        {
            // Its lagging was drawn in the saloons' mahogany (#231): painted sheet steel over it.
            ModelKit? kit = UnityEditor.AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "make scene writes the kit");
            IReadOnlyList<ModelKit.Piece> bay = kit!.Part(MachineryFittings.EngineBay);
            Assert.That(bay, Is.Not.Empty);
            foreach (ModelKit.Piece piece in bay)
            {
                Assert.That(piece.Finish, Is.Not.EqualTo(Finish.Wood), "an engine bay in joinery");
            }
        }

        [Test]
        public void AFiresShotsHaveNumbersOfTheirOwn()
        {
            MatchSim sim = Sim();
            List<(string Name, double Seconds)> sweep = CaptureRun.Sweep(CaptureRun.LateSeconds, sim.Config.Ship, sim.Schedule);
            Assert.That(sweep.Exists(shot => shot.Name.StartsWith("500_")), Is.True, "the stokehold's shot");
            Assert.That(sweep.Exists(shot => shot.Name.StartsWith("502_")), Is.True, "the fire out");
            Assert.That(CaptureRun.Clash(sweep), Is.Null);
        }
    }
}
