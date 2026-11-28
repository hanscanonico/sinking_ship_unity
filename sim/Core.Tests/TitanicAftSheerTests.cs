using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_aft_sheer.gd, test for test. The
    /// Titanic's D deck aft of bulkhead N stands where her plates stand it (#399, #503).
    /// Plate III's D deck line crosses her bulkheads at their measured tops (the generator's
    /// BULKHEADS: "up to the underside of D deck", BOT), and each stretch of her deck aft of N
    /// stands at the top of the bulkhead forward of it, on the decks' 1/16 m grain under it:
    /// aft of N at N's, aft of O at O's, and aft of P at P's. Her deck at P's top runs on
    /// forward of P through her third-class entrance to the third-class W.C.s' forward face
    /// (tools/gen_titanic.py's D_STEP_P), where her third-class stairway up rises from it, so
    /// each bulkhead stands up to the deck aft of it, and P to the deck either side of it. A
    /// flight stands as a solid wedge on its foot's deck: under that stairway's run forward of
    /// the step a solid carries it down to the deck aft of O.
    /// </summary>
    public class TitanicAftSheerTests
    {
        /// <summary>The decks' grain, in metres.</summary>
        private const double Grain = 1.0 / 16.0;

        /// <summary>Her load waterline under C deck, and a foot, in metres (BOT: 30 ft 6 in).</summary>
        private const double LoadWl = -30.5 * 0.3048;
        private const double Ft = 0.3048;

        /// <summary>Her sheer's step forward of P: the third-class W.C.s' forward face (d.py, px 1420.5).</summary>
        private const double StepP = -113.3125;

        /// <summary>
        /// Each bulkhead aft of M her plate reads D deck crossing, its top in feet over her load
        /// waterline (R32: Plate III, less the 0.9 ft its lines stand over the inquiry's heights).
        /// </summary>
        private static readonly KeyValuePair<string, double>[] Tops =
        {
            new KeyValuePair<string, double>("n", 20.9),
            new KeyValuePair<string, double>("o", 21.7),
            new KeyValuePair<string, double>("p", 23.5),
        };

        private const double Slack = 1e-3;

        private ShipLayout _layout = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Fleet().Layout("titanic")!;
        }

        private ShipWall? Bulkhead(string letter)
        {
            foreach (ShipWall wall in _layout.Structure!.Walls)
            {
                if (wall.Name == "bulkhead_" + letter)
                {
                    return wall;
                }
            }

            return null;
        }

        /// <summary>A bulkhead's measured top on the decks' grain under it.</summary>
        private double GrainTop(string letter)
        {
            return System.Math.Floor((Bulkhead(letter)!.Top / Grain) + 1e-6) * Grain;
        }

        /// <summary>
        /// D deck's heights where its platforms' middles stand between x aft and fore, each
        /// once: those under a flight's run when under (her deck under the third-class stairway
        /// up to C deck, its run over her step forward of P), else the rest.
        /// </summary>
        private List<double> DDeck(double aft, double fore, bool under = false)
        {
            List<double> heights = new List<double>();
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                double middle = platform.Area.GetCenter().X;
                if (platform.Name == "D deck" && aft < middle && middle < fore)
                {
                    if (UnderAFlight(platform) == under && !heights.Contains(platform.Height))
                    {
                        heights.Add(platform.Height);
                    }
                }
            }

            return heights;
        }

        /// <summary>Whether a flight's run stands over the middle of a platform.</summary>
        private bool UnderAFlight(ShipPlatform platform)
        {
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                if (ramp.Area.HasPoint(platform.Area.GetCenter()))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The floors of her rooms on D deck whose middles stand between x aft and fore, each
        /// once: those between C deck and E deck.
        /// </summary>
        private List<double> RoomFloors(double aft, double fore)
        {
            List<double> floors = new List<double>();
            foreach (ShipRoom room in _layout.Rooms)
            {
                double middle = room.Area.GetCenter().X;
                if (room.FloorHeight < -1.0 && room.FloorHeight > -4.0 && aft < middle && middle < fore)
                {
                    if (!floors.Contains(room.FloorHeight))
                    {
                        floors.Add(room.FloorHeight);
                    }
                }
            }

            return floors;
        }

        private static List<double> Only(double height)
        {
            return new List<double> { height };
        }

        [Test]
        public void HerBulkheadsAftStandAtThePlatesTops()
        {
            foreach (KeyValuePair<string, double> top in Tops)
            {
                string letter = top.Key;
                ShipWall? wall = Bulkhead(letter);
                Assert.That(wall, Is.Not.Null, "bulkhead " + letter + " is hers");
                Assert.That(
                    wall!.Top,
                    Is.EqualTo(LoadWl + (top.Value * Ft)).Within(Slack),
                    "bulkhead " + letter + "'s top is the plate's");
            }
        }

        [Test]
        public void DDeckAftOfEachBulkheadStandsAtItsTop()
        {
            double n = Bulkhead("n")!.At;
            double o = Bulkhead("o")!.At;
            double p = Bulkhead("p")!.At;
            double stern = -140.0;
            Assert.That(DDeck(o, n), Is.EqualTo(Only(GrainTop("n"))), "between N and O, at N's top");
            Assert.That(DDeck(StepP, o), Is.EqualTo(Only(GrainTop("o"))), "from O to the step forward of P, at O's top");
            Assert.That(DDeck(p, StepP), Is.EqualTo(Only(GrainTop("p"))), "from that step to P, at P's top");
            Assert.That(
                DDeck(StepP, o, true),
                Is.EqualTo(Only(GrainTop("o"))),
                "and on under the third-class stairway's run over the step");
            Assert.That(DDeck(stern, p), Is.EqualTo(Only(GrainTop("p"))), "aft of P, at P's top");
            Assert.That(RoomFloors(o, n), Is.EqualTo(Only(GrainTop("n"))), "her rooms between N and O stand on it");
            Assert.That(RoomFloors(StepP, o), Is.EqualTo(Only(GrainTop("o"))), "and between O and the step");
            Assert.That(RoomFloors(stern, StepP), Is.EqualTo(Only(GrainTop("p"))), "and aft of the step");
        }

        [Test]
        public void EachBulkheadStandsUpToTheDeckAftOfIt()
        {
            // Within the grain: no deck over a bulkhead's top, and none a grain under it.
            foreach (KeyValuePair<string, double> each in Tops)
            {
                string letter = each.Key;
                double top = Bulkhead(letter)!.Top;
                double deck = GrainTop(letter);
                Assert.That(deck <= top && top - deck < Grain, Is.True, "bulkhead " + letter + " meets D deck");
            }

            Assert.That(GrainTop("n"), Is.EqualTo(-2.9375).Within(Slack), "aft of N, 0.25 m over her flat D deck");
            Assert.That(GrainTop("o"), Is.EqualTo(-2.6875).Within(Slack), "aft of O, 0.25 m over that");
            Assert.That(GrainTop("p"), Is.EqualTo(-2.1875).Within(Slack), "aft of P, 0.5 m over that");
        }

        [Test]
        public void ASolidCarriesHerThirdClassStairwayDownOverTheStep()
        {
            // Its flights rise from the deck at P's top over the step, wedges on that deck: forward of
            // the step's riser, over the deck aft of O, a solid under each all along its run, from
            // that deck up past a step over the deck aft and under its treads — no slot under them a
            // body lies in, and no top level with the deck aft a body steps onto.
            BrawlRules rules = TestData.Rules();
            double high = GrainTop("p");
            List<ShipRamp> lanes = new List<ShipRamp>();
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                Rect2 area = ramp.Area;
                if (area.Position.X < StepP && StepP < area.End.X && SimMath.Abs(ramp.Base() - high) < Slack)
                {
                    lanes.Add(ramp);
                }
            }

            Assert.That(lanes.Count, Is.GreaterThan(0), "her third-class stairway rises over the step");
            foreach (ShipRamp ramp in lanes)
            {
                Rect2 area = ramp.Area;
                bool held = false;
                foreach (ShipBlocker blocker in _layout.Blockers)
                {
                    Rect2 box = blocker.Area;
                    double from = box.Position.X;
                    bool over = from > StepP
                        && from - StepP <= 0.1 + Slack
                        && box.End.X >= area.End.X - Slack
                        && box.Position.Y <= area.Position.Y + Slack
                        && box.End.Y >= area.End.Y - Slack;
                    if (over && SimMath.Abs(blocker.Bottom - GrainTop("o")) < Slack)
                    {
                        held = blocker.Top > high + rules.StepHeight
                            && blocker.Top <= ramp.HeightAt(from, area.GetCenter().Y) + Slack;
                    }
                }

                Assert.That(held, Is.True, "a solid under the flight at " + TestData.Text(area));
            }
        }
    }
}
