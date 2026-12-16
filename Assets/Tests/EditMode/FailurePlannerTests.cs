using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>What things giving way show (FailurePlanner; the Godot game's FailureFx and its test_white_water_in_her).</summary>
    public class FailurePlannerTests
    {
        private static MatchSim Sim(string ship, string seed)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices { Ship = ship }.WithSeed(seed).Config(rules)!);
        }

        private static List<FxCue> Of(List<FxCue> cues, FxCue.Kind kind)
        {
            return cues.FindAll(cue => cue.What == kind);
        }

        /// <summary>A door between two of her rooms bursting throws white water into the drier one, inside her and so lit by her lamps alone — no glowing streaks in a room gone dark —, with splinters off it.</summary>
        [Test]
        public void ADoorBurstingBetweenHerRoomsThrowsWaterIntoTheDrierOne()
        {
            MatchSim sim = Sim("freighter", "11");
            ShipStructure structure = sim.Config.Ship.Structure!;
            ShipOpening? inner = null;
            foreach (ShipOpening opening in sim.Schedule.Failing())
            {
                if (opening.Joins.Count == 2 && structure.CellNamed(opening.Joins[0]) != -1 && structure.CellNamed(opening.Joins[1]) != -1)
                {
                    inner = opening;
                    break;
                }
            }

            Assert.That(inner, Is.Not.Null, "a door between two of her rooms gives way");
            int tick = sim.Schedule.PlungeTick();
            while (tick > 1 && !SinkingFx.Whole(sim.Schedule.PoseAt(tick)))
            {
                tick -= Ticks.Rate;
            }

            FailurePlanner planner = new FailurePlanner(sim.Config.Ship, sim.Schedule);
            List<FxCue> cues = new List<FxCue>();
            planner.Plan(tick - 1, tick, new List<SimEvent> { new SimEvent(SimEvent.EventKind.OpeningGaveWay, tick, -1) { Cell = inner!.Name } }, cues);
            List<FxCue> sprays = Of(cues, FxCue.Kind.Spray);
            Assert.That(sprays, Has.Count.EqualTo(1), "one sheet of white water");
            FxCue spray = sprays[0];
            Assert.That(spray.Inside, Is.True, "thrown into one of her rooms: lit by her lamps alone");
            Assert.That(spray.Rise, Is.InRange(FailurePlanner.LeastRise - 1e-9, FailurePlanner.MostRise + 1e-9));
            Assert.That(spray.Position.DistanceTo(spray.End), Is.GreaterThan(0.1), "along the opening's foot");

            ShipPose pose = sim.Schedule.PoseAt(tick);
            int a = structure.CellNamed(inner.Joins[0]);
            int b = structure.CellNamed(inner.Joins[1]);
            int into = pose.Levels[a] >= pose.Levels[b] ? b : a;
            Vec3 room = (structure.Cells[into].Low + structure.Cells[into].High) * 0.5;
            int axis = inner.Facing();
            if (axis != 1)
            {
                Assert.That(spray.Toward[axis] * (room[axis] - inner.Centre[axis]), Is.GreaterThan(0.0), "toward the room it bursts into");
            }

            Assert.That(Of(cues, FxCue.Kind.Splinters), Has.Count.EqualTo(1), "and splinters off it");
        }

        /// <summary>A funnel coming down raises a cloud of dust and soot along it and rains wreckage round it; straining at its stays, it coughs soot.</summary>
        [Test]
        public void AFunnelComingDownRaisesDustAndRainsWreckage()
        {
            MatchSim sim = Sim("steamer", "1701");
            FailurePlanner planner = new FailurePlanner(sim.Config.Ship, sim.Schedule);
            FunnelFall? fall = null;
            for (int tick = 1; tick <= sim.Schedule.EndTick() && fall == null; tick += 30)
            {
                ShipPose pose = sim.Schedule.PoseAt(tick);
                if (pose.Falls.Count > 0)
                {
                    fall = pose.Falls[0];
                }
            }

            Assert.That(fall, Is.Not.Null, "her funnel falls");
            int lands = fall!.LandsAt;
            List<FxCue> cues = new List<FxCue>();
            planner.Plan(lands - 1, lands, new List<SimEvent>(), cues);
            Assert.That(Of(cues, FxCue.Kind.Cloud), Has.Count.EqualTo(1), "a cloud of dust and soot where it lands");
            Assert.That(Of(cues, FxCue.Kind.Cloud)[0].Radius, Is.EqualTo(FailurePlanner.LandingDust));
            Assert.That(Of(cues, FxCue.Kind.Debris), Has.Count.EqualTo(1), "wreckage raining round");
            Vec3 middle = fall.Fitting.Base + (new Vec3(fall.Along.X, 0.0, fall.Along.Y) * (fall.Fitting.Height * 0.5));
            Assert.That(Of(cues, FxCue.Kind.Cloud)[0].Position.DistanceTo(middle), Is.LessThan(1e-9), "halfway along the funnel as it lies");

            cues.Clear();
            planner.Plan(lands, lands + 1, new List<SimEvent>(), cues);
            Assert.That(Of(cues, FxCue.Kind.Cloud), Is.Empty, "once");

            cues.Clear();
            int warned = fall.WarnedAt;
            planner.Plan(warned - 1, warned, new List<SimEvent> { new SimEvent(SimEvent.EventKind.FunnelStraining, warned, -1) { Cell = fall.Fitting.Name } }, cues);
            if (sim.Schedule.PoseAt(warned).Falls.Count > 0)
            {
                Assert.That(Of(cues, FxCue.Kind.Belch), Has.Count.EqualTo(1), "straining at its stays, it coughs");
            }
        }
    }
}
