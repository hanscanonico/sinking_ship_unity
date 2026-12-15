using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The watcher of the win as told (WinWatch), held to matches set wrong on purpose, as the
    /// Rust game's watcher is: what it must find, and that it finds nothing in a match left be.
    /// </summary>
    public class WinWatchTests
    {
        private static MatchRunner Runner(int seats)
        {
            MatchSim sim = Sims.Sim(seats);
            List<InputSource> sources = new List<InputSource>();
            for (int seat = 0; seat < seats; seat++)
            {
                sources.Add(new InputSource());
            }

            return new MatchRunner(sim, sources);
        }

        [Test]
        public void OneSeatLeftAndNotWonIsFound()
        {
            MatchRunner runner = Runner(2);
            WinWatch watch = new WinWatch();
            runner.Step();
            runner.Sim.State.Seats[0].Body = PlayerState.PlayerBody.Out;
            watch.Watch(runner);
            Assert.That(watch.Findings, Has.Count.EqualTo(1));
            Assert.That(watch.Findings[0], Does.Contain("one seat left of 2 and not won"));
        }

        [Test]
        public void AResultChangedAfterTheWinIsFound()
        {
            MatchRunner runner = Runner(2);
            WinWatch watch = new WinWatch();
            runner.Step();
            runner.Sim.State.Seats[0].Body = PlayerState.PlayerBody.Out;
            runner.Sim.State.Seats[0].Place = 2;
            runner.Sim.State.Seats[1].Place = 1;
            watch.Watch(runner);
            Assert.That(watch.WonAt, Is.EqualTo(runner.Tick() - 1));
            runner.Step();
            watch.Watch(runner);
            Assert.That(watch.Findings, Is.Empty, "played on, nothing changed");
            Assert.That(watch.PlayedOn, Is.True);
            runner.Sim.State.Seats[0].Place = 1;
            runner.Step();
            watch.Watch(runner);
            Assert.That(watch.Findings, Has.Some.Contains("seat 0 placed 2 at the win, now 1"));
            Assert.That(watch.Findings, Has.Some.Contains("won by seat 1"));
        }
    }
}
