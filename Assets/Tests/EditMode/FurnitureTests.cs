using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The furniture of her rooms (RoomFurniture, FurnitureFittings), held to her data: every
    /// piece is drawn to its box — its sides the box's sides, its foot the box's foot, its top
    /// the box's top, but a seat's back and arms under a step over it —, a wall or a piece of
    /// her gear is never furniture, a box named for a kind of furniture is that kind, facing
    /// out of its wall, a partition between WCs is drawn to its box, and the Titanic's rooms
    /// hold what they should.
    /// </summary>
    public class FurnitureTests
    {
        private const float Tolerance = 0.01f;

        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout? layout = new Fleet(Path.Combine(root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static ModelKit Kit()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            Assert.That(FurnitureFittings.Has(kit), Is.True, "the kit has no furniture: make scene");
            return kit!;
        }

        [TestCase("steamer")]
        [TestCase("titanic")]
        public void EveryPieceFillsItsBox(string ship)
        {
            Fills(Ship(ship), ship);
        }

        [Test]
        public void EveryNamedPieceFillsItsBox()
        {
            Fills(Lavatory(), "a lavatory of named pieces");
        }

        private static void Fills(ShipLayout layout, string ship)
        {
            ModelKit kit = Kit();
            Dictionary<ShipBlocker, Bounds> drawn = new Dictionary<ShipBlocker, Bounds>();
            Dictionary<ShipBlocker, RoomFurniture.Piece> pieces = new Dictionary<ShipBlocker, RoomFurniture.Piece>();
            foreach (FurnitureFittings.Placed placed in FurnitureFittings.Placements(layout))
            {
                pieces[placed.Piece.Blocker] = placed.Piece;
                foreach (ModelKit.Piece mesh in kit.Part(placed.Part))
                {
                    foreach (Vector3 point in mesh.Points)
                    {
                        Vector3 at = placed.Place.MultiplyPoint3x4(point);
                        if (drawn.TryGetValue(placed.Piece.Blocker, out Bounds bounds))
                        {
                            bounds.Encapsulate(at);
                            drawn[placed.Piece.Blocker] = bounds;
                        }
                        else
                        {
                            drawn[placed.Piece.Blocker] = new Bounds(at, Vector3.zero);
                        }
                    }
                }
            }

            Assert.That(drawn.Count, Is.EqualTo(RoomFurniture.Of(layout).Count), "a piece with nothing drawn");
            foreach (KeyValuePair<ShipBlocker, Bounds> held in drawn)
            {
                ShipBlocker blocker = held.Key;
                RoomFurniture.Piece piece = pieces[blocker];
                string named = piece.Kind + " in " + piece.Room.Name + " at " + blocker.Area.GetCenter();
                Vector3 low = Axes.Point(blocker.Area.Position.X, blocker.Bottom, blocker.Area.Position.Y);
                Vector3 high = Axes.Point(blocker.Area.End.X, blocker.Top, blocker.Area.End.Y);
                Bounds box = new Bounds((low + high) * 0.5f, Vector3.zero);
                box.Encapsulate(low);
                box.Encapsulate(high);
                Bounds bounds = held.Value;
                Assert.That(bounds.min.x, Is.EqualTo(box.min.x).Within(Tolerance), named + ": a side");
                Assert.That(bounds.max.x, Is.EqualTo(box.max.x).Within(Tolerance), named + ": a side");
                Assert.That(bounds.min.z, Is.EqualTo(box.min.z).Within(Tolerance), named + ": an end");
                Assert.That(bounds.max.z, Is.EqualTo(box.max.z).Within(Tolerance), named + ": an end");
                Assert.That(bounds.min.y, Is.EqualTo(box.min.y).Within(Tolerance), named + ": its foot");
                bool seat = piece.Kind == FurnitureKind.Settee || piece.Kind == FurnitureKind.Armchair;
                Assert.That(bounds.max.y, Is.EqualTo(box.max.y + (seat ? FurnitureFittings.BackRise : 0f)).Within(Tolerance), named + ": its top");
            }

            Debug.Log(ship + ": " + drawn.Count + " pieces of furniture fill their boxes");
        }

        [Test]
        public void AWallOrHerGearIsNeverFurniture()
        {
            ShipLayout layout = new ShipLayout();
            layout.Rooms.Add(new ShipRoom { Name = "saloon", Area = new Rect2(0.0, 0.0, 10.0, 6.0), FloorHeight = 0.0 });
            ShipBlocker table = Box(new Rect2(2.0, 2.0, 0.8, 0.8), 0.7, string.Empty);
            ShipBlocker wall = Box(new Rect2(5.0, 0.0, 0.1, 6.0), 1.0, string.Empty);
            ShipBlocker partition = Box(new Rect2(7.0, 1.0, 0.2, 2.0), 0.9, string.Empty);
            ShipBlocker gear = Box(new Rect2(3.0, 4.0, 1.4, 1.4), 0.9, "capstan");
            ShipBlocker machinery = Box(new Rect2(8.0, 4.0, 1.4, 1.4), 1.6, string.Empty);
            layout.Blockers.AddRange(new[] { table, wall, partition, gear, machinery });
            List<RoomFurniture.Piece> pieces = RoomFurniture.Of(layout);
            Assert.That(pieces.Count, Is.EqualTo(1));
            Assert.That(pieces[0].Blocker, Is.SameAs(table));
            Assert.That(pieces[0].Kind, Is.EqualTo(FurnitureKind.Table));

            // Nor is anything in an engine room, a hold or the shaft tunnel: their boxes are their own.
            layout.Rooms[0].Name = "shaft tunnel";
            Assert.That(RoomFurniture.Of(layout), Is.Empty);

            // On every ship of hers, no piece is a wall or a named piece of her gear.
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Fleet fleet = new Fleet(Path.Combine(root, "Data"));
            foreach (string name in fleet.Names())
            {
                foreach (RoomFurniture.Piece piece in RoomFurniture.Of(fleet.Layout(name)!))
                {
                    Assert.That(RoomFurniture.IsWall(piece.Blocker), Is.False, name + ": a wall in " + piece.Room.Name);
                    Assert.That(piece.Blocker.Name.Length == 0 || piece.Blocker.Name == RoomFurniture.NameOf(piece.Kind), Is.True, name + ": her " + piece.Blocker.Name + " in " + piece.Room.Name);
                    Assert.That(piece.Blocker.Top - piece.Blocker.Bottom, Is.LessThanOrEqualTo(RoomFurniture.FurnitureHeight));
                }
            }
        }

        [Test]
        public void TheTitanicsRoomsAreFurnished()
        {
            Dictionary<FurnitureKind, int> counts = new Dictionary<FurnitureKind, int>();
            foreach (FurnitureKind kind in Enum.GetValues(typeof(FurnitureKind)))
            {
                counts[kind] = 0;
            }

            foreach (RoomFurniture.Piece piece in RoomFurniture.Of(Ship("titanic")))
            {
                counts[piece.Kind]++;
            }

            string told = string.Empty;
            foreach (KeyValuePair<FurnitureKind, int> count in counts)
            {
                told += count.Key + " " + count.Value + ", ";
            }

            Debug.Log("titanic: " + told);

            // Her furniture kind by kind, as her data has it today: a change to her rooms moves these on purpose.
            // Her third-class dining saloons' long tables and her crew's are mess tables, and since
            // her plain rooms were furnished in her data (the Rust game's ADR 0134) her messes' too.
            Assert.That(counts[FurnitureKind.MessTable], Is.EqualTo(69), told);

            // Her smoking rooms' tables are card tables; her reading and writing rooms' writing desks,
            // and her officers' and pursers' rooms' since ADR 0134.
            Assert.That(counts[FurnitureKind.CardTable], Is.EqualTo(15), told);
            Assert.That(counts[FurnitureKind.WritingDesk], Is.EqualTo(64), told);
            Assert.That(counts[FurnitureKind.Table], Is.EqualTo(78), told);
            Assert.That(counts[FurnitureKind.Armchair], Is.EqualTo(245), told);
            Assert.That(counts[FurnitureKind.Settee], Is.EqualTo(101), told);
            Assert.That(counts[FurnitureKind.Bench], Is.EqualTo(26), told);

            // The purser's counter and her baker's shops' and bake houses', the galleys' ranges.
            Assert.That(counts[FurnitureKind.Counter], Is.EqualTo(5), told);
            Assert.That(counts[FurnitureKind.Range], Is.EqualTo(7), told);

            // The gymnasium's two pieces; her cabins' berths are boxes of hers.
            Assert.That(counts[FurnitureKind.Apparatus], Is.EqualTo(2), told);
            Assert.That(counts[FurnitureKind.Stores], Is.EqualTo(0), told);
            Assert.That(counts[FurnitureKind.Berth], Is.EqualTo(1182), told);
        }

        /// <summary>
        /// A lavatory 4 by 3, its sides x = 0 and 4, z = 0 and 3: a WC against its side at z = 0
        /// and a partition beside it, a basin against x = 4, a bath in the corner at x = 0, z = 3
        /// (as near both sides, its length along x = 0's), linen shelves 2.1 long along z = 3,
        /// a baker's oven against x = 0, and a box named for her gear.
        /// </summary>
        private static ShipLayout Lavatory()
        {
            ShipLayout layout = new ShipLayout();
            layout.Rooms.Add(new ShipRoom { Name = "lavatory", Area = new Rect2(0.0, 0.0, 4.0, 3.0), FloorHeight = 0.0 });
            layout.Blockers.AddRange(new[]
            {
                Box(new Rect2(1.5, 0.0, 0.5, 0.7), 1.0, "water_closet"),
                Box(new Rect2(2.15, 0.0, 0.06, 1.2), 1.8, FurnitureFittings.Partition),
                Box(new Rect2(3.5, 1.0, 0.5, 0.6), 1.0, "wash_basin"),
                Box(new Rect2(0.0, 1.3, 0.75, 1.7), 0.6, "bathtub"),
                Box(new Rect2(1.0, 2.5, 2.1, 0.5), 1.15, "linen_shelves"),
                Box(new Rect2(0.0, 0.0, 1.2, 1.2), 1.2, "bake_oven"),
                Box(new Rect2(2.6, 1.4, 0.6, 0.6), 0.9, "capstan"),
            });
            return layout;
        }

        [Test]
        public void ABoxNamedForAKindIsThatKindFacingOutOfItsWall()
        {
            ShipLayout layout = Lavatory();
            List<RoomFurniture.Piece> pieces = RoomFurniture.Of(layout);
            Assert.That(pieces.Count, Is.EqualTo(5), "the five named pieces; no partition, no gear");
            Dictionary<FurnitureKind, RoomFurniture.Piece> by = new Dictionary<FurnitureKind, RoomFurniture.Piece>();
            foreach (RoomFurniture.Piece piece in pieces)
            {
                by[piece.Kind] = piece;
                Assert.That(RoomFurniture.NameOf(piece.Kind), Is.EqualTo(piece.Blocker.Name));
            }

            Assert.That(by[FurnitureKind.WaterCloset].Facing, Is.EqualTo(new Vec2(0.0, 1.0)), "out of the side at z = 0");
            Assert.That(by[FurnitureKind.WashBasin].Facing, Is.EqualTo(new Vec2(-1.0, 0.0)), "out of the side at x = 4");
            Assert.That(by[FurnitureKind.Bathtub].Facing, Is.EqualTo(new Vec2(1.0, 0.0)), "in its corner, the way that makes it as deep as it was made");
            Assert.That(by[FurnitureKind.LinenShelves].Facing, Is.EqualTo(new Vec2(0.0, -1.0)), "out of the side at z = 3");
            Assert.That(by[FurnitureKind.BakeOven].Facing.X == 1.0 || by[FurnitureKind.BakeOven].Facing.Y == 1.0, Is.True, "out of its corner");
            Assert.That(RoomFurniture.Named("table"), Is.EqualTo(FurnitureKind.Table));
            Assert.That(RoomFurniture.Named("capstan"), Is.Null);
            Assert.That(RoomFurniture.Named(string.Empty), Is.Null);

            // Linen shelves 2.1 long are two bays.
            int bays = FurnitureFittings.Placements(layout).FindAll(placed => placed.Part == FurnitureFittings.LinenShelves).Count;
            Assert.That(bays, Is.EqualTo(2));

            // The partition is drawn as its part, to its box, and her body leaves its box to it.
            ShipBlocker partition = layout.Blockers.Find(blocker => blocker.Name == FurnitureFittings.Partition)!;
            List<FurnitureFittings.Partitioned> partitions = FurnitureFittings.Partitions(layout);
            Assert.That(partitions.Count, Is.EqualTo(1));
            Assert.That(FurnitureFittings.Furnished(layout).Contains(partition), Is.True);
            Assert.That(FurnitureFittings.Furnished(layout).Contains(layout.Blockers[layout.Blockers.Count - 1]), Is.False, "her gear is not furniture's");
            ModelKit kit = Kit();
            Assert.That(kit.Has(FurnitureFittings.Partition), Is.True, "the kit has no partition: make scene");
            Bounds? drawn = null;
            foreach (ModelKit.Piece mesh in kit.Part(FurnitureFittings.Partition))
            {
                foreach (Vector3 point in mesh.Points)
                {
                    Vector3 at = partitions[0].Place.MultiplyPoint3x4(point);
                    Bounds grown = drawn ?? new Bounds(at, Vector3.zero);
                    grown.Encapsulate(at);
                    drawn = grown;
                }
            }

            Vector3 low = Axes.Point(partition.Area.Position.X, partition.Bottom, partition.Area.Position.Y);
            Vector3 high = Axes.Point(partition.Area.End.X, partition.Top, partition.Area.End.Y);
            // Its cap and plinth stand a little proud of its faces: within a couple of centimetres.
            Assert.That(drawn!.Value.min.y, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(drawn.Value.max.y, Is.EqualTo(1.8f).Within(Tolerance));
            Assert.That(drawn.Value.size.x, Is.EqualTo(Mathf.Abs(high.x - low.x)).Within(0.03f));
            Assert.That(drawn.Value.size.z, Is.EqualTo(Mathf.Abs(high.z - low.z)).Within(0.03f));
        }

        private static ShipBlocker Box(Rect2 area, double height, string name)
        {
            return new ShipBlocker { Shape = ShipBlocker.BlockerShape.Box, Area = area, Bottom = 0.0, Top = height, Name = name };
        }
    }
}
