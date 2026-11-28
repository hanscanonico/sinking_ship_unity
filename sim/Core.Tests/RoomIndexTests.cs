using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_room_index.gd, test for test. RoomIndex
    /// answers as ShipLayout.RoomAt does, in her rooms, on their walls, between decks and
    /// outside her.
    /// </summary>
    public class RoomIndexTests
    {
        [Test]
        public void ItAnswersAsTheLayoutDoes()
        {
            ShipLayout layout = TestData.Layout("steamer");
            RoomIndex index = new RoomIndex(layout);
            double step = TestData.Rules().StepHeight;
            int found = 0;
            for (int along = 0; along < 120; along++)
            {
                for (int up = 0; up < 30; up++)
                {
                    for (int across = 0; across < 40; across++)
                    {
                        Vec3 point = new Vec3(-30.0 + (along * 0.5), -7.0 + (up * 0.5), -10.0 + (across * 0.5));
                        int room = layout.RoomAt(point, step);
                        Assert.That(index.RoomAt(point, step), Is.EqualTo(room), "at " + point);
                        found += room != -1 ? 1 : 0;
                    }
                }
            }

            foreach (ShipRoom room in layout.Rooms)
            {
                // Its corners, on the edges every stretch of x is cut at.
                foreach (Vec2 corner in new[] { room.Area.Position, room.Area.End })
                {
                    Vec3 point = new Vec3(corner.X, room.FloorHeight, corner.Y).Held();
                    Assert.That(index.RoomAt(point, step), Is.EqualTo(layout.RoomAt(point, step)));
                }
            }

            Assert.That(found, Is.GreaterThan(100), "many points in a room");
        }

        [Test]
        public void ALayoutWithNoRoomsHasNone()
        {
            ShipLayout layout = TestData.Layout("steamer");
            layout.Rooms = new System.Collections.Generic.List<ShipRoom>();
            Assert.That(new RoomIndex(layout).RoomAt(Vec3.Zero, 0.4), Is.EqualTo(-1));
        }

        /// <summary>
        /// A point afloat in a room is off its floor (RoomAt has none): RoomAround names the
        /// room whose floor is the nearest under it — never the one under that floor, nor one
        /// whose floor is over it — and none outside every room's area.
        /// </summary>
        [Test]
        public void APointAfloatIsInTheRoomRoundIt()
        {
            ShipLayout layout = TestData.Layout("steamer");
            RoomIndex index = new RoomIndex(layout);
            double step = TestData.Rules().StepHeight;
            int hold = Room(layout, "forward hold");
            int lower = Room(layout, "lower hold");
            Vec3 afloat = new Vec3(9.0, layout.Rooms[hold].FloorHeight + 1.4, 0.0).Held();
            Assert.That(index.RoomAt(afloat, step), Is.EqualTo(-1), "off every floor");
            Assert.That(index.RoomAround(afloat, step), Is.EqualTo(hold), "over the lower hold too: the nearer floor");
            Vec3 deep = new Vec3(9.0, layout.Rooms[lower].FloorHeight + 1.4, 0.0).Held();
            Assert.That(index.RoomAround(deep, step), Is.EqualTo(lower), "under the forward hold's floor");
            Vec3 onFloor = new Vec3(9.0, layout.Rooms[hold].FloorHeight, 0.0).Held();
            Assert.That(index.RoomAround(onFloor, step), Is.EqualTo(index.RoomAt(onFloor, step)), "on its floor too");
            Assert.That(index.RoomAround(new Vec3(9.0, -40.0, 0.0), step), Is.EqualTo(-1), "under every floor");
            Assert.That(index.RoomAround(new Vec3(9.0, -1.2, 30.0).Held(), step), Is.EqualTo(-1), "off her side");
            Assert.That(index.RoomAround(new Vec3(900.0, -1.2, 0.0).Held(), step), Is.EqualTo(-1), "off her end");
        }

        private static int Room(ShipLayout layout, string roomName)
        {
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                if (layout.Rooms[index].Name == roomName)
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
