using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// What a room is (RoomKinds) and what it is lined with (RoomLining): the Godot game's
    /// RoomDressing.kind_of and its linings, and the faces drawn in them.
    /// </summary>
    public sealed class RoomLiningTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout? layout = new Fleet(Path.Combine(root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static Dictionary<string, RoomKind> KindsByName(ShipLayout layout)
        {
            RoomKind[] kinds = RoomKinds.Of(layout);
            Dictionary<string, RoomKind> found = new Dictionary<string, RoomKind>();
            for (int index = 0; index < kinds.Length; index++)
            {
                found[layout.Rooms[index].Name] = kinds[index];
            }

            return found;
        }

        [TestCase("first-class dining saloon", RoomKind.Dining)]
        [TestCase("grand staircase, A deck", RoomKind.Staircase)]
        [TestCase("C deck corridor", RoomKind.FirstCorridor)]
        [TestCase("officers' quarters", RoomKind.Berths)]
        [TestCase("engineers' mess", RoomKind.Saloon)]
        [TestCase("restaurant galley", RoomKind.Service)]
        [TestCase("first-class smoking room", RoomKind.Public)]
        [TestCase("Turkish bath, hot room", RoomKind.Bath)]
        [TestCase("boiler room 1", RoomKind.Boiler)]
        [TestCase("boiler room 1 double bottom", RoomKind.Tank)]
        [TestCase("Scotland Road, boiler room 1", RoomKind.Passage)]
        [TestCase("stokehold", RoomKind.Engine)]
        [TestCase("No. 1 hold, orlop", RoomKind.Hold)]
        [TestCase("chain locker", RoomKind.Locker)]
        [TestCase("squash court", RoomKind.Squash)]
        [TestCase("car deck", RoomKind.Vehicle)]
        public void ARoomsNameSaysWhatItIs(string name, RoomKind kind)
        {
            Assert.That(RoomKinds.Named(name), Is.EqualTo(kind));
        }

        [Test]
        public void ANameThatSaysNothingLeavesItToTheShape()
        {
            Assert.That(RoomKinds.Named("deckhouse cabin 1"), Is.Null);
        }

        [Test]
        public void TheSteamersRoomsAreWhatTheGodotGameSaysTheyAre()
        {
            Dictionary<string, RoomKind> kinds = KindsByName(Ship("steamer"));
            Assert.That(kinds["forward hold"], Is.EqualTo(RoomKind.Hold));
            Assert.That(kinds["engine room"], Is.EqualTo(RoomKind.Engine));
            Assert.That(kinds["stokehold"], Is.EqualTo(RoomKind.Engine));
            Assert.That(kinds["cabin corridor"], Is.EqualTo(RoomKind.Passage));
            Assert.That(kinds["saloon"], Is.EqualTo(RoomKind.Saloon));
            Assert.That(kinds["wheelhouse"], Is.EqualTo(RoomKind.Helm));
            Assert.That(kinds["deckhouse cabin 1"], Is.EqualTo(RoomKind.Passage), "narrower than a corridor, its doorways not counted");
            Assert.That(kinds["deckhouse hall"], Is.EqualTo(RoomKind.Saloon), "large, over her main deck");
            Assert.That(kinds["aft port cabin"], Is.EqualTo(RoomKind.Steerage), "below her main deck");
            Assert.That(kinds["stores"], Is.EqualTo(RoomKind.Hold));
            Assert.That(kinds["port double bottom"], Is.EqualTo(RoomKind.Tank));
            Assert.That(kinds["shaft tunnel"], Is.EqualTo(RoomKind.Shaft));
            Assert.That(kinds["steering gear"], Is.EqualTo(RoomKind.Steering));
            Assert.That(kinds["chain locker"], Is.EqualTo(RoomKind.Locker));
        }

        [Test]
        public void ANarrowRoomIsAPassageOnlyWhereItOpensOntoTwo()
        {
            ShipLayout layout = Ship("steamer");
            int corridor = layout.Rooms.FindIndex(room => room.Name == "cabin corridor");
            ShipRoom unnamed = layout.Rooms[corridor].Copy();
            unnamed.Name = "";
            layout.Rooms[corridor] = unnamed;
            Assert.That(RoomKinds.Of(layout, room => 2)[corridor], Is.EqualTo(RoomKind.Passage));
            Assert.That(RoomKinds.Of(layout, room => 1)[corridor], Is.EqualTo(RoomKind.Cuddy));
        }

        [Test]
        public void TheTitanicsRoomsAreLinedByTheirKindAndName()
        {
            ShipLayout layout = Ship("titanic");
            Dictionary<string, RoomKind> kinds = KindsByName(layout);
            const FloodCell.CellKind Living = FloodCell.CellKind.Accommodation;

            Lining Of(string name) => RoomLining.For(kinds[name], name, Living);

            Lining dining = Of("first-class dining saloon");
            Assert.That(dining.Wall, Is.EqualTo(ShipPaint.CabinWall), "white enamel");
            Assert.That(dining.Dado, Is.EqualTo(ShipPaint.Panelling), "over a panelled dado");
            Assert.That(dining.Floor, Is.EqualTo(ShipPaint.Carpet), "the first class's wall to wall");
            Assert.That(Of("third-class dining saloon").Floor, Is.EqualTo(ShipPaint.CabinFloor));

            Assert.That(Of("first-class smoking room").Wall, Is.EqualTo(ShipPaint.Panelling), "mahogany");
            Assert.That(Of("grand staircase, A deck").Wall, Is.EqualTo(ShipPaint.OakPanelling));
            Assert.That(Of("C deck corridor").Floor, Is.EqualTo(ShipPaint.Carpet));

            Lining bath = Of("Turkish bath, hot room");
            Assert.That((bath.Wall, bath.Floor, bath.Dado), Is.EqualTo((ShipPaint.WallTile, ShipPaint.FloorTile, (ShipPaint?)null)));
            Lining galley = Of("galley");
            Assert.That((galley.Wall, galley.Floor), Is.EqualTo((ShipPaint.WallTile, ShipPaint.QuarryTile)));
            Assert.That(Of("gymnasium").Floor, Is.EqualTo(ShipPaint.FloorTile), "a chequer of linoleum tiles, not the galley's red (#279)");

            Assert.That(Of("boiler room 1"), Is.EqualTo(RoomLining.Machinery));
            Assert.That(Of("reciprocating engine room"), Is.EqualTo(RoomLining.Machinery));
            Assert.That(Of("No. 1 hold, orlop"), Is.EqualTo(RoomLining.Hold));
            Assert.That(Of("boiler room 1 double bottom"), Is.EqualTo(RoomLining.Bare));
            Assert.That(Of("chief officer's cabin"), Is.EqualTo(RoomLining.Cabin));
        }

        [Test]
        public void ARoomOfNoKindOfItsOwnTakesItsCellsLining()
        {
            Assert.That(RoomLining.For(RoomKind.Passage, "", FloodCell.CellKind.Accommodation), Is.EqualTo(RoomLining.Cabin));
            Assert.That(RoomLining.For(RoomKind.Passage, "", FloodCell.CellKind.Machinery), Is.EqualTo(RoomLining.Machinery));
            Assert.That(RoomLining.For(RoomKind.Cabin, "", FloodCell.CellKind.Cargo), Is.EqualTo(RoomLining.Bare));
            Assert.That(RoomLining.For(RoomKind.Dining, "dining saloon", FloodCell.CellKind.Machinery).Dado, Is.EqualTo(ShipPaint.Panelling));
        }

        [Test]
        public void ALiningPaintsAFaceByWhatItIsToItsRoom()
        {
            Lining cabin = RoomLining.Cabin;
            Assert.That(cabin.Of(true, false, false), Is.EqualTo(ShipPaint.CabinFloor));
            Assert.That(cabin.Of(false, true, false), Is.EqualTo(ShipPaint.CabinWall));
            Assert.That(cabin.Of(false, false, false), Is.EqualTo(ShipPaint.CabinWall));
            Assert.That(cabin.Of(false, false, true), Is.EqualTo(ShipPaint.Panelling));
            Assert.That(RoomLining.Machinery.Of(false, false, true), Is.EqualTo(ShipPaint.EngineWall), "no dado, plate to the floor");
        }

        [Test]
        public void APointIsInTheRoomOverWhoseFloorAndUnderWhoseDeckheadItStands()
        {
            ShipLayout layout = Ship("steamer");
            RoomLining linings = new RoomLining(layout);
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                ShipRoom room = layout.Rooms[index];
                Vec2 middle = room.Area.GetCenter();
                int found = linings.RoomAt(new Vec3(middle.X, room.FloorHeight + 0.3, middle.Y));
                Assert.That(found, Is.Not.EqualTo(-1), room.Name);
                Assert.That(layout.Rooms[found].FloorHeight, Is.EqualTo(room.FloorHeight), room.Name);
            }

            int saloon = layout.Rooms.FindIndex(room => room.Name == "saloon");
            Vec2 over = layout.Rooms[saloon].Area.GetCenter();
            Assert.That(linings.RoomAt(new Vec3(over.X, layout.Rooms[saloon].FloorHeight + 30.0, over.Y)), Is.EqualTo(-1), "high over her");
        }

        [Test]
        public void HerWallsAreCutAtTheDadoRailAndPanelledUnderIt()
        {
            ShipLayout layout = Ship("steamer");
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, indoor, new MeshBuilder(1));
            Mesh inside = indoor.ToMesh("drawn");
            foreach (ShipPaint paint in new[] { ShipPaint.Panelling, ShipPaint.EngineWall, ShipPaint.HoldLining, ShipPaint.CabinWall })
            {
                Assert.That(inside.GetTriangles((int)paint), Is.Not.Empty, paint + " inside her");
            }

            // A triangle's middle is not quite its piece's, which the coat was asked of: at a
            // room's end one may lie in no room, or one with no dado — a wheelhouse panelled
            // to its deckhead. Every other lies wholly under its room's rail.
            RoomLining linings = new RoomLining(layout);
            Vector3[] points = inside.vertices;
            int[] dado = inside.GetTriangles((int)ShipPaint.Panelling);
            int held = 0;
            for (int at = 0; at < dado.Length; at += 3)
            {
                Vector3 a = points[dado[at]];
                Vector3 b = points[dado[at + 1]];
                Vector3 c = points[dado[at + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                int room = linings.RoomAt(Axes.ToSim(((a + b + c) / 3f) + (normal * MeshBuilder.Probe)));
                if (room == -1 || RoomLining.For(linings.Kinds[room], layout.Rooms[room].Name, FloodCell.CellKind.Accommodation).Dado == null)
                {
                    continue;
                }

                held++;
                float rail = (float)(layout.Rooms[room].FloorHeight + RoomLining.DadoHeight);
                // The rail itself, in the dado's paint, stands its moulding's half height over the line.
                Assert.That(Mathf.Max(a.y, Mathf.Max(b.y, c.y)), Is.LessThanOrEqualTo(rail + MeshBuilder.RailProfile[MeshBuilder.RailProfile.Length - 1].y + 0.006f), "no dado over its rail in " + layout.Rooms[room].Name);
            }

            Assert.That(held, Is.GreaterThan(0), "a dado in a room with one");
        }
    }
}
