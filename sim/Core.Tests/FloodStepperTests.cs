using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_stepper.gd. §5b.4 layer 1:
    /// SinkStepper against closed forms — two tanks levelling through an orifice, a tank
    /// filling from the sea, a spill over a sill, a box barge with its middle flooded — and
    /// the bake's two promises: water is never made or lost, and the same hit bakes the same
    /// timeline twice. The flows are checked with the attitude and
    /// air stages off (§5b.3: the stages keep earlier tests meaningful), so the barge they
    /// float in stays level and its tanks fill as though open to the sky — their air is
    /// AirTests'; the barge and the steamer turn as the physics turns them.
    /// </summary>
    public class FloodStepperTests
    {
        private const double SeaDensity = 1025.0;

        /// <summary>A barge so broad the water in her tanks barely moves the sea up her.</summary>
        private const double Broad = 1000.0;

        [Test]
        public void TwoTanksLevelIn100S()
        {
            SinkStepper stepper = TwoTanks();

            // 2 √4 / (0.6 × 0.5 × √(2g) × (1/100 + 1/50)).
            double expected = 4.0 / (0.6 * 0.5 * Math.Sqrt(2.0 * 9.81) * 0.03);
            Assert.That(expected, Is.EqualTo(100.3).Within(0.05));
            double atATenth = Levelled(stepper, Filled(stepper, 6.0, 2.0), 0.1).Seconds;
            Assert.That(atATenth, Is.EqualTo(expected).Within(expected * 0.01), "levels in 100.3 s ± 1%");
            double atASecond = Levelled(stepper, Filled(stepper, 6.0, 2.0), 1.0).Seconds;
            Assert.That(atASecond, Is.EqualTo(expected).Within(expected * 0.01), "at the bake's 1 s step too");
            FloodState state = Levelled(stepper, Filled(stepper, 6.0, 2.0), 30.0);
            for (int step = 0; step < 10; step++)
            {
                state = stepper.Step(state, 30.0);
                Assert.That(
                    stepper.Head(0, state.Water[0]),
                    Is.EqualTo(stepper.Head(1, state.Water[1])).Within(1e-9),
                    "level and still at a 30 s step");
            }

            Assert.That(stepper.Head(0, state.Water[0]), Is.EqualTo(700.0 / 150.0).Within(1e-9), "at the shared level");
        }

        [Test]
        public void ADoorwayHalfUnderLevelsWithoutASloshAtA30SStep()
        {
            // The lower side's water stands inside the doorway, so its flow has no closed form
            // over the step (an orifice under it, a weir over it): only the levelling cap keeps
            // a 30 s step from throwing the water past the level and back (R22).
            List<FloodCell> tanks = new List<FloodCell>
            {
                Cell("big", new Vec3(0.0, 0.0, 0.0), new Vec3(10.0, 10.0, 10.0)),
                Cell("small", new Vec3(10.0, 0.0, 0.0), new Vec3(15.0, 10.0, 10.0)),
            };
            ShipOpening doorway = Opening(
                "doorway", new[] { "big", "small" }, new Vec3(10.0, 1.05, 5.0), new Vec3(0.0, 2.1, 1.1));
            ShipStructure structure = Barge(
                Broad, Broad, -20.0, 20.0, 10.0, tanks, new List<ShipOpening> { doorway });
            SinkStepper stepper = new SinkStepper(structure, new HitDamage(), Flows());
            FloodState state = Filled(stepper, 6.0, 0.5);
            for (int step = 0; step < 10; step++)
            {
                state = stepper.Step(state, 30.0);
                double difference = stepper.Head(0, state.Water[0]) - stepper.Head(1, state.Water[1]);
                Assert.That(
                    difference, Is.GreaterThanOrEqualTo(-1e-9), "never past the level, at " + state.Seconds + " s");
            }

            double level = ((6.0 * 100.0) + (0.5 * 50.0)) / 150.0;
            Assert.That(stepper.Head(0, state.Water[0]), Is.EqualTo(level).Within(1e-9), "level and still");
            Assert.That(stepper.Head(1, state.Water[1]), Is.EqualTo(level).Within(1e-9), "on both sides");
        }

        [Test]
        public void TankFillsFromTheSeaInTheClosedFormTime()
        {
            List<FloodCell> tank = new List<FloodCell>
            {
                Cell("tank", new Vec3(0.0, 0.0, 0.0), new Vec3(10.0, 10.0, 10.0)),
            };
            ShipOpening hole = Opening(
                "hole", new[] { "tank", ShipOpening.Sea }, new Vec3(0.0, 0.5, 5.0), new Vec3(0.0, 1.0, 0.25));
            ShipStructure structure = Barge(Broad, Broad, -2.0, 20.0, 8.0, tank, new List<ShipOpening> { hole });
            SinkStepper stepper = new SinkStepper(structure, new HitDamage(), Flows());
            FloodState state = Filled(stepper, 1.0);
            double sea = state.Sea;
            Assert.That(sea, Is.EqualTo(6.0).Within(1e-6), "the sea 5 m over the tank's water");

            // 2 A √Δ / (0.6 a √(2g)), the sea held.
            double expected = 2.0 * 100.0 * Math.Sqrt(sea - 1.0) / (0.6 * 0.25 * Math.Sqrt(2.0 * 9.81));
            while (state.Seconds < 2.0 * expected && stepper.Head(0, state.Water[0]) < state.Sea - 1e-9)
            {
                state = stepper.Step(state, 1.0);
            }

            Assert.That(
                state.Seconds, Is.EqualTo(expected).Within(expected * 0.01), "filled in the closed-form time");
            Assert.That(stepper.Head(0, state.Water[0]), Is.EqualTo(state.Sea).Within(1e-6), "to the sea's level");
        }

        [Test]
        public void TankFillsThroughAFullTankInTheSeriesOrificeTime()
        {
            // The full tank has no surface to rise: the push of the sea passes straight through
            // it (§5b.1), as through one orifice of the two in series, at the bake's 1 s step.
            double expected = SeriesTime(new[] { 2.0, 25.0 }, 4.0, 0.01);
            Assert.That(expected, Is.EqualTo(71.7).Within(0.05));
            double atASecond = FilledThroughFull(new[] { 25.0 }, 6.0, 1.0);
            Assert.That(atASecond, Is.EqualTo(expected).Within(expected * 0.05), "71.7 s ± 5% at a 1 s step");
            double atATenth = FilledThroughFull(new[] { 25.0 }, 6.0, 0.1);
            Assert.That(atATenth, Is.EqualTo(expected).Within(expected * 0.05), "and at a tenth of one");
        }

        [Test]
        public void TankFillsThroughAChainOfFullTanksInTheSeriesOrificeTime()
        {
            // The sea, two full tanks one over the other, and the tank filling over them.
            double expected = SeriesTime(new[] { 2.0, 4.0, 4.0 }, 4.0, 0.01);
            Assert.That(expected, Is.EqualTo(87.6).Within(0.05));
            double atASecond = FilledThroughFull(new[] { 4.0, 4.0 }, 8.0, 1.0);
            Assert.That(atASecond, Is.EqualTo(expected).Within(expected * 0.05), "87.6 s ± 5% at a 1 s step");
        }

        [Test]
        public void SureHitSinksHerAlikeAtASecondAndATwentieth()
        {
            // The flooding converges at the bake's step: a twentieth of it changes when she is
            // gone by under a tenth.
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            HitDamage damage = HitMapper.MapExplicit(structure.SureHit!, structure, scenario.Hit!);
            List<double> gone = new List<double>();
            foreach (double seconds in new[] { 1.0, 0.05 })
            {
                SeaPhysics sea = TestData.HeldAt(seconds);
                SinkTimeline timeline = SinkTimeline.Bake(new SinkStepper(structure, damage, sea), sea, scenario.BakeCap);
                Assert.That(timeline.IsGone(), Is.True, "gone at a " + seconds + " s step");
                gone.Add(timeline.GoneAt);
            }

            Assert.That(gone[0], Is.EqualTo(gone[1]).Within(gone[1] * 0.1), "gone at 1 s within 10% of 0.05 s");
        }

        [Test]
        public void SpillOverASillMatchesTheWeirLaw()
        {
            List<FloodCell> cells = new List<FloodCell>
            {
                Cell("upstream", new Vec3(0.0, 0.0, 0.0), new Vec3(400.0, 5.0, 400.0)),
                Cell("downstream", new Vec3(400.0, 0.0, 0.0), new Vec3(410.0, 5.0, 400.0)),
            };

            // A wall 2 m high with a 3 m sill-wide gap over it, up to the deck.
            ShipOpening gap = Opening(
                "over_the_wall", new[] { "upstream", "downstream" }, new Vec3(400.0, 3.5, 200.0), new Vec3(0.0, 3.0, 3.0));
            gap.Kind = ShipOpening.OpeningKind.OverWall;
            ShipStructure structure = Barge(Broad, Broad, -20.0, 20.0, 10.0, cells, new List<ShipOpening> { gap });
            SinkStepper stepper = new SinkStepper(structure, new HitDamage(), Flows());
            foreach (double depth in new[] { 0.1, 0.4, 1.2 })
            {
                FloodState state = Filled(stepper, 2.0 + depth, 0.0);
                double seconds = 0.01;
                FloodState next = stepper.Step(state, seconds);
                double weir = 2.0 / 3.0 * 0.6 * 3.0 * Math.Sqrt(2.0 * 9.81) * Math.Pow(depth, 1.5);
                Assert.That(
                    next.Moved[0] / seconds, Is.EqualTo(weir).Within(weir * 1e-3), depth + " m over the sill");
            }
        }

        [Test]
        public void WaterIsNeverMadeOrLost()
        {
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            foreach (long seedValue in new long[] { 1701, 5 })
            {
                SimRng stream = SeedStreams.Derive(seedValue, "sink");
                HitDamage damage = HitMapper.Map(IcebergHit.Draw(scenario.Hit!, stream), structure, scenario.Hit!, stream);
                SinkStepper stepper = new SinkStepper(structure, damage, Sea());
                FloodState state = stepper.Start();
                double worst = 0.0;
                for (int step = 0; step < 3600; step++)
                {
                    state = stepper.Step(state, 1.0);
                    worst = Math.Max(worst, Math.Abs(state.Total() - state.SeaGiven) / Math.Max(state.Total(), 1.0));
                }

                Assert.That(worst, Is.LessThan(1e-9), "seed " + seedValue + ": her water is what the sea gave, to 10⁻⁹");
                Assert.That(state.Total(), Is.GreaterThan(0.0), "seed " + seedValue + " took water");
            }
        }

        [Test]
        public void BakeIsPureInItsInputs()
        {
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            List<string> digests = new List<string>();
            for (int bake = 0; bake < 2; bake++)
            {
                SimRng stream = SeedStreams.Derive(1701, "sink");
                HitDamage damage = HitMapper.Map(IcebergHit.Draw(scenario.Hit!, stream), structure, scenario.Hit!, stream);
                SinkTimeline timeline = SinkTimeline.Bake(new SinkStepper(structure, damage, Sea()), Sea(), 3600.0);
                digests.Add(timeline.Digest());
            }

            Assert.That(digests[0], Is.EqualTo(digests[1]), "the same state hash twice");
        }

        [Test]
        public void BoxBargeWithItsMiddleFloodedSettlesTo625M()
        {
            // 40 m long, 8 m wide, 10 m deep, floating 5 m deep; the middle 8 m holed at the
            // keel, a hatch on deck letting its air out: lost buoyancy puts her 5 × 40 / 32 =
            // 6.25 m deep — to the 10 µm her heave has left in it when she lies still, level, the
            // hole in her middle.
            SinkStepper stepper = new SinkStepper(MiddleHoledBarge(), new HitDamage(), Sea());
            SinkTimeline timeline = SinkTimeline.Bake(stepper, Sea(), 3600.0);
            Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "she floats once the water stops");
            int last = timeline.Count() - 1;
            double sea = timeline.Seas[last];
            Assert.That(sea - -10.0, Is.EqualTo(6.25).Within(1e-5), "6.25 m deep");
            Assert.That(timeline.Heads[last], Is.EqualTo(sea).Within(1e-5), "flooded to the sea");
            double[] rotation = timeline.Rotations.GetRange(last * 9, 9).ToArray();
            Assert.That(Attitude.Squareness(rotation), Is.LessThan(1e-12), "square");
            for (int index = 0; index < 9; index++)
            {
                Assert.That(rotation[index], Is.EqualTo(Attitude.Level()[index]).Within(1e-12), "level, entry " + index);
            }
        }

        [Test]
        public void BoxBargeFloodedOverAShallowBottomRestsOnIt()
        {
            // The barge above over a bottom 5.8 m under the still sea, shallower than the 6.25 m
            // her lost buoyancy would put her (Seabed, SH32): she comes down onto it level, the
            // bottom takes the 115 m³ of weight her lift no longer holds — on her twenty keel
            // corners, each pushed back 800 m³ for a metre sunk into it, so by 7 mm — and she
            // rests there with her deck dry: aground, the match's to play (Q21).
            HitDamage damage = new HitDamage();
            damage.SeaDepth = 5.8;
            SinkStepper stepper = new SinkStepper(MiddleHoledBarge(), damage, Sea());
            SinkTimeline timeline = SinkTimeline.Bake(stepper, Sea(), 3600.0);
            Assert.That(
                timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Aground), "at rest on the bottom, her deck dry");
            bool touched = false;
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                touched = touched || happened.Kind == SinkTimeline.EventKind.Grounded;
            }

            Assert.That(touched, Is.True, "she touches the bottom");
            int last = timeline.Count() - 1;
            Assert.That(timeline.Seas[last] - -10.0, Is.InRange(5.8, 5.81), "her keel on it, millimetres in");
            double[] rotation = timeline.Rotations.GetRange(last * 9, 9).ToArray();
            for (int index = 0; index < 9; index++)
            {
                Assert.That(rotation[index], Is.EqualTo(Attitude.Level()[index]).Within(1e-6), "level, entry " + index);
            }
        }

        [Test]
        public void ABottomOutOfHerReachChangesNothing()
        {
            // A bottom deeper than she ever reaches pushes on nothing: her bake over it is her
            // bake over no bottom at all, state for state (D4).
            List<string> digests = new List<string>();
            foreach (double depth in new[] { double.PositiveInfinity, 200.0 })
            {
                HitDamage damage = new HitDamage();
                damage.SeaDepth = depth;
                SinkStepper stepper = new SinkStepper(MiddleHoledBarge(), damage, Sea());
                digests.Add(SinkTimeline.Bake(stepper, Sea(), 3600.0).Digest());
            }

            Assert.That(digests[0], Is.EqualTo(digests[1]), "the same bake");
        }

        /// <summary>
        /// The barge of BoxBargeWithItsMiddleFloodedSettlesTo625M: 40 m long, 8 m wide, 10 m
        /// deep, floating 5 m deep, her middle 8 m holed at the keel and breathing through a
        /// hatch on deck.
        /// </summary>
        private static ShipStructure MiddleHoledBarge()
        {
            List<FloodCell> middle = new List<FloodCell>
            {
                Cell("middle", new Vec3(-4.0, -10.0, -4.0), new Vec3(4.0, 0.0, 4.0)),
            };
            ShipOpening hole = Opening(
                "hole", new[] { "middle", ShipOpening.Sea }, new Vec3(0.0, -10.0, 0.0), new Vec3(1.0, 0.0, 1.0));
            ShipOpening hatch = Opening(
                "hatch", new[] { "middle", ShipOpening.Sky }, new Vec3(0.0, 0.0, 0.0), new Vec3(1.0, 0.0, 1.0));
            return Barge(40.0, 8.0, -10.0, 0.0, 5.0, middle, new List<ShipOpening> { hole, hatch }, 10);
        }

        private static SeaPhysics Sea()
        {
            return SeaPhysics.LoadDefault(TestData.Root);
        }

        /// <summary>
        /// The sea's constants with the attitude and air stages off: water moves, every cell's
        /// air goes free, and she only heaves.
        /// </summary>
        private static SeaPhysics Flows()
        {
            SeaPhysics flows = WithoutAir();
            flows.Attitude = false;
            return flows;
        }

        /// <summary>The sea's constants with the air stage off.</summary>
        private static SeaPhysics WithoutAir()
        {
            SeaPhysics without = SeaPhysics.LoadDefault(TestData.Root);
            without.Air = false;
            return without;
        }

        /// <summary>A cell, a box from low to high, all of it water's to fill.</summary>
        private static FloodCell Cell(string cellName, Vec3 low, Vec3 high)
        {
            FloodCell cell = new FloodCell();
            cell.Name = cellName;
            cell.Low = low;
            cell.High = high;
            cell.Permeability = 1.0;
            return cell;
        }

        /// <summary>An opening joining two places, a rectangle at centre of size.</summary>
        private static ShipOpening Opening(string openingName, string[] joins, Vec3 centre, Vec3 size)
        {
            ShipOpening opening = new ShipOpening();
            opening.Name = openingName;
            opening.Kind = size.Y > 0.0 ? ShipOpening.OpeningKind.Door : ShipOpening.OpeningKind.Stairwell;
            opening.Joins = new List<string>(joins);
            opening.Centre = centre;
            opening.Size = size;
            return opening;
        }

        /// <summary>
        /// A box barge length long and beam wide from keel to
        /// deck, in count sections, weighing what floats her draught
        /// deep, with cells and openings.
        /// </summary>
        private static ShipStructure Barge(
            double length,
            double beam,
            double keel,
            double deck,
            double draught,
            List<FloodCell> cells,
            List<ShipOpening> openings,
            int count = 8)
        {
            ShipStructure structure = new ShipStructure();
            for (int index = 0; index < count; index++)
            {
                HullSection section = new HullSection();
                section.X = (-length * 0.5) + (length * (index + 0.5) / count);
                section.Length = length / count;
                section.Outline = new[]
                {
                    new Vec2(-beam * 0.5, keel),
                    new Vec2(beam * 0.5, keel),
                    new Vec2(beam * 0.5, deck),
                    new Vec2(-beam * 0.5, deck),
                };
                structure.Sections.Add(section);
            }

            MassItem item = new MassItem();
            item.Name = "barge";
            item.Mass = length * beam * draught * SeaDensity;
            item.Centre = new Vec3(0.0, keel, 0.0);
            item.Along = new Vec2(-length * 0.5, length * 0.5);
            structure.Mass.Add(item);
            structure.Cells = cells;
            structure.Openings = openings;
            structure.WaterlineY = keel + draught;
            structure.KeelY = keel;
            return structure;
        }

        /// <summary>
        /// Two tanks in a broad barge, 100 and 50 m², joined low down by 0.5 m² — an orifice
        /// under both their surfaces — the first's water 4 m over the second's.
        /// </summary>
        private static SinkStepper TwoTanks()
        {
            List<FloodCell> tanks = new List<FloodCell>
            {
                Cell("big", new Vec3(0.0, 0.0, 0.0), new Vec3(10.0, 10.0, 10.0)),
                Cell("small", new Vec3(10.0, 0.0, 0.0), new Vec3(15.0, 10.0, 10.0)),
            };
            ShipOpening orifice = Opening(
                "orifice", new[] { "big", "small" }, new Vec3(10.0, 0.5, 5.0), new Vec3(0.0, 1.0, 0.5));
            ShipStructure structure = Barge(
                Broad, Broad, -20.0, 20.0, 10.0, tanks, new List<ShipOpening> { orifice });
            return new SinkStepper(structure, new HitDamage(), Flows());
        }

        private static FloodState Filled(SinkStepper stepper, params double[] heads)
        {
            FloodState state = stepper.Start();
            for (int cell = 0; cell < heads.Length; cell++)
            {
                state.Water[cell] = stepper.VolumeAt(cell, heads[cell]);
                state.Heads[cell] = heads[cell];
            }

            return state;
        }

        /// <summary>
        /// A state stepped in seconds until the two tanks
        /// stand level, failing on any slosh on the way.
        /// </summary>
        private static FloodState Levelled(SinkStepper stepper, FloodState state, double seconds)
        {
            double difference = 4.0;
            while (state.Seconds < 1000.0)
            {
                state = stepper.Step(state, seconds);
                double now = stepper.Head(0, state.Water[0]) - stepper.Head(1, state.Water[1]);
                Assert.That(now >= -1e-9 && now <= difference + 1e-9, Is.True, "no slosh at " + state.Seconds + " s");
                difference = now;
                if (now <= 1e-9)
                {
                    break;
                }
            }

            return state;
        }

        /// <summary>
        /// The seconds a 100 m² tank takes, at a step of seconds, to stand within a
        /// centimetre of the sea at seaHeight: it fills through a stack of 2 m tanks
        /// full to their ceilings under it, the sea coming into the lowest through a 2 m² hole and
        /// each passing it on through a square hole of the next of holes m² in its
        /// ceiling.
        /// </summary>
        private static double FilledThroughFull(double[] holes, double seaHeight, double seconds)
        {
            List<FloodCell> tanks = new List<FloodCell>();
            List<ShipOpening> openings = new List<ShipOpening>
            {
                Opening("hole", new[] { "tank_0", ShipOpening.Sea }, new Vec3(0.0, 0.5, 5.0), new Vec3(0.0, 1.0, 2.0)),
            };
            List<double> heads = new List<double>();
            for (int index = 0; index < holes.Length; index++)
            {
                double ceiling = 2.0 * (index + 1);
                tanks.Add(Cell("tank_" + index, new Vec3(0.0, ceiling - 2.0, 0.0), new Vec3(10.0, ceiling, 10.0)));
                double side = Math.Sqrt(holes[index]);
                openings.Add(
                    Opening(
                        "floor_" + index,
                        new[] { "tank_" + index, "tank_" + (index + 1) },
                        new Vec3(5.0, ceiling, 5.0),
                        new Vec3(side, 0.0, side)));
                heads.Add(ceiling);
            }

            double top = 2.0 * holes.Length;
            int last = holes.Length;
            tanks.Add(Cell("tank_" + last, new Vec3(0.0, top, 0.0), new Vec3(10.0, 40.0, 10.0)));
            heads.Add(top);
            ShipStructure structure = Barge(Broad, Broad, -2.0, 60.0, seaHeight + 2.0, tanks, openings);
            SinkStepper stepper = new SinkStepper(structure, new HitDamage(), WithoutAir());
            FloodState state = Filled(stepper, heads.ToArray());
            Assert.That(state.Sea, Is.EqualTo(seaHeight).Within(1e-3), "the sea where the barge floats");
            while (state.Seconds < 1000.0 && stepper.Head(last, state.Water[last]) < state.Sea - 0.01)
            {
                state = stepper.Step(state, seconds);
            }

            return state.Seconds;
        }

        /// <summary>
        /// The seconds a 100 m² tank takes to rise from start m under the sea to
        /// end m under it through orifices of areas m² one after another. They
        /// pass one flow q = 0.6 aᵢ √(2g Δᵢ), so their heads add: Δ = q² Σ 1/aᵢ² / (0.6² 2g) —
        /// one orifice a with 1/a² = Σ 1/aᵢ². The tank rises dh/dt = q / 100, so √Δ falls
        /// evenly: t = 2 × 100 (√start − √end) / (0.6 a √(2g)).
        /// </summary>
        private static double SeriesTime(double[] areas, double start, double end)
        {
            double inverse = 0.0;
            foreach (double each in areas)
            {
                inverse += 1.0 / (each * each);
            }

            double area = 1.0 / Math.Sqrt(inverse);
            return 2.0 * 100.0 * (Math.Sqrt(start) - Math.Sqrt(end)) / (0.6 * area * Math.Sqrt(2.0 * 9.81));
        }
    }
}
