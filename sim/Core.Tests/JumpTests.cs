using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_jump.gd, test for test. The jump (SH4b, D8):
    /// a press from the ground lifts the feet jump_height and gravity brings them down;
    /// railings still hold a jumper, a deck overhead stops one, and a shove still reaches one
    /// level enough to touch.
    /// </summary>
    public class JumpTests
    {
        [Test]
        public void TheRulesRefuseAJumpOverARailing()
        {
            Assert.That(TestData.Rules().Problems(), Is.Empty, "the shipped numbers hold");
            BrawlRules high = TestData.Rules();
            high.JumpHeight = high.RailingHeight;
            Assert.That(high.Problems(), Is.EqualTo(new List<string> { "brawl rules: jump_height must be below railing_height" }));
            BrawlRules floaty = TestData.Rules();
            floaty.AirControl = 1.5;
            Assert.That(floaty.Problems(), Is.EqualTo(new List<string> { "brawl rules: air_control must be within 0…1" }));
            BrawlRules dear = TestData.Rules();
            dear.JumpCost = dear.StaminaMax + 1.0;
            Assert.That(dear.Problems(), Is.EqualTo(new List<string> { "brawl rules: jump_cost must not exceed stamina_max" }));
        }

        private const int Jump = InputFrame.Jump;
        private const int Shove = InputFrame.Shove;
        private const int Brace = InputFrame.Brace;
        private const PlayerState.PlayerBody Grounded = PlayerState.PlayerBody.Grounded;
        private const PlayerState.PlayerBody Airborne = PlayerState.PlayerBody.Airborne;

        /// <summary>Longer than any jump is in the air.</summary>
        private const int FlightLimit = 2 * Ticks.Rate;

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        private static Vec2 Planar(Vec3 vector)
        {
            return new Vec2(vector.X, vector.Z).Held();
        }

        /// <summary>A steamer that never moves, its lower deck dry.</summary>
        private static MatchSim SteamerSim(int seats)
        {
            return Sims.Sim(seats, TestData.Calm(), TestData.Layout("steamer"));
        }

        /// <summary>The flat deck with one box blocker on it, from the deck up to a top.</summary>
        private static ShipLayout Boxed(Rect2 area, double top, double bottom = 0.0)
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            ShipBlocker box = new ShipBlocker();
            box.Area = area;
            box.Bottom = bottom;
            box.Top = top;
            layout.Blockers = new List<ShipBlocker> { box };
            return layout;
        }

        /// <summary>
        /// The flat deck with a crate 1.2 m high on it, a perch a body on the deck can still
        /// shove someone standing on: x 1…3, z −1…1.
        /// </summary>
        private static MatchSim CrateSim(int seats)
        {
            return Sims.Sim(seats, null, Boxed(new Rect2(1.0, -1.0, 2.0, 2.0), 1.2));
        }

        /// <summary>
        /// Steps a sim, a seat sending a frame every tick and the others repeating theirs,
        /// until that seat is back on the ground; returns the highest its feet went and the
        /// ticks it was up, counting the press.
        /// </summary>
        private static (double Apex, int Ticks) Fly(MatchSim sim, int seat, InputFrame frame)
        {
            PlayerState player = sim.State.Seats[seat];
            double apex = player.Pos.Y;
            int ticks = 0;
            InputFrame press = new InputFrame(seat, 0, frame.Move, frame.Buttons | Jump, frame.LookYaw);
            Sims.Step(sim, press);
            while (player.Body == Airborne && ticks < FlightLimit)
            {
                ticks += 1;
                apex = SimMath.Max(apex, player.Pos.Y);
                Sims.Step(sim, frame);
            }

            return (apex, ticks);
        }

        /// <summary>Steps a seat, already in the air, with an empty frame until it lands.</summary>
        private static (double Apex, int Ticks) FlyOn(MatchSim sim, int seat)
        {
            PlayerState player = sim.State.Seats[seat];
            double apex = player.Pos.Y;
            int ticks = 1;
            while (player.Body == Airborne && ticks < FlightLimit)
            {
                Sims.Step(sim, Sims.Frame(seat));
                apex = SimMath.Max(apex, player.Pos.Y);
                ticks += 1;
            }

            return (apex, ticks);
        }

        [Test]
        public void AJumpRisesToItsHeightAndLands()
        {
            BrawlRules rules = Rules();

            // Level, and tilted past the grip angle: the apex is jump_height in ship space
            // either way, measured from the deck the feet left.
            foreach (Vec2 lean in new[] { Vec2.Zero, new Vec2(12.0, 8.0) })
            {
                MatchSim sim = Sims.Sim(1, Sims.Tilted(lean.X, lean.Y));
                Sims.Place(sim, 0, Vec3.Zero);
                PlayerState player = sim.State.Seats[0];
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Jump));
                Assert.That(player.Body, Is.EqualTo(Airborne), "lean " + lean + ": off the ground on the press");
                Assert.That(player.Vel.Y, Is.GreaterThan(0.0), "lean " + lean + ": rising");
                (double apex, int ticks) = FlyOn(sim, 0);
                Assert.That(apex, Is.EqualTo(rules.JumpHeight).Within(0.02), "lean " + lean + ": its height");
                Assert.That(player.Body, Is.EqualTo(Grounded), "lean " + lean + ": down again");
                Assert.That(player.Surface, Is.EqualTo(0));
                Assert.That(player.Pos.Y, Is.EqualTo(0.0));
                Assert.That(player.Vel.Y, Is.EqualTo(0.0));
                Assert.That(ticks, Is.InRange(15, 21), "lean " + lean + ": about 0.6 s in the air");
            }
        }

        [Test]
        public void HoldingJumpDoesNotHopAgain()
        {
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            PlayerState player = sim.State.Seats[0];
            int takeOffs = 0;
            InputFrame held = Sims.Frame(0, Vec2.Zero, Jump);
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                PlayerState.PlayerBody before = player.Body;
                Sims.Step(sim, held);
                if (before == Grounded && player.Body == Airborne)
                {
                    takeOffs += 1;
                }
            }

            Assert.That(takeOffs, Is.EqualTo(1), "held for three seconds: one jump");
            Assert.That(player.Body, Is.EqualTo(Grounded));
            Sims.Step(sim, Sims.Frame(0));
            Sims.Step(sim, held);
            Assert.That(player.Body, Is.EqualTo(Airborne), "let go and pressed again: another");
        }

        [Test]
        public void AJumpDoesNotClearARailing()
        {
            BrawlRules rules = Rules();

            // Running at the starboard rail, clear of its gap, and jumping at every distance
            // from it a run-up can: the feet never top the rail, so it holds every one.
            double edge = TestData.Layout("flat_deck").Platforms[0].Area.End.Y;
            for (int ticksBefore = 0; ticksBefore < 12; ticksBefore++)
            {
                MatchSim sim = Sims.Sim(1);
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, edge - 2.5), 90.0);
                InputFrame run = Sims.Frame(0, Vec2.Down);
                Sims.Step(sim, run, ticksBefore);
                (double apex, int _) = Fly(sim, 0, run);
                PlayerState player = sim.State.Seats[0];
                Assert.That(apex, Is.LessThan(rules.RailingHeight), "below the rail's top");
                Assert.That(player.IsOut(), Is.False, "jumping " + ticksBefore + " ticks in: still aboard");
                Assert.That(player.Body, Is.EqualTo(Grounded), "jumping " + ticksBefore + " ticks in: back on deck");
                Assert.That(player.Pos.Z, Is.LessThan(edge), "jumping " + ticksBefore + " ticks in: inside the rail");
            }
        }

        [Test]
        public void AJumpReachesTheHatchTop()
        {
            BrawlRules rules = Rules();

            // The steamer's hatch is 0.8 m high, x 4…8 on the main deck: a walk is stopped at
            // its side, and so is a jump taken a stride short of it — in the air a body steps
            // onto nothing, so the side holds it off until its feet clear it (#472) — but one
            // taken from further back clears the side and lands on top — a hatch as high on
            // the flat deck, as a run-up aft of the steamer's passes under her boat deck.
            MatchSim walked = SteamerSim(1);
            Sims.Place(walked, 0, new Vec3(2.0, 0.0, 0.0), 0.0);
            Sims.Step(walked, Sims.Frame(0, Vec2.Right), Ticks.Rate);
            Assert.That(walked.State.Seats[0].Pos.X, Is.EqualTo(4.0 - rules.BodyRadius).Within(0.001), "held");
            Assert.That(walked.State.Seats[0].Pos.Y, Is.EqualTo(0.0));

            InputFrame run = Sims.Frame(0, Vec2.Right);
            MatchSim shortOf = SteamerSim(1);
            Sims.Place(shortOf, 0, new Vec3(2.0, 0.0, 0.0), 0.0);
            while (shortOf.State.Seats[0].Pos.X < 3.0)
            {
                Sims.Step(shortOf, run);
            }

            Fly(shortOf, 0, run);
            Assert.That(shortOf.State.Seats[0].Pos.Y, Is.EqualTo(0.0), "a stride short: held off, back on the deck");

            MatchSim sim = Sims.Sim(1, null, Boxed(new Rect2(4.0, -1.0, 4.0, 2.0), 0.8));
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, 0.0), 0.0);
            PlayerState player = sim.State.Seats[0];
            while (player.Pos.X < 2.0)
            {
                Sims.Step(sim, run);
            }

            Fly(sim, 0, run);
            Assert.That(player.Body, Is.EqualTo(Grounded));
            Assert.That(player.Pos.Y, Is.EqualTo(0.8).Within(0.0001), "on the hatch top");
            Assert.That(player.Pos.X, Is.InRange(4.0, 8.0));
            Assert.That(player.StaggerTicks, Is.EqualTo(0), "a jump up costs nothing on landing");
        }

        [Test]
        public void AJumpUnderALowDeckStopsAtTheCeiling()
        {
            BrawlRules rules = Rules();

            // The wheelhouse: the boat deck at 2.5 m under the bridge at 4.7 m, 2.2 m of
            // headroom; a full jump would put the head 0.4 m into the bridge.
            MatchSim sim = SteamerSim(1);
            Sims.Place(sim, 0, new Vec3(-2.5, 2.5, 0.0));
            PlayerState player = sim.State.Seats[0];
            (double apex, int _) = Fly(sim, 0, Sims.Frame(0));
            double ceiling = 4.7 - rules.BodyHeight;
            Assert.That(apex, Is.EqualTo(ceiling).Within(0.0001), "the head stops at the bridge");
            Assert.That(apex - 2.5, Is.LessThan(rules.JumpHeight), "short of a full jump");
            Assert.That(player.Body, Is.EqualTo(Grounded));
            Assert.That(player.Pos.Y, Is.EqualTo(2.5), "back on the wheelhouse floor");
            Assert.That(player.StaggerTicks, Is.EqualTo(0));

            // Under the main deck, the lower deck's 2.6 m leaves a full jump its room.
            MatchSim below = SteamerSim(1);
            Sims.Place(below, 0, new Vec3(-9.0, -2.6, 0.0));
            (double low, int _) = Fly(below, 0, Sims.Frame(0));
            Assert.That(low, Is.LessThanOrEqualTo(-rules.BodyHeight), "the head never through the main deck");
            Assert.That(below.State.Seats[0].Pos.Y, Is.EqualTo(-2.6).Within(0.0001));

            // In a doorway the lintel, 2.1 m up, is the ceiling.
            MatchSim doorway = SteamerSim(1);
            Sims.Place(doorway, 0, new Vec3(-2.5, 2.5, 1.4));
            (double door, int _) = Fly(doorway, 0, Sims.Frame(0));
            Assert.That(door, Is.EqualTo(2.5 + 2.1 - rules.BodyHeight).Within(0.0001), "under the lintel");
        }

        /// <summary>
        /// A head stopped at a slab's underside stays out of it: its feet are a float32, and
        /// one that rounded up left the head a hair inside, so the next tick held the body as
        /// standing in the slab and threw it out past the slab's nearest edge, metres off,
        /// through every wall between (the Titanic's deckhouses, under a 10.8 m slab).
        /// </summary>
        [Test]
        public void AJumpUnderASlabLandsWhereItRose()
        {
            BrawlRules rules = Rules();
            for (int step = 0; step < 11; step++)
            {
                double underside = rules.BodyHeight + 0.3 + (step * 0.05);
                MatchSim sim = Sims.Sim(
                    1, null, Boxed(new Rect2(-6.0, -6.0, 12.0, 12.0), underside + 0.2, underside));
                Sims.Place(sim, 0, Vec3.Zero);
                PlayerState player = sim.State.Seats[0];
                Fly(sim, 0, Sims.Frame(0));
                string slab = "slab at " + SimText.Fixed(underside, 2) + " m";
                Assert.That(Planar(player.Pos), Is.EqualTo(Vec2.Zero), slab + ": still under it");
                Assert.That(player.Body, Is.EqualTo(Grounded), slab + ": landed");
            }
        }

        [Test]
        public void AnExhaustedSeatCannotJump()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            PlayerState player = sim.State.Seats[0];
            player.Stamina = rules.StaminaMax * 0.5;
            player.Exhausted = true;
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Jump));
            Assert.That(player.Body, Is.EqualTo(Grounded), "exhausted: no jump");

            MatchSim shortOf = Sims.Sim(1);
            Sims.Place(shortOf, 0, Vec3.Zero);
            shortOf.State.Seats[0].Stamina = rules.JumpCost * 0.5;
            Sims.Step(shortOf, Sims.Frame(0, Vec2.Zero, Jump));
            Assert.That(shortOf.State.Seats[0].Body, Is.EqualTo(Grounded), "short of jump_cost: no jump");
        }

        [Test]
        public void AJumpCostsStamina()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            PlayerState player = sim.State.Seats[0];
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Jump));
            Assert.That(player.Stamina, Is.EqualTo(rules.StaminaMax - rules.JumpCost).Within(0.0001));
            Assert.That(player.StaminaWait, Is.GreaterThan(0), "spending restarts the wait");
            Assert.That(player.Exhausted, Is.False);

            // Jump after jump, each pressed as the last lands, until one is refused: about
            // stamina_max / jump_cost of them, and a few more the regen buys back.
            int jumps = 1;
            while (player.Body == Airborne && jumps < 30)
            {
                FlyOn(sim, 0);
                Sims.Step(sim, Sims.Frame(0));
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Jump));
                if (player.Body == Airborne)
                {
                    jumps += 1;
                }
            }

            int fromFull = (int)(rules.StaminaMax / rules.JumpCost);
            Assert.That(jumps, Is.InRange(fromFull, fromFull + 3), "hop after hop runs out");
            Assert.That(player.Body, Is.EqualTo(Grounded), "the last press is refused");
            Assert.That(player.Stamina, Is.LessThan(rules.JumpCost));
        }

        [Test]
        public void NoJumpWhileBracingChargingOrStaggered()
        {
            BrawlRules rules = Rules();
            InputFrame press = Sims.Frame(0, Vec2.Zero, Jump);

            // Bracing: rooted until the brace is let go.
            MatchSim braced = Sims.Sim(1);
            Sims.Place(braced, 0, Vec3.Zero);
            Sims.Step(braced, Sims.Frame(0, Vec2.Zero, Brace), 3);
            Assert.That(braced.State.Seats[0].Bracing, Is.True);
            Sims.Step(braced, Sims.Frame(0, Vec2.Zero, Brace | Jump));
            Assert.That(braced.State.Seats[0].Body, Is.EqualTo(Grounded), "bracing: no jump");
            Sims.Step(braced, Sims.Frame(0));
            Sims.Step(braced, press);
            Assert.That(braced.State.Seats[0].Body, Is.EqualTo(Airborne), "the brace let go: a jump");

            // Charging, winding up, or in the shove's recovery.
            MatchSim charging = Sims.Sim(1);
            Sims.Place(charging, 0, Vec3.Zero);
            InputFrame charge = Sims.Frame(0, Vec2.Zero, Shove);
            Sims.Step(charging, charge, Ticks.FromSeconds(rules.ChargeThreshold) + 1);
            Assert.That(charging.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Charge));
            Sims.Step(charging, Sims.Frame(0, Vec2.Zero, Shove | Jump));
            Assert.That(charging.State.Seats[0].Body, Is.EqualTo(Grounded), "charging: no jump");

            MatchSim together = Sims.Sim(1);
            Sims.Place(together, 0, Vec3.Zero);
            Sims.Step(together, Sims.Frame(0, Vec2.Zero, Shove | Jump));
            Assert.That(
                together.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Windup), "the shove wins");
            Assert.That(together.State.Seats[0].Body, Is.EqualTo(Grounded), "winding up: no jump");

            MatchSim whiffed = Sims.Sim(1);
            Sims.Place(whiffed, 0, Vec3.Zero);
            Sims.Step(whiffed, Sims.Frame(0, Vec2.Zero, Shove));
            while (whiffed.State.Seats[0].Action != PlayerState.PlayerAction.Recovery)
            {
                Sims.Step(whiffed, Sims.Frame(0));
            }

            Sims.Step(whiffed, press);
            Assert.That(whiffed.State.Seats[0].Body, Is.EqualTo(Grounded), "a whiff's recovery: no jump");

            // Staggered: the press is not read at all.
            MatchSim staggered = Sims.Sim(1);
            Sims.Place(staggered, 0, Vec3.Zero);
            staggered.State.Seats[0].StaggerTicks = 5;
            Sims.Step(staggered, press, 4);
            Assert.That(staggered.State.Seats[0].Body, Is.EqualTo(Grounded), "staggered: no jump");

            // Frozen in a hit-stop: a press held through it counts as it ends.
            MatchSim frozen = Sims.Sim(1);
            Sims.Place(frozen, 0, Vec3.Zero);
            frozen.State.Seats[0].Hitstop = 3;
            Sims.Step(frozen, press, 3);
            Assert.That(frozen.State.Seats[0].Body, Is.EqualTo(Grounded), "frozen: no jump");
            Sims.Step(frozen, press);
            Assert.That(
                frozen.State.Seats[0].Body, Is.EqualTo(Airborne), "pressed in the stop, held after: a jump");

            // In the air: a press does nothing, and is not saved for the landing.
            MatchSim falling = Sims.Sim(1);
            Sims.Place(falling, 0, Vec3.Zero);
            Sims.Step(falling, press);
            Sims.Step(falling, Sims.Frame(0));
            double velY = falling.State.Seats[0].Vel.Y;
            Sims.Step(falling, press);
            Assert.That(falling.State.Seats[0].Vel.Y, Is.LessThan(velY), "no second jump in the air");
            FlyOn(falling, 0);
            Assert.That(falling.State.Seats[0].Body, Is.EqualTo(Grounded), "and lands, held or not");
        }

        [Test]
        public void AShoveMissesFeetAboveItsReachAndHitsALowJumper()
        {
            BrawlRules rules = Rules();

            // A shove reaches a body whose feet are within body_height of its shover's, up or
            // down (ShoveResolver.lands). From the deck a jump never leaves that: the jumper
            // is hit. From a 1.2 m crate it does: the jumper rises out of reach.
            foreach (double perch in new[] { 0.0, 1.2 })
            {
                MatchSim sim = perch > 0.0 ? CrateSim(2) : Sims.Sim(2);
                Sims.Place(sim, 0, new Vec3(0.3, 0.0, 0.0), 0.0);
                Sims.Place(sim, 1, new Vec3(1.5, perch, 0.0), 180.0);
                PlayerState shover = sim.State.Seats[0];
                PlayerState jumper = sim.State.Seats[1];
                Sims.Step(sim, Sims.Frame(1, Vec2.Zero, Jump));
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, Shove), Sims.Frame(1)));
                List<SimEvent> hits = new List<SimEvent>();
                List<double> reached = new List<double>();
                for (int tick = 0; tick < 10; tick++)
                {
                    List<SimEvent> events = Sims.Step(sim, Sims.Frame(0));
                    hits.AddRange(Sims.Of(events, SimEvent.EventKind.ShoveLanded));
                    if (shover.Action == PlayerState.PlayerAction.Active)
                    {
                        reached.Add(jumper.Pos.Y - shover.Pos.Y);
                    }
                }

                Assert.That(reached, Is.Not.Empty, "perch " + perch + ": the shove was thrown");
                reached.Sort();
                if (perch > 0.0)
                {
                    Assert.That(hits, Is.Empty, "jumping off the crate: out of reach");
                    Assert.That(
                        reached[0], Is.GreaterThanOrEqualTo(rules.BodyHeight), "the feet were above it all window");
                }
                else
                {
                    Assert.That(hits.Count, Is.EqualTo(1), "jumping off the deck: hit in the air");
                    Assert.That(reached[reached.Count - 1], Is.LessThan(rules.BodyHeight));
                }
            }

            // Standing on the crate, not jumping, the same shove lands.
            MatchSim standing = CrateSim(2);
            Sims.Place(standing, 0, new Vec3(0.3, 0.0, 0.0), 0.0);
            Sims.Place(standing, 1, new Vec3(1.5, 1.2, 0.0), 180.0);
            Sims.Step(standing, Sims.Frame(0, Vec2.Zero, Shove));
            List<SimEvent> landed = Sims.Of(Sims.Step(standing, Sims.Frame(0), 6), SimEvent.EventKind.ShoveLanded);
            Assert.That(landed.Count, Is.EqualTo(1), "a body on the crate is in reach");
        }

        [Test]
        public void AJumperShovedInTheAirFliesWithFullKnockback()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, new Vec3(-0.6, 0.0, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(0.6, 0.0, 0.0), 180.0);
            PlayerState jumper = sim.State.Seats[1];

            // The jumper steers back toward the shover all the while: a staggered body has no
            // say in the air.
            InputFrame back = Sims.Frame(1, Vec2.Left);
            Sims.Step(sim, Sims.Frame(1, Vec2.Left, Jump));
            Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, Shove), back));
            bool hit = false;
            while (!hit)
            {
                List<SimEvent> events = Sims.Step(sim, Sims.Frames(Sims.Frame(0), back));
                hit = Sims.Of(events, SimEvent.EventKind.ShoveLanded).Count != 0;
            }

            Assert.That(jumper.Body, Is.EqualTo(Airborne), "hit in the air");
            Assert.That(Sims.Sent(jumper).X, Is.EqualTo(rules.Knockback).Within(0.0001), "the full knockback");
            while (jumper.IsFrozen())
            {
                Sims.Step(sim, Sims.Frames(Sims.Frame(0), back));
            }

            int flown = 0;
            while (jumper.Body == Airborne)
            {
                Assert.That(
                    Planar(jumper.Vel).X, Is.EqualTo(rules.Knockback).Within(0.0001), "no friction in the air");
                Sims.Step(sim, Sims.Frames(Sims.Frame(0), back));
                flown += 1;
            }

            Assert.That(flown, Is.GreaterThan(3), "it flew a while");
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), back));
            Assert.That(
                SimMath.RoundToSingle(Planar(jumper.Vel).Length()),
                Is.LessThan(rules.Knockback),
                "the deck's friction takes over");
        }

        [Test]
        public void AJumpGoesUpTheWorldsUp()
        {
            BrawlRules rules = Rules();

            // A jump rises along the world's up, not the deck's (D8, SH32): from rest on a deck
            // past the grip angle it comes down where it left — the deck's pull across it in
            // the air undoes the lean of its take-off — while the body beside it that stayed
            // slid on downhill; a jump never carries a body uphill.
            MatchSim sim = Sims.Sim(2, Sims.Tilted(rules.GripAngleDeg + 8.0, 0.0));
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, -2.0));
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 2.0));
            Vec2 downhill = Planar(sim.Pose().ShipGravity(rules.Gravity)).Normalized().Held();
            PlayerState jumper = sim.State.Seats[1];
            PlayerState slider = sim.State.Seats[0];
            Sims.Step(sim, Sims.Frame(1, Vec2.Zero, Jump));
            Assert.That(Planar(jumper.Vel).Dot(downhill), Is.LessThan(0.0), "it leaves leaning up the deck");
            int flown = 1;
            while (jumper.Body == Airborne)
            {
                Sims.Step(sim, Sims.Frames(Sims.Frame(0), Sims.Frame(1)));
                flown += 1;
            }

            double slid = Planar((slider.Pos - new Vec3(0.0, 0.0, -2.0)).Held()).Dot(downhill);
            double flew = Planar((jumper.Pos - new Vec3(0.0, 0.0, 2.0)).Held()).Dot(downhill);
            Assert.That(flown, Is.GreaterThan(3), "it flew a while");
            Assert.That(slid, Is.GreaterThan(0.1), "the idle body slid");
            Assert.That(flew, Is.EqualTo(0.0).Within(0.15), "the jumper came down where it left, to a tick");
        }

        [Test]
        public void AJumpLandingDoesNotStagger()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            List<SimEvent> events = new List<SimEvent>();
            events.AddRange(Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Jump)));
            while (sim.State.Seats[0].Body == Airborne)
            {
                events.AddRange(Sims.Step(sim, Sims.Frame(0)));
            }

            List<SimEvent> landed = Sims.Of(events, SimEvent.EventKind.Landed);
            Assert.That(landed.Count, Is.EqualTo(1));
            Assert.That(landed[0].StaggerTicks, Is.EqualTo(0), "a jump in place lands clean");
            Assert.That(sim.State.Seats[0].StaggerTicks, Is.EqualTo(0));

            // Off the hatch, a jump costs what stepping off would: the drop below its take-off.
            // At a walk, short of the forecastle's ladder ahead, which a run's jump comes down on.
            MatchSim off = SteamerSim(1);
            Sims.Place(off, 0, new Vec3(5.0, 0.8, 0.0), 0.0);
            Vec2 walk = (Vec2.Right * 0.4).Held();
            InputFrame run = Sims.Frame(0, walk);
            while (off.State.Seats[0].Pos.X < 7.2)
            {
                Sims.Step(off, run);
            }

            List<SimEvent> down = new List<SimEvent>();
            down.AddRange(Sims.Step(off, Sims.Frame(0, walk, Jump)));
            while (off.State.Seats[0].Body == Airborne)
            {
                down.AddRange(Sims.Step(off, run));
            }

            List<SimEvent> thud = Sims.Of(down, SimEvent.EventKind.Landed);
            Assert.That(thud.Count, Is.EqualTo(1));
            Assert.That(off.State.Seats[0].Pos.Y, Is.EqualTo(0.0), "down on the main deck");
            Assert.That(thud[0].StaggerTicks, Is.EqualTo(Ticks.FromSeconds(0.8 * rules.FallStaggerPerM)));
        }

        [Test]
        public void AirControlIsLimited()
        {
            BrawlRules rules = Rules();

            // From a standstill, pushing forward the whole jump steers it a little — never the
            // walk a body on the deck reaches in the same time.
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, -2.0));
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 2.0));
            Vec2 forward = Vec2.Right;
            PlayerState jumper = sim.State.Seats[0];
            PlayerState walker = sim.State.Seats[1];
            Sims.Step(sim, Sims.Frames(Sims.Frame(0, forward, Jump), Sims.Frame(1, forward)));
            int airborne = 1;
            while (jumper.Body == Airborne)
            {
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, forward), Sims.Frame(1, forward)));
                airborne += 1;
            }

            // Steered every tick it was up, the take-off's and the landing's too.
            double steered = Planar(jumper.Vel).X;
            double most = rules.GroundAccel * rules.AirControl * Ticks.ToSeconds(airborne);
            Assert.That(steered, Is.GreaterThan(0.0), "the air steers");
            Assert.That(steered, Is.LessThanOrEqualTo(most + 0.0001), "at air_control of ground_accel");
            Assert.That(steered, Is.LessThan(rules.WalkSpeed * 0.5), "far from a walk");
            Assert.That(
                Planar(walker.Vel).X, Is.EqualTo(rules.WalkSpeed).Within(0.0001), "the walker is at full pace");

            // Running and letting go in the air: the speed is kept, not braked.
            MatchSim runner = Sims.Sim(1);
            Sims.Place(runner, 0, new Vec3(-8.0, 0.0, 0.0));
            Sims.Step(runner, Sims.Frame(0, forward), Ticks.Rate);
            Sims.Step(runner, Sims.Frame(0, forward, Jump));
            PlayerState running = runner.State.Seats[0];
            while (running.Body == Airborne)
            {
                Sims.Step(runner, Sims.Frame(0));
                if (running.Body == Airborne)
                {
                    Assert.That(Planar(running.Vel).X, Is.EqualTo(rules.WalkSpeed).Within(0.0001), "kept");
                }
            }
        }

        [Test]
        public void AJumpContinuesExactlyFromAnySnapshot()
        {
            // On the steamer: seat 0 jumps under the bridge, its head stopped by it, twice;
            // seat 1 runs out of the saloon and jumps in its doorway, under the lintel, and
            // comes down against the hatch's side; seat 2 jumps in place on the main deck. A
            // sim rebuilt from a snapshot taken rising, at the apex or falling continues as the
            // first did.
            MatchSim sim = SteamerSim(3);
            Sims.Place(sim, 0, new Vec3(-2.5, 2.5, 0.0));
            Sims.Place(sim, 1, new Vec3(2.0, 0.0, 0.0), 0.0);
            Sims.Place(sim, 2, new Vec3(-8.0, 0.0, 3.0));
            System.Func<int, InputFrame?[]> script = tick =>
            {
                int jump = tick == 0 || tick == Ticks.Rate ? Jump : 0;
                int lead = tick == 4 ? Jump : 0;
                return new InputFrame?[]
                {
                    new InputFrame(0, tick, Vec2i.Zero, jump, 0),
                    new InputFrame(1, tick, InputFrame.Quantize(Vec2.Right), lead, 0),
                    new InputFrame(2, tick, Vec2i.Zero, tick == 2 ? Jump : 0, 0),
                };
            };
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                sim.Step(script(tick));
                played.Add(sim.Snapshot());
            }

            Dictionary<string, bool> covered = new Dictionary<string, bool>
            {
                { "rising", false }, { "apex", false }, { "falling", false },
            };
            for (int start = 0; start < played.Count - 1; start++)
            {
                bool seen = false;
                foreach (Dictionary<string, object> entry in Snapshots.Seats(played[start]))
                {
                    if (!(bool)entry["jumped"])
                    {
                        continue;
                    }

                    double rising = ((Vec3)entry["vel"]).Y;
                    string moment = rising > 0.0 ? "rising" : (rising == 0.0 ? "apex" : "falling");
                    covered[moment] = true;
                    seen = true;
                }

                if (seen && !Continues(played, start, sim.Config, script))
                {
                    return;
                }
            }

            foreach (KeyValuePair<string, bool> moment in covered)
            {
                Assert.That(moment.Value, Is.True, "resumed from a jump " + moment.Key);
            }

            double doorway = 0.0;
            foreach (Dictionary<string, object> snapshot in played)
            {
                doorway = SimMath.Max(doorway, ((Vec3)Snapshots.Seats(snapshot)[1]["pos"]).Y);
            }

            Assert.That(doorway, Is.EqualTo(2.1 - Rules().BodyHeight).Within(0.0001), "seat 1 met the lintel");
        }

        /// <summary>
        /// Rebuilds a sim from snapshots at a start and steps it a second on, fed the frames of
        /// each tick; false, failing the test, when it leaves the recording.
        /// </summary>
        private static bool Continues(
            List<Dictionary<string, object>> snapshots, int start, MatchConfig config, System.Func<int, InputFrame?[]> framesAt)
        {
            MatchSim resumed = MatchSim.FromSnapshot(snapshots[start], config);
            int last = SimMath.Min(Ticks.Rate, snapshots.Count - 1 - start);
            for (int offset = 1; offset < last + 1; offset++)
            {
                resumed.Step(framesAt(start + offset - 1));
                if (!Snapshots.Same(resumed.Snapshot(), snapshots[start + offset]))
                {
                    Assert.Fail("continuation from tick " + start + " diverged at tick " + (start + offset - 1));
                    return false;
                }
            }

            return true;
        }
    }
}
