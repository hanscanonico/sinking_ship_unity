using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_bonus_plan.gd, test for test. The bonus plan
    /// (#307, #310): bonuses come aboard on a plan drawn once at the start from a stream of
    /// their own — the first at its time, each next an interval on, give or take its jitter,
    /// until her sinking's end — each at the open bonus spot its pick lands on, never more
    /// than the bonus rules' most aboard at once, and on the fast clock quickened with her
    /// sinking. Here every hold is dry, so a spot is open whenever no bonus lies there; what
    /// the sea decides (#311) is test_bonus_sea's.
    /// </summary>
    public class BonusPlanTests
    {
        /// <summary>The tug's seats: she bakes her drawn hit quickest of the fleet.</summary>
        private const int TugSeats = 6;

        [Test]
        public void TheFirstBonusComesAboardAtItsTime()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(2.0));
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(2.0));
            Assert.That(sim.State.Bonuses, Is.Empty, "none before its time");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusCame), Is.Empty);
            events = Sims.Step(sim);
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1), "one aboard at its time");
            if (sim.State.Bonuses.Count == 1)
            {
                BonusState bonus = sim.State.Bonuses[0];
                Assert.That(
                    new[] { bonus.Planned, bonus.Kind, bonus.Spot },
                    Is.EqualTo(new[] { 0, 0, 0 }),
                    "the plan's first, a Double life, at the hold's spot");
            }

            List<SimEvent> came = Sims.Of(events, SimEvent.EventKind.BonusCame);
            Assert.That(came.Count, Is.EqualTo(1), "and says so");
            if (came.Count == 1)
            {
                Assert.That(
                    new[] { came[0].Tick, came[0].Bonus, came[0].Spot },
                    Is.EqualTo(new[] { Ticks.FromSeconds(2.0), 0, 0 }));
            }
        }

        /// <summary>
        /// The ticks bonuses come aboard on over some seconds of a match of rules on so many
        /// holds, nobody taking any, seeded.
        /// </summary>
        private static List<int> Came(BonusRules rules, int holds, double seconds, long seed = 1)
        {
            MatchConfig config = TestData.Config(1, Sims.CalmUntil(600.0), seed, TestData.BelowDecks(holds));
            config.BonusRules = rules;
            return CameIn(config, seconds);
        }

        private static List<int> CameIn(MatchConfig config, double seconds)
        {
            MatchSim sim = MatchSim.Create(config);
            List<int> ticks = new List<int>();
            foreach (SimEvent simEvent in Sims.Step(sim, Ticks.FromSeconds(seconds)))
            {
                if (simEvent.Kind == SimEvent.EventKind.BonusCame)
                {
                    ticks.Add(simEvent.Tick);
                }
            }

            return ticks;
        }

        [Test]
        public void EachNextComesAnIntervalOnGiveOrTakeItsJitter()
        {
            List<int> even = Came(TestData.BonusRulesOf(1.0, 10.0, 0.0, 9), 9, 45.0);
            Assert.That(
                even,
                Is.EqualTo(new[] { 30, 330, 630, 930, 1230 }),
                "without jitter: the first at its time, then every interval");
            List<int> jittered = Came(TestData.BonusRulesOf(1.0, 10.0, 3.0, 9), 9, 60.0);
            Assert.That(jittered.Count, Is.GreaterThan(4), "as many, near enough");
            Assert.That(jittered[0], Is.EqualTo(30), "the first at its time all the same");
            HashSet<int> gaps = new HashSet<int>();
            for (int index = 1; index < jittered.Count; index++)
            {
                int gap = jittered[index] - jittered[index - 1];
                Assert.That(
                    gap, Is.InRange(Ticks.FromSeconds(7.0) - 1, Ticks.FromSeconds(13.0) + 1), index.ToString());
                gaps.Add(gap);
            }

            Assert.That(gaps.Count, Is.GreaterThan(1), "the jitter moves them apart unevenly");
            Assert.That(Came(TestData.BonusRulesOf(1.0, 10.0, 3.0, 9), 9, 60.0), Is.EqualTo(jittered), "seeded");
            Assert.That(
                Came(TestData.BonusRulesOf(1.0, 10.0, 3.0, 9), 9, 60.0, 2), Is.Not.EqualTo(jittered), "by seed");
        }

        /// <summary>
        /// At most the rules' most are aboard at once: a planned bonus that comes while as many
        /// lie aboard never comes, and the plan goes on from the next.
        /// </summary>
        [Test]
        public void ABonusPlannedWithTheMostAboardNeverComes()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(1.0, 2.0, 0.0, 2), 1, TestData.BelowDecks(3));
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(5.5));
            Assert.That(
                Sims.Of(events, SimEvent.EventKind.BonusCame).Count, Is.EqualTo(2), "two of the three planned so far");
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(2));
            sim.State.Bonuses.RemoveAt(0);
            events = Sims.Step(sim, Ticks.FromSeconds(2.0));
            List<SimEvent> came = Sims.Of(events, SimEvent.EventKind.BonusCame);
            Assert.That(came.Count, Is.EqualTo(1), "with room again, the next planned comes");
            if (came.Count == 1)
            {
                Assert.That(came[0].Tick, Is.EqualTo(Ticks.FromSeconds(7.0)), "on its own time, not the skipped one's");
            }
        }

        /// <summary>A planned bonus with no spot open — each has a bonus lying at it — never comes.</summary>
        [Test]
        public void ABonusPlannedWithNoSpotOpenNeverComes()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(1.0, 2.0, 0.0, 5));
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(5.5));
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusCame).Count, Is.EqualTo(1), "the one hold's spot taken");
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// A bonus comes only to a spot no bonus lies at, the one its pick lands on among those:
        /// seed by seed they land on every open spot, never on the one taken.
        /// </summary>
        [Test]
        public void ABonusComesToTheOpenSpotItsPickLandsOn()
        {
            HashSet<int> landed = new HashSet<int>();
            for (int seed = 1; seed < 25; seed++)
            {
                MatchConfig config = TestData.Config(1, Sims.CalmUntil(600.0), seed, TestData.BelowDecks(3));
                config.BonusRules = TestData.BonusRulesOf();
                MatchSim sim = MatchSim.Create(config);
                Sims.BringAboard(sim, 1);
                Sims.Step(sim, Ticks.FromSeconds(1.5));
                Assert.That(sim.State.Bonuses.Count, Is.EqualTo(2), "seed " + seed + ": it came");
                if (sim.State.Bonuses.Count == 2)
                {
                    landed.Add(sim.State.Bonuses[1].Spot);
                }
            }

            Assert.That(landed.Contains(1), Is.False, "never where one lies");
            Assert.That(landed.Contains(0) && landed.Contains(2), Is.True, "each open one, by the seed");
        }

        /// <summary>No bonus comes to a match without bonuses, nor to a ship with no bonus spots.</summary>
        [Test]
        public void NoBonusComesWithoutBonusesOrSpots()
        {
            MatchConfig off = TestData.Config(1, Sims.CalmUntil(600.0), 1, TestData.BelowDecks());
            MatchSim sim = MatchSim.Create(off);
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(3.0));
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusCame), Is.Empty, "bonuses off");
            MatchSim spotless = Sims.BonusSim(TestData.BonusRulesOf(), 1, TestData.Layout("flat_deck"));
            events = Sims.Step(spotless, Ticks.FromSeconds(3.0));
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusCame), Is.Empty, "the flat deck has no spots");
        }

        /// <summary>
        /// Her sinking on the fast clock quickens the plan with her: a fast match gets as many
        /// bonuses per sinking as a paced one, each at half the time on a clock twice as fast.
        /// </summary>
        [Test]
        public void TheFastClockQuickensThePlan()
        {
            BonusRules rules = TestData.BonusRulesOf(4.0, 10.0, 3.0, 9);
            MatchConfig paced = TestData.Config(1, Sims.CalmUntil(600.0), 1, TestData.BelowDecks(9));
            paced.BonusRules = rules;
            MatchConfig fast = TestData.Config(
                1, MatchConfig.Quickened(Sims.CalmUntil(600.0), 2.0), 1, TestData.BelowDecks(9));
            fast.BonusRules = rules;
            List<int> slow = CameIn(paced, 40.0);
            List<int> quick = CameIn(fast, 40.0);
            Assert.That(quick[0], Is.EqualTo(Ticks.FromSeconds(2.0)), "the first at half its time");
            for (int index = 0; index < SimMath.Min(slow.Count, quick.Count); index++)
            {
                Assert.That(
                    (double)quick[index],
                    Is.EqualTo(slow[index] / 2.0).Within(1.0),
                    "bonus " + index + " at half its time");
            }

            Assert.That(quick.Count, Is.GreaterThan(slow.Count), "more of them by the same match time");
        }

        /// <summary>
        /// The plan draws from a stream of its own (SeedStreams' "bonus"), so bonuses on leave
        /// her sinking, the match stream and every bot's draws as they are with bonuses off: on
        /// the tug, her drawn hit the same, and a bots-only match on her — a plan drawn, but no
        /// spot to bring a bonus to — the same tick by tick.
        /// </summary>
        [Test]
        [Category("Bots")]
        public void ThePlanMovesNoOtherDraw()
        {
            List<string> hits = new List<string>();
            List<MatchRunner> runners = new List<MatchRunner>();
            foreach (bool on in new[] { false, true })
            {
                MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 4, TugSeats, "tug");

                // (Her layout is this config's own, loaded anew, where the Godot test copies the one it shares.)
                config.Ship.BonusSpots = new List<ShipBonusSpot>();
                config.BonusRules = on ? TestData.BonusRulesOf(0.0, 1.0, 0.5, 9) : null;
                MatchTranscript told = new MatchTranscript();
                told.Hit(config.Schedule());
                hits.Add(told.Text());
                runners.Add(TestData.BotsOnly(config));
            }

            Assert.That(hits[1], Is.EqualTo(hits[0]), "her sinking: the same hit, drawn alike");
            Assert.That(
                Snapshots.Same(runners[1].Snapshot, runners[0].Snapshot),
                Is.True,
                "the spawns: the match stream alike");
            for (int tick = 0; tick < 20 * Ticks.Rate; tick++)
            {
                runners[0].Step();
                runners[1].Step();
                if (!Snapshots.Same(runners[1].Snapshot, runners[0].Snapshot))
                {
                    Assert.Fail("the bots part at tick " + runners[0].Tick());
                    return;
                }
            }

            Assert.That(runners[1].Digest.Hex(), Is.EqualTo(runners[0].Digest.Hex()), "every bot's draws alike");
        }

        /// <summary>The plan runs until her sinking is over: none comes after it.</summary>
        [Test]
        public void NoBonusIsPlannedPastHerSinkingSEnd()
        {
            // Her sinking as given, over at 10 s, not held (TestData.Held): its end is what this is about.
            MatchConfig config = TestData.ConfigOver(1, Sims.CalmUntil(10.0), 1, TestData.BelowDecks(9));
            config.BonusRules = TestData.BonusRulesOf(1.0, 2.0, 0.0, 9);
            MatchSim sim = MatchSim.Create(config);
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(30.0));
            List<SimEvent> came = Sims.Of(events, SimEvent.EventKind.BonusCame);
            Assert.That(came.Count, Is.EqualTo(5), "at 1, 3, 5, 7 and 9 s");
            if (came.Count != 0)
            {
                Assert.That(came[came.Count - 1].Tick, Is.LessThanOrEqualTo(sim.Schedule.EndTick()));
            }
        }
    }
}
