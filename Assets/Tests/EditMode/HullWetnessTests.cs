using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her plating wet over the sea (HullWetness): wet from her keel to a lap over the sea's
    /// face where it meets her, no higher, at once; plating the sea draws down off drying over
    /// DrySeconds from when it was left; and her going down by the head wetting her plating higher forward.
    /// </summary>
    public class HullWetnessTests
    {
        private static MatchSim Sim()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
        }

        /// <summary>How high her plating shows wet at a column of a side: the top of its highest wet patch, or her keel's foot.</summary>
        private static double WetTo(HullWetness wetness, HullWetness.Side side, int column)
        {
            for (int row = wetness.Rows - 1; row >= 0; row--)
            {
                if (side.Shown[(column * wetness.Rows) + row] > 0)
                {
                    return wetness.Bottom + ((row + 1) * HullWetness.Row);
                }
            }

            return wetness.Bottom;
        }

        private static void StepAll(HullWetness wetness, int tick)
        {
            for (int round = 0; round < HullWetness.Round + 1; round++)
            {
                wetness.Step(tick);
            }
        }

        [Test]
        public void APatchDriesOverDrySeconds()
        {
            int dry = (int)(HullWetness.DrySeconds * Ticks.Rate);
            Assert.That(HullWetness.Level(-1, 100), Is.EqualTo(0), "never wet");
            Assert.That(HullWetness.Level(100, 100), Is.EqualTo(HullWetness.Levels), "soaked");
            Assert.That(HullWetness.Level(100, 100 + (dry / 2)), Is.InRange(HullWetness.Levels / 2, (HullWetness.Levels / 2) + 1), "half dry");
            Assert.That(HullWetness.Level(100, 100 + dry), Is.EqualTo(0), "dry");
        }

        [Test]
        public void AfloatHerPlatingIsWetToALapOverTheSea()
        {
            MatchSim sim = Sim();
            HullWetness wetness = new HullWetness(sim.Config.Ship, sim.Schedule);
            Assert.That(wetness.Sides.Count, Is.EqualTo(2), "a side each way");
            StepAll(wetness, 1);
            ShipPose pose = sim.Schedule.PoseAt(1);
            int middle = wetness.Columns / 2;
            foreach (HullWetness.Side side in wetness.Sides)
            {
                Vec3 at = new Vec3(wetness.X(middle), 0.0, side.Out[middle]);
                double sea = pose.HeightOf(0.0, at);
                Assert.That(WetTo(wetness, side, middle), Is.EqualTo(sea + HullWetness.Reach).Within(HullWetness.Row * 1.01), "wet to a lap over the sea");
                Assert.That(side.Shown[middle * wetness.Rows], Is.EqualTo(HullWetness.Levels), "wet under the sea");
            }
        }

        [Test]
        public void WhatTheSeaDrawsDownOffDriesSlowly()
        {
            MatchSim sim = Sim();
            HullWetness wetness = new HullWetness(sim.Config.Ship, sim.Schedule);
            StepAll(wetness, 1);
            HullWetness.Side side = wetness.Sides[0];
            int column = wetness.Columns / 2;
            int sea = side.Sea[column];
            Assert.That(sea, Is.GreaterThan(0), "the sea meets her side");

            // The sea drawn down off her: the patch it left is as wet as it was, then dries.
            side.Sea[column] = sea + 10;
            side.Highest[column] = sea + 10;
            StepAll(wetness, 2);
            Assert.That(side.Shown[(column * wetness.Rows) + sea + 5], Is.EqualTo(HullWetness.Levels), "just left by the sea");
            Assert.That(side.WetAt[(column * wetness.Rows) + sea + 5], Is.EqualTo(2), "left by the sea now, to dry from now (Level)");
            Assert.That(side.Shown[(column * wetness.Rows) + sea], Is.EqualTo(HullWetness.Levels), "still wet under the sea's lap");
        }

        [Test]
        public void GoingDownByTheHeadWetsHerHigherForward()
        {
            MatchSim sim = Sim();
            HullWetness wetness = new HullWetness(sim.Config.Ship, sim.Schedule);
            StepAll(wetness, 1);
            HullWetness.Side side = wetness.Sides[0];
            int forward = (wetness.Columns * 3) / 4;
            double before = WetTo(wetness, side, forward);
            int late = (int)(300.0 * Ticks.Rate);
            Assume.That(SinkingFx.Whole(sim.Schedule.PoseAt(late)), Is.True, "she is whole at 5:00");
            StepAll(wetness, late);
            Assert.That(sim.Schedule.PoseAt(late).TrimDeg, Is.Not.EqualTo(0.0), "she is trimmed");
            Assert.That(WetTo(wetness, side, forward), Is.GreaterThan(before + 0.5), "her forward plating wet higher as she goes down by the head");
        }

        [Test]
        public void ClearingDriesHerAgain()
        {
            MatchSim sim = Sim();
            HullWetness wetness = new HullWetness(sim.Config.Ship, sim.Schedule);
            StepAll(wetness, 1);
            wetness.Clear();
            foreach (HullWetness.Side side in wetness.Sides)
            {
                Assert.That(side.Shown, Has.All.EqualTo((byte)0));
            }
        }
    }
}
