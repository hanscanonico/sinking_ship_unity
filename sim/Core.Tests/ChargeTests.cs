using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>Ported from the Godot tests/unit/core/test_charge.gd, test for test.</summary>
    public class ChargeTests
    {
        private const int Shove = InputFrame.Shove;

        private static Vec2 Planar(Vec3 vector)
        {
            return new Vec2(vector.X, vector.Z);
        }

        private static InputFrame Hold(int seat, Vec2 move = default)
        {
            return Sims.Frame(seat, move, Shove);
        }

        /// <summary>
        /// Seat 0 at the origin facing the bow, seat 1 within reach in front of it, facing back
        /// at it.
        /// </summary>
        private static MatchSim Duel()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), 180.0);
            return sim;
        }

        /// <summary>
        /// Seat 0 holds shove for so many ticks from the press, then lets go for some ticks
        /// more; returns seat 0's action on each tick, from the press.
        /// </summary>
        private static List<PlayerState.PlayerAction> HeldFor(MatchSim sim, int ticks, int after)
        {
            List<PlayerState.PlayerAction> phases = new List<PlayerState.PlayerAction>();
            for (int tick = 0; tick < ticks + after; tick++)
            {
                Sims.Step(sim, tick < ticks ? Hold(0) : Sims.Frame(0));
                phases.Add(sim.State.Seats[0].Action);
            }

            return phases;
        }

        [Test]
        public void TapIsAQuickShove()
        {
            BrawlRules rules = TestData.Rules();
            int windup = Ticks.FromSeconds(rules.ShoveWindup);

            // A one-tick tap, and a tap held past the windup but short of the threshold: both
            // are quick shoves, thrown at the windup's end or on release, whichever is later.
            foreach (int held in new[] { 1, Ticks.FromSeconds(rules.ChargeThreshold) - 1 })
            {
                MatchSim sim = Duel();
                int firedAt = SimMath.Max(held, windup);

                // Stepped to the tick it lands on.
                List<PlayerState.PlayerAction> phases = HeldFor(sim, held, firedAt - held + 1);
                Assert.That(
                    phases.IndexOf(PlayerState.PlayerAction.Active), Is.EqualTo(firedAt), "held " + held + ": thrown");
                Assert.That(
                    phases.Contains(PlayerState.PlayerAction.Charge), Is.False, "held " + held + ": never a charge");
                PlayerState target = sim.State.Seats[1];
                Assert.That(target.IsStaggered(), Is.True, "held " + held + ": it landed");
                Assert.That(Sims.Sent(target).Length(), Is.EqualTo(rules.Knockback).Within(0.0001));
                Assert.That(sim.State.Seats[0].Stamina, Is.EqualTo(rules.StaminaMax), "a quick shove is free");
            }
        }

        [Test]
        public void HoldPastThresholdCharges()
        {
            BrawlRules rules = TestData.Rules();
            int threshold = Ticks.FromSeconds(rules.ChargeThreshold);
            int full = Ticks.FromSeconds(rules.ChargeFull);
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0));
            PlayerState player = sim.State.Seats[0];
            Sims.Step(sim, Hold(0), threshold);
            Assert.That(player.Action, Is.EqualTo(PlayerState.PlayerAction.Windup), "not yet");
            Sims.Step(sim, Hold(0));
            Assert.That(player.Action, Is.EqualTo(PlayerState.PlayerAction.Charge), "past the threshold, a charge");
            Assert.That(player.Charge, Is.EqualTo(threshold));

            // A charging body walks slowly, and the charge tops out at full.
            Sims.Step(sim, Hold(0, Vec2.Right), Ticks.Rate);
            Assert.That(player.Action, Is.EqualTo(PlayerState.PlayerAction.Charge), "held, it stays a charge");
            Assert.That(Planar(player.Vel).Length(), Is.EqualTo(rules.ChargeWalk).Within(0.0001), "slow walk");
            Assert.That(player.Charge, Is.EqualTo(full));
        }

        [Test]
        public void ChargedShoveBreaksABrace()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Duel();
            InputFrame brace = Sims.Frame(1, Vec2.Zero, InputFrame.Brace);
            Sims.Step(sim, Sims.Frames(Hold(0), brace), Ticks.FromSeconds(rules.ChargeFull));
            Assert.That(sim.State.Seats[1].Bracing, Is.True, "braced, facing the charge");
            Assert.That(sim.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Charge));
            Sims.Step(sim, Sims.Frame(0));
            PlayerState target = sim.State.Seats[1];
            Assert.That(target.IsStaggered(), Is.True, "the brace is broken");
            Assert.That(target.Bracing, Is.False);
            Assert.That(
                Sims.Sent(target).Length(), Is.EqualTo(rules.ChargedKnockback).Within(0.0001), "full force");

            // The shortest charge, let go the tick after it starts, sends one ninth of the way
            // from a quick shove's knockback to a full charge's — and a brace reads it like a
            // quick shove: only the whole charge, glowing the while, breaks one.
            int threshold = Ticks.FromSeconds(rules.ChargeThreshold);
            int full = Ticks.FromSeconds(rules.ChargeFull);
            double shortSpeed = SimMath.Lerp(rules.Knockback, rules.ChargedKnockback, 1.0 / (full - threshold));
            foreach (bool braced in new[] { false, true })
            {
                MatchSim shorter = Duel();
                InputFrame answer = braced ? brace : Sims.Frame(1);
                Sims.Step(shorter, Sims.Frames(Hold(0), answer), threshold + 1);
                Assert.That(shorter.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Charge));
                Sims.Step(shorter, Sims.Frame(0));
                PlayerState nudged = shorter.State.Seats[1];
                double reduction = braced ? rules.BraceReduction : 0.0;
                Assert.That(
                    nudged.IsStaggered(), Is.EqualTo(!braced), "braced " + braced + ": staggered unless braced");
                Assert.That(
                    Sims.Sent(nudged).Length(),
                    Is.EqualTo(shortSpeed * (1.0 - reduction)).Within(0.0001),
                    "braced " + braced + ": a short charge sends less than a full one");
            }
        }

        [Test]
        public void QuickShoveCancelsACharge()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Duel();
            PlayerState charger = sim.State.Seats[1];
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), Hold(1)), Ticks.FromSeconds(rules.ChargeThreshold) + 1);
            Assert.That(charger.Action, Is.EqualTo(PlayerState.PlayerAction.Charge));
            Sims.Step(sim, Hold(0));
            Sims.Step(sim, Sims.Frame(0), Ticks.FromSeconds(rules.ShoveWindup));
            Assert.That(charger.IsStaggered(), Is.True, "the quick shove lands on the charging body");
            Assert.That(charger.Action, Is.EqualTo(PlayerState.PlayerAction.Idle), "its charge is gone");
            Assert.That(charger.Charge, Is.EqualTo(0));

            // Letting go now throws nothing, and costs nothing.
            Sims.Step(sim, Sims.Frame(1), Ticks.Rate);
            Assert.That(sim.State.Seats[0].IsStaggered(), Is.False, "no charged shove comes back");
            Assert.That(charger.Stamina, Is.EqualTo(rules.StaminaMax));
        }

        [Test]
        public void ChargeCostsStaminaOnRelease()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0));
            PlayerState player = sim.State.Seats[0];
            Sims.Step(sim, Hold(0), Ticks.FromSeconds(rules.ChargeFull));
            Assert.That(player.Action, Is.EqualTo(PlayerState.PlayerAction.Charge));
            Assert.That(player.Stamina, Is.EqualTo(rules.StaminaMax), "charging is free");
            Sims.Step(sim, Sims.Frame(0));
            Assert.That(player.Action, Is.EqualTo(PlayerState.PlayerAction.Active), "released, it is thrown");
            Assert.That(player.Stamina, Is.EqualTo(rules.StaminaMax - rules.ChargeCost), "and paid for");

            // Short of the cost, a hold never becomes a charge: the quick shove goes at the
            // threshold, for nothing.
            MatchSim tired = Sims.Sim(1);
            Sims.Place(tired, 0, new Vec3(-8.0, 0.0, 0.0));

            // Just spent, so none comes back while it holds.
            tired.State.Seats[0].Stamina = rules.ChargeCost - 1.0;
            tired.State.Seats[0].StaminaWait = Ticks.FromSeconds(rules.StaminaRegenDelay);
            List<PlayerState.PlayerAction> phases = HeldFor(tired, Ticks.FromSeconds(rules.ChargeThreshold) + 1, 0);
            Assert.That(phases.Contains(PlayerState.PlayerAction.Charge), Is.False, "no charge");
            Assert.That(
                phases.IndexOf(PlayerState.PlayerAction.Active), Is.EqualTo(Ticks.FromSeconds(rules.ChargeThreshold)));
            Assert.That(tired.State.Seats[0].Stamina, Is.EqualTo(rules.ChargeCost - 1.0));

            // Exhausted, the same: the cost in hand is not enough until the bar is full.
            MatchSim exhausted = Sims.Sim(1);
            Sims.Place(exhausted, 0, new Vec3(-8.0, 0.0, 0.0));
            exhausted.State.Seats[0].Stamina = rules.ChargeCost;
            exhausted.State.Seats[0].Exhausted = true;
            exhausted.State.Seats[0].StaminaWait = Ticks.FromSeconds(rules.StaminaRegenDelay);
            phases = HeldFor(exhausted, Ticks.FromSeconds(rules.ChargeThreshold) + 1, 0);
            Assert.That(phases.Contains(PlayerState.PlayerAction.Charge), Is.False, "exhausted, no charge");
            Assert.That(exhausted.State.Seats[0].Stamina, Is.EqualTo(rules.ChargeCost), "and nothing spent");
        }

        [Test]
        public void ALandingStaggerCancelsACharge()
        {
            BrawlRules rules = TestData.Rules();

            // Charging, it walks off the poop deck onto the main deck below: the hard landing
            // staggers it and takes the charge, so letting go throws nothing and costs nothing.
            MatchSim sim = Sims.Sim(1, null, TestData.Layout("steamer"));
            Sims.Place(sim, 0, new Vec3(-16.0, 1.2, 0.0), 0.0);
            PlayerState player = sim.State.Seats[0];
            bool chargingInTheAir = false;
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                Sims.Step(sim, Hold(0, Vec2.Right));
                if (player.Body == PlayerState.PlayerBody.Airborne)
                {
                    chargingInTheAir = chargingInTheAir || player.Action == PlayerState.PlayerAction.Charge;
                }
                else if (player.IsStaggered())
                {
                    break;
                }
            }

            Assert.That(chargingInTheAir, Is.True, "it went over the edge charging");
            Assert.That(player.IsStaggered(), Is.True, "and landed hard");
            Sims.Step(sim, Hold(0));
            Assert.That(player.Action, Is.EqualTo(PlayerState.PlayerAction.Idle), "the stagger took the charge");
            Assert.That(player.Charge, Is.EqualTo(0));
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            Assert.That(player.Action, Is.EqualTo(PlayerState.PlayerAction.Idle), "letting go throws nothing");
            Assert.That(player.Stamina, Is.EqualTo(rules.StaminaMax), "and costs nothing");
        }

        [Test]
        public void AChargedReleaseBendsOnceFromTheLookAtRelease()
        {
            BrawlRules rules = TestData.Rules();
            int threshold = Ticks.FromSeconds(rules.ChargeThreshold);
            int active = Ticks.FromSeconds(rules.ShoveActive);
            Vec2 starboard = new Vec2(0.0, (rules.BodyRadius * 2.0) + 0.3).Held();

            // Seat 1 stands to starboard, in reach. Seat 0 charges looking at the bow, then,
            // still holding, looks 20° short of seat 1 — inside the autoaim cone — or keeps
            // looking at the bow, and lets go.
            foreach (double lookDeg in new[] { 70.0, 0.0 })
            {
                MatchSim sim = Sims.Sim(2);
                Sims.Place(sim, 0, Vec3.Zero, 0.0);
                Sims.Place(sim, 1, new Vec3(starboard.X, 0.0, starboard.Y), -90.0);
                PlayerState player = sim.State.Seats[0];
                Sims.Step(sim, Hold(0), threshold + 1);
                Assert.That(player.Action, Is.EqualTo(PlayerState.PlayerAction.Charge));
                double look = InputFrame.YawAngle(InputFrame.QuantizeYaw(SimMath.DegToRad(lookDeg)));
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Shove, lookDeg));
                Assert.That(
                    player.Facing, Is.EqualTo(look), "looking " + lookDeg + "°: charging, the look turns freely");
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, 0, lookDeg));
                Assert.That(
                    player.Action, Is.EqualTo(PlayerState.PlayerAction.Active), "looking " + lookDeg + "°: let go");
                Assert.That(player.Facing, Is.EqualTo(look), "looking " + lookDeg + "°: the view is never bent");
                double bent = player.ShoveFacing;
                if (lookDeg == 0.0)
                {
                    Assert.That(bent, Is.EqualTo(look), "out of the cone: straight where it looks");
                }
                else
                {
                    Assert.That(
                        bent, Is.EqualTo(starboard.Angle()).Within(0.0001), "bent from the look onto seat 1");
                }

                // Through the active window the look swings away; the shove stays where it went.
                InputFrame away = Sims.Frame(0, Vec2.Zero, 0, -90.0);
                for (int tick = 0; tick < active; tick++)
                {
                    Sims.Step(sim, away);
                    Assert.That(player.ShoveFacing, Is.EqualTo(bent), "looking " + lookDeg + "°: bent once");
                }

                Assert.That(
                    sim.State.Seats[1].IsStaggered(), Is.EqualTo(lookDeg != 0.0), "looking " + lookDeg + "°: lands");
            }
        }
    }
}
