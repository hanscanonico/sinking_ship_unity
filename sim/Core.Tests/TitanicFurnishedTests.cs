using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Rust game's tests/titanic_furnished.rs: her furniture, solid boxes in her
    /// data (its ADRs 0134, 0149 to 0151), cuts off no room the reference left in reach, and
    /// stands as a piece of furniture stands — on one room's floor, in no other box, off every
    /// spawn and bonus spot.
    /// </summary>
    [Category("Stairs")]
    public class TitanicFurnishedTests
    {
        /// <summary>The names her furnished boxes go by (the Rust game's FurnitureKind::name), and her WCs' partitions.</summary>
        private static readonly string[] Furnished =
        {
            "berth", "writing_desk", "mess_table", "bench", "counter", "bathtub", "water_closet", "wash_basin",
            "linen_shelves", "bake_oven", "wc_partition",
        };

        /// <summary>The tallest a piece of furniture stands (RoomFurniture.FurnitureHeight); a partition stands taller.</summary>
        private const double FurnitureHeight = 1.2;

        /// <summary>Every room a body walking dry from her first spawn can reach.</summary>
        private static SortedSet<int> Reached(ShipLayout layout)
        {
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = new WalkGraph(layout, surfaces, TestData.Rules());
            Vec3 start = layout.Spawns[0];
            int surface = surfaces.Under(start, TestData.Rules().StepHeight, Surfaces.None);
            Assert.That(surface, Is.Not.EqualTo(Surfaces.None), "her first spawn stands on nothing");
            byte[] reached = graph.Search(start, surface, GraphWalks.Dry(layout)).Reached();
            SortedSet<int> rooms = new SortedSet<int>();
            for (int zone = 0; zone < reached.Length; zone++)
            {
                int room = reached[zone] == 1 ? graph.RoomOf(zone) : -1;
                if (room >= 0)
                {
                    rooms.Add(room);
                }
            }

            return rooms;
        }

        private static List<int> Pieces(ShipLayout layout)
        {
            List<int> pieces = new List<int>();
            for (int index = 0; index < layout.Blockers.Count; index++)
            {
                if (System.Array.IndexOf(Furnished, layout.Blockers[index].Name) >= 0)
                {
                    pieces.Add(index);
                }
            }

            return pieces;
        }

        [Test]
        public void EveryRoomSheHadInReachIsInReachFurnished()
        {
            ShipLayout layout = TestData.Layout("titanic");
            SortedSet<int> ours = Reached(layout);
            SortedSet<int> theirs = Reached(TestData.FromReference(() => TestData.Layout("titanic")));
            List<string> lost = new List<string>();
            foreach (int room in theirs)
            {
                if (!ours.Contains(room))
                {
                    lost.Add(room + " " + layout.Rooms[room].Name);
                }
            }

            Assert.That(theirs.Count, Is.GreaterThan(1000), "the reference's rooms in reach");
            Assert.That(lost, Is.Empty, "rooms her furniture cut off: " + string.Join(", ", lost));
        }

        /// <summary>Only the Titanic's rooms are furnished by name; she has some of every kind her plans hold.</summary>
        [Test]
        public void OnlyTheTitanicIsFurnishedByName()
        {
            Fleet fleet = TestData.Fleet();
            foreach (string name in fleet.Names())
            {
                int count = Pieces(fleet.Layout(name)!).Count;
                Assert.That(count > 0, Is.EqualTo(name == "titanic"), name + ": " + count + " furnished boxes");
            }

            Dictionary<string, int> counts = new Dictionary<string, int>();
            ShipLayout titanic = TestData.Layout("titanic");
            foreach (int index in Pieces(titanic))
            {
                string kind = titanic.Blockers[index].Name;
                counts[kind] = (counts.TryGetValue(kind, out int held) ? held : 0) + 1;
            }

            (string Kind, int Least)[] plans =
            {
                ("berth", 20), ("writing_desk", 30), ("mess_table", 8), ("bench", 16), ("bathtub", 40),
                ("wash_basin", 100), ("water_closet", 100), ("linen_shelves", 8), ("bake_oven", 2),
            };
            foreach ((string kind, int least) in plans)
            {
                int found = counts.TryGetValue(kind, out int held) ? held : 0;
                Assert.That(found, Is.GreaterThanOrEqualTo(least), kind);
            }
        }

        [Test]
        public void EachPieceStandsOnAFloorClearOfEveryOtherBox()
        {
            ShipLayout layout = TestData.Layout("titanic");
            foreach (int index in Pieces(layout))
            {
                ShipBlocker piece = layout.Blockers[index];
                Assert.That(
                    piece.Name == "wc_partition" || piece.Top - piece.Bottom <= FurnitureHeight,
                    Is.True,
                    index + ": too tall");
                bool inARoom = false;
                foreach (ShipRoom room in layout.Rooms)
                {
                    inARoom = inARoom || (System.Math.Abs(room.FloorHeight - piece.Bottom) < 1e-9 && room.Area.Grow(0.001).Encloses(piece.Area));
                }

                Assert.That(inARoom, Is.True, index + " (" + piece.Name + "): not in one room on its floor");
                Rect2 inner = piece.Area.Grow(-0.001);
                for (int other = 0; other < layout.Blockers.Count; other++)
                {
                    ShipBlocker blocker = layout.Blockers[other];
                    if (other == index || blocker.Top <= piece.Bottom || blocker.Bottom >= piece.Top)
                    {
                        continue;
                    }

                    Rect2 plan = blocker.Shape == ShipBlocker.BlockerShape.Box
                        ? blocker.Area
                        : new Rect2(blocker.Centre.X - blocker.Radius, blocker.Centre.Y - blocker.Radius, blocker.Radius * 2.0, blocker.Radius * 2.0);
                    Assert.That(plan.Intersects(inner), Is.False, index + " (" + piece.Name + ") stands in box " + other + " (" + blocker.Name + ")");
                }
            }
        }

        [Test]
        public void NoPieceStandsOnASpawnOrABonusSpot()
        {
            ShipLayout layout = TestData.Layout("titanic");
            double radius = TestData.Rules().BodyRadius;
            List<Vec3> spots = new List<Vec3>(layout.Spawns);
            foreach (ShipBonusSpot spot in layout.BonusSpots)
            {
                spots.Add(spot.Point);
            }

            List<int> pieces = Pieces(layout);
            foreach (Vec3 spot in spots)
            {
                foreach (int index in pieces)
                {
                    ShipBlocker piece = layout.Blockers[index];
                    bool near = System.Math.Abs(spot.Y - piece.Bottom) < 1.0;
                    Assert.That(
                        near && piece.Area.Grow(radius).HasPoint(new Vec2(spot.X, spot.Z)),
                        Is.False,
                        index + " (" + piece.Name + ") stands within a body of " + spot);
                }
            }
        }
    }
}
