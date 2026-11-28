using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_deck_seams.gd: every test of it. Pieces
    /// that meet hold a body back as one (#566): where two decks, or a deck and a wall, meet
    /// with their faces flush, the end of one is a seam in their one edge, not a corner, and
    /// a body beside it is held square off the edge alone. A corner of one inside another
    /// holds nothing back either. Their edge's true ends, a face stepped back, and the
    /// outside of two walls meeting in an L still hold a body as corners do.
    /// The Godot suite asks the extension the same and holds the two alike; the extension is
    /// not ported, so here it is the one path.
    /// </summary>
    public class DeckSeamsTests
    {
        /// <summary>A deck a body cannot step onto, its top over the feet; every piece here stands that high.</summary>
        private const double High = 1.0;

        private static readonly Vec3 Feet = Vec3.Zero;

        private readonly BrawlRules _rules = TestData.Rules();

        /// <summary>Some platforms as decks High up, some walls as box blockers as high.</summary>
        private static ShipLayout Layout(Rect2[] platforms, Rect2[]? walls = null)
        {
            ShipLayout layout = new ShipLayout();
            List<ShipPlatform> decks = new List<ShipPlatform>();
            foreach (Rect2 area in platforms)
            {
                ShipPlatform deck = new ShipPlatform();
                deck.Name = "deck";
                deck.Area = area;
                deck.Height = High;
                decks.Add(deck);
            }

            layout.Platforms = decks;
            List<ShipBlocker> blockers = new List<ShipBlocker>();
            foreach (Rect2 area in walls ?? new Rect2[0])
            {
                ShipBlocker wall = new ShipBlocker();
                wall.Shape = ShipBlocker.BlockerShape.Box;
                wall.Area = area;
                wall.Bottom = 0.0;
                wall.Top = High;
                blockers.Add(wall);
            }

            layout.Blockers = blockers;
            return layout;
        }

        /// <summary>What holds back a body at (x, z) on a layout's Surfaces.</summary>
        private List<Surfaces.Contact> Held(ShipLayout layout, double x, double z)
        {
            Vec3 at = (Feet + new Vec3(x, 0.0, z).Held()).Held();
            Surfaces reference = TestData.Surfaces(layout);
            return reference.ObstacleContacts(at, _rules.BodyRadius, _rules.BodyHeight, _rules.StepHeight);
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

        private static void AssertSquare(List<Surfaces.Contact> contacts, Vec2 normal, double depth)
        {
            Assert.That(contacts.Count, Is.EqualTo(1), "held once: " + Told(contacts));
            if (contacts.Count == 1)
            {
                Assert.That(contacts[0].Normal.IsEqualApprox(normal), Is.True, "square off: " + Told(contacts));
                Assert.That(contacts[0].Depth, Is.EqualTo(depth).Within(1e-5), "as deep as the edge");
            }
        }

        [Test]
        public void TwoDecksFlushEndToEndHoldABodySquareOffTheirOneEdge()
        {
            ShipLayout layout = Layout(new[] { new Rect2(-2, -2, 2, 2), new Rect2(0, -2, 2, 2) });

            // Beside the seam on either side, its circle over the other deck's end: the edge alone.
            AssertSquare(Held(layout, -0.2, 0.3), new Vec2(0, 1), 0.1);
            AssertSquare(Held(layout, 0.2, 0.3), new Vec2(0, 1), 0.1);
            AssertSquare(Held(layout, 0.0, 0.3), new Vec2(0, 1), 0.1);

            // And from the side the decks meet along, across the seam's other face.
            ShipLayout beside = Layout(new[] { new Rect2(-2, -2, 2, 2), new Rect2(-2, 0, 2, 2) });
            AssertSquare(Held(beside, 0.3, -0.2), new Vec2(1, 0), 0.1);
        }

        [Test]
        public void TheEndsOfTheirOneEdgeStillHoldAsCorners()
        {
            ShipLayout layout = Layout(new[] { new Rect2(-2, -2, 2, 2), new Rect2(0, -2, 2, 2) });
            List<Surfaces.Contact> contacts = Held(layout, 2.2, 0.2);
            Assert.That(contacts.Count, Is.EqualTo(1));
            Assert.That(contacts[0].Normal.IsEqualApprox(new Vec2(1, 1).Normalized().Held()), Is.True);
            Assert.That(contacts[0].Depth, Is.EqualTo(0.4 - SimMath.Sqrt(0.08)).Within(1e-5));
        }

        [Test]
        public void AFaceSteppedBackLeavesTheCornerStanding()
        {
            // The second deck's face 2.5 cm back of the first's, as F deck's wall stands under E
            // deck's edge by ramp 52: a real step, its corner a corner.
            ShipLayout layout = Layout(new[] { new Rect2(-2, -2, 2, 1.975), new Rect2(0, -2, 2, 2) });
            List<Surfaces.Contact> contacts = Held(layout, -0.2, 0.3);
            Assert.That(contacts.Count, Is.EqualTo(2), "the stepped face and the corner: " + Told(contacts));

            // Stepped back within a millimetre, it is one face.
            ShipLayout flush = Layout(new[] { new Rect2(-2, -2, 2, 1.9995), new Rect2(0, -2, 2, 2) });
            Assert.That(Held(flush, -0.2, 0.3).Count, Is.EqualTo(1), "within SEAM, one edge");
        }

        [Test]
        public void AWallFlushWithADeckHoldsAsOneEdgeWithIt()
        {
            ShipLayout layout = Layout(new[] { new Rect2(-2, -2, 2, 2) }, new[] { new Rect2(0, -0.1, 2, 0.1) });
            AssertSquare(Held(layout, -0.2, 0.3), new Vec2(0, 1), 0.1);
            AssertSquare(Held(layout, 0.2, 0.3), new Vec2(0, 1), 0.1);
        }

        [Test]
        public void ACornerUnderADeckHoldsNothingBack()
        {
            // A wall's end under a deck's edge, 2.5 cm in from it.
            ShipLayout layout = Layout(new[] { new Rect2(-2, -2, 2, 2) }, new[] { new Rect2(-1.0, -1.0, 0.1, 0.975) });
            AssertSquare(Held(layout, -0.7, 0.3), new Vec2(0, 1), 0.1);
        }

        [Test]
        public void TwoWallsMeetingInAnLHoldRoundItsOutsideCorner()
        {
            ShipLayout layout = Layout(new Rect2[0], new[] { new Rect2(0, 0, 3, 0.1), new Rect2(0, 0, 0.1, 3) });
            List<Surfaces.Contact> contacts = Held(layout, -0.2, -0.2);
            Assert.That(contacts.Count, Is.EqualTo(1), "one corner: " + Told(contacts));
            Assert.That(contacts[0].Normal.IsEqualApprox(new Vec2(-1, -1).Normalized().Held()), Is.True);

            // Inside the L, both walls' faces.
            Assert.That(Held(layout, 0.4, 0.4).Count, Is.EqualTo(2), "inside, both faces");
        }
    }
}
