using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_high_jump.gd: High jump (#307, #316): a seat
    /// that took it jumps as high as its kind says — 1.5 m as shipped (BonusRulesTests holds
    /// the data to it), where the brawl rules' jump stays under a railing's top — at the
    /// stamina any jump costs. Nothing about railings is its own: a railing holds back a body
    /// in the air only while its feet are under the rail's top, so a high jumper running at
    /// one clears it, and a shove landing on one in mid-air, its feet over the top, carries it
    /// over; a jumper without it is caught by the same rail.
    /// </summary>
    public class HighJumpTests
    {
        private const PlayerState.PlayerBody Airborne = PlayerState.PlayerBody.Airborne;
        private const PlayerState.PlayerBody Grounded = PlayerState.PlayerBody.Grounded;
        private const PlayerState.PlayerBody Swimming = PlayerState.PlayerBody.Swimming;

        /// <summary>Longer than any jump, or a fall from one into the sea, is in the air.</summary>
        private const int FlightLimit = 3 * Ticks.Rate;

        /// <summary>Where seat 0 jumps from, along the flat deck: well aft of the gap in its railings.</summary>
        private const double Along = -8.0;

        /// <summary>
        /// The ticks from a jump's press to a shove's press that lands on the jumper a windup later,
        /// at about a high jump's apex — a jump without it already coming down, but still in the air.
        /// </summary>
        private const int ShoveAfter = 8;

        /// <summary>A match of so many seats on the flat deck played with High jump, seat 0 with one when high says so.</summary>
        private static MatchSim Sim(int seats, bool high)
        {
            return Sims.KindSim(TestData.HighJump(), high, seats, TestData.Layout("flat_deck"));
        }

        /// <summary>Steps a sim, seat 0 sending a frame, until it is out of the air.</summary>
        private static void Land(MatchSim sim, InputFrame frame)
        {
            int flown = 0;
            while (sim.State.Seats[0].Body == Airborne && flown < FlightLimit)
            {
                Sims.Step(sim, frame);
                flown += 1;
            }
        }

        /// <summary>
        /// A seat with High jump jumps as high as its kind says, over a railing's top; a seat
        /// without it as high as the brawl rules do, under it; and the jump costs both the same.
        /// </summary>
        [Test]
        public void AHighJumpRisesToItsKindsHeightAtTheStaminaAnyJumpCosts()
        {
            BrawlRules rules = TestData.Rules();
            foreach (bool high in new[] { false, true })
            {
                MatchSim sim = Sim(1, high);
                Sims.Place(sim, 0, Vec3.Zero);
                PlayerState jumper = sim.State.Seats[0];
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump));
                double spent = rules.StaminaMax - jumper.Stamina;
                Assert.That(spent, Is.EqualTo(rules.JumpCost).Within(0.0001), "high " + high + ": a jump's cost");
                double apex = jumper.Pos.Y;
                while (jumper.Body == Airborne)
                {
                    Sims.Step(sim, Sims.Frame(0));
                    apex = SimMath.Max(apex, jumper.Pos.Y);
                }

                double height = high ? TestData.HighJump().JumpHeight : rules.JumpHeight;
                Assert.That(apex, Is.EqualTo(height).Within(0.02), "high " + high + ": its height");
                Assert.That(apex > rules.RailingHeight, Is.EqualTo(high), "high " + high + ": over a railing's top");
                Assert.That(jumper.Body, Is.EqualTo(Grounded), "high " + high + ": down again");
                Assert.That(jumper.Pos.Y, Is.EqualTo(0.0), "high " + high + ": down again");
            }
        }

        /// <summary>
        /// Running at the starboard rail and jumping a stride and a half short of it: a seat with
        /// High jump goes over it, its feet over the rail's top as it crosses, and down into the
        /// sea; a seat without it is held by the rail and comes down on deck inside it.
        /// </summary>
        [Test]
        public void AHighJumperClearsARailingAJumperWithoutItIsCaught()
        {
            double edge = TestData.Layout("flat_deck").Platforms[0].Area.End.Y;
            foreach (bool high in new[] { false, true })
            {
                MatchSim sim = Sim(1, high);
                Sims.Place(sim, 0, new Vec3(Along, 0.0, edge - 2.0), 90.0);
                InputFrame run = Sims.Frame(0, new Vec2(0.0, 1.0));
                Sims.Step(sim, run, 4);
                Sims.Step(sim, Sims.Frame(0, new Vec2(0.0, 1.0), InputFrame.Jump));
                Land(sim, run);
                PlayerState jumper = sim.State.Seats[0];
                if (high)
                {
                    Assert.That(jumper.Body, Is.EqualTo(Swimming), "with High jump: over the rail, into the sea");
                    Assert.That(jumper.Pos.Z, Is.GreaterThan(edge), "outside the rail");
                }
                else
                {
                    Assert.That(jumper.Body, Is.EqualTo(Grounded), "without: back on deck");
                    Assert.That(jumper.Pos.Z, Is.LessThan(edge), "inside the rail");
                }
            }
        }

        /// <summary>
        /// A shove landing on a jumper in mid-air sends it on as a shove sends anyone — here
        /// aslant toward the rail, slower across it than a vault, which nothing would hold back: a
        /// jumper with High jump, its feet over the rail's top as the shove lands, is carried over it
        /// and down into the sea; a jumper without it, its feet never that high, is caught by the
        /// rail and comes down on deck.
        /// </summary>
        [Test]
        public void AMidAirShoveCarriesAHighJumperOverARailing()
        {
            BrawlRules rules = TestData.Rules();
            double edge = TestData.Layout("flat_deck").Platforms[0].Area.End.Y;
            Vec3 at = new Vec3(Along, 0.0, edge - rules.BodyRadius - 0.05).Held();
            foreach (bool high in new[] { false, true })
            {
                MatchSim sim = Sim(2, high);
                Sims.Place(sim, 0, at);
                Sims.Place(sim, 1, (at - new Vec3(0.85, 0.0, 0.85).Held()).Held(), 45.0);
                PlayerState jumper = sim.State.Seats[0];
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump));
                Sims.Step(sim, ShoveAfter - 1);
                Sims.Step(sim, Sims.Frames(Sims.Frame(1, Vec2.Zero, InputFrame.Shove)));
                double feet = double.NaN;
                for (int tick = 0; tick < Ticks.Rate; tick++)
                {
                    foreach (SimEvent simEvent in Sims.Step(sim, Sims.Frames(Sims.Frame(1))))
                    {
                        if (simEvent.Kind == SimEvent.EventKind.ShoveLanded && simEvent.Target == 0)
                        {
                            feet = jumper.Pos.Y;
                        }
                    }

                    if (!double.IsNaN(feet))
                    {
                        break;
                    }
                }

                Assert.That(double.IsNaN(feet), Is.False, "high " + high + ": the shove landed");
                Assert.That(jumper.Body, Is.EqualTo(Airborne), "high " + high + ": in mid-air");
                double into = Sims.Sent(jumper).Dot(new Vec2(0.0, 1.0));
                Assert.That(into, Is.InRange(0.0, rules.VaultSpeed), "high " + high + ": slower than a vault");
                Assert.That(feet > rules.RailingHeight, Is.EqualTo(high), "high " + high + ": over the rail's top");
                Land(sim, Sims.Frame(0));
                if (high)
                {
                    Assert.That(jumper.Body, Is.EqualTo(Swimming), "with High jump: carried over, into the sea");
                    Assert.That(jumper.Pos.Z, Is.GreaterThan(edge), "outside the rail");
                }
                else
                {
                    Assert.That(jumper.Body, Is.EqualTo(Grounded), "without: caught, down on deck");
                    Assert.That(jumper.Pos.Z, Is.LessThan(edge), "inside the rail");
                }
            }
        }
    }
}
