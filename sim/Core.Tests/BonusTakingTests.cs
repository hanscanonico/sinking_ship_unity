using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_bonus_taking.gd, test for test. Taking a
    /// bonus (#307, #310): a Grab press takes a bonus in reach before any prop, as it takes a
    /// prop — on its feet on her decks, idle, neither staggered nor frozen, within grab reach
    /// beyond the body's edge and the bonus's, in front, at a height it reaches, no blocker
    /// between — but with the hands full too. It is used up at once: gone from the snapshot
    /// and one more among the seat's bonuses, beside any it had, until the seat is out — but
    /// none of a kind the seat has the most of already, which stays aboard.
    /// </summary>
    public class BonusTakingTests
    {
        private const int Grab = InputFrame.Grab;

        /// <summary>
        /// Where BelowDecks' hold has its spot, and a body standing aft of it, facing it, its
        /// edge well within grab reach of the bonus's.
        /// </summary>
        private static readonly Vec3 Spot = new Vec3(-9.5, -2.0, 0.0).Held();
        private static readonly Vec3 Beside = new Vec3(-10.4, -2.0, 0.0).Held();

        private static InputFrame Grabbing(int seat)
        {
            return Sims.Frame(seat, Vec2.Zero, Grab);
        }

        /// <summary>
        /// So many seats in BelowDecks' hold — a layout's when given — with a Double life lying
        /// at its spot and no plan to bring another, seat 0 beside it facing it.
        /// </summary>
        private static MatchSim WithABonus(int seats = 1, ShipLayout? layout = null)
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), seats, layout);
            Sims.BringAboard(sim, 0);
            Sims.Place(sim, 0, Beside, 0.0);
            return sim;
        }

        private static List<int> SeatBonuses(MatchSim sim, int seat)
        {
            return (List<int>)Snapshots.Seats(sim.Snapshot())[seat]["bonuses"];
        }

        private static List<Dictionary<string, object>> Aboard(MatchSim sim)
        {
            return (List<Dictionary<string, object>>)sim.Snapshot()["bonuses"];
        }

        [Test]
        public void AGrabPressTakesABonusInReach()
        {
            Assert.That(TestData.HoldSpot(0).Held(), Is.EqualTo(Spot), "the hold's spot");
            Assert.That(Sims.ByHoldSpot(0).Held(), Is.EqualTo(Beside), "and where a body takes its bonus");
            MatchSim sim = WithABonus();
            List<SimEvent> events = Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Bonuses, Is.Empty, "used up at once: no longer aboard");
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0 }), "the seat's bonus: a Double life");
            List<SimEvent> taken = Sims.Of(events, SimEvent.EventKind.BonusTaken);
            Assert.That(taken.Count, Is.EqualTo(1), "and says so");
            if (taken.Count == 1)
            {
                Assert.That(taken[0].Seat, Is.EqualTo(0));
                Assert.That(taken[0].Bonus, Is.EqualTo(0));
                Assert.That(taken[0].Spot, Is.EqualTo(0));
            }

            Assert.That(SeatBonuses(sim, 0), Is.EqualTo(new[] { 0 }), "the snapshot holds it");
            Assert.That(Aboard(sim), Is.Empty, "and the bonus gone");
        }

        [Test]
        public void AGrabNeedsTheBonusInReachInFrontAndAtHandHeight()
        {
            BrawlRules rules = TestData.Rules();
            double edge = rules.BodyRadius + TestData.DoubleLife().Radius + rules.GrabReach;
            double cone = rules.GrabConeDeg;
            Vec3[] places =
            {
                Spot - new Vec3(edge - 0.01, 0.0, 0.0),
                Spot - new Vec3(edge + 0.01, 0.0, 0.0),
                Spot - new Vec3(1.0, 0.0, 0.0),
                Spot - new Vec3(1.0, 0.0, 0.0),
                Spot - new Vec3(1.0, 0.0, 0.0),
                new Vec3(Spot.X - 0.8, 0.0, 0.0),
            };
            double[] facings = { 0.0, 0.0, 180.0, cone - 1.0, cone + 1.0, 0.0 };
            int[] takes = { 0, -1, -1, 0, -1, -1 };
            string[] cases =
            {
                "within grab_reach of both edges",
                "beyond it",
                "behind",
                "inside the cone",
                "outside it",
                "on the deck over it",
            };
            for (int index = 0; index < cases.Length; index++)
            {
                MatchSim sim = WithABonus();
                Sims.Place(sim, 0, places[index], facings[index]);
                Sims.Step(sim, Grabbing(0));
                int[] took = takes[index] != -1 ? new[] { takes[index] } : Array.Empty<int>();
                Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(took), cases[index]);
                Assert.That(sim.State.Bonuses.Count, Is.EqualTo(takes[index] == -1 ? 1 : 0), cases[index]);
            }
        }

        /// <summary>The hands may be full: a seat holding a ring takes a bonus in reach and keeps its ring.</summary>
        [Test]
        public void FullHandsTakeABonusAndKeepTheProp()
        {
            ShipProp ring = TestData.Lifebuoy(Spot + new Vec3(0.0, 0.0, 2.0));
            MatchSim sim = WithABonus(1, TestData.Crated(new List<ShipProp> { ring }, TestData.BelowDecks()));
            Sims.Hand(sim, 0, 0);
            List<SimEvent> events = Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0 }), "the bonus taken");
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(0), "the ring still in its hands");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropLetGo), Is.Empty, "never let go of");
            Sims.Step(sim, Sims.Frame(0));
            events = Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(-1), "with no bonus left, a press lets go");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropLetGo).Count, Is.EqualTo(1));
        }

        /// <summary>
        /// A bonus in reach comes before a prop in reach, even a nearer one: one press does
        /// what the trip down was for, and the next takes the prop.
        /// </summary>
        [Test]
        public void ABonusComesBeforeAProp()
        {
            ShipProp ring = TestData.Lifebuoy(Beside + new Vec3(0.75, 0.0, -0.2));
            MatchSim sim = WithABonus(1, TestData.Crated(new List<ShipProp> { ring }, TestData.BelowDecks()));
            List<SimEvent> events = Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0 }), "the bonus first");
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(-1), "the ring left lying");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropGrabbed), Is.Empty);
            Sims.Step(sim, Sims.Frame(0));
            Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(0), "then the ring");
        }

        /// <summary>
        /// Two seats pressing Grab at one bonus on one tick: the nearer takes it, the other
        /// nothing at all; of two as near, the lower seat.
        /// </summary>
        [Test]
        public void TheNearerBrawlerWinsATiedBonusThenTheLowerSeat()
        {
            MatchSim sim = WithABonus(2);
            Sims.Place(sim, 0, Spot - new Vec3(1.0, 0.0, 0.0), 0.0);
            Sims.Place(sim, 1, Spot + new Vec3(0.9, 0.0, 0.0), 180.0);
            List<SimEvent> events = Sims.Step(sim, Sims.Frames(Grabbing(0), Grabbing(1)));
            Assert.That(sim.State.Seats[0].Bonuses, Is.Empty, "the nearer one");
            Assert.That(sim.State.Seats[1].Bonuses, Is.EqualTo(new[] { 0 }), "the nearer one");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusTaken).Count, Is.EqualTo(1), "and only it");

            MatchSim even = WithABonus(2);
            Sims.Place(even, 0, Spot - new Vec3(1.0, 0.0, 0.0), 0.0);
            Sims.Place(even, 1, Spot + new Vec3(1.0, 0.0, 0.0), 180.0);
            Sims.Step(even, Sims.Frames(Grabbing(1), Grabbing(0)));
            Assert.That(even.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0 }), "the lower seat");
            Assert.That(even.State.Seats[1].Bonuses, Is.Empty, "the lower seat");
        }

        /// <summary>Taking a bonus is never a way out of a hit, a swim or a shove.</summary>
        [Test]
        public void NoBonusWhileStaggeredFrozenInTheAirSwimmingClimbingOrShoving()
        {
            string[] whats =
            {
                "staggered", "frozen", "in the air", "swimming", "climbing", "winding up", "recovering",
            };
            foreach (string what in whats)
            {
                MatchSim sim = WithABonus();
                PlayerState player = sim.State.Seats[0];
                switch (what)
                {
                    case "staggered":
                        player.StaggerTicks = 5;
                        break;
                    case "frozen":
                        player.Hitstop = 5;
                        break;
                    case "in the air":
                        player.Body = PlayerState.PlayerBody.Airborne;
                        break;
                    case "swimming":
                        player.Body = PlayerState.PlayerBody.Swimming;
                        break;
                    case "climbing":
                        player.Body = PlayerState.PlayerBody.Swimming;
                        player.ClimbLeft = 5;
                        break;
                    case "winding up":
                        player.Action = PlayerState.PlayerAction.Windup;
                        break;
                    case "recovering":
                        player.Action = PlayerState.PlayerAction.Recovery;
                        break;
                }

                Sims.Step(sim, Grabbing(0));
                Assert.That(sim.State.Seats[0].Bonuses, Is.Empty, what);
                Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1), what + ": still aboard");
            }
        }

        /// <summary>
        /// A bonus taken adds to those the seat has, replacing none: one of another kind beside
        /// them, and a second of a kind beside the first, kept in their kinds' order whatever
        /// order they were taken in — in the snapshot too.
        /// </summary>
        [Test]
        public void ABonusTakenAddsToThoseTheSeatHas()
        {
            List<BonusKind> kinds = new List<BonusKind> { TestData.DoubleLife(), TestData.PlainKind() };
            BonusRules rules = TestData.BonusRulesOf(600.0, 45.0, 0.0, 2, kinds);
            MatchSim sim = Sims.BonusSim(rules, 1, TestData.BelowDecks(2));
            Sims.BringAboard(sim, 0, 1);
            Sims.BringAboard(sim, 1, 0);
            Sims.Place(sim, 0, Beside, 0.0);
            sim.State.Seats[0].Bonuses = new List<int> { 0 };
            Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0, 1 }), "the other kind beside it");
            Sims.Place(sim, 0, Sims.ByHoldSpot(1), 0.0);
            Sims.Step(sim, Sims.Frame(0));
            Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0, 0, 1 }), "and a second Double life");
            Assert.That(SeatBonuses(sim, 0), Is.EqualTo(new[] { 0, 0, 1 }), "as the snapshot has them");
            Assert.That(sim.State.Bonuses, Is.Empty);
        }

        /// <summary>
        /// A seat takes any number of a kind: a press takes one more of a kind it has, however
        /// many it has — a third, and a tenth.
        /// </summary>
        [Test]
        public void ASeatTakesAnyNumberOfAKind()
        {
            foreach (int held in new[] { 2, 9 })
            {
                MatchSim sim = WithABonus();
                List<int> had = new List<int>(new int[held]);
                sim.State.Seats[0].Bonuses = new List<int>(had);
                List<SimEvent> events = Sims.Step(sim, Grabbing(0));
                had.Add(0);
                Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(had), held + " Double lives, and one more");
                Assert.That(sim.State.Bonuses, Is.Empty, "taken: none left aboard");
                Assert.That(Sims.Of(events, SimEvent.EventKind.BonusTaken).Count, Is.EqualTo(1));
            }
        }

        /// <summary>Nothing of an out seat's plays on after it: its bonus goes with it.</summary>
        [Test]
        public void AnOutSeatLosesItsBonus()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), 2);
            Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0));
            PlayerState swimmer = sim.State.Seats[0];
            sim.Config.BonusRules!.Kinds.Add(TestData.PlainKind());
            List<double> odds = new List<double>(sim.Config.BonusRules.Odds) { 0.0 };
            sim.Config.BonusRules.Odds = odds.ToArray();
            swimmer.Bonuses = new List<int> { 1 };
            swimmer.Cold = 0.1;
            Sims.Step(sim, Ticks.Rate);
            Assert.That(swimmer.IsOut(), Is.True, "the cold takes it");
            Assert.That(swimmer.Bonuses, Is.Empty, "and its bonus with it");
            Assert.That(SeatBonuses(sim, 0), Is.Empty);
        }

        /// <summary>
        /// A bonus comes aboard as its tick ends, every press of that tick done: a press on the
        /// tick it comes takes none — no snapshot has shown it yet — and the next press takes
        /// it, as the snapshot that tick leaves shows it (D13).
        /// </summary>
        [Test]
        public void ABonusComesAsItsTickEnds()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(1.0));
            Sims.Place(sim, 0, Beside, 0.0);
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            List<SimEvent> events = Sims.Step(sim, Grabbing(0));
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusCame).Count, Is.EqualTo(1), "it came on that tick");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusTaken), Is.Empty, "the press on it took none");
            Assert.That(Aboard(sim).Count, Is.EqualTo(1), "the snapshot it leaves shows it");
            Sims.Step(sim, Sims.Frame(0));
            Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0 }), "and the next press takes it");
        }

        /// <summary>The spot a bonus was taken from is open again: a later planned bonus may come there.</summary>
        [Test]
        public void ATakenBonusSSpotOpensAgain()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(1.0, 2.0, 0.0, 2));
            Sims.Place(sim, 0, Beside, 0.0);
            Sims.Step(sim, Ticks.FromSeconds(1.5));
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1), "the first came");
            Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0 }), "and was taken");
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0), Ticks.FromSeconds(2.0));
            Assert.That(
                Sims.Of(events, SimEvent.EventKind.BonusCame).Count, Is.EqualTo(1), "the next comes to its spot");
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// The HUD's prompt asks GrabReach.WouldPress of the snapshot it draws, the one
        /// question the sim's press asks (D13): what it names — the bonus taken, the ring
        /// grabbed or the ring let go of — is what the next press does, wherever the seat
        /// stands and whatever it holds.
        /// </summary>
        [Test]
        public void TheReachQueryNamesWhatTheNextPressDoes()
        {
            BrawlRules rules = TestData.Rules();

            // where, facing, holding the ring, what a press does
            Vec3[] places =
            {
                Beside,
                Beside,
                Beside,
                Beside,
                TestData.HoldSpot(1) + new Vec3(0.9, 0.0, 0.3),
                Vec3.Zero,
            };
            double[] facings = { 0.0, 180.0, 0.0, 180.0, 180.0, 0.0 };
            bool[] holding = { false, false, true, true, false, false };
            string[] cases =
            {
                "takes the bonus in front, the ring behind",
                "grabs the ring in front, the bonus behind",
                "takes the bonus with the ring in its hands",
                "lets go of the ring, the bonus behind",
                "the other hold's",
                "on deck: nothing",
            };
            for (int index = 0; index < cases.Length; index++)
            {
                ShipProp ring = TestData.Lifebuoy(Beside - new Vec3(0.75, 0.0, 0.0));
                ShipLayout layout = TestData.Crated(new List<ShipProp> { ring }, TestData.BelowDecks(2));
                MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), 1, layout);
                Sims.BringAboard(sim, 0);
                Sims.BringAboard(sim, 1);
                Sims.Place(sim, 0, places[index], facings[index]);
                if (holding[index])
                {
                    Sims.Hand(sim, 0, 0);
                }

                Sims.Step(sim, Sims.Frame(0));
                List<Dictionary<string, object>> aboard = Aboard(sim);
                GrabReach reach = new GrabReach(layout, rules, sim.Config.BonusRules);
                GrabReach.Pressed said = reach.WouldPress(sim.Snapshot(), 0, sim.Surfaces);
                List<SimEvent> events = Sims.Step(sim, Grabbing(0));
                int spot = said.Aboard != -1 ? (int)aboard[said.Aboard]["spot"] : -1;
                Assert.That(
                    spot,
                    Is.EqualTo(Named(events, SimEvent.EventKind.BonusTaken, simEvent => simEvent.Spot)),
                    cases[index]);
                Assert.That(
                    said.LetGo,
                    Is.EqualTo(Named(events, SimEvent.EventKind.PropLetGo, simEvent => simEvent.Prop)),
                    cases[index]);
                Assert.That(
                    said.Prop,
                    Is.EqualTo(Named(events, SimEvent.EventKind.PropGrabbed, simEvent => simEvent.Prop)),
                    cases[index]);
            }
        }

        /// <summary>What events say of their one event of a kind: a field of it; -1 with none.</summary>
        private static int Named(List<SimEvent> events, SimEvent.EventKind kind, Func<SimEvent, int> field)
        {
            List<SimEvent> found = Sims.Of(events, kind);
            return found.Count != 0 ? field(found[0]) : -1;
        }
    }
}
