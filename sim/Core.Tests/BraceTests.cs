using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>Ported from the Godot tests/unit/core/test_brace.gd, test for test.</summary>
    public class BraceTests
    {
        private static InputFrame Brace(int seat, Vec2 move = default)
        {
            return Sims.Frame(seat, move, InputFrame.Brace);
        }

        /// <summary>
        /// Seat 0 at the origin facing the bow taps a quick shove at seat 1, 0.3 m beyond
        /// its reach's start, facing a way; seat 1 sends a frame every tick. Steps through
        /// the shove's active window.
        /// </summary>
        private static MatchSim QuickShoveAt(double targetFacingDeg, InputFrame targetFrame)
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), targetFacingDeg);
            Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, InputFrame.Shove), targetFrame));
            Sims.Step(sim, Sims.Frame(0), Ticks.FromSeconds(rules.ShoveWindup));
            return sim;
        }

        [Test]
        public void FrontBraceCutsKnockback()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim open = QuickShoveAt(180.0, Sims.Frame(1));
            MatchSim braced = QuickShoveAt(180.0, Brace(1));
            Assert.That(open.State.Seats[1].IsStaggered(), Is.True, "unbraced, the quick shove staggers");
            PlayerState target = braced.State.Seats[1];
            Assert.That(open.State.Seats[1].LastHitBy, Is.EqualTo(0));
            Assert.That(target.LastHitBy, Is.EqualTo(0), "the shove landed");
            Assert.That(Sims.Sent(open.State.Seats[1]).Length(), Is.EqualTo(rules.Knockback).Within(0.0001));
            Assert.That(
                Sims.Sent(target).Length(), Is.EqualTo(rules.Knockback * (1.0 - rules.BraceReduction)).Within(0.0001));
            Assert.That(target.IsStaggered(), Is.False, "a front brace is not staggered");
            Assert.That(target.Bracing, Is.True, "and stays planted");

            // Across the same second, the brace barely moves while the open body slides away.
            Sims.Step(open, Ticks.Rate);
            Sims.Step(braced, Ticks.Rate);
            double startX = (rules.BodyRadius * 2.0) + 0.3;
            Assert.That(braced.State.Seats[1].Pos.X - startX, Is.LessThan(0.2), "barely moved");
            Assert.That(open.State.Seats[1].Pos.X - startX, Is.GreaterThan(2.0), "the open body slid");
        }

        [Test]
        public void BraceFromBehindDoesNothing()
        {
            BrawlRules rules = TestData.Rules();

            // Facing away from the shover, and just outside the front arc's edge: both full.
            foreach (double facing in new[] { 0.0, 180.0 - rules.BraceArcDeg - 5.0 })
            {
                MatchSim sim = QuickShoveAt(facing, Brace(1));
                PlayerState target = sim.State.Seats[1];
                Assert.That(target.IsStaggered(), Is.True, "facing " + facing + ": staggered");
                Assert.That(target.Bracing, Is.False, "facing " + facing + ": the brace is broken");
                Assert.That(Sims.Sent(target).Length(), Is.EqualTo(rules.Knockback).Within(0.0001));
            }
        }

        [Test]
        public void BraceHoldsOnASteepDeckAndDrains()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(1, Sims.Tilted(0.0, rules.GripAngleDeg + 4.0));
            Vec3 start = new Vec3(-8.0, 0.0, 0.0);
            Sims.Place(sim, 0, start);
            double seconds = 2.0;
            Sims.Step(sim, Brace(0), Ticks.FromSeconds(seconds));
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Bracing, Is.True);
            Assert.That(player.Pos, Is.EqualTo(start), "held past the grip angle");
            Assert.That(
                player.Stamina, Is.EqualTo(rules.StaminaMax - (rules.BraceDrain * seconds)).Within(0.001), "and draining");

            // Held until the bar empties, the deck takes it.
            double toEmpty = (rules.StaminaMax / rules.BraceDrain) - seconds;
            Sims.Step(sim, Brace(0), Ticks.FromSeconds(toEmpty) + 1);
            Assert.That(player.Stamina, Is.EqualTo(0.0), "the bar is empty");
            Assert.That(player.Bracing, Is.False, "the brace gives");
            Sims.Step(sim, Brace(0), Ticks.Rate);
            Assert.That(player.Pos.DistanceTo(start), Is.GreaterThan(0.1), "and it slides");
        }

        [Test]
        public void ExhaustedSeatCannotBrace()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            PlayerState player = sim.State.Seats[0];
            Sims.Step(sim, Brace(0), Ticks.FromSeconds(rules.StaminaMax / rules.BraceDrain) + 1);
            Assert.That(player.Exhausted, Is.True);
            Sims.Step(sim, Brace(0), Ticks.Rate);
            Assert.That(player.Bracing, Is.False, "still held, no brace");

            // Let go and press again once some stamina is back: still nothing.
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            Assert.That(player.Stamina, Is.GreaterThan(0.0));
            Sims.Step(sim, Brace(0));
            Assert.That(player.Bracing, Is.False, "exhausted until the bar is full");

            // A full bar ends it.
            double refill = (rules.StaminaMax - player.Stamina) / rules.StaminaRegen;
            Sims.Step(sim, Sims.Frame(0), Ticks.FromSeconds(refill) + 1);
            Assert.That(player.Stamina, Is.EqualTo(rules.StaminaMax));
            Assert.That(player.Exhausted, Is.False);
            Sims.Step(sim, Brace(0));
            Assert.That(player.Bracing, Is.True, "rested, it braces again");
        }

        [Test]
        public void BracedSeatCannotMove()
        {
            MatchSim sim = Sims.Sim(1);
            Vec3 start = new Vec3(-4.0, 0.0, 0.0);
            Sims.Place(sim, 0, start);
            Sims.Step(sim, Brace(0, new Vec2(0.0, 1.0)), Ticks.Rate);
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Bracing, Is.True);
            Assert.That(player.Pos, Is.EqualTo(start), "rooted, whatever the stick says");
            Assert.That(player.Vel, Is.EqualTo(Vec3.Zero));

            // Walking when it plants, it stops where it stands.
            Sims.Step(sim, Sims.Frame(0, new Vec2(1.0, 0.0)), Ticks.Rate);
            Sims.Step(sim, Brace(0, new Vec2(1.0, 0.0)), 2);
            Assert.That(player.Bracing, Is.True);
            Vec3 planted = player.Pos;
            Sims.Step(sim, Brace(0, new Vec2(1.0, 0.0)), Ticks.Rate);
            Assert.That(player.Vel, Is.EqualTo(Vec3.Zero), "stopped");
            Assert.That(player.Pos.DistanceTo(planted), Is.LessThan(0.5), "within a stride of where it planted");
        }
    }
}
