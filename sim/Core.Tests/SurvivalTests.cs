using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_survival.gd: the tests of it that ask the
    /// match's data alone. Survival (#60): a second goal beside the battle royale.
    /// The data hash is the sim's own (MatchConfig.DataHash): the text it hashes is not the
    /// Godot walk's, so the hash pinned here is the sim's, taken again whenever the default
    /// match's data moves, as the Godot suite takes its own again.
    /// Left out until MatchSim, MatchRunner and the replay's log are ported (#11):
    /// test_a_replay_refuses_a_log_recorded_under_the_other_goal,
    /// test_the_same_seed_plays_the_same_until_the_battle_royale_ends,
    /// test_a_lone_seat_plays_on_until_her_sinking_is_over,
    /// test_a_lone_seat_going_out_sooner_ends_it_then,
    /// test_seats_out_on_the_same_tick_share_places_and_end_it and
    /// test_a_survival_match_continues_exactly_from_its_snapshot.
    /// </summary>
    public class SurvivalTests
    {
        /// <summary>The default match's data hash, as the sim describes her data.</summary>
        private const string BattleRoyaleHash = "384faf457647cb0e63750f20e1392ee224fd50109101c90f5124a499a5c5a26d";

        [Test]
        public void TheDataCarriesTheGoalOntoTheMatch()
        {
            MatchConfig royale = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            MatchConfig survival = MatchConfig.FromRules(TestData.MatchRules("survival"), 1701);
            Assert.That(royale.Goal, Is.EqualTo(MatchRules.MatchGoal.LastStanding), "the default stays the battle royale");
            Assert.That(survival.Goal, Is.EqualTo(MatchRules.MatchGoal.Survival));
        }

        [Test]
        public void TheBattleRoyaleHashIsUnchanged()
        {
            Assert.That(MatchConfig.FromRules(TestData.MatchRules(), 1701).DataHash(), Is.EqualTo(BattleRoyaleHash));
        }
    }
}
