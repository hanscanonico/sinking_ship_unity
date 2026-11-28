using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_railing_damage.gd: the two tests of it that
    /// ask Surfaces and the layout alone. Railings take damage (SH10): a span with no hits
    /// left is broken — gone from Surfaces as a failed one is, holding nothing.
    /// Where the Godot suite takes a match only for its pose, the pose is a schedule's built
    /// as a match builds it (TestData.MatchPose).
    /// Left out until MatchSim is ported: test_vault_damages_the_span,
    /// test_broken_span_lets_bodies_fall, test_unbroken_span_still_holds and
    /// test_the_broken_railings_follow_every_hit.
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
    }
}
