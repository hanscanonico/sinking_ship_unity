using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The small questions a ship's parts answer themselves. The Godot game asks them only
    /// through Surfaces and the sinking (tests/unit/core/test_surfaces.gd,
    /// test_railings.gd, test_flood_stepper.gd), which are not ported yet, so these are
    /// this repo's own, worked by hand from the Godot functions.
    /// </summary>
    public class ShipPartsTests
    {
        [Test]
        public void ARampRunsBetweenItsEndHeights()
        {
            ShipRamp ramp = new ShipRamp
            {
                Area = new Rect2(2.0, -1.0, 4.0, 2.0),
                Axis = ShipRamp.RampAxis.X,
                StartHeight = -2.5,
                EndHeight = 0.0,
            };
            Assert.That(ramp.Contains(2.0, 1.0), Is.True);
            Assert.That(ramp.Contains(6.1, 0.0), Is.False);
            Assert.That(ramp.HeightAt(2.0, 0.0), Is.EqualTo(-2.5));
            Assert.That(ramp.HeightAt(4.0, 0.0), Is.EqualTo(-1.25));
            Assert.That(ramp.HeightAt(9.0, 0.0), Is.EqualTo(0.0), "held past its end");
            Assert.That(ramp.HeightAt(0.0, 0.0), Is.EqualTo(-2.5), "held before its start");
            Assert.That(ramp.Base(), Is.EqualTo(-2.5));
            Assert.That(ramp.EndEdge(1), Is.EqualTo(new[] { new Vec2(6.0, -1.0), new Vec2(6.0, 1.0) }));
            Assert.That(ramp.EndPoint(0), Is.EqualTo(new Vec3(2.0, -2.5, 0.0)));
            Assert.That(ramp.EndPoint(1), Is.EqualTo(new Vec3(6.0, 0.0, 0.0)));

            ramp.Axis = ShipRamp.RampAxis.Z;
            Assert.That(ramp.HeightAt(0.0, 0.0), Is.EqualTo(-1.25));
            Assert.That(ramp.EndEdge(0), Is.EqualTo(new[] { new Vec2(2.0, -1.0), new Vec2(6.0, -1.0) }));
            Assert.That(ramp.EndPoint(1), Is.EqualTo(new Vec3(4.0, 0.0, 1.0)));
        }

        [Test]
        public void APlatformHoldsItsEdges()
        {
            ShipPlatform platform = new ShipPlatform { Area = new Rect2(-15.0, -4.0, 30.0, 8.0) };
            Assert.That(platform.Contains(15.0, 4.0), Is.True, "its edges are its own");
            Assert.That(platform.Contains(15.01, 0.0), Is.False);
            Assert.That(platform.EdgeHolds(new Vec2(-15.0, -4.0), new Vec2(2.0, -4.0)), Is.True);
            Assert.That(platform.EdgeHolds(new Vec2(15.0, -4.0), new Vec2(15.0, 4.0)), Is.True);
            Assert.That(platform.EdgeHolds(new Vec2(-15.0, -3.0), new Vec2(2.0, -3.0)), Is.False, "inside it");
            Assert.That(platform.EdgeHolds(new Vec2(-15.0, -4.0), new Vec2(16.0, -4.0)), Is.False, "past its end");
        }

        [Test]
        public void AnOpeningKnowsTheAxisItIsFlatAcross()
        {
            ShipOpening door = new ShipOpening
            {
                Name = "door",
                Joins = { "hold", ShipOpening.Sea },
                Size = new Vec3(0.0, 2.0, 0.8),
            };
            Assert.That(door.Facing(), Is.EqualTo(0));
            Assert.That(door.FlowArea(), Is.EqualTo(1.6));
            Assert.That(door.Problems(), Is.Empty);
            Assert.That(door.CanFail(), Is.False);
            door.Area = 0.25;
            Assert.That(door.FlowArea(), Is.EqualTo(0.25));
            door.Size = new Vec3(0.0, 0.0, 0.8);
            Assert.That(door.Facing(), Is.EqualTo(-1));
            door.Joins[0] = ShipOpening.Sky;
            door.CollapseHead = 3.0;
            Assert.That(door.CanFail(), Is.True);
            Assert.That(
                door.Problems(),
                Is.EqualTo(new[]
                {
                    "structure: opening door joins no cell",
                    "structure: opening door must be a rectangle flat across one axis",
                }));
        }

        [Test]
        public void ASectionsShellIsItsOutermostPoint()
        {
            HullSection section = new HullSection
            {
                X = 1.5,
                Length = 2.0,
                Outline = new[] { new Vec2(-1.0, -2.0), new Vec2(1.0, -2.0), new Vec2(3.0, 0.0), new Vec2(-3.0, 0.0) },
            };
            Assert.That(section.ShellAt(-1.0, 1), Is.EqualTo(2.0));
            Assert.That(section.ShellAt(-1.0, -1), Is.EqualTo(-2.0));
            Assert.That(section.ShellAt(0.5, 1), Is.NaN);
            Assert.That(section.ShellsAt(new[] { -2.0, 0.0 }, 1), Is.EqualTo(new[] { 1.0, 3.0 }));
            Assert.That(section.Problems(), Is.Empty);
            section.Outline = new[] { new Vec2(-3.0, 0.0), new Vec2(3.0, 0.0), new Vec2(1.0, -2.0) };
            Assert.That(section.Problems(), Is.EqualTo(new[] { "structure: section at x 1.5 is not counter-clockwise" }));
        }

        [Test]
        public void AClimberIsKeptOffHerShell()
        {
            ShipStructure structure = TestData.Structure("steamer");
            double shell = structure.HalfBreadth(0.0, -1.0, 1);
            Assert.That(shell, Is.GreaterThan(1.0));
            Vec3 before = new Vec3(0.0, -1.5, shell + 1.0);
            Vec3 after = new Vec3(0.0, -1.0, shell + 0.1);
            Assert.That(structure.OffHull(before, after, 0.4), Is.EqualTo(new Vec3(0.0, -1.0, shell + 0.4)));
            Assert.That(structure.OffHull(before, after.WithZ(shell + 0.5), 0.4), Is.EqualTo(after.WithZ(shell + 0.5)));
            Vec3 within = new Vec3(0.0, -1.5, 0.5);
            Assert.That(structure.OffHull(within, after, 0.4), Is.EqualTo(after), "one that stood inside her");
            Vec3 port = structure.OffHull(-1.0 * before, new Vec3(0.0, -1.0, -shell), 0.4);
            Assert.That(port.Z, Is.EqualTo(-(shell + 0.4)));
        }
    }
}
