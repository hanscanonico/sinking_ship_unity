using System;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_shipped_water.gd. §5b.4 layer 1: green
    /// water (ShippedWater) against closed forms — an open well in a still sea takes nothing
    /// over its edge until the edge is under; in a seaway it ships the weir's depth^1.5 over
    /// an edge, level or sloping.
    /// Its freeing ports hold the well where shipping equals draining, and water loose on a
    /// wide deck heels her more than the same water in a narrow tank.
    /// </summary>
    public class ShippedWaterTests
    {
        private const long Seed = 27;

        /// <summary>A barge so broad the water in her well barely moves the sea up her.</summary>
        private const double Broad = 1000.0;

        /// <summary>
        /// The well: 20 m along her, 10 m across, its deck 0.25 m under the sea and its two
        /// long edges — its bulwarks' tops — 0.25 m over it (heights a float holds exactly).
        /// </summary>
        private const double WellLength = 20.0;
        private const double WellBreadth = 10.0;
        private const double WellDeck = -0.25;
        private const double WellEdge = 0.25;

        /// <summary>Freeing ports at the well's deck, both sides together, in m².</summary>
        private const double Ports = 16.0;

        /// <summary>Flows within this share of their closed forms.</summary>
        private const double Share = 1e-9;

        /// <summary>Long enough for the barges here to come to rest, in physics seconds.</summary>
        private const double Settle = 3600.0;

        [Test]
        public void AStillSeaShipsNothingUntilTheEdgeIsUnder()
        {
            // No waves: the well's edges stand 0.25 m over the sea and nothing comes over them,
            // however long she floats — as before there was green water.
            ShipStructure structure = BargeWithWell(false);
            HitDamage damage = new HitDamage();
            FloodState still = Stepped(new SinkStepper(structure, damage, Flows()), 10.0, 60);
            Assert.That(still.Water[0], Is.EqualTo(0.0), "a still sea: the well stays dry");

            // The same edges under a still sea 0.25 m over them: a weir into the dry well.
            SeaPhysics sea = Flows();
            ShippedWater shipped = new ShippedWater(structure, 0.0, sea);
            shipped.Begin(Attitude.Level(), 0.0);
            Assert.That(shipped.Into(0, WellDeck), Is.EqualTo(0.0), "the edge over the sea: nothing");
            shipped.Begin(Attitude.Level(), 0.5);
            double weir = sea.ShippingDischarge * Math.Sqrt(2.0 * sea.Gravity) * 2.0 * WellLength;
            double expected = weir * Math.Pow(0.25, 1.5);
            Assert.That(
                shipped.Into(0, WellDeck),
                Is.EqualTo(expected).Within(expected * Share),
                "the edge 0.25 m under: discharge × 2L × √(2g) × 0.25^1.5");

            // A wave: the same dry edges now ship water.
            damage.WaveHeight = WavesReaching(0.5);
            FloodState seaway = Stepped(new SinkStepper(structure, damage, Flows()), 1.0, 10);
            Assert.That(seaway.Water[0], Is.GreaterThan(0.0), "a seaway: green water over the edges");
        }

        [Test]
        public void AWaveShipsTheWeirsDepthToTheOneAndAHalfOverAnEdge()
        {
            // A crest 0.5 m over the still sea; the edges 0.25 m over it: q = discharge × L ×
            // √(2g) × 0.25^1.5 an edge. Pitched, each edge slopes: along it the crest's depth over
            // it runs straight from u0 to u1, and q = discharge × √(2g) × L (u0^2.5 − u1^2.5) /
            // (2.5 (u0 − u1)), where it stays over the edge. Once the well's own water stands over
            // the edge, the crest comes over that water and it goes back over the edge into the
            // trough: halfway between the edge and the crest, as much each way.
            SeaPhysics sea = Flows();
            ShipStructure structure = BargeWithWell(false);
            ShippedWater shipped = new ShippedWater(structure, WavesReaching(0.5), sea);
            double rate = sea.ShippingDischarge * Math.Sqrt(2.0 * sea.Gravity);
            shipped.Begin(Attitude.Level(), 0.0);
            double levelEdges = rate * 2.0 * WellLength * Math.Pow(0.25, 1.5);
            Assert.That(
                shipped.Into(0, WellDeck), Is.EqualTo(levelEdges).Within(levelEdges * Share), "level edges, a dry well");
            Assert.That(shipped.Into(0, 0.375), Is.EqualTo(0.0), "its water halfway to the crest: no more");
            Assert.That(shipped.Into(0, 0.4), Is.LessThan(0.0), "over that, it goes back over");
            double[] pitch = Attitude.Pitched(Attitude.Level(), 0.5 * Math.PI / 180.0);
            double[] up = Attitude.Up(pitch);
            shipped.Begin(pitch, 0.0);
            double u0 = 0.5 - ((up[0] * 0.0) + (up[1] * WellEdge));
            double u1 = 0.5 - ((up[0] * WellLength) + (up[1] * WellEdge));
            Assert.That(u1, Is.GreaterThan(0.0), "the crest over the whole sloping edge");
            double sloping = 2.0 * rate * WellLength * (Math.Pow(u0, 2.5) - Math.Pow(u1, 2.5)) / (2.5 * (u0 - u1));
            Assert.That(
                shipped.Into(0, WellDeck), Is.EqualTo(sloping).Within(sloping * 1e-6), "a sloping edge's integral");
        }

        [Test]
        public void FreeingPortsHoldTheWellWhereShippingEqualsDraining()
        {
            // The crest 0.25 m over both 20 m edges ships discharge × 40 × √(2g) × 0.25^1.5; the
            // ports, under the sea, drain discharge × 16 × √(2g h), h the well's water over the
            // sea: they balance at h = (40 / 16)² × 0.25³ = 0.0977 m, under the edges — at a
            // second's step or the bake's longest, its head solved for the step as a stiff
            // cell's is.
            double expected = Math.Pow(2.0 * WellLength / Ports, 2.0) * Math.Pow(0.25, 3.0);
            HitDamage damage = new HitDamage();
            damage.WaveHeight = WavesReaching(0.5);
            SinkStepper stepper = new SinkStepper(BargeWithWell(true), damage, Flows());
            foreach (double seconds in new[] { 1.0, 10.0 })
            {
                FloodState state = Stepped(stepper, seconds, SimMath.CeilToInt(600.0 / seconds));
                double standing = state.Heads[0] - state.Sea;
                string what = "at a " + seconds + " s step";
                Assert.That(
                    standing, Is.EqualTo(expected).Within(0.01 * expected), what + ": over the sea, ±1%");
                FloodState later = stepper.Step(state, seconds);

                // Within what the held solve leaves in the well's water (SurplusTolerance).
                double still = 2.0 * SinkStepper.SurplusTolerance / (WellLength * WellBreadth);
                Assert.That(later.Heads[0], Is.EqualTo(state.Heads[0]).Within(still), what + ": and stays there");
                Assert.That(
                    later.SeaGiven, Is.EqualTo(later.Total()).Within(1e-6), what + ": on the sea's account");
            }
        }

        [Test]
        public void WaterOnAWideDeckHeelsHerMoreThanInANarrowTank()
        {
            // The same 40 m³, its centre at the same height, a ton on her starboard rail: loose
            // on a deck across her whole 12 m beam it runs to the low side and heels her more
            // than in a tank 2 m wide — its surface's l b³ / 12 the larger by far (R23).
            double[] heels = new double[2];
            int which = 0;
            foreach (bool wide in new[] { true, false })
            {
                BoxBarge barge = new BoxBarge(40.0, 12.0, 10.0, 4.0, 3.0);
                barge.SectionLength = 2.0;
                if (wide)
                {
                    FloodCell cell = barge.Cell("deck", new Vec3(-5.0, 1.0, -6.0), new Vec3(5.0, 2.0, 6.0));
                    cell.Kind = FloodCell.CellKind.OpenWell;
                }
                else
                {
                    double floorY = 1.0 + (40.0 / 120.0 * 0.5) - 1.0;
                    barge.Cell("tank", new Vec3(-5.0, floorY, -1.0), new Vec3(5.0, floorY + 3.0, 1.0));
                }

                ShipStructure structure = barge.Structure();
                MassItem weight = new MassItem();
                weight.Name = "weight";
                weight.Mass = 1000.0;
                weight.Centre = new Vec3(0.0, 2.0, 5.0);
                weight.Along = new Vec2(-1.0, 1.0);
                structure.Mass.Add(weight);
                SinkStepper stepper = new SinkStepper(structure, new HitDamage(), SeaPhysics.LoadDefault(TestData.Root));
                FloodState state = stepper.Start();
                state.Water[0] = 40.0;
                state.Heads[0] = stepper.Head(0, 40.0);
                while (state.Seconds < Settle)
                {
                    state = stepper.Advance(state);
                    if (Math.Abs(state.RollRate) < BakePiece.StillTurn && state.Seconds > 60.0)
                    {
                        break;
                    }
                }

                heels[which] = BoxBarge.HeelDeg(state.Rotation);
                which++;
            }

            Assert.That(heels[1], Is.GreaterThan(0.0), "the tank: heeled to the weight's side");
            Assert.That(
                heels[0], Is.GreaterThan(heels[1] * 1.3), "the wide deck: further (" + heels[0] + "° vs " + heels[1] + "°)");
        }

        /// <summary>
        /// The sea's constants with the attitude and air stages off: water moves, every cell's
        /// air goes free, and she only heaves.
        /// </summary>
        [Test]
        public void TheSeaIsDrawnOnceAfterTheFirstHitsDraws()
        {
            // The trawler's sea: drawn from her scenario's band right after the first hit's draws
            // — gash, doors, openings — and the same however often the rule redraws; a client
            // draws it again from the timeline's origin.
            ShipStructure structure = TestData.Structure("trawler");
            SinkScenario scenario = TestData.ReferenceScenario("trawler_open_sea");
            SeaPhysics sea = TestData.Sea();
            Assert.That(scenario.HasWaves(), Is.True, "her open sea has waves");
            SimRng stream = SeedStreams.Derive(Seed, "sink");
            MustSink.Choice choice = MustSink.Choose(structure, scenario, stream, sea);
            SimRng again = SeedStreams.Derive(Seed, "sink");
            IcebergHit first = IcebergHit.Draw(scenario.Hit!, again);
            HitMapper.Map(first, structure, scenario.Hit!, again);
            double drawn = scenario.DrawWaveHeight(again);
            Assert.That(choice.Damage!.WaveHeight, Is.EqualTo(drawn), "drawn after the first hit's draws");
            Assert.That(drawn, Is.InRange(scenario.WaveHeight.X, scenario.WaveHeight.Y), "within her band");
            long[] origin = choice.Timeline!.Origin;
            Assert.That(origin.Length, Is.EqualTo(Enum.GetValues(typeof(MustSink.Origin)).Length), "her timeline's origin keeps it");
            MustSink.Choice? client = MustSink.Replay(structure, scenario, SeedStreams.Derive(Seed, "sink"), choice.Timeline);
            Assert.That(client, Is.Not.Null, "a client draws her hit again");
            if (client != null)
            {
                Assert.That(client.Damage!.WaveHeight, Is.EqualTo(drawn), "and her sea");
            }

            // An origin whose sea is not the one her stream draws is refused, as is one that
            // leaves her sea out.
            long[] forged = (long[])origin.Clone();
            forged[(int)MustSink.Origin.WaveHeight] = BitConverter.DoubleToInt64Bits(drawn + 0.25);
            long[] cut = new long[(int)MustSink.Origin.WaveHeight];
            Array.Copy(origin, cut, cut.Length);
            foreach (long[] kept in new[] { forged, cut })
            {
                choice.Timeline.Origin = kept;
                Assert.That(
                    MustSink.Replay(structure, scenario, SeedStreams.Derive(Seed, "sink"), choice.Timeline),
                    Is.Null,
                    "a client refuses an origin of " + kept.Length + " with another sea");
            }
        }

        [Test]
        public void AStillSeaDrawsNothing()
        {
            // The steamer's open sea declares no waves: the rule draws nothing for it, her
            // timelines' origins end at the hit's width as they always did, and her bakes — the
            // golden match's among them (test_determinism) — are byte for byte what they were.
            SinkScenario scenario = TestData.ReferenceScenario("steamer_open_sea");
            Assert.That(scenario.HasWaves(), Is.False, "a still sea");
            SimRng stream = SeedStreams.Derive(Seed, "sink");
            long before = stream.State;
            Assert.That(scenario.DrawWaveHeight(stream), Is.EqualTo(0.0), "no waves");
            Assert.That(stream.State, Is.EqualTo(before), "and nothing drawn");
            for (long seedValue = 1; seedValue <= 3; seedValue++)
            {
                MustSink.Choice choice = TestData.MatchHit(seedValue);
                Assert.That(choice.Damage!.WaveHeight, Is.EqualTo(0.0), "struck in a still sea");
                Assert.That(choice.Timeline!.Origin.Length, Is.EqualTo((int)MustSink.Origin.WaveHeight), "no wave kept");
            }
        }

        private static SeaPhysics Flows()
        {
            SeaPhysics flows = SeaPhysics.LoadDefault(TestData.Root);
            flows.Attitude = false;
            flows.Air = false;
            return flows;
        }

        /// <summary>The wave height whose crest stands reach over the still sea.</summary>
        private static double WavesReaching(double reach)
        {
            return reach / SeaPhysics.LoadDefault(TestData.Root).WaveReach;
        }

        /// <summary>
        /// A broad barge, the sea at 0 up her, with the open well and — when ports — its
        /// freeing ports.
        /// </summary>
        private static ShipStructure BargeWithWell(bool ports)
        {
            BoxBarge barge = new BoxBarge(Broad, Broad, 20.0, 10.0, 0.0);
            barge.SectionLength = Broad / 4.0;
            FloodCell well = barge.Cell(
                "well", new Vec3(0.0, WellDeck, 0.0), new Vec3(WellLength, WellEdge, WellBreadth));
            well.Kind = FloodCell.CellKind.OpenWell;
            well.ShippingEdges = new[]
            {
                new Vec3(0.0, WellEdge, 0.0),
                new Vec3(WellLength, WellEdge, 0.0),
                new Vec3(0.0, WellEdge, WellBreadth),
                new Vec3(WellLength, WellEdge, WellBreadth),
            };
            if (ports)
            {
                ShipOpening port = new ShipOpening();
                port.Name = "freeing_ports";
                port.Kind = ShipOpening.OpeningKind.FreeingPort;
                port.Joins = new System.Collections.Generic.List<string> { "well", ShipOpening.Sea };
                port.Centre = new Vec3(WellLength * 0.5, WellDeck + 0.05, 0.0);
                port.Size = new Vec3(2.0, 0.1, 0.0);
                port.Area = Ports;
                barge.Openings.Add(port);
            }

            return barge.Structure();
        }

        /// <summary>A stepper stepped from its start by seconds a step for so many steps.</summary>
        private static FloodState Stepped(SinkStepper stepper, double seconds, int steps)
        {
            FloodState state = stepper.Start();
            for (int step = 0; step < steps; step++)
            {
                state = stepper.Step(state, seconds);
            }

            return state;
        }
    }
}
