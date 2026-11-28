using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_deck_slab_edges.gd, test for test. A deck
    /// over another is a slab, and a slab holds a body back at its edge only: a body or a prop
    /// there, wholly in under its area — its head a hair through it, or sunk through it — is
    /// under the deck, not in it, and is never thrown out to the slab's nearest side, metres
    /// off through her walls. At its edge it holds a body as it did, a deck over none, the top
    /// of a solid hull, still puts out whatever is inside it, and a place a body might stand —
    /// a bot's look ahead — is still in the slab.
    /// The Godot suite asks the extension the same and holds the two alike; the extension is
    /// not ported, so here it is the one path.
    /// </summary>
    public class DeckSlabEdgesTests
    {
        /// <summary>The slab over the floor: too high to step onto, lower than a body is tall.</summary>
        private const double High = 1.0;

        /// <summary>The slab's area, well inside the floor's.</summary>
        private static readonly Rect2 Slab = new Rect2(-4.0, -4.0, 8.0, 8.0);

        private readonly BrawlRules _rules = TestData.Rules();

        /// <summary>A floor at 0 — when floored — and Slab as a deck High over it: test data.</summary>
        private static ShipLayout Layout(bool floored = true)
        {
            ShipLayout layout = new ShipLayout();
            List<ShipPlatform> decks = new List<ShipPlatform>();
            if (floored)
            {
                ShipPlatform floorDeck = new ShipPlatform();
                floorDeck.Name = "floor";
                floorDeck.Area = new Rect2(-10.0, -10.0, 20.0, 20.0);
                floorDeck.Height = 0.0;
                decks.Add(floorDeck);
            }

            ShipPlatform slab = new ShipPlatform();
            slab.Name = "slab";
            slab.Area = Slab;
            slab.Height = High;
            decks.Add(slab);
            layout.Platforms = decks;
            return layout;
        }

        /// <summary>
        /// What holds back a body with its feet at a point on a layout's Surfaces — there
        /// already, as the sim asks of one it moves, unless there is false.
        /// </summary>
        private List<Surfaces.Contact> Held(ShipLayout layout, Vec3 at, bool there = true)
        {
            double radius = _rules.BodyRadius;
            double height = _rules.BodyHeight;
            double step = _rules.StepHeight;
            Surfaces reference = TestData.Surfaces(layout);
            return reference.ObstacleContacts(
                at, radius, height, step, Surfaces.None, double.PositiveInfinity, -1.0, there);
        }

        private static string Told(List<Surfaces.Contact> contacts)
        {
            List<string> told = new List<string>();
            foreach (Surfaces.Contact contact in contacts)
            {
                told.Add(
                    "\"n" + TestData.Text(contact.Normal) + " d"
                    + contact.Depth.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) + "\"");
            }

            return "[" + string.Join(", ", told) + "]";
        }

        [Test]
        public void ABodyUnderASlabWellInsideItsAreaIsHeldByNoneOfItsEdges()
        {
            // On the floor under the middle of the slab, its head through it: four metres from any
            // edge of it.
            List<Surfaces.Contact> held = Held(Layout(), Vec3.Zero);
            Assert.That(held.Count, Is.EqualTo(0), "under the deck, at no edge of it: " + Told(held));
        }

        [Test]
        public void APlaceUnderASlabABodyWouldStandThroughItIsStillInIt()
        {
            // Asked of a place, not of a body there: a bot looking ahead is told it is in the deck.
            List<Surfaces.Contact> held = Held(Layout(), Vec3.Zero, false);
            Assert.That(held.Count, Is.EqualTo(1), "in the deck: " + Told(held));
            if (held.Count == 1)
            {
                Assert.That(held[0].Depth, Is.EqualTo(4.0 + _rules.BodyRadius).Within(1e-5));
            }
        }

        [Test]
        public void ASlabNeverMovesABodyUnderItFartherThanABodyOverlapsItsEdge()
        {
            ShipLayout layout = Layout();
            double widest = _rules.BodyRadius * 2.0;

            // Wherever it stands under the slab or beside it, and however deep its feet are under
            // the slab's top: never out to an edge farther off than its own width.
            foreach (double feet in new[] { 0.0, 0.3, High - _rules.StepHeight - 0.01 })
            {
                for (int stepX = 0; stepX < 21; stepX++)
                {
                    for (int stepZ = 0; stepZ < 21; stepZ++)
                    {
                        Vec3 at = new Vec3(-5.0 + (stepX * 0.5), feet, -5.0 + (stepZ * 0.5)).Held();
                        foreach (Surfaces.Contact contact in Held(layout, at))
                        {
                            Assert.That(
                                contact.Depth,
                                Is.LessThanOrEqualTo(widest),
                                "at " + TestData.Text(at) + ": " + TestData.Text(contact.Normal));
                        }
                    }
                }
            }
        }

        [Test]
        public void ABodyAtASlabSEdgeIsStillPushedOutOfIt()
        {
            ShipLayout layout = Layout();
            double radius = _rules.BodyRadius;

            // Its middle outside the edge, its circle over it.
            List<Surfaces.Contact> outside = Held(layout, new Vec3(4.2, 0.0, 0.0).Held());
            Assert.That(outside.Count, Is.EqualTo(1), "held once: " + Told(outside));
            if (outside.Count == 1)
            {
                Assert.That(outside[0].Normal.IsEqualApprox(Vec2.Right), Is.True);
                Assert.That(outside[0].Depth, Is.EqualTo(radius - 0.2).Within(1e-5));
            }

            // Its middle a tick's move in over the edge: out through that edge, all of it.
            List<Surfaces.Contact> over = Held(layout, new Vec3(3.9, 0.0, 0.0).Held());
            Assert.That(over.Count, Is.EqualTo(1), "held once: " + Told(over));
            if (over.Count == 1)
            {
                Assert.That(over[0].Normal.IsEqualApprox(Vec2.Right), Is.True);
                Assert.That(over[0].Depth, Is.EqualTo(radius + 0.1).Within(1e-5));
            }

            // The last of its circle still over the edge.
            List<Surfaces.Contact> last = Held(layout, new Vec3(0.0, 0.0, -4.0 + radius - 0.01).Held());
            Assert.That(last.Count, Is.EqualTo(1), "held once: " + Told(last));
            if (last.Count == 1)
            {
                Assert.That(last[0].Normal.IsEqualApprox(Vec2.Up), Is.True);
                Assert.That(last[0].Depth, Is.EqualTo((radius * 2.0) - 0.01).Within(1e-5));
            }
        }

        [Test]
        public void ADeckOverNoneStillPutsOutABodyInsideHerSolidHull()
        {
            // No floor under it: the top of a hull solid all the way down, and a body is in it.
            List<Surfaces.Contact> held = Held(Layout(false), new Vec3(3.0, 0.0, 0.0));
            Assert.That(held.Count, Is.EqualTo(1), "held once: " + Told(held));
            if (held.Count == 1)
            {
                Assert.That(held[0].Normal.IsEqualApprox(Vec2.Right), Is.True);
                Assert.That(held[0].Depth, Is.EqualTo(1.0 + _rules.BodyRadius).Within(1e-5));
            }
        }

        /// <summary>The flat deck's roof (Roofed): from x -2 to 2 across her beam.</summary>
        private static readonly Rect2 Roof = new Rect2(-2.0, -4.0, 4.0, 8.0);

        /// <summary>
        /// The flat deck carrying some props, with a roof so many metres over the deck over
        /// Roof: test data.
        /// </summary>
        private static ShipLayout Roofed(double roof, List<ShipProp>? props = null)
        {
            ShipLayout layout = TestData.Crated(props ?? new List<ShipProp>());
            ShipPlatform over = new ShipPlatform();
            over.Name = "roof";
            over.Area = Roof;
            over.Height = roof;
            layout.Platforms.Add(over);
            return layout;
        }

        [Test]
        public void ABodySunkThroughADeckComesDownUnderItWhereItWas()
        {
            double roof = 2.0;
            MatchSim sim = Sims.Sim(1, null, Roofed(roof));

            // Its feet half a metre under the roof's top, its head over it, two metres from
            // the roof's nearest side: a state a swimmer reading no water over a deck sinks
            // into.
            Vec3 start = new Vec3(0.0, roof - 0.5, 0.0);
            Sims.Fly(sim, 0, start, Vec3.Zero);
            PlayerState player = sim.State.Seats[0];
            int ticks = Ticks.FromSeconds(1.5);
            for (int tick = 0; tick < ticks; tick++)
            {
                Sims.Step(sim);
                Vec2 off = new Vec2(player.Pos.X - start.X, player.Pos.Z - start.Z);
                Assert.That(off.Length(), Is.LessThan(0.001), "never thrown sideways: at " + TestData.Text(player.Pos));
            }

            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "down on the deck under the roof");
            Assert.That(player.Pos.Y, Is.EqualTo(0.0).Within(0.0001));
        }

        [Test]
        public void ABodyJumpingUpUnderADeckComesDownWhereItJumped()
        {
            // A roof a jump reaches: its head stops against it (Movement.Ceilings), its feet
            // then the nearest float32 to roof less its height — which, with its height back
            // on, may be a hair over the roof's underside.
            foreach (double roof in new[] { 2.0, 2.1, 2.2, 2.3, 2.4, 2.5 })
            {
                MatchSim sim = Sims.Sim(1, null, Roofed(roof));
                Sims.Place(sim, 0, Vec3.Zero);
                PlayerState player = sim.State.Seats[0];
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump));
                int ticks = Ticks.FromSeconds(1.5);
                for (int tick = 0; tick < ticks; tick++)
                {
                    Sims.Step(sim, Sims.Frame(0));
                    Vec2 off = new Vec2(player.Pos.X, player.Pos.Z);
                    if (off.Length() >= 0.001)
                    {
                        Assert.Fail(
                            "under a roof at " + TestData.Text(roof) + ": thrown sideways to " + TestData.Text(player.Pos));
                        break;
                    }
                }

                Assert.That(
                    player.Body,
                    Is.EqualTo(PlayerState.PlayerBody.Grounded),
                    "down again under a roof at " + TestData.Text(roof));
            }
        }

        [Test]
        public void AChairAfloatPressedUnderADeckStaysUnderIt()
        {
            // The water over the deck rises past the roof: a chair afloat under it is pressed
            // under it (Hazards.Float), its top at the roof's underside — to the nearest
            // float32, a hair through it, as under a liner's C deck.
            foreach (double roof in new[] { 1.2, 1.3, 1.4, 1.5, 1.6 })
            {
                List<ShipProp> props = new List<ShipProp> { Sims.Chair(new Vec3(0.0, 0.0, 0.5)) };
                double edge = TestData.Layout("flat_deck").Freeboard;
                SinkScenario sinking = TestData.ScenarioOf(
                    new[] { new[] { 0.0, edge, 0.0, 0.0 }, new[] { 3.0, edge + roof - 0.1, 0.0, 0.0 } });
                MatchSim sim = Sims.Sim(1, sinking, Roofed(roof, props));
                Sims.Place(sim, 0, new Vec3(1.5, roof, 3.5));
                PropState chair = sim.State.Props[0];
                int ticks = Ticks.FromSeconds(5.0);
                for (int tick = 0; tick < ticks; tick++)
                {
                    Sims.Step(sim);
                    Vec2 off = new Vec2(chair.Pos.X, chair.Pos.Z - 0.5);
                    if (off.Length() >= 0.01)
                    {
                        Assert.Fail(
                            "under a roof at " + TestData.Text(roof) + ": thrown sideways to " + TestData.Text(chair.Pos));
                        break;
                    }
                }

                Assert.That(
                    chair.Body, Is.EqualTo(PropState.PropBody.Floating), "afloat under a roof at " + TestData.Text(roof));
                double height = new PropKinds(TestData.Root).Named("dining_chair")!.Height;
                Assert.That(chair.Pos.Y, Is.EqualTo(roof - height).Within(0.0001), "pressed under it");
            }
        }
    }
}
