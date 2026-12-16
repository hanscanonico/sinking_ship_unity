using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_swimming.gd, test for test. The sea as a
    /// countdown (SH5): swimming, the cold meter, wading and climbing out. A height or a speed
    /// the Godot test writes into a body is rounded as its Vector3 holds it (Put, Lift).
    /// </summary>
    public class SwimmingTests
    {
        /// <summary>Just past the starboard edge of the flat deck, outside its hull.</summary>
        private const double OutsideZ = 4.6;
        private static readonly Vec2 TowardPort = new Vec2(0.0, -1.0);

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        /// <summary>A body's feet set at a height, as a Godot Vector3 holds it.</summary>
        private static void Put(PlayerState player, double y)
        {
            player.Pos = player.Pos.WithY(y).Held();
        }

        /// <summary>A body's speed upward, as a Godot Vector3 holds it.</summary>
        private static void Lift(PlayerState player, double speed)
        {
            player.Vel = player.Vel.WithY(speed).Held();
        }

        /// <summary>
        /// Two seats on the flat deck standing a freeboard out of the sea under a sinking:
        /// seat 0 afloat just outside its starboard edge, seat 1 standing well clear of it.
        /// </summary>
        private static MatchSim BesideTheDeck(double freeboard, SinkScenario? sinking = null)
        {
            MatchSim sim = Sims.Sim(2, sinking, Sims.LowDeck(freeboard));
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, OutsideZ));
            return sim;
        }

        [Test]
        public void EnteringTheSeaStartsSwimming()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            Sims.Place(sim, 0, new Vec3(6.0, 0.0, 4.5));
            PlayerState swimmer = sim.State.Seats[0];
            List<SimEvent> entered = new List<SimEvent>();
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                entered.AddRange(Sims.Of(Sims.Step(sim), SimEvent.EventKind.EnteredWater));
                if (entered.Count != 0)
                {
                    break;
                }
            }

            Assert.That(entered.Count, Is.EqualTo(1), "it went into the sea");
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(swimmer.Surface, Is.EqualTo(Surfaces.None));
            Assert.That(swimmer.IsOut(), Is.False, "the sea is no longer a wall");

            // The fall dunks it under before the water floats it back up to rest.
            double deepest = double.PositiveInfinity;
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                Sims.Step(sim);
                deepest = SimMath.Min(deepest, swimmer.Pos.Y);
            }

            double sea = sim.Pose().WaterHeight(swimmer.Pos);
            Assert.That(swimmer.Pos.Y, Is.EqualTo(sea - rules.SwimDepth).Within(0.0001), "feet swim_depth under");
            Assert.That(swimmer.Vel, Is.EqualTo(Vec3.Zero), "afloat");
            Assert.That(deepest, Is.LessThan(sea - rules.SwimDepth - 0.2), "dunked on the way in");
            Assert.That(swimmer.Pos.Y + rules.BodyHeight, Is.GreaterThan(sea), "the head rides above the sea");

            Sims.Step(sim, Sims.Frame(0, Vec2.Down), Ticks.Rate);
            Vec2 planar = new Vec2(swimmer.Vel.X, swimmer.Vel.Z).Held();
            Assert.That(planar.Length(), Is.EqualTo(rules.SwimSpeed).Within(0.0001), "it swims at swim_speed");
        }

        /// <summary>
        /// Seat 0 dropped from rest a height over the open sea beside the flat deck; returns
        /// the deepest its feet went under the sea and the seconds it took to float back up
        /// to rest, infinity when it never did (it went out first).
        /// </summary>
        private static double[] DropIntoTheSea(double height)
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            PlayerState faller = sim.State.Seats[0];
            double sea = sim.Pose().WaterHeight(new Vec3(0.0, 0.0, 8.0));
            faller.Pos = new Vec3(0.0, sea + height, 8.0).Held();
            faller.Vel = Vec3.Zero;
            faller.Body = PlayerState.PlayerBody.Airborne;
            faller.Surface = Surfaces.None;
            double deepest = 0.0;
            int entered = -1;
            int ticks = 4 * Ticks.FromSeconds(rules.ColdMeter);
            for (int tick = 0; tick < ticks; tick++)
            {
                Sims.Step(sim);
                if (faller.IsOut())
                {
                    break;
                }

                deepest = SimMath.Max(deepest, sea - faller.Pos.Y);
                if (entered < 0 && faller.Body == PlayerState.PlayerBody.Swimming)
                {
                    entered = tick;
                }

                bool resting = SimMath.Abs(faller.Pos.Y - (sea - rules.SwimDepth)) < 0.0001;
                if (entered >= 0 && resting && faller.Vel.Y == 0.0)
                {
                    return new[] { deepest, (tick - entered) * Ticks.SecondsPerTick };
                }
            }

            return new[] { deepest, double.PositiveInfinity };
        }

        [Test]
        public void AHighFallDunksNoDeeperThanDunkDepth()
        {
            BrawlRules rules = Rules();

            // Off a Titanic's boat deck: it surfaces with most of its cold meter to spare.
            double[] high = DropIntoTheSea(18.0);
            double overshoot = SimMath.Sqrt(2.0 * rules.DunkDrag * rules.DunkDepth) * Ticks.SecondsPerTick;
            Assert.That(high[0], Is.LessThan(rules.DunkDepth + overshoot + 0.0001), "dunked no deeper than the cap");
            Assert.That(high[1], Is.LessThan(rules.ColdMeter * 0.5), "afloat with its meter half full or more");

            // Off a low deck the cap never bites: it dunks as deep as the drag alone takes it.
            double[] low = DropIntoTheSea(3.0);
            double dunk = 2.0 * rules.Gravity * 3.0 / (2.0 * rules.DunkDrag);
            Assert.That(dunk, Is.LessThan(rules.DunkDepth), "a 3 m fall stops short of the cap");
            Assert.That(low[0], Is.EqualTo(dunk).Within(0.5), "dunked by the drag alone");
        }

        [Test]
        public void ColdMeterPutsYouOutAtZero()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 8.0));
            PlayerState swimmer = sim.State.Seats[0];
            List<SimEvent> outs = new List<SimEvent>();
            double previous = swimmer.Cold;
            int ticks = 2 * Ticks.FromSeconds(rules.ColdMeter);
            for (int tick = 0; tick < ticks; tick++)
            {
                outs.AddRange(Sims.Of(Sims.Step(sim), SimEvent.EventKind.SeatOut));
                if (swimmer.IsOut())
                {
                    break;
                }

                Assert.That(swimmer.Cold, Is.LessThan(previous), "it drains every tick in the sea");
                previous = swimmer.Cold;
            }

            Assert.That(swimmer.IsOut(), Is.True);
            Assert.That(swimmer.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            Assert.That(swimmer.Cold, Is.EqualTo(0.0));
            Assert.That(swimmer.OutTick, Is.EqualTo(Ticks.FromSeconds(rules.ColdMeter)).Within(1));
            Assert.That(outs[0].Seat, Is.EqualTo(0));
            Assert.That(outs[0].Cause, Is.EqualTo(PlayerState.Cause.Cold));
            Assert.That(outs[0].Place, Is.EqualTo(2));
            Assert.That(sim.IsOver(), Is.False, "the last one dry plays on to her end");
        }

        [Test]
        public void ClimbNeedsAnEdgeWithinReach()
        {
            BrawlRules rules = Rules();
            int climbTicks = Ticks.FromSeconds(rules.ClimbTime);

            // The deck 0.4 m out of the sea, its railing along this stretch: in reach, and a
            // railing never stops a climb.
            MatchSim sim = BesideTheDeck(0.4);
            PlayerState swimmer = sim.State.Seats[0];
            List<SimEvent> climbed = Sims.Of(
                Sims.Step(sim, Sims.Frame(0, TowardPort), climbTicks + 1), SimEvent.EventKind.ClimbedOut);
            Assert.That(climbed.Count, Is.EqualTo(1), "climbed out");
            Assert.That(climbed[0].Tick, Is.EqualTo(climbTicks), "over climb_time");
            Assert.That(climbed[0].Seat, Is.EqualTo(0));
            Assert.That(climbed[0].Surface, Is.EqualTo(0));
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(swimmer.Pos.Y, Is.EqualTo(0.0), "standing on the deck");
            Assert.That(swimmer.Pos.Z, Is.LessThan(4.0 - rules.BodyRadius), "the whole circle on it");

            // Pressing away from the edge, or toward one out of reach: no climb.
            MatchSim away = BesideTheDeck(0.4);
            Sims.Step(away, Sims.Frame(0, Vec2.Down), 3 * climbTicks);
            Assert.That(away.State.Seats[0].Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "pressing away");
            MatchSim high = BesideTheDeck(rules.ClimbReach + 0.2);
            Sims.Step(high, Sims.Frame(0, TowardPort), 3 * climbTicks);
            Assert.That(high.State.Seats[0].Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "out of reach");
            Assert.That(high.State.Seats[0].IsClimbing(), Is.False);
        }

        [Test]
        public void AClimberCanBeShovedBack()
        {
            BrawlRules rules = Rules();
            MatchSim sim = BesideTheDeck(0.4);
            PlayerState climber = sim.State.Seats[0];
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 3.4), 90.0);
            Dictionary<int, InputFrame> press = Sims.Frames(Sims.Frame(0, TowardPort), Sims.Frame(1));
            Sims.Step(sim, press, 4);
            Assert.That(climber.IsClimbing(), Is.True, "it started up");
            double cold = climber.Cold;
            Sims.Step(sim, Sims.Frames(press[0], Sims.Frame(1, Vec2.Zero, InputFrame.Shove)));
            List<SimEvent> knocked = new List<SimEvent>();
            int ticks = Ticks.FromSeconds(rules.ClimbTime);
            for (int tick = 0; tick < ticks; tick++)
            {
                List<SimEvent> events = Sims.Step(sim, press);
                knocked.AddRange(Sims.Of(events, SimEvent.EventKind.KnockedBackIn));
                Assert.That(Sims.Of(events, SimEvent.EventKind.ClimbedOut), Is.Empty, "it never got up");
                if (knocked.Count != 0)
                {
                    break;
                }
            }

            Assert.That(knocked.Count, Is.EqualTo(1), "the shove landed on the climb");
            Assert.That(knocked[0].Seat, Is.EqualTo(0));
            Assert.That(knocked[0].Credit, Is.EqualTo(1));
            Assert.That(climber.IsClimbing(), Is.False);
            Assert.That(climber.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(climber.IsStaggered(), Is.True);
            Assert.That(
                climber.Cold,
                Is.EqualTo(cold - rules.ClimbPenalty).Within(0.0001),
                "climb_penalty colder, held in the stop");
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), Sims.Frame(1)), Ticks.Rate);
            double sea = sim.Pose().WaterHeight(climber.Pos);
            Assert.That(climber.Pos.Y, Is.LessThan(sea), "back in the sea");
            Assert.That(climber.Pos.Z, Is.GreaterThan(4.0), "off the edge it was climbing");
        }

        [Test]
        public void ColdRegeneratesSlowlyOnDeck()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            PlayerState dried = sim.State.Seats[0];
            dried.Cold = 1.0;
            Sims.Step(sim, Ticks.Rate);
            Assert.That(dried.Cold, Is.EqualTo(1.0 + rules.ColdRegen).Within(0.0001), "cold_regen a second");
            dried.Cold = rules.ColdMeter - 0.01;
            Sims.Step(sim, Ticks.Rate);
            Assert.That(dried.Cold, Is.EqualTo(rules.ColdMeter), "never past a full meter");

            // Back in the sea before the meter has refilled, it lasts only what it got back.
            dried.Cold = 1.0 + rules.ColdRegen;
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 8.0));
            Sims.Step(sim, Ticks.FromSeconds(1.0 + rules.ColdRegen) + 1);
            Assert.That(dried.IsOut(), Is.True, "a second dunking soon after the first is shorter");
        }

        [Test]
        public void WadingSlowsAndDeepWaterSwims()
        {
            BrawlRules rules = Rules();
            List<PlayerState.PlayerBody> bodies = new List<PlayerState.PlayerBody>();
            List<double> speeds = new List<double>();
            List<double> colds = new List<double>();
            foreach (double sink in new[] { 0.4 + rules.StandDepth, 0.4 + rules.WadeDepth + 0.6 })
            {
                // Alone: with the whole deck awash, two swimmers would be the sea's to settle.
                SinkScenario flooded = TestData.ScenarioOf(new[] { new[] { 0.0, sink, 0.0, 0.0 } });
                MatchSim sim = Sims.Sim(1, flooded, Sims.LowDeck(0.4));
                Sims.Place(sim, 0, new Vec3(-4.0, 0.0, 0.0));
                PlayerState walker = sim.State.Seats[0];
                Sims.Step(sim, Sims.Frame(0, Vec2.Right), Ticks.Rate);
                bodies.Add(walker.Body);
                speeds.Add(new Vec2(walker.Vel.X, walker.Vel.Z).Held().Length());
                colds.Add(walker.Cold);
            }

            Assert.That(bodies[0], Is.EqualTo(PlayerState.PlayerBody.Grounded), "wading under wade_depth");
            double wade = SimMath.Lerp(rules.WadeSpeed, rules.WadeSpeedDeep, rules.StandDepth / rules.WadeDepth);
            Assert.That(speeds[0], Is.EqualTo(wade).Within(0.0001), "slowed to the wade speed of its depth");
            Assert.That(colds[0], Is.EqualTo(rules.ColdMeter), "wading is not swimming");
            Assert.That(bodies[1], Is.EqualTo(PlayerState.PlayerBody.Swimming), "swimming past wade_depth");
            Assert.That(speeds[1], Is.EqualTo(rules.SwimSpeed).Within(0.0001));
            Assert.That(colds[1], Is.LessThan(rules.ColdMeter));
        }

        [Test]
        public void SwimmersCannotShove()
        {
            MatchSim sim = Sims.Sim(2);
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 8.0), 90.0);
            Sims.Swim(sim, 1, new Vec3(0.0, 0.0, 8.9), -90.0);
            PlayerState swimmer = sim.State.Seats[0];
            int[] presses = { InputFrame.Shove, 0, InputFrame.Brace, InputFrame.Shove, 0, InputFrame.Jump };
            foreach (int buttons in presses)
            {
                List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Zero, buttons), 4);
                Assert.That(swimmer.Action, Is.EqualTo(PlayerState.PlayerAction.Idle), "no windup");
                Assert.That(swimmer.Bracing, Is.False, "no brace");
                Assert.That(Sims.Of(events, SimEvent.EventKind.ShoveLanded), Is.Empty);
                Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "no jump out of the water");
                Assert.That(swimmer.Jumped, Is.False);
            }

            Assert.That(sim.State.Seats[1].IsStaggered(), Is.False, "and nobody pushed");
        }

        [Test]
        public void AShoveStillPushesASwimmer()
        {
            // A deck awash enough that a body on it can reach the swimmer beside it.
            MatchSim sim = BesideTheDeck(0.2);
            PlayerState swimmer = sim.State.Seats[0];
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 3.4), 90.0);
            Sims.Step(sim, Sims.Frame(1, Vec2.Zero, InputFrame.Shove));
            Sims.Step(sim, Sims.Frame(1), 5);
            Assert.That(swimmer.IsStaggered(), Is.True, "the shove landed");
            Assert.That(swimmer.LastHitBy, Is.EqualTo(1));
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(Sims.Sent(swimmer).Y, Is.GreaterThan(0.0), "sent away from the deck");
            Sims.Step(sim, Sims.Frame(1), Ticks.Rate);
            Assert.That(swimmer.Pos.Z, Is.GreaterThan(OutsideZ + 1.0));
        }

        [Test]
        public void ASwimmerFrozenInAHitStopHoldsItsCold()
        {
            MatchSim sim = BesideTheDeck(0.2);
            PlayerState swimmer = sim.State.Seats[0];
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 3.4), 90.0);
            InputFrame frame = Sims.Frame(1, Vec2.Zero, InputFrame.Shove);
            bool landed = false;
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                double cold = swimmer.Cold;
                landed = Sims.Of(Sims.Step(sim, frame), SimEvent.EventKind.ShoveLanded).Count != 0;
                frame = Sims.Frame(1);
                if (landed)
                {
                    Assert.That(swimmer.Cold, Is.EqualTo(cold), "held on the tick the shove lands");
                    break;
                }
            }

            Assert.That(landed, Is.True, "the shove landed");
            Assert.That(swimmer.IsFrozen(), Is.True);
            double held = swimmer.Cold;
            while (swimmer.IsFrozen())
            {
                Sims.Step(sim, frame);
                if (swimmer.IsFrozen())
                {
                    Assert.That(swimmer.Cold, Is.EqualTo(held), "held through the stop");
                }
            }

            Assert.That(swimmer.Cold, Is.LessThan(held), "and draining again the tick it ends");
        }

        [Test]
        public void AShoveOnAClimberKnocksItBackInThroughTheHitStop()
        {
            MatchSim sim = BesideTheDeck(0.4);
            PlayerState climber = sim.State.Seats[0];
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 3.4), 90.0);
            Dictionary<int, InputFrame> press = Sims.Frames(Sims.Frame(0, TowardPort), Sims.Frame(1));
            Sims.Step(sim, press, 4);
            Assert.That(climber.IsClimbing(), Is.True, "it started up");
            Dictionary<int, InputFrame> frames = Sims.Frames(press[0], Sims.Frame(1, Vec2.Zero, InputFrame.Shove));
            List<SimEvent> knocked = new List<SimEvent>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                knocked = Sims.Of(Sims.Step(sim, frames), SimEvent.EventKind.KnockedBackIn);
                frames = press;
                if (knocked.Count != 0)
                {
                    break;
                }
            }

            Assert.That(knocked.Count, Is.EqualTo(1), "knocked back in on the tick the shove lands");
            Assert.That(climber.IsFrozen(), Is.True, "the hit stops it");
            Assert.That(climber.IsClimbing(), Is.False, "its climb is over at once");
            Assert.That(climber.Vel, Is.EqualTo(Vec3.Zero), "held still");
            Assert.That(Sims.Sent(climber).Y, Is.GreaterThan(0.0), "the knock waits, away from the deck");
            Vec3 where = climber.Pos;
            while (climber.IsFrozen())
            {
                Sims.Step(sim, press);
                Assert.That(climber.IsClimbing(), Is.False, "pressing on starts no climb in the stop");
                Assert.That(climber.Pos, Is.EqualTo(where), "nor moves it");
            }

            Sims.Step(sim, press);
            Assert.That(climber.Vel.Z, Is.GreaterThan(0.0), "the knock lands as the stop ends");
            Sims.Step(sim, 5);
            Assert.That(climber.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(climber.Pos.Z, Is.GreaterThan(where.Z), "back out into the sea");
        }

        [Test]
        public void ASwimmerCrossesASubmergedDeckEdge()
        {
            // The flat deck's whole edge under the sea, anywhere from too deep to climb out
            // onto to too deep to stand on: swimming in from the open sea, it floats over the
            // edge and onto the deck rather than meeting it as a wall.
            BrawlRules rules = Rules();
            foreach (double under in new[] { 0.4, 0.7, 1.0 })
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                SinkScenario flooded = TestData.ScenarioOf(new[] { new[] { 0.0, layout.Freeboard + under, 0.0, 0.0 } });
                MatchSim sim = Sims.Sim(1, flooded, layout);
                Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0));
                PlayerState swimmer = sim.State.Seats[0];
                Sims.Step(sim, Sims.Frame(0, TowardPort), 2 * Ticks.Rate);
                Assert.That(swimmer.Pos.Z, Is.LessThan(4.0 - rules.BodyRadius), under + " m under: over the edge");
                Assert.That(
                    swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), under + " m under: still swimming");
                Assert.That(swimmer.Pos.Y, Is.EqualTo(0.0).Within(0.0001), under + " m under: on the flooded deck");
            }
        }

        [Test]
        public void ASwimmerUnderAFloodingDeckStaysInsideTheHull()
        {
            // The steamer's lower deck filling to over the main deck above it: a swimmer in a
            // port cabin, pressed against the hull, swims for the hull side all the while.
            BrawlRules rules = Rules();
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario rising = TestData.ScenarioOf(
                new[]
                {
                    new[] { 0.0, layout.Freeboard - 0.6, 0.0, 0.0 },
                    new[] { 2.0, layout.Freeboard + 0.3, 0.0, 0.0 },
                });
            MatchSim sim = Sims.Sim(2, rising, layout);
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, 0.0));
            Sims.Swim(sim, 0, new Vec3(-11.0, 0.0, -4.25));
            PlayerState swimmer = sim.State.Seats[0];
            swimmer.Cold = 100.0;
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                Sims.Step(sim, Sims.Frame(0, new Vec2(0.0, -1.0)));
                Assert.That(swimmer.Pos.Z, Is.GreaterThan(-4.7 + rules.BodyRadius - 0.001), "never through the hull");
                Assert.That(swimmer.Pos.Y + rules.BodyHeight, Is.LessThanOrEqualTo(0.0001), "its head under the deck");
            }

            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            double sea = sim.Pose().WaterHeight(swimmer.Pos);
            Assert.That(swimmer.Pos.Y + rules.BodyHeight, Is.LessThan(sea), "the sea closed over its head");
        }

        /// <summary>
        /// The steamer level with the sea a metre over her main deck: her hold, its bilge and
        /// wings and her forepeak full; under the forecastle the air trapped in the space over
        /// the hold, its water 0.2 m over the hold's open top, its air 0.8 m of sea over the
        /// atmosphere's (SH29); her engine room flooding, its air free; seat 1 dry on the bridge.
        /// </summary>
        private static MatchSim BowUnder()
        {
            ShipLayout layout = TestData.Layout("steamer");
            MatchSim sim = Sims.Sim(2, null, layout);
            double[] full = { 1.0 };
            ShipPose pose = HeldPose.Flooded(
                layout,
                1.0,
                new Dictionary<string, double[]>
                {
                    { "hold", full },
                    { "hold_bilge", full },
                    { "hold_wing_p", full },
                    { "hold_wing_s", full },
                    { "forepeak", full },
                    { "hold_fwd_top", new[] { 0.2, 0.8 } },
                    { "engine_room", new[] { -1.0 } },
                });
            HeldPose.Hold(sim, pose);
            Sims.Place(sim, 1, new Vec3(-2.5, 4.7, 0.0));
            return sim;
        }

        /// <summary>Whether a player's head is in trapped air under a sim's pose.</summary>
        private static bool BreathesPocketAir(MatchSim sim, PlayerState player)
        {
            return sim.Pose().InPocket((player.Pos + (Vec3.Up * Rules().HeadHeight())).Held());
        }

        [Test]
        public void SwimmerSurfacesInAPocket()
        {
            // Deep in the flooded hold under the forecastle, it floats up through the hold's open
            // top into the pocket over it and rests at that water, not the sea's.
            BrawlRules rules = Rules();
            MatchSim sim = BowUnder();
            Sims.Swim(sim, 0, new Vec3(13.5, 0.0, 0.0));
            PlayerState swimmer = sim.State.Seats[0];
            Put(swimmer, -2.4);
            swimmer.Cold = 100.0;
            Sims.Step(sim, 3 * Ticks.Rate);
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(
                swimmer.Pos.Y, Is.EqualTo(0.2 - rules.SwimDepth).Within(0.0001), "afloat at the pocket's water");
            Assert.That(BreathesPocketAir(sim, swimmer), Is.True, "its head in the trapped air");
            Assert.That(swimmer.Pos.Y + rules.BodyHeight, Is.LessThan(1.8), "under the forecastle deck");
        }

        [Test]
        public void SwimmerWaitsInAPocketLongerThanTheColdMeter()
        {
            BrawlRules rules = Rules();
            MatchSim sim = BowUnder();
            Sims.Swim(sim, 0, new Vec3(13.5, 0.0, 0.0));
            PlayerState swimmer = sim.State.Seats[0];
            Sims.Step(sim, Ticks.FromSeconds(rules.ColdMeter + 1.0));
            Assert.That(swimmer.IsOut(), Is.False, "a full meter and more, still in");
            double lasts = rules.ColdMeter / rules.PocketColdRate;
            Assert.That(lasts, Is.GreaterThan(rules.ColdMeter + 1.0), "the meter lasts longer there");
            List<SimEvent> outs = new List<SimEvent>();
            int ticks = Ticks.FromSeconds(lasts);
            for (int tick = 0; tick < ticks; tick++)
            {
                outs.AddRange(Sims.Of(Sims.Step(sim), SimEvent.EventKind.SeatOut));
                if (swimmer.IsOut())
                {
                    break;
                }
            }

            Assert.That(swimmer.IsOut(), Is.True, "but the cold takes it in the end");
            Assert.That(swimmer.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            Assert.That(swimmer.OutTick, Is.EqualTo(Ticks.FromSeconds(lasts)).Within(1), "at the pocket rate");
        }

        [Test]
        public void PocketRateAppliesOnlyWithTheHeadInTrappedAir()
        {
            // Four swimmers, a second each: in the pocket, under the flooded hold's deck, in the
            // engine room's free air over its water, and in the open sea.
            BrawlRules rules = Rules();
            string[] places =
            {
                "in the pocket",
                "under the hold's deck",
                "in free air over the engine room's water",
                "in the open sea",
            };
            Vec3[] points =
            {
                new Vec3(13.5, 0.0, 0.0).Held(),
                new Vec3(7.0, -1.9, 0.0).Held(),
                new Vec3(-2.0, -2.0, 3.0).Held(),
                new Vec3(0.0, 0.0, 8.0).Held(),
            };
            for (int index = 0; index < places.Length; index++)
            {
                string place = places[index];
                MatchSim sim = BowUnder();
                Sims.Swim(sim, 0, points[index]);
                PlayerState swimmer = sim.State.Seats[0];

                // Under a full cell's deck its head is pressed against the deck, under water.
                Put(swimmer, SimMath.Min(swimmer.Pos.Y, points[index].Y));
                Sims.Step(sim, Ticks.Rate);
                double rate = place == "in the pocket" ? rules.PocketColdRate : 1.0;
                Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), place);
                Assert.That(BreathesPocketAir(sim, swimmer), Is.EqualTo(place == "in the pocket"), place);
                Assert.That(
                    rules.ColdMeter - swimmer.Cold, Is.EqualTo(rate).Within(0.0001), place + ": " + rate + " a second");
            }
        }

        [Test]
        public void SwimmerCrossesAFloodedDoorwayToTheNextPocket()
        {
            // The sea 2.4 m over her main deck: the deckhouse's rooms flooded over their door
            // lintels, 2.1 m up, each trapping the air between them and its ceiling. From the
            // hall's pocket a swimmer ducks under the saloon door's lintel and surfaces in the
            // saloon's.
            BrawlRules rules = Rules();
            ShipLayout layout = TestData.Layout("steamer");
            MatchSim sim = Sims.Sim(2, null, layout);
            Dictionary<string, double[]> rooms = new Dictionary<string, double[]>();
            foreach (string room in new[] { "deckhouse_hall", "saloon", "deckhouse_cabins" })
            {
                rooms[room] = new[] { 2.25, 0.15 };
            }

            HeldPose.Hold(sim, HeldPose.Flooded(layout, 2.4, rooms));
            Sims.Place(sim, 1, new Vec3(-2.5, 4.7, 0.0));
            Sims.Swim(sim, 0, new Vec3(-1.5, 0.0, 2.15));
            PlayerState swimmer = sim.State.Seats[0];
            swimmer.Cold = 100.0;

            // Under the ceiling, as it would float up to it.
            Put(swimmer, 0.5);
            Sims.Step(sim, Ticks.Rate);
            CellMap cells = sim.Pose().Cells!;
            ShipStructure structure = layout.Structure!;
            Assert.That(cells.CellAt(swimmer.Pos), Is.EqualTo(structure.CellNamed("deckhouse_hall")));
            Assert.That(BreathesPocketAir(sim, swimmer), Is.True, "in the hall's pocket");
            double lowest = swimmer.Pos.Y;
            InputFrame press = Sims.Frame(0, Vec2.Right);
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                Sims.Step(sim, press);
                lowest = SimMath.Min(lowest, swimmer.Pos.Y);
            }

            Sims.Step(sim, Ticks.Rate);
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(swimmer.Pos.X, Is.GreaterThan(rules.BodyRadius), "through the doorway");
            Assert.That(cells.CellAt(swimmer.Pos), Is.EqualTo(structure.CellNamed("saloon")), "in the saloon");
            Assert.That(lowest + rules.BodyHeight, Is.LessThanOrEqualTo(2.1), "ducked under the lintel");
            Assert.That(BreathesPocketAir(sim, swimmer), Is.True, "surfaced in the saloon's pocket");
        }

        [Test]
        public void SwimmerClimbsOntoADryFaceInAPocket()
        {
            // The deckhouse hall's air held as a pocket by the pose, its water half a metre deep,
            // and a bench in it 0.75 m up — test data: the steamer upright has no dry face in a
            // pocket, an upturned hull's old floors are its (SH32). A swimmer beside the bench
            // climbs onto it as onto a deck edge, stands dry there, and its meter refills.
            BrawlRules rules = Rules();
            ShipLayout layout = TestData.Layout("steamer");
            ShipPlatform bench = new ShipPlatform();
            bench.Name = "bench";
            bench.Area = new Rect2(-3.0, -3.0, 1.0, 1.0);
            bench.Height = 0.75;
            layout.Platforms.Add(bench);
            MatchSim sim = Sims.Sim(2, null, layout);
            HeldPose.Hold(
                sim,
                HeldPose.Flooded(
                    layout, 2.4, new Dictionary<string, double[]> { { "deckhouse_hall", new[] { 0.5, 1.9 } } }));
            Sims.Place(sim, 1, new Vec3(-2.5, 4.7, 0.0));
            Sims.Swim(sim, 0, new Vec3(-2.5, 0.0, -1.5));
            PlayerState swimmer = sim.State.Seats[0];
            swimmer.Cold = 2.0;

            // Its feet on the hall's floor, the water too shallow to float it.
            Put(swimmer, 0.0);
            Sims.Step(sim, Ticks.Rate / 2);
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(BreathesPocketAir(sim, swimmer), Is.True, "in the hall's pocket");
            List<SimEvent> climbed = Sims.Of(
                Sims.Step(sim, Sims.Frame(0, TowardPort), Ticks.Rate), SimEvent.EventKind.ClimbedOut);
            Assert.That(climbed.Count, Is.EqualTo(1), "climbed out");
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(TestData.NameOf(layout, swimmer.Surface), Is.EqualTo("bench"), "onto the bench");
            Assert.That(swimmer.Pos.Y, Is.EqualTo(0.75).Within(0.0001), "standing dry over the pocket's water");
            double cold = swimmer.Cold;
            Sims.Step(sim, Ticks.Rate);
            Assert.That(swimmer.Cold, Is.EqualTo(cold + rules.ColdRegen).Within(0.0001), "refilling as on any deck");
        }

        /// <summary>
        /// The ferry's crew quarters 0.4 m deep in their own water, the bilge under their floor
        /// and the wing tanks past their side walls dry, as her heel pools it there (seed 23, a
        /// minute in): a seat off its feet in it lies on the room's floor. Under that floor is
        /// another cell, and its water is not the swimmer's: read there, the room's floor was
        /// no bottom, the swimmer sank through it, and the deck's edge threw it out sideways,
        /// through the room's side wall into the wing tank.
        /// </summary>
        [Test]
        public void ASwimmerInAShallowFloodedRoomStaysOnItsFloor()
        {
            BrawlRules rules = Rules();
            ShipLayout ferry = TestData.Layout("ferry");
            ShipStructure structure = ferry.Structure!;
            int quarters = structure.CellNamed("crew_quarters");
            double floorHeight = structure.Cells[quarters].Low.Y;
            MatchSim sim = Sims.Sim(2, null, ferry);
            HeldPose.Hold(
                sim,
                HeldPose.Flooded(
                    ferry, -4.0, new Dictionary<string, double[]> { { "crew_quarters", new[] { floorHeight + 0.4 } } }));
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(-2.4, floorHeight, 3.0));
            PlayerState swimmer = sim.State.Seats[0];
            Put(swimmer, floorHeight);
            CellMap cells = sim.Pose().Cells!;
            Assert.That(cells.CellAt(swimmer.Pos), Is.EqualTo(quarters), "in the crew quarters");
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                Vec3 before = swimmer.Pos;
                Sims.Step(sim);
                double moved = new Vec2(swimmer.Pos.X - before.X, swimmer.Pos.Z - before.Z).Held().Length();
                Assert.That(moved, Is.LessThan(rules.BodyRadius), "tick " + tick + ": never thrown sideways");
                Assert.That(swimmer.Pos.Y, Is.EqualTo(floorHeight).Within(0.0001), "tick " + tick + ": on the floor");
                Assert.That(cells.CellAt(swimmer.Pos), Is.EqualTo(quarters), "tick " + tick + ": in the room");
            }

            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "too deep to stand in");
        }

        /// <summary>
        /// The trawler's working deck half a metre under — too deep to stand in, a seat once
        /// off its feet there swims — the wing under it dry (seed 10, 5:40, then a quarter of a
        /// metre under, when stand_depth was less): a seat off its feet in that water swims over
        /// the head of the companionway down to the side passage. There its feet are in the
        /// wing's cell, which holds no water: it is out of the water over the stair, stands on
        /// it and walks down it. Left a swimmer, it fell — nothing under a swimmer is its bottom
        /// but what its water covers — through the stair, the passage and every floor under
        /// them, out of her bottom into the sea under her keel.
        /// </summary>
        [Test]
        public void ASwimmerCarriedOverADryCompartmentLandsOnItsFloor()
        {
            BrawlRules rules = Rules();
            ShipLayout trawler = TestData.Layout("trawler");
            MatchSim sim = Sims.Sim(2, null, trawler);
            HeldPose.Hold(
                sim,
                HeldPose.Flooded(trawler, 0.5, new Dictionary<string, double[]> { { "working_deck", new[] { 0.5 } } }));
            Sims.Place(sim, 1, new Vec3(9.0, 2.3, 0.0));
            Sims.Swim(sim, 0, new Vec3(5.2, 0.0, -2.8));
            PlayerState swimmer = sim.State.Seats[0];
            Put(swimmer, 0.0);
            int stair = sim.Surfaces.RampSurface(13);
            int passage = TestData.PlatformNamed(trawler, "side passage");
            double passageHeight = trawler.Platforms[passage].Height;
            InputFrame aft = Sims.Frame(0, new Vec2(-1.0, 0.0));
            Sims.Step(sim, aft);
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "off its feet on the flooded deck");
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                double before = swimmer.Pos.Y;
                Sims.Step(sim, aft);
                Assert.That(swimmer.Pos.Y, Is.GreaterThan(before - rules.StepHeight), "tick " + tick + ": no drop");
                Assert.That(
                    swimmer.Pos.Y, Is.GreaterThan(passageHeight - 0.001), "tick " + tick + ": never under her floors");
            }

            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "on its feet, out of the water");
            int under = sim.Surfaces.Under(swimmer.Pos, rules.StepHeight);
            Assert.That(under == stair || under == passage, Is.True, "on the stair or the passage at its foot");
            int wing = trawler.Structure!.CellNamed("hold_wing_p");
            Assert.That(sim.Pose().CellAt(swimmer.Pos), Is.EqualTo(wing), "in the wing, which is dry");
        }

        /// <summary>
        /// The trawler's working deck 0.8 m under, the wing under it dry (seed 6, 3:00): a seat
        /// swimming on that deck goes down the companionway to the side passage. Its feet sink
        /// through the stairwell onto the head of the stair, a hair under the deck and in the
        /// wing's cell — and it is in the deck's water still, swimming, until it is a step under
        /// that deck. Stood up on the top tread, it was a step from water it swam in again: a
        /// crate on the stair and the stair's railing pushed it back up that step, and it was in
        /// the water and out of it four times a second, a climb out and a fall in each time
        /// (#777).
        /// </summary>
        [Test]
        public void ASwimmerGoingDownAStairUnderAFloodedDeckStandsAStepUnderIt()
        {
            BrawlRules rules = Rules();
            ShipLayout trawler = TestData.Layout("trawler");
            MatchSim sim = Sims.Sim(2, null, trawler);
            HeldPose.Hold(
                sim,
                HeldPose.Flooded(trawler, 0.8, new Dictionary<string, double[]> { { "working_deck", new[] { 0.8 } } }));
            Sims.Place(sim, 1, new Vec3(9.0, 2.3, 0.0));
            Sims.Swim(sim, 0, new Vec3(5.2, 0.0, -2.8));
            PlayerState swimmer = sim.State.Seats[0];
            Put(swimmer, 0.0);
            int stair = sim.Surfaces.RampSurface(13);
            InputFrame aft = Sims.Frame(0, new Vec2(-1.0, 0.0));
            int ticks = 0;
            while (swimmer.Body == PlayerState.PlayerBody.Swimming && ticks < 3 * Ticks.Rate)
            {
                Sims.Step(sim, aft);
                ticks += 1;
                Assert.That(swimmer.Pos.Y, Is.GreaterThan(-2.0 * rules.StepHeight), "tick " + ticks + ": on the stair");
            }

            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "on its feet, out of the water");
            Assert.That(sim.Surfaces.Under(swimmer.Pos, rules.StepHeight), Is.EqualTo(stair), "on the stair");
            Assert.That(swimmer.Pos.Y, Is.LessThan(-rules.StepHeight), "a step under the deck's water");

            // What the crate and the railing did to it each time: half a body's radius back up.
            swimmer.Pos = swimmer.Pos.WithX(swimmer.Pos.X + (0.5 * rules.BodyRadius)).Held();
            swimmer.Vel = Vec3.Zero;
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(
                swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "pushed back up a little, on its feet");
            Assert.That(
                Sims.Of(events, SimEvent.EventKind.EnteredWater).Count, Is.EqualTo(0), "and not in the water");
        }

        /// <summary>
        /// That swimmer on the head of the stair, less than a step under the flooded deck, turns
        /// back for the deck. The stair rises over its feet each tick before the water lifts
        /// them onto the tread, and under that tread it is in the deck's water still: it swims
        /// up the stair onto the deck. Read as out of the water there — the passage far under
        /// the stair for its floor — it was in the air under the tread, thrown a body's radius
        /// back down the stair and in the water again, every few ticks for as long as it pressed
        /// (#777).
        /// </summary>
        [Test]
        public void ASwimmerOnAStairUnderAFloodedDeckSwimsBackUpOntoIt()
        {
            BrawlRules rules = Rules();
            ShipLayout trawler = TestData.Layout("trawler");
            MatchSim sim = Sims.Sim(2, null, trawler);
            HeldPose.Hold(
                sim,
                HeldPose.Flooded(trawler, 0.8, new Dictionary<string, double[]> { { "working_deck", new[] { 0.8 } } }));
            Sims.Place(sim, 1, new Vec3(9.0, 2.3, 0.0));
            Sims.Swim(sim, 0, new Vec3(5.2, 0.0, -2.8));
            PlayerState swimmer = sim.State.Seats[0];
            Put(swimmer, 0.0);
            int stair = sim.Surfaces.RampSurface(13);
            double head = trawler.Ramps[13].Area.End.X;
            Sims.Step(sim, Sims.Frame(0, new Vec2(-1.0, 0.0)), Ticks.Rate / 3);
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "swimming down the stair");
            Assert.That(sim.Surfaces.Under(swimmer.Pos, rules.StepHeight), Is.EqualTo(stair), "on its head");
            Assert.That(swimmer.Pos.Y, Is.InRange(-rules.StepHeight, -0.01), "less than a step under the deck");
            InputFrame forward = Sims.Frame(0, new Vec2(1.0, 0.0));
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                double before = swimmer.Pos.X;
                List<SimEvent> events = Sims.Step(sim, forward);
                Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "tick " + tick + ": in the water");
                Assert.That(
                    Sims.Of(events, SimEvent.EventKind.EnteredWater).Count, Is.EqualTo(0), "tick " + tick + ": still");
                double moved = SimMath.Abs(swimmer.Pos.X - before);
                Assert.That(moved, Is.LessThan(0.5 * rules.BodyRadius), "tick " + tick + ": thrown nowhere");
            }

            Assert.That(swimmer.Pos.X, Is.GreaterThan(head + rules.BodyRadius), "past the head of the stair");
            Assert.That(swimmer.Pos.Y, Is.EqualTo(0.0).Within(0.0001), "on the deck");
        }

        /// <summary>
        /// The trawler dry, the sea a metre under her main deck, and a seat off its feet in the
        /// air over her working deck, the sky over it and nothing of hers about it, still on its
        /// way up, as one whose water has gone from under it: it falls where it is and lands on
        /// the deck under it, as any body in the air — neither on through that deck as a swimmer
        /// over no water, nor put down in one tick to where it would float in the water the deck
        /// has not got.
        /// </summary>
        [Test]
        public void ASwimmerWithNoWaterUnderItFallsToTheFloor()
        {
            BrawlRules rules = Rules();
            ShipLayout trawler = TestData.Layout("trawler");
            MatchSim sim = Sims.Sim(2, null, trawler);
            HeldPose.Hold(sim, HeldPose.Flooded(trawler, -1.0, new Dictionary<string, double[]>()));
            Sims.Place(sim, 1, new Vec3(9.0, 2.3, 0.0));
            Vec3 over = new Vec3(5.0, 0.6, 0.0).Held();
            Sims.Swim(sim, 0, over);
            PlayerState swimmer = sim.State.Seats[0];
            Put(swimmer, over.Y);
            Lift(swimmer, 2.0);
            int deck = TestData.PlatformNamed(trawler, "working deck");
            double deckHeight = trawler.Platforms[deck].Height;
            int workingDeck = trawler.Structure!.CellNamed("working_deck");
            Assert.That(sim.Pose().CellAt(swimmer.Pos), Is.EqualTo(workingDeck), "in a cell of hers, which is dry");
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                double before = swimmer.Pos.Y;
                Sims.Step(sim);
                Assert.That(
                    swimmer.Pos.Y, Is.GreaterThan(before - rules.StepHeight), "tick " + tick + ": falls, is not put");
                Assert.That(swimmer.Pos.Y, Is.GreaterThan(deckHeight - 0.001), "tick " + tick + ": never under the deck");
                Assert.That(
                    swimmer.Body, Is.Not.EqualTo(PlayerState.PlayerBody.Swimming), "tick " + tick + ": not in the sea");
                double aside = new Vec2(swimmer.Pos.X - over.X, swimmer.Pos.Z - over.Z).Held().Length();
                Assert.That(aside, Is.EqualTo(0.0).Within(0.001), "tick " + tick + ": thrown nowhere");
            }

            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "landed");
            Assert.That(swimmer.Surface, Is.EqualTo(deck), "on the deck under it");
            Assert.That(swimmer.Pos.Y, Is.EqualTo(deckHeight).Within(0.0001), "at its height");
        }

        /// <summary>
        /// The trawler dry, and a seat off its feet lying on the lower deck of her fish hold, as
        /// one whose water has run out from under it — the sea over that deck outside her, or
        /// under it. That deck is 2.2 m down, a height a body's feet keep a hair under (a
        /// Vector3 rounds it down): the deck they lie on is still the floor under them. It
        /// stands where it lies, over her double bottom as beside it — not sunk through the deck
        /// onto the crawl space's floor.
        /// </summary>
        [Test]
        public void ASwimmerLyingOnADryFloorStandsOnIt()
        {
            ShipLayout trawler = TestData.Layout("trawler");
            int deck = TestData.PlatformNamed(trawler, "lower deck");
            double lowerDeck = trawler.Platforms[deck].Height;
            Assert.That(
                new Vec3(0.0, lowerDeck, 0.0).Held().Y, Is.LessThan(lowerDeck), "feet on it are a hair under");
            foreach (double z in new[] { -1.8, -0.8 })
            {
                foreach (double sea in new[] { -0.5, -3.0 })
                {
                    trawler = TestData.Layout("trawler");
                    MatchSim sim = Sims.Sim(2, null, trawler);
                    HeldPose.Hold(sim, HeldPose.Flooded(trawler, sea, new Dictionary<string, double[]>()));
                    Sims.Place(sim, 1, new Vec3(9.0, 2.3, 0.0));
                    Sims.Swim(sim, 0, new Vec3(2.0, lowerDeck, z));
                    PlayerState swimmer = sim.State.Seats[0];
                    Put(swimmer, lowerDeck);
                    string where = "z " + SimText.Fixed(z, 1) + ", the sea at " + SimText.Fixed(sea, 1);
                    Assert.That(
                        BodyWater.Outside(sim.Surfaces, sim.Pose(), swimmer.Pos), Is.False, where + ": inside her");
                    for (int tick = 0; tick < Ticks.Rate / 2; tick++)
                    {
                        Sims.Step(sim);
                        Assert.That(
                            swimmer.Pos.Y,
                            Is.EqualTo(lowerDeck).Within(0.0001),
                            where + ", tick " + tick + ": on the deck");
                    }

                    Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), where + ": on its feet");
                    Assert.That(
                        TestData.NameOf(trawler, swimmer.Surface), Is.EqualTo("lower deck"), where + ": on the deck");
                }
            }
        }

        /// <summary>
        /// The tug level with the sea at her main deck, dry inside (seed 3, 1:04): a seat in the
        /// sea alongside her engine room, past the wall of it and inside her shell's line, has
        /// its feet in that cell's box. The cell's want of water is not the swimmer's: it floats
        /// at the sea's level. Read as in the dry cell, its water stood at the cell's floor: it
        /// dropped until its feet left the box, floated back up into it, and was put down again,
        /// over and over.
        /// </summary>
        [Test]
        public void ASwimmerAlongsideHerKeepsTheSeasLevel()
        {
            BrawlRules rules = Rules();
            ShipLayout tug = TestData.Layout("tug");
            MatchSim sim = Sims.Sim(2, null, tug);
            HeldPose.Hold(sim, HeldPose.Flooded(tug, 0.0, new Dictionary<string, double[]>()));
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(-2.4, -8.0, 4.0));
            PlayerState swimmer = sim.State.Seats[0];
            double afloat = -rules.SwimDepth;
            Assert.That(swimmer.Pos.Y, Is.EqualTo(afloat).Within(0.0001), "afloat in the sea");
            int engineRoom = tug.Structure!.CellNamed("engine_room");
            Assert.That(sim.Pose().CellAt(swimmer.Pos), Is.EqualTo(engineRoom), "its feet in the cell's box");
            Assert.That(sim.Surfaces.Landing(swimmer.Pos), Is.EqualTo(Surfaces.None), "and outside its walls");
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                Sims.Step(sim);
                Assert.That(swimmer.Pos.Y, Is.EqualTo(afloat).Within(0.0001), "tick " + tick + ": at the sea's level");
                Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "tick " + tick + ": in the sea");
            }
        }

        /// <summary>
        /// The flat deck a depth under the sea, a swimmer afloat over it — and, where roof is
        /// not infinite, a deck that high over it, wide of it on every side.
        /// </summary>
        private static MatchSim OverASunkDeck(double depth, double roof)
        {
            ShipLayout layout = TestData.Crated(new List<ShipProp>());
            if (!double.IsPositiveInfinity(roof))
            {
                ShipPlatform over = new ShipPlatform();
                over.Name = "roof";
                over.Area = new Rect2(-2.0, -4.0, 4.0, 8.0);
                over.Height = roof;
                layout.Platforms.Add(over);
            }

            double sea = TestData.Layout("flat_deck").Freeboard + depth;
            SinkScenario sinking = TestData.ScenarioOf(
                new[] { new[] { 0.0, sea, 0.0, 0.0 }, new[] { 60.0, sea, 0.0, 0.0 } });
            MatchSim sim = Sims.Sim(1, sinking, layout);
            Sims.Swim(sim, 0, new Vec3(0.3, 0.0, 0.2));
            Sims.Step(sim, 5);
            return sim;
        }

        /// <summary>
        /// Air going free under a swimmer lifts it at up to blast_speed a pocket, faster than
        /// the water floats it (Falls.BlastOn): for as long as it blows the swimmer rises, and a
        /// deck over it stops its head as it stops a body's in the air. Nothing else held it
        /// there: put on its rest only within a tick's rise of where it floats (#791), it rose
        /// on through the deck — a slab holds a body under it only at its edges (#792) — and
        /// stood on it.
        /// </summary>
        [Test]
        public void ASwimmerLiftedUnderADeckIsStoppedByIt()
        {
            BrawlRules rules = Rules();
            double roof = 2.6;
            int blown = Ticks.FromSeconds(0.6);
            foreach (double lift in new[] { rules.FloatSpeed, rules.BlastSpeed, 2.0 * rules.BlastSpeed, 30.0 })
            {
                foreach (double depth in new[] { 1.9, 2.0, 2.2 })
                {
                    MatchSim sim = OverASunkDeck(depth, roof);
                    PlayerState swimmer = sim.State.Seats[0];
                    Vec3 from = swimmer.Pos;
                    string where = "lifted at " + SimText.Fixed(lift, 0) + " m/s in " + SimText.Fixed(depth, 1)
                        + " m of water";
                    double highest = double.NegativeInfinity;
                    bool swam = true;
                    for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
                    {
                        if (tick < blown)
                        {
                            Lift(swimmer, lift);
                        }

                        Sims.Step(sim);
                        highest = SimMath.Max(highest, swimmer.Pos.Y);
                        swam = swam && swimmer.Body == PlayerState.PlayerBody.Swimming;
                    }

                    Assert.That(swam, Is.True, where + ": in the water throughout");
                    Assert.That(
                        highest + rules.BodyHeight, Is.LessThanOrEqualTo(roof), where + ": its head under the deck");
                    Assert.That(
                        new Vec2(swimmer.Pos.X, swimmer.Pos.Z).Held(), Is.EqualTo(new Vec2(from.X, from.Z).Held()), where);
                    Assert.That(swimmer.Pos.Y, Is.EqualTo(from.Y).Within(0.0001), where + ": back at rest");
                }
            }
        }

        /// <summary>Under the open sky the same lift carries it up out of the water, to fall back in.</summary>
        [Test]
        public void ASwimmerLiftedUnderTheSkyRisesOutOfTheWater()
        {
            BrawlRules rules = Rules();
            MatchSim sim = OverASunkDeck(2.0, double.PositiveInfinity);
            PlayerState swimmer = sim.State.Seats[0];
            Vec3 from = swimmer.Pos;
            double highest = double.NegativeInfinity;
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                if (tick < Ticks.FromSeconds(0.6))
                {
                    Lift(swimmer, 2.0 * rules.BlastSpeed);
                }

                Sims.Step(sim);
                highest = SimMath.Max(highest, swimmer.Pos.Y);
            }

            Assert.That(highest, Is.GreaterThan(from.Y + 2.6), "it rose past where a deck would have stood");
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(swimmer.Pos.Y, Is.EqualTo(from.Y).Within(0.0001), "and came back to rest");
        }
    }
}
