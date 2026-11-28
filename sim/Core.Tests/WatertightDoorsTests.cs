using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_watertight_doors.gd. The watertight doors
    /// (§5b.2, SH26): the ship slides them shut at the hit over their shut time — physics
    /// seconds, on her paced clock (Q20) — a jammed one stays open, and a shutting door is a
    /// sliding blocker that pushes anyone in its gap to the side their centre is on — then
    /// holds them there, as a wall does.
    /// </summary>
    public class WatertightDoorsTests
    {
        /// <summary>The doorway in the engine room's after bulkhead: x of its wall.</summary>
        private const double WallX = -3.0;

        /// <summary>A steamer match of so many seats struck by the fast hit, with doors jammed open.</summary>
        private static MatchSim Sim(int seats, List<string>? jammed = null)
        {
            SinkScenario scenario = TestData.Scenario("steamer_open_sea").Copy();
            IcebergHit hit = TestData.Hit("fast").Copy();
            hit.Jammed = jammed ?? new List<string>();
            scenario.ExplicitHit = hit;
            return Sims.Sim(seats, scenario, TestData.Layout("steamer"));
        }

        private static double Shut(Dictionary<string, double> doors, string door)
        {
            return doors.TryGetValue(door, out double shut) ? shut : 0.0;
        }

        [Test]
        public void DoorsShutOverTheirShutTimeAndAJammedOneStaysOpen()
        {
            MatchSim sim = Sim(1);
            int hit = sim.Schedule.HitTick();

            // A tick past her 20th physics second: its tick, rounded, may stand a hair before it.
            int shutAt = sim.Schedule.PhysicsTick(20.0) + 1;
            Assert.That(sim.Schedule.PoseAt(hit - 1).DoorsShut, Is.Empty, "open until the hit");
            Dictionary<string, double> half = sim.Schedule.PoseAt(sim.Schedule.PhysicsTick(10.0)).DoorsShut;
            Assert.That(Shut(half, "wtd_engine"), Is.EqualTo(0.5).Within(0.01), "half shut halfway");
            Assert.That(Shut(sim.Schedule.PoseAt(shutAt).DoorsShut, "wtd_engine"), Is.EqualTo(1.0));
            MatchSim jammed = Sim(1, new List<string> { "wtd_engine" });
            Dictionary<string, double> later =
                jammed.Schedule.PoseAt(jammed.Schedule.PhysicsTick(20.0) + 1).DoorsShut;
            Assert.That(later.ContainsKey("wtd_engine"), Is.False, "jammed, it never moves");
            Assert.That(Shut(later, "wtd_hold"), Is.EqualTo(1.0), "the other shuts");
        }

        [Test]
        public void AShuttingDoorPushesABodyToTheSideItsCentreIsOn()
        {
            BrawlRules rules = TestData.Rules();
            foreach (double side in new[] { 1.0, -1.0 })
            {
                MatchSim sim = Sim(2);
                int hit = sim.Schedule.HitTick();
                sim.State.Tick = hit;
                sim.State.Phase = MatchState.MatchPhase.Live;

                // In the doorway, a hair to one side of the wall's line, in the leaf's path.
                Vec3 at = new Vec3(WallX + (side * 0.05), -2.6, -0.3);
                Sims.Place(sim, 0, at);
                Sims.Place(sim, 1, new Vec3(-17.0, 1.2, 0.0));
                Sims.Step(sim, sim.Schedule.PhysicsTick(20.0) - hit + 1);
                PlayerState body = sim.State.Seats[0];

                // Pushed out of the leaf's path to its own side — and, the deck trimming as she
                // floods (SH27), free to slide on along it.
                Assert.That(
                    (body.Pos.X - WallX) * side,
                    Is.GreaterThanOrEqualTo(rules.BodyRadius - 0.02),
                    "side " + side + ": out of its way");

                // Shut, it holds: walking at it, the body stays on its side.
                InputFrame through = Sims.Frame(0, new Vec2(-side, 0.0));
                Sims.Step(sim, through, Ticks.Rate);
                Assert.That(
                    (body.Pos.X - WallX) * side,
                    Is.GreaterThanOrEqualTo(rules.BodyRadius - 0.02),
                    "side " + side + ": held");
            }
        }

        [Test]
        public void AShutDoorHidesAndStopsAShove()
        {
            MatchSim sim = Sim(2);
            BrawlRules rules = TestData.Rules();
            Vec3 before = new Vec3(WallX - 0.6, -2.6, 0.0);
            Vec3 behind = new Vec3(WallX + 0.6, -2.6, 0.0);
            sim.Surfaces.Honour(sim.Schedule.PoseAt(0));
            Assert.That(sim.Surfaces.Blocked(before, behind, rules.BodyHeight, rules.StepHeight), Is.False);
            Vec3 eyes = Vec3.Up * 1.6;
            Assert.That(sim.Surfaces.LineOfSight(before + eyes, behind + eyes, sim.Pose()), Is.True);
            ShipPose shut = sim.Schedule.PoseAt(sim.Schedule.PhysicsTick(30.0));
            sim.Surfaces.Honour(shut);
            Assert.That(sim.Surfaces.Blocked(before, behind, rules.BodyHeight, rules.StepHeight), Is.True);
            Assert.That(sim.Surfaces.LineOfSight(before + eyes, behind + eyes, shut), Is.False);
        }

        [Test]
        public void ADoorGivenWayNeitherHoldsABodyNorHidesAShove()
        {
            MatchSim sim = Sim(2);
            BrawlRules rules = TestData.Rules();
            Vec3 before = new Vec3(WallX - 0.6, -2.6, 0.0);
            Vec3 behind = new Vec3(WallX + 0.6, -2.6, 0.0);
            Vec3 eyes = Vec3.Up * 1.6;
            int later = sim.Schedule.PhysicsTick(30.0);
            ShipPose shut = sim.Schedule.PoseAt(later);
            Assert.That(Shut(shut.DoorsShut, "wtd_engine"), Is.EqualTo(1.0), "shut");
            sim.Surfaces.Honour(shut);
            Assert.That(sim.Surfaces.Blocked(before, behind, rules.BodyHeight, rules.StepHeight), Is.True);
            Assert.That(sim.Surfaces.LineOfSight(before + eyes, behind + eyes, shut), Is.False);
            ShipPose burst = TestData.CopyOf(shut);
            burst.Opened["wtd_engine"] = 2;
            sim.Surfaces.Honour(burst);
            Assert.That(sim.Surfaces.Blocked(before, behind, rules.BodyHeight, rules.StepHeight), Is.False);
            Assert.That(sim.Surfaces.LineOfSight(before + eyes, behind + eyes, burst), Is.True);
            ShipPose weeping = TestData.CopyOf(shut);
            weeping.Opened["wtd_engine"] = 1;
            sim.Surfaces.Honour(weeping);
            Assert.That(
                sim.Surfaces.Blocked(before, behind, rules.BodyHeight, rules.StepHeight),
                Is.True,
                "a leaking door still holds");
        }
    }
}
