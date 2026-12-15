using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_match_stats.gd: MatchStats reads the events
    /// and nothing else (D5): the results screen's numbers must be the same whether a sim is
    /// still around or not. The played match is the bots'.
    /// </summary>
    [Category("Matches")]
    public class MatchStatsTests
    {
        private const PlayerState.Cause Cold = PlayerState.Cause.Cold;

        [Test]
        public void KnockoutCreditUsesTheEventField()
        {
            // Seat 1 landed the last shove on seat 2, but the exit credits seat 0: the
            // credit is the sim's call, carried on the event, never re-derived here.
            MatchStats stats = new MatchStats(3, 0);
            stats.Add(
                new List<SimEvent>
                {
                    SimEvent.ShoveLanded(10, 0, 2), SimEvent.ShoveLanded(40, 1, 2), SimEvent.SeatOut(60, 2, 3, Cold, 0),
                });
            Assert.That(stats.Seats[0].Knockouts, Is.EqualTo(1), "credited where the event says");
            Assert.That(stats.Seats[1].Knockouts, Is.EqualTo(0), "a later shove is not a credit");
            stats.Add(new List<SimEvent> { SimEvent.SeatOut(90, 1, 2, Cold, -1) });
            Assert.That(stats.Seats[0].Knockouts, Is.EqualTo(1), "no credit, no knock-out");
            Assert.That(stats.Seats[1].Knockouts, Is.EqualTo(0));
            Assert.That(stats.Seats[2].Knockouts, Is.EqualTo(0));

            // End to end: a shove through the railing's gap, credited by the sim.
            MatchSim sim = Sims.Sim(2);
            Vec2 gap = Sims.RailGap(TestData.Layout("flat_deck").Platforms[0].Area.End.Y);
            Sims.Place(sim, 0, new Vec3(gap.X, 0.0, 0.2), 90.0);
            Sims.Place(sim, 1, new Vec3(gap.X, 0.0, 1.3), -90.0);
            MatchStats played = new MatchStats(2, 0);
            int ticks = Sims.ToTheCold();
            for (int tick = 0; tick < ticks; tick++)
            {
                int buttons = tick == 0 ? InputFrame.Shove : 0;
                played.Add(Sims.Step(sim, Sims.Frame(0, Vec2.Zero, buttons)));
                if (sim.IsOver())
                {
                    break;
                }
            }

            Assert.That(sim.State.Seats[1].IsOut(), Is.True, "the shove put seat 1 in the sea");
            Assert.That(played.Seats[0].Knockouts, Is.EqualTo(1));
            Assert.That(played.Seats[0].ShovesLanded, Is.EqualTo(1));
            Assert.That(played.Seats[1].Place, Is.EqualTo(2));
            Assert.That(
                new[] { played.Seats[0].Place, played.Winner },
                Is.EqualTo(new[] { 1, 0 }),
                "the last one in has won (Rust ADR 0107)");
        }

        [Test]
        public void OutByNamesTheShoveThatSentASeatOut()
        {
            MatchStats stats = new MatchStats(6, 0);
            Assert.That(stats.Seats[3].OutBy, Is.EqualTo(-1), "nobody, while dry");
            stats.Add(new List<SimEvent> { SimEvent.SeatOut(60, 3, 6, Cold, 5), SimEvent.SeatOut(90, 2, 5, Cold, -1) });
            Assert.That(stats.Seats[3].OutBy, Is.EqualTo(5), "the event's credit");
            Assert.That(stats.Seats[2].OutBy, Is.EqualTo(-1), "no credit, nobody");
        }

        [Test]
        public void OutCauseSaysHowASeatWentOut()
        {
            MatchStats stats = new MatchStats(3, 0);
            Assert.That(stats.Seats[1].OutCause, Is.EqualTo(PlayerState.Cause.None), "nothing, while dry");
            stats.Add(
                new List<SimEvent>
                {
                    SimEvent.SeatOut(60, 2, 3, Cold, -1), SimEvent.SeatOut(90, 1, 2, PlayerState.Cause.WithHer, -1),
                });
            Assert.That(stats.Seats[2].OutCause, Is.EqualTo(Cold), "the cold took it");
            Assert.That(stats.Seats[1].OutCause, Is.EqualTo(PlayerState.Cause.WithHer), "inside her as she went");
        }

        private static Dictionary<string, object> Line(
            int seat, int place, int dry, int landed, int knockouts, int outBy, PlayerState.Cause cause)
        {
            return new Dictionary<string, object>
            {
                { "seat", seat },
                { "place", place },
                { "dry_ticks", dry },
                { "shoves_landed", landed },
                { "knockouts", knockouts },
                { "out_by", outBy },
                { "out_cause", (int)cause },
            };
        }

        // Slow: the CI job with room for it (CLAUDE.md, Commands).
        [Test]
        [Category("Slow")]
        public void StatsComeFromEventsOnly()
        {
            // No sim at all: a three-seat match told only as events, the brawl starting
            // on tick 90.
            MatchStats told = new MatchStats(3, 90);
            told.Add(
                new List<SimEvent>
                {
                    SimEvent.ShoveLanded(100, 1, 2),
                    SimEvent.ShoveLanded(100, 1, 0),
                    SimEvent.ShoveLanded(130, 1, 2),
                    SimEvent.SeatOut(150, 2, 3, Cold, 1),
                });
            Assert.That(told.Ended, Is.False);
            Assert.That(told.Seats[1].DryTicks, Is.EqualTo(-1), "still dry, match running");
            Assert.That(told.Seats[1].Place, Is.EqualTo(0));
            told.Add(new List<SimEvent> { SimEvent.SeatOut(200, 0, 2, Cold, -1), SimEvent.MatchEnded(200, 1) });
            Assert.That(told.Ended, Is.True);
            Assert.That(told.Winner, Is.EqualTo(1));
            List<Dictionary<string, object>> lines = (List<Dictionary<string, object>>)told.ToDict()["seats"];
            List<Dictionary<string, object>> expected = new List<Dictionary<string, object>>
            {
                Line(0, 2, 110, 0, 0, -1, Cold),
                Line(1, 1, 110, 2, 1, -1, PlayerState.Cause.None),
                Line(2, 3, 60, 0, 0, 1, Cold),
            };
            Assert.That(lines.Count, Is.EqualTo(3));
            for (int index = 0; index < 3; index++)
            {
                Assert.That(
                    Snapshots.Differs(lines[index], expected[index]),
                    Is.EqualTo(""),
                    "a shove hitting two bodies on one tick counts once");
            }

            List<int> order = new List<int>();
            foreach (MatchStats.SeatStats line in told.Standings())
            {
                order.Add(line.Seat);
            }

            Assert.That(order, Is.EqualTo(new List<int> { 1, 0, 2 }), "standings run best place first");

            // A played match: the stats fed while it ran equal the stats rebuilt from its
            // events alone, they agree with the final snapshot, and the sim's live fields
            // can change under them without moving a number. Struck by the fast hit, so she is
            // gone, and the match over, within minutes.
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701, 6);
            config.Scenario = config.Scenario.Copy();
            config.Scenario.ExplicitHit = TestData.Hit("fast");
            MatchRunner runner = TestData.BotsOnly(config);
            MatchStats live = new MatchStats(6, runner.Sim.Config.CountdownTicks);
            List<SimEvent> events = new List<SimEvent>();
            while (!runner.IsOver())
            {
                List<SimEvent> stepped = runner.Step();
                live.Add(stepped);
                events.AddRange(stepped);
            }

            foreach (Dictionary<string, object> entry in Snapshots.Seats(runner.Snapshot))
            {
                MatchStats.SeatStats line = live.Seats[(int)entry["seat"]];
                Assert.That(line.Place, Is.EqualTo((int)entry["place"]), "seat " + line.Seat + "'s place");
                if (line.Seat == live.Winner)
                {
                    // Out or not after its win, it lasted to the win (Rust ADR 0107).
                    int dry = live.EndedTick - runner.Sim.Config.CountdownTicks;
                    Assert.That(line.DryTicks, Is.EqualTo(dry), "the winner's time dry");
                }
                else if ((bool)entry["out"])
                {
                    int dry = (int)entry["out_tick"] - runner.Sim.Config.CountdownTicks;
                    Assert.That(line.DryTicks, Is.EqualTo(dry), "seat " + line.Seat + "'s time dry");
                    Assert.That((int)line.OutCause, Is.EqualTo((int)entry["out_cause"]), "seat " + line.Seat + "'s way out");
                }
            }

            Assert.That(
                Sims.Of(events, SimEvent.EventKind.ShoveLanded).Count,
                Is.GreaterThan(0),
                "the golden match has shoves in it");
            foreach (PlayerState player in runner.Sim.State.Seats)
            {
                player.Place = 99;
                player.LastHitBy = 3;
                player.OutTick = 0;
            }

            MatchStats rebuilt = new MatchStats(6, runner.Sim.Config.CountdownTicks);
            rebuilt.Add(events);
            Assert.That(Snapshots.Differs(rebuilt.ToDict(), live.ToDict()), Is.EqualTo(""));
            Assert.That(rebuilt.Ended, Is.True);
            Assert.That(live.BestOf(new List<int> { 0, 1, 2, 3, 4, 5 }), Is.EqualTo(BestByHand(live)));
        }

        /// <summary>The best-placed seat by the rule BestOf states, worked out longhand.</summary>
        private static int BestByHand(MatchStats stats)
        {
            int best = 0;
            foreach (MatchStats.SeatStats line in stats.Seats)
            {
                MatchStats.SeatStats top = stats.Seats[best];
                if (line.Knockouts > top.Knockouts
                    || (line.Knockouts == top.Knockouts && line.ShovesLanded > top.ShovesLanded))
                {
                    best = line.Seat;
                }
            }

            return best;
        }
    }
}
