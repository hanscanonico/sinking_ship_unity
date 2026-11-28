using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_strong_arms.gd: Strong arms (#307, #316): a
    /// seat that took it climbs out of the sea onto a ledge as high as its kind's reach — 1.2 m
    /// as shipped, twice the brawl rules' — and up a ladder at its kind's times their pace, 1.5
    /// as shipped. The climb's least time and the cold a climber knocked back in loses stay the
    /// brawl rules'.
    /// </summary>
    public class StrongArmsTests
    {
        private static readonly Vec2 TowardPort = new Vec2(0.0, -1.0);

        /// <summary>Just past the flat deck's starboard edge, outside its hull.</summary>
        private const double OutsideZ = 4.6;

        /// <summary>Where along the flat deck seat 0 swims, and the boarding ladder hangs when it has one.</summary>
        private const double Along = -8.0;

        /// <summary>
        /// A match of two on the flat deck standing so far out of the sea — a boarding ladder
        /// down its starboard side at Along when ladder says so — played with Strong arms: seat 0
        /// afloat just outside that side, with them when strong says so, and seat 1 standing
        /// well clear.
        /// </summary>
        private static MatchSim Beside(double freeboard, bool strong, bool ladder = false)
        {
            ShipLayout layout = Sims.LowDeck(freeboard);
            if (ladder)
            {
                ShipLadder hung = new ShipLadder();
                hung.Platform = 0;
                hung.From = new Vec2(Along - 1.0, layout.Platforms[0].Area.End.Y);
                hung.To = new Vec2(Along + 1.0, layout.Platforms[0].Area.End.Y);
                layout.Ladders = new List<ShipLadder> { hung };
            }

            MatchSim sim = Sims.KindSim(TestData.StrongArms(), strong, 2, layout);
            Sims.Place(sim, 1, new Vec3(-12.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(Along, 0.0, OutsideZ));
            return sim;
        }

        /// <summary>
        /// The tick seat 0 of a sim climbs out on, pressing toward the deck for up to so many
        /// ticks; -1 if it never does.
        /// </summary>
        private static int ClimbedOut(MatchSim sim, int ticks)
        {
            for (int tick = 0; tick < ticks; tick++)
            {
                foreach (SimEvent simEvent in Sims.Step(sim, Sims.Frame(0, TowardPort)))
                {
                    if (simEvent.Kind == SimEvent.EventKind.ClimbedOut && simEvent.Seat == 0)
                    {
                        return simEvent.Tick;
                    }
                }
            }

            return -1;
        }

        /// <summary>
        /// A seat with Strong arms climbs onto a deck edge a hair under its kind's reach out of the
        /// sea — one at the reach exactly stands a rounding past it, the ship's pose being single
        /// precision, as one at the brawl rules' own reach does — and not onto one a little higher.
        /// Without them, an edge a hair under the brawl rules' reach is in reach, and one a hair
        /// under Strong arms' is not.
        /// </summary>
        [Test]
        public void AStrongArmsSeatClimbsOntoALedgeAsHighAsItsReach()
        {
            double reach = TestData.StrongArms().ClimbReach;
            double theirs = TestData.Rules().ClimbReach;
            Assert.That(reach, Is.GreaterThan(theirs), "Strong arms reach higher than the brawl rules");

            // How high the edge stands, whether the swimmer has Strong arms, and whether it climbs.
            (double Edge, bool Strong, bool Climbs)[] cases =
            {
                (theirs - 0.05, false, true), (reach - 0.01, false, false), (reach - 0.01, true, true), (reach + 0.05, true, false),
            };
            foreach ((double edge, bool strong, bool climbs) in cases)
            {
                MatchSim sim = Beside(edge, strong);
                int climbedOut = ClimbedOut(sim, 3 * Ticks.Rate);
                PlayerState swimmer = sim.State.Seats[0];
                string what = "a " + edge + " m edge, Strong arms " + strong;
                if (climbs)
                {
                    Assert.That(climbedOut, Is.GreaterThan(-1), what + ": up onto the deck");
                    Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), what);
                    Assert.That(swimmer.Pos.Y, Is.EqualTo(0.0), what);
                }
                else
                {
                    Assert.That(climbedOut, Is.EqualTo(-1), what + ": out of reach");
                    Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), what + ": still in the sea");
                }
            }
        }

        /// <summary>
        /// Up a ladder 3 m out of the sea a climb takes the rise over the climber's pace: 2 s, 60
        /// ticks, at the brawl rules' 1.5 m/s; with Strong arms, at its kind's times that — 1.5 as
        /// shipped — 1⅓ s, 40 ticks.
        /// </summary>
        [Test]
        public void AStrongArmsSeatClimbsALadderAtItsKindsPace()
        {
            BrawlRules rules = TestData.Rules();
            double pace = TestData.StrongArms().LadderSpeedMult;
            List<int> took = new List<int>();
            foreach (bool strong in new[] { false, true })
            {
                MatchSim sim = Beside(3.0, strong, true);
                double speed = rules.LadderSpeed * (strong ? pace : 1.0);
                took.Add(ClimbedOut(sim, 3 * Ticks.Rate));
                Assert.That(took[took.Count - 1], Is.EqualTo(Ticks.FromSeconds(3.0 / speed)), "Strong arms " + strong);
                Assert.That(sim.State.Seats[0].Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "Strong arms " + strong);
            }

            Assert.That(took[1], Is.LessThan(took[0]), "faster with Strong arms");
        }

        /// <summary>
        /// Onto a ledge 0.4 m out of the sea, Strong arms climbs no quicker than anyone: the climb
        /// takes climb_time whoever climbs. And a shove landing on a climber with them knocks it
        /// back in colder by climb_penalty, as it does anyone.
        /// </summary>
        [Test]
        public void TheClimbsLeastTimeAndTheCostOfBeingKnockedBackInStayTheSame()
        {
            BrawlRules rules = TestData.Rules();
            int least = Ticks.FromSeconds(rules.ClimbTime);
            foreach (bool strong in new[] { false, true })
            {
                MatchSim sim = Beside(0.4, strong);
                Assert.That(ClimbedOut(sim, 3 * Ticks.Rate), Is.EqualTo(least), "Strong arms " + strong);
                MatchSim shoved = Beside(0.4, strong);
                Sims.Place(shoved, 1, new Vec3(Along, 0.0, OutsideZ - 1.2), 90.0);
                PlayerState climber = shoved.State.Seats[0];
                InputFrame climb = Sims.Frame(0, TowardPort);
                Dictionary<int, InputFrame> press = Sims.Frames(climb, Sims.Frame(1));
                Sims.Step(shoved, press, 4);
                Assert.That(climber.IsClimbing(), Is.True, "Strong arms " + strong + ": it started up");
                double cold = climber.Cold;
                InputFrame shove = Sims.Frame(1, Vec2.Zero, InputFrame.Shove);
                Sims.Step(shoved, Sims.Frames(climb, shove));
                bool knocked = false;
                for (int tick = 0; tick < least; tick++)
                {
                    foreach (SimEvent simEvent in Sims.Step(shoved, press))
                    {
                        knocked = knocked || simEvent.Kind == SimEvent.EventKind.KnockedBackIn;
                    }

                    if (knocked)
                    {
                        break;
                    }
                }

                Assert.That(knocked, Is.True, "Strong arms " + strong + ": knocked back in");
                double lost = cold - climber.Cold;
                Assert.That(lost, Is.EqualTo(rules.ClimbPenalty).Within(0.0001), "Strong arms " + strong + ": its cost");
            }
        }
    }
}
