using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>Ported from the Godot tests/unit/core/test_elimination.gd, test for test.</summary>
    public class EliminationTests
    {
        /// <summary>Just past the starboard edge of the flat deck: nothing underneath.</summary>
        private const double OverboardZ = 4.5;

        private static void Overboard(MatchSim sim, int seat, double x)
        {
            Sims.Place(sim, seat, new Vec3(x, 0.0, OverboardZ));
        }

        /// <summary>Steps until a seat is out; returns every exit and verdict on the way.</summary>
        private static List<SimEvent> UntilOut(MatchSim sim, int seat)
        {
            List<SimEvent> events = new List<SimEvent>();
            int ticks = Sims.ToTheCold();
            for (int tick = 0; tick < ticks; tick++)
            {
                events.AddRange(Exits(Sims.Step(sim)));
                if (sim.State.Seats[seat].IsOut())
                {
                    break;
                }
            }

            Assert.That(sim.State.Seats[seat].IsOut(), Is.True, "seat " + seat + " went out");
            return events;
        }

        /// <summary>Events without the falls: the seats out and the verdict.</summary>
        private static List<SimEvent> Exits(List<SimEvent> events)
        {
            return events.FindAll(
                simEvent => simEvent.Kind == SimEvent.EventKind.SeatOut || simEvent.Kind == SimEvent.EventKind.MatchEnded);
        }

        private static double[] Row(double at, double sink, double trim, double heel)
        {
            return new[] { at, sink, trim, heel };
        }

        [Test]
        public void StandingAsTheDeckFloodsEndsInTheCold()
        {
            SinkScenario flooding = TestData.ScenarioOf(new[] { Row(0.0, 0.0, 0.0, 0.0), Row(30.0, 2.0, 10.0, 0.0) });
            MatchSim sim = Sims.Sim(2, flooding);
            BrawlRules rules = sim.Config.Rules;
            Vec3 atTheBow = new Vec3(14.0, 0.0, 0.0);
            Sims.Place(sim, 0, atTheBow);
            Sims.Place(sim, 1, new Vec3(-14.0, 0.0, 0.0));
            int deepFrom = -1;
            for (int tick = 0; tick < 30 * Ticks.Rate; tick++)
            {
                ShipPose pose = sim.Schedule.PoseAt(tick);
                if (pose.WaterHeight(atTheBow) - atTheBow.Y >= rules.WadeDepth)
                {
                    deepFrom = tick;
                    break;
                }
            }

            Assert.That(deepFrom, Is.GreaterThan(0));
            Sims.Step(sim, deepFrom);
            PlayerState bow = sim.State.Seats[0];
            Assert.That(bow.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "wading until the water is wade_depth deep");
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(bow.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "swimming the tick it is");
            Assert.That(events[0].Kind, Is.EqualTo(SimEvent.EventKind.EnteredWater));
            Assert.That(events[0].Seat, Is.EqualTo(0));
            events = UntilOut(sim, 0);
            Assert.That(bow.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            Assert.That(
                bow.OutTick - deepFrom, Is.EqualTo(Ticks.FromSeconds(rules.ColdMeter)).Within(1), "a meter of cold later");
            Assert.That(bow.Place, Is.EqualTo(2));
            Assert.That(sim.State.Seats[1].IsOut(), Is.False, "the stern is still dry");
            Assert.That(events[0].Kind, Is.EqualTo(SimEvent.EventKind.SeatOut));
            Assert.That(new[] { events[0].Seat, events[0].Place, events[0].Credit }, Is.EqualTo(new[] { 0, 2, -1 }));
        }

        /// <summary>
        /// The last one dry wins the tick it is left alone (Rust ADR 0107), placed first then;
        /// play goes on until her sinking is over, and tells no more of the match.
        /// </summary>
        [Test]
        public void LastOneDryWinsAsItIsLeftAlone()
        {
            MatchSim sim = Sims.Sim(3);
            Sims.Place(sim, 0, Vec3.Zero);
            Sims.Place(sim, 2, new Vec3(-8.0, 0.0, 0.0));
            Overboard(sim, 1, 6.0);
            List<SimEvent> events = UntilOut(sim, 1);
            Assert.That(sim.State.Seats[1].Place, Is.EqualTo(3));
            Assert.That(sim.State.Phase, Is.EqualTo(MatchState.MatchPhase.Live));
            Assert.That(sim.State.Winner(), Is.EqualTo(-1), "not won while two are in");
            Overboard(sim, 2, -8.0);
            events.AddRange(UntilOut(sim, 2));
            Assert.That(sim.State.Seats[2].Place, Is.EqualTo(2));
            Assert.That(sim.State.Winner(), Is.EqualTo(0), "won as it is left alone");
            Assert.That(sim.State.Seats[0].Place, Is.EqualTo(1), "placed first then");
            Assert.That(sim.IsDecided(), Is.True);
            SimEvent last = events[events.Count - 1];
            Assert.That(last.Kind, Is.EqualTo(SimEvent.EventKind.MatchEnded));
            Assert.That(new[] { last.Seat, last.Tick }, Is.EqualTo(new[] { 0, sim.State.Seats[2].OutTick }), "on the tick");
            Assert.That(sim.State.Phase, Is.EqualTo(MatchState.MatchPhase.Live), "and play goes on");
            sim.State.Tick = sim.Schedule.EndTick() - 1;
            Assert.That(Exits(Sims.Step(sim, 2)), Is.Empty, "told once");
            Assert.That(sim.State.Phase, Is.EqualTo(MatchState.MatchPhase.Ended), "over at her end");
            Assert.That(sim.State.Winner(), Is.EqualTo(0));
            int endedAt = sim.State.Tick;
            Assert.That(Sims.Step(sim, 10), Is.Empty, "nothing happens after the end");
            Assert.That(sim.State.Tick, Is.EqualTo(endedAt));
        }

        [Test]
        public void SameTickExitsShareAPlace()
        {
            MatchSim sim = Sims.Sim(4);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0));
            Sims.Place(sim, 3, new Vec3(8.0, 0.0, 0.0));
            Overboard(sim, 1, -2.0);
            Overboard(sim, 2, 2.0);
            List<SimEvent> events = UntilOut(sim, 1);
            Assert.That(sim.State.Seats[2].IsOut(), Is.True);
            Assert.That(sim.State.Seats[1].OutTick, Is.EqualTo(sim.State.Seats[2].OutTick));
            Assert.That(sim.State.Seats[1].Place, Is.EqualTo(3));
            Assert.That(sim.State.Seats[2].Place, Is.EqualTo(3));
            Assert.That(events.Count, Is.EqualTo(2), "two exits, no verdict");
            Assert.That(sim.State.Phase, Is.EqualTo(MatchState.MatchPhase.Live));
        }

        [Test]
        public void ShoveCreditOutlastsTheStagger()
        {
            // Seat 0 shoves seat 1 toward the starboard edge, through the railing's gap, from
            // far enough that the stagger ends on the deck and the leftover slide carries it
            // over: still seat 0's kill.
            MatchSim sim = Sims.Sim(2);
            Vec2 gap = Sims.RailGap(TestData.Layout("flat_deck").Platforms[0].Area.End.Y);
            Sims.Place(sim, 0, new Vec3(gap.X, 0.0, 0.2), 90.0);
            Sims.Place(sim, 1, new Vec3(gap.X, 0.0, 1.3), -90.0);
            List<SimEvent> events = new List<SimEvent>();
            bool hit = false;
            bool staggerEndedOnDeck = false;
            int ticks = Sims.ToTheCold();
            for (int tick = 0; tick < ticks; tick++)
            {
                int buttons = tick == 0 ? InputFrame.Shove : 0;
                events.AddRange(Exits(Sims.Step(sim, Sims.Frame(0, Vec2.Zero, buttons))));
                PlayerState target = sim.State.Seats[1];
                hit = hit || target.IsStaggered();
                if (hit && !target.IsStaggered() && target.Body == PlayerState.PlayerBody.Grounded)
                {
                    staggerEndedOnDeck = true;
                }

                if (target.IsOut())
                {
                    break;
                }
            }

            Assert.That(hit, Is.True, "the shove landed");
            Assert.That(staggerEndedOnDeck, Is.True, "the stagger ran out before the edge");
            Assert.That(sim.State.Seats[1].IsOut(), Is.True, "and the slide carried it over");
            List<SimEvent> outs = Sims.Of(events, SimEvent.EventKind.SeatOut);
            Assert.That(new[] { outs[0].Seat, outs[0].Credit }, Is.EqualTo(new[] { 1, 0 }), "credited to the shover");
        }

        [Test]
        public void EveryoneOutTogetherIsADraw()
        {
            MatchSim sim = Sims.Sim(3);
            for (int seat = 0; seat < 3; seat++)
            {
                Overboard(sim, seat, -6.0 + (6.0 * seat));
            }

            List<SimEvent> events = UntilOut(sim, 0);
            for (int seat = 0; seat < 3; seat++)
            {
                Assert.That(sim.State.Seats[seat].IsOut(), Is.True);
                Assert.That(sim.State.Seats[seat].Place, Is.EqualTo(1), "seat " + seat + " shares the top place");
            }

            Assert.That(sim.State.Phase, Is.EqualTo(MatchState.MatchPhase.Ended));
            Assert.That(sim.State.Winner(), Is.EqualTo(-1));
            SimEvent last = events[events.Count - 1];
            Assert.That(last.Kind, Is.EqualTo(SimEvent.EventKind.MatchEnded));
            Assert.That(last.Seat, Is.EqualTo(-1));
        }

        /// <summary>
        /// Seats all swimming in a sea that has closed over the flat deck, with so much cold
        /// left on their meters.
        /// </summary>
        private static MatchSim AfterThePlunge(params double[] colds)
        {
            SinkScenario sunk = TestData.ScenarioOf(new[] { Row(0.0, 5.0, 0.0, 0.0) });
            MatchSim sim = Sims.SimOver(colds.Length, sunk);
            for (int seat = 0; seat < colds.Length; seat++)
            {
                Sims.Swim(sim, seat, new Vec3(-9.0 + (3.0 * seat), 0.0, 0.0));
                sim.State.Seats[seat].Cold = colds[seat];
            }

            return sim;
        }

        private static int[] Places(MatchSim sim)
        {
            int[] places = new int[sim.State.Seats.Count];
            for (int seat = 0; seat < places.Length; seat++)
            {
                places[seat] = sim.State.Seats[seat].Place;
            }

            return places;
        }

        [Test]
        public void PlungeTiesRankByColdLeft()
        {
            MatchSim sim = AfterThePlunge(2.0, 3.0, 1.0, 2.0);
            List<SimEvent> events = Exits(Sims.Step(sim));
            Assert.That(Places(sim), Is.EqualTo(new[] { 2, 1, 4, 2 }), "most cold left first; equal meters share a place");
            Assert.That(sim.State.Phase, Is.EqualTo(MatchState.MatchPhase.Ended));
            Assert.That(sim.State.Winner(), Is.EqualTo(1));
            Assert.That(sim.State.Seats[1].IsOut(), Is.False, "the warmest is the last one in");
            foreach (int seat in new[] { 0, 2, 3 })
            {
                Assert.That(sim.State.Seats[seat].OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            }

            SimEvent last = events[events.Count - 1];
            Assert.That(last.Kind, Is.EqualTo(SimEvent.EventKind.MatchEnded));
            Assert.That(last.Seat, Is.EqualTo(1));
            MatchSim tied = AfterThePlunge(2.5, 1.0, 2.5);
            Sims.Step(tied);
            Assert.That(tied.State.Winner(), Is.EqualTo(-1), "the warmest tied: the sea wins");
            Assert.That(Places(tied), Is.EqualTo(new[] { 1, 3, 1 }));
        }

        [Test]
        public void OutCreditGoesToLastShoverWithinWindow()
        {
            BrawlRules rules = TestData.Rules();

            // Shoved through the railing's gap, the target swims until the cold takes it:
            // the shove put it there, so the shover is credited.
            MatchSim sim = Sims.Sim(3);
            Vec2 gap = Sims.RailGap(TestData.Layout("flat_deck").Platforms[0].Area.End.Y);
            Sims.Place(sim, 0, new Vec3(gap.X, 0.0, 2.6), 90.0);
            Sims.Place(sim, 1, new Vec3(gap.X, 0.0, 3.4), -90.0);
            Sims.Place(sim, 2, new Vec3(-10.0, 0.0, 0.0));
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Shove));
            Sims.Step(sim, Sims.Frame(0));
            List<SimEvent> events = UntilOut(sim, 1);
            Assert.That(new[] { events[0].Seat, events[0].Credit }, Is.EqualTo(new[] { 1, 0 }), "credited through the swim");

            // Falling overboard, sent by seat 1's shove: credited when it landed less than
            // credit_window before the fall in, not otherwise.
            foreach (int landedAt in new[] { 0, -Ticks.FromSeconds(rules.CreditWindow) })
            {
                MatchSim falling = Sims.Sim(2);
                Sims.Place(falling, 1, new Vec3(-10.0, 0.0, 0.0));
                Overboard(falling, 0, 6.0);
                PlayerState body = falling.State.Seats[0];
                body.Body = PlayerState.PlayerBody.Airborne;
                body.LastHitBy = 1;
                body.LastHitAt = landedAt;
                events = UntilOut(falling, 0);
                int credit = landedAt == 0 ? 1 : -1;
                Assert.That(
                    new[] { events[0].Seat, events[0].Credit }, Is.EqualTo(new[] { 0, credit }), "landed at tick " + landedAt);
            }
        }

        /// <summary>
        /// Seats out on one tick with as much cold left: the drier places higher, and alone at
        /// the top it has won, out as it is (#856).
        /// </summary>
        [Test]
        public void ATieOnTheColdGoesToTheDrierSeat()
        {
            MatchSim sim = AfterThePlunge(2.5, 1.0, 2.5);
            sim.State.Seats[0].WetTicks = 90;
            sim.State.Seats[2].WetTicks = 30;
            List<SimEvent> events = Exits(Sims.Step(sim));
            Assert.That(Places(sim), Is.EqualTo(new[] { 2, 3, 1 }));
            Assert.That(sim.State.Seats[2].IsOut(), Is.True, "the tied warmest all go out");
            Assert.That(sim.State.Winner(), Is.EqualTo(2), "the drier of them has won");
            SimEvent last = events[events.Count - 1];
            Assert.That(last.Kind, Is.EqualTo(SimEvent.EventKind.MatchEnded));
            Assert.That(last.Seat, Is.EqualTo(2));
            MatchStats stats = new MatchStats(3, 0);
            stats.Add(events);
            Assert.That(stats.Winner, Is.EqualTo(2));
            MatchSim again = MatchSim.FromSnapshot(sim.Snapshot(), sim.Config);
            Assert.That(again.State.Winner(), Is.EqualTo(2), "the snapshot keeps it");
        }

        /// <summary>As dry as each other too: the one that landed more shoves.</summary>
        [Test]
        public void ATieOnTheColdAndTheSwimGoesToTheShoves()
        {
            MatchSim sim = AfterThePlunge(2.5, 2.5);
            sim.State.Seats[0].Shoves = 4;
            sim.State.Seats[1].Shoves = 3;
            Sims.Step(sim);
            Assert.That(Places(sim), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(sim.State.Winner(), Is.EqualTo(0));
        }

        /// <summary>A seat's swum ticks are counted as the match goes.</summary>
        [Test]
        public void SwumTicksAreCounted()
        {
            MatchSim sim = Sims.Sim(2);
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, OverboardZ + 4.0));
            for (int tick = 0; tick < 10; tick++)
            {
                Sims.Step(sim);
            }

            Assert.That(sim.State.Seats[0].WetTicks, Is.EqualTo(10));
            Assert.That(sim.State.Seats[1].WetTicks, Is.EqualTo(0));
        }
    }
}
