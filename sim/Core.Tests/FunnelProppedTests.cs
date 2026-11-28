using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_funnel_propped.gd, test for test. A funnel
    /// that fell onto a deckhouse lies propped on it (FunnelRest), and holds a body back only
    /// where it is low enough to meet one (FallenFunnels): at its foot, never inside the
    /// house under it. The steamer's lay as a wall along the deck through her wheelhouse,
    /// 0.4 m off its side walls, and whoever it knocked down in there was held between the
    /// two for the rest of the match (#790). The steamer's funnel and wheelhouse, on the flat
    /// deck.
    /// </summary>
    public class FunnelProppedTests
    {
        private static readonly Vec3 Foot = new Vec3(-6.0, 0.0, 0.0);
        private const double Radius = 0.9;
        private const double Height = 5.0;

        /// <summary>The way it falls: toward her bow, onto the house.</summary>
        private static readonly Vec2 Along = new Vec2(1.0, 0.0);

        /// <summary>The house, its walls' outer faces, how thick they are and how high they stand.</summary>
        private static readonly Rect2 House = new Rect2(-4.0, -1.5, 3.0, 3.0);
        private const double Wall = 0.2;
        private const double WallTop = 2.2;

        /// <summary>
        /// In the house: its middle, clear of every wall; and against its side wall, where the
        /// strip's edge left 0.4 m for a body 0.8 m wide.
        /// </summary>
        private static readonly Vec3 Middle = new Vec3(-2.5, 0.0, 0.0);
        private static readonly Vec3 ByTheWall = new Vec3(-1.7, 0.0, 0.9).Held();

        /// <summary>Beside its foot, forward of where it stood and aft of the house.</summary>
        private static readonly Vec3 AtItsFoot = new Vec3(-4.9, 0.0, 0.5).Held();

        [Test]
        public void AFunnelProppedOnADeckhouseHoldsNobodyInsideIt()
        {
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = Felled(Layout(true));
            Assert.That(Contacts(surfaces, Middle, rules).Count, Is.EqualTo(0), "nothing in the room's middle");
            foreach (Surfaces.Contact contact in Contacts(surfaces, ByTheWall, rules))
            {
                Assert.That(contact.Depth, Is.LessThan(rules.BodyGive), "by its wall, held by the wall alone");
            }

            Vec3 port = Middle + new Vec3(0.0, 0.0, -1.0);
            Vec3 starboard = Middle + new Vec3(0.0, 0.0, 1.0);
            Assert.That(
                surfaces.Blocked(port, starboard, rules.BodyHeight, rules.StepHeight), Is.False, "nothing across the room");
        }

        [Test]
        public void AFunnelProppedOnADeckhouseStillHoldsABodyAtItsFoot()
        {
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = Felled(Layout(true));
            Assert.That(Contacts(surfaces, AtItsFoot, rules).Count, Is.GreaterThan(0), "where it leans low");
        }

        [Test]
        public void AFunnelWithNothingInItsWayHoldsABodyAllAlongIt()
        {
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = Felled(Layout(false));
            Assert.That(Contacts(surfaces, AtItsFoot, rules).Count, Is.GreaterThan(0), "at its foot");
            Assert.That(Contacts(surfaces, Middle, rules).Count, Is.GreaterThan(0), "where the house would stand");
            Vec3 tip = (Foot + new Vec3(Height - 0.1, 0.0, 0.0)).Held();
            Assert.That(Contacts(surfaces, tip, rules).Count, Is.GreaterThan(0), "at its top");
            Vec3 port = Middle + new Vec3(0.0, 0.0, -1.5);
            Vec3 starboard = Middle + new Vec3(0.0, 0.0, 1.5);
            Assert.That(
                surfaces.Blocked(port, starboard, rules.BodyHeight, rules.StepHeight), Is.True, "it lies across the way");
        }

        /// <summary>The flat deck with the funnel standing on it and, where housed, the house in its way.</summary>
        private static ShipLayout Layout(bool housed)
        {
            ShipLayout layout = TestData.OpenDeck();
            ShipFitting funnel = new ShipFitting();
            funnel.Kind = ShipFitting.FittingKind.Funnel;
            funnel.Name = "funnel";
            funnel.Base = Foot;
            funnel.Height = Height;
            funnel.Radius = Radius;
            List<ShipFitting> fittings = new List<ShipFitting> { funnel };
            layout.Structure = new ShipStructure();
            layout.Structure.Fittings = fittings;
            List<ShipBlocker> blockers = new List<ShipBlocker>();
            if (housed)
            {
                Vec2 inside = (House.Size - new Vec2(Wall, Wall)).Held();
                foreach (Rect2 area in new[]
                {
                    new Rect2(House.Position, new Vec2(Wall, House.Size.Y)),
                    new Rect2((House.Position + new Vec2(inside.X, 0.0)).Held(), new Vec2(Wall, House.Size.Y)),
                    new Rect2(House.Position, new Vec2(House.Size.X, Wall)),
                    new Rect2((House.Position + new Vec2(0.0, inside.Y)).Held(), new Vec2(House.Size.X, Wall)),
                })
                {
                    ShipBlocker wall = new ShipBlocker();
                    wall.Area = area;
                    wall.Bottom = 0.0;
                    wall.Top = WallTop;
                    blockers.Add(wall);
                }
            }

            layout.Blockers = blockers;
            return layout;
        }

        /// <summary>A layout as Surfaces has it with its funnel down, fallen toward the house.</summary>
        private static Surfaces Felled(ShipLayout layout)
        {
            Surfaces surfaces = TestData.Surfaces(layout);
            ShipPose pose = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            pose.Felled.Add(new FunnelFall(layout.Structure!.Fittings[0], Along, 0, 1, 2));
            surfaces.Honour(pose);
            return surfaces;
        }

        /// <summary>What holds back a body of the rules with its feet at a point.</summary>
        private static List<Surfaces.Contact> Contacts(Surfaces surfaces, Vec3 feet, BrawlRules rules)
        {
            return surfaces.ObstacleContacts(feet, rules.BodyRadius, rules.BodyHeight, rules.StepHeight);
        }
    }
}
