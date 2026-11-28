using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>Ported from the Godot tests/unit/core/test_stamina.gd, test for test.</summary>
    public class StaminaTests
    {
        private const long Seed = 1701;

        [Test]
        public void RegenWaitsForTheDelay()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            PlayerState player = sim.State.Seats[0];
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Brace), Ticks.Rate);
            double spent = player.Stamina;
            Assert.That(spent, Is.LessThan(rules.StaminaMax), "a second of bracing spent some");
            int delay = Ticks.FromSeconds(rules.StaminaRegenDelay);
            for (int tick = 0; tick < delay; tick++)
            {
                Sims.Step(sim, Sims.Frame(0));
                Assert.That(player.Stamina, Is.EqualTo(spent), "tick " + tick + " of the delay: nothing back");
            }

            Sims.Step(sim, Sims.Frame(0));
            Assert.That(
                player.Stamina, Is.EqualTo(spent + (rules.StaminaRegen * Ticks.SecondsPerTick)).Within(0.0001), "then back");
            int more = Ticks.Rate / 2;
            Sims.Step(sim, Sims.Frame(0), more);
            Assert.That(
                player.Stamina,
                Is.EqualTo(spent + (rules.StaminaRegen * Ticks.SecondsPerTick * (more + 1))).Within(0.001),
                "at stamina_regen per second");
        }

        [Test]
        public void StaminaStaysInRange()
        {
            BrawlRules rules = TestData.Rules();
            SimRng rng = new SimRng();
            rng.Seed = Seed;
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, new Vec3(-1.0, 0.0, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(1.0, 0.0, 0.0), 180.0);
            double low = double.PositiveInfinity;
            double high = double.NegativeInfinity;
            int[] buttons = { 0, InputFrame.Shove, InputFrame.Brace };

            // Seeded holds of one to eight seconds — braces, charges, rests — for two minutes.
            int[] held = { 0, 0 };
            int[] until = { 0, 0 };
            for (int tick = 0; tick < 120 * Ticks.Rate; tick++)
            {
                InputFrame[] row = new InputFrame[2];
                for (int seat = 0; seat < 2; seat++)
                {
                    if (tick >= until[seat])
                    {
                        held[seat] = buttons[rng.RandiRange(0, buttons.Length - 1)];
                        until[seat] = tick + rng.RandiRange(Ticks.Rate, 8 * Ticks.Rate);
                    }

                    row[seat] = Sims.Frame(seat, Vec2.Zero, held[seat]);
                }

                Sims.Step(sim, Sims.Frames(row));
                foreach (PlayerState player in sim.State.Seats)
                {
                    if (player.IsOut())
                    {
                        continue;
                    }

                    low = SimMath.Min(low, player.Stamina);
                    high = SimMath.Max(high, player.Stamina);
                }
            }

            // Both ends were reached, and neither was passed.
            Assert.That(low, Is.EqualTo(0.0), "it ran dry, and never below");
            Assert.That(high, Is.EqualTo(rules.StaminaMax), "it filled up, and never above");
        }
    }
}
