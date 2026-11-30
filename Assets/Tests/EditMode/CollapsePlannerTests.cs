using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>What a deck giving way and her lurches show on her decks (CollapsePlanner; the Godot game's test_fx_planner).</summary>
    public class CollapsePlannerTests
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

        private static CollapsePlanner Planner(MatchSim sim, out MachineryPlanner machinery)
        {
            machinery = new MachineryPlanner(sim.Config.Ship, sim.Schedule);
            return new CollapsePlanner(sim.Config.Ship, sim.Schedule, new SeaPlanner(sim.Config.Ship, sim.Schedule), machinery);
        }

        private static bool OverADeck(ShipLayout layout, Vec3 point)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Area.Grow(0.05).HasPoint(new Vec2(point.X, point.Z)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The steamer's bridge giving way: a cloud over it, splinters, its planks raining round, its wreckage falling to the boat deck, a cough of soot, and pieces overboard each way — never onto a deck.</summary>
        [Test]
        public void ACollapseBurstsAndThrowsItsWreckageOverboard()
        {
            MatchSim sim = Sim("steamer", "1701");
            CollapsePlanner planner = Planner(sim, out MachineryPlanner machinery);
            int tick = Ticks.Rate * 60;
            Assume.That(SinkingFx.Whole(sim.Schedule.PoseAt(tick)), Is.True);
            List<FxCue> cues = new List<FxCue>();
            planner.Plan(tick - 1, tick, new List<SimEvent> { new SimEvent(SimEvent.EventKind.PlatformCollapsed, tick, -1) { Platform = "bridge" } }, cues);
            foreach (FxCue.Kind kind in new[] { FxCue.Kind.Cloud, FxCue.Kind.Splinters, FxCue.Kind.Chunks, FxCue.Kind.Planks })
            {
                Assert.That(Of(cues, kind), Has.Count.EqualTo(1), kind + " from the bridge");
            }

            bool standing = machinery.Standing(sim.Schedule.PoseAt(tick), tick);
            Assert.That(Of(cues, FxCue.Kind.Belch), Has.Count.EqualTo(standing ? 1 : 0), "the funnel shudders out a cough of soot");
            Assert.That(Of(cues, FxCue.Kind.Cloud)[0].Position.Y, Is.GreaterThan(4.7), "billowing up over where the bridge stood");
            Assert.That(Of(cues, FxCue.Kind.Planks)[0].Radius, Is.EqualTo(CollapsePlanner.DebrisReach), "raining on the decks round");
            FxCue chunks = Of(cues, FxCue.Kind.Chunks)[0];
            Assert.That(chunks.Radius, Is.EqualTo(4.7 - 2.5).Within(0.001), "down to the boat deck");
            Assert.That(chunks.End.X * chunks.End.Z, Is.GreaterThan(1.0), "across the bridge");
            List<FxCue> thrown = Of(cues, FxCue.Kind.Flotsam);
            Assert.That(thrown, Has.Count.EqualTo(2 * CollapsePlanner.CollapsePieces), "each way");
            foreach (FxCue piece in thrown)
            {
                Assert.That(piece.End.Y, Is.EqualTo(0.0));
                Assert.That(OverADeck(sim.Config.Ship, piece.End), Is.False, "never comes down on a deck");
            }
        }

        /// <summary>A lurch sends loose gear sliding toward her low side down every deck still standing out of the sea — none under it, none that has given way.</summary>
        [Test]
        public void ALurchSlidesGearOnlyOnDryStandingDecks()
        {
            MatchSim sim = Sim("steamer", "42");
            ShipLayout layout = sim.Config.Ship;
            int collapsed = -1;
            for (int tick = Ticks.Rate; tick <= sim.Schedule.EndTick() && collapsed < 0; tick += Ticks.Rate)
            {
                ShipPose pose = sim.Schedule.PoseAt(tick);
                if (pose.Collapsed.Contains("bridge") && SinkingFx.Whole(pose))
                {
                    collapsed = tick;
                }
            }

            Assert.That(collapsed, Is.GreaterThan(0), "her bridge gives way");
            CollapsePlanner planner = Planner(sim, out _);
            List<FxCue> cues = new List<FxCue>();
            planner.Plan(collapsed - 1, collapsed, new List<SimEvent> { new SimEvent(SimEvent.EventKind.ShipLurched, collapsed, -1) { HeelDeg = 15.0 } }, cues);
            List<FxCue> slides = Of(cues, FxCue.Kind.Slide);
            Assert.That(slides, Is.Not.Empty, "loose gear sliding");
            ShipPose now = sim.Schedule.PoseAt(collapsed);
            foreach (FxCue slide in slides)
            {
                Assert.That(slide.Toward.Z, Is.EqualTo(1.0), "a starboard lurch puts starboard down");
                Assert.That(slide.End.X * slide.End.Z, Is.GreaterThan(0.0), "across its deck");
                Assert.That(now.WorldHeight(slide.Position + new Vec3(slide.End.X, 0.0, slide.End.Z)) > CollapsePlanner.SlideDry
                    || now.WorldHeight(slide.Position - new Vec3(slide.End.X, 0.0, slide.End.Z)) > CollapsePlanner.SlideDry
                    || now.WorldHeight(slide.Position + new Vec3(slide.End.X, 0.0, -slide.End.Z)) > CollapsePlanner.SlideDry
                    || now.WorldHeight(slide.Position + new Vec3(-slide.End.X, 0.0, slide.End.Z)) > CollapsePlanner.SlideDry, Is.True, "out of the sea");
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                Vec2 middle = platform.Area.GetCenter();
                bool slid = slides.Exists(slide => slide.Position == new Vec3(middle.X, platform.Height, middle.Y));
                if (platform.Name == "bridge")
                {
                    Assert.That(slid, Is.False, "nothing slides on a deck that has given way");
                }

                if (now.WorldHeight(new Vec3(platform.Area.End.X, platform.Height, platform.Area.End.Y)) < 0.0
                    && now.WorldHeight(new Vec3(platform.Area.Position.X, platform.Height, platform.Area.Position.Y)) < 0.0
                    && now.WorldHeight(new Vec3(platform.Area.End.X, platform.Height, platform.Area.Position.Y)) < 0.0
                    && now.WorldHeight(new Vec3(platform.Area.Position.X, platform.Height, platform.Area.End.Y)) < 0.0)
                {
                    Assert.That(slid, Is.False, platform.Name + " is under the sea");
                }
            }
        }

        /// <summary>The plunge sends gear sliding downhill as it begins, and on every SlideTicks of it.</summary>
        [Test]
        public void ThePlungeSlidesGearDownhillAndGoesOnSliding()
        {
            MatchSim sim = Sim("steamer", "1701");
            int plunge = sim.Schedule.PlungeTick();
            Assert.That(plunge, Is.GreaterThan(0), "she plunges");
            Assume.That(SinkingFx.Whole(sim.Schedule.PoseAt(plunge + (Ticks.Rate * 6))), Is.True);
            CollapsePlanner planner = Planner(sim, out _);
            List<FxCue> first = new List<FxCue>();
            planner.Plan(plunge - 1, plunge, new List<SimEvent> { new SimEvent(SimEvent.EventKind.PlungeBegan, plunge, -1) }, first);
            List<FxCue> slides = Of(first, FxCue.Kind.Slide);
            Assert.That(slides, Is.Not.Empty, "gear sliding down the decks still out of the sea");
            ShipPose pose = sim.Schedule.PoseAt(plunge);
            foreach (FxCue slide in slides)
            {
                Assert.That(pose.WorldHeight(slide.Position + slide.Toward), Is.LessThan(pose.WorldHeight(slide.Position)), "downhill");
            }

            int span = Ticks.Rate * 6;
            HashSet<int> slid = new HashSet<int>();
            for (int tick = plunge + 1; tick <= plunge + span; tick++)
            {
                List<FxCue> cues = new List<FxCue>();
                planner.Plan(tick - 1, tick, new List<SimEvent>(), cues);
                foreach (FxCue slide in Of(cues, FxCue.Kind.Slide))
                {
                    slid.Add(slide.Tick);
                }
            }

            Assert.That(slid, Has.Count.EqualTo(span / CollapsePlanner.SlideTicks), "gear goes on sliding down the decks");
        }
    }
}
