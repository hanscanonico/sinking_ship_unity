using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her plain rooms' walls dressed (RoomDressing, the Rust game's ADR 0123): which rooms it
    /// dresses and how, that only her looks ask for it, someone's cabin is a cabin by its name,
    /// and the Titanic's messes, washrooms, stores and crew's cabins each get their pieces on
    /// their own walls, within their rooms, a shelf high on its wall.
    /// </summary>
    public class RoomDressingTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout? layout = new Fleet(Path.Combine(root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static RoomDressing.Dressed? As(RoomKind kind, string name)
        {
            return RoomDressing.DressedAs(kind, new ShipRoom { Name = name });
        }

        [Test]
        public void EachPlainRoomIsDressedAsItsKindSays()
        {
            Assert.That(As(RoomKind.Saloon, "Crew's mess"), Is.EqualTo(RoomDressing.Dressed.Mess));
            Assert.That(As(RoomKind.Bath, "Bathroom"), Is.EqualTo(RoomDressing.Dressed.Washroom));
            Assert.That(As(RoomKind.Bath, "Turkish bath"), Is.Null, "ServiceFittings' own");
            Assert.That(As(RoomKind.Bath, "Swimming bath"), Is.Null, "ServiceFittings' own");
            Assert.That(As(RoomKind.Service, "Lavatory"), Is.EqualTo(RoomDressing.Dressed.Washroom));
            Assert.That(As(RoomKind.Service, "W.C."), Is.EqualTo(RoomDressing.Dressed.Washroom));
            Assert.That(As(RoomKind.Service, "Pantry"), Is.EqualTo(RoomDressing.Dressed.Store));
            Assert.That(As(RoomKind.Service, "Galley"), Is.Null, "ServiceFittings' own");
            Assert.That(As(RoomKind.Service, "Gymnasium"), Is.Null, "ServiceFittings' own");
            Assert.That(As(RoomKind.Cabin, "Chief officer's cabin"), Is.EqualTo(RoomDressing.Dressed.Cabin));
            Assert.That(As(RoomKind.Cabin, "B-52 stateroom"), Is.Null, "CabinFittings' own");
            Assert.That(As(RoomKind.Public, "Lounge"), Is.Null);
        }

        [Test]
        public void SomeonesCabinIsACabinByItsName()
        {
            Assert.That(RoomKinds.Named("Chief officer's cabin"), Is.EqualTo(RoomKind.Cabin));
            Assert.That(RoomKinds.Named("Pursers' cabin"), Is.EqualTo(RoomKind.Cabin));
            Assert.That(RoomKinds.Named("aft port cabin"), Is.Null, "a bare cabin keeps the kind its shape gives it");
            Assert.That(RoomKinds.Named("firemen's cabins"), Is.EqualTo(RoomKind.Berths));
        }

        [Test]
        public void OnlyHerLooksAskForIt()
        {
            Assert.That(RoomDressing.Dresses(Ship("titanic")), Is.True);
            string ships = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data", "ships");
            foreach (string file in Directory.GetFiles(ships, "*.json"))
            {
                string other = Path.GetFileNameWithoutExtension(file);
                if (other != "titanic")
                {
                    Assert.That(RoomDressing.Dresses(new ShipLayout { ResourceName = other }), Is.False, other);
                }
            }
        }

        [Test]
        public void TheTitanicsPlainRoomsAreDressed()
        {
            ShipLayout layout = Ship("titanic");
            List<RoomDressing.Placed> placed = RoomDressing.Placements(layout);
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (RoomDressing.Placed one in placed)
            {
                counts[one.Part] = (counts.TryGetValue(one.Part, out int count) ? count : 0) + 1;

                // Its pivot on one of its room's walls, within the room's box, over its floor.
                Vector3 pivot = one.Place.GetColumn(3);
                Vector3 low = Axes.Point(one.Room.Area.Position.X, one.Room.FloorHeight, one.Room.Area.Position.Y);
                Vector3 high = Axes.Point(one.Room.Area.End.X, one.Room.FloorHeight + 3.0, one.Room.Area.End.Y);
                Bounds room = new Bounds((low + high) * 0.5f, Vector3.zero);
                room.Encapsulate(low);
                room.Encapsulate(high);
                room.Expand(0.4f);
                Assert.That(room.Contains(pivot), Is.True, one.Part + " in " + one.Room.Name + " at " + pivot);
                if (one.Part == RoomDressing.WallShelf)
                {
                    Assert.That(pivot.y - one.Room.FloorHeight, Is.EqualTo(RoomDressing.ShelfFoot).Within(1e-3), "a shelf hangs high, its brackets' foot at ShelfFoot");
                }
            }

            string told = string.Join(", ", counts);
            Debug.Log("titanic: " + placed.Count + " pieces dress her plain rooms: " + told);
            foreach (string part in new[] { PublicFittings.Notices, CabinFittings.Picture, CabinFittings.Coat, PublicFittings.Mirror, RoomDressing.WallShelf })
            {
                Assert.That(counts.ContainsKey(part), Is.True, "no " + part + ": " + told);
            }
        }
    }
}
