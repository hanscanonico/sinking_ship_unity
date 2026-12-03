using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her rooms as the Godot game's ShipSpace.outdoors has them: a point is in a room where
    /// it stands in the room's area, over its floor and under its deckhead (RoomWalls.Ceiling),
    /// each grown by Inside. What no room holds the Godot game draws in the open air; Eaves
    /// asks it where a wall looks across a cell's box to the open sea (#204). Read off her
    /// data alone.
    /// </summary>
    /// <remarks>
    /// Asked at every step of every look a point of her drawing takes across a room, millions
    /// of times for a Titanic, it works out a deckhead only where it must (#298): a room's
    /// deckhead stands between two heights over all its area (Bounds), so a point over the
    /// higher is in it nowhere and a point under the lower is in it wherever its area holds
    /// it; and between them the deckhead is RoomWalls.Ceiling's from the few decks and slabs
    /// that can be it (RoomWalls.CeilingAmong), gathered once.
    /// </remarks>
    public sealed class RoomSpace
    {
        /// <summary>The margin round a room's box a point is judged in it by (ShipSpace.INSIDE).</summary>
        public const double Inside = 0.02;

        /// <summary>The side of the squares her rooms are looked up in, in metres.</summary>
        private const double Square = 2.0;

        /// <summary>Per square of her plan, the rooms whose grown area reaches into it, in her rooms' order.</summary>
        private readonly Dictionary<(int, int), List<Room>> _squares = new Dictionary<(int, int), List<Room>>();

        /// <summary>One of her rooms as a point is tried against it.</summary>
        private sealed class Room
        {
            public ShipRoom Of = null!;

            /// <summary>Its area grown by Inside.</summary>
            public Rect2 Grown;

            /// <summary>The lowest a point in it may stand: Inside under its floor.</summary>
            public double Floor;

            /// <summary>Inside over the highest its deckhead stands anywhere: a point higher is in it nowhere.</summary>
            public double Over;

            /// <summary>Inside over the lowest its deckhead stands anywhere: a point no higher, over its floor and in its area, is in it.</summary>
            public double Under;

            /// <summary>What can be its deckhead (RoomWalls.Roofing), less the decks higher than its deckhead stands anywhere.</summary>
            public List<ShipPlatform> Decks = null!;
            public List<ShipBlocker> Slabs = null!;
        }

        public RoomSpace(ShipLayout layout)
        {
            RoomWalls walls = new RoomWalls(layout);
            foreach (ShipRoom of in layout.Rooms)
            {
                Rect2 area = of.Area.Grow(Inside);
                List<ShipPlatform> decks = new List<ShipPlatform>();
                List<ShipBlocker> slabs = new List<ShipBlocker>();
                walls.Roofing(of, area, decks, slabs);
                (double lowest, double highest) = Bounds(of, area, decks, slabs);

                // A deck higher than the deckhead stands anywhere is never the lowest over a point:
                // where it roofs one, a lower deck roofs it too.
                decks.RemoveAll(deck => deck.Height > highest);
                Room room = new Room
                {
                    Of = of,
                    Grown = area,
                    Floor = of.FloorHeight - Inside,
                    Over = highest + Inside,
                    Under = lowest + Inside,
                    Decks = decks,
                    Slabs = slabs,
                };

                for (int x = Key(area.Position.X); x <= Key(area.End.X); x++)
                {
                    for (int z = Key(area.Position.Y); z <= Key(area.End.Y); z++)
                    {
                        if (!_squares.TryGetValue((x, z), out List<Room>? held))
                        {
                            held = new List<Room>();
                            _squares[(x, z)] = held;
                        }

                        held.Add(room);
                    }
                }
            }
        }

        /// <summary>Whether a ship point stands in one of her rooms, under its deckhead (ShipSpace.outdoors, negated).</summary>
        public bool Holds(Vec3 at)
        {
            if (!_squares.TryGetValue((Key(at.X), Key(at.Z)), out List<Room>? near))
            {
                return false;
            }

            Vec2 plan = new Vec2(at.X, at.Z);
            foreach (Room room in near)
            {
                if (at.Y < room.Floor || at.Y > room.Over || !room.Grown.HasPoint(plan))
                {
                    continue;
                }

                if (at.Y <= room.Under)
                {
                    return true;
                }

                if (at.Y <= RoomWalls.CeilingAmong(room.Of, at.X, at.Z, room.Decks, room.Slabs) + Inside)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The lowest and the highest a room's deckhead stands (RoomWalls.Ceiling) over any point
        /// of an area of it, or past them, from what can roof it there (RoomWalls.Roofing). The
        /// area is cut into boxes by the decks' edges, so each deck roofs all of a box's inside
        /// or none of it: where some deck roofs a box's inside, the deckhead over all of it, edges
        /// and all, is at the most the lowest of those; where none does, the open room's height
        /// over its inside and at the most the highest deck its edges touch. Under a deck, the
        /// slabs only bring a deckhead lower; and every deckhead is the open room's height (where
        /// some box no deck roofs), a deck's or a slab's.
        /// </summary>
        public static (double Lowest, double Highest) Bounds(ShipRoom room, Rect2 area, List<ShipPlatform> decks, List<ShipBlocker> slabs)
        {
            double open = room.FloorHeight + RoomWalls.OpenRoom;
            List<double> xs = Cuts(area.Position.X, area.End.X, decks, true);
            List<double> zs = Cuts(area.Position.Y, area.End.Y, decks, false);
            double highest = double.NegativeInfinity;
            bool bare = false;
            for (int column = 0; column + 1 < xs.Count; column++)
            {
                double x0 = xs[column];
                double x1 = xs[column + 1];
                for (int row = 0; row + 1 < zs.Count; row++)
                {
                    double z0 = zs[row];
                    double z1 = zs[row + 1];
                    double roofing = double.PositiveInfinity;
                    double touching = double.NegativeInfinity;
                    foreach (ShipPlatform deck in decks)
                    {
                        Vec2 low = deck.Area.Position;
                        Vec2 high = deck.Area.End;
                        if (low.X > x1 || high.X < x0 || low.Y > z1 || high.Y < z0)
                        {
                            continue;
                        }

                        touching = Math.Max(touching, deck.Height);
                        if (low.X <= x0 && high.X >= x1 && low.Y <= z0 && high.Y >= z1)
                        {
                            roofing = Math.Min(roofing, deck.Height);
                        }
                    }

                    if (roofing < double.PositiveInfinity)
                    {
                        highest = Math.Max(highest, roofing);
                    }
                    else
                    {
                        bare = true;
                        highest = Math.Max(highest, Math.Max(open, touching));
                    }
                }
            }

            double lowest = bare ? open : double.PositiveInfinity;
            foreach (ShipPlatform deck in decks)
            {
                lowest = Math.Min(lowest, deck.Height);
            }

            foreach (ShipBlocker slab in slabs)
            {
                lowest = Math.Min(lowest, slab.Bottom);
            }

            return (lowest, highest);
        }

        /// <summary>Where the decks' edges cut a side of an area, its ends included, low to high, each once.</summary>
        private static List<double> Cuts(double from, double to, List<ShipPlatform> decks, bool alongX)
        {
            List<double> cuts = new List<double> { from, to };
            foreach (ShipPlatform deck in decks)
            {
                double low = alongX ? deck.Area.Position.X : deck.Area.Position.Y;
                double high = alongX ? deck.Area.End.X : deck.Area.End.Y;
                if (low > from && low < to)
                {
                    cuts.Add(low);
                }

                if (high > from && high < to)
                {
                    cuts.Add(high);
                }
            }

            cuts.Sort();
            List<double> distinct = new List<double>(cuts.Count);
            foreach (double cut in cuts)
            {
                if (distinct.Count == 0 || cut != distinct[distinct.Count - 1])
                {
                    distinct.Add(cut);
                }
            }

            return distinct;
        }

        private static int Key(double along)
        {
            return (int)Math.Floor(along / Square);
        }
    }
}
