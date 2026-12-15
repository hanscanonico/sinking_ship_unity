using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_survival.gd, test for test. Survival (#60),
    /// the goal every match is played for since the battle royale went: everyone tries to stay
    /// in as long as possible while she sinks, so a lone seat left plays on until her sinking
    /// is over — EndTick() — or until it goes out; the places are still the order seats go out
    /// in. The battle royale's end is the reference's alone (MatchConfig.LastStanding), and is
    /// held here against survival's as the Godot test held the two goals.
    /// The data hash is the sim's own (MatchConfig.DataHash): the text it hashes is not the
    /// Godot walk's, so the hashes pinned here are the sim's, taken again whenever the default
    /// match's data moves, as the Godot suite takes its own again.
    /// </summary>
    public class SurvivalTests
    {
        /// <summary>
        /// The default match's data hash, as the sim describes her data: survival's, as it was
        /// before the battle royale went, so a replay recorded for survival then still plays.
        /// </summary>
        private const string DefaultHash = "6b76e169f50bd2197d99fdc4f1011f531c25003dac43970b03f0bca795a6180e";

        /// <summary>The battle royale's hash of the same data, before it went.</summary>
        private const string BattleRoyaleHash = "384faf457647cb0e63750f20e1392ee224fd50109101c90f5124a499a5c5a26d";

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
            Assert.That(reference.DataHash(), Is.EqualTo(BattleRoyaleHash), "the reference's end hashes as the battle royale did");
        }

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
                    // On its last tick, alike but for the place the battle royale gives its winner.
                    List<Dictionary<string, object>> won = Snapshots.Seats(royale.Snapshot());
                    won[1]["place"] = System.Convert.ChangeType(0, won[1]["place"].GetType());
                    Assert.That(
                        Snapshots.Same(
                            new Dictionary<string, object> { ["seats"] = Snapshots.Seats(survival.Snapshot()) },
                            new Dictionary<string, object> { ["seats"] = won }),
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
            Assert.That(survival.IsOver(), Is.False, "survival plays on with one seat left");
            Assert.That(survival.State.Seats[0].Place, Is.EqualTo(2));
        }

        [Test]
        public void ALoneSeatPlaysOnUntilHerSinkingIsOver()
        {
            MatchSim sim = Duel(false);
            int end = sim.Schedule.EndTick();
            List<SimEvent> events = new List<SimEvent>();
            while (!sim.IsOver() && sim.State.Tick <= end + 1)
            {
                events.AddRange(Sims.Step(sim));
            }

            Assert.That(sim.IsOver(), Is.True);
            List<SimEvent> ended = Sims.Of(events, SimEvent.EventKind.MatchEnded);
            Assert.That(ended.Count, Is.EqualTo(1), "the match ends once");
            if (ended.Count == 1)
            {
                Assert.That(ended[0].Tick, Is.EqualTo(end), "on the tick her sinking is over");
                Assert.That(ended[0].Seat, Is.EqualTo(1), "won by the seat still in");
            }

            Assert.That(sim.State.Winner(), Is.EqualTo(1));
            Assert.That(sim.State.Seats[1].Place, Is.EqualTo(1), "the last one in places first");
            Assert.That(sim.State.Seats[0].Place, Is.EqualTo(2));
        }

        [Test]
        public void ALoneSeatGoingOutSoonerEndsItThen()
        {
            MatchSim sim = Duel(false);
            Sims.Swim(sim, 1, new Vec3(0.0, 0.0, -10.0));
            sim.State.Seats[0].Cold = 1.0;
            List<SimEvent> events = new List<SimEvent>();
            while (!sim.IsOver() && sim.State.Tick <= sim.Schedule.EndTick())
            {
                events.AddRange(Sims.Step(sim));
            }

            List<SimEvent> ended = Sims.Of(events, SimEvent.EventKind.MatchEnded);
            Assert.That(ended.Count, Is.EqualTo(1));
            Assert.That(
                sim.State.Seats[1].OutTick, Is.LessThan(sim.Schedule.EndTick()), "the cold takes it first");
            if (ended.Count == 1)
            {
                Assert.That(ended[0].Tick, Is.EqualTo(sim.State.Seats[1].OutTick), "as the last seat goes out");
                Assert.That(ended[0].Seat, Is.EqualTo(-1), "with nobody left in");
            }

            Assert.That(sim.State.Seats[1].Place, Is.EqualTo(1), "the last one out places first");
            Assert.That(sim.State.Seats[0].Place, Is.EqualTo(2));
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
