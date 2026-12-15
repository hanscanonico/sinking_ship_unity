using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_double_life.gd, test for test. Double life
    /// (#307, #310): when the cold meter of a seat that has it runs out in the sea, it fills up
    /// again, once, and the bonus is spent — whatever rate the meter drains at. An unspent
    /// spare counts as a full meter more of cold left in the last swim; going down with a piece
    /// of her that is gone, it saves nobody.
    /// </summary>
    public class DoubleLifeTests
    {
        /// <summary>
        /// So many seats on below_decks' hold with Double life and no bonus to come: seat 0
        /// swimming off her starboard side with so much of its meter left and a Double life,
        /// the others on deck.
        /// </summary>
        private static MatchSim SwimmingWithASpare(double cold, int seats = 2)
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), seats);
            for (int seat = 1; seat < seats; seat++)
            {
                Sims.Place(sim, seat, new Vec3(10.0, 0.0, seat - 1.0));
            }

            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0));
            sim.State.Seats[0].Cold = cold;
            sim.State.Seats[0].Bonuses = new List<int> { 0 };
            return sim;
        }

        [Test]
        public void DoubleLifeFillsTheMeterAgainOnceAndIsSpent()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = SwimmingWithASpare(Ticks.SecondsPerTick);
            PlayerState swimmer = sim.State.Seats[0];
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(swimmer.IsOut(), Is.False, "its meter ran out, and it is still in");
            Assert.That(swimmer.Cold, Is.EqualTo(rules.ColdMeter), "full again");
            Assert.That(swimmer.Bonuses, Is.Empty, "the Double life spent");
            List<SimEvent> spent = Sims.Of(events, SimEvent.EventKind.DoubleLifeSpent);
            Assert.That(spent.Count, Is.EqualTo(1), "and says so");
            if (spent.Count == 1)
            {
                Assert.That(new[] { spent[0].Seat, spent[0].Bonus }, Is.EqualTo(new[] { 0, 0 }));
            }

            Assert.That(Sims.Of(events, SimEvent.EventKind.SeatOut), Is.Empty);
            events = Sims.Step(sim, Ticks.FromSeconds(rules.ColdMeter) - 2);
            Assert.That(swimmer.IsOut(), Is.False, "a whole meter more");
            events.AddRange(Sims.Step(sim, 4));
            Assert.That(swimmer.IsOut(), Is.True, "then out for good: once only");
            Assert.That(swimmer.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            Assert.That(Sims.Of(events, SimEvent.EventKind.DoubleLifeSpent), Is.Empty);
        }

        /// <summary>
        /// The spare drains at whatever rate the meter does: a ring's in its hands, or the
        /// trapped air's its head is in.
        /// </summary>
        [Test]
        public void TheSpareDrainsAtWhateverRateTheMeterDoes()
        {
            BrawlRules rules = TestData.Rules();
            double ringRate = new PropKinds(TestData.Root).Named("lifebuoy")!.SeaColdRate;
            ShipLayout ringed = TestData.Crated(
                new List<ShipProp> { TestData.Lifebuoy(Vec3.Zero) }, TestData.BelowDecks());
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), 2, ringed);
            Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0));
            Sims.Hand(sim, 0, 0);
            PlayerState floating = sim.State.Seats[0];
            floating.Bonuses = new List<int> { 0 };
            floating.Cold = Ticks.SecondsPerTick * ringRate;
            Sims.Step(sim);
            Assert.That(floating.Cold, Is.EqualTo(rules.ColdMeter), "with a ring: full again");
            Sims.Step(sim, Ticks.Rate);
            Assert.That(rules.ColdMeter - floating.Cold, Is.EqualTo(ringRate).Within(0.0001), "at the ring's rate");

            ShipLayout steamer = TestData.Layout("steamer");
            MatchConfig config = TestData.Config(2, null, 1, steamer);
            config.BonusRules = TestData.BonusRulesOf(600.0);
            MatchSim trapped = MatchSim.Create(config);
            double[] full = { 1.0 };
            Dictionary<string, double[]> flooded = new Dictionary<string, double[]>
            {
                { "hold", full },
                { "hold_bilge", full },
                { "hold_wing_p", full },
                { "hold_wing_s", full },
                { "forepeak", full },
                { "hold_fwd_top", new[] { 0.2, 0.8 } },
                { "engine_room", new[] { -1.0 } },
            };
            HeldPose.Hold(trapped, HeldPose.Flooded(steamer, 1.0, flooded));
            Sims.Place(trapped, 1, new Vec3(-2.5, 4.7, 0.0));
            Sims.Swim(trapped, 0, new Vec3(13.5, 0.0, 0.0));
            PlayerState inAir = trapped.State.Seats[0];
            inAir.Bonuses = new List<int> { 0 };
            inAir.Cold = Ticks.SecondsPerTick * rules.PocketColdRate;
            Sims.Step(trapped);
            Assert.That(inAir.Cold, Is.EqualTo(rules.ColdMeter), "in trapped air: full again");
            Sims.Step(trapped, Ticks.Rate);
            Vec3 head = (inAir.Pos + (Vec3.Up * rules.HeadHeight()).Held()).Held();
            Assert.That(trapped.Pose().InPocket(head), Is.True, "its head in the trapped air");
            Assert.That(
                rules.ColdMeter - inAir.Cold, Is.EqualTo(rules.PocketColdRate).Within(0.0001), "at the air's rate");
        }

        /// <summary>
        /// The last swim (MatchVerdict.by_the_cold) goes to the most cold left, and places by
        /// it: an unspent spare counts as a full meter more. With every deck under, a swimmer
        /// on a low meter with a Double life outlasts one on a fuller meter without; and where
        /// two spares tie for the most, all go out, the places by the cold each had left with
        /// its spare.
        /// </summary>
        [Test]
        public void AnUnspentSpareCountsAsAFullMeterMoreInTheLastSwim()
        {
            // Her sinking over from the first tick: past her plunge, a lone seat left has outlasted her.
            double[][] rows = { new[] { 0.0, 5.0, 0.0, 0.0 } };
            MatchConfig duel = TestData.ConfigOver(2, TestData.ScenarioOf(rows), 1, TestData.BelowDecks());
            duel.BonusRules = TestData.BonusRulesOf(600.0);
            MatchSim sim = MatchSim.Create(duel);
            Sims.Swim(sim, 0, new Vec3(-6.0, 0.0, 0.0));
            Sims.Swim(sim, 1, new Vec3(6.0, 0.0, 0.0));
            sim.State.Seats[0].Cold = 3.0;
            sim.State.Seats[1].Cold = 1.0;
            sim.State.Seats[1].Bonuses = new List<int> { 0 };
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(sim.State.Phase, Is.EqualTo(MatchState.MatchPhase.Ended), "the last swim is over at once");
            Assert.That(sim.State.Winner(), Is.EqualTo(1), "1 s and a spare meter outlast 3 s");
            Assert.That(
                new[] { sim.State.Seats[0].Place, sim.State.Seats[1].Place }, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(Sims.Of(events, SimEvent.EventKind.DoubleLifeSpent), Is.Empty, "never spent");

            MatchConfig three = TestData.ConfigOver(3, TestData.ScenarioOf(rows), 1, TestData.BelowDecks());
            three.BonusRules = TestData.BonusRulesOf(600.0);
            MatchSim tied = MatchSim.Create(three);
            for (int seat = 0; seat < 3; seat++)
            {
                Sims.Swim(tied, seat, new Vec3(-6.0 + (seat * 6.0), 0.0, 0.0));
            }

            tied.State.Seats[0].Cold = 3.0;
            foreach (int seat in new[] { 1, 2 })
            {
                tied.State.Seats[seat].Cold = 1.0;
                tied.State.Seats[seat].Bonuses = new List<int> { 0 };
            }

            Sims.Step(tied);
            Assert.That(tied.State.Winner(), Is.EqualTo(-1), "two spares tie for the most: the sea's draw");
            int[] places = { tied.State.Seats[0].Place, tied.State.Seats[1].Place, tied.State.Seats[2].Place };
            Assert.That(places, Is.EqualTo(new[] { 3, 1, 1 }), "placed by the cold each had left, spares and all");
        }

        /// <summary>
        /// Inside a piece of her on the tick it is gone, a seat goes with her: Double life does
        /// not save it, is not spent, and places it no higher than a seat going down beside it
        /// on a meter as full, without one.
        /// </summary>
        [Test]
        public void DoubleLifeDoesNotHelpASeatGoingDownWithHer()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 2, 4);
            SinkScenario given = config.Scenario.Copy();
            given.ExplicitHit = TestData.Hit("fast");
            config.Scenario = given;
            MatchSim sim = MatchSim.Create(config);
            int gone = sim.Schedule.GoneTick();
            sim.State.Tick = gone - 1;
            sim.State.Phase = MatchState.MatchPhase.Live;
            Sims.Place(sim, 0, new Vec3(1.5, 0.0, 0.0));
            Sims.Place(sim, 1, new Vec3(1.5, 0.0, 1.2));
            Sims.Swim(sim, 2, new Vec3(0.0, 0.0, 12.0));
            Sims.Swim(sim, 3, new Vec3(0.0, 0.0, -12.0));
            foreach (int seat in new[] { 0, 1 })
            {
                Vec3 at = sim.State.Seats[seat].Pos;
                Assert.That(sim.Pose().CellAt(at), Is.Not.EqualTo(CellMap.None), "seat " + seat + " is inside her");
            }

            sim.State.Seats[0].Bonuses = new List<int> { 0 };
            List<SimEvent> events = Sims.Step(sim, 2);
            PlayerState spared = sim.State.Seats[0];
            PlayerState bare = sim.State.Seats[1];
            foreach (PlayerState inside in new[] { spared, bare })
            {
                Assert.That(inside.IsOut(), Is.True, "seat " + inside.Seat + " goes with her");
                Assert.That(inside.OutCause, Is.EqualTo(PlayerState.Cause.WithHer));
                Assert.That(inside.OutTick, Is.EqualTo(gone));
            }

            Assert.That(spared.Cold, Is.EqualTo(bare.Cold), "both on full meters, dry inside her");
            Assert.That(spared.Place, Is.EqualTo(bare.Place), "they share a place: the spare counts for nothing");
            Assert.That(spared.Bonuses, Is.Empty, "its bonus gone with it");
            Assert.That(Sims.Of(events, SimEvent.EventKind.DoubleLifeSpent), Is.Empty, "never spent");
        }

        /// <summary>
        /// `make match` tells the bonuses (#310): one coming aboard — its kind's title and its
        /// spot — who took it, and a Double life spent.
        /// </summary>
        [Test]
        public void TheTranscriptTellsABonusComingTakenAndSpent()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(1.0), 2);
            Sims.Place(sim, 0, Sims.ByHoldSpot(), 0.0);
            Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0));
            MatchTranscript told = new MatchTranscript();
            told.Bonuses(sim.Config);
            told.Add(Sims.Step(sim, Ticks.FromSeconds(1.5)));
            told.Add(Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Grab)));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0));
            sim.State.Seats[0].Cold = Ticks.SecondsPerTick;
            told.Add(Sims.Step(sim));
            string[] lines = told.Text().Split('\n');
            Assert.That(lines, Has.Member("00:01.0 Double life aboard · spot 0"), "one came");
            Assert.That(lines, Has.Member("00:01.5 seat 0 takes Double life · spot 0"), "who took it");
            Assert.That(lines, Has.Member("00:01.5 seat 0's Double life spent"), "and spent it");
        }

        /// <summary>Without one, the same swimmer goes out as its meter runs out, as it always has.</summary>
        [Test]
        public void ASeatWithoutDoubleLifeGoesOutAsItsMeterRunsOut()
        {
            MatchSim sim = SwimmingWithASpare(Ticks.SecondsPerTick);
            sim.State.Seats[0].Bonuses = new List<int>();
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(sim.State.Seats[0].IsOut(), Is.True);
            Assert.That(Sims.Of(events, SimEvent.EventKind.DoubleLifeSpent), Is.Empty);
        }
    }
}
