using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_seat_rules.gd, test for test. The rules as they stand for
    /// one seat (SeatRules, #309): the one place the sim, the bots and the HUD ask how high a
    /// seat jumps, the slopes it holds and stands on, how much of a shove it takes, how high
    /// and how fast it climbs out of the sea, and what the prop in its hands costs it. With
    /// empty hands the brawl rules' own; holding a prop, its kind's carry costs, the rest as
    /// before; with a bonus, what its kind gives (#316).
    /// </summary>
    public class SeatRulesTests
    {
        /// <summary>
        /// Brawl rules whose numbers here are none of brawl.json's, so that a seat's rules can
        /// only have come from these.
        /// </summary>
        private static BrawlRules Rules()
        {
            BrawlRules rules = TestData.Rules();
            rules.JumpHeight = 0.8;
            rules.GripAngleDeg = 12.0;
            rules.StandLimitDeg = 30.0;
            rules.ClimbReach = 0.5;
            rules.LadderSpeed = 2.0;
            return rules;
        }

        /// <summary>
        /// A kind a hand may hold that slows its holder to a walk, lets it brace and charge as
        /// said, and keeps it afloat at a rate of the open water's cold, or not at all for 0.
        /// </summary>
        private static PropKind Kind(double walk, bool brace, bool charge, double rate)
        {
            PropKind kind = new PropKind();
            kind.Holdable = true;
            kind.CarryWalk = walk;
            kind.CarryBrace = brace;
            kind.CarryCharge = charge;
            kind.Afloat = rate > 0.0;
            kind.SeaColdRate = rate > 0.0 ? rate : 0.5;
            return kind;
        }

        /// <summary>
        /// A kind of bonus that gives a jump of so many metres, takes a share of a shove's
        /// knockback, climbs out of the sea a reach and up a ladder so many times the rules'
        /// pace: none of the shipped kinds' numbers.
        /// </summary>
        private static BonusKind Gives(double jump, double share, double reach, double ladder)
        {
            BonusKind kind = TestData.PlainKind();
            kind.JumpHeight = jump;
            kind.KnockbackShare = share;
            kind.ClimbReach = reach;
            kind.LadderSpeedMult = ladder;
            return kind;
        }

        private static List<BonusKind> Held(params BonusKind[] kinds)
        {
            return new List<BonusKind>(kinds);
        }

        [Test]
        public void EmptyHandsPlayByTheSharedRules()
        {
            SeatRules seat = SeatRules.Of(Rules(), null);
            Assert.That(seat.JumpHeight, Is.EqualTo(0.8), "the rules' jump");
            Assert.That(seat.GripAngleDeg, Is.EqualTo(12.0), "the rules' grip angle");
            Assert.That(seat.StandLimitDeg, Is.EqualTo(30.0), "the rules' stand limit");
            Assert.That(seat.KnockbackShare, Is.EqualTo(1.0), "a shove's whole knockback");
            Assert.That(seat.ClimbReach, Is.EqualTo(0.5), "the rules' climb reach");
            Assert.That(seat.LadderSpeed, Is.EqualTo(2.0), "the rules' ladder speed");
            Assert.That(seat.WalkCap, Is.EqualTo(double.PositiveInfinity), "no cap on its walk");
            Assert.That(seat.MayBrace, Is.True, "it may brace");
            Assert.That(seat.MayCharge, Is.True, "it may charge");
            Assert.That(seat.SeaColdRate, Is.EqualTo(1.0), "the open water's cold");
        }

        [Test]
        public void AHeldPropCostsWhatItsKindSays()
        {
            BrawlRules rules = Rules();
            SeatRules ring = SeatRules.Of(rules, Kind(3.0, false, false, 0.25));
            Assert.That(ring.WalkCap, Is.EqualTo(3.0), "its kind's walk");
            Assert.That(ring.MayBrace, Is.False, "no brace");
            Assert.That(ring.MayCharge, Is.False, "no charge");
            Assert.That(ring.SeaColdRate, Is.EqualTo(0.25), "kept afloat, the cold slower");
            SeatRules other = SeatRules.Of(rules, Kind(2.5, true, true, 0.0));
            Assert.That(other.WalkCap, Is.EqualTo(2.5), "its kind's walk");
            Assert.That(other.MayBrace, Is.True, "a brace its kind allows");
            Assert.That(other.MayCharge, Is.True, "a charge its kind allows");
            Assert.That(other.SeaColdRate, Is.EqualTo(1.0), "not kept afloat: its sea_cold_rate counts for nothing");
            foreach (SeatRules seat in new[] { ring, other })
            {
                Assert.That(
                    new[]
                    {
                        seat.JumpHeight, seat.GripAngleDeg, seat.StandLimitDeg, seat.KnockbackShare, seat.ClimbReach,
                        seat.LadderSpeed,
                    },
                    Is.EqualTo(new[] { 0.8, 12.0, 30.0, 1.0, 0.5, 2.0 }),
                    "the rest as with empty hands");
            }
        }

        [Test]
        public void ASeatHoldingHerLifebuoyPaysItsCarryCosts()
        {
            PropKind lifebuoy = new PropKinds(TestData.Root).Named("lifebuoy")!;
            SeatRules seat = SeatRules.Of(TestData.Rules(), lifebuoy);
            Assert.That(seat.WalkCap, Is.EqualTo(lifebuoy.CarryWalk));
            Assert.That(seat.MayBrace, Is.False);
            Assert.That(seat.MayCharge, Is.False);
            Assert.That(seat.SeaColdRate, Is.EqualTo(lifebuoy.SeaColdRate));
            Assert.That(seat.SeaColdRate, Is.LessThan(1.0), "slower than the open water");
        }

        [Test]
        public void EachFurtherOneOfAKindGivesAShareOfTheOneBefore()
        {
            BrawlRules rules = Rules();
            BonusKind gives = Gives(1.4, 0.6, 1.1, 2.5);
            Assert.That(gives.StackShare, Is.EqualTo(0.5), "half, unless its data says otherwise");
            SeatRules two = SeatRules.Of(rules, null, Held(gives, gives));
            Assert.That(two.JumpHeight, Is.EqualTo(1.7).Within(1e-9), "0.8 m and 0.6 m more, 1.5 times");
            Assert.That(two.KnockbackShare, Is.EqualTo(0.4).Within(1e-9), "1 less 0.4, 1.5 times");
            Assert.That(two.ClimbReach, Is.EqualTo(1.4).Within(1e-9), "0.5 m and 0.6 m more, 1.5 times");
            Assert.That(two.LadderSpeed, Is.EqualTo(6.5).Within(1e-9), "2 m/s and 3 m/s more, 1.5 times");
            BonusKind footing = TestData.PlainKind();
            footing.GripAngleDeg = 16.0;
            footing.StandLimitDeg = 34.0;
            SeatRules both = SeatRules.Of(rules, null, Held(gives, footing, footing));
            Assert.That(both.JumpHeight, Is.EqualTo(1.4).Within(1e-9), "one jump's");
            Assert.That(both.GripAngleDeg, Is.EqualTo(18.0).Within(1e-9), "12° and 4° more, 1.5 times");
            Assert.That(both.StandLimitDeg, Is.EqualTo(36.0).Within(1e-9), "30° and 4° more, 1.5 times");
            BonusKind whole = Gives(1.4, 1.0, 0.0, 1.0);
            whole.StackShare = 1.0;
            SeatRules thrice = SeatRules.Of(rules, null, Held(whole, whole, whole));
            Assert.That(thrice.JumpHeight, Is.EqualTo(2.6).Within(1e-9), "the whole of it each time: 0.6 m thrice");
        }

        [Test]
        public void EveryFurtherOneGivesMoreAndNonePassesTheFurthest()
        {
            BrawlRules rules = Rules();
            BonusKind gives = Gives(1.4, 0.6, 1.1, 2.5);
            SeatRules most = SeatRules.AtMost(rules, Held(gives, gives, TestData.PlainKind()));
            Assert.That(most.JumpHeight, Is.EqualTo(2.0).Within(1e-9), "0.8 m and 0.6 m more twice");
            Assert.That(most.KnockbackShare, Is.EqualTo(0.2).Within(1e-9), "1 less 0.4 twice");
            Assert.That(most.ClimbReach, Is.EqualTo(1.7).Within(1e-9), "0.5 m and 0.6 m more twice");
            Assert.That(most.LadderSpeed, Is.EqualTo(8.0).Within(1e-9), "2 m/s and 3 m/s more twice");
            Assert.That(
                new[] { most.GripAngleDeg, most.StandLimitDeg }, Is.EqualTo(new[] { 12.0, 30.0 }), "the slopes the rules'");
            List<BonusKind> held = new List<BonusKind>();
            SeatRules last = SeatRules.Of(rules, null);
            for (int count = 1; count < 13; count++)
            {
                held.Add(gives);
                SeatRules seat = SeatRules.Of(rules, null, held);
                Assert.That(seat.JumpHeight, Is.GreaterThan(last.JumpHeight), count + " jump higher");
                Assert.That(seat.KnockbackShare, Is.LessThan(last.KnockbackShare), count + " take less of a shove");
                Assert.That(seat.LadderSpeed, Is.GreaterThan(last.LadderSpeed), count + " climb faster");
                Assert.That(seat.JumpHeight, Is.LessThan(most.JumpHeight), count + ": short of the furthest");
                Assert.That(seat.KnockbackShare, Is.GreaterThan(most.KnockbackShare), count + ": short of the furthest");
                last = seat;
            }

            Assert.That(gives.NextShare(0), Is.EqualTo(1.0), "the first, the whole of it");
            Assert.That(gives.NextShare(3), Is.EqualTo(0.125), "the fourth, an eighth");
        }

        [Test]
        public void ABonusGivesItsTakerWhatItsKindSets()
        {
            BrawlRules rules = Rules();
            SeatRules seat = SeatRules.Of(rules, null, Held(Gives(1.4, 0.6, 1.1, 2.5)));
            Assert.That(
                new[] { seat.JumpHeight, seat.KnockbackShare, seat.ClimbReach, seat.LadderSpeed },
                Is.EqualTo(new[] { 1.4, 0.6, 1.1, 5.0 }),
                "its kind's jump, share and reach, and 2.5 times the rules' 2 m/s up a ladder");
            Assert.That(
                new[] { seat.GripAngleDeg, seat.StandLimitDeg }, Is.EqualTo(new[] { 12.0, 30.0 }), "the slopes the rules'");
            Assert.That(seat.WalkCap, Is.EqualTo(double.PositiveInfinity), "empty hands");
            Assert.That(seat.MayBrace, Is.True, "empty hands");
            Assert.That(seat.SeaColdRate, Is.EqualTo(1.0), "empty hands");
            SeatRules none = SeatRules.Of(rules, null, Held(TestData.PlainKind()));
            Assert.That(
                new[] { none.JumpHeight, none.KnockbackShare, none.ClimbReach, none.LadderSpeed },
                Is.EqualTo(new[] { 0.8, 1.0, 0.5, 2.0 }),
                "a kind that sets nothing: the rules' own");
            SeatRules holding = SeatRules.Of(rules, Kind(3.0, false, false, 0.25), Held(Gives(1.4, 0.6, 1.1, 2.5)));
            Assert.That(holding.WalkCap, Is.EqualTo(3.0), "what the hands hold costs what it costs");
            Assert.That(holding.MayBrace, Is.False, "what the hands hold costs what it costs");
            Assert.That(holding.SeaColdRate, Is.EqualTo(0.25), "what the hands hold costs what it costs");
            Assert.That(
                new[] { holding.JumpHeight, holding.ClimbReach }, Is.EqualTo(new[] { 1.4, 1.1 }), "and the bonus still gives");
        }

        [Test]
        public void ABonusGivesItsTakerTheSlopesItsKindSets()
        {
            BrawlRules rules = Rules();

            // The kind's grip angle and stand limit, and the seat's.
            double[][] cases =
            {
                new[] { 20.0, 40.0, 20.0, 40.0 },
                new[] { 20.0, 0.0, 20.0, 30.0 },
                new[] { 0.0, 40.0, 12.0, 40.0 },
                new[] { 0.0, 0.0, 12.0, 30.0 },
            };
            foreach (double[] row in cases)
            {
                BonusKind kind = TestData.PlainKind();
                kind.GripAngleDeg = row[0];
                kind.StandLimitDeg = row[1];
                string what = "a kind of " + row[0] + "° and " + row[1] + "°";
                foreach (PropKind? held in new PropKind?[] { null, Kind(3.0, false, false, 0.25) })
                {
                    SeatRules seat = SeatRules.Of(rules, held, Held(kind));
                    Assert.That(
                        new[] { seat.GripAngleDeg, seat.StandLimitDeg },
                        Is.EqualTo(new[] { row[2], row[3] }),
                        what + ", holding " + (held != null));
                    Assert.That(
                        seat.WalkCap,
                        Is.EqualTo(held == null ? double.PositiveInfinity : 3.0),
                        what + ": the hands' cost");
                    Assert.That(
                        new[] { seat.JumpHeight, seat.ClimbReach }, Is.EqualTo(new[] { 0.8, 0.5 }), what + ": the rest");
                }
            }
        }

        [Test]
        public void ASeatsRulesReadFromASnapshotFollowItsBonus()
        {
            List<BonusKind> kinds = new List<BonusKind> { TestData.PlainKind(), Gives(1.4, 0.6, 1.1, 2.5) };
            BonusRules bonusRules = TestData.BonusRulesOf(600.0, 45.0, 0.0, 2, kinds);
            MatchSim sim = Sims.BonusSim(bonusRules, 2);
            BrawlRules rules = sim.Config.Rules;
            ShipLayout layout = sim.Config.Ship;
            sim.State.Seats[1].Bonuses = new List<int> { 1 };
            Dictionary<string, object> snapshot = sim.Snapshot();
            SeatRules without = SeatRules.InSnapshot(snapshot, 0, layout, rules, bonusRules);
            SeatRules with = SeatRules.InSnapshot(snapshot, 1, layout, rules, bonusRules);
            Assert.That(without.ClimbReach, Is.EqualTo(rules.ClimbReach), "seat 0 has none: the rules' reach");
            Assert.That(
                new[] { with.ClimbReach, with.KnockbackShare }, Is.EqualTo(new[] { 1.1, 0.6 }), "seat 1's bonus gives");
            SeatRules unplayed = SeatRules.InSnapshot(snapshot, 1, layout, rules, null);
            Assert.That(unplayed.ClimbReach, Is.EqualTo(rules.ClimbReach), "a match without bonuses: none");
        }

        /// <summary>
        /// A seat's rules as a snapshot shows them, for those that read a snapshot — the bots,
        /// the HUD: by the prop it holds there, of those a hand may hold.
        /// </summary>
        [Test]
        public void ASeatsRulesReadFromASnapshotFollowWhatItHolds()
        {
            ShipLayout layout = TestData.Crated(new List<ShipProp> { TestData.Lifebuoy(new Vec3(2.0, 0.0, 0.0)) });
            MatchSim sim = Sims.Sim(2, null, layout);
            BrawlRules rules = sim.Config.Rules;
            List<int> holdable = GrabReach.HoldableOf(layout);
            Sims.Hand(sim, 1, 0);
            Dictionary<string, object> snapshot = sim.Snapshot();
            SeatRules bare = SeatRules.InSnapshot(snapshot, 0, layout, rules, null, holdable);
            SeatRules holding = SeatRules.InSnapshot(snapshot, 1, layout, rules, null, holdable);
            PropKind ring = new PropKinds(TestData.Root).Named("lifebuoy")!;
            Assert.That(bare.WalkCap, Is.EqualTo(double.PositiveInfinity), "seat 0's hands are empty");
            Assert.That(bare.MayBrace, Is.True);
            Assert.That(holding.WalkCap, Is.EqualTo(ring.CarryWalk), "seat 1 holds the ring");
            Assert.That(holding.MayBrace, Is.False);
            Assert.That(holding.SeaColdRate, Is.EqualTo(ring.SeaColdRate));
        }
    }
}
