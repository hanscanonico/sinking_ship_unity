using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Scrambling up a face too steep to stand on, and catching railings and deck edges (the Rust
    /// game's ADR 0106, its tests/scramble_and_hang.rs test for test), on the flat deck: one
    /// platform 30 m by 8 m, railed along both long sides but for a gap.
    /// </summary>
    public class ScrambleAndHangTests
    {
        private const int Grab = InputFrame.Grab;

        private static InputFrame Frame(int seat, Vec2 move, int buttons)
        {
            return Sims.Frame(seat, move, buttons);
        }

        /// <summary>Two seats on the flat deck held at a trim and a heel.</summary>
        private static MatchSim Tilted(double trimDeg, double heelDeg)
        {
            return Sims.Sim(2, Sims.Tilted(trimDeg, heelDeg));
        }

        /// <summary>Up the deck under a sim's pose, a unit vector in the deck plane.</summary>
        private static Vec2 Uphill(MatchSim sim)
        {
            Vec3 gravity = sim.Pose().ShipGravity(sim.Config.Rules.Gravity);
            return -new Vec2(gravity.X, gravity.Z).Normalized();
        }

        /// <summary>How far seat 0 goes along a way in the deck plane over some ticks of one frame.</summary>
        private static double Gone(MatchSim sim, Vec2 way, InputFrame input, int ticks)
        {
            Vec3 from = sim.State.Seats[0].Pos;
            Sims.Step(sim, input, ticks);
            Vec3 moved = sim.State.Seats[0].Pos - from;
            return new Vec2(moved.X, moved.Z).Dot(way);
        }

        /// <summary>The scramble's pace the rules give at a slope on a dry deck.</summary>
        private static double PaceAt(double slope)
        {
            BrawlRules rules = TestData.Rules();
            double steep = (slope - rules.StandLimitDeg) / (rules.BraceHoldsTo - rules.StandLimitDeg);
            return SimMath.Lerp(rules.ScramblePaceLow, rules.ScramblePaceHigh, steep);
        }

        [Test]
        public void TheShippedNumbersScrambleSlowerTheSteeperAndHangSlowerThanAWalk()
        {
            BrawlRules rules = TestData.Rules();
            Assert.That(rules.Problems(), Is.Empty);
            Assert.That(rules.ScrambleAndHang, Is.True, "on in every match of the game's");
            Assert.That(rules.ScramblePaceHigh, Is.LessThan(rules.ScramblePaceLow));
            Assert.That(rules.HangSpeed, Is.LessThan(rules.WalkSpeed));
            BrawlRules slower = TestData.Rules();
            slower.ScramblePaceHigh = slower.ScramblePaceLow + 0.1;
            Assert.That(slower.Problems(), Is.Not.Empty, "a steeper face is no faster");
        }

        /// <summary>
        /// The reference's rules have none of it, and their numbers are asked nothing: the Godot
        /// game's goldens play without (TestData.AsReference).
        /// </summary>
        [Test]
        public void TheReferencesRulesNeitherScrambleNorHang()
        {
            BrawlRules reference = TestData.FromReference(() => TestData.Rules());
            Assert.That(reference.ScrambleAndHang, Is.False);
            Assert.That(reference.Problems(), Is.Empty);
            MatchConfig game = MatchConfig.FromRules(TestData.MatchRules(), 2);
            BrawlRules shared = game.Rules;
            Assert.That(shared.ScrambleAndHang, Is.True);
            Assert.That(TestData.AsReference(game).Rules.ScrambleAndHang, Is.False);
            Assert.That(shared.ScrambleAndHang, Is.True, "the game's rules are left as they were");
        }

        /// <summary>
        /// Holding Grab, a seat makes headway up a face past its stand limit, slower the steeper; at
        /// the same slope a seat walking up without it slides down.
        /// </summary>
        [Test]
        public void ASeatHoldingGrabScramblesUpAFaceSlowerTheSteeperItIs()
        {
            List<double> paces = new List<double>();
            foreach (double heel in new[] { 38.0, 45.0, 52.0 })
            {
                MatchSim sim = Tilted(0.0, heel);
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 1.0));
                Vec2 up = Uphill(sim);
                Gone(sim, up, Frame(0, up, Grab), Ticks.Rate / 4);
                double second = Gone(sim, up, Frame(0, up, Grab), Ticks.Rate);
                PlayerState player = sim.State.Seats[0];
                Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), heel + "°: on its feet");
                Assert.That(player.Scrambling, Is.True, heel + "°: scrambling");
                Assert.That(second, Is.EqualTo(PaceAt(heel)).Within(0.02), heel + "°: up in a second");
                paces.Add(second);

                MatchSim walked = Tilted(0.0, heel);
                Sims.Place(walked, 0, new Vec3(-8.0, 0.0, 1.0));
                double slid = Gone(walked, up, Frame(0, up, 0), Ticks.Rate / 2);
                Assert.That(slid, Is.LessThan(0.0), heel + "°: walking up without Grab, it slides");
                Assert.That(walked.State.Seats[0].Scrambling, Is.False);
            }

            Assert.That(paces[0], Is.GreaterThan(paces[1]));
            Assert.That(paces[1], Is.GreaterThan(paces[2]));
        }

        /// <summary>Across and down the face, Grab held, it goes at the scramble's pace too, held from sliding.</summary>
        [Test]
        public void AScrambleGoesAcrossAndDownTheFaceAtItsPace()
        {
            double heel = 45.0;
            MatchSim sim = Tilted(0.0, heel);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, -1.0));
            Vec2 up = Uphill(sim);
            Vec2 across = new Vec2(-up.Y, up.X);
            Gone(sim, across, Frame(0, across, Grab), Ticks.Rate / 4);
            Vec3 from = sim.State.Seats[0].Pos;
            double sideways = Gone(sim, across, Frame(0, across, Grab), Ticks.Rate);
            Vec3 moved = sim.State.Seats[0].Pos - from;
            Assert.That(sideways, Is.EqualTo(PaceAt(heel)).Within(0.02), "across");
            Assert.That(SimMath.Abs(new Vec2(moved.X, moved.Z).Dot(up)), Is.LessThan(0.01), "across: no slide");

            Vec2 down = -up;
            Gone(sim, down, Frame(0, down, Grab), Ticks.Rate / 4);
            double downward = Gone(sim, down, Frame(0, down, Grab), Ticks.Rate);
            Assert.That(downward, Is.EqualTo(PaceAt(heel)).Within(0.02), "down");
        }

        /// <summary>A scramble spends stamina; with none, Grab held, the seat slides as it would without it.</summary>
        [Test]
        public void AScrambleSpendsStaminaAndWithNoneLeftSlides()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Tilted(0.0, 45.0);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 1.0));
            Vec2 up = Uphill(sim);
            Gone(sim, up, Frame(0, up, Grab), Ticks.Rate);
            double spent = rules.StaminaMax - sim.State.Seats[0].Stamina;
            Assert.That(spent, Is.EqualTo(rules.ScrambleDrain).Within(rules.ScrambleDrain * 0.05), "a second's scramble spends scramble_drain");

            MatchSim dry = Tilted(0.0, 45.0);
            Sims.Place(dry, 0, new Vec3(-8.0, 0.0, 1.0));
            dry.State.Seats[0].Stamina = 0.0;
            dry.State.Seats[0].Exhausted = true;
            double slid = Gone(dry, up, Frame(0, up, Grab), Ticks.Rate / 2);
            Assert.That(slid, Is.LessThan(-0.2), "run dry, it slides");
            Assert.That(dry.State.Seats[0].Scrambling, Is.False);
        }

        /// <summary>
        /// In water the band runs lower, as the stand limit does: at 30° a seat 0.25 m deep
        /// scrambles up the face it could not walk up, and at 38° it is past the wet brace's hold
        /// and slides.
        /// </summary>
        [Test]
        public void WaterOnTheDeckLowersTheFacesASeatScramblesUp()
        {
            const double Freeboard = 0.4;
            BrawlRules rules = TestData.Rules();
            double depth = 0.25;
            Assert.That(rules.WetAngle(rules.StandLimitDeg, depth), Is.LessThan(30.0));
            Assert.That(rules.WetAngle(rules.BraceHoldsTo, depth), Is.GreaterThan(30.0));
            Assert.That(rules.WetAngle(rules.BraceHoldsTo, depth), Is.LessThan(38.0));
            Assert.That(rules.BraceHoldsTo, Is.GreaterThan(38.0), "dry, it would scramble at 38°");
            foreach ((double heel, bool climbs) in new[] { (30.0, true), (38.0, false) })
            {
                SinkScenario sinking = TestData.ScenarioOf(new[] { new[] { 0.0, Freeboard, 0.0, heel } });
                MatchSim sim = Sims.Sim(1, sinking, Sims.LowDeck(Freeboard));
                ShipPose pose = sim.Pose();
                Vec3 at = Vec3.Inf;
                for (double z = -3.5; z < 3.5; z += 0.005)
                {
                    Vec3 point = new Vec3(-8.0, 0.0, z).Held();
                    if (SimMath.Abs(pose.WaterHeight(point) - depth) < 0.01)
                    {
                        at = point;
                        break;
                    }
                }

                Assert.That(at, Is.Not.EqualTo(Vec3.Inf), heel + "°: the sea " + depth + " m deep somewhere");
                Sims.Place(sim, 0, at);
                Vec2 up = Uphill(sim);
                double went = Gone(sim, up, Frame(0, up, Grab), 5);
                Assert.That(sim.State.Seats[0].Scrambling, Is.EqualTo(climbs), heel + "°");
                Assert.That(went > 0.0, Is.EqualTo(climbs), heel + "°: " + went + " m up");
            }
        }

        /// <summary>
        /// Trimmed down by the bow or the stern, the flat deck's side railings run down the slope:
        /// a seat sliding beside one, and how it slides.
        /// </summary>
        private static (MatchSim Sim, Vec2 Down) SlidingByARailing()
        {
            MatchSim sim = Tilted(40.0, 0.0);
            Sims.Place(sim, 0, new Vec3(-6.0, 0.0, 3.3));
            Vec2 down = -Uphill(sim);
            Assert.That(SimMath.Abs(down.X), Is.GreaterThan(0.99), "down the deck's length");
            double slid = Gone(sim, down, Frame(0, Vec2.Zero, 0), Ticks.Rate / 3);
            Assert.That(slid, Is.GreaterThan(0.3), "sliding");
            Assert.That(Sims.Sent(sim.State.Seats[0]).Length(), Is.GreaterThan(1.0));
            return (sim, down);
        }

        [Test]
        public void ASeatSlidingDownTheDeckCatchesARailingAndStops()
        {
            (MatchSim sim, Vec2 down) = SlidingByARailing();
            double z = sim.State.Seats[0].Pos.Z;
            Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Hang, Is.EqualTo(HangHolds.Railing(2)), "the starboard rail, aft");
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "held from the deck");
            Assert.That(player.Pos.Z, Is.EqualTo(z).Within(1e-6), "its arm reaches the rail from where it was");
            double held = Gone(sim, down, Frame(0, Vec2.Zero, 0), Ticks.Rate);
            Assert.That(held, Is.EqualTo(0.0), "it slides no more");
            Assert.That(sim.State.Seats[0].IsHanging(), Is.True);
        }

        [Test]
        public void AHangingSeatGoesHandOverHandAlongItsRailing()
        {
            (MatchSim sim, Vec2 down) = SlidingByARailing();
            Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
            double z = sim.State.Seats[0].Pos.Z;
            BrawlRules rules = TestData.Rules();
            Vec2 up = -down;
            double went = Gone(sim, up, Frame(0, up, 0), Ticks.Rate);
            Assert.That(went, Is.EqualTo(rules.HangSpeed).Within(0.02), "up the rail at hang_speed");
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.IsHanging(), Is.True);
            Assert.That(player.Pos.Z, Is.EqualTo(z).Within(1e-6), "as far off the rail");
            double across = Gone(sim, new Vec2(0.0, -1.0), Frame(0, new Vec2(0.0, -1.0), 0), 10);
            Assert.That(SimMath.Abs(across), Is.LessThan(1e-9), "off the rail's line it does not go");
        }

        [Test]
        public void GrabAgainLetsGoAndTheSeatSlidesOn()
        {
            (MatchSim sim, Vec2 down) = SlidingByARailing();
            Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
            Sims.Step(sim, Frame(0, Vec2.Zero, 0), 5);
            Assert.That(sim.State.Seats[0].IsHanging(), Is.True);
            Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
            Assert.That(sim.State.Seats[0].IsHanging(), Is.False, "let go");
            double slid = Gone(sim, down, Frame(0, Vec2.Zero, Grab), Ticks.Rate / 2);
            Assert.That(slid, Is.GreaterThan(0.2), "Grab still held, it slides on");
            Assert.That(sim.State.Seats[0].IsHanging(), Is.False, "held is no press");
        }

        [Test]
        public void ASeatStandingOnALevelDeckCatchesNothing()
        {
            MatchSim sim = Tilted(0.0, 0.0);
            Sims.Place(sim, 0, new Vec3(-6.0, 0.0, 3.5));
            Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
            Assert.That(sim.State.Seats[0].IsHanging(), Is.False);
        }

        /// <summary>A seat falling past the starboard rail, off a level deck held clear of the sea.</summary>
        private static MatchSim FallingPast(double x, double feet)
        {
            MatchSim sim = Tilted(0.0, 0.0);
            Sims.Fly(sim, 0, new Vec3(x, feet, 4.5), new Vec3(0.0, -1.0, 0.0));
            return sim;
        }

        [Test]
        public void AFallingSeatCatchesARailingAndHangsOffIt()
        {
            MatchSim sim = FallingPast(8.0, -0.2);
            Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
            BrawlRules rules = TestData.Rules();
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Hang, Is.EqualTo(HangHolds.Railing(3)), "the starboard rail, forward");
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Airborne), "hanging off her");
            Assert.That(player.Pos.Y, Is.EqualTo(rules.RailingHeight - rules.BodyHeight));
            Assert.That(player.Pos.Z, Is.GreaterThan(4.0 + rules.BodyRadius));
            Vec3 at = player.Pos;
            Sims.Step(sim, Frame(0, Vec2.Zero, 0), Ticks.Rate);
            Assert.That(sim.State.Seats[0].Pos, Is.EqualTo(at), "it hangs where it caught");
        }

        [Test]
        public void AFallingSeatCatchesAnOpenDeckEdgeWhereNoRailRuns()
        {
            Vec2 gap = Sims.RailGap(4.0);
            MatchSim sim = FallingPast(gap.X, -1.0);
            Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Hang, Is.EqualTo(HangHolds.Edge(0, 2)), "her deck's starboard edge");
            Assert.That(player.Pos.Y, Is.EqualTo(-TestData.Rules().BodyHeight), "its hands on the deck");
        }

        [Test]
        public void PressingOntoTheDeckPullsAHangingSeatUpOntoIt()
        {
            foreach ((string what, Vec2 move, int buttons) in new[]
            {
                ("pressing onto the deck", new Vec2(0.0, -1.0), 0),
                ("jumping", Vec2.Zero, InputFrame.Jump),
            })
            {
                MatchSim sim = FallingPast(8.0, -0.2);
                Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
                Sims.Step(sim, Frame(0, Vec2.Zero, 0), 2);
                Sims.Step(sim, Frame(0, move, buttons));
                Assert.That(sim.State.Seats[0].IsClimbing(), Is.True, what + ": pulling up");
                List<SimEvent> events = Sims.Step(sim, Frame(0, Vec2.Zero, 0), Ticks.Rate);
                PlayerState player = sim.State.Seats[0];
                Assert.That(player.IsHanging(), Is.False, what + ": up");
                Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), what + ": on the deck");
                Assert.That(player.Surface, Is.EqualTo(0));
                Assert.That(player.Pos.Y, Is.EqualTo(0.0));
                Assert.That(player.Pos.Z, Is.LessThan(4.0), what + ": inside the rail");
                Assert.That(Sims.Of(events, SimEvent.EventKind.Landed), Is.Not.Empty, what + ": landed on her deck");
            }
        }

        [Test]
        public void AHangingSeatRunDryLetsGo()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = FallingPast(8.0, -0.2);
            Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
            int lasts = Ticks.FromSeconds(rules.StaminaMax / rules.HangDrain);
            Sims.Step(sim, Frame(0, Vec2.Zero, 0), lasts - Ticks.Rate);
            Assert.That(sim.State.Seats[0].IsHanging(), Is.True, "still holding on");
            Sims.Step(sim, Frame(0, Vec2.Zero, 0), 2 * Ticks.Rate);
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.IsHanging(), Is.False, "run dry, it let go");
            Assert.That(player.Pos.Y, Is.LessThan(rules.RailingHeight - rules.BodyHeight - 1.0), "and fell");
        }

        [Test]
        public void AShoveKnocksAHangingSeatOff()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Tilted(0.0, 0.0);
            Vec3 at = new Vec3(-6.0, 0.0, 4.0 - rules.BodyRadius - HangHolds.Clear);
            Sims.Place(sim, 0, at);
            sim.State.Seats[0].Hang = HangHolds.Railing(2);
            Sims.Step(sim, Frame(0, Vec2.Zero, 0), 2);
            Assert.That(sim.State.Seats[0].IsHanging(), Is.True, "held from the deck");
            double back = (rules.BodyRadius * 2.0) + 0.3;
            Sims.Place(sim, 1, at - new Vec3(0.0, 0.0, back), 90.0);
            List<SimEvent> events = Sims.Step(sim, Sims.Frames(Frame(0, Vec2.Zero, 0), Frame(1, Vec2.Zero, InputFrame.Shove)));
            events.AddRange(Sims.Step(
                sim, Sims.Frames(Frame(0, Vec2.Zero, 0), Frame(1, Vec2.Zero, 0)), Ticks.FromSeconds(rules.ShoveWindup) + 2));
            Assert.That(Sims.Of(events, SimEvent.EventKind.ShoveLanded), Is.Not.Empty, "the shove lands");
            Assert.That(sim.State.Seats[0].IsHanging(), Is.False, "knocked off its rail");
        }

        /// <summary>
        /// On her deck, hand over hand along a rail that runs to her open end stops with the body
        /// on her deck: it does not take the seat over the edge.
        /// </summary>
        [Test]
        public void HandOverHandOnHerDeckStopsAtHerEdge()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Tilted(0.0, 0.0);
            Sims.Place(sim, 0, new Vec3(-14.0, 0.0, 3.5));
            sim.State.Seats[0].Hang = HangHolds.Railing(2);
            Vec2 aft = new Vec2(-1.0, 0.0);
            Sims.Step(sim, Frame(0, aft, 0), 3 * Ticks.Rate);
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.IsHanging(), Is.True, "still holding on");
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "on her deck");
            Assert.That(player.Pos.X, Is.EqualTo(-15.0 + rules.BodyRadius).Within(0.02), "at her end, its body on her deck");
        }

        /// <summary>
        /// Arms run dry catch nothing: an exhausted seat falling past a rail, Grab pressed, falls
        /// on, as it would let go of any hold the tick it caught it.
        /// </summary>
        [Test]
        public void AnExhaustedSeatCatchesNothing()
        {
            MatchSim sim = FallingPast(8.0, -0.2);
            sim.State.Seats[0].Stamina = 40.0;
            sim.State.Seats[0].Exhausted = true;
            Sims.Step(sim, Frame(0, Vec2.Zero, Grab));
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.IsHanging(), Is.False, "no hold caught");
            Assert.That(player.Vel.Y, Is.LessThan(-1.0), "still falling");
        }

        /// <summary>
        /// A match where the reference's rules are played catches nothing and scrambles nowhere,
        /// Grab pressed or held: what the goldens held to the Godot game press at random.
        /// </summary>
        [Test]
        public void TheReferencesRulesCatchNothingAndScrambleNowhere()
        {
            MatchSim sim = MatchSim.Create(TestData.AsReference(TestData.Config(2, Sims.Tilted(0.0, 45.0))));
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 1.0));
            Vec2 up = Uphill(sim);
            double went = Gone(sim, up, Frame(0, up, Grab), Ticks.Rate / 2);
            Assert.That(went, Is.LessThan(0.0), "it slides, Grab held");
            Assert.That(sim.State.Seats[0].Scrambling, Is.False);

            MatchSim falling = MatchSim.Create(TestData.AsReference(TestData.Config(2, Sims.Tilted(0.0, 0.0))));
            Sims.Fly(falling, 0, new Vec3(8.0, -0.2, 4.5), new Vec3(0.0, -1.0, 0.0));
            Sims.Step(falling, Frame(0, Vec2.Zero, Grab));
            Assert.That(falling.State.Seats[0].IsHanging(), Is.False, "no hold caught");
        }
    }
}
