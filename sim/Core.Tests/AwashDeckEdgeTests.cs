using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_awash_deck_edge.gd, test for test. A deck the
    /// sea stands over deep enough to swim in is a floor to a swimmer coming in over its edge
    /// from the open sea: it floats over the edge and onto the deck. The water still rising
    /// under it — as it does all through a sinking — it was put its own height under that deck
    /// instead, the deck it had just come onto read as the ceiling over its head, and swam on
    /// under the deck: through her side, where the deck's edge is all that stands between the
    /// sea and the space under it.
    /// </summary>
    public class AwashDeckEdgeTests
    {
        private static readonly Vec2 TowardPort = new Vec2(0.0, -1.0);

        /// <summary>The flat deck's starboard edge, and the tug's towing deck's.</summary>
        private const double EdgeZ = 4.0;

        /// <summary>
        /// Where the tug's starboard ladder stands along her (x -10 to -9), her towing deck
        /// there a slab from z -4 to 4 over her engine room, whose side wall stands inboard at
        /// z 2.6 to 2.8.
        /// </summary>
        private const double LadderX = -9.5;

        /// <summary>
        /// How far over the deck the sea stands as a test begins, and how fast it rises, m/s:
        /// the tug's own, 57 s into seed 3's fast sinking.
        /// </summary>
        private const double Awash = 0.6;
        private const double Rising = 0.15;

        /// <summary>
        /// A sinking of a layout's held level, the sea Rising from Awash over her main deck,
        /// the cells named in flooded filled to it: test data, as HeldPose is.
        /// </summary>
        private sealed class RisingSea : SinkSchedule
        {
            private readonly ShipLayout _layout;
            private readonly string[] _flooded;

            public RisingSea(ShipLayout layout, params string[] flooded)
                : base(TestData.Calm(), 0.0, new SimRng())
            {
                _layout = layout;
                _flooded = flooded;
            }

            protected override ShipPose Posed(int tick)
            {
                double sea = Awash + (Rising * tick * Ticks.SecondsPerTick);
                Dictionary<string, double[]> waters = new Dictionary<string, double[]>();
                foreach (string cell in _flooded)
                {
                    waters[cell] = new[] { sea };
                }

                return HeldPose.Flooded(_layout, sea, waters);
            }
        }

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        /// <summary>
        /// Steps a sim 3 s with seat 0 pressing a way, a swimmer come to the edge at EdgeZ of a
        /// deck at height 0 from the sea to starboard of it: at every tick it is in the sea
        /// beside the deck or on the deck, never under it; and it ends on the deck, its whole
        /// circle past the edge. where names the case.
        /// </summary>
        private static void Boards(MatchSim sim, Vec2 press, string where)
        {
            BrawlRules rules = Rules();
            PlayerState swimmer = sim.State.Seats[0];
            swimmer.Cold = 100.0;
            int under = 0;
            double lowest = double.PositiveInfinity;
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                double before = swimmer.Pos.Y;
                Sims.Step(sim, Sims.Frame(0, press));
                if (swimmer.Pos.Z <= EdgeZ && swimmer.Pos.Y < -0.001)
                {
                    under += 1;
                    lowest = SimMath.Min(lowest, swimmer.Pos.Y);
                }

                Assert.That(
                    swimmer.Pos.Y, Is.GreaterThan(before - rules.StepHeight), where + ", tick " + tick + ": no drop");
            }

            Assert.That(under, Is.EqualTo(0), where + ": never under the deck (lowest " + lowest + ")");
            Assert.That(swimmer.Pos.Z, Is.LessThan(EdgeZ - rules.BodyRadius), where + ": over the edge");
            Assert.That(swimmer.Pos.Y, Is.EqualTo(0.0).Within(0.0001), where + ": on the deck");
            Assert.That(swimmer.IsOut(), Is.False, where + ": still in");
        }

        [Test]
        public void ASwimmerSteeringIntoAnAwashDeckSEdgeComesOntoTheDeck()
        {
            // The flat deck as the top of a solid hull, and as a slab over a hold: the sea over
            // it and rising, a swimmer at the surface beside it steers into its edge.
            Dictionary<string, ShipLayout> layouts = new Dictionary<string, ShipLayout>
            {
                { "a solid hull", TestData.Layout("flat_deck") }, { "a slab", TestData.BelowDecks() },
            };
            foreach (KeyValuePair<string, ShipLayout> kind in layouts)
            {
                ShipLayout layout = kind.Value;
                double sea = layout.Freeboard + Awash;
                SinkScenario rising = TestData.ScenarioOf(
                    new[] { new[] { 0.0, sea, 0.0, 0.0 }, new[] { 3.0, sea + (3.0 * Rising), 0.0, 0.0 } });
                MatchSim sim = Sims.Sim(1, rising, layout);
                Sims.Swim(sim, 0, new Vec3(LadderX, 0.0, EdgeZ + 0.8));
                Boards(sim, TowardPort, kind.Key);
            }
        }

        /// <summary>
        /// The tug as she is 57 s into seed 3's fast sinking, level: the sea 0.6 m over her
        /// towing deck and rising, the deck's own cell full to it, a swimmer alongside at her
        /// starboard ladder pressing in. Nothing of hers stands between the sea and the space
        /// under that deck's edge: put under the deck, it swam in to her engine room's wall and
        /// was held there.
        /// </summary>
        [Test]
        public void ASwimmerAtTheTugSAwashTowingDeckComesAboard()
        {
            ShipLayout tug = TestData.Layout("tug");
            MatchSim sim = Sims.Sim(2, null, tug);
            sim.Schedule = new RisingSea(tug, "towing_deck");
            sim.Surfaces.Honour(sim.Pose());
            Sims.Place(sim, 1, new Vec3(8.0, 2.4, 0.0));
            Sims.Swim(sim, 0, new Vec3(LadderX, 0.0, EdgeZ + 0.8));
            PlayerState swimmer = sim.State.Seats[0];
            Assert.That(swimmer.Pos.Y, Is.EqualTo(Awash - Rules().SwimDepth).Within(0.0001), "afloat in the sea");
            Boards(sim, TowardPort, "the tug's towing deck");
            int deck = TestData.PlatformNamed(tug, "towing deck");
            Assert.That(
                sim.Surfaces.Under(swimmer.Pos, Rules().StepHeight), Is.EqualTo(deck), "on her towing deck");
        }

        /// <summary>
        /// What #792 took out stays out: a swimmer deep under the tug's towing deck, or sunk
        /// half through it, is thrown to none of its edges — no farther in a tick than it swims
        /// — with the sea rising over the deck as above.
        /// </summary>
        [Test]
        public void ASwimmerUnderOrSunkThroughTheAwashDeckIsNotThrownSideways()
        {
            BrawlRules rules = Rules();
            Dictionary<string, Vec3> places = new Dictionary<string, Vec3>
            {
                { "deep under the deck", new Vec3(LadderX, -2.0, 3.4) },
                { "its head through the deck", new Vec3(LadderX, -1.0, 3.4) },
                { "sunk half through the deck", new Vec3(-10.5, -0.5, 1.0) },
            };
            double stride = (rules.SwimSpeed * Ticks.SecondsPerTick) + 0.001;
            foreach (KeyValuePair<string, Vec3> place in places)
            {
                foreach (Vec2 press in new[] { Vec2.Zero, TowardPort })
                {
                    ShipLayout tug = TestData.Layout("tug");
                    MatchSim sim = Sims.Sim(2, null, tug);
                    sim.Schedule = new RisingSea(tug, "towing_deck");
                    sim.Surfaces.Honour(sim.Pose());
                    Sims.Place(sim, 1, new Vec3(8.0, 2.4, 0.0));
                    Sims.Swim(sim, 0, place.Value);
                    PlayerState swimmer = sim.State.Seats[0];
                    swimmer.Pos = swimmer.Pos.WithY(place.Value.Y).Held();
                    swimmer.Cold = 100.0;
                    string where = place.Key + ", pressing " + press;
                    for (int tick = 0; tick < Ticks.Rate; tick++)
                    {
                        Vec3 before = swimmer.Pos;
                        Sims.Step(sim, Sims.Frame(0, press));
                        double moved = SimMath.RoundToSingle(
                            new Vec2(swimmer.Pos.X - before.X, swimmer.Pos.Z - before.Z).Held().Length());
                        Assert.That(
                            moved, Is.LessThanOrEqualTo(stride), where + ", tick " + tick + ": never thrown sideways");
                    }

                    Assert.That(
                        SimMath.Abs(swimmer.Pos.Z), Is.LessThan(EdgeZ), where + ": inside her deck's edges still");
                }
            }
        }
    }
}
