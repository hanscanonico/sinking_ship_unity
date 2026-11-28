using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_spectate.gd: SpectateOrder is the single
    /// picker of whose eyes the view is in (D13): it reads who is dry from the snapshot and
    /// who is doing best from MatchStats.
    /// </summary>
    public class SpectateTests
    {
        private const PlayerState.Cause Cold = PlayerState.Cause.Cold;
        private const int Local = 0;

        /// <summary>A snapshot of so many seats with some already in the sea.</summary>
        private static Dictionary<string, object> Snapshot(int seats, params int[] gone)
        {
            List<Dictionary<string, object>> entries = new List<Dictionary<string, object>>();
            for (int seat = 0; seat < seats; seat++)
            {
                entries.Add(
                    new Dictionary<string, object> { { "seat", seat }, { "out", System.Array.IndexOf(gone, seat) >= 0 } });
            }

            return new Dictionary<string, object> { { "seats", entries } };
        }

        [Test]
        public void SpectatesTheBestPlacedSurvivor()
        {
            MatchStats stats = new MatchStats(4, 0);
            SpectateOrder order = new SpectateOrder(Local, stats);
            Assert.That(order.Target(Snapshot(4)), Is.EqualTo(Local), "your own eyes while you are dry");

            // Seat 2 put the local seat out, and seat 3 has landed a shove: seat 2 leads.
            stats.Add(
                new List<SimEvent>
                {
                    SimEvent.ShoveLanded(10, 3, 1), SimEvent.ShoveLanded(20, 2, Local), SimEvent.SeatOut(30, Local, 4, Cold, 2),
                });
            Assert.That(order.Target(Snapshot(4, Local)), Is.EqualTo(2), "the knock-out leads");
            stats.Add(new List<SimEvent> { SimEvent.SeatOut(50, 2, 3, Cold, 3) });
            Assert.That(order.Target(Snapshot(4, Local, 2)), Is.EqualTo(3), "its eyes close: the next best");
            stats.Add(new List<SimEvent> { SimEvent.SeatOut(70, 3, 2, Cold, -1), SimEvent.MatchEnded(70, 1) });
            Assert.That(order.Target(Snapshot(4, Local, 2, 3)), Is.EqualTo(1), "the last one dry");
            Assert.That(order.Target(Snapshot(4, Local, 1, 2, 3)), Is.EqualTo(1), "held once nobody is dry");
        }

        [Test]
        public void CycleSkipsSeatsThatAreOut()
        {
            MatchStats stats = new MatchStats(5, 0);
            SpectateOrder order = new SpectateOrder(Local, stats);
            Dictionary<string, object> dry = Snapshot(5);
            order.Cycle(dry, 1);
            Assert.That(order.Target(dry), Is.EqualTo(Local), "no cycling away from your own eyes");
            Dictionary<string, object> twoOut = Snapshot(5, Local, 2);
            Assert.That(order.Target(twoOut), Is.EqualTo(1), "no stats yet: the lowest dry seat");
            order.Cycle(twoOut, 1);
            Assert.That(order.Target(twoOut), Is.EqualTo(3), "next skips seat 2");
            order.Cycle(twoOut, 1);
            order.Cycle(twoOut, 1);
            Assert.That(order.Target(twoOut), Is.EqualTo(1), "and wraps round past the local seat");
            order.Cycle(twoOut, -1);
            Assert.That(order.Target(twoOut), Is.EqualTo(4), "previous wraps the other way");
            Dictionary<string, object> fourOut = Snapshot(5, Local, 2, 4);
            Assert.That(order.Target(fourOut), Is.EqualTo(1), "the picked seat went out: back to the best");
            order.Cycle(fourOut, -1);
            Assert.That(order.Target(fourOut), Is.EqualTo(3));
        }

        [Test]
        public void AReplayCyclesEverySeatOutOrNot()
        {
            Assert.That(SpectateOrder.Every(0, 1, 5), Is.EqualTo(1));
            Assert.That(SpectateOrder.Every(4, 1, 5), Is.EqualTo(0), "round past the last");
            Assert.That(SpectateOrder.Every(0, -1, 5), Is.EqualTo(4), "and back round");
            Assert.That(SpectateOrder.Every(2, 1, 1), Is.EqualTo(0), "one seat only");
        }

        /// <summary>
        /// A watcher has no seat of its own (-1): it starts in the best-placed dry seat's eyes
        /// and keeps to them as the standings change, until that seat is out or Q / E moves it.
        /// </summary>
        [Test]
        public void AWatcherKeepsToTheSeatItIsIn()
        {
            MatchStats stats = new MatchStats(4, 0);
            SpectateOrder order = new SpectateOrder(-1, stats);
            Dictionary<string, object> dry = Snapshot(4);
            Assert.That(order.Target(dry), Is.EqualTo(0), "no stats yet: the lowest dry seat");
            stats.Add(new List<SimEvent> { SimEvent.ShoveLanded(10, 2, 1) });
            Assert.That(order.Target(dry), Is.EqualTo(0), "seat 2 leads now, but the view stays put");
            order.Cycle(dry, 1);
            Assert.That(order.Target(dry), Is.EqualTo(1), "every seat cycles: none is the watcher's own");
            order.Cycle(dry, -1);
            order.Cycle(dry, -1);
            Assert.That(order.Target(dry), Is.EqualTo(3), "and round the other way");
            stats.Add(new List<SimEvent> { SimEvent.SeatOut(30, 3, 4, Cold, 2) });
            Dictionary<string, object> threeOut = Snapshot(4, 3);
            Assert.That(order.Target(threeOut), Is.EqualTo(2), "its seat out: the best-placed survivor");
            stats.Add(new List<SimEvent> { SimEvent.ShoveLanded(40, 1, 0), SimEvent.ShoveLanded(41, 1, 0) });
            Assert.That(order.Target(threeOut), Is.EqualTo(2), "and it keeps to that one too");
        }
    }
}
