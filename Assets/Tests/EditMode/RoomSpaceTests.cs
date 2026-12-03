using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// RoomSpace answers whether a point stands in one of her rooms without working out a
    /// deckhead it need not (#298): its answer is held here to the rule it stands for, asked
    /// the long way — every room of hers, its floor, its area and RoomWalls.Ceiling over the
    /// point, each grown by Inside — at the points where the two could part: every room's
    /// edges and middle, at its floor, at the heights of every deck and slab that can roof it
    /// and a hair either side of each, and at random points over the whole ship.
    /// </summary>
    public class RoomSpaceTests
    {
        /// <summary>A hair: far under any measure of hers, far over a double's last place at her size.</summary>
        private const double Hair = 1e-9;

        /// <summary>How many points over her whole box are tried at random, besides those of her rooms.</summary>
        private const int Scattered = 20000;

        /// <summary>How many threads at the most share a ship's rooms out between them.</summary>
        private const int Workers = 8;

        [TestCaseSource(nameof(Ships))]
        public void ItAnswersAsEveryRoomAndItsDeckheadSay(string name)
        {
            ShipLayout? found = new Fleet(DataRoot()).Layout(name);
            Assert.That(found, Is.Not.Null, "no ship " + name);
            ShipLayout layout = found!;
            // Her rooms shared out in turn between workers, each with its own RoomSpace and
            // RoomWalls — neither is safe to share —, the random points the last share.
            int workers = Math.Max(1, Math.Min(Environment.ProcessorCount, Workers));
            int[] tried = new int[workers];
            int[] held = new int[workers];
            string?[] wrong = new string?[workers];
            System.Threading.Tasks.Parallel.For(0, workers, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers }, worker =>
            {
                RoomSpace space = new RoomSpace(layout);
                RoomWalls walls = new RoomWalls(layout);
                void Try(Vec3 at, List<ShipRoom> rooms)
                {
                    bool expected = Holds(rooms, walls, at);
                    if (space.Holds(at) != expected && wrong[worker] == null)
                    {
                        wrong[worker] = name + " at " + at.X.ToString("R", CultureInfo.InvariantCulture) + ", " + at.Y.ToString("R", CultureInfo.InvariantCulture) + ", " + at.Z.ToString("R", CultureInfo.InvariantCulture) + ": " + (expected ? "held" : "in no room") + " the long way";
                    }

                    tried[worker]++;
                    held[worker] += expected ? 1 : 0;
                }

                for (int index = worker; index < layout.Rooms.Count; index += workers)
                {
                    // Only a room whose grown area reaches the points tried round this one can hold any of them.
                    Rect2 reach = layout.Rooms[index].Area.Grow(RoomSpace.Inside).Grow(Hair * 4.0);
                    List<ShipRoom> near = layout.Rooms.FindAll(other => other.Area.Grow(RoomSpace.Inside).Intersects(reach, true));
                    foreach (Vec3 at in Points(layout.Rooms[index], walls))
                    {
                        Try(at, near);
                    }
                }

                if (worker == workers - 1)
                {
                    foreach (Vec3 at in Scatter(layout))
                    {
                        Try(at, layout.Rooms);
                    }
                }
            });

            foreach (string? one in wrong)
            {
                Assert.That(one, Is.Null, one);
            }

            int all = 0;
            int inside = 0;
            for (int worker = 0; worker < workers; worker++)
            {
                all += tried[worker];
                inside += held[worker];
            }

            TestContext.Out.WriteLine(name + ": " + all + " points tried, " + inside + " in her rooms");
            // Not a vacuous agreement: the points fall both in her rooms and out of them.
            Assert.That(inside, Is.GreaterThan(all / 20), name + ": too few points in her rooms");
            Assert.That(all - inside, Is.GreaterThan(all / 20), name + ": too few points out of them");
        }

        /// <summary>
        /// The two heights a room's deckhead stands between (RoomSpace.Bounds) hold it over every
        /// corner, side and middle of the boxes her decks' edges cut the room's grown area into,
        /// where the decks over a point change.
        /// </summary>
        [TestCaseSource(nameof(Ships))]
        public void ARoomsDeckheadStandsBetweenItsBounds(string name)
        {
            ShipLayout layout = new Fleet(DataRoot()).Layout(name)!;
            int workers = Math.Max(1, Math.Min(Environment.ProcessorCount, Workers));
            int[] tried = new int[workers];
            string?[] wrong = new string?[workers];
            System.Threading.Tasks.Parallel.For(0, workers, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers }, worker =>
            {
                RoomWalls walls = new RoomWalls(layout);
                for (int index = worker; index < layout.Rooms.Count; index += workers)
                {
                    ShipRoom room = layout.Rooms[index];
                    Rect2 grown = room.Area.Grow(RoomSpace.Inside);
                    List<ShipPlatform> decks = new List<ShipPlatform>();
                    List<ShipBlocker> slabs = new List<ShipBlocker>();
                    walls.Roofing(room, grown, decks, slabs);
                    (double lowest, double highest) = RoomSpace.Bounds(room, grown, decks, slabs);
                    List<double> xs = new List<double> { grown.Position.X, grown.End.X };
                    List<double> zs = new List<double> { grown.Position.Y, grown.End.Y };
                    foreach (ShipPlatform deck in layout.Platforms)
                    {
                        xs.Add(deck.Area.Position.X);
                        xs.Add(deck.Area.End.X);
                        zs.Add(deck.Area.Position.Y);
                        zs.Add(deck.Area.End.Y);
                    }

                    xs = Within(xs, grown.Position.X, grown.End.X);
                    zs = Within(zs, grown.Position.Y, grown.End.Y);
                    foreach (double x in xs)
                    {
                        foreach (double z in zs)
                        {
                            double ceiling = walls.Ceiling(room, x, z);
                            tried[worker]++;
                            if ((ceiling < lowest || ceiling > highest) && wrong[worker] == null)
                            {
                                wrong[worker] = name + "'s " + room.Name + ": its deckhead " + ceiling.ToString("R", CultureInfo.InvariantCulture) + " at "
                                    + x.ToString("R", CultureInfo.InvariantCulture) + ", " + z.ToString("R", CultureInfo.InvariantCulture) + " is not between "
                                    + lowest.ToString("R", CultureInfo.InvariantCulture) + " and " + highest.ToString("R", CultureInfo.InvariantCulture);
                            }
                        }
                    }
                }
            });

            foreach (string? one in wrong)
            {
                Assert.That(one, Is.Null, one);
            }

            int all = 0;
            foreach (int one in tried)
            {
                all += one;
            }

            TestContext.Out.WriteLine(name + ": " + all + " deckheads tried");
            Assert.That(all, Is.GreaterThan(layout.Rooms.Count * 9), name + ": too few deckheads tried");
        }

        /// <summary>The cuts that fall in a side of an area, its ends among them, each once, low to high, and the middles between them.</summary>
        private static List<double> Within(List<double> cuts, double from, double to)
        {
            List<double> kept = cuts.FindAll(cut => cut >= from && cut <= to);
            kept.Sort();
            List<double> points = new List<double>();
            for (int at = 0; at < kept.Count; at++)
            {
                if (at > 0 && kept[at] == kept[at - 1])
                {
                    continue;
                }

                if (points.Count > 0)
                {
                    points.Add((points[points.Count - 1] + kept[at]) * 0.5);
                }

                points.Add(kept[at]);
            }

            return points;
        }

        /// <summary>The rule, the long way (ShipSpace.outdoors, negated): some room of hers holds the point over its floor and under its deckhead.</summary>
        private static bool Holds(List<ShipRoom> rooms, RoomWalls walls, Vec3 at)
        {
            Vec2 plan = new Vec2(at.X, at.Z);
            foreach (ShipRoom room in rooms)
            {
                if (at.Y >= room.FloorHeight - RoomSpace.Inside && room.Area.Grow(RoomSpace.Inside).HasPoint(plan)
                    && at.Y <= walls.Ceiling(room, at.X, at.Z) + RoomSpace.Inside)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The points tried round a room: its corners, edges and middle, at the heights where an answer could turn.</summary>
        private static List<Vec3> Points(ShipRoom room, RoomWalls walls)
        {
            Rect2 grown = room.Area.Grow(RoomSpace.Inside);
            List<ShipPlatform> decks = new List<ShipPlatform>();
            List<ShipBlocker> slabs = new List<ShipBlocker>();
            walls.Roofing(room, grown, decks, slabs);
            SortedSet<double> heights = new SortedSet<double>();
            Around(heights, room.FloorHeight - RoomSpace.Inside);
            heights.Add(room.FloorHeight + 1.0);
            Around(heights, room.FloorHeight + RoomWalls.OpenRoom + RoomSpace.Inside);
            foreach (ShipPlatform deck in decks)
            {
                Around(heights, deck.Height + RoomSpace.Inside);
            }

            foreach (ShipBlocker slab in slabs)
            {
                Around(heights, slab.Bottom + RoomSpace.Inside);
            }

            List<Vec3> points = new List<Vec3>();
            foreach (double x in Across(grown.Position.X, grown.End.X))
            {
                foreach (double z in Across(grown.Position.Y, grown.End.Y))
                {
                    foreach (double y in heights)
                    {
                        points.Add(new Vec3(x, y, z));
                    }
                }
            }

            return points;
        }

        /// <summary>Points at random over her whole box, rooms or none.</summary>
        private static List<Vec3> Scatter(ShipLayout layout)
        {
            List<Vec3> points = new List<Vec3>();
            Rect2 box = new Rect2(layout.Rooms[0].Area.Position, Vec2.Zero);
            double low = double.PositiveInfinity;
            double high = double.NegativeInfinity;
            foreach (ShipRoom room in layout.Rooms)
            {
                box = box.Expand(room.Area.Position).Expand(room.Area.End);
                low = Math.Min(low, room.FloorHeight);
                high = Math.Max(high, room.FloorHeight + RoomWalls.OpenRoom);
            }

            System.Random random = new System.Random(298);
            for (int at = 0; at < Scattered; at++)
            {
                points.Add(new Vec3(
                    box.Position.X - 1.0 + (random.NextDouble() * (box.Size.X + 2.0)),
                    low - 1.0 + (random.NextDouble() * (high - low + 4.0)),
                    box.Position.Y - 1.0 + (random.NextDouble() * (box.Size.Y + 2.0))));
            }

            return points;
        }

        /// <summary>A height and a hair either side of it.</summary>
        private static void Around(SortedSet<double> heights, double height)
        {
            heights.Add(height - Hair);
            heights.Add(height);
            heights.Add(height + Hair);
        }

        /// <summary>Along a side of a room's grown area: its ends, a hair outside the low one and inside the high one, and its middle.</summary>
        private static double[] Across(double from, double to)
        {
            return new[] { from - Hair, from, (from + to) * 0.5, to - Hair, to };
        }

        private static IEnumerable<string> Ships()
        {
            return new Fleet(DataRoot()).Names();
        }

        private static string DataRoot()
        {
            return Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data");
        }
    }
}
