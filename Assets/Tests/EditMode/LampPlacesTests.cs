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
        /// A big room — a liner's saloon, her third class's open space — is lit all over: each
        /// square of its grid under a deckhead has a lamp of its own, over the room and clear of a
        /// body's head, and the open space's floor lies within a lamp's reach everywhere; where a
        /// single lamp in its middle once left most of such a room dark.
        /// </summary>
        [Test]
        public void ABigRoomIsLitAllOver()
        {
            ShipLayout layout = Ship("small_titanic");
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
            ShipRoom open = layout.Rooms.Find(room => room.Name == "third-class open space")!;
            List<LampPlaces.Hung> lit = LampPlaces.All(layout, open, cells);
            Assert.That(lit, Has.Count.GreaterThanOrEqualTo(6), "her third class's open space, 25 m by 16");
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
    }
}
