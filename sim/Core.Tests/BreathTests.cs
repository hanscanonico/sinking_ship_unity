using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_breath.gd, test for test. The breath (#861):
    /// a swimmer's runs out with its head under the water — held down by a deck with no air
    /// under it, or dunked on the way in — and comes back with its head in the air; the cold
    /// is the water's on its body, whatever its head is in. A seat whose breath runs out
    /// drowns.
    /// </summary>
    public class BreathTests
    {
        /// <summary>
        /// The steamer held with her forward hold flooded to the deck over it, and the 'tween
        /// deck over that so full — 1 for none of its air left: seat 1 on deck, seat 0 swimming
        /// in the hold, under the 'tween deck.
        /// </summary>
        private static MatchSim InTheFloodedHold(double[] over)
        {
            ShipLayout steamer = TestData.Layout("steamer");
            MatchConfig config = TestData.Config(2, null, 1, steamer);
            config.BonusRules = TestData.BonusRulesOf(600.0);
            MatchSim sim = MatchSim.Create(config);
            double[] full = { 1.0 };
            Dictionary<string, double[]> flooded = new Dictionary<string, double[]>
            {
                { "hold", full },
                { "hold_bilge", full },
                { "hold_wing_p", full },
                { "hold_wing_s", full },
                { "forepeak", full },
                { "hold_fwd_top", over },
                { "engine_room", new[] { -1.0 } },
            };
            HeldPose.Hold(sim, HeldPose.Flooded(steamer, 1.0, flooded));
            Sims.Place(sim, 1, new Vec3(-2.5, 4.7, 0.0));
            return sim;
        }

        /// <summary>
        /// Seat 0 of InTheFloodedHold, the hold full to the 'tween deck's planks: come to rest
        /// with its head against them, no air over it.
        /// </summary>
        private static MatchSim HeldUnder()
        {
            MatchSim sim = InTheFloodedHold(new[] { 1.0 });
            Sims.Swim(sim, 0, new Vec3(9.0, 0.0, 0.0));
            PlayerState swimmer = sim.State.Seats[0];
            swimmer.Pos = swimmer.Pos.WithY(-2.0);
            Sims.Step(sim, Ticks.Rate);
            swimmer.Cold = sim.Config.Rules.ColdMeter;
            swimmer.Breath = sim.Config.Rules.BreathMeter;
            return sim;
        }

        [Test]
        public void AMatchStartsOnAFullBreath()
        {
            MatchSim sim = Sims.Sim(2);
            Assert.That(sim.State.Seats[0].Breath, Is.EqualTo(TestData.Rules().BreathMeter));
        }

        [Test]
        public void AfloatTheColdDrainsAndTheBreathDoesNot()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0));
            PlayerState swimmer = sim.State.Seats[0];
            Sims.Step(sim, Ticks.Rate);
            Assert.That(swimmer.Breath, Is.EqualTo(rules.BreathMeter), "its head rides above the sea");
            Assert.That(rules.ColdMeter - swimmer.Cold, Is.EqualTo(1.0).Within(0.0001), "a second colder");
        }

        [Test]
        public void AFallIntoTheSeaTakesABreathThatComesBack()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            Sims.Place(sim, 0, new Vec3(6.0, 0.0, 4.5));
            PlayerState swimmer = sim.State.Seats[0];
            double least = double.PositiveInfinity;
            for (int tick = 0; tick < 4 * Ticks.Rate; tick++)
            {
                Sims.Step(sim);
                least = SimMath.Min(least, swimmer.Breath);
            }

            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "in the sea");
            Assert.That(least, Is.LessThan(rules.BreathMeter), "dunked on the way in, its head went under");
            Assert.That(least, Is.GreaterThan(0.0), "not for long");
            Assert.That(swimmer.Breath, Is.EqualTo(rules.BreathMeter), "afloat again, it has its breath back");
        }

        [Test]
        public void HeldUnderADeckTheBreathRunsOut()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = HeldUnder();
            PlayerState swimmer = sim.State.Seats[0];
            Sims.Step(sim, Ticks.Rate);
            Assert.That(rules.BreathMeter - swimmer.Breath, Is.EqualTo(1.0).Within(0.0001), "a second of it gone");
            Assert.That(rules.ColdMeter - swimmer.Cold, Is.EqualTo(1.0).Within(0.0001), "and a second colder");
        }

        [Test]
        public void ASeatOutOfBreathDrowns()
        {
            MatchSim sim = HeldUnder();
            PlayerState swimmer = sim.State.Seats[0];
            swimmer.Breath = Ticks.SecondsPerTick;
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(swimmer.IsOut(), Is.True, "out");
            Assert.That(swimmer.OutCause, Is.EqualTo(PlayerState.Cause.Drowned), "drowned, with cold to spare");
            int outs = 0;
            foreach (SimEvent simEvent in events)
            {
                if (simEvent.Cause == PlayerState.Cause.Drowned)
                {
                    outs += 1;
                }
            }

            Assert.That(outs, Is.EqualTo(1), "and the event says so");
            Assert.That(MatchTranscript.Causes[(int)PlayerState.Cause.Drowned], Is.EqualTo("drowned"));
        }

        [Test]
        public void OutOfBothOnOneTickTheColdHasIt()
        {
            MatchSim sim = HeldUnder();
            PlayerState swimmer = sim.State.Seats[0];
            swimmer.Breath = Ticks.SecondsPerTick;
            swimmer.Cold = Ticks.SecondsPerTick;
            Sims.Step(sim);
            Assert.That(swimmer.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
        }

        [Test]
        public void InAPocketTheBreathHolds()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = InTheFloodedHold(new[] { 0.2, 0.8 });
            Sims.Swim(sim, 0, new Vec3(13.5, 0.0, 0.0));
            PlayerState swimmer = sim.State.Seats[0];
            Sims.Step(sim, Ticks.Rate);
            Vec3 head = (swimmer.Pos + (Vec3.Up * rules.HeadHeight())).Held();
            Assert.That(sim.Pose().InPocket(head), Is.True, "its head in the trapped air");
            Assert.That(swimmer.Breath, Is.EqualTo(rules.BreathMeter), "air to breathe");
            Assert.That(swimmer.Cold, Is.LessThan(rules.ColdMeter), "though the water is as cold");
        }

        [Test]
        public void TheBreathComesBackAtItsOwnRateOnDeck()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2);
            PlayerState standing = sim.State.Seats[0];
            standing.Breath = 0.5;
            Sims.Step(sim, Ticks.Rate / 2);
            Assert.That(standing.Breath, Is.EqualTo(0.5 + (rules.BreathRegen * 0.5)).Within(0.0001));
            Sims.Step(sim, Ticks.FromSeconds(rules.BreathMeter / rules.BreathRegen));
            Assert.That(standing.Breath, Is.EqualTo(rules.BreathMeter), "and no fuller than full");
        }

        [Test]
        public void DoubleLifeFillsTheBreathAgain()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = HeldUnder();
            PlayerState swimmer = sim.State.Seats[0];
            swimmer.Bonuses = new List<int> { 0 };
            swimmer.Breath = Ticks.SecondsPerTick;
            swimmer.Cold = 1.0;
            Sims.Step(sim);
            Assert.That(swimmer.IsOut(), Is.False, "its spare life had it");
            Assert.That(swimmer.Breath, Is.EqualTo(rules.BreathMeter), "a full breath");
            Assert.That(swimmer.Cold, Is.EqualTo(rules.ColdMeter), "and a full meter of cold");
            Assert.That(swimmer.Bonuses, Is.Empty, "spent");
        }

        [Test]
        public void ASnapshotKeepsTheBreath()
        {
            MatchSim sim = HeldUnder();
            Sims.Step(sim, Ticks.Rate);
            double breath = sim.State.Seats[0].Breath;
            PlayerState again = PlayerState.FromDict(sim.State.Seats[0].ToDict());
            Assert.That(again.Breath, Is.EqualTo(breath));
        }
    }
}
