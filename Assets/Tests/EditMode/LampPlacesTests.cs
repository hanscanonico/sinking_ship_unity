using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>How many lamps light a room, and where (LampPlaces.All): enough that no floor of a big room lies out of every lamp's reach.</summary>
    public class LampPlacesTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return new MatchChoices { Ship = name }.WithSeed("1").Config(rules)!.Ship;
        }

        /// <summary>A lamp hung high under a tall room's deckhead still reaches the floor under it; one at a cabin's height reaches as far as ever.</summary>
        [Test]
        public void ALampHungHighReachesTheFloor()
        {
            Assert.That(ShipLamps.Reaching(ShipLamps.Height), Is.EqualTo(ShipLamps.Range));
            Assert.That(ShipLamps.Reaching(1.0), Is.EqualTo(ShipLamps.Range));
            Assert.That(ShipLamps.Reaching(9.0), Is.GreaterThanOrEqualTo(9.0f + 3.0f), "the floor of a boiler room, and some of it about");
        }

        /// <summary>
        /// Her lamps placed over her platforms and blockers indexed (LampPlaces.Overhead) are
        /// those placed scanning every one of them, to the bit, in every room of every kind —
        /// where each hangs, on what, how many bulbs and how far it reaches —, and so is every
        /// deckhead and wall asked of a room's middle.
        /// </summary>
        [TestCase("steamer")]
        [TestCase("titanic")]
        [TestCase("trawler")]
        public void HerLampsPlacedOverTheIndexAreThoseScanned(string name)
        {
            ShipLayout layout = Ship(name);
            CellMap? cells = layout.Structure != null ? new CellMap(layout.Structure) : null;
            RoomKind[] kinds = RoomKinds.Of(layout);
            LampPlaces.Overhead overhead = new LampPlaces.Overhead(layout);
            int lamps = 0;
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                ShipRoom room = layout.Rooms[index];
                List<LampPlaces.Hung> scanned = LampPlaces.All(layout, room, cells, kinds[index]);
                List<LampPlaces.Hung> indexed = LampPlaces.All(layout, room, cells, kinds[index], overhead);
                Assert.That(indexed.Count, Is.EqualTo(scanned.Count), room.Name);
                for (int at = 0; at < scanned.Count; at++)
                {
                    LampPlaces.Hung was = scanned[at];
                    LampPlaces.Hung now = indexed[at];
                    Assert.That((now.Light, now.Mount, now.Out, now.Globe, now.Fitted, now.Bulbs, now.Reach), Is.EqualTo((was.Light, was.Mount, was.Out, was.Globe, was.Fitted, was.Bulbs, was.Reach)), room.Name + " lamp " + at);
                }

                lamps += scanned.Count;
                Vec2 middle = room.Area.GetCenter();
                Assert.That(LampPlaces.Deckhead(layout, middle, room.FloorHeight, overhead), Is.EqualTo(LampPlaces.Deckhead(layout, middle, room.FloorHeight)), room.Name + "'s deckhead");
                bool walled = LampPlaces.Wall(layout, room, room.FloorHeight + LampPlaces.OnWall, out Vec3 mount, out Vec3 outward);
                Assert.That(LampPlaces.Wall(layout, room, room.FloorHeight + LampPlaces.OnWall, out Vec3 overMount, out Vec3 overOutward, overhead), Is.EqualTo(walled), room.Name + "'s wall");
                Assert.That((overMount, overOutward), Is.EqualTo((mount, outward)), room.Name + "'s wall");
            }

            Assert.That(lamps, Is.GreaterThan(0), name + " has lamps");
        }

        /// <summary>A small room keeps the one lamp it always had, where it always hung.</summary>
        [Test]
        public void ASmallRoomHasItsOneLamp()
        {
            ShipLayout layout = Ship("steamer");
            CellMap cells = new CellMap(layout.Structure!);
            foreach (ShipRoom room in layout.Rooms)
            {
                if (room.CrawlSpace || room.Area.Size.X > LampPlaces.Spacing || room.Area.Size.Y > LampPlaces.Spacing)
                {
                    continue;
                }

                List<LampPlaces.Hung> lamps = LampPlaces.All(layout, room, cells);
                Assert.That(lamps, Has.Count.EqualTo(1), room.Name);
                Assert.That(lamps[0].Light, Is.EqualTo(LampPlaces.Of(layout, room, cells).Light), room.Name);
            }
        }

        /// <summary>
        /// A big room — a liner's saloon, her third class's general room — is lit all over: each
        /// square of its grid under a deckhead has a lamp of its own, over the room and clear of a
        /// body's head, and her biggest room's floor lies within a lamp's reach everywhere; where a
        /// single lamp in its middle once left most of such a room dark.
        /// </summary>
        [Test]
        public void ABigRoomIsLitAllOver()
        {
            ShipLayout layout = Ship("titanic");
            CellMap cells = new CellMap(layout.Structure!);
            int big = 0;
            foreach (ShipRoom room in layout.Rooms)
            {
                if (room.CrawlSpace || (room.Area.Size.X <= LampPlaces.Spacing && room.Area.Size.Y <= LampPlaces.Spacing))
                {
                    continue;
                }

                List<LampPlaces.Hung> lamps = LampPlaces.All(layout, room, cells);
                big++;
                foreach (LampPlaces.Hung lamp in lamps)
                {
                    Assert.That(room.Area.Grow(0.01).HasPoint(new Vec2(lamp.Light.X, lamp.Light.Z)), Is.True, room.Name + ": a lamp over the room");
                    Assert.That(lamp.Light.Y, Is.GreaterThan(room.FloorHeight + 1.5), room.Name + ": a lamp in a body's way");
                }

                // Every square of the grid with a deckhead over its middle has a lamp of its own.
                int across = LampPlaces.Along(room.Area.Size.X);
                int down = LampPlaces.Along(room.Area.Size.Y);
                Vec2 square = new Vec2(room.Area.Size.X / across, room.Area.Size.Y / down);
                for (int i = 0; i < across; i++)
                {
                    for (int j = 0; j < down; j++)
                    {
                        Vec2 low = room.Area.Position + new Vec2(square.X * i, square.Y * j);
                        Vec2 middle = low + (square * 0.5);
                        if (double.IsNaN(LampPlaces.Deckhead(layout, middle, room.FloorHeight)))
                        {
                            continue;
                        }

                        Rect2 cell = new Rect2(low, square).Grow(0.01);
                        Assert.That(lamps.Exists(lamp => cell.HasPoint(new Vec2(lamp.Light.X, lamp.Light.Z))), Is.True, room.Name + ": a square of it with no lamp");
                    }
                }
            }

            Assert.That(big, Is.GreaterThan(20), "her big rooms");
            ShipRoom open = layout.Rooms[0];
            foreach (ShipRoom room in layout.Rooms)
            {
                if (!room.CrawlSpace && (open.CrawlSpace || room.Area.Size.X * room.Area.Size.Y > open.Area.Size.X * open.Area.Size.Y))
                {
                    open = room;
                }
            }

            List<LampPlaces.Hung> lit = LampPlaces.All(layout, open, cells);
            Assert.That(lit, Has.Count.GreaterThanOrEqualTo(6), "her biggest room, " + open.Name + ": " + open.Area.Size.X + " m by " + open.Area.Size.Y);
            for (double x = open.Area.Position.X + 0.5; x < open.Area.End.X; x += 1.0)
            {
                for (double z = open.Area.Position.Y + 0.5; z < open.Area.End.Y; z += 1.0)
                {
                    double nearest = double.MaxValue;
                    foreach (LampPlaces.Hung lamp in lit)
                    {
                        nearest = System.Math.Min(nearest, new Vec2(lamp.Light.X - x, lamp.Light.Z - z).Length());
                    }

                    Assert.That(nearest, Is.LessThanOrEqualTo(ShipLamps.Range), "its floor at " + x + ", " + z + " out of every lamp's reach");
                }
            }
        }

        /// <summary>
        /// A great room's lamps are electroliers: a cabin keeps its one bulb and its lamp's own
        /// reach, while each lamp of her dining saloon, her lounge and her engine room carries
        /// more and lights past the far corner of its square, so no floor of it lies dark
        /// between its lamps.
        /// </summary>
        [Test]
        public void HerGreatRoomsAreLitByElectroliers()
        {
            ShipLayout layout = new Fleet(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"))).Layout("titanic")!;
            CellMap cells = new CellMap(layout.Structure!);
            RoomKind[] kinds = RoomKinds.Of(layout);
            int great = 0;
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                ShipRoom room = layout.Rooms[index];
                if (room.CrawlSpace)
                {
                    continue;
                }

                List<LampPlaces.Hung> lamps = LampPlaces.All(layout, room, cells, kinds[index]);
                if (!LampPlaces.Great(kinds[index]))
                {
                    foreach (LampPlaces.Hung lamp in lamps)
                    {
                        Assert.That(lamp.Bulbs, Is.EqualTo(1), room.Name + ": a small room's lamp is one bulb");
                        Assert.That(lamp.Reach, Is.EqualTo(0.0), room.Name);
                    }

                    continue;
                }

                great++;
                Vec2 square = new Vec2(room.Area.Size.X / LampPlaces.Along(room.Area.Size.X), room.Area.Size.Y / LampPlaces.Along(room.Area.Size.Y));
                foreach (LampPlaces.Hung lamp in lamps)
                {
                    double drop = lamp.Light.Y - room.FloorHeight;
                    double corner = System.Math.Sqrt((square.X * square.X * 0.25) + (square.Y * square.Y * 0.25) + (drop * drop));
                    Assert.That(lamp.Bulbs, Is.InRange(1, LampPlaces.MostBulbs), room.Name);
                    Assert.That(lamp.Reach, Is.GreaterThanOrEqualTo(System.Math.Min(LampPlaces.ReachMost, corner)), room.Name + ": its lamps reach the corners of their squares");
                    Assert.That(lamp.Reach, Is.LessThanOrEqualTo(LampPlaces.ReachMost), room.Name);
                }
            }

            Assert.That(great, Is.GreaterThan(10), "her great rooms");
            ShipRoom saloon = layout.Rooms.Find(room => room.Name == "first-class dining saloon")!;
            int bulbs = 0;
            foreach (LampPlaces.Hung lamp in LampPlaces.All(layout, saloon, cells, RoomKind.Dining))
            {
                bulbs += lamp.Bulbs;
            }

            double lumens = bulbs * ShipLamps.Lumens / saloon.Area.GetArea();
            Assert.That(lumens, Is.GreaterThanOrEqualTo(LampPlaces.Lighting * 0.8), "her dining saloon is lit to the square metre as a cabin");
        }

        [Test]
        public void AnElectrolierIsSizedToItsSquare()
        {
            Assert.That(LampPlaces.Bulbs(new Vec2(3.0, 3.0), ShipLamps.Height), Is.EqualTo(1), "a cabin's square: the one bulb");
            Assert.That(LampPlaces.Bulbs(new Vec2(7.0, 7.0), ShipLamps.Height), Is.GreaterThan(4), "a saloon's square");
            Assert.That(LampPlaces.Bulbs(new Vec2(7.0, 7.0), 9.0), Is.EqualTo(LampPlaces.MostBulbs), "hung high, as many as it may");
            Assert.That(LampPlaces.Reaching(new Vec2(1.0, 1.0), ShipLamps.Height), Is.EqualTo((double)ShipLamps.Range), "never under a lamp's own reach");
            Assert.That(LampPlaces.Reaching(new Vec2(8.0, 8.0), ShipLamps.Height), Is.GreaterThan(System.Math.Sqrt(32.0 + 4.5)));
            Assert.That(LampPlaces.Reaching(new Vec2(30.0, 30.0), 12.0), Is.EqualTo(LampPlaces.ReachMost));
        }
    }
}
