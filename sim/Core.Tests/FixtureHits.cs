using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The Godot tests' explicit hits on the steamer, written out from
    /// tests/fixtures/sinking/hits/NAME.tres number for number (the fixtures are not exported
    /// to Data), and the helpers of tests/unit/sim_fixtures.gd that strike and bake one. Each
    /// call makes a fresh hit.
    /// </summary>
    public static class FixtureHits
    {
        /// <summary>hits/fast.tres.</summary>
        public static IcebergHit Fast() => Hit(20.0, 1, -19.0, 38.0, 1.0, 1.0, 0.15, 1.5);

        /// <summary>hits/show.tres.</summary>
        public static IcebergHit Show()
        {
            IcebergHit hit = Hit(20.0, 1, -19.0, 38.0, 1.2, 1.2, 0.15, 1.5);
            hit.Jammed = new List<string> { "wtd_hold" };
            hit.LeftOpen = new List<string> { "port_aft_cabins_s3" };
            return hit;
        }

        /// <summary>hits/late.tres.</summary>
        public static IcebergHit Late()
        {
            IcebergHit hit = Hit(20.0, 1, -19.0, 38.0, 1.2, 1.2, 0.6, 1.5);
            hit.Jammed = new List<string> { "wtd_hold" };
            hit.LeftOpen = new List<string> { "port_aft_cabins_s3" };
            return hit;
        }

        /// <summary>hits/steep.tres.</summary>
        public static IcebergHit Steep() => Hit(5.0, 1, 6.0, 13.0, 1.0, 1.0, 0.4, 1.5);

        /// <summary>
        /// SimFixtures.explicit_hit: the explicit hit on the steamer's side from one x to
        /// another along her, a depth under her waterline, a width as one even slit, biting in.
        /// </summary>
        public static IcebergHit Explicit(int side, double from, double to, double depth, double width, double bite)
        {
            IcebergHit hit = new IcebergHit();
            hit.Side = side;
            hit.StartX = from;
            hit.Length = to - from;
            hit.DepthStart = depth;
            hit.DepthEnd = depth;
            hit.Width = width;
            hit.Bite = bite;
            return hit;
        }

        /// <summary>SimFixtures.bake: the bake of an explicit hit on the steamer, its area scaled.</summary>
        public static SinkTimeline Bake(IcebergHit hit, double scale = 1.0)
        {
            IcebergHit struck = hit.Copy();
            struck.Width = hit.Width * scale;
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            SeaPhysics sea = TestData.Sea();
            HitDamage damage = HitMapper.MapExplicit(struck, structure, scenario.Hit!);
            return SinkTimeline.Bake(new SinkStepper(structure, damage, sea), sea, scenario.BakeCap);
        }

        private static IcebergHit Hit(
            double moment, int side, double startX, double length, double depthStart, double depthEnd, double width,
            double bite)
        {
            IcebergHit hit = new IcebergHit();
            hit.Moment = moment;
            hit.Side = side;
            hit.StartX = startX;
            hit.Length = length;
            hit.DepthStart = depthStart;
            hit.DepthEnd = depthEnd;
            hit.Width = width;
            hit.Bite = bite;
            return hit;
        }
    }
}
