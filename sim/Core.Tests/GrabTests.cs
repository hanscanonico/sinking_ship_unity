using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_grab.gd, test for test. Grabbing (#273): one
    /// Grab button takes the nearest prop in reach that can be held, and pressed again lets it
    /// go. A prop's holder is the one truth of who holds what.
    /// </summary>
    public class GrabTests
    {
        private const int Grab = InputFrame.Grab;

        /// <summary>A match of so many seats on the flat deck carrying some props and nothing else.</summary>
        private static MatchSim With(int seats, params ShipProp[] props)
        {
            return Sims.Sim(seats, null, TestData.Crated(new List<ShipProp>(props)));
        }

        private static InputFrame Grabbing(int seat)
        {
            return Sims.Frame(seat, Vec2.Zero, Grab);
        }

        private static void Near(Vec3 got, Vec3 expected, double within, string what)
        {
            Assert.That(got.X, Is.EqualTo(expected.X).Within(within), what);
            Assert.That(got.Y, Is.EqualTo(expected.Y).Within(within), what);
            Assert.That(got.Z, Is.EqualTo(expected.Z).Within(within), what);
        }

        [Test]
        public void AGrabPressTakesALifebuoyInReach()
        {
            MatchSim sim = With(1, TestData.Lifebuoy(new Vec3(1.0, 0.0, 0.0)));
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            List<SimEvent> events = Sims.Step(sim, Grabbing(0));
            PropState ring = sim.State.Props[0];
            Assert.That(ring.Body, Is.EqualTo(PropState.PropBody.Held), "in its hands");
            Assert.That(ring.Holder, Is.EqualTo(0));
            List<SimEvent> grabbed = Sims.Of(events, SimEvent.EventKind.PropGrabbed);
            Assert.That(grabbed.Count, Is.EqualTo(1));
            Assert.That(grabbed[0].Seat, Is.EqualTo(0));
            Assert.That(grabbed[0].Prop, Is.EqualTo(0));
        }

        [Test]
        public void GrabPressedAgainLetsGoAtTheFeet()
        {
            MatchSim sim = With(1, TestData.Lifebuoy(new Vec3(1.0, 0.0, 0.0)));
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Step(sim, Grabbing(0));
            Sims.Step(sim, Sims.Frame(0));
            Sims.Place(sim, 0, new Vec3(-5.0, 0.0, 1.0), 0.0);
            List<SimEvent> events = Sims.Step(sim, Grabbing(0));
            PropState ring = sim.State.Props[0];
            Assert.That(ring.Holder, Is.EqualTo(-1), "out of its hands");
            List<SimEvent> letGo = Sims.Of(events, SimEvent.EventKind.PropLetGo);
            Assert.That(letGo.Count, Is.EqualTo(1));
            Assert.That(letGo[0].Seat, Is.EqualTo(0));
            Assert.That(letGo[0].Prop, Is.EqualTo(0));
            Sims.Step(sim, Sims.Frame(0), 3);
            Assert.That(ring.Body, Is.EqualTo(PropState.PropBody.Grounded), "on the deck");
            Near(ring.Pos, new Vec3(-5.0, 0.0, 1.0), 0.001, "where it stood");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropGrabbed), Is.Empty, "no grab on a let-go");
        }

        /// <summary>
        /// A prop that is not solid is no surface and no blocker, and a shove never lands on
        /// it: bodies walk through it.
        /// </summary>
        [Test]
        public void ALifebuoyOnTheDeckIsWalkedThroughAndNeverShoved()
        {
            MatchSim sim = With(1, TestData.Lifebuoy(new Vec3(0.0, 0.0, 0.0)));
            Sims.Place(sim, 0, new Vec3(-2.0, 0.0, 0.0), 0.0);
            PlayerState player = sim.State.Seats[0];
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                events.AddRange(Sims.Step(sim, Sims.Frame(0, Vec2.Right)));
                Assert.That(player.Surface, Is.EqualTo(0), "never on its lid: on the deck");
            }

            Assert.That(player.Pos.X, Is.GreaterThan(2.0), "walked on through it");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropHit), Is.Empty);
            PropState ring = sim.State.Props[0];
            Assert.That(ring.Pos, Is.EqualTo(Vec3.Zero), "where it lay");
            Sims.Place(sim, 0, new Vec3(-1.0, 0.0, 0.0), 0.0);
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Shove));
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            Assert.That(ring.Pos, Is.EqualTo(Vec3.Zero), "a shove never lands on it");
            Assert.That(ring.ShovedBy, Is.EqualTo(-1));
        }

        /// <summary>
        /// Two seats pressing Grab at one prop on one tick: the nearer takes it, the other
        /// nothing; of two as near, the lower seat.
        /// </summary>
        [Test]
        public void TheNearerBrawlerWinsATiedGrabThenTheLowerSeat()
        {
            MatchSim sim = With(2, TestData.Lifebuoy(new Vec3(0.0, 0.0, 0.0)));
            Sims.Place(sim, 0, new Vec3(-1.05, 0.0, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(0.95, 0.0, 0.0), 180.0);
            List<SimEvent> events = Sims.Step(sim, Sims.Frames(Grabbing(0), Grabbing(1)));
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(1), "the nearer one");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropGrabbed).Count, Is.EqualTo(1), "and only it");

            MatchSim even = With(2, TestData.Lifebuoy(new Vec3(0.0, 0.0, 0.0)));
            Sims.Place(even, 0, new Vec3(-1.0, 0.0, 0.0), 0.0);
            Sims.Place(even, 1, new Vec3(1.0, 0.0, 0.0), 180.0);
            Sims.Step(even, Sims.Frames(Grabbing(1), Grabbing(0)));
            Assert.That(even.State.Props[0].Holder, Is.EqualTo(0), "as near: the lower seat");
        }

        /// <summary>Of two props as near, a press takes the lower; one is all a body holds.</summary>
        [Test]
        public void APressTakesTheNearerPropThenTheLowerAndOnlyOne()
        {
            ShipProp near = TestData.Lifebuoy(new Vec3(0.9, 0.0, 0.3));
            ShipProp nearer = TestData.Lifebuoy(new Vec3(0.9, 0.0, -0.1));
            MatchSim sim = With(1, near, nearer);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Props[1].Holder, Is.EqualTo(0), "the nearer of two");
            Assert.That(sim.State.Props[0].Body, Is.EqualTo(PropState.PropBody.Grounded), "and not the other");

            MatchSim twin = With(
                1, TestData.Lifebuoy(new Vec3(0.9, 0.0, 0.2)), TestData.Lifebuoy(new Vec3(0.9, 0.0, -0.2)));
            Sims.Place(twin, 0, Vec3.Zero, 0.0);
            Sims.Step(twin, Grabbing(0));
            Assert.That(twin.State.Props[0].Holder, Is.EqualTo(0), "as near: the lower prop");
            Assert.That(twin.State.Props[1].Holder, Is.EqualTo(-1));
        }

        [Test]
        public void AGrabNeedsThePropInReachInFrontAndAtHandHeight()
        {
            BrawlRules rules = TestData.Rules();
            double edge = rules.BodyRadius + new PropKinds(TestData.Root).Named("lifebuoy")!.Radius + rules.GrabReach;
            Vec3[] places =
            {
                new Vec3(edge - 0.01, 0.0, 0.0),
                new Vec3(edge + 0.01, 0.0, 0.0),
                new Vec3(-1.0, 0.0, 0.0),
                new Vec3(1.0, 0.0, 0.0),
                new Vec3(1.0, 0.0, 0.0),
                new Vec3(1.0, rules.BodyHeight + 0.01, 0.0),
            };
            double[] facings = { 0.0, 0.0, 0.0, rules.GrabConeDeg - 1.0, rules.GrabConeDeg + 1.0, 0.0 };
            int[] holders = { 0, -1, -1, 0, -1, -1 };
            string[] cases =
            {
                "within grab_reach of both edges",
                "beyond it",
                "behind",
                "inside the cone",
                "outside it",
                "over its head",
            };
            for (int index = 0; index < cases.Length; index++)
            {
                MatchSim sim = With(1, TestData.Lifebuoy(places[index]));
                Sims.Place(sim, 0, Vec3.Zero, facings[index]);
                sim.State.Props[0].Body = PropState.PropBody.Hung;
                Sims.Step(sim, Grabbing(0));
                Assert.That(sim.State.Props[0].Holder, Is.EqualTo(holders[index]), cases[index]);
            }
        }

        /// <summary>Grabbing is never a way out of a hit, a swim or a shove.</summary>
        [Test]
        public void NoGrabWhileStaggeredFrozenSwimmingOrShoving()
        {
            string[] whats =
            {
                "staggered", "frozen", "in the air", "swimming", "climbing", "winding up", "recovering",
            };
            foreach (string what in whats)
            {
                MatchSim sim = With(1, TestData.Lifebuoy(new Vec3(1.0, 0.0, 0.0)));
                Sims.Place(sim, 0, Vec3.Zero, 0.0);
                PlayerState player = sim.State.Seats[0];
                switch (what)
                {
                    case "staggered":
                        player.StaggerTicks = 5;
                        break;
                    case "frozen":
                        player.Hitstop = 5;
                        break;
                    case "in the air":
                        player.Body = PlayerState.PlayerBody.Airborne;
                        break;
                    case "swimming":
                        player.Body = PlayerState.PlayerBody.Swimming;
                        break;
                    case "climbing":
                        player.Body = PlayerState.PlayerBody.Swimming;
                        player.ClimbLeft = 5;
                        break;
                    case "winding up":
                        player.Action = PlayerState.PlayerAction.Windup;
                        break;
                    case "recovering":
                        player.Action = PlayerState.PlayerAction.Recovery;
                        break;
                }

                Sims.Step(sim, Grabbing(0));
                Assert.That(sim.State.Props[0].Holder, Is.EqualTo(-1), what);
            }
        }

        /// <summary>
        /// The HUD's prompt asks GrabReach.WouldPress of the snapshot it draws: the prop it
        /// names is the one the next press takes, and with the hands full it names none to take
        /// but the one to let go of.
        /// </summary>
        [Test]
        public void TheReachQueryNamesWhatTheNextPressTakes()
        {
            Vec3[] places = { Vec3.Zero, new Vec3(-2.0, 0.0, 0.0), Vec3.Zero };
            double[] facings = { 0.0, 180.0, 90.0 };
            for (int index = 0; index < places.Length; index++)
            {
                List<ShipProp> props = new List<ShipProp>
                {
                    TestData.Lifebuoy(new Vec3(1.0, 0.0, 0.6)),
                    TestData.Lifebuoy(new Vec3(1.0, 0.0, -0.4)),
                    TestData.Lifebuoy(new Vec3(-3.0, 0.0, 0.0)),
                };
                ShipLayout layout = TestData.Crated(props);
                GrabReach reach = new GrabReach(layout, TestData.Rules());
                MatchSim sim = Sims.Sim(1, null, layout);
                Sims.Place(sim, 0, places[index], facings[index]);
                Sims.Step(sim, Sims.Frame(0));
                GrabReach.Pressed named = reach.WouldPress(sim.Snapshot(), 0, sim.Surfaces);
                Sims.Step(sim, Grabbing(0));
                int taken = -1;
                foreach (PropState crate in sim.State.Props)
                {
                    if (crate.Holder == 0)
                    {
                        taken = crate.Prop;
                    }
                }

                Assert.That(
                    named.Prop, Is.EqualTo(taken), "at " + TestData.Text(places[index]) + " facing " + facings[index]);
                if (taken != -1)
                {
                    GrabReach.Pressed full = reach.WouldPress(sim.Snapshot(), 0, sim.Surfaces);
                    Assert.That(full.Prop, Is.EqualTo(-1), "its hands full: it lets go");
                    Assert.That(full.LetGo, Is.EqualTo(taken), "its hands full: it lets go");
                }
            }
        }

        /// <summary>
        /// A ring afloat at hand — knocked loose where the water rises — is taken off the water
        /// by a body standing beside it, as one lying on the deck is.
        /// </summary>
        [Test]
        public void AGrabTakesAFloatingRingAtHand()
        {
            MatchSim sim = With(1, TestData.Lifebuoy(new Vec3(1.0, 0.0, 0.0)));
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            sim.State.Props[0].Body = PropState.PropBody.Floating;
            Sims.Step(sim, Grabbing(0));
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(0));
        }
    }
}
