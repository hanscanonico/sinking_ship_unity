using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_falls.gd, test for test. Falling water and
    /// air going free hit bodies (#631, Falls): water pouring down a hole in a floor knocks a
    /// body under it off its feet, and dunks a swimmer under it and throws it outward; air
    /// going free out of a pocket blows the swimmers by its way out clear.
    /// </summary>
    public class FallsTests
    {
        [Test]
        public void TheRulesRejectNegativePourAndBlastValues()
        {
            BrawlRules rules = TestData.Rules();
            Assert.That(rules.Problems(), Is.Empty, "the shipped numbers hold");
            (string, Action<BrawlRules>)[] fields =
            {
                ("pour_topple", bad => bad.PourTopple = -1.0),
                ("blast_time", bad => bad.BlastTime = -1.0),
                ("blast_reach", bad => bad.BlastReach = -1.0),
                ("blast_speed", bad => bad.BlastSpeed = -1.0),
                ("blast_full_air", bad => bad.BlastFullAir = -1.0),
            };
            foreach ((string field, Action<BrawlRules> set) in fields)
            {
                BrawlRules bad = rules.Copy();
                set(bad);
                Assert.That(
                    bad.Problems(), Is.EqualTo(new List<string> { "brawl rules: " + field + " must be positive" }), field);
            }
        }

        /// <summary>
        /// The flat deck's lower room's ceiling, where the upper room's stairwell opens, in
        /// metres over the deck; and the stairwell's footprint, x then z.
        /// </summary>
        private const double Ceiling = 2.5;
        private static readonly Vec2 Well = new Vec2(1.0, 2.0);

        /// <summary>The tick the hold's air goes free at.</summary>
        private const int Vents = 5;

        /// <summary>
        /// A schedule of the test's own: her poses as a calm deck's, every one with a
        /// structure's cells' water at some levels (world heights) and their air at some
        /// pockets, some flows through the openings named; and, with Venting, the hold's air
        /// going free at Vents.
        /// </summary>
        private sealed class Falling : SinkSchedule
        {
            public ShipStructure Structure = null!;
            public double[] Levels = Array.Empty<double>();
            public double[] Pockets = Array.Empty<double>();
            public List<string> Names = new List<string>();
            public double[] Flows = Array.Empty<double>();
            public bool Venting = false;
            private CellMap? _fallingCells;
            private SinkTimeline? _vented;

            public Falling(
                SinkScenario scenario,
                double freeboard,
                SimRng? sinkStream,
                ShipStructure? structure,
                SeaPhysics? sea,
                MustSink.Choice? chosen,
                string? dataRoot)
                : base(scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot)
            {
            }

            protected override ShipPose Posed(int tick)
            {
                ShipPose pose = base.Posed(tick);
                _fallingCells ??= new CellMap(Structure);
                pose.Cells = _fallingCells;
                pose.Levels = Levels;
                pose.Pockets = Pockets;
                pose.Passages = Names;
                pose.Flows = Flows;
                return pose;
            }

            public override SinkTimeline? Timeline()
            {
                if (!Venting)
                {
                    return null;
                }

                if (_vented == null)
                {
                    _vented = new SinkTimeline();
                    _vented.Events.Add(new SinkTimeline.Event(Vents, SinkTimeline.EventKind.Vented, "hold"));
                }

                return _vented;
            }

            public override int PhysicsTick(double seconds)
            {
                return SimMath.RoundToInt(seconds);
            }

            public override List<ShipOpening> Passages()
            {
                return Structure.Openings;
            }
        }

        private static FloodCell Cell(string cellName, Vec3 low, Vec3 high)
        {
            FloodCell made = new FloodCell();
            made.Name = cellName;
            made.Low = low;
            made.High = high;
            return made;
        }

        private static ShipOpening Opening(
            string openingName, ShipOpening.OpeningKind kind, string[] joins, Vec3 centre, Vec3 size)
        {
            ShipOpening made = new ShipOpening();
            made.Name = openingName;
            made.Kind = kind;
            made.Joins = new List<string>(joins);
            made.Centre = centre;
            made.Size = size;
            return made;
        }

        /// <summary>
        /// The flat deck's structure: a room over the deck, Ceiling high, with a room over it
        /// whose stairwell, Well across, opens in its ceiling at the deck's middle; and a hold
        /// under the deck's after half, a hatch in its top at x = −5; the lower room so high.
        /// </summary>
        private static ShipStructure Structure(double ceiling)
        {
            ShipStructure made = new ShipStructure();
            made.Cells = new List<FloodCell>
            {
                Cell("room", new Vec3(-15.0, 0.0, -4.0), new Vec3(15.0, ceiling, 4.0)),
                Cell("upper", new Vec3(-15.0, ceiling, -4.0), new Vec3(15.0, ceiling + 3.0, 4.0)),
                Cell("hold", new Vec3(-15.0, -6.0, -4.0), new Vec3(0.0, 0.0, 4.0)),
            };
            made.Openings = new List<ShipOpening>
            {
                Opening(
                    "well",
                    ShipOpening.OpeningKind.Stairwell,
                    new[] { "room", "upper" },
                    new Vec3(0.0, ceiling, 0.0),
                    new Vec3(Well.X, 0.0, Well.Y)),
                Opening(
                    "hatch",
                    ShipOpening.OpeningKind.Hatch,
                    new[] { "hold", "room" },
                    new Vec3(-5.0, 0.0, 0.0),
                    new Vec3(2.0, 0.0, 2.0)),
            };
            return made;
        }

        /// <summary>
        /// A match of so many seats on the flat deck whose rooms' water stands so deep over
        /// their floors (room, upper, hold), so many m³ a second pouring down the stairwell a
        /// ceiling over the deck — and, with vents, the hold's air going free at Vents.
        /// </summary>
        private static MatchSim Sim(int seats, Vec3 depths, double flow, bool vents = false, double ceiling = Ceiling)
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            layout.Structure = Structure(ceiling);
            MatchConfig config = TestData.Config(seats, TestData.Calm(), 1, layout);
            Falling falling = (Falling)config.ScheduleAs(
                (scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot) =>
                    new Falling(scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot))!;
            falling.Structure = layout.Structure;
            double deck = layout.Freeboard;
            falling.Levels = new[] { deck + depths.X, deck + ceiling + depths.Y, deck - 6.0 + depths.Z };
            falling.Pockets = new[] { 0.0, 0.0, 10.5 };
            falling.Names = new List<string> { "well" };
            falling.Flows = new[] { flow };
            falling.Venting = vents;
            return MatchSim.Create(config);
        }

        /// <summary>Every seat of so many pressing nothing.</summary>
        private static Dictionary<int, InputFrame> Idle(int seats)
        {
            Dictionary<int, InputFrame> frames = new Dictionary<int, InputFrame>();
            for (int seat = 0; seat < seats; seat++)
            {
                frames[seat] = Sims.Frame(seat);
            }

            return frames;
        }

        [Test]
        public void ABodyUnderAPouringStairwellIsStaggeredAndOneBesideItIsNot()
        {
            MatchSim sim = Sim(2, new Vec3(0.0, 1.0, 0.0), 1.0);
            Sims.Place(sim, 0, new Vec3(0.1, 0.0, 0.2));
            Sims.Place(sim, 1, new Vec3((Well.X * 0.5) + 1.0, 0.0, 0.0));
            Sims.Step(sim, Idle(2), 1);
            PlayerState under = sim.State.Seats[0];
            PlayerState beside = sim.State.Seats[1];
            Assert.That(under.IsStaggered(), Is.True, "knocked off its feet by the water falling 2.5 m");
            Assert.That(under.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "on a dry deck: still on it");
            Assert.That(beside.IsStaggered(), Is.False, "a metre beside the footprint: nothing");
            Assert.That(
                new Vec2(beside.Pos.X, beside.Pos.Z).Held(), Is.EqualTo(new Vec2((Well.X * 0.5) + 1.0, 0.0)));
        }

        [Test]
        public void ABodyKnockedDownUnderAPourIsWashedOutFromUnderIt()
        {
            MatchSim sim = Sim(1, new Vec3(0.0, 1.0, 0.0), 1.0);
            Sims.Place(sim, 0, new Vec3(0.1, 0.0, 0.2));
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate * 2);
            PlayerState knocked = sim.State.Seats[0];
            Vec2 outside = new Vec2(
                SimMath.Abs(knocked.Pos.X) - (Well.X * 0.5), SimMath.Abs(knocked.Pos.Z) - (Well.Y * 0.5)).Held();
            Assert.That(SimMath.Max(outside.X, outside.Y), Is.GreaterThan(0.0), "washed out of the cascade's footprint");
            Assert.That(knocked.Pos.Z, Is.GreaterThan(0.2), "outward, the way it stood off the footprint's middle");
        }

        [Test]
        public void APourUnderTheToppleStaggersNoOne()
        {
            MatchSim sim = Sim(1, new Vec3(0.0, 1.0, 0.0), 0.1);
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, 0.0));
            Sims.Step(sim, Sims.Frame(0), 3);
            Assert.That(sim.State.Seats[0].IsStaggered(), Is.False, "0.1 m³ a second: too light to stagger");
        }

        [Test]
        public void ABodyKnockedDownInWaterDeepEnoughToSwimGoesIntoIt()
        {
            // Half a metre: wadeable on its feet, but too deep to stand back up in (stand_depth).
            MatchSim sim = Sim(1, new Vec3(0.5, 1.0, 0.0), 1.0);
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, 0.0));
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0));
            Assert.That(sim.State.Seats[0].Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "into the water");
            Assert.That(Sims.Of(events, SimEvent.EventKind.EnteredWater).Count, Is.EqualTo(1), "as any fall in");
        }

        [Test]
        public void ASwimmerUnderAPourIsDunkedAndThrownOutward()
        {
            // Water 2.4 m deep under a stairwell 4.5 m over the deck: a swimmer rests afloat in it.
            MatchSim poured = Sim(1, new Vec3(2.4, 1.0, 0.0), 1.0, false, 4.5);
            MatchSim still = Sim(1, new Vec3(2.4, 1.0, 0.0), 0.0, false, 4.5);
            foreach (MatchSim sim in new[] { poured, still })
            {
                Sims.Swim(sim, 0, new Vec3(0.2, 0.0, 0.4));
                Sims.Step(sim, Sims.Frame(0), 6);
            }

            PlayerState under = poured.State.Seats[0];
            PlayerState calm = still.State.Seats[0];
            Assert.That(under.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(under.Pos.Y, Is.LessThan(calm.Pos.Y - 0.1), "pushed down under the water");
            Assert.That(under.Pos.X, Is.GreaterThan(calm.Pos.X + 0.05), "thrown out of the footprint's middle");
            Assert.That(under.Pos.Z, Is.GreaterThan(calm.Pos.Z + 0.05), "away from it");
        }

        [Test]
        public void ASwimmerByAPocketsWayOutIsBlownClearAsItsAirGoesFree()
        {
            // The room's water 2.4 m deep over the hold, the hold's 5.5 m deep under its 0.5 m
            // of air: by the hatch, a swimmer diving; one 5 m off; one in the hold, under the
            // hatch.
            MatchSim blown = Sim(3, new Vec3(2.4, 0.0, 5.5), 0.0, true);
            MatchSim still = Sim(3, new Vec3(2.4, 0.0, 5.5), 0.0, false);
            Vec3[] places = { new Vec3(-3.5, 0.0, 0.0), new Vec3(1.0, 0.0, 0.0), new Vec3(-5.0, -4.0, 0.0) };
            foreach (MatchSim sim in new[] { blown, still })
            {
                for (int seat = 0; seat < places.Length; seat++)
                {
                    Sims.Swim(sim, seat, places[seat]);
                }

                Sims.Step(sim, Idle(3), Vents);
                sim.State.Seats[0].Pos = new Vec3(-3.5, 0.2, 0.0).Held();
                sim.State.Seats[0].Vel = new Vec3(0.0, -2.0, 0.0);
            }

            Sims.Step(blown, Idle(3), 1);
            Sims.Step(still, Idle(3), 1);
            PlayerState near = blown.State.Seats[0];
            Assert.That(near.Pos.Y, Is.GreaterThan(still.State.Seats[0].Pos.Y + 0.05), "blown up");
            Assert.That(near.Pos.X, Is.GreaterThan(still.State.Seats[0].Pos.X), "and away from the hatch");
            int blast = Ticks.FromSeconds(TestData.Rules().BlastTime);
            Sims.Step(blown, Idle(3), blast - 1);
            Sims.Step(still, Idle(3), blast - 1);
            Assert.That(near.Pos.X, Is.GreaterThan(still.State.Seats[0].Pos.X + 0.3), "blown clear");
            Assert.That(
                blown.State.Seats[1].Pos, Is.EqualTo(still.State.Seats[1].Pos), "beyond blast_reach: nothing");
            Assert.That(
                blown.State.Seats[2].Pos, Is.EqualTo(still.State.Seats[2].Pos), "inside the hold: nothing");
            double after = near.Vel.X;
            Sims.Step(blown, Idle(3), 1);
            Assert.That(near.Vel.X, Is.LessThan(after), "the blast over, it blows no more");
        }
    }
}
