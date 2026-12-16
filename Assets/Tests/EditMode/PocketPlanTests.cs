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
    /// Her pockets' air as drawn (PocketPlan; the Godot game's test_inner_water_pockets): the
    /// cells a frame walks, the bubbles over a pocket leaking up through the sea, the burst
    /// where one goes free, and the light up into the pocket an eye is in — on the steamer,
    /// seed 55, whose forward hold holds air by 06:30 and lets it out at 06:58, and whose
    /// deckhouse cabins hold theirs at 08:00.
    /// </summary>
    public class PocketPlanTests
    {
        private ShipStructure _structure = null!;
        private SinkSchedule _schedule = null!;

        [OneTimeSetUp]
        public void Steamer()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            // Seed 55 traps air in her forward hold and her deckhouse cabins, as 1701 did before
            // her wounds were drawn from causes (the Rust game's ADR 0146).
            MatchConfig config = new MatchChoices { Ship = "steamer" }.WithSeed("55").Config(rules)!;
            _structure = config.Ship.Structure!;
            _schedule = config.Schedule();
        }

        private PocketPlan Plan()
        {
            return new PocketPlan(_structure, _schedule.Passages(), _schedule.Failing());
        }

        private static void Found(PocketPlan plan, ShipPose pose, List<PocketPlan.Bubbles> leaks, List<PourPlan.Burst> vents)
        {
            plan.Find(pose, pose.Levels, pose.Transform.Basis.Row1, pose.Transform.Origin.Y, leaks, vents);
        }

        [Test]
        public void AFrameWalksTheCellsHeldNowAndLast()
        {
            List<int> walk = new List<int>();
            PocketPlan.Walk(new List<int> { 2, 5, 9 }, new List<int> { 1, 5, 12 }, walk);
            Assert.That(walk, Is.EqualTo(new[] { 1, 2, 5, 9, 12 }));
            PocketPlan.Walk(new List<int>(), new List<int> { 4 }, walk);
            Assert.That(walk, Is.EqualTo(new[] { 4 }), "a pocket just gone is walked once more, to vent");
        }

        [Test]
        public void HerForwardHoldLeaksItsAirUpThroughTheSea()
        {
            ShipPose pose = _schedule.PoseAt(Ticks.FromSeconds(390.0));
            int hold = _structure.CellNamed("hold_fwd_top");
            Assert.That(pose.Pockets[hold], Is.GreaterThan(0.0), "seed 55 traps air in her forward hold");
            List<PocketPlan.Bubbles> leaks = new List<PocketPlan.Bubbles>();
            List<PourPlan.Burst> vents = new List<PourPlan.Burst>();
            Found(Plan(), pose, leaks, vents);
            Assert.That(leaks.Exists(leak => leak.Cell == hold), Is.True);
            PocketPlan.Bubbles bubbles = leaks.Find(leak => leak.Cell == hold);
            Assert.That(bubbles.Outdoor, Is.True, "over her sunk forecastle, on the sea");
            Assert.That(pose.WorldHeight(bubbles.At), Is.EqualTo(PourPlan.FrothLift).Within(1e-6), "on the sea's face");
            Assert.That(vents, Is.Empty);
            Assert.That(leaks.Count, Is.LessThanOrEqualTo(PocketPlan.Leaks));
        }

        [Test]
        public void HerForwardHoldsAirBurstsOutAsItGoesFree()
        {
            PocketPlan plan = Plan();
            int hold = _structure.CellNamed("hold_fwd_top");
            List<PocketPlan.Bubbles> leaks = new List<PocketPlan.Bubbles>();
            List<PourPlan.Burst> vents = new List<PourPlan.Burst>();
            int freed = -1;
            for (int tick = Ticks.FromSeconds(415.0); tick < Ticks.FromSeconds(425.0); tick++)
            {
                ShipPose pose = _schedule.PoseAt(tick);
                leaks.Clear();
                Found(plan, pose, leaks, vents);
                if (freed == -1 && pose.Pockets[hold] <= 0.0)
                {
                    freed = tick;
                    break;
                }
            }

            Assert.That(freed, Is.Not.EqualTo(-1), "the air is let out by 07:05");
            Assert.That(vents.Count, Is.EqualTo(1), "one burst, as it goes free");
            Assert.That(vents[0].Width, Is.EqualTo(PocketPlan.VentBurst));
        }

        [Test]
        public void AnEyeInAPocketIsLitFromUnderItsWater()
        {
            ShipPose pose = _schedule.PoseAt(Ticks.FromSeconds(480.0));
            int cabins = _structure.CellNamed("deckhouse_cabins");
            Assert.That(pose.Pockets[cabins], Is.GreaterThan(0.0));
            PocketPlan plan = Plan();
            Vec3 up = pose.Transform.Basis.Row1;
            double rise = pose.Transform.Origin.Y;
            Vec3 eye = new Vec3(-4.3, 0.0, 0.0) + (up.Normalized() * 1.6);
            Assert.That(plan.Lit(pose, pose.Levels, up, rise, eye, out Vec3 at, out double reach), Is.True);
            Assert.That(up.Dot(at) + rise, Is.EqualTo(pose.Levels[cabins] + PourPlan.FrothLift).Within(1e-6), "on its water");
            Assert.That(reach, Is.InRange(PocketPlan.ReachLeast, PocketPlan.ReachMost));
            Assert.That(plan.Lit(pose, pose.Levels, up, rise, new Vec3(-20.0, 3.0, 0.0), out _, out _), Is.False, "out on her poop, no pocket");
        }
    }
}
