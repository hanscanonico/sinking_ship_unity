using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Bodies at speeds no limit bounds never pass a wall, a floor, a deck or a railing: the
    /// fine steps of the Rust game's ADR 0110 (its tests/fast_bodies.rs).
    /// </summary>
    public class FastBodiesTests
    {
        /// <summary>m/s, from a walk to far past anything the rules give.</summary>
        private static readonly double[] Speeds = { 5.0, 11.8, 12.0, 23.5, 24.0, 40.0, 75.0, 120.0, 233.0, 480.0, 1000.0, 3000.0 };

        private static InputFrame Frame(int seat, Vec2 move, int buttons)
        {
            return Sims.Frame(seat, move, buttons);
        }

        /// <summary>The flat deck with one wall across her, at an x, so thick, 3 m high.</summary>
        private static ShipLayout Walled(double at, double thick, double top = 3.0)
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            ShipBlocker wall = new ShipBlocker();
            wall.Area = new Rect2(new Vec2(at, -3.0), new Vec2(thick, 6.0));
            wall.Bottom = 0.0;
            wall.Top = top;
            layout.Blockers = new List<ShipBlocker> { wall };
            return layout;
        }

        /// <summary>The flat deck with one box on her, 10 m by 4, 0.8 m high.</summary>
        private static ShipLayout Boxed()
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            ShipBlocker box = new ShipBlocker();
            box.Area = new Rect2(new Vec2(4.0, -2.0), new Vec2(10.0, 4.0));
            box.Bottom = 0.0;
            box.Top = 0.8;
            layout.Blockers = new List<ShipBlocker> { box };
            return layout;
        }

        /// <summary>Seat 0 holding so many of a kind, alone on a layout.</summary>
        private static MatchSim Stacked(BonusKind kind, int count, ShipLayout layout)
        {
            BonusRules rules = TestData.BonusRulesOf(600.0, 45.0, 0.0, new List<BonusKind> { kind });
            MatchSim made = Sims.BonusSim(rules, 1, layout);
            List<int> held = new List<int>();
            for (int copy = 0; copy < count; copy++)
            {
                held.Add(0);
            }

            made.State.Seats[0].Bonuses = held;
            return made;
        }

        [Test]
        public void ABodySentAtAnySpeedNeverPassesAThinWall()
        {
            // The thinnest walls her layouts have, 1.2 cm and 10 cm, met from afar or touching.
            foreach (double thick in new[] { 0.0122, 0.1 })
            {
                foreach (double speed in Speeds)
                {
                    foreach (double start in new[] { -2.0, 2.0, 2.37, 2.6 })
                    {
                        MatchSim sim = Sims.Sim(1, null, Walled(3.0, thick));
                        Sims.Place(sim, 0, new Vec3(start, 0.0, 0.0), 0.0);
                        PlayerState player = sim.State.Seats[0];
                        player.Vel = new Vec3(speed, 0.0, 0.0);
                        player.StaggerTicks = Ticks.Rate * 10;
                        Sims.Step(sim, 3);
                        Assert.That(
                            sim.State.Seats[0].Pos.X,
                            Is.LessThan(3.0),
                            speed + " m/s from " + start + " at a " + thick + " m wall: through");
                    }
                }
            }
        }

        [Test]
        public void TwentySprintsRunIntoAWallAndARailingAndGoThroughNeither()
        {
            BonusKind sprint = TestData.BonusKindNamed("sprint");
            MatchSim walledIn = Stacked(sprint, 20, Walled(3.0, 0.1));
            Sims.Place(walledIn, 0, new Vec3(-10.0, 0.0, 0.0), 0.0);
            Sims.Step(walledIn, Frame(0, Vec2.Right, 0), Ticks.Rate);
            Assert.That(walledIn.State.Seats[0].Pos.X, Is.LessThan(3.0), "short of the wall");

            MatchSim railed = Stacked(sprint, 20, TestData.Layout("flat_deck"));
            Sims.Place(railed, 0, new Vec3(-8.0, 0.0, -3.0), 90.0);
            Sims.Step(railed, Frame(0, new Vec2(0.0, 1.0), 0), Ticks.Rate);
            PlayerState player = railed.State.Seats[0];
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "aboard");
            Assert.That(player.Pos.Z, Is.LessThan(4.0), "inside the rail");
        }

        [Test]
        public void TwentyHighJumpsNeverPutAHeadThroughADeckNorFeetThroughAFloor()
        {
            BrawlRules rules = TestData.Rules();
            BonusKind high = TestData.HighJump();

            // Under the steamer's main deck, on her lower deck 2.6 m down.
            MatchSim below = Stacked(high, 20, TestData.Layout("steamer"));
            Sims.Place(below, 0, new Vec3(-9.0, -2.6, 0.0), 0.0);
            Sims.Step(below, Frame(0, Vec2.Zero, InputFrame.Jump), 1);
            for (int tick = 0; tick < Ticks.Rate * 3; tick++)
            {
                Sims.Step(below, Frame(0, Vec2.Zero, 0), 1);
                double feet = below.State.Seats[0].Pos.Y;
                Assert.That(feet, Is.LessThanOrEqualTo(-rules.BodyHeight + 1e-6), "head through the deck");
                Assert.That(feet, Is.GreaterThanOrEqualTo(-2.6 - 1e-6), "feet through the floor");
            }

            MatchSim open = Stacked(high, 20, TestData.Layout("flat_deck"));
            Sims.Place(open, 0, new Vec3(-12.0, 0.0, 0.0), 0.0);
            Sims.Step(open, Frame(0, Vec2.Right, InputFrame.Jump), 1);
            double apex = 0.0;
            for (int tick = 0; tick < Ticks.Rate * 5; tick++)
            {
                Sims.Step(open, Frame(0, Vec2.Right, 0), 1);
                PlayerState player = open.State.Seats[0];
                apex = SimMath.Max(apex, player.Pos.Y);
                Assert.That(player.Pos.Y, Is.GreaterThanOrEqualTo(-1e-6), "through the deck");
            }

            Assert.That(apex, Is.GreaterThan(10.0), "up some 13 m");
            Assert.That(open.State.Seats[0].Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "landed");
        }

        [Test]
        public void AFallAtAnySpeedLandsOnATopItCrosses()
        {
            // At metres a tick, on a slant that crosses the top over it.
            foreach (double speed in new[] { 30.0, 120.0, 300.0, 600.0, 1200.0 })
            {
                MatchSim sim = Sims.Sim(1, null, Boxed());
                Sims.Fly(sim, 0, new Vec3(3.0, 1.0, 0.0), new Vec3(speed, -speed / 20.0, 0.0));
                List<SimEvent> events = new List<SimEvent>();
                for (int tick = 0; tick < Ticks.Rate; tick++)
                {
                    events.AddRange(Sims.Step(sim, 1));
                    Vec3 at = sim.State.Seats[0].Pos;
                    bool inside = at.X >= 4.0 - 0.4
                        && at.X < 14.0 + 0.4
                        && SimMath.Abs(at.Z) < 2.0 + 0.4
                        && at.Y < 0.8 - 1e-6
                        && at.Y > -1.7;
                    Assert.That(inside, Is.False, speed + " m/s: inside the box at " + at);
                }

                double? on = FirstLanding(sim, events, new Vec3(9.0, 0.0, 0.0));
                Assert.That(on, Is.Not.Null, speed + " m/s: landed");
                Assert.That(on!.Value, Is.EqualTo(0.8).Within(1e-6), speed + " m/s: first on the top");
            }
        }

        /// <summary>The height at a point of the surface a seat first landed on, or null for none.</summary>
        private static double? FirstLanding(MatchSim sim, List<SimEvent> events, Vec3 at)
        {
            List<SimEvent> landed = Sims.Of(events, SimEvent.EventKind.Landed);
            if (landed.Count == 0)
            {
                return null;
            }

            return sim.Surfaces.HeightAt(landed[0].Surface, at);
        }

        /// <summary>(speed, feet, inset): over the top as the feet cross it, past its edge a tick later.</summary>
        private static List<double[]> SteepFalls(double top)
        {
            List<double[]> falls = new List<double[]>();
            foreach (double speed in new[] { 13.0, 15.0, 20.0, 30.0, 60.0, 120.0 })
            {
                double tick = speed * Ticks.SecondsPerTick;
                foreach (double over in new[] { 0.01, tick * 0.3 })
                {
                    falls.Add(new[] { speed, top + over, tick * 0.1 * 0.6 });
                }
            }

            return falls;
        }

        [Test]
        public void ASteepFastFallLandsOnABoxCornerItCrosses()
        {
            foreach (double[] fall in SteepFalls(0.8))
            {
                double speed = fall[0];
                double feet = fall[1];
                double inset = fall[2];
                MatchSim sim = Sims.Sim(1, null, Boxed());
                double side = speed * 0.1 / SimMath.Sqrt(2.0);
                Sims.Fly(sim, 0, new Vec3(4.0 + inset, feet, 2.0 - inset), new Vec3(-side, -speed, side));
                List<SimEvent> events = Sims.Step(sim, Ticks.Rate);
                Assert.That(
                    FirstLanding(sim, events, new Vec3(9.0, 0.0, 0.0)),
                    Is.EqualTo(0.8),
                    speed + " m/s from " + feet + " m: on the box's top");
            }
        }

        [Test]
        public void ASteepFastFallLandsOnAThinDecksEdgeItCrosses()
        {
            foreach (double[] fall in SteepFalls(2.0))
            {
                double speed = fall[0];
                double feet = fall[1];
                double inset = fall[2];
                ShipLayout layout = TestData.Layout("flat_deck");
                ShipPlatform upper = layout.Platforms[0].Copy();
                upper.Name = "upper";
                upper.Area = new Rect2(new Vec2(-15.0, -4.0), new Vec2(15.0, 8.0));
                upper.Height = 2.0;
                layout.Platforms.Add(upper);
                MatchSim sim = Sims.Sim(1, null, layout);
                Sims.Fly(sim, 0, new Vec3(-inset, feet, 0.0), new Vec3(speed * 0.1, -speed, 0.0));
                List<SimEvent> events = Sims.Step(sim, Ticks.Rate);
                Assert.That(
                    FirstLanding(sim, events, new Vec3(-5.0, 0.0, 0.0)),
                    Is.EqualTo(2.0),
                    speed + " m/s from " + feet + " m: on the upper deck");
            }
        }

        [Test]
        public void AKnockbackAtFifteenToTwentyMetresASecondNeverPassesALowThinWall()
        {
            // Its feet start a hair over the wall's top, sinking.
            foreach (double speed in new[] { 12.5, 15.0, 17.5, 20.0, 23.0 })
            {
                foreach (double gap in new[] { 0.0, 0.05, 0.2 })
                {
                    MatchSim sim = Sims.Sim(1, null, Walled(3.0, 0.1, 0.8));
                    Sims.Fly(sim, 0, new Vec3(2.6 - gap, 0.81, 0.0), new Vec3(speed, -6.0, 0.0));
                    sim.State.Seats[0].StaggerTicks = Ticks.Rate * 10;
                    for (int tick = 0; tick < Ticks.Rate; tick++)
                    {
                        Sims.Step(sim, 1);
                        Vec3 at = sim.State.Seats[0].Pos;
                        Assert.That(at.X, Is.LessThan(3.0), speed + " m/s from " + gap + " m off: past the wall at " + at);
                    }
                }
            }
        }

        [Test]
        public void AKnockbackAtFifteenToTwentyMetresASecondIntoARailingTipsOverIt()
        {
            foreach (double speed in new[] { 15.0, 17.5, 20.0 })
            {
                MatchSim sim = Sims.Sim(1, null, TestData.Layout("flat_deck"));
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 3.0), 0.0);
                PlayerState player = sim.State.Seats[0];
                player.Vel = new Vec3(0.0, 0.0, speed);
                player.StaggerTicks = Ticks.Rate * 10;
                List<SimEvent> events = Sims.Step(sim, 3);
                Assert.That(Sims.Of(events, SimEvent.EventKind.Vaulted), Is.Not.Empty, speed + " m/s: vaulted");
                PlayerState after = sim.State.Seats[0];
                Assert.That(
                    after.Body != PlayerState.PlayerBody.Grounded || after.Pos.Z < 4.0,
                    Is.True,
                    speed + " m/s: on its feet past the rail at " + after.Pos);
            }
        }

        [Test]
        public void FiveSprintsRunAndJumpIntoARailingAndGoThroughNeitherWay()
        {
            BonusKind sprint = TestData.BonusKindNamed("sprint");
            foreach (int buttons in new[] { 0, InputFrame.Jump })
            {
                foreach (double from in new[] { -3.0, 2.0, 3.0 })
                {
                    MatchSim railed = Stacked(sprint, 5, TestData.Layout("flat_deck"));
                    Sims.Place(railed, 0, new Vec3(-8.0, 0.0, from), 90.0);
                    List<SimEvent> events = Sims.Step(railed, Frame(0, new Vec2(0.0, 1.0), buttons), Ticks.Rate * 2);
                    Assert.That(
                        Sims.Of(events, SimEvent.EventKind.Vaulted),
                        Is.Empty,
                        "from " + from + ", buttons " + buttons + ": never tipped over its own run");
                    Assert.That(
                        railed.State.Seats[0].Pos.Z,
                        Is.LessThan(4.0 - 0.3),
                        "from " + from + ", buttons " + buttons + ": inside the rail");
                }
            }
        }

        /// <summary>The reference had no fine steps: its rules leave them off (TestData.AsReference).</summary>
        [Test]
        public void TheReferenceHasNoFineStepsAndTheGameItsData()
        {
            Assert.That(TestData.Rules().FastRadii, Is.EqualTo(1.0), "the game's: a radius a tick");
            Assert.That(TestData.Rules().FineStep, Is.EqualTo(0.25), "a quarter of a radius a step");
            Assert.That(TestData.ReferenceRules(TestData.Rules()).FastRadii, Is.EqualTo(double.PositiveInfinity));
            BrawlRules wide = TestData.Rules();
            wide.FineStep = 0.9;
            Assert.That(wide.Problems(), Is.Not.Empty, "a fine step past a radius less its give");
            BrawlRules none = TestData.Rules();
            none.FastRadii = 0.0;
            Assert.That(none.Problems(), Is.Not.Empty, "no fast radii");
        }
    }
}
