using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_railing_damage.gd, test for test. Railings
    /// take damage (SH10): a vault over a span costs it vault_damage, and a span with no hits
    /// left is broken — gone from Surfaces as a failed one is, holding nothing. Crates breaking
    /// spans are PropsTests'.
    /// Where the Godot suite takes a match only for its pose, the pose is a schedule's built
    /// as a match builds it (TestData.MatchPose).
    /// </summary>
    public class RailingDamageTests
    {
        /// <summary>Clear of the flat deck's railing gaps on either side.</summary>
        private const double RailedX = -8.0;

        /// <summary>The flat deck's starboard span aft of the gap, which RailedX stands by.</summary>
        private const int Span = 2;

        private static double StarboardEdge()
        {
            return TestData.Layout("flat_deck").Platforms[0].Area.End.Y;
        }

        /// <summary>Where a body's centre stands when it is pressed against the starboard rail.</summary>
        private static double PinnedZ()
        {
            return StarboardEdge() - TestData.Rules().BodyRadius;
        }

        /// <summary>
        /// The schedule's failed spans and the match's broken ones are one mask (D7, SH6):
        /// both gone, and the others standing.
        /// </summary>
        [Test]
        public void AFailedSpanAndABrokenOneAreBothGone()
        {
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = TestData.Surfaces(TestData.Layout("flat_deck"));
            ShipPose pose = TestData.CopyOf(TestData.MatchPose(TestData.Layout("flat_deck")));
            pose.BrokenRailings = new List<int> { 0 };
            surfaces.Honour(pose, new List<int> { Span });
            double radius = rules.BodyRadius;

            // Each a little into its rail.
            double into = PinnedZ() + 0.1;
            Vec3 port = new Vec3(RailedX, 0.0, -into).Held();
            Vec3 starboard = new Vec3(RailedX, 0.0, into).Held();
            Vec3 aftOfTheGap = new Vec3(10.0, 0.0, into).Held();
            Assert.That(
                surfaces.RailContacts(port, radius, 0, rules.StepHeight, rules.RailingHeight),
                Is.Empty,
                "the failed span is gone");
            Assert.That(
                surfaces.RailContacts(starboard, radius, 0, rules.StepHeight, rules.RailingHeight),
                Is.Empty,
                "the broken one too");
            Assert.That(
                surfaces.RailContacts(aftOfTheGap, radius, 0, rules.StepHeight, rules.RailingHeight).Count,
                Is.EqualTo(1),
                "the rest stand");
            surfaces.Honour(pose);
            Assert.That(
                surfaces.RailContacts(starboard, radius, 0, rules.StepHeight, rules.RailingHeight).Count,
                Is.EqualTo(1),
                "honour holds only what it is told");
        }

        /// <summary>
        /// The steamer lays a long side's railing as touching spans no longer than
        /// tools/gen_steamer.py's RAIL_SECTION, so a break — a crate, or three vaults — opens a
        /// stretch of a side, never all of it; and touching spans still hold as one rail.
        /// </summary>
        [Test]
        public void ASteamerSpanIsAStretchOfASide()
        {
            ShipLayout layout = TestData.Layout("steamer");
            int mainPortAft = 0;
            foreach (ShipRailing railing in layout.Railings)
            {
                Assert.That(railing.From.DistanceTo(railing.To), Is.LessThanOrEqualTo(3.5), "a span is a stretch");
                bool alongPort = SimMath.IsEqualApprox(railing.From.Y, -5.0) && railing.To.Y == railing.From.Y;
                if (alongPort && railing.From.X >= -14.0 && railing.To.X <= 3.5)
                {
                    mainPortAft += 1;
                }
            }

            Assert.That(mainPortAft, Is.GreaterThan(1), "the main deck's 17.5 m aft port side is several spans");
        }

        private const int Shove = InputFrame.Shove;

        /// <summary>
        /// Seat 0 throws one quick shove at seat 1, pinned against the starboard rail at
        /// RailedX, while seat 2 stands well clear; steps until the vault and returns its
        /// tick's events.
        /// </summary>
        private static List<SimEvent> Vault(MatchSim sim)
        {
            BrawlRules rules = TestData.Rules();
            double targetZ = PinnedZ();
            Sims.Place(sim, 0, new Vec3(RailedX, 0.0, targetZ - (rules.BodyRadius * 2.0) - 0.3), 90.0);
            Sims.Place(sim, 1, new Vec3(RailedX, 0.0, targetZ), -90.0);
            Sims.Place(sim, 2, new Vec3(RailedX - 3.0, 0.0, 0.0));
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                int buttons = tick == 0 ? Shove : 0;
                List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Zero, buttons, 90.0));
                if (Sims.Of(events, SimEvent.EventKind.Vaulted).Count != 0)
                {
                    return events;
                }
            }

            Assert.Fail("seat 1 never vaults");
            return new List<SimEvent>();
        }

        /// <summary>Seat 2 walks to starboard into the span for two seconds.</summary>
        private static PlayerState WalkIntoTheSpan(MatchSim sim)
        {
            Sims.Step(sim, Sims.Frame(2, Vec2.Down), 2 * Ticks.Rate);
            return sim.State.Seats[2];
        }

        [Test]
        public void VaultDamagesTheSpan()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(3);
            Assert.That(sim.State.RailingHp.Length, Is.EqualTo(sim.Config.Ship.Railings.Count), "one per span");
            List<SimEvent> events = Vault(sim);
            Assert.That(sim.State.RailingHp[Span], Is.EqualTo(rules.RailingHp - rules.VaultDamage), "one hit off");
            for (int index = 0; index < sim.State.RailingHp.Length; index++)
            {
                if (index != Span)
                {
                    Assert.That(
                        sim.State.RailingHp[index], Is.EqualTo(rules.RailingHp), "span " + index + " untouched");
                }
            }

            Assert.That(sim.State.RailingHp[Span], Is.GreaterThan(0.0), "not broken by one vault");
            Assert.That(Sims.Of(events, SimEvent.EventKind.RailingBroke), Is.Empty);
        }

        [Test]
        public void BrokenSpanLetsBodiesFall()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(3);
            sim.State.RailingHp[Span] = rules.VaultDamage;
            List<SimEvent> events = Vault(sim);
            List<SimEvent> broke = Sims.Of(events, SimEvent.EventKind.RailingBroke);
            Assert.That(broke.Count, Is.EqualTo(1), "the last hit breaks it");
            Assert.That(
                new[] { broke[0].Railing, broke[0].Seat, broke[0].Prop },
                Is.EqualTo(new[] { Span, 1, -1 }),
                "by seat 1's vault");
            Assert.That(sim.State.RailingHp[Span], Is.EqualTo(0.0));
            Assert.That(sim.State.BrokenRailings(), Is.EqualTo(new List<int> { Span }));
            Vec3 atTheRail = new Vec3(RailedX - 3.0, 0.0, PinnedZ() + 0.1).Held();
            Assert.That(
                sim.Surfaces.RailContacts(atTheRail, rules.BodyRadius, 0, rules.StepHeight, rules.RailingHeight),
                Is.Empty,
                "Surfaces no longer has the span");
            PlayerState walker = WalkIntoTheSpan(sim);
            Assert.That(walker.Pos.Z, Is.GreaterThan(StarboardEdge()), "walked out where the rail was");
            Assert.That(walker.Body, Is.Not.EqualTo(PlayerState.PlayerBody.Grounded), "and over the edge");

            // Broken stays broken through a snapshot: the rebuilt ship has no span there.
            MatchSim resumed = MatchSim.FromSnapshot(sim.Snapshot(), sim.Config);
            Assert.That(
                resumed.Surfaces.RailContacts(atTheRail, rules.BodyRadius, 0, rules.StepHeight, rules.RailingHeight),
                Is.Empty);
        }

        [Test]
        public void UnbrokenSpanStillHolds()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(3);
            Vault(sim);
            Assert.That(sim.State.RailingHp[Span], Is.GreaterThan(0.0));
            PlayerState walker = WalkIntoTheSpan(sim);
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "still on deck");
            Assert.That(walker.Pos.Z, Is.EqualTo(PinnedZ()).Within(0.0001), "held at the damaged rail");
            Assert.That(
                sim.State.RailingHp[Span],
                Is.EqualTo(rules.RailingHp - rules.VaultDamage),
                "walking costs it nothing");
        }

        /// <summary>
        /// BrokenRailings() is worked out once per change of the hits, not per call: a span
        /// broken inside a tick, after the tick has asked once, is in the next answer; one
        /// written in place outside any tick too; and a match restored from a snapshot answers
        /// as the snapshot has its railings. An answer already handed out stays as it was.
        /// </summary>
        [Test]
        public void TheBrokenRailingsFollowEveryHit()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(3);
            List<int> whole = sim.State.BrokenRailings();
            Assert.That(whole, Is.Empty, "none broken yet");
            Assert.That(ReferenceEquals(sim.State.BrokenRailings(), whole), Is.True, "asked again, the same answer");
            Dictionary<string, object> before = sim.Snapshot();
            sim.State.RailingHp[Span] = rules.VaultDamage;
            Assert.That(sim.State.BrokenRailings(), Is.Empty, "a damaged span is not broken");
            Vault(sim);
            Assert.That(sim.State.BrokenRailings(), Is.EqualTo(new List<int> { Span }), "broken mid-tick");
            Assert.That(whole, Is.Empty, "the earlier answer is not edited");
            sim.State.RailingHp[0] = 0.0;
            Assert.That(sim.State.BrokenRailings(), Is.EqualTo(new List<int> { 0, Span }), "written in place");
            Dictionary<string, object> after = sim.Snapshot();
            sim.Restore(before);
            Assert.That(sim.State.BrokenRailings(), Is.Empty, "restored to whole railings");
            sim.Restore(after);
            Assert.That(sim.State.BrokenRailings(), Is.EqualTo(new List<int> { 0, Span }), "and to broken ones");
            sim.State.RailingHp[0] = rules.RailingHp;
            Assert.That(sim.State.BrokenRailings(), Is.EqualTo(new List<int> { Span }), "mended in place");
        }
    }
}
