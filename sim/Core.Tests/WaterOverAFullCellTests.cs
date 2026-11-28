using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_water_over_a_full_cell.gd. The water over a
    /// point in a full cell (ShipPose.WaterHeight): where the cell over it — or the sea, over
    /// her topmost — stands lower than the full cell's ceiling there, its top is that
    /// ceiling, never the lower water's level under the very floor asked about. A trimmed
    /// ship fills a room at its low end first, under a deck still dry.
    /// </summary>
    public class WaterOverAFullCellTests
    {
        /// <summary>Her trim, in degrees, down by the stern (-x), and how far she has sunk, in metres.</summary>
        private const double TrimDeg = 9.0;
        private const double Sunk = 6.0;

        /// <summary>How long and wide her cells are — the flat deck's — and how high each one stands.</summary>
        private const double HalfLong = 15.0;
        private const double HalfWide = 4.0;
        private const double Tall = 2.5;

        /// <summary>
        /// The world height the room's water stands at: over its ceiling aft of x = 9.79, a
        /// free surface under it forward of there.
        /// </summary>
        private const double RoomLevel = -2.0;

        /// <summary>Where the room is full under a deck dry there, and where it has a surface of its own.</summary>
        private const double FullX = 5.0;
        private const double FreeX = 12.0;

        private static FloodCell Cell(string cellName, double floorY)
        {
            FloodCell made = new FloodCell();
            made.Name = cellName;
            made.Low = new Vec3(-HalfLong, floorY, -HalfWide);
            made.High = new Vec3(HalfLong, floorY + Tall, HalfWide);
            return made;
        }

        /// <summary>
        /// The trimmed pose of so many cells stacked from the flat deck up, the room first,
        /// their water at world heights, she so many metres down.
        /// </summary>
        private static ShipPose Pose(int count, double[] levels, double sunk = Sunk)
        {
            ShipStructure structure = new ShipStructure();
            List<FloodCell> cells = new List<FloodCell>();
            for (int index = 0; index < count; index++)
            {
                cells.Add(Cell("cell_" + index, index * Tall));
            }

            structure.Cells = cells;
            Basis turned = new Basis(new Vec3(0.0, 0.0, 1.0), SimMath.DegToRad(TrimDeg));
            ShipPose pose = new ShipPose(sunk, TrimDeg, 0.0, new Transform3D(turned, new Vec3(0.0, -sunk, 0.0)));
            pose.Cells = new CellMap(structure);
            pose.Levels = levels;
            pose.Pockets = new double[count];
            return pose;
        }

        /// <summary>
        /// The level of a dry cell whose floor is at a height, she Sunk metres down: its
        /// floor's lowest corner in the world, as the physics leaves a cell holding nothing.
        /// </summary>
        private static double Dry(double floorY)
        {
            Basis turned = new Basis(new Vec3(0.0, 0.0, 1.0), SimMath.DegToRad(TrimDeg));
            return (new Transform3D(turned, new Vec3(0.0, -Sunk, 0.0)) * new Vec3(-HalfLong, floorY, 0.0)).Y;
        }

        [Test]
        public void TheWaterOverAFullCellUnderADryOneTopsAtItsCeiling()
        {
            ShipPose pose = Pose(2, new[] { RoomLevel, Dry(Tall) });
            Vec3 at = new Vec3(FullX, 0.5, 0.0);
            double level = RoomLevel;
            Assert.That(level, Is.GreaterThan(pose.WorldHeight(new Vec3(FullX, Tall, 0.0))), "the room is full there");
            Assert.That(Dry(Tall), Is.LessThan(pose.WorldHeight(new Vec3(FullX, Tall, 0.0))), "the deck over it dry");
            Assert.That(pose.WaterHeight(at), Is.EqualTo(Tall).Within(1e-9), "the room's ceiling");
        }

        [Test]
        public void TheWaterIsNeverUnderTheFloorAskedAboutAndRunsOnAcrossTheLine()
        {
            ShipPose pose = Pose(2, new[] { RoomLevel, Dry(Tall) });
            double before = pose.WaterHeight(new Vec3(-14.9, 0.5, 0.0).Held());
            double x = -14.8;
            while (x < 14.95)
            {
                string told = x.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
                double water = pose.WaterHeight(new Vec3(x, 0.5, 0.0).Held());
                Assert.That(water, Is.GreaterThan(0.0), "over the room's floor at x " + told);
                Assert.That(water, Is.EqualTo(before).Within(0.05), "no step in the water at x " + told);
                before = water;
                x += 0.1;
            }

            Vec3 free = new Vec3(FreeX, 0.5, 0.0);
            Assert.That(pose.WaterHeight(free), Is.EqualTo(pose.HeightOf(RoomLevel, free)).Within(1e-9), "its own");
            Assert.That(pose.WaterHeight(free), Is.LessThan(Tall), "a free surface under the ceiling, forward");
        }

        [Test]
        public void APartlyFilledCellOverAFullOneGivesItsOwnSurfaceWhereItIsWet()
        {
            // The deck over the room holds water aft of x = 3.39, its floor bare forward of there.
            ShipPose pose = Pose(2, new[] { RoomLevel, -3.0 });
            Vec3 wet = new Vec3(0.0, 0.5, 0.0);
            Assert.That(pose.WaterHeight(wet), Is.EqualTo(pose.HeightOf(-3.0, wet)).Within(1e-9), "the deck's water");
            Assert.That(pose.WaterHeight(wet), Is.GreaterThan(Tall), "over the room's ceiling");
            Assert.That(pose.WaterHeight(new Vec3(FullX, 0.5, 0.0)), Is.EqualTo(Tall).Within(1e-9), "bare: the ceiling");
        }

        [Test]
        public void AFullStackTopsAtTheHighestFullCellSCeilingUnderADryOne()
        {
            ShipPose pose = Pose(3, new[] { RoomLevel, RoomLevel, Dry(2.0 * Tall) });

            // Both are full aft of x = -6.0: the second's ceiling is under their water there.
            Vec3 at = new Vec3(-10.0, 0.5, 0.0);
            Assert.That(pose.WaterHeight(at), Is.EqualTo(2.0 * Tall).Within(1e-9), "the second cell's ceiling");
            ShipPose wet = Pose(3, new[] { RoomLevel, RoomLevel, -1.0 });
            Assert.That(wet.WaterHeight(at), Is.EqualTo(wet.HeightOf(-1.0, at)).Within(1e-9), "the third's own water");
        }

        [Test]
        public void AFullTopmostCellTopsAtItsCeilingOverTheSeaAndAtTheSeaUnderIt()
        {
            // Water held 1.5 m over the sea, as a stern lifting out carries it.
            ShipPose pose = Pose(1, new[] { 1.5 });
            Vec3 under = new Vec3(0.0, 0.5, 0.0);
            Assert.That(pose.WorldHeight(new Vec3(0.0, Tall, 0.0)), Is.LessThan(0.0), "its ceiling under the sea there");
            Assert.That(pose.WaterHeight(under), Is.EqualTo(pose.HeightOf(0.0, under)).Within(1e-9), "the sea's");
            ShipPose lifted = Pose(1, new[] { 5.0 }, 0.0);
            Vec3 over = new Vec3(10.0, 0.5, 0.0);
            Assert.That(lifted.WorldHeight(new Vec3(10.0, Tall, 0.0)), Is.GreaterThan(0.0), "its ceiling over the sea");
            Assert.That(lifted.WaterHeight(over), Is.EqualTo(Tall).Within(1e-9), "full to its ceiling");
        }

        /// <summary>
        /// How far over the room's ceiling the deck's planks lie in the chair's test: clear of
        /// a chair riding water that tops at the ceiling, so it floats free of the slab.
        /// </summary>
        private const double Clear = 0.7;

        [Test]
        public void AChairAfloatInAFullRoomUnderADryDeckIsNotSetDown()
        {
            List<ShipProp> chairs = new List<ShipProp> { Sims.Chair(new Vec3(FullX, 0.0, 0.0)) };
            ShipLayout layout = TestData.Crated(chairs);
            ShipPlatform roof = new ShipPlatform();
            roof.Name = "roof";
            roof.Area = new Rect2(-HalfLong, -HalfWide, 2.0 * HalfLong, 2.0 * HalfWide);
            roof.Height = Tall + Clear;
            layout.Platforms.Add(roof);
            MatchSim sim = Sims.Sim(1, null, layout);
            Sims.Place(sim, 0, new Vec3(-12.0, 0.0, -2.0));
            Hazards hazards = new Hazards(sim.Config, sim.Surfaces);
            ShipPose pose = Pose(2, new[] { RoomLevel, Dry(Tall) });
            PropState chair = sim.State.Props[0];
            double draft = sim.Config.Ship.Props[0].PropKind()!.Draft;
            chair.Body = PropState.PropBody.Floating;
            chair.Pos = chair.Pos.WithY(Tall - draft).Held();
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                hazards.Step(sim.State, pose, tick, events);
                if (chair.Body != PropState.PropBody.Floating)
                {
                    break;
                }
            }

            Assert.That(chair.Body, Is.EqualTo(PropState.PropBody.Floating), "afloat still");
            Assert.That(chair.Pos.Y, Is.EqualTo(Tall - draft).Within(1e-5), "riding its water");
            Assert.That(chair.Pos.X, Is.LessThan(9.0), "in the room's full end");
            Assert.That(events.Count, Is.EqualTo(0), "nothing lifts it again");
        }
    }
}
