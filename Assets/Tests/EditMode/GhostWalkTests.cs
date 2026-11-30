using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Data;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The ghost (GhostWalk), held to the Godot game's tests of it (test_ghost_walk.gd): it
    /// walks and jumps by a live seat's own rules — tick for tick where a seat in the match
    /// goes —, railings and walls hold it, it takes a stair, water neither slows nor drowns it,
    /// no heel slides it, it starts only where something of her is under it and is done once
    /// off her or with its piece gone; and it is presentation only: a match steps to the same
    /// snapshots with one walking and shoving.
    /// </summary>
    public class GhostWalkTests
    {
        private static readonly string Root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static readonly string DataRoot = Path.Combine(Root, "Data");

        /// <summary>The flat deck (Data/ships/flat_deck): x -15…15, z -4…4, railed along her sides with a gap at x 2…4.</summary>
        private static ShipLayout FlatDeck()
        {
            JsonValue value = Json.Parse(File.ReadAllText(Path.Combine(DataRoot, "ships", "flat_deck.json")));
            ShipLayout layout = ShipLoaders.ReadShipLayout(value, "ships/flat_deck.json", new PropKinds(DataRoot));
            layout.ResourceName = "flat_deck";
            return layout;
        }

        private static SinkScenario Scenario(params double[][] rows)
        {
            SinkScenario made = new SinkScenario();
            List<SinkKeyframe> keyframes = new List<SinkKeyframe>();
            foreach (double[] row in rows)
            {
                keyframes.Add(new SinkKeyframe { At = row[0], Sink = row[1], TrimDeg = row[2], HeelDeg = row[3] });
            }

            made.Keyframes = keyframes;
            return made;
        }

        /// <summary>The Godot tests' SimFixtures.sim: a match on a layout — the flat deck — calm unless a sinking is given.</summary>
        private static MatchSim Sim(int seats, SinkScenario? sinking = null, ShipLayout? layout = null)
        {
            BrawlRules rules = BrawlRules.LoadDefault(DataRoot);
            return MatchSim.Create(new MatchConfig(
                DataRoot, 1, seats, rules, layout ?? FlatDeck(), sinking ?? Scenario(new[] { 0.0, 0.0, 0.0, 0.0 })));
        }

        /// <summary>SimFixtures.place: a seat standing at a point, at rest, looking along her bow.</summary>
        private static void Place(MatchSim sim, int seat, Vec3 pos)
        {
            PlayerState player = sim.State.Seats[seat];
            player.Pos = pos.Held();
            player.Vel = Vec3.Zero;
            player.LastLook = InputFrame.QuantizeYaw(0.0);
            player.Facing = InputFrame.YawAngle(player.LastLook);
            player.Body = PlayerState.PlayerBody.Grounded;
            player.Surface = sim.Surfaces.Under(player.Pos, sim.Config.Rules.StepHeight);
        }

        /// <summary>A frame moving along a move in the ship plane, looking along +x.</summary>
        private static InputFrame Frame(Vec2 move, int buttons = 0)
        {
            return new InputFrame(0, 0, InputFrame.Quantize(move), buttons, 0);
        }

        private static GhostWalk Ghost(MatchSim sim, Vec3 at)
        {
            GhostWalk ghost = new GhostWalk(sim.Config, sim.Schedule);
            Assert.That(ghost.Start(sim.Snapshot(), at, 0, Vec3.Right), Is.True, "it stands on her");
            return ghost;
        }

        private static void Walk(GhostWalk ghost, MatchSim sim, Vec2 move, int ticks)
        {
            for (int tick = 0; tick < ticks; tick++)
            {
                Assert.That(ghost.Walk(sim.Snapshot(), Frame(move)), Is.True, "still on her");
            }
        }

        [Test]
        public void ItWalksAndJumpsAsALiveSeatDoes()
        {
            MatchSim sim = Sim(2);
            Place(sim, 0, Vec3.Zero);
            Place(sim, 1, new Vec3(-12.0, 0.0, 0.0));
            GhostWalk ghost = Ghost(sim, Vec3.Zero);
            double risen = 0.0;
            for (int tick = 0; tick < 45; tick++)
            {
                InputFrame frame = Frame(new Vec2(1.0, 0.3), tick == 5 ? InputFrame.Jump : 0);
                Assert.That(ghost.Walk(sim.Snapshot(), frame), Is.True);
                sim.Step(new InputFrame?[] { frame, null });
                PlayerState seat = sim.State.Seats[0];
                Assert.That(ghost.Body!.Pos, Is.EqualTo(seat.Pos), "tick " + tick + ": where the seat is");
                Assert.That(ghost.Body.Body, Is.EqualTo(seat.Body));
                risen = System.Math.Max(risen, ghost.Body.Pos.Y);
            }

            Assert.That(risen, Is.EqualTo(sim.Config.Rules.JumpHeight).Within(0.05), "it jumped a seat's jump");
            Assert.That(ghost.Body!.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "and landed");
        }

        [Test]
        public void WaterNeitherSlowsNorDrownsIt()
        {
            MatchSim drySim = Sim(2);
            GhostWalk dry = Ghost(drySim, Vec3.Zero);
            MatchSim sunkSim = Sim(2, Scenario(new[] { 0.0, 4.0, 0.0, 0.0 }));
            Assert.That(sunkSim.Schedule.PoseAt(0).WaterHeight(Vec3.Zero), Is.GreaterThan(0.5), "her deck is under");
            GhostWalk sunk = Ghost(sunkSim, Vec3.Zero);
            for (int tick = 0; tick < 30; tick++)
            {
                Assert.That(dry.Walk(drySim.Snapshot(), Frame(Vec2.Right)), Is.True);
                Assert.That(sunk.Walk(sunkSim.Snapshot(), Frame(Vec2.Right)), Is.True);
            }

            Assert.That(sunk.Body!.Pos, Is.EqualTo(dry.Body!.Pos), "no slower under water");
            Assert.That(sunk.Body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "on its feet, never swimming");
        }

        [Test]
        public void AHeeledDeckNeverSlidesIt()
        {
            foreach (double heel in new[] { 25.0, 40.0 })
            {
                foreach (double sink in new[] { 0.0, 4.0 })
                {
                    string label = "heel " + heel + ", sink " + sink;
                    MatchSim sim = Sim(2, Scenario(new[] { 0.0, sink, 0.0, heel }));
                    GhostWalk ghost = Ghost(sim, Vec3.Zero);
                    Vec3 stood = ghost.Body!.Pos;
                    Walk(ghost, sim, Vec2.Zero, 60);
                    Assert.That((ghost.Body.Pos - stood).Length(), Is.LessThan(1e-4), label + ": left alone");
                    Walk(ghost, sim, Vec2.Right, 20);
                    Assert.That(ghost.Body.Pos.X, Is.GreaterThan(stood.X + 1.0), label + ": it walks");
                    Assert.That(ghost.Body.Pos.Z, Is.EqualTo(stood.Z).Within(1e-4), label + ": straight across");
                    Walk(ghost, sim, Vec2.Zero, 10);
                    Vec3 stopped = ghost.Body.Pos;
                    Walk(ghost, sim, Vec2.Zero, 30);
                    Assert.That((ghost.Body.Pos - stopped).Length(), Is.LessThan(1e-4), label + ": let go");
                }
            }
        }

        [Test]
        public void RailingsHoldItAndOffHerItIsDone()
        {
            MatchSim sim = Sim(2);
            GhostWalk ghost = Ghost(sim, Vec3.Zero);
            double edge = FlatDeck().Platforms[0].Area.End.Y;
            Walk(ghost, sim, new Vec2(0.0, 1.0), 60);
            Assert.That(ghost.Body!.Pos.Z, Is.LessThan(edge), "held inside the railing");
            Assert.That(ghost.Body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            bool walked = true;
            for (int tick = 0; tick < 120 && walked; tick++)
            {
                walked = ghost.Walk(sim.Snapshot(), Frame(Vec2.Right));
            }

            Assert.That(walked, Is.False, "off the end of her deck");
            Assert.That(ghost.Active, Is.False, "and the view no longer its");
        }

        [Test]
        public void AWallHoldsIt()
        {
            ShipLayout layout = FlatDeck();
            layout.Blockers.Add(new ShipBlocker
            {
                Shape = ShipBlocker.BlockerShape.Box,
                Area = new Rect2(3.0, -4.0, 1.0, 8.0),
                Bottom = 0.0,
                Top = 2.5,
            });
            MatchSim sim = Sim(2, null, layout);
            GhostWalk ghost = Ghost(sim, Vec3.Zero);
            Walk(ghost, sim, Vec2.Right, 60);
            Assert.That(ghost.Body!.Pos.X, Is.LessThan(3.0 - sim.Config.Rules.BodyRadius + 0.01), "held this side of the wall");
            Assert.That(ghost.Body.Pos.X, Is.GreaterThan(2.0), "up against it");
            for (int tick = 0; tick < 30; tick++)
            {
                ghost.Walk(sim.Snapshot(), Frame(Vec2.Right, tick % 10 == 0 ? InputFrame.Jump : 0));
            }

            Assert.That(ghost.Body.Pos.X, Is.LessThan(3.0), "it never jumps over a wall it cannot clear");
        }

        [Test]
        public void ItTakesAStair()
        {
            ShipLayout layout = FlatDeck();
            layout.Ramps.Add(new ShipRamp
            {
                Area = new Rect2(0.0, -1.0, 3.0, 2.0),
                Axis = ShipRamp.RampAxis.X,
                StartHeight = 0.0,
                EndHeight = 1.0,
            });
            layout.Platforms.Add(new ShipPlatform { Name = "landing", Area = new Rect2(3.0, -2.0, 5.0, 4.0), Height = 1.0 });
            MatchSim sim = Sim(2, null, layout);
            GhostWalk ghost = Ghost(sim, new Vec3(-2.0, 0.0, 0.0));
            Walk(ghost, sim, Vec2.Right, 40);
            Assert.That(ghost.Body!.Pos.X, Is.GreaterThan(3.5), "up the stair");
            Assert.That(ghost.Body.Pos.Y, Is.EqualTo(1.0).Within(1e-6), "and on the landing at its head");
            Assert.That(ghost.Body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
        }

        [Test]
        public void ItStartsOnlyOnHer()
        {
            MatchSim sim = Sim(2);
            GhostWalk ghost = new GhostWalk(sim.Config, sim.Schedule);
            Assert.That(ghost.Start(sim.Snapshot(), new Vec3(0.0, 0.0, 30.0), 0, Vec3.Right), Is.False);
            Assert.That(ghost.Active, Is.False, "in the sea off her, no ghost");
            Assert.That(ghost.Start(sim.Snapshot(), new Vec3(1.0, 0.8, 0.5), 0, Vec3.Right), Is.True);
            Assert.That(ghost.Active, Is.True);
            Assert.That(ghost.Body!.Pos, Is.EqualTo(new Vec3(1.0, 0.0, 0.5)), "on her deck under that spot");
            Assert.That(ghost.Body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(ghost.Look.Yaw, Is.EqualTo(0.0).Within(1e-5), "looking where it was asked to");
            Assert.That(ghost.Stature(), Is.EqualTo(1.0), "standing a seat's height");
            Assert.That(ghost.Start(new Dictionary<string, object>(), Vec3.Zero, 0, Vec3.Right), Is.False, "nothing to stand on");
        }

        [Test]
        public void ItsTicksAreTheFramesSeconds()
        {
            MatchSim sim = Sim(2);
            GhostWalk ghost = Ghost(sim, Vec3.Zero);
            Vec3 from = ghost.Body!.Pos;
            Assert.That(ghost.Advance(sim.Snapshot(), Ticks.SecondsPerTick * 0.5), Is.True);
            Assert.That(ghost.Body.Pos, Is.EqualTo(from), "half a tick walks nothing yet");
            Assert.That(ghost.Feet(), Is.EqualTo(from));
        }

        [Test]
        public void AMatchIsTheSameWithAGhostWalkingAndShoving()
        {
            SinkScenario sinking = Scenario(new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 4.0, 4.0, 2.0, 3.0 });
            MatchSim alone = Sim(3, sinking);
            MatchSim watched = Sim(3, sinking);
            GhostWalk ghost = Ghost(watched, new Vec3(2.0, 0.0, 1.0));
            for (int tick = 0; tick < 150; tick++)
            {
                InputFrame?[] row =
                {
                    Frame(new Vec2(1.0, 0.5), tick % 20 == 0 ? InputFrame.Jump : 0),
                    new InputFrame(1, 0, InputFrame.Quantize(new Vec2(-0.5, 1.0)), tick % 15 == 0 ? InputFrame.Shove : 0, 0),
                    null,
                };
                alone.Step(row);
                ghost.Walk(watched.Snapshot(), Frame(new Vec2(-1.0, 0.2), InputFrame.Jump | (tick % 2 == 0 ? InputFrame.Shove : 0)));
                Assert.That(ghost.Body!.Action, Is.EqualTo(PlayerState.PlayerAction.Idle), "it never shoves");
                watched.Step(row);
                Assert.That(
                    SnapshotDigest.Quantized(watched.Snapshot()),
                    Is.EqualTo(SnapshotDigest.Quantized(alone.Snapshot())),
                    "tick " + tick + " is the same with a ghost walking");
            }
        }

        [Test]
        public void ItLeavesOnceItsPieceIsGone()
        {
            string fixtures = Path.Combine(Root, "sim", "Core.Tests", "Fixtures");
            MatchConfig config = MatchConfig.FromRules(
                MatchRules.Load(DataRoot), 2, 2, "steamer_weak", new Fleet(DataRoot, Path.Combine(fixtures, "ships")));
            config.CountdownTicks = 0;
            MatchSim sim = MatchSim.Create(config);
            SinkSchedule schedule = sim.Schedule;
            Assert.That(schedule.PieceCount(), Is.GreaterThan(1), "her pinned seed breaks her");
            int piece = -1;
            int gone = -1;
            for (int index = 1; index < schedule.PieceCount(); index++)
            {
                int at = schedule.PieceGoneTick(index);
                if (at > 0 && (gone < 0 || at < gone))
                {
                    piece = index;
                    gone = at;
                }
            }

            Assert.That(piece, Is.GreaterThan(0), "a piece of her goes");

            // Her as the snapshot would have her the tick before that piece goes, every piece upright.
            Dictionary<string, object> before = new Dictionary<string, object>(sim.Snapshot());
            List<int> up = new List<int>();
            for (int index = 0; index < schedule.PieceCount(); index++)
            {
                up.Add((int)Faces.Up.Deck);
            }

            before["up"] = up;
            before["tick"] = gone - 1;
            ShipLayout ship = config.Ship;
            Vec2 span = schedule.SpanOf(piece);
            GhostWalk ghost = new GhostWalk(config, schedule);
            bool stood = false;
            foreach (ShipPlatform platform in ship.Platforms)
            {
                Vec2 middle = platform.Area.GetCenter();
                if (middle.X > span.X + 1.0 && middle.X < span.Y - 1.0
                    && ghost.Start(before, new Vec3(middle.X, platform.Height + 0.1, middle.Y), piece, Vec3.Right))
                {
                    stood = true;
                    break;
                }
            }

            Assert.That(stood, Is.True, "it stands on that piece before it goes");
            Dictionary<string, object> after = new Dictionary<string, object>(before) { ["tick"] = gone };
            Assert.That(ghost.Walk(after, Frame(Vec2.Zero)), Is.False, "its piece gone");
            Assert.That(ghost.Active, Is.False, "and the view no longer its");
        }
    }
}
