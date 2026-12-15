using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A session's tally (SessionTally, the Godot game's test_session_tally): points by place
    /// from the data's table, spread over the seats a match has, summed per seat name over a
    /// Play and the rematches after it, and started afresh by a new Play, the menu or another
    /// seat count.
    /// </summary>
    public class SessionTallyTests
    {
        private static readonly string[] Names = { "You", "Bot 1", "Bot 2", "Bot 3" };

        private static SessionPoints Table()
        {
            return SessionPoints.Load(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data"));
        }

        [Test]
        public void ThePointsTableIsDataAndValid()
        {
            SessionPoints points = Table();
            Assert.That(points.Problems(), Is.Empty);
            Assert.That(points.ByPlace, Is.EqualTo(new[] { 10, 7, 5, 4, 3, 2, 1, 0 }));
        }

        [Test]
        public void AFullMatchReadsTheTableStraight()
        {
            SessionPoints points = Table();
            List<int> full = new List<int>();
            for (int place = 1; place <= 8; place++)
            {
                full.Add(points.ForPlace(place, 8));
            }

            Assert.That(full, Is.EqualTo(new[] { 10, 7, 5, 4, 3, 2, 1, 0 }));
        }

        [Test]
        public void FewerSeatsSpreadOverTheTable()
        {
            SessionPoints points = Table();
            Assert.That(Row(points, 1), Is.EqualTo(new[] { 10 }), "alone, the win is the top");
            Assert.That(Row(points, 2), Is.EqualTo(new[] { 10, 0 }));
            Assert.That(Row(points, 4), Is.EqualTo(new[] { 10, 5, 2, 0 }));
            Assert.That(Row(points, 6), Is.EqualTo(new[] { 10, 7, 4, 3, 1, 0 }));
            Assert.That(points.ForPlace(0, 4), Is.EqualTo(0), "a seat never placed earns nothing");
        }

        [Test]
        public void ABadTableSaysSo()
        {
            Assert.That(new SessionPoints(new[] { 5, 7, 0 }).Problems(), Has.Count.EqualTo(1), "a worse place worth more");
            Assert.That(new SessionPoints(new[] { 3, -1 }).Problems(), Has.Count.EqualTo(1), "negative points");
            Assert.That(new SessionPoints(new int[0]).Problems(), Has.Count.EqualTo(1), "no places");
        }

        [Test]
        public void ThreeMatchesAddUpByName()
        {
            SessionTally tally = new SessionTally(Table());
            tally.Begin(4, false);
            tally.Count(Ended(0, 1, 2, 3), Names);
            tally.Begin(4, true);
            tally.Count(Ended(2, 0, 1, 3), Names);
            tally.Begin(4, true);
            tally.Count(Ended(0, 2, 3, 1), Names);
            Assert.That(tally.Matches, Is.EqualTo(3));

            // 4 seats: 10, 5, 2, 0 by place.
            Assert.That(Rows(tally), Is.EqualTo(new[] { "You 25 1", "Bot 2 17 2", "Bot 1 7 3", "Bot 3 2 4" }), "most points first");
        }

        [Test]
        public void LevelPointsShareARank()
        {
            SessionTally tally = new SessionTally(Table());
            tally.Begin(2, false);
            tally.Count(Ended(0, 1), Names);
            tally.Begin(2, true);
            tally.Count(Ended(1, 0), Names);
            Assert.That(Rows(tally), Is.EqualTo(new[] { "You 10 1", "Bot 1 10 1" }), "in the order first counted");
        }

        [Test]
        public void AMatchNotEndedCountsNothing()
        {
            SessionTally tally = new SessionTally(Table());
            tally.Begin(2, false);
            tally.Count(new MatchStats(2, 0), Names);
            Assert.That(tally.Matches, Is.EqualTo(0));
        }

        [Test]
        public void ANewPlayOrTheMenuStartsANewSession()
        {
            SessionTally tally = new SessionTally(Table());
            tally.Begin(4, false);
            tally.Count(Ended(0, 1, 2, 3), Names);
            tally.Begin(4, false);
            Assert.That(tally.Matches, Is.EqualTo(0), "a Play is a new session");
            Assert.That(tally.Standings(), Is.Empty);
            tally.Count(Ended(0, 1, 2, 3), Names);
            tally.Reset();
            Assert.That(tally.Matches, Is.EqualTo(0), "the menu ends it");
            Assert.That(tally.Standings(), Is.Empty);
        }

        [Test]
        public void AnotherSeatCountStartsANewSession()
        {
            SessionTally tally = new SessionTally(Table());
            tally.Begin(4, false);
            tally.Count(Ended(0, 1, 2, 3), Names);
            tally.Begin(2, true);
            Assert.That(tally.Matches, Is.EqualTo(0), "a rematch of other seats starts afresh");
            tally.Count(Ended(1, 0), Names);
            Assert.That(Rows(tally), Is.EqualTo(new[] { "Bot 1 10 1", "You 0 2" }));
            tally.Count(Ended(0, 1, 2, 3), Names);
            Assert.That(tally.Matches, Is.EqualTo(1), "a match of other seats counted is a new session too");
        }

        /// <summary>The out plate (MatchResults.OutDue): for the seat played, once it is out and only while the match goes on.</summary>
        [Test]
        public void TheOutPlateIsDueOnceTheSeatIsOutAndTheMatchGoesOn()
        {
            MatchStats stats = new MatchStats(4, 0);
            Assert.That(MatchResults.OutDue(stats, 0), Is.False, "still in");
            stats.Add(new List<SimEvent> { SimEvent.SeatOut(90, 0, 4, PlayerState.Cause.Cold, -1) });
            Assert.That(MatchResults.OutDue(stats, 0), Is.True, "out, the match going on");
            Assert.That(MatchResults.OutDue(stats, 1), Is.False, "another seat still in");
            Assert.That(MatchResults.OutDue(stats, -1), Is.False, "nobody played: a watcher's match");
            Assert.That(MatchResults.OutDue(null, 0), Is.False);
            stats.Add(new List<SimEvent> { SimEvent.SeatOut(95, 2, 3, PlayerState.Cause.Cold, -1), SimEvent.SeatOut(97, 3, 2, PlayerState.Cause.Cold, -1), SimEvent.MatchEnded(120, 1) });
            Assert.That(MatchResults.OutDue(stats, 0), Is.False, "the match over: the results' turn");
        }

        /// <summary>
        /// The win's plate (MatchResults.WinDue) and where a match stops here
        /// (MatchLoop.StopsAtItsResult): the tick one seat is left, the winner's seat gets the
        /// plate and plays on; any other seat, or a watcher, stops at the result (the Rust game's
        /// ADR 0107).
        /// </summary>
        [Test]
        public void TheWinnerPlaysOnAndEveryOtherSeatStopsAtTheResult()
        {
            MatchStats stats = new MatchStats(3, 0);
            stats.Add(new List<SimEvent> { SimEvent.SeatOut(90, 0, 3, PlayerState.Cause.Cold, -1) });
            foreach (int seat in new[] { -1, 0, 1, 2 })
            {
                Assert.That(MatchResults.WinDue(stats, seat), Is.False, "no result yet, seat " + seat);
                Assert.That(MatchLoop.StopsAtItsResult(stats, seat), Is.False, "nothing stops before the result, seat " + seat);
            }

            stats.Add(new List<SimEvent> { SimEvent.SeatOut(120, 2, 2, PlayerState.Cause.Cold, -1), SimEvent.MatchEnded(120, 1) });
            Assert.That(MatchResults.WinDue(stats, 1), Is.True, "the last one in has won");
            Assert.That(MatchLoop.StopsAtItsResult(stats, 1), Is.False, "and plays on");
            Assert.That(MatchResults.OutDue(stats, 0), Is.False, "the out plate gives way to the results");
            foreach (int seat in new[] { -1, 0, 2 })
            {
                Assert.That(MatchResults.WinDue(stats, seat), Is.False, "seat " + seat + " has not won");
                Assert.That(MatchLoop.StopsAtItsResult(stats, seat), Is.True, "seat " + seat + " stops at the result");
            }

            stats.Add(new List<SimEvent> { SimEvent.SeatOut(150, 1, 1, PlayerState.Cause.Cold, -1) });
            Assert.That(stats.Winner, Is.EqualTo(1), "the epilogue changes nothing");
            Assert.That(stats.Seats[1].Place, Is.EqualTo(1));
            Assert.That(stats.Seats[1].OutCause, Is.EqualTo(PlayerState.Cause.None), "still in at the result");
            Assert.That(MatchResults.WinDue(null, 1), Is.False);
        }

        private static int[] Row(SessionPoints points, int seats)
        {
            int[] row = new int[seats];
            for (int place = 1; place <= seats; place++)
            {
                row[place - 1] = points.ForPlace(place, seats);
            }

            return row;
        }

        /// <summary>Stats of a match ended with these seats placed 1st, 2nd, … in turn.</summary>
        private static MatchStats Ended(params int[] order)
        {
            MatchStats stats = new MatchStats(order.Length, 0);
            List<SimEvent> events = new List<SimEvent>();
            for (int at = order.Length - 1; at > 0; at--)
            {
                events.Add(SimEvent.SeatOut(90 + at, order[at], at + 1, PlayerState.Cause.Cold, -1));
            }

            events.Add(SimEvent.MatchEnded(120, order[0]));
            stats.Add(events);
            return stats;
        }

        private static string[] Rows(SessionTally tally)
        {
            List<string> rows = new List<string>();
            foreach (SessionTally.Line line in tally.Standings())
            {
                rows.Add(line.Name + " " + line.Points + " " + line.Rank);
            }

            return rows.ToArray();
        }
    }
}
