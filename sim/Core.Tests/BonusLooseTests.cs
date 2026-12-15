using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Rust game's game/sim/tests/bonus_loose.rs. Loose bonuses (Rust ADR 0104,
    /// 0105): planned onto her open decks, knocked out of a seat's hands by a landed shove no brace
    /// took (Rust ADR 0116) and settling before it is taken (Rust ADR 0113), fewer by each Steady
    /// held (Rust ADR 0139), dropped by a seat going out, spilled by her sinking's events, afloat
    /// and taken by swimmers; every bonus held giving the whole of one.
    /// </summary>
    public class BonusLooseTests
    {
        /// <summary>The reference's rules with a shove knocking one bonus loose and a seat going out dropping all.</summary>
        private static BonusRules LooseRules()
        {
            BonusRules made = TestData.BonusRulesOf(600.0);
            made.KnockedLoose = 1;
            made.KnockFlight = 1.5;
            made.DropOnOut = true;
            return made;
        }

        private static InputFrame Grabbing(int seat)
        {
            return Sims.Frame(seat, Vec2.Zero, InputFrame.Grab);
        }

        private static InputFrame Idle(int seat)
        {
            return Sims.Frame(seat);
        }

        /// <summary>Where a seat waits well aft of the shove, out of reach of all it throws.</summary>
        private static Vec3 AftOfIt(int seat)
        {
            return new Vec3(-6.0, 0.0, -3.0 + (2.0 * seat));
        }

        /// <summary>
        /// Seat 0 at the deck's middle facing the bow shoves seat 1, a little beyond its reach's
        /// start and holding two of kind 0, then waits out the shove; in a match of so many seats,
        /// any past the two standing well aft.
        /// </summary>
        private static (MatchSim Sim, List<SimEvent> Events) ShovedHoldingTwo(BonusRules rules, int seats = 2)
        {
            double gap = (TestData.Rules().BodyRadius * 2.0) + 0.3;
            MatchSim sim = Sims.BonusSim(rules, seats);
            for (int seat = 2; seat < seats; seat++)
            {
                Sims.Place(sim, seat, AftOfIt(seat));
            }

            Sims.Place(sim, 0, Vec3.Zero);
            Sims.Place(sim, 1, new Vec3(gap, 0.0, 0.0), 180.0);
            sim.State.Seats[1].Bonuses = new List<int> { 0, 0 };
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Shove));
            events.AddRange(Sims.Step(sim, Idle(0), 8));
            return (sim, events);
        }

        [Test]
        public void ALandedShoveKnocksABonusLooseAlongIt()
        {
            (MatchSim sim, List<SimEvent> events) = ShovedHoldingTwo(LooseRules());
            Assert.That(sim.State.Seats[1].Bonuses, Is.EqualTo(new[] { 0 }), "one of its two knocked out");
            List<SimEvent> knocked = Sims.Of(events, SimEvent.EventKind.BonusKnockedLoose);
            Assert.That(knocked.Count, Is.EqualTo(1), "and says so");
            Assert.That(
                new[] { knocked[0].Seat, knocked[0].Credit, knocked[0].Bonus },
                Is.EqualTo(new[] { 1, 0, 0 }),
                "out of seat 1's hands by seat 0's shove");
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1), "lying loose");
            BonusState bonus = sim.State.Bonuses[0];
            Assert.That(bonus.Spot, Is.EqualTo(-1), "at no spot");
            Assert.That(bonus.Id, Is.GreaterThanOrEqualTo(0), "by an id of its own");
            Assert.That(bonus.Afloat, Is.False, "on her deck");
            Assert.That(bonus.Pos.X, Is.GreaterThan(TestData.Rules().BodyRadius * 2.0), "thrown on along the shove");
            Assert.That(bonus.Pos.Y, Is.EqualTo(0.0), "on the deck");

            // Whoever reaches it takes it, seat 0 here.
            Vec3 at = bonus.Pos;
            Sims.Step(sim, Idle(0), Ticks.Rate);
            Sims.Place(sim, 0, at - new Vec3(0.9, 0.0, 0.0));
            Sims.Place(sim, 1, new Vec3(-6.0, 0.0, 0.0));
            Sims.Step(sim, Idle(0));
            List<SimEvent> taking = Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0 }), "taken off the deck");
            Assert.That(Sims.Of(taking, SimEvent.EventKind.BonusTaken)[0].Spot, Is.EqualTo(-1));
            Assert.That(sim.State.Bonuses, Is.Empty);
        }

        /// <summary>
        /// Seat 0 shoves seat 1 as in ShovedHoldingTwo, seat 1 bracing to face it all the while;
        /// the shove charged so many seconds first (0 for a quick one).
        /// </summary>
        private static (MatchSim Sim, List<SimEvent> Events) BracedHoldingTwo(double chargeSeconds)
        {
            double gap = (TestData.Rules().BodyRadius * 2.0) + 0.3;
            MatchSim sim = Sims.BonusSim(LooseRules(), 2);
            Sims.Place(sim, 0, Vec3.Zero);
            Sims.Place(sim, 1, new Vec3(gap, 0.0, 0.0), 180.0);
            sim.State.Seats[1].Bonuses = new List<int> { 0, 0 };
            InputFrame shove = Sims.Frame(0, Vec2.Zero, InputFrame.Shove);
            InputFrame brace = Sims.Frame(1, Vec2.Zero, InputFrame.Brace);
            int holds = 1 + Ticks.FromSeconds(chargeSeconds);
            List<SimEvent> events = Sims.Step(sim, Sims.Frames(shove, brace), holds);
            events.AddRange(Sims.Step(sim, Sims.Frames(Idle(0), brace), 8));
            return (sim, events);
        }

        /// <summary>A shove met by a brace, the shoved seat facing it, knocks none of its bonuses loose (Rust ADR 0116).</summary>
        [Test]
        public void ABracedShoveKnocksNothingLoose()
        {
            (MatchSim sim, List<SimEvent> events) = BracedHoldingTwo(0.0);
            Assert.That(Sims.Of(events, SimEvent.EventKind.ShoveLanded), Is.Not.Empty, "the shove landed");
            Assert.That(sim.State.Seats[1].Bracing, Is.True, "on a brace");
            Assert.That(sim.State.Seats[1].Bonuses, Is.EqualTo(new[] { 0, 0 }), "both kept");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusKnockedLoose), Is.Empty);
            Assert.That(sim.State.Bonuses, Is.Empty);
        }

        /// <summary>A full charge breaks the brace (Rust ADR 0105's knock stands): one bonus comes loose.</summary>
        [Test]
        public void AFullChargeThroughABraceStillKnocksOneLoose()
        {
            (MatchSim sim, List<SimEvent> events) = BracedHoldingTwo(TestData.Rules().ChargeFull);
            Assert.That(sim.State.Seats[1].Bonuses, Is.EqualTo(new[] { 0 }), "one knocked out");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusKnockedLoose).Count, Is.EqualTo(1));
        }

        [Test]
        public void TheReferencesRulesKnockNothingLoose()
        {
            (MatchSim sim, List<SimEvent> events) = ShovedHoldingTwo(TestData.BonusRulesOf(600.0));
            Assert.That(sim.State.Seats[1].Bonuses, Is.EqualTo(new[] { 0, 0 }), "both kept");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusKnockedLoose), Is.Empty);
            Assert.That(sim.State.Bonuses, Is.Empty);
        }

        /// <summary>Which bonus a shove knocks loose is drawn from a stream of the shove's own, so a match replays it alike.</summary>
        [Test]
        public void TheBonusKnockedLooseIsDrawnAlikeEachTime()
        {
            List<BonusKind> kinds = new List<BonusKind> { TestData.DoubleLife(), TestData.PlainKind() };
            string Knocked()
            {
                BonusRules rules = TestData.BonusRulesOf(600.0, 45.0, 0.0, kinds);
                rules.KnockedLoose = 1;
                (MatchSim sim, List<SimEvent> _) = ShovedHoldingTwo(rules);
                return string.Join(",", sim.State.Seats[1].Bonuses) + " / " + sim.State.Bonuses[0].Kind;
            }

            string first = Knocked();
            Assert.That(Knocked(), Is.EqualTo(first), "seeded");
        }

        /// <summary>
        /// A seat going out drops every bonus it holds where it went out: afloat, for one the cold
        /// took in the sea, each for the taking.
        /// </summary>
        [Test]
        public void ASeatGoingOutDropsEveryBonusItHolds()
        {
            // A kind that keeps no seat in (Double life would), never planned.
            BonusRules rules = LooseRules();
            rules.Kinds.Add(TestData.PlainKind());
            rules.Odds = new[] { rules.Odds[0], 0.0 };
            MatchSim sim = Sims.BonusSim(rules, 2);
            Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0));
            sim.State.Seats[0].Bonuses = new List<int> { 1, 1 };
            sim.State.Seats[0].Cold = 0.1;
            List<SimEvent> events = Sims.Step(sim, Ticks.Rate);
            Assert.That(sim.State.Seats[0].IsOut(), Is.True, "the cold takes it");
            Assert.That(sim.State.Seats[0].Bonuses, Is.Empty, "its hands empty");
            List<SimEvent> dropped = Sims.Of(events, SimEvent.EventKind.BonusDropped);
            Assert.That(dropped.Count, Is.EqualTo(2), "one event a bonus");
            Assert.That(dropped.TrueForAll(simEvent => simEvent.Seat == 0 && simEvent.Bonus == 1), Is.True);
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(2), "both lying where it went out");
            foreach (BonusState bonus in sim.State.Bonuses)
            {
                Assert.That(bonus.Afloat, Is.True, "afloat in the sea");
                Assert.That(SimMath.Abs(bonus.Pos.Z - 6.0), Is.LessThan(1.0), bonus.Pos.ToString());
            }

            Assert.That(sim.State.Bonuses[0].Id, Is.Not.EqualTo(sim.State.Bonuses[1].Id), "each its own id");
        }

        /// <summary>A bonus afloat at a point of BelowDecks' sea, on her piece, with an id of the match's.</summary>
        private static void AfloatAt(MatchSim sim, Vec3 at)
        {
            double sea = sim.Pose().WaterHeight(at);
            sim.State.Bonuses.Add(BonusState.Loose(0, sim.State.NextBonusId(), 0, at.WithY(sea), true));
        }

        /// <summary>
        /// A swimmer takes a bonus afloat in reach, as a seat on its feet takes one on the deck;
        /// one at a spot it never takes swimming (BonusTakingTests).
        /// </summary>
        [Test]
        public void ASwimmerTakesABonusAfloat()
        {
            MatchSim sim = Sims.BonusSim(LooseRules(), 1);
            Vec3 at = new Vec3(0.0, 0.0, 6.0);
            AfloatAt(sim, at);
            Sims.Swim(sim, 0, at - new Vec3(0.9, 0.0, 0.0));
            List<SimEvent> events = Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0 }), "taken swimming");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusTaken).Count, Is.EqualTo(1));
            Assert.That(sim.State.Bonuses, Is.Empty);
        }

        /// <summary>A bonus afloat drifts off her at the rules' pace and is lost once adrift_at beyond her.</summary>
        [Test]
        public void ABonusAfloatDriftsOffAndIsLostFarFromHer()
        {
            BonusRules rules = LooseRules();
            rules.SeaDrift = 2.0;
            rules.AdriftAt = 10.0;
            MatchSim sim = Sims.BonusSim(rules, 1);
            Sims.Place(sim, 0, new Vec3(-10.0, 0.0, 0.0));
            AfloatAt(sim, new Vec3(0.0, 0.0, 6.0));
            Sims.Step(sim, Ticks.Rate);
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1), "afloat a second on");
            Assert.That(sim.State.Bonuses[0].Pos.Z, Is.GreaterThan(7.5), "two metres away from her");
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(10.0));
            Assert.That(sim.State.Bonuses, Is.Empty, "lost far off her");
            List<SimEvent> lost = Sims.Of(events, SimEvent.EventKind.BonusLost);
            Assert.That(lost.Count, Is.EqualTo(1));
            Assert.That(lost[0].Spot, Is.EqualTo(-1), "a loose one");
        }

        /// <summary>
        /// With deck_spots, a planned bonus may come to her open decks — her spawns — where a ship
        /// has no bonus spot at all.
        /// </summary>
        [Test]
        public void ABonusComesToHerOpenDeck()
        {
            MatchSim spotless = Sims.BonusSim(TestData.BonusRulesOf(1.0), 1, TestData.Layout("flat_deck"));
            List<SimEvent> none = Sims.Step(spotless, Ticks.FromSeconds(1.5));
            Assert.That(Sims.Of(none, SimEvent.EventKind.BonusCame), Is.Empty, "spots only: none comes");
            BonusRules on = TestData.BonusRulesOf(1.0);
            on.DeckSpots = true;
            MatchSim sim = Sims.BonusSim(on, 1, TestData.Layout("flat_deck"));
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(1.5));
            List<SimEvent> came = Sims.Of(events, SimEvent.EventKind.BonusCame);
            Assert.That(came.Count, Is.EqualTo(1), "on her open deck");
            Assert.That(came[0].Spot, Is.EqualTo(-1));
            BonusState bonus = sim.State.Bonuses[0];
            Assert.That(
                sim.Config.Ship.Spawns.Exists(spawn => spawn.DistanceTo(bonus.Pos) < 1e-9),
                Is.True,
                "at one of her spawns: " + bonus.Pos);
            Assert.That(bonus.Afloat, Is.False);
        }

        /// <summary>Late in her sinking, a planned bonus comes afloat alongside her while too few float there.</summary>
        [Test]
        public void LateOnABonusComesAfloatAlongsideHer()
        {
            BonusRules rules = TestData.BonusRulesOf(1.0, 1.0, 0.0);
            rules.SeaFrom = 0.0;
            rules.SeaLeast = 2;
            rules.SeaOff = 3.0;
            MatchSim sim = Sims.BonusSim(rules, 1);
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(3.5));
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusCame).Count, Is.EqualTo(3), "three planned");
            Assert.That(sim.State.Bonuses.FindAll(bonus => bonus.Afloat).Count, Is.EqualTo(2), "two afloat alongside her, the rules' least");
            Assert.That(sim.State.Bonuses.FindAll(bonus => bonus.Spot == 0).Count, Is.EqualTo(1), "and then the hold's spot");
        }

        /// <summary>
        /// Her hull parting spills bonuses round the cut, from a stream of their own: on the weak
        /// hull's pinned break, one for each parting at a certain chance, none at none, and the
        /// planned ones as they were.
        /// </summary>
        [Test]
        public void HerHullPartingSpillsBonusesRoundTheCut()
        {
            ShipLayout layout = TestData.Fleet().Layout("steamer_weak")!;
            SinkSchedule schedule = TestData.BreakingSchedule(layout);
            List<int> parted = new List<int>();
            foreach (SinkTimeline.Event timelineEvent in schedule.Timeline()!.Events)
            {
                if (timelineEvent.Kind == SinkTimeline.EventKind.Parted)
                {
                    parted.Add(schedule.PhysicsTick(timelineEvent.Seconds));
                }
            }

            Assert.That(parted, Is.Not.Empty, "she parts");
            BonusRules none = TestData.BonusRulesOf(1.0);
            BonusRules certain = TestData.BonusRulesOf(1.0);
            certain.SpillParted = 1.0;
            certain.SpillMost = 1;
            BonusPlan Plan(BonusRules rules) => BonusPlan.Drawn(rules, 7, 1.0, schedule.EndTick()).Spilled(rules, 7, schedule);
            Assert.That(Plan(none).Spills, Is.Empty, "no chance, no spill");
            BonusPlan spilled = Plan(certain);
            Assert.That(spilled.Spills.ConvertAll(spill => spill.Tick), Is.EqualTo(parted), "one at each parting");
            Assert.That(spilled.Ticks, Is.EqualTo(Plan(none).Ticks), "the plan's own draws alike");
            BonusPlan again = Plan(certain);
            Assert.That(
                again.Spills.ConvertAll(spill => spill.Tick + " " + spill.Kind + " " + spill.From),
                Is.EqualTo(spilled.Spills.ConvertAll(spill => spill.Tick + " " + spill.Kind + " " + spill.From)),
                "seeded");
        }

        /// <summary>A spill comes as its tick ends, loose where it falls (or lost off her), and says so.</summary>
        [Test]
        public void ASpillComesLooseOnItsTick()
        {
            BonusRules rules = TestData.BonusRulesOf(6000.0);
            rules.SpillParted = 1.0;
            rules.SpillMost = 3;
            MatchSim sim = MatchSim.Create(Sims.Breaking(1, rules));
            List<BonusPlan.Spill> spills = sim.Plan().Spills;
            Assert.That(spills, Is.Not.Empty, "her parting spills");
            int first = spills[0].Tick;
            Sims.Step(sim, first - sim.State.Tick);
            List<SimEvent> events = Sims.Step(sim, 1);
            List<SimEvent> came = Sims.Of(events, SimEvent.EventKind.BonusCame);
            List<SimEvent> lost = Sims.Of(events, SimEvent.EventKind.BonusLost);
            int due = spills.FindAll(spill => spill.Tick == first).Count;
            Assert.That(came.Count + lost.Count, Is.EqualTo(due), "each come or lost");
            Assert.That(came.TrueForAll(simEvent => simEvent.Spot == -1), Is.True, "loose");
            Assert.That(sim.State.Bonuses.FindAll(bonus => bonus.Spot == -1).Count, Is.EqualTo(came.Count), "lying loose");
        }

        /// <summary>
        /// Every bonus a seat holds gives the whole of what one gives (Rust ADR 0104): five High
        /// jumps give five times one's lift over the rules' jump, as the match plays it.
        /// </summary>
        [Test]
        public void AStackGivesTheWholeOfEach()
        {
            BonusKind high = TestData.PlainKind();
            high.JumpHeight = 1.5;
            BrawlRules rules = TestData.Rules();
            SeatRules one = SeatRules.Of(rules, null, new List<BonusKind> { high });
            SeatRules five = SeatRules.Of(rules, null, new List<BonusKind> { high, high, high, high, high });
            double lift = one.JumpHeight - rules.JumpHeight;
            Assert.That(five.JumpHeight, Is.EqualTo(rules.JumpHeight + (5.0 * lift)).Within(1e-9));
        }

        /// <summary>
        /// The loose rules with a bonus knocked loose settling a second before anyone takes it, and
        /// the seat it was knocked from and its shover waiting three (Rust ADR 0113).
        /// </summary>
        private static BonusRules SettlingRules()
        {
            BonusRules made = LooseRules();
            made.LooseSettle = 1.0;
            made.LoserWaits = 3.0;
            made.KnockerWaits = 3.0;
            return made;
        }

        /// <summary>Steps the match, nobody pressing anything, until its tick is a tick.</summary>
        private static void Until(MatchSim sim, int tick)
        {
            Assert.That(sim.State.Tick, Is.LessThanOrEqualTo(tick));
            Sims.Step(sim, Idle(0), tick - sim.State.Tick);
        }

        /// <summary>
        /// Whether a seat, set 0.9 m short of the bonus lying at a point and facing it, the others
        /// aft, takes it with a Grab press on the tick after next; the HUD's prompt said the same
        /// the tick before.
        /// </summary>
        private static bool TakesIt(MatchSim sim, int seat, Vec3 at)
        {
            for (int other = 0; other < sim.State.Seats.Count; other++)
            {
                if (other != seat)
                {
                    Sims.Place(sim, other, AftOfIt(other));
                }
            }

            Sims.Place(sim, seat, at - new Vec3(0.9, 0.0, 0.0));
            Sims.Step(sim, Idle(seat));
            GrabReach reach = new GrabReach(sim.Config.Ship, sim.Config.Rules, sim.Config.BonusRules);
            GrabReach.Pressed said = reach.WouldPress(sim.Snapshot(), seat, sim.Surfaces);
            List<SimEvent> events = Sims.Step(sim, Grabbing(seat));
            bool took = Sims.Of(events, SimEvent.EventKind.BonusTaken).Exists(simEvent => simEvent.Seat == seat);
            Assert.That(said.Aboard != -1, Is.EqualTo(took), "the prompt says what a press does");
            return took;
        }

        /// <summary>
        /// A bonus knocked loose lies loose_settle before anyone takes it (Rust ADR 0113): a third
        /// seat beside it presses for it in vain until then, and takes it the tick it settles.
        /// </summary>
        [Test]
        public void ABonusKnockedLooseSettlesBeforeAnyoneTakesIt()
        {
            (MatchSim sim, List<SimEvent> _) = ShovedHoldingTwo(SettlingRules(), 3);
            BonusState bonus = sim.State.Bonuses[0];
            Assert.That(bonus.Loosed, Is.GreaterThanOrEqualTo(0), "knocked loose on a tick");
            Assert.That(new[] { bonus.Loser, bonus.Knocker }, Is.EqualTo(new[] { 1, 0 }), "from seat 1, by seat 0");
            Vec3 at = bonus.Pos;
            int settled = bonus.Loosed + Ticks.FromSeconds(1.0);
            Until(sim, settled - 3);
            Assert.That(TakesIt(sim, 2, at), Is.False, "still settling");
            Until(sim, settled - 1);
            Assert.That(TakesIt(sim, 2, at), Is.True, "settled: anyone's");
            Assert.That(sim.State.Bonuses, Is.Empty);
        }

        /// <summary>
        /// The seat a bonus was knocked from and its shover wait loser_waits and knocker_waits
        /// before either takes it (Rust ADR 0113), so neither takes it straight back; then either may.
        /// </summary>
        [Test]
        public void TheTwoSeatsOfTheShoveWaitLongerForIt()
        {
            foreach (int seat in new[] { 0, 1 })
            {
                (MatchSim sim, List<SimEvent> _) = ShovedHoldingTwo(SettlingRules(), 3);
                BonusState bonus = sim.State.Bonuses[0];
                Vec3 at = bonus.Pos;
                int waited = bonus.Loosed + Ticks.FromSeconds(3.0);
                Until(sim, bonus.Loosed + Ticks.FromSeconds(2.0));
                Assert.That(TakesIt(sim, seat, at), Is.False, "seat " + seat + ": waiting");
                Until(sim, waited - 1);
                Assert.That(TakesIt(sim, seat, at), Is.True, "seat " + seat + ": waited");
            }
        }

        /// <summary>The loose rules without a settle let a bonus knocked loose be taken at once.</summary>
        [Test]
        public void WithoutASettleABonusKnockedLooseIsTakenAtOnce()
        {
            (MatchSim sim, List<SimEvent> _) = ShovedHoldingTwo(LooseRules(), 3);
            Assert.That(TakesIt(sim, 2, sim.State.Bonuses[0].Pos), Is.True, "taken at once");
        }

        /// <summary>
        /// Seat 0 shoves seat 1 on the flat deck, unbraced, with the rules knocking so many loose
        /// and seat 1 holding so many Steadys and two Plains: how many seat 1 has left.
        /// </summary>
        private static int LeftAfter(int loose, int steadys)
        {
            BrawlRules rules = TestData.Rules();
            BonusRules bonusRules = TestData.BonusRulesOf(
                600.0, 45.0, 0.0, new List<BonusKind> { TestData.Steady(), TestData.PlainKind() });
            bonusRules.KnockedLoose = loose;
            MatchSim sim = Sims.BonusSim(bonusRules, 2, TestData.Layout("flat_deck"));
            List<int> held = new List<int>();
            for (int count = 0; count < steadys; count++)
            {
                held.Add(0);
            }

            held.AddRange(new[] { 1, 1 });
            sim.State.Seats[1].Bonuses = held;
            Sims.Place(sim, 0, Vec3.Zero);
            Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0));
            Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, InputFrame.Shove), Idle(1)));
            Sims.Step(sim, Sims.Frames(Idle(0), Idle(1)), Ticks.FromSeconds(rules.ShoveWindup));
            Assert.That(sim.State.Seats[1].StaggerTicks, Is.GreaterThan(0), "the shove landed unbraced");
            return sim.State.Seats[1].Bonuses.Count;
        }

        /// <summary>
        /// Each Steady held keeps one bonus a shove would knock loose (Rust ADR 0139): the rules'
        /// one gets through none, two get through one, and two Steadys keep both.
        /// </summary>
        [Test]
        public void EachSteadyKeepsOneAShoveWouldKnockLoose()
        {
            Assert.That(LeftAfter(1, 0), Is.EqualTo(1), "the rules knock one loose");
            Assert.That(LeftAfter(1, 1), Is.EqualTo(3), "one Steady keeps it");
            Assert.That(LeftAfter(2, 1), Is.EqualTo(2), "the rules' second gets through");
            Assert.That(LeftAfter(2, 2), Is.EqualTo(4), "two Steadys keep both");
        }

        [Test]
        public void SteadysCopiesAddUp()
        {
            BonusKind steady = TestData.Steady();
            SeatRules three = SeatRules.Of(TestData.Rules(), null, new List<BonusKind> { steady, steady, steady });
            Assert.That(three.KeepsHeld, Is.EqualTo(3));
            Assert.That(steady.SetsARule(), Is.True);
        }
    }
}
