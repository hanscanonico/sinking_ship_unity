using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The sea round her as she sinks (SeaPlanner): where the sea crosses a deck, which way is
    /// out of it, a splash for someone going in, and the wash and spray of the default match's
    /// sinking.
    /// </summary>
    public class SeaPlannerTests
    {
        private static MatchSim Sim()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
        }

        [Test]
        public void OutOfADeckIsAcrossItsNearestEdge()
        {
            Rect2 area = new Rect2(0, 0, 10, 4);
            Assert.That(SeaPlanner.EdgeOutward(area, new Vec3(0.2, 0, 2)), Is.EqualTo(new Vec3(-1, 0, 0)));
            Assert.That(SeaPlanner.EdgeOutward(area, new Vec3(9.9, 0, 2)), Is.EqualTo(new Vec3(1, 0, 0)));
            Assert.That(SeaPlanner.EdgeOutward(area, new Vec3(5, 0, 0.1)), Is.EqualTo(new Vec3(0, 0, -1)));
            Assert.That(SeaPlanner.EdgeOutward(area, new Vec3(5, 0, 3.9)), Is.EqualTo(new Vec3(0, 0, 1)));
        }

        [Test]
        public void TheSeaCrossesHerDecksAlongTheirWaterline()
        {
            MatchSim sim = Sim();
            ShipLayout layout = sim.Config.Ship;
            int crossed = 0;
            for (int tick = 0; tick <= sim.Schedule.EndTick() && crossed < 20; tick += 90)
            {
                ShipPose pose = sim.Schedule.PoseAt(tick);
                if (!SinkingFx.Whole(pose))
                {
                    break;
                }

                foreach (ShipPlatform platform in layout.Platforms)
                {
                    if (!SeaPlanner.Crossing(platform, pose, out Vec3 a, out Vec3 b))
                    {
                        continue;
                    }

                    crossed++;
                    Assert.That(pose.WorldHeight(a), Is.EqualTo(0.0).Within(0.02), platform.Name + " at tick " + tick);
                    Assert.That(pose.WorldHeight(b), Is.EqualTo(0.0).Within(0.02), platform.Name + " at tick " + tick);
                    Assert.That(a.Y, Is.EqualTo(platform.Height).Within(1e-9), "on the deck");
                    Assert.That(platform.Area.Grow(0.001).HasPoint(new Vec2(a.X, a.Z)), Is.True, "on its edge");
                }
            }

            Assert.That(crossed, Is.GreaterThan(0), "she settles until the sea crosses her decks");
        }

        [Test]
        public void SomeoneGoingInSplashes()
        {
            MatchSim sim = Sim();
            SeaPlanner planner = new SeaPlanner(sim.Config.Ship, sim.Schedule);
            Dictionary<string, object> before = sim.Snapshot();
            Dictionary<string, object> after = sim.Snapshot();
            SimEvent went = new SimEvent(SimEvent.EventKind.EnteredWater, (int)after["tick"], 2);
            List<FxCue> cues = new List<FxCue>();
            planner.Plan(before, after, new[] { went }, cues);
            FxCue? splash = cues.Find(cue => cue.What == FxCue.Kind.Splash);
            Assert.That(splash, Is.Not.Null);
            Assert.That(splash!.Seat, Is.EqualTo(2));
            Assert.That(splash.OnSea, Is.True);
            Assert.That(splash.Strength, Is.EqualTo(SeaPlanner.SplashLeast), "standing still, the least of a splash");
            Assert.That(splash.Rise, Is.InRange(SeaPlanner.LeastSplashRise, SeaPlanner.MostSplashRise));
        }

        [Test]
        public void ALandingKicksUpDustAndABreakingRailingSplinters()
        {
            MatchSim sim = Sim();
            SeaPlanner planner = new SeaPlanner(sim.Config.Ship, sim.Schedule);
            Dictionary<string, object> before = sim.Snapshot();
            Dictionary<string, object> after = sim.Snapshot();
            SimEvent landed = new SimEvent(SimEvent.EventKind.Landed, (int)after["tick"], 3) { StaggerTicks = 6 };
            SimEvent broke = new SimEvent(SimEvent.EventKind.RailingBroke, (int)after["tick"], -1) { Railing = 0 };
            List<FxCue> cues = new List<FxCue>();
            planner.Plan(before, after, new[] { landed, broke }, cues);
            FxCue? dust = cues.Find(cue => cue.What == FxCue.Kind.Dust);
            Assert.That(dust, Is.Not.Null);
            Assert.That(dust!.Seat, Is.EqualTo(3), "never under the eyes' own feet: SinkingFx passes over the eyes' seat");
            Assert.That(dust.Strength, Is.EqualTo(6.0), "as hard as the drop cost");
            Assert.That(dust.OnSea, Is.False);
            FxCue? splinters = cues.Find(cue => cue.What == FxCue.Kind.Splinters);
            Assert.That(splinters, Is.Not.Null);
            Assert.That(splinters!.Position, Is.EqualTo(sim.Config.Ship.RailingMiddle(0, 0.5)), "from the middle of the span");
            Assert.That(cues.FindAll(cue => cue.What == FxCue.Kind.Flotsam), Has.Count.EqualTo(2), "and two of its planks thrown onto the sea");
        }

        /// <summary>The plunge's spray rains over her every tick of it till she is under, gathering from a quarter to its worst over RainGather; never before it (the Godot game's _plunge_going_on).</summary>
        [Test]
        public void SprayRainsOverHerAllThroughThePlunge()
        {
            MatchSim sim = Sim();
            SeaPlanner planner = new SeaPlanner(sim.Config.Ship, sim.Schedule);
            int plunged = sim.Schedule.PlungeTick();
            Assert.That(plunged, Is.GreaterThan(0), "she plunges");
            List<FxCue> cues = new List<FxCue>();
            Dictionary<string, object> before = new Dictionary<string, object> { { "tick", 0 }, { "seats", new List<Dictionary<string, object>>() } };
            double last = 0.0;
            int rained = 0;
            for (int tick = plunged - 30; tick <= sim.Schedule.EndTick(); tick++)
            {
                Dictionary<string, object> now = new Dictionary<string, object> { { "tick", tick }, { "seats", new List<Dictionary<string, object>>() } };
                before["tick"] = tick - 1;
                cues.Clear();
                planner.Plan(before, now, new SimEvent[0], cues);
                List<FxCue> rain = cues.FindAll(cue => cue.What == FxCue.Kind.Rain);
                bool under = planner.Sunk(sim.Schedule.PoseAt(tick));
                bool whole = SinkingFx.Whole(sim.Schedule.PoseAt(tick));
                if (tick < plunged || under || !whole)
                {
                    Assert.That(rain, Is.Empty, "no spray before the plunge or once she is under, at " + tick);
                    continue;
                }

                Assert.That(rain, Has.Count.EqualTo(1), "one rain a tick of the plunge, at " + tick);
                Assert.That(rain[0].Strength, Is.InRange(0.25, 1.0));
                Assert.That(rain[0].Strength, Is.GreaterThanOrEqualTo(last), "gathering");
                last = rain[0].Strength;
                rained++;
            }

            Assert.That(rained, Is.GreaterThan(Ticks.Rate * (int)SeaPlanner.RainGather), "all through her plunge");
            Assert.That(last, Is.EqualTo(1.0), "at its worst once it has gathered");
        }

        [Test]
        public void HerSinkingWashesHerDecksAndThrowsSpray()
        {
            MatchSim sim = Sim();
            SeaPlanner planner = new SeaPlanner(sim.Config.Ship, sim.Schedule);
            int washes = 0;
            int sprays = 0;
            int sheets = 0;
            int boils = 0;
            int wrecks = 0;
            List<FxCue> cues = new List<FxCue>();
            Dictionary<string, object> before = new Dictionary<string, object> { { "tick", 0 }, { "seats", new List<Dictionary<string, object>>() } };
            for (int tick = 1; tick <= sim.Schedule.EndTick(); tick++)
            {
                if (!SinkingFx.Whole(sim.Schedule.PoseAt(tick)))
                {
                    break;
                }

                Dictionary<string, object> now = new Dictionary<string, object> { { "tick", tick }, { "seats", new List<Dictionary<string, object>>() } };
                cues.Clear();
                planner.Plan(before, now, new SimEvent[0], cues);
                foreach (FxCue cue in cues)
                {
                    washes += cue.What == FxCue.Kind.Wash ? 1 : 0;
                    sprays += cue.What == FxCue.Kind.Spray ? 1 : 0;
                    sheets += cue.What == FxCue.Kind.Spray && cue.End != cue.Position ? 1 : 0;
                    boils += cue.What == FxCue.Kind.Bubbles && cue.Radius > 5.0 ? 1 : 0;
                    wrecks += cue.What == FxCue.Kind.Flotsam ? 1 : 0;
                    if (cue.What == FxCue.Kind.Flotsam || cue.What == FxCue.Kind.Rain)
                    {
                        continue;
                    }

                    Assert.That(cue.Strength, Is.InRange(SeaPlanner.WashLeast, 1.0), cue.Describe());
                }

                before = now;
            }

            Assert.That(washes, Is.GreaterThan(0), "the sea crossing her decks");
            Assert.That(sprays, Is.GreaterThan(0), "and bursting at their edges");
            Assert.That(sheets, Is.GreaterThan(0), "slapped up her side as she lurches, breaking over it in the plunge");
            Assert.That(boils, Is.EqualTo(1), "and boiling once where she went down");
            Assert.That(wrecks, Is.GreaterThanOrEqualTo(SeaPlanner.Wreckage), "leaving her wreckage on the sea");
        }
    }
}
