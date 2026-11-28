using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_funnel_strike.gd. A funnel coming down knocks
    /// down every body in the strip it lands across on the tick it lands (SH31, D12): a rule,
    /// as a crate's impact is — staggered, sent out of the strip to the side its centre is on,
    /// no brace taking anything off — and nothing else.
    /// </summary>
    public class FunnelStrikeTests
    {
        private const long Seed = 1701;

        /// <summary>
        /// A funnel 5 m tall and 0.5 m round standing at the flat deck's middle, falling
        /// toward her bow and landing on a tick.
        /// </summary>
        private static FunnelFall Fall(int tick)
        {
            ShipFitting funnel = new ShipFitting();
            funnel.Kind = ShipFitting.FittingKind.Funnel;
            funnel.Name = "funnel";
            funnel.Base = Vec3.Zero;
            funnel.Height = 5.0;
            funnel.Radius = 0.5;
            return new FunnelFall(funnel, new Vec2(1.0, 0.0), tick - 60, tick - 30, tick);
        }

        [Test]
        public void BodiesInTheStripAreKnockedDownAsItLands()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = MatchSim.Create(TestData.Config(4, null, Seed));
            Sims.Place(sim, 0, new Vec3(2.0, 0.0, 0.3));
            Sims.Place(sim, 1, new Vec3(4.0, 0.0, -0.4));
            Sims.Place(sim, 2, new Vec3(2.0, 0.0, 2.5));
            Sims.Place(sim, 3, new Vec3(7.0, 0.0, 0.0));
            sim.State.Seats[1].Bracing = true;
            Hazards hazards = new Hazards(sim.Config, sim.Surfaces);
            int tick = sim.State.Tick;
            ShipPose pose = TestData.CopyOf(sim.Pose());
            pose.Falls = new List<FunnelFall> { Fall(tick + 1) };
            List<SimEvent> events = new List<SimEvent>();
            hazards.Step(sim.State, pose, tick, events);
            Assert.That(events.Count, Is.EqualTo(0), "nothing before it lands");
            hazards.Step(sim.State, pose, tick + 1, events);
            List<int> struck = new List<int>();
            foreach (SimEvent simEvent in events)
            {
                if (simEvent.Kind == SimEvent.EventKind.KnockedDown)
                {
                    struck.Add(simEvent.Seat);
                }
            }

            Assert.That(struck, Is.EqualTo(new[] { 0, 1 }), "the two in its strip, in seat order");
            int stagger = Ticks.FromSeconds(rules.StruckStagger);
            foreach (int seat in new[] { 0, 1 })
            {
                PlayerState player = sim.State.Seats[seat];
                Assert.That(player.StaggerTicks, Is.EqualTo(stagger), "seat " + seat + " staggered");
                Assert.That(player.Bracing, Is.False, "seat " + seat + "'s brace broken");
                Vec3 sent = player.IsFrozen() ? player.HeldVel : player.Vel;
                double aside = player.Pos.Z > 0.0 ? 1.0 : -1.0;
                Assert.That(sent.Z, Is.EqualTo(aside * rules.StruckKnockback).Within(1e-4), "out to its side");
                Assert.That(sent.X, Is.EqualTo(0.0).Within(1e-4), "never along the strip");
            }

            foreach (int seat in new[] { 2, 3 })
            {
                Assert.That(sim.State.Seats[seat].StaggerTicks, Is.EqualTo(0), "seat " + seat + " clear of it");
            }
        }
    }
}
