using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_opened_place.gd, test for test. Where a
    /// gash opens a place people can be (ShipLayout.OpenedPlace): the part of a stretch of
    /// it into a cell that stands between the floor of a room in that cell and the cell's
    /// top — the one rule the breach's planner (GashPlanner) and the hits report
    /// (tools/hits.gd) both read (#148).
    /// </summary>
    public class OpenedPlaceTests
    {
        private ShipLayout _layout = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("trawler");
        }

        [Test]
        public void AStretchIntoARoomOpensAllOfItOverTheFloor()
        {
            ShipRoom room = Room("engine room");
            FloodCell cell = Cell("engine_room");
            ShipOpening opening = Stretch("engine_room", room.FloorHeight + 1.0, 0.4);
            Vec2 span = _layout.OpenedPlace(opening);
            Assert.That(span.X, Is.EqualTo(room.FloorHeight + 0.8).Within(1e-5), "from its foot");
            Assert.That(span.Y, Is.EqualTo(room.FloorHeight + 1.2).Within(1e-5), "to its top");
            Assert.That(_layout.OpensPlace(opening), Is.True);
            Assert.That(span.Y, Is.LessThan(cell.High.Y), "under the cell's top");
        }

        [Test]
        public void AStretchWhollyUnderARoomSFloorOpensNothing()
        {
            ShipRoom room = Room("engine room");
            ShipOpening opening = Stretch("engine_room", room.FloorHeight - 0.5, 0.4);
            Assert.That(_layout.OpensPlace(opening), Is.False, "under the floor plates: nobody is there");
            Vec2 span = _layout.OpenedPlace(opening);
            Assert.That(span.X, Is.GreaterThan(span.Y), "an empty span");
        }

        [Test]
        public void AStretchAcrossARoomSFloorOpensOnlyItsPartOverTheFloor()
        {
            ShipRoom room = Room("engine room");
            ShipOpening opening = Stretch("engine_room", room.FloorHeight, 0.6);
            Vec2 span = _layout.OpenedPlace(opening);
            Assert.That(span.X, Is.EqualTo(room.FloorHeight).Within(1e-5), "from the floor");
            Assert.That(span.Y, Is.EqualTo(room.FloorHeight + 0.3).Within(1e-5), "to its top");
        }

        [Test]
        public void AStretchIntoACellWithNoRoomOpensNothing()
        {
            FloodCell wing = Cell("engine_wing_s");
            Assert.That(wing.Rooms.Count == 0, Is.True, "her wing void is nobody's room");
            ShipOpening opening = Stretch("engine_wing_s", (wing.Low.Y + wing.High.Y) * 0.5, 0.4);
            Assert.That(_layout.OpensPlace(opening), Is.False);
        }

        [Test]
        public void AStretchAlongACellPastItsRoomsOpensNothing()
        {
            ShipRoom room = Room("engine room");
            ShipOpening opening = Stretch("engine_room", room.FloorHeight + 1.0, 0.4);
            opening.Centre = opening.Centre.WithX(room.Area.End.X + 2.0).Held();
            opening.Size = opening.Size.WithX(1.0);
            Assert.That(_layout.OpensPlace(opening), Is.False, "along the cell, but past every room in it");
        }

        /// <summary>
        /// A stretch of a gash 2 m long into a cell, from the sea, standing so tall round a
        /// middle, ship space, along the cell's middle.
        /// </summary>
        private ShipOpening Stretch(string cellName, double middle, double height)
        {
            FloodCell cell = Cell(cellName);
            ShipRoom room = Room("engine room");
            ShipOpening opening = new ShipOpening();
            opening.Joins = new List<string> { cellName, ShipOpening.Sea };
            opening.Centre = new Vec3(room.Area.GetCenter().X, middle, cell.High.Z).Held();
            opening.Size = new Vec3(2.0, height, 0.0).Held();
            return opening;
        }

        private FloodCell Cell(string cellName)
        {
            return _layout.Structure!.Cells[_layout.Structure.CellNamed(cellName)];
        }

        private ShipRoom Room(string roomName)
        {
            foreach (ShipRoom room in _layout.Rooms)
            {
                if (room.Name == roomName)
                {
                    return room;
                }
            }

            return null!;
        }
    }
}
