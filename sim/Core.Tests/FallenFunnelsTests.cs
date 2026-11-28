using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_fallen_funnels.gd, test for test. A funnel
    /// once down (SH31, FallenFunnels): the upright blocker it stood as holds nothing over
    /// its foot any more, on every ship that has one — the trawler's stack too, whose foot,
    /// 2.3 m up, is 2.2999999523 in single precision (#142) —, and nothing over where it
    /// broke off, when that is a roof it stood through.
    /// </summary>
    public class FallenFunnelsTests
    {
        /// <summary>The way each funnel is laid down here: toward her bow.</summary>
        private static readonly Vec2 Along = new Vec2(1.0, 0.0);

        /// <summary>A roof a funnel stands through, over a body's head in the room under it: its slab.</summary>
        private static readonly Rect2 Roof = new Rect2(-9.0, -3.0, 8.0, 6.0);
        private const double RoofBottom = 2.4;
        private const double RoofTop = 2.6;

        [Test]
        public void AFallenFunnelLeavesNothingWhereItStood()
        {
            BrawlRules rules = TestData.Rules();
            double clearOf = rules.BodyRadius + 0.01;
            foreach (ShipLayout layout in new[]
                { TestData.Layout("steamer"), TestData.Layout("trawler"), TestData.Layout("titanic") })
            {
                string ship = layout.ResourceName;
                Surfaces surfaces = TestData.Surfaces(layout);
                int funnels = 0;
                foreach (ShipFitting fitting in layout.Structure!.Fittings)
                {
                    if (fitting.Kind != ShipFitting.FittingKind.Funnel)
                    {
                        continue;
                    }

                    funnels += 1;
                    string what = ship + "'s " + fitting.Name;
                    Vec2 foot = new Vec2(fitting.Base.X, fitting.Base.Z);
                    Assert.That(Upright(layout, foot), Is.Not.Null, what + ": stands as a blocker");

                    // Pressed against its after side, a hair clear of the strip it lies along
                    // once down: held off by it standing, by nothing once it has fallen.
                    Vec2 behind = (foot - (Along * clearOf)).Held();
                    Vec3 feet = new Vec3(behind.X, fitting.Base.Y, behind.Y);
                    ShipPose pose = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
                    surfaces.Honour(pose);
                    List<Surfaces.Contact> standing = Contacts(surfaces, feet, rules);
                    Assert.That(standing.Count == 0, Is.False, what + ": held off while it stands");
                    ShipPose down = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
                    down.Felled.Add(new FunnelFall(fitting, Along, 0, 1, 2));
                    surfaces.Honour(down);
                    Assert.That(Contacts(surfaces, feet, rules).Count, Is.EqualTo(0), what + ": free once down");
                }

                Assert.That(funnels, Is.GreaterThan(0), ship + " has a funnel");
            }
        }

        [Test]
        public void AFunnelStandingThroughARoofLeavesItsCasingStandingUnderIt()
        {
            // It breaks off where it rises out of the roof (FunnelRest.BreaksAt), small Titanic's
            // first as it does: its casing stands on in the room under that roof, round and whole,
            // and the funnel lies on the roof, holding nobody in the room.
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = Roofed();
            ShipFitting fitting = layout.Structure!.Fittings[0];
            Vec2 foot = new Vec2(fitting.Base.X, fitting.Base.Z);
            Assert.That(FunnelRest.BreaksAt(layout, fitting), Is.EqualTo(RoofTop).Within(0.001), "breaks at the roof");
            Surfaces surfaces = TestData.Surfaces(layout);
            ShipPose down = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            down.Felled.Add(new FunnelFall(fitting, Along, 0, 1, 2));
            surfaces.Honour(down);
            double pressed = fitting.Radius + rules.BodyRadius - 0.1;
            foreach (Vec2 side in new[] { Along, -Along, Along.Orthogonal() })
            {
                Vec3 under = Feet(foot + (side * pressed), fitting.Base.Y);
                Assert.That(Contacts(surfaces, under, rules).Count, Is.GreaterThan(0), "in the room, held off its casing");
            }

            Vec2 alongIt = (foot + (Along * (pressed + 0.6))).Held();
            List<Surfaces.Contact> room = Contacts(surfaces, Feet(alongIt, fitting.Base.Y), rules);
            Assert.That(room.Count, Is.EqualTo(0), "in the room, nothing along the way it fell");
            List<Surfaces.Contact> roof = Contacts(surfaces, Feet(alongIt, RoofTop), rules);
            Assert.That(roof.Count, Is.GreaterThan(0), "on the roof, held off it where it lies");
            Vec3 behind = Feet(foot - (Along * (rules.BodyRadius + 0.1)), RoofTop);
            Assert.That(Contacts(surfaces, behind, rules).Count, Is.EqualTo(0), "on the roof, nothing over its casing");
        }

        /// <summary>The flat deck with a funnel standing on it through the roof of a house over its foot.</summary>
        private static ShipLayout Roofed()
        {
            ShipLayout layout = TestData.OpenDeck();
            ShipFitting funnel = new ShipFitting();
            funnel.Kind = ShipFitting.FittingKind.Funnel;
            funnel.Name = "funnel";
            funnel.Base = new Vec3(-6.0, 0.0, 0.0);
            funnel.Height = 5.0;
            funnel.Radius = 0.9;
            List<ShipFitting> fittings = new List<ShipFitting> { funnel };
            layout.Structure = new ShipStructure();
            layout.Structure.Fittings = fittings;
            ShipBlocker upright = new ShipBlocker();
            upright.Shape = ShipBlocker.BlockerShape.Cylinder;
            upright.Centre = new Vec2(funnel.Base.X, funnel.Base.Z);
            upright.Radius = funnel.Radius;
            upright.Bottom = funnel.Base.Y;
            upright.Top = funnel.Base.Y + funnel.Height;
            ShipBlocker roof = new ShipBlocker();
            roof.Area = Roof;
            roof.Bottom = RoofBottom;
            roof.Top = RoofTop;
            List<ShipBlocker> blockers = new List<ShipBlocker> { upright, roof };
            layout.Blockers = blockers;
            return layout;
        }

        /// <summary>Feet at a point (x/z), so high.</summary>
        private static Vec3 Feet(Vec2 at, double height)
        {
            return new Vec3(at.X, height, at.Y).Held();
        }

        /// <summary>The cylinder blocker of a layout whose round holds a foot (x/z), or null.</summary>
        private static ShipBlocker? Upright(ShipLayout layout, Vec2 foot)
        {
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder)
                {
                    if (blocker.Centre.DistanceTo(foot) <= blocker.Radius)
                    {
                        return blocker;
                    }
                }
            }

            return null;
        }

        /// <summary>What holds back a body of the rules with its feet at a point.</summary>
        private static List<Surfaces.Contact> Contacts(Surfaces surfaces, Vec3 feet, BrawlRules rules)
        {
            return surfaces.ObstacleContacts(feet, rules.BodyRadius, rules.BodyHeight, rules.StepHeight);
        }
    }
}
