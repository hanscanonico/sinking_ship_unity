using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Data;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The six passive powers of the Rust game's ADR 0109, and Undertow's swim of its ADR 0142
    /// (its tests/powers.rs): every copy adds the whole of what one gives.
    /// </summary>
    public class PowersTests
    {
        private const int Shove = InputFrame.Shove;
        private const int Brace = InputFrame.Brace;
        private const int Grab = InputFrame.Grab;

        private static BonusKind SprintKind() => TestData.BonusKindNamed("sprint");

        private static BonusKind SlideTackle() => TestData.BonusKindNamed("slide_tackle");

        private static BonusKind BraceKick() => TestData.BonusKindNamed("brace_kick");

        private static BonusKind UndertowKind() => TestData.BonusKindNamed("undertow");

        private static BonusKind HeavyHands() => TestData.BonusKindNamed("heavy_hands");

        private static BonusKind Finder() => TestData.BonusKindNamed("finder");

        private static InputFrame Frame(int seat, Vec2 move, int buttons)
        {
            return Sims.Frame(seat, move, buttons);
        }

        private static InputFrame Idle(int seat)
        {
            return Frame(seat, Vec2.Zero, 0);
        }

        /// <summary>Seat 0 holds the listed kinds by index (a kind twice for two); calm unless a sinking is given.</summary>
        private static MatchSim Powered(
            List<BonusKind> kinds, List<int> held, int seats, ShipLayout? layout = null, SinkScenario? sinking = null)
        {
            BonusRules rules = TestData.BonusRulesOf(600.0, 45.0, 0.0, kinds);
            MatchSim made = Sims.BonusSim(rules, seats, layout ?? TestData.Layout("flat_deck"), sinking);
            made.State.Seats[0].Bonuses = held;
            return made;
        }

        /// <summary>How fast a seat moves, or will once its hit-stop ends.</summary>
        private static double Speed(MatchSim sim, int seat)
        {
            return Sims.Sent(sim.State.Seats[seat]).Length();
        }

        private static List<SimEvent> Step2(MatchSim sim, InputFrame first, InputFrame second, int ticks)
        {
            return Sims.Step(sim, Sims.Frames(first, second), ticks);
        }

        /// <summary>Up her deck, a unit vector in its plane.</summary>
        private static Vec2 Uphill(MatchSim sim)
        {
            Vec3 gravity = sim.Pose().ShipGravity(sim.Config.Rules.Gravity);
            return -new Vec2(gravity.X, gravity.Z).Normalized();
        }

        private static List<int> Copies(int kind, int count)
        {
            List<int> made = new List<int>();
            for (int index = 0; index < count; index++)
            {
                made.Add(kind);
            }

            return made;
        }

        private static List<BonusKind> Three(BonusKind kind)
        {
            return new List<BonusKind> { kind, kind, kind };
        }

        // The data.

        [Test]
        public void TheSixNewKindsLoadPlayAndComeAsOftenAsTheRest()
        {
            BrawlRules rules = TestData.Rules();
            foreach (BonusKind kind in new[] { SprintKind(), SlideTackle(), BraceKick(), UndertowKind(), HeavyHands(), Finder() })
            {
                Assert.That(kind.SetsARule(), Is.True, kind.Title + ": sets a rule");
                Assert.That(kind.Problems(rules), Is.Empty, kind.Title);
            }

            BonusRules shipped = RulesLoaders.ReadBonusRules(
                TestData.File("rules/bonuses.json"), "rules/bonuses.json", new DataFiles(TestData.Root));
            Assert.That(shipped.Kinds.Count, Is.EqualTo(11), "five kinds and six powers");
            Assert.That(shipped.Odds, Has.All.EqualTo(1.0), "all as likely");
            Assert.That(shipped.Problems(rules), Is.Empty);
        }

        [Test]
        public void APowerMovingTheWrongWayIsRefused()
        {
            BrawlRules rules = TestData.Rules();
            BonusKind slower = SprintKind().Copy();
            slower.PaceMult = 0.8;
            Assert.That(slower.Problems(rules), Is.Not.Empty, "a slower pace");
            BonusKind tackleFromRest = SlideTackle().Copy();
            tackleFromRest.TackleFrom = 0.0;
            Assert.That(tackleFromRest.Problems(rules), Is.Not.Empty, "a tackle from rest");
            BonusKind softer = HeavyHands().Copy();
            softer.ShoveMult = 0.5;
            Assert.That(softer.Problems(rules), Is.Not.Empty, "a softer shove");
            BonusKind weaker = BraceKick().Copy();
            weaker.KickMult = 0.9;
            Assert.That(weaker.Problems(rules), Is.Not.Empty, "a weaker kick");
            BonusKind slowerSwim = UndertowKind().Copy();
            slowerSwim.SwimPaceMult = 0.9;
            Assert.That(slowerSwim.Problems(rules), Is.Not.Empty, "a slower swim");
        }

        [Test]
        public void EveryCopyAddsTheWholeOfWhatOneGives()
        {
            BrawlRules rules = TestData.Rules();
            Assert.That(SeatRules.Of(rules, null, Three(SprintKind())).Pace, Is.EqualTo(1.0 + (3.0 * 0.35)).Within(1e-9), "three sprints");
            Assert.That(
                SeatRules.Of(rules, null, Three(SprintKind())).VaultSpeed,
                Is.EqualTo(rules.VaultSpeed + (rules.WalkSpeed * 3.0 * 0.35)).Within(1e-9),
                "a sprinter's own run never vaults it");
            Assert.That(SeatRules.Of(rules, null, Three(SlideTackle())).TackleShare, Is.EqualTo(2.25).Within(1e-9), "tackles");
            Assert.That(SeatRules.Of(rules, null, Three(SlideTackle())).TackleFrom, Is.EqualTo(6.0).Within(1e-9), "from one speed");
            Assert.That(SeatRules.Of(rules, null, Three(BraceKick())).Kick, Is.EqualTo(1.0 + (3.0 * 0.8)).Within(1e-9), "kicks");
            SeatRules undertows = SeatRules.Of(rules, null, Three(UndertowKind()));
            Assert.That(undertows.Undertow, Is.EqualTo(4.5).Within(1e-9), "undertows");
            Assert.That(undertows.SwimPace, Is.EqualTo(1.0 + (3.0 * 0.35)).Within(1e-9), "swims");
            Assert.That(undertows.Pace, Is.EqualTo(1.0).Within(1e-9), "walks as before");
            SeatRules heavy = SeatRules.Of(rules, null, Three(HeavyHands()));
            Assert.That(heavy.ShoveMult, Is.EqualTo(1.75).Within(1e-9), "heavy shoves");
            Assert.That(heavy.ShoveStagger, Is.EqualTo(0.75).Within(1e-9), "heavy staggers");
            Assert.That(heavy.KnocksLoose, Is.EqualTo(3));
            Assert.That(SeatRules.Of(rules, null, Three(Finder())).Finds, Is.EqualTo(3));
            SeatRules plain = SeatRules.Of(rules, null, null);
            Assert.That(plain.Pace, Is.EqualTo(1.0));
            Assert.That(plain.SwimPace, Is.EqualTo(1.0));
            Assert.That(plain.VaultSpeed, Is.EqualTo(rules.VaultSpeed));
            Assert.That(plain.Tackles(), Is.False);
        }

        // Sprint.

        /// <summary>Its speed each tick over a second's walk from rest.</summary>
        private static List<double> Walked(List<int> held)
        {
            MatchSim sim = Powered(new List<BonusKind> { SprintKind() }, held, 1);
            Sims.Place(sim, 0, new Vec3(-12.0, 0.0, 0.0), 0.0);
            List<double> speeds = new List<double>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                Sims.Step(sim, Frame(0, Vec2.Right, 0), 1);
                speeds.Add(Speed(sim, 0));
            }

            return speeds;
        }

        /// <summary>The first tick a run of speeds reaches its last.</summary>
        private static int Top(List<double> speeds)
        {
            double last = speeds[speeds.Count - 1];
            return speeds.FindIndex(speed => SimMath.Abs(speed - last) < 1e-9);
        }

        [Test]
        public void ASprinterWalksFasterAndReachesItsPaceAsSoon()
        {
            BrawlRules rules = TestData.Rules();
            List<double> plain = Walked(new List<int>());
            List<double> one = Walked(new List<int> { 0 });
            List<double> two = Walked(new List<int> { 0, 0 });
            Assert.That(plain[plain.Count - 1], Is.EqualTo(rules.WalkSpeed).Within(1e-9), "plain");
            Assert.That(one[one.Count - 1], Is.EqualTo(rules.WalkSpeed * 1.35).Within(1e-9), "one");
            Assert.That(two[two.Count - 1], Is.EqualTo(rules.WalkSpeed * 1.7).Within(1e-9), "two");
            Assert.That(Top(one), Is.EqualTo(Top(plain)), "as soon at its pace: the same turning");
            Assert.That(Top(two), Is.EqualTo(Top(plain)));
        }

        /// <summary>Its speed after a second's swim from rest, seat 0 holding the listed kinds.</summary>
        private static double Swum(List<BonusKind> kinds, List<int> held)
        {
            MatchSim sim = Powered(kinds, held, 1, Sims.LowDeck(0.5));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 8.0), 90.0);
            Sims.Step(sim, Frame(0, new Vec2(0.0, 1.0), 0), Ticks.Rate);
            Assert.That(sim.State.Seats[0].Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            return Speed(sim, 0);
        }

        [Test]
        public void ASprinterSwimsFaster()
        {
            BrawlRules rules = TestData.Rules();
            List<BonusKind> kinds = new List<BonusKind> { SprintKind() };
            Assert.That(Swum(kinds, new List<int>()), Is.EqualTo(rules.SwimSpeed).Within(1e-6), "plain");
            Assert.That(Swum(kinds, new List<int> { 0 }), Is.EqualTo(rules.SwimSpeed * 1.35).Within(1e-6), "sprinting");
        }

        /// <summary>A scramble (Rust ADR 0106) is a climb on hands and feet, not a walk.</summary>
        [Test]
        public void ASprinterScramblesAtTheScramblesPace()
        {
            double Climbed(List<int> held)
            {
                MatchSim sim = Powered(new List<BonusKind> { SprintKind() }, held, 1, null, Sims.Tilted(0.0, 45.0));
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 1.0), 0.0);
                Vec2 up = Uphill(sim);
                Sims.Step(sim, Frame(0, up, Grab), Ticks.Rate / 4);
                Vec3 from = sim.State.Seats[0].Pos;
                Sims.Step(sim, Frame(0, up, Grab), Ticks.Rate);
                Assert.That(sim.State.Seats[0].Scrambling, Is.True, "scrambling");
                Vec3 moved = sim.State.Seats[0].Pos - from;
                return new Vec2(moved.X, moved.Z).Dot(up);
            }

            double plain = Climbed(new List<int>());
            Assert.That(plain, Is.GreaterThan(0.2), "up the face");
            Assert.That(Climbed(Copies(0, 20)), Is.EqualTo(plain).Within(1e-9), "twenty sprints");
        }

        [Test]
        public void ASprinterRunsIntoARailingAndStaysAboard()
        {
            // Ten sprints: 22.5 m/s at the rail, three times what tips a body over it.
            MatchSim sim = Powered(new List<BonusKind> { SprintKind() }, Copies(0, 10), 1);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0), 90.0);
            List<SimEvent> events = Sims.Step(sim, Frame(0, new Vec2(0.0, 1.0), 0), Ticks.Rate);
            PlayerState player = sim.State.Seats[0];
            Assert.That(Sims.Of(events, SimEvent.EventKind.Vaulted), Is.Empty, "no vault");
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(player.Pos.Z, Is.LessThan(4.0), "inside the rail");
        }

        // Slide tackle.

        /// <summary>Seat 0 holding so many of [Sprint, Slide tackle] runs at seat 1 for a second.</summary>
        private static MatchSim RunAt(List<int> held, InputFrame target, double facingDeg, out List<SimEvent> events)
        {
            MatchSim sim = Powered(new List<BonusKind> { SprintKind(), SlideTackle() }, held, 2);
            Sims.Place(sim, 0, new Vec3(-6.0, 0.0, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(-2.0, 0.0, 0.0), facingDeg);
            events = Step2(sim, Frame(0, Vec2.Right, 0), target, Ticks.Rate);
            return sim;
        }

        [Test]
        public void ATackleAtASprintKnocksASeatOverAndSendsItOn()
        {
            MatchSim sim = RunAt(new List<int> { 0, 1 }, Idle(1), 0.0, out List<SimEvent> events);
            List<SimEvent> tackled = Sims.Of(events, SimEvent.EventKind.Tackled);
            Assert.That(tackled.Count, Is.EqualTo(1), "one tackle");
            Assert.That(tackled[0].Seat, Is.EqualTo(1), "of seat 1");
            Assert.That(tackled[0].Target, Is.EqualTo(0), "by seat 0");
            PlayerState pin = sim.State.Seats[1];
            Assert.That(pin.LastHitBy, Is.EqualTo(0), "the tackler's credit");
            Assert.That(pin.Pos.X, Is.GreaterThan(0.5), "sent on");
            Assert.That(Sims.Of(events, SimEvent.EventKind.Bowled), Is.Empty);
        }

        [Test]
        public void AWalkIsTooSlowToTackleAndASprintAloneTacklesNobody()
        {
            foreach (List<int> held in new[] { new List<int> { 1 }, new List<int> { 0 } })
            {
                MatchSim sim = RunAt(held, Idle(1), 0.0, out List<SimEvent> events);
                Assert.That(Sims.Of(events, SimEvent.EventKind.Tackled), Is.Empty, "no tackle holding " + held[0]);
                Assert.That(sim.State.Seats[1].LastHitBy, Is.EqualTo(-1), "no credit holding " + held[0]);
            }
        }

        [Test]
        public void AFrontBraceHoldsAgainstATackle()
        {
            MatchSim sim = RunAt(new List<int> { 0, 1 }, Frame(1, Vec2.Zero, Brace), 180.0, out List<SimEvent> events);
            Assert.That(Sims.Of(events, SimEvent.EventKind.Tackled), Is.Empty);
            Assert.That(sim.State.Seats[1].IsStaggered(), Is.False);
        }

        [Test]
        public void ASlideDownADeckTacklesTheSeatBelow()
        {
            // Heeled 25°, past the grip: a body sliding to starboard (+z) gathers speed.
            int Slide(List<int> held)
            {
                MatchSim sim = Powered(
                    new List<BonusKind> { SprintKind(), SlideTackle() }, held, 2, null, Sims.Tilted(0.0, 25.0));
                Sims.Place(sim, 0, new Vec3(-6.0, 0.0, -3.5), 90.0);
                Sims.Place(sim, 1, new Vec3(-6.0, 0.0, 3.0), 90.0);
                List<SimEvent> events = Step2(sim, Idle(0), Frame(1, Vec2.Zero, Brace), Ticks.Rate * 2);
                return Sims.Of(events, SimEvent.EventKind.Tackled).Count;
            }

            Assert.That(Slide(new List<int> { 1 }), Is.EqualTo(1), "a tackle down the deck");
            Assert.That(Slide(new List<int>()), Is.EqualTo(0), "none without the bonus");
        }

        // Brace kick.

        /// <summary>Taps a shove at seat 1 0.3 m beyond reach's start: seat 1's speed as it lands, and the kicks told.</summary>
        private static double Kicked(List<int> held, bool braced, SinkScenario? sinking, out int said)
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Powered(new List<BonusKind> { BraceKick() }, held, 2, null, sinking);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), 0.0);
            int heldDown = braced ? Brace : 0;
            List<SimEvent> events = Step2(sim, Frame(0, Vec2.Zero, Shove | heldDown), Idle(1), 1);
            events.AddRange(Step2(sim, Frame(0, Vec2.Zero, heldDown), Idle(1), Ticks.FromSeconds(rules.ShoveWindup)));
            said = Sims.Of(events, SimEvent.EventKind.Kicked).Count;
            return Speed(sim, 1);
        }

        [Test]
        public void AShoveWithBraceHeldIsAKick()
        {
            BrawlRules rules = TestData.Rules();
            double kick = Kicked(new List<int> { 0 }, true, null, out int said);
            Assert.That(kick, Is.EqualTo(rules.Knockback * 1.8).Within(1e-6), "one kick");
            Assert.That(said, Is.EqualTo(1), "told");
            double two = Kicked(new List<int> { 0, 0 }, true, null, out int _);
            Assert.That(two, Is.EqualTo(rules.Knockback * 2.6).Within(1e-6), "two kicks");
        }

        [Test]
        public void AShoveFromNoStanceIsAShove()
        {
            BrawlRules rules = TestData.Rules();
            double open = Kicked(new List<int> { 0 }, false, null, out int said);
            Assert.That(open, Is.EqualTo(rules.Knockback).Within(1e-6), "unbraced");
            Assert.That(said, Is.EqualTo(0));
            double plain = Kicked(new List<int>(), true, null, out int _);
            Assert.That(plain, Is.EqualTo(rules.Knockback).Within(1e-6), "braced, without the bonus");
        }

        /// <summary>Holding on by hands and feet is a stance braced too (Rust ADR 0106).</summary>
        [Test]
        public void AScrambleIsAStanceToKickFrom()
        {
            BrawlRules rules = TestData.Rules();
            foreach (List<int> held in new[] { new List<int> { 0 }, new List<int>() })
            {
                MatchSim sim = Powered(new List<BonusKind> { BraceKick() }, held, 2, null, Sims.Tilted(0.0, 45.0));
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 1.0), 0.0);
                Vec2 up = Uphill(sim);
                double facing = SimMath.RadToDeg(up.Angle());
                double gap = (rules.BodyRadius * 2.0) + 0.3;
                Vec3 above = new Vec3(-8.0 + (up.X * gap), 0.0, 1.0 + (up.Y * gap));
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 1.0), facing);
                Sims.Place(sim, 1, above, facing);
                Vec2 across = new Vec2(-up.Y, up.X);
                Step2(sim, Frame(0, up, Grab), Frame(1, across, Grab), 4);
                Assert.That(sim.State.Seats[0].Scrambling, Is.True, "scrambling");
                List<SimEvent> events = Step2(sim, Frame(0, up, Grab | Shove), Frame(1, across, Grab), 1);
                bool scrambled = true;
                for (int tick = 0; tick < Ticks.FromSeconds(rules.ShoveWindup + rules.ShoveActive); tick++)
                {
                    bool landed = Sims.Of(events, SimEvent.EventKind.ShoveLanded).Count != 0;
                    scrambled &= landed || sim.State.Seats[0].Scrambling;
                    events.AddRange(Step2(sim, Frame(0, up, Grab), Frame(1, across, Grab), 1));
                }

                Assert.That(scrambled, Is.True, held.Count + ": scrambling till the shove lands");
                Assert.That(Sims.Of(events, SimEvent.EventKind.ShoveLanded).Count, Is.EqualTo(1), "lands");
                Assert.That(
                    Sims.Of(events, SimEvent.EventKind.Kicked).Count, Is.EqualTo(held.Count), "a kick with the bonus");
            }
        }

        /// <summary>A seat hanging by a hold throws no shove (Rust ADR 0106), so no kick either.</summary>
        [Test]
        public void AHangingSeatKicksNobody()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Powered(new List<BonusKind> { BraceKick() }, new List<int> { 0 }, 2, null, Sims.Tilted(0.0, 45.0));
            Vec2 up = Uphill(sim);
            double facing = SimMath.RadToDeg(up.Angle());
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 1.0), facing);
            sim.State.Seats[0].Hang = 1;
            double gap = (rules.BodyRadius * 2.0) + 0.3;
            Sims.Place(sim, 1, new Vec3(-8.0 + (up.X * gap), 0.0, 1.0 + (up.Y * gap)), facing);
            List<SimEvent> events = Step2(sim, Frame(0, Vec2.Zero, Shove | Brace), Idle(1), 1);
            events.AddRange(Step2(sim, Frame(0, Vec2.Zero, Brace), Idle(1), 10));
            Assert.That(Sims.Of(events, SimEvent.EventKind.ShoveLanded), Is.Empty);
            Assert.That(Sims.Of(events, SimEvent.EventKind.Kicked), Is.Empty);
        }

        [Test]
        public void OnADeckThatPullsEveryShoveIsAKick()
        {
            // Trimmed 18°, past the grip: standing there is a stance braced against the slope.
            BrawlRules rules = TestData.Rules();
            double kick = Kicked(new List<int> { 0 }, false, Sims.Tilted(18.0, 0.0), out int said);
            Assert.That(kick, Is.GreaterThan(rules.Knockback * 1.5), "kicked");
            Assert.That(said, Is.EqualTo(1));
        }

        // Undertow.

        /// <summary>Seat 0 swims off the rail gap, shoving up at seat 1 at the deck's edge; two seconds.</summary>
        private static MatchSim Pull(List<int> held, double freeboard, out List<SimEvent> events)
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Powered(new List<BonusKind> { UndertowKind() }, held, 2, Sims.LowDeck(freeboard));
            Vec2 gap = Sims.RailGap(4.0);
            Sims.Swim(sim, 0, new Vec3(gap.X, 0.0, 4.0 + rules.BodyRadius + 0.05), -90.0);
            Sims.Place(sim, 1, new Vec3(gap.X, 0.0, 4.0 - rules.BodyRadius - 0.05), -90.0);
            events = Step2(sim, Frame(0, Vec2.Zero, Shove), Idle(1), 1);
            events.AddRange(Step2(sim, Idle(0), Idle(1), Ticks.Rate * 2));
            return sim;
        }

        [Test]
        public void ASwimmerPullsASeatOffTheEdgeIntoTheSea()
        {
            MatchSim sim = Pull(new List<int> { 0 }, 0.8, out List<SimEvent> events);
            List<SimEvent> pulled = Sims.Of(events, SimEvent.EventKind.PulledIn);
            Assert.That(pulled.Count, Is.EqualTo(1), "pulled");
            Assert.That(pulled[0].Seat, Is.EqualTo(1));
            Assert.That(pulled[0].Target, Is.EqualTo(0), "by seat 0");
            PlayerState pin = sim.State.Seats[1];
            Assert.That(pin.LastHitBy, Is.EqualTo(0));
            Assert.That(pin.Pos.Z, Is.GreaterThan(4.0), "off the edge");
            Assert.That(
                pin.Body,
                Is.EqualTo(PlayerState.PlayerBody.Swimming).Or.EqualTo(PlayerState.PlayerBody.Airborne),
                "in the sea");
        }

        [Test]
        public void WithoutUndertowASwimmerThrowsNoShove()
        {
            MatchSim sim = Pull(new List<int>(), 0.8, out List<SimEvent> events);
            Assert.That(Sims.Of(events, SimEvent.EventKind.ShoveLanded), Is.Empty);
            Assert.That(sim.State.Seats[1].Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
        }

        [Test]
        public void UndertowReachesNoHigherThanItsCopiesReach()
        {
            MatchSim one = Pull(new List<int> { 0 }, 2.0, out List<SimEvent> _);
            Assert.That(one.State.Seats[1].Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "one: too high");
            Pull(new List<int> { 0, 0 }, 2.0, out List<SimEvent> events);
            Assert.That(Sims.Of(events, SimEvent.EventKind.PulledIn).Count, Is.EqualTo(1), "two reach");
        }

        /// <summary>Undertow swims faster, on top of a sprint (Rust ADR 0142): kind 0 Undertow, kind 1 Sprint.</summary>
        [Test]
        public void AnUndertowHolderSwimsFasterOnTopOfASprint()
        {
            BrawlRules rules = TestData.Rules();
            List<BonusKind> kinds = new List<BonusKind> { UndertowKind(), SprintKind() };
            Assert.That(Swum(kinds, new List<int>()), Is.EqualTo(rules.SwimSpeed).Within(1e-6), "plain");
            Assert.That(Swum(kinds, new List<int> { 0 }), Is.EqualTo(rules.SwimSpeed * 1.35).Within(1e-6), "one");
            Assert.That(Swum(kinds, new List<int> { 0, 0 }), Is.EqualTo(rules.SwimSpeed * 1.7).Within(1e-6), "two");
            Assert.That(
                Swum(kinds, new List<int> { 0, 1 }),
                Is.EqualTo(rules.SwimSpeed * 1.35 * 1.35).Within(1e-6),
                "with a sprint");
        }

        [Test]
        public void AnUndertowHolderWalksAtThePlainPace()
        {
            MatchSim sim = Powered(new List<BonusKind> { UndertowKind() }, new List<int> { 0, 0 }, 1);
            Sims.Place(sim, 0, new Vec3(-12.0, 0.0, 0.0), 0.0);
            Sims.Step(sim, Frame(0, Vec2.Right, 0), Ticks.Rate);
            Assert.That(Speed(sim, 0), Is.EqualTo(TestData.Rules().WalkSpeed).Within(1e-9), "walked");
        }

        // Heavy hands.

        /// <summary>
        /// Seat 0 holding so many Heavy hands shoves seat 1, holding three Steadies that keep
        /// nothing held; loose is what the rules knock loose a shove. Seat 1's speed sent.
        /// </summary>
        private static MatchSim Shoved(List<int> held, int loose, out double sent)
        {
            BrawlRules rules = TestData.Rules();
            BonusKind onlyItsShare = TestData.Steady().Copy();
            onlyItsShare.KeepsHeld = 0;
            BonusRules bonusRules = TestData.BonusRulesOf(
                600.0, 45.0, 0.0, new List<BonusKind> { HeavyHands(), onlyItsShare });
            bonusRules.KnockedLoose = loose;
            MatchSim sim = Sims.BonusSim(bonusRules, 2, TestData.Layout("flat_deck"));
            sim.State.Seats[0].Bonuses = held;
            sim.State.Seats[1].Bonuses = new List<int> { 1, 1, 1 };
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), 0.0);
            Step2(sim, Frame(0, Vec2.Zero, Shove), Idle(1), 1);
            Step2(sim, Idle(0), Idle(1), Ticks.FromSeconds(rules.ShoveWindup));
            sent = Speed(sim, 1);
            return sim;
        }

        [Test]
        public void HeavyHandsShoveHarderStaggerLongerAndKnockMoreLoose()
        {
            BrawlRules rules = TestData.Rules();

            // Steady takes a quarter off what its holder is sent: three take three quarters.
            double share = 0.25;
            MatchSim plain = Shoved(new List<int>(), 0, out double plainSent);
            MatchSim one = Shoved(new List<int> { 0 }, 0, out double oneSent);
            MatchSim two = Shoved(new List<int> { 0, 0 }, 1, out double twoSent);
            Assert.That(plainSent, Is.EqualTo(rules.Knockback * share).Within(1e-6), "plain");
            Assert.That(oneSent, Is.EqualTo(rules.Knockback * 1.25 * share).Within(1e-6), "one");
            Assert.That(twoSent, Is.EqualTo(rules.Knockback * 1.5 * share).Within(1e-6), "two");
            Assert.That(plain.State.Seats[1].StaggerTicks, Is.EqualTo(Ticks.FromSeconds(rules.Stagger)));
            Assert.That(one.State.Seats[1].StaggerTicks, Is.EqualTo(Ticks.FromSeconds(rules.Stagger + 0.25)));
            Assert.That(two.State.Seats[1].StaggerTicks, Is.EqualTo(Ticks.FromSeconds(rules.Stagger + 0.5)));
            Assert.That(plain.State.Seats[1].Bonuses.Count, Is.EqualTo(3), "none loose");
            Assert.That(one.State.Seats[1].Bonuses.Count, Is.EqualTo(2), "one loose");
            Assert.That(two.State.Seats[1].Bonuses.Count, Is.EqualTo(0), "the rules' one and two more");
        }

        // Steady keeps held (Rust ADR 0139), against Heavy hands.

        /// <summary>Seat 0, with so many Heavy hands, shoves seat 1 holding so many Steadies and two Finders.</summary>
        private static int LeftAfter(int heavy, int steadies)
        {
            BrawlRules rules = TestData.Rules();
            BonusRules bonusRules = TestData.BonusRulesOf(
                600.0, 45.0, 0.0, new List<BonusKind> { HeavyHands(), TestData.Steady(), Finder() });
            bonusRules.KnockedLoose = 1;
            MatchSim sim = Sims.BonusSim(bonusRules, 2, TestData.Layout("flat_deck"));
            sim.State.Seats[0].Bonuses = Copies(0, heavy);
            List<int> held = Copies(1, steadies);
            held.AddRange(new[] { 2, 2 });
            sim.State.Seats[1].Bonuses = held;
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), 0.0);
            Step2(sim, Frame(0, Vec2.Zero, Shove), Idle(1), 1);
            Step2(sim, Idle(0), Idle(1), Ticks.FromSeconds(rules.ShoveWindup));
            Assert.That(sim.State.Seats[1].StaggerTicks, Is.GreaterThan(0), "the shove landed unbraced");
            return sim.State.Seats[1].Bonuses.Count;
        }

        [Test]
        public void EachSteadyKeepsOneAShoveWouldKnockLoose()
        {
            Assert.That(LeftAfter(0, 0), Is.EqualTo(1), "the rules knock one loose");
            Assert.That(LeftAfter(0, 1), Is.EqualTo(3), "one Steady keeps it");
            Assert.That(LeftAfter(1, 1), Is.EqualTo(2), "Heavy hands' one more gets through");
            Assert.That(LeftAfter(1, 2), Is.EqualTo(4), "two Steadies keep both");
            Assert.That(LeftAfter(2, 1), Is.EqualTo(1), "never more than a shove knocks loose");
        }

        [Test]
        public void SteadyCopiesAddUp()
        {
            SeatRules three = SeatRules.Of(TestData.Rules(), null, Three(TestData.Steady()));
            Assert.That(three.KeepsHeld, Is.EqualTo(3));
            Assert.That(TestData.Steady().SetsARule(), Is.True);
        }
    }
}
