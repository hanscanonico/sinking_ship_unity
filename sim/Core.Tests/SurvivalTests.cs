using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_survival.gd, test for test. Survival (#60),
    /// the goal every match is played for since the battle royale went: everyone tries to stay
    /// in as long as possible while she sinks, and the last seat in wins the tick it is left
    /// alone, placed first then, play going on for nothing until it is out or her sinking is
    /// over (Rust ADR 0107, where the Godot game's lone seat played on to EndTick() for its
    /// win); the places are still the order seats go out in. The battle royale's end is the
    /// reference's alone (MatchConfig.LastStanding), and is held here against survival's as
    /// the Godot test held the two goals.
    /// The data hash is the sim's own (MatchConfig.DataHash): the text it hashes is not the
    /// Godot walk's, so the hashes pinned here are the sim's, taken again whenever the default
    /// match's data moves, as the Godot suite takes its own again. They are the Rust game's
    /// hashes of the same data without her sea (its DEFAULT_HASH), which hashes alike.
    /// </summary>
    public class SurvivalTests
    {
        /// <summary>
        /// The default match's data hash, as the sim describes her data: survival's, since Rust
        /// ADR 0107 its ending's, since Rust ADR 0106 its scrambling's and holds', since Rust ADR
        /// 0104 its steady, uncapped bonus supply, each copy of a kind stacked whole, since Rust
        /// ADR 0105, 0113 and 0139 its bonuses loose, settling and kept by Steady, since Rust ADR
        /// 0117 her reworked steamer's, since Rust ADR 0109 and 0110 its six passive powers and
        /// fine steps, and since Rust ADR 0146 her wounds drawn from causes, so no older log plays.
        /// </summary>
        private const string DefaultHash = "de732c90e9e39481120d38ab662b9aef0e95a43a1a52a1371478d2d21a42b4bc";

        /// <summary>
        /// The default match's hash before the six passive powers and the fine steps (Rust ADRs
        /// 0109, 0110): loose bonuses, settling and kept by Steady, on her reworked steamer.
        /// </summary>
        private const string HashBeforeThePowers = "8f567cfb68e8e1faaf2009188330018c2a658996f99e511f4d309048f3fb8eda";

        /// <summary>The default match's hash before her wounds were drawn from realistic causes (Rust ADR 0146).</summary>
        private const string HashBeforeTheWounds = "803e4663645af5e79eb8f303b0d80d33758ce9d07d3559b438a3763f620f1b03";

        /// <summary>
        /// The default match's hash before bonuses came loose (Rust ADR 0105): the steady supply's
        /// alone, stacked whole.
        /// </summary>
        private const string HashBeforeLooseBonuses = "3a36ed8f76b51dce9b3abae93e6629ecf1f36c97514df5a39a07e1797d135951";

        /// <summary>
        /// The default match's hash before the bonus supply went steady and uncapped, stacked
        /// whole (Rust ADR 0104).
        /// </summary>
        private const string HashBeforeTheSupply = "3729ba9187773cde8e84b89311c422670120993d841b047487bbc732d9b3f2c3";

        /// <summary>The default match's hash before a match was won at one seat left: survival's, without the rule.</summary>
        private const string HashBeforeTheWin = "6b76e169f50bd2197d99fdc4f1011f531c25003dac43970b03f0bca795a6180e";

        /// <summary>The battle royale's hash of the same data, before it went.</summary>
        private const string BattleRoyaleHash = "384faf457647cb0e63750f20e1392ee224fd50109101c90f5124a499a5c5a26d";

        /// <summary>
        /// The reference's hash of the default match's data (TestData.AsReference): the battle
        /// royale's end, without the survival goal and the win at one left, as BattleRoyaleHash;
        /// its brawl rules the game's, scrambling and holds switched off (Rust ADR 0106) and fine
        /// steps (Rust ADR 0110), whose numbers the hash says all the same, on the game's reworked
        /// steamer (Rust ADR 0117).
        /// </summary>
        private const string ReferenceHash = "0c17765b43a6e1e3200a47343cbd63d4b8e69fce667aa98c52bdabfeee4c53d3";

        [Test]
        public void TheDefaultHashIsSurvivals()
        {
            Assert.That(MatchConfig.FromRules(TestData.MatchRules(), 1701).DataHash(), Is.EqualTo(DefaultHash));
        }

        [Test]
        public void AReplayRefusesALogRecordedUnderTheBattleRoyale()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            InputLog royale = new InputLog(config);
            royale.DataHash = BattleRoyaleHash;
            Assert.That(royale.Matches(config), Is.False);
            Assert.That(new InputLog(config).Matches(config), Is.True);
            MatchConfig reference = TestData.AsReference(MatchConfig.FromRules(TestData.MatchRules(), 1701));
            Assert.That(reference.DataHash(), Is.EqualTo(ReferenceHash), "the reference's end, on the game's numbers");
            Assert.That(reference.DataHash(), Is.Not.EqualTo(config.DataHash()));
        }

        /// <summary>
        /// A log recorded before her wounds were drawn from realistic causes is refused: its
        /// sinking was drawn as one hit, on another pace (Rust ADR 0146).
        /// </summary>
        [Test]
        public void AReplayRefusesALogRecordedBeforeTheWounds()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            InputLog before = new InputLog(config);
            before.DataHash = HashBeforeTheWounds;
            Assert.That(before.Matches(config), Is.False);
        }

        /// <summary>
        /// A log recorded before the bonus supply went steady and uncapped, every copy of a kind
        /// stacked whole, is refused: its bonuses came on another plan and gave other rules
        /// (Rust ADR 0104).
        /// </summary>
        [Test]
        public void AReplayRefusesALogRecordedBeforeTheSteadySupply()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            InputLog before = new InputLog(config);
            before.DataHash = HashBeforeTheSupply;
            Assert.That(before.Matches(config), Is.False);
        }

        /// <summary>
        /// A log recorded before the six passive powers and the fine steps is refused: its bonuses
        /// came of other kinds and its fast bodies moved otherwise (Rust ADRs 0109, 0110).
        /// </summary>
        [Test]
        public void AReplayRefusesALogRecordedBeforeThePowers()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            InputLog before = new InputLog(config);
            before.DataHash = HashBeforeThePowers;
            Assert.That(before.Matches(config), Is.False);
            Assert.That(config.DataHash(), Is.Not.EqualTo(HashBeforeThePowers));
        }

        /// <summary>The finder's range over the other seats is the drawing's alone: no number of the match's.</summary>
        [Test]
        public void TheFindersSeatRangeIsNoNumberOfTheMatchs()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            string hash = config.DataHash();
            config.BonusRules = config.BonusRules!.Copy();
            config.BonusRules.FinderSeatRange += 10.0;
            Assert.That(config.DataHash(), Is.EqualTo(hash), "its finder range");
            config.BonusRules.DeckClear += 0.1;
            Assert.That(config.DataHash(), Is.Not.EqualTo(hash), "a deck's clearance is");
        }

        /// <summary>
        /// A log recorded before bonuses came loose — on her decks, knocked out of hands, dropped,
        /// spilled and afloat — is refused: its bonuses lay and went otherwise (Rust ADR 0105).
        /// </summary>
        [Test]
        public void AReplayRefusesALogRecordedBeforeLooseBonuses()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            InputLog before = new InputLog(config);
            before.DataHash = HashBeforeLooseBonuses;
            Assert.That(before.Matches(config), Is.False);
        }

        /// <summary>
        /// A log recorded while a lone seat played on to her end for its win is refused, not
        /// played to another result (Rust ADR 0107).
        /// </summary>
        [Test]
        public void AReplayRefusesALogRecordedBeforeTheWinAtOneLeft()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            InputLog before = new InputLog(config);
            before.DataHash = HashBeforeTheWin;
            Assert.That(before.Matches(config), Is.False);
            Assert.That(config.DataHash(), Is.Not.EqualTo(HashBeforeTheWin));
        }

        /// <summary>
        /// The battle royale and survival play alike until one seat is left, and both place it
        /// first then; the battle royale is over, survival plays on (Rust ADR 0107).
        /// </summary>
        [Test]
        public void TheSameSeedPlaysTheSameUntilTheBattleRoyaleEnds()
        {
            MatchSim royale = Duel(true);
            MatchSim survival = Duel(false);
            while (!royale.IsOver())
            {
                Sims.Step(royale);
                Sims.Step(survival);
                if (royale.IsOver())
                {
                    // On its last tick, the seats alike, the winner's place too.
                    Assert.That(
                        Snapshots.Same(
                            new Dictionary<string, object> { ["seats"] = Snapshots.Seats(survival.Snapshot()) },
                            new Dictionary<string, object> { ["seats"] = Snapshots.Seats(royale.Snapshot()) }),
                        Is.True,
                        "on its last tick");
                }
                else if (!Snapshots.Same(survival.Snapshot(), royale.Snapshot()))
                {
                    Assert.Fail("the goals part at tick " + royale.State.Tick);
                    return;
                }
            }

            int ended = royale.State.Tick - 1;
            Assert.That(royale.State.Seats[0].OutTick, Is.EqualTo(ended), "the battle royale ends as seat 0 goes out");
            Assert.That(royale.State.Winner(), Is.EqualTo(1));
            Assert.That(survival.State.Winner(), Is.EqualTo(1), "survival is won then too");
            Assert.That(survival.IsDecided(), Is.True);
            Assert.That(survival.IsOver(), Is.False, "and plays on with one seat left");
            Assert.That(survival.State.Seats[0].Place, Is.EqualTo(2));
        }

        /// <summary>
        /// The match is won the tick one seat is left in (Rust ADR 0107): placed first then, and
        /// play goes on to her end, the result as it was.
        /// </summary>
        [Test]
        public void TheLastSeatInWinsThenAndPlaysOnToHerEnd()
        {
            MatchSim sim = Duel(false);
            int end = sim.Schedule.EndTick();
            List<SimEvent> events = new List<SimEvent>();
            while (!sim.IsDecided())
            {
                events.AddRange(Sims.Step(sim));
            }

            int won = sim.State.Seats[0].OutTick;
            Assert.That(won, Is.LessThan(end), "seat 0 goes out to the cold before her end");
            List<SimEvent> ended = Sims.Of(events, SimEvent.EventKind.MatchEnded);
            Assert.That(ended.Count, Is.EqualTo(1), "the match is won once");
            if (ended.Count == 1)
            {
                Assert.That(ended[0].Tick, Is.EqualTo(won), "on the tick only one seat is left in");
                Assert.That(ended[0].Seat, Is.EqualTo(1), "by the seat still in");
            }

            Assert.That(sim.State.Winner(), Is.EqualTo(1));
            Assert.That(sim.State.Seats[1].Place, Is.EqualTo(1), "placed first then");
            Assert.That(sim.State.Seats[0].Place, Is.EqualTo(2));
            Assert.That(sim.IsOver(), Is.False, "and play goes on");
            MatchStats stats = new MatchStats(2, sim.Config.CountdownTicks);
            stats.Add(events);
            while (!sim.IsOver() && sim.State.Tick <= end + 1)
            {
                List<SimEvent> after = Sims.Step(sim);
                Assert.That(Sims.Of(after, SimEvent.EventKind.MatchEnded), Is.Empty, "the win is told once");
                stats.Add(after);
            }

            Assert.That(sim.IsOver(), Is.True, "over once her sinking is");
            Assert.That(sim.State.Tick, Is.EqualTo(end + 1), "on her end tick");
            Assert.That(sim.State.Winner(), Is.EqualTo(1));
            Assert.That(stats.Winner, Is.EqualTo(1));
            Assert.That(stats.EndedTick, Is.EqualTo(won), "the results are the win's");
            Assert.That(stats.Seats[1].DryTicks, Is.EqualTo(won - sim.Config.CountdownTicks));
        }

        /// <summary>
        /// The winner going out after the win costs it nothing: it ends the epilogue, its place
        /// kept, and the transcript tells how far play went on.
        /// </summary>
        [Test]
        public void TheWinnerGoingOutAfterwardsCostsNothing()
        {
            MatchSim sim = Duel(false);
            Sims.Swim(sim, 1, new Vec3(0.0, 0.0, -10.0));
            sim.State.Seats[0].Cold = 1.0;
            List<SimEvent> events = new List<SimEvent>();
            while (!sim.IsOver() && sim.State.Tick <= sim.Schedule.EndTick())
            {
                events.AddRange(Sims.Step(sim));
            }

            Assert.That(sim.IsOver(), Is.True);
            List<SimEvent> ended = Sims.Of(events, SimEvent.EventKind.MatchEnded);
            Assert.That(ended.Count, Is.EqualTo(1));
            int won = sim.State.Seats[0].OutTick;
            if (ended.Count == 1)
            {
                Assert.That(ended[0].Tick, Is.EqualTo(won), "won as seat 0 goes out");
                Assert.That(ended[0].Seat, Is.EqualTo(1));
            }

            int outTick = sim.State.Seats[1].OutTick;
            Assert.That(won < outTick && outTick < sim.Schedule.EndTick(), Is.True, "the cold takes the winner later, before her end");
            Assert.That(sim.State.Tick, Is.EqualTo(outTick + 1), "which ends the epilogue");
            List<int[]> outs = new List<int[]>();
            foreach (SimEvent simEvent in Sims.Of(events, SimEvent.EventKind.SeatOut))
            {
                outs.Add(new[] { simEvent.Seat, simEvent.Place });
            }

            Assert.That(outs, Is.EqualTo(new List<int[]> { new[] { 0, 2 }, new[] { 1, 1 } }), "the winner's place kept as it goes out");
            Assert.That(sim.State.Winner(), Is.EqualTo(1), "the win stands");
            Assert.That(sim.State.Seats[1].Place, Is.EqualTo(1));
            MatchStats stats = new MatchStats(2, sim.Config.CountdownTicks);
            stats.Add(events);
            Assert.That(stats.Winner, Is.EqualTo(1));
            Assert.That(stats.Seats[1].Place, Is.EqualTo(1));
            Assert.That(stats.Seats[1].OutCause, Is.EqualTo(PlayerState.Cause.None), "still in, as the results say");
            Assert.That(stats.Seats[1].DryTicks, Is.EqualTo(won - sim.Config.CountdownTicks));
            MatchTranscript told = new MatchTranscript();
            told.Add(events);
            MatchSim again = MatchSim.FromSnapshot(sim.Snapshot(), sim.Config);
            told.Finish(new MatchRunner(again, new List<InputSource> { new InputSource(), new InputSource() }));
            Assert.That(told.Text(), Does.Contain("winner seat 1 at " + MatchTranscript.Clock(won) + " · played on to "));
        }

        /// <summary>A match of one seat has nobody to outlast: it plays to her end, or the seat goes out.</summary>
        [Test]
        public void AMatchOfOneSeatIsNotWonAtOnce()
        {
            double over = TestData.Rules().ColdMeter + 2.0;
            MatchConfig config = TestData.ConfigOver(
                1, TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { over, 0.0, 0.0, 0.0 } }));
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, Vec3.Zero);
            Sims.Step(sim, 3);
            Assert.That(sim.IsDecided(), Is.False, "alone is not won");
            Assert.That(sim.State.Winner(), Is.EqualTo(-1));
            int end = sim.Schedule.EndTick();
            while (!sim.IsOver() && sim.State.Tick <= end + 1)
            {
                Sims.Step(sim);
            }

            Assert.That(sim.State.Tick, Is.EqualTo(end + 1), "over at her end");
            Assert.That(sim.State.Winner(), Is.EqualTo(0), "won by lasting her out");
        }

        [Test]
        public void SeatsOutOnTheSameTickSharePlacesAndEndIt()
        {
            MatchSim sim = Duel(false);
            Sims.Swim(sim, 1, new Vec3(0.0, 0.0, -10.0));
            List<SimEvent> events = new List<SimEvent>();
            while (!sim.IsOver() && sim.State.Tick <= sim.Schedule.EndTick())
            {
                events.AddRange(Sims.Step(sim));
            }

            Assert.That(sim.IsOver(), Is.True);
            Assert.That(
                sim.State.Seats[0].OutTick, Is.EqualTo(sim.State.Seats[1].OutTick), "together, by the cold");
            Assert.That(sim.State.Seats[0].Place, Is.EqualTo(1));
            Assert.That(sim.State.Seats[1].Place, Is.EqualTo(1), "a shared place");
            Assert.That(Sims.Of(events, SimEvent.EventKind.MatchEnded).Count, Is.EqualTo(1));
        }

        [Test]
        public void ASurvivalMatchContinuesExactlyFromItsSnapshot()
        {
            MatchSim sim = Duel(false);
            List<Dictionary<string, object>> snapshots = new List<Dictionary<string, object>> { sim.Snapshot() };
            while (!sim.IsOver())
            {
                Sims.Step(sim);
                snapshots.Add(sim.Snapshot());
            }

            int gone = sim.State.Seats[0].OutTick;
            foreach (int start in new[] { 0, gone - 3, gone, gone + 7, snapshots.Count - 4 })
            {
                MatchSim resumed = MatchSim.FromSnapshot(snapshots[start], sim.Config);
                for (int tick = start + 1; tick < snapshots.Count; tick++)
                {
                    resumed.Step(new InputFrame?[2]);
                    if (!Snapshots.Same(resumed.Snapshot(), snapshots[tick]))
                    {
                        Assert.Fail("from tick " + start + " diverged at tick " + tick);
                        return;
                    }
                }

                Assert.That(resumed.IsOver(), Is.True, "from tick " + start + " it ends as the match did");
            }
        }

        /// <summary>
        /// Two seats on the flat deck, her sinking over 2 s past a whole cold meter: seat 0
        /// swims, out by the cold a meter in; seat 1 stands on deck. lastStanding plays the
        /// battle royale's end, the reference's.
        /// </summary>
        private static MatchSim Duel(bool lastStanding)
        {
            double over = TestData.Rules().ColdMeter + 2.0;
            MatchConfig config = TestData.ConfigOver(
                2, TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { over, 0.0, 0.0, 0.0 } }));
            config.LastStanding = lastStanding;
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 10.0));
            return sim;
        }
    }
}
