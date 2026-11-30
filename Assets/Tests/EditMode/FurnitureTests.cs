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
    /// her gear is never furniture, and the small Titanic's rooms hold what they should.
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
        [TestCase("small_titanic")]
        public void EveryPieceFillsItsBox(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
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
                    Assert.That(piece.Blocker.Name, Is.Empty, name + ": her " + piece.Blocker.Name + " in " + piece.Room.Name);
                    Assert.That(piece.Blocker.Top - piece.Blocker.Bottom, Is.LessThanOrEqualTo(RoomFurniture.FurnitureHeight));
                }
            }
        }

        [Test]
        public void TheSmallTitanicsRoomsAreFurnished()
        {
            Dictionary<FurnitureKind, int> counts = new Dictionary<FurnitureKind, int>();
            foreach (FurnitureKind kind in Enum.GetValues(typeof(FurnitureKind)))
            {
                counts[kind] = 0;
            }

            foreach (RoomFurniture.Piece piece in RoomFurniture.Of(Ship("small_titanic")))
            {
                counts[piece.Kind]++;
            }

            string told = string.Empty;
            foreach (KeyValuePair<FurnitureKind, int> count in counts)
            {
                told += count.Key + " " + count.Value + ", ";
            }

            Debug.Log("small_titanic: " + told);

            // Her third-class dining saloons' long tables and her crew's are mess tables.
            Assert.That(counts[FurnitureKind.MessTable], Is.EqualTo(40), told);

            // Her smoking room's tables are card tables, four seats to each; her reading room's writing desks.
            Assert.That(counts[FurnitureKind.CardTable], Is.EqualTo(8), told);
            Assert.That(counts[FurnitureKind.WritingDesk], Is.EqualTo(4), told);
            Assert.That(counts[FurnitureKind.Table], Is.EqualTo(24), told);
            Assert.That(counts[FurnitureKind.Armchair], Is.EqualTo(92), told);
            Assert.That(counts[FurnitureKind.Settee], Is.EqualTo(10), told);
            Assert.That(counts[FurnitureKind.Bench], Is.EqualTo(8), told);

            // The purser's and post office's counters, the galley's two ranges (the swimming bath's pool is no range).
            Assert.That(counts[FurnitureKind.Counter], Is.EqualTo(4), told);
            Assert.That(counts[FurnitureKind.Range], Is.EqualTo(2), told);

            // The gymnasium's two pieces, and her working passage's stores.
            Assert.That(counts[FurnitureKind.Apparatus], Is.EqualTo(2), told);
            Assert.That(counts[FurnitureKind.Stores], Is.EqualTo(48), told);
            Assert.That(counts[FurnitureKind.Berth], Is.EqualTo(0), "her staterooms' berths are no boxes of hers: " + told);
        }

        private static ShipBlocker Box(Rect2 area, double height, string name)
        {
            return new ShipBlocker { Shape = ShipBlocker.BlockerShape.Box, Area = area, Bottom = 0.0, Top = height, Name = name };
        }
    }
}
