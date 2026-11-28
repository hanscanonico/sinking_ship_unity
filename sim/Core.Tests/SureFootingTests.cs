using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_sure_footing.gd: Sure footing (#307, #317):
    /// a seat that took it holds idle on a tilted deck up to its kind's grip angle — 22° as
    /// shipped, where the brawl rules' give way past 14° — and walks a deck up to its kind's
    /// stand limit — 45°, where theirs stops at 35° (BonusRulesTests holds the data to them).
    /// The brace's hold, and the floor her walls become past it, stay the brawl rules'
    /// (brace_holds_to, 55°), the same for every seat: past its own stand limit a seat with it
    /// slides into the corner as anyone does, unless it braces.
    /// </summary>
    public class SureFootingTests
    {
        // Where on the flat deck each seat stands: seat 0, with Sure footing, well aft; seat 1,
        // without, as far forward; each 2 m starboard of her middle line, room to walk up a list
        // to starboard and to slide down it to her rail.
        private static readonly Vec3 SureAt = new Vec3(-8.0, 0.0, 2.0);
        private static readonly Vec3 BaseAt = new Vec3(8.0, 0.0, 2.0);

        /// <summary>Up the slope of a deck listing to starboard: toward port.</summary>
        private static readonly Vec2 Uphill = new Vec2(0.0, -1.0);

        /// <summary>
        /// A match of two on the flat deck lifted clear of the sea and held at so much list,
        /// starboard down, played with Sure footing: seat 0 with one standing at SureAt, seat 1
        /// without at BaseAt.
        /// </summary>
        private static MatchSim Listing(double heelDeg)
        {
            SinkScenario sinking = Sims.Tilted(0.0, heelDeg);
            MatchSim sim = Sims.KindSim(TestData.SureFooting(), true, 2, TestData.Layout("flat_deck"), sinking);
            Sims.Place(sim, 0, SureAt);
            Sims.Place(sim, 1, BaseAt);
            return sim;
        }

        /// <summary>
        /// On a deck listing past the brawl rules' grip angle and under its kind's — 20° as shipped
        /// — a seat with Sure footing standing idle holds where it stands, while one without it
        /// slides down to starboard.
        /// </summary>
        [Test]
        public void ASureFootedSeatHoldsIdleWhereASeatWithoutItSlides()
        {
            double heel = TestData.SureFooting().GripAngleDeg - 2.0;
            Assert.That(heel, Is.GreaterThan(TestData.Rules().GripAngleDeg), "past the brawl rules' grip angle");
            MatchSim sim = Listing(heel);
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), Sims.Frame(1)), 2 * Ticks.Rate);
            PlayerState sure = sim.State.Seats[0];
            PlayerState plain = sim.State.Seats[1];
            Assert.That(sure.Pos, Is.EqualTo(SureAt), "Sure footing: held where it stood");
            Assert.That(sure.Vel, Is.EqualTo(Vec3.Zero), "Sure footing: held where it stood");
            Assert.That(plain.Pos.Z, Is.GreaterThan(BaseAt.Z + 1.0), "without it: slid down to starboard");
            Assert.That(plain.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "sliding, not falling");
        }

        /// <summary>
        /// On a deck listing past the brawl rules' stand limit and under its kind's — 40° as shipped
        /// — a seat with Sure footing walks up the slope, the deck pulling at it all the way, while
        /// one without it walking the same way slides down it.
        /// </summary>
        [Test]
        public void ASureFootedSeatWalksUpADeckTooSteepForASeatWithoutIt()
        {
            double heel = TestData.SureFooting().StandLimitDeg - 5.0;
            Assert.That(heel, Is.GreaterThan(TestData.Rules().StandLimitDeg), "past the brawl rules' stand limit");
            MatchSim sim = Listing(heel);
            Sims.Step(sim, Sims.Frames(Sims.Frame(0, Uphill), Sims.Frame(1, Uphill)), Ticks.Rate);
            PlayerState sure = sim.State.Seats[0];
            PlayerState plain = sim.State.Seats[1];
            Assert.That(sure.Pos.Z, Is.LessThan(SureAt.Z - 3.0), "Sure footing: up the slope, toward port");
            Assert.That(plain.Pos.Z, Is.GreaterThan(BaseAt.Z + 1.0), "without it: down the slope, however it walks");
            foreach (PlayerState player in new[] { sure, plain })
            {
                Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "seat " + player.Seat + " on its feet");
            }
        }

        /// <summary>
        /// Past its kind's stand limit and under the brace's hold — 50° as shipped — a seat with
        /// Sure footing slides as one without it does, idle or walking up the slope: the same way,
        /// as fast. Braced, each holds where it stands: the brace holds to the brawl rules' angle
        /// for every seat, and her deck stays the floor for both until she tilts past it.
        /// </summary>
        [Test]
        public void PastItsStandLimitASureFootedSeatSlidesAsAnyDoesUnlessBraced()
        {
            double heel = TestData.SureFooting().StandLimitDeg + 5.0;
            Assert.That(heel, Is.LessThan(TestData.Rules().BraceHoldsTo), "under the brace's hold");

            // What both seats do, their walk and their buttons.
            (string What, Vec2 Move, int Buttons)[] cases =
            {
                ("idle", Vec2.Zero, 0), ("walking up", Uphill, 0), ("braced", Vec2.Zero, InputFrame.Brace),
            };
            foreach ((string what, Vec2 move, int buttons) in cases)
            {
                MatchSim sim = Listing(heel);
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, move, buttons), Sims.Frame(1, move, buttons)), Ticks.Rate / 2);
                PlayerState sure = sim.State.Seats[0];
                PlayerState plain = sim.State.Seats[1];
                Assert.That(sim.State.Up[0], Is.EqualTo((int)Faces.Up.Deck), what + ": her deck the floor for both");
                if (buttons == InputFrame.Brace)
                {
                    Assert.That(sure.Pos, Is.EqualTo(SureAt), "braced: both held");
                    Assert.That(plain.Pos, Is.EqualTo(BaseAt), "braced: both held");
                }
                else
                {
                    Assert.That(plain.Pos.Z, Is.GreaterThan(BaseAt.Z + 0.5), what + ": without it, down the slope");
                    Assert.That(sure.Pos.Z, Is.EqualTo(plain.Pos.Z).Within(1e-5), what + ": with it, as far");
                    Assert.That(sure.Vel.X, Is.EqualTo(plain.Vel.X).Within(1e-5), what + ": as fast");
                    Assert.That(sure.Vel.Y, Is.EqualTo(plain.Vel.Y).Within(1e-5), what + ": as fast");
                    Assert.That(sure.Vel.Z, Is.EqualTo(plain.Vel.Z).Within(1e-5), what + ": as fast");
                }
            }
        }
    }
}
