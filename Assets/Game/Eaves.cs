using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// The strip of a cell's box that lies outside its walls: a cell's box reaches as far as its
    /// roof, and a deckhouse's roof stands out past its walls, so the hand's breadth between the
    /// outside of a wall and the edge of the box is in the cell but under the open sky — what
    /// looks at it looks out of her, not in (#153). A point is under the eaves when it stands
    /// between a wall of hers and a side of its cell no further apart than Reach, nothing of hers
    /// between it and the side, and past the side the open air (OpenAir) with nothing over it
    /// — or a promenade under a deck, open at its side to the sea (Promenade), the wall then as
    /// much as PromenadeReach in from the side: the Titanic's A deck under her boat deck (#187),
    /// screened forward of her lounge (#228).
    /// The inside of a room has no wall that near behind what it looks out at, even by a doorway.
    /// </summary>
    public sealed class Eaves
    {
        /// <summary>The furthest a wall and the side of its cell's box stand apart for what lies between to be under the eaves, in metres.</summary>
        public const double Reach = 0.5;

        /// <summary>
        /// The furthest a wall stands in from its cell's side for what lies between to look out
        /// over a promenade open to the sea (Promenade), and how far out past the side its open
        /// side is looked for, in steps of Step, in metres.
        /// </summary>
        public const double PromenadeReach = 1.0;
        public const double PromenadeOut = 6.0;
        public const double Step = 0.25;

        /// <summary>How far past a cell's side the point asked whether it is open air lies.</summary>
        public const double Past = 0.02;

        /// <summary>How far the open air past a cell's side reaches for it to be the open air, not a sliver.</summary>
        public const double Clear = 0.1;

        /// <summary>How far past a cell's side what stands over the open air past it is looked for from, a hair past the side.</summary>
        private const double Edge = 0.001;

        private readonly ShipLayout _layout;
        private readonly CellMap _cells;
        private readonly HullShape _shell;
        private RoomSpace? _rooms;

        /// <summary>Per cell, the boxes of her blockers and decks round it, gathered when first asked for.</summary>
        private readonly Dictionary<int, List<Box>> _round = new Dictionary<int, List<Box>>();

        /// <summary>Her eaves over her cells and her drawn shell; her rooms' space given, or made when first wanted.</summary>
        public Eaves(ShipLayout layout, CellMap cells, HullShape shell, RoomSpace? rooms = null)
        {
            _layout = layout;
            _cells = cells;
            _shell = shell;
            _rooms = rooms;
        }

        /// <summary>Whether a ship point in one of her cells is outside its walls, under the eaves of its roof.</summary>
        public bool Under(Vec3 point)
        {
            return Under(point, _cells.CellAt(point));
        }

        /// <summary>Whether a ship point in one of her cells is outside its walls, under the eaves of its roof: the cell it is in (CellMap.CellAt) given.</summary>
        public bool Under(Vec3 point, int cell)
        {
            if (cell == CellMap.None)
            {
                return false;
            }

            FloodCell box = _cells.Structure.Cells[cell];
            return Open(cell, point, new Vec3(-1.0, 0.0, 0.0), point.X - box.Low.X)
                || Open(cell, point, new Vec3(1.0, 0.0, 0.0), box.High.X - point.X)
                || Open(cell, point, new Vec3(0.0, 0.0, -1.0), point.Z - box.Low.Z)
                || Open(cell, point, new Vec3(0.0, 0.0, 1.0), box.High.Z - point.Z);
        }

        /// <summary>
        /// Whether a ship point is in the open air as her cells and her shell have it: in none of
        /// her cells, and over her sheer — where no plating of hers stands between it and her
        /// inside (HullShape), so not the sliver between a cell and her side. Her shell is asked
        /// first, the cheaper question: two of three points her eaves ask of stand under her
        /// sheer, and finding the cell a point is in was most of the asking (#312).
        /// </summary>
        public static bool OpenAir(CellMap cells, HullShape shell, Vec3 point)
        {
            double x = Math.Max(shell.Stations[0], Math.Min(shell.Stations[shell.Stations.Count - 1], point.X));
            double keel = shell.Keel(x);
            if (double.IsNaN(keel) || !(point.Y > keel) || !double.IsNaN(shell.Breadth(x, point.Y, point.Z >= 0.0 ? 1 : -1)))
            {
                return false;
            }

            return !cells.Covered(point);
        }

        /// <summary>Whether a point looks out of its cell's side one way, that side so far off.</summary>
        private bool Open(int cell, Vec3 point, Vec3 way, double far)
        {
            // Past the side the open air first: most points of her look out of their cell's side
            // into another cell, and walking across to the side (Roomless) is the dearer question,
            // most of a Titanic's load when it was asked first (#298).
            Vec3 side = point + (way * (far + Edge));
            Vec3 past = point + (way * (far + Past));
            Vec3 beyond = past + (way * Clear);
            if (!OpenAir(_cells, _shell, past) || !OpenAir(_cells, _shell, beyond))
            {
                return false;
            }

            // Further in than PromenadeReach, only across what no room of hers holds (#204); and
            // further in than Reach, only through no wall at its height on the way to the side,
            // as the walls round it are asked below. That asked before the walks out (Roomless,
            // Promenade), the cheaper question: most points along her A deck's houses look down
            // her promenade at a wall short of its end, and the walks were most of her load (#312).
            if (far > PromenadeReach && !OverSheer(point))
            {
                return false;
            }

            if (far > Reach && Walled(cell, point, past))
            {
                return false;
            }

            if (far > PromenadeReach && !Roomless(point, way, far))
            {
                return false;
            }

            // Past Reach, or under a deck or a roof over what is past the side, only a promenade
            // open to the sea is out of doors; asked once, when first wanted.
            bool? promenade = null;
            bool Opens() => promenade ??= Promenade(point, way, far);
            if (far > Reach && !Opens())
            {
                return false;
            }

            // The wall it stands before, no further from the side than Reach (or PromenadeReach,
            // or, across what no room holds, just behind it).
            Vec3 behind = point - (way * (far > PromenadeReach ? Clear : (far > Reach ? PromenadeReach : Reach) - far));
            bool backed = false;
            foreach (Box wall in RoundOf(cell))
            {
                // A deck or a roof over what is past the side: not the open sky, but a promenade's deckhead.
                if (wall.Crosses(side, beyond) && wall.High.Y > point.Y && !Opens())
                {
                    return false;
                }

                if (wall.Deck || wall.Low.Y > point.Y || wall.High.Y <= point.Y)
                {
                    continue;
                }

                // A wall between the point and the side: it looks at the wall, not out.
                if (wall.Crosses(point, past))
                {
                    return false;
                }

                backed |= wall.Crosses(behind, point);
            }

            // Across what no room holds, it need stand before no wall: the deck and the deckhead
            // over a promenade look out at the sea as its walls do.
            return backed || far > PromenadeReach || Roomless(point, way, far);
        }

        /// <summary>
        /// Whether a wall round a cell — a blocker's box (RoundOf), not a deck — stands at a
        /// point's height between it and a point past its cell's side (Open). Only the blockers
        /// filed in the squares of her plan the way across runs through are asked, from the
        /// point's own on (Walls): a box the way crosses reaches into one of them. Going through
        /// every box round a cell, thousands of a Titanic's, was most of her eaves (#312).
        /// </summary>
        private bool Walled(int cell, Vec3 point, Vec3 past)
        {
            FloodCell box = _cells.Structure.Cells[cell];
            double reach = Reach + Past + Clear + 0.01;
            double fromX = box.Low.X - reach;
            double toX = box.High.X + reach;
            double fromZ = box.Low.Z - reach;
            double toZ = box.High.Z + reach;
            (Box[] walls, Dictionary<(int, int), List<int>> filed) = Walls();
            int x = Key(point.X);
            int z = Key(point.Z);
            int endX = Key(past.X);
            int endZ = Key(past.Z);
            int stepX = endX >= x ? 1 : -1;
            int stepZ = endZ >= z ? 1 : -1;
            for (int squareX = x; squareX != endX + stepX; squareX += stepX)
            {
                for (int squareZ = z; squareZ != endZ + stepZ; squareZ += stepZ)
                {
                    if (!filed.TryGetValue((squareX, squareZ), out List<int>? near))
                    {
                        continue;
                    }

                    foreach (int index in near)
                    {
                        // Round the cell as RoundOf has it: a blocker no nearer, or no higher, is not asked.
                        Box wall = walls[index];
                        if (!(wall.Low.X < toX && wall.High.X > fromX && wall.Low.Z < toZ && wall.High.Z > fromZ && wall.High.Y > box.Low.Y))
                        {
                            continue;
                        }

                        if (wall.Low.Y > point.Y || wall.High.Y <= point.Y)
                        {
                            continue;
                        }

                        if (wall.Crosses(point, past))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>Her blockers' boxes, by their number in her layout, as RoundOf makes them; per square of her plan, the numbers of those whose plans reach into it. Filed when first asked for.</summary>
        private Box[]? _walls;
        private Dictionary<(int, int), List<int>>? _filedWalls;

        private (Box[] Walls, Dictionary<(int, int), List<int>> Filed) Walls()
        {
            if (_walls == null || _filedWalls == null)
            {
                _walls = new Box[_layout.Blockers.Count];
                _filedWalls = new Dictionary<(int, int), List<int>>();
                for (int index = 0; index < _walls.Length; index++)
                {
                    ShipBlocker blocker = _layout.Blockers[index];
                    bool square = blocker.Shape == ShipBlocker.BlockerShape.Box;
                    Vec2 radius = new Vec2(blocker.Radius, blocker.Radius);
                    Vec2 low = square ? blocker.Area.Position : blocker.Centre - radius;
                    Vec2 high = square ? blocker.Area.End : blocker.Centre + radius;
                    _walls[index] = new Box(new Vec3(low.X, blocker.Bottom, low.Y), new Vec3(high.X, blocker.Top, high.Y), false);
                    File(_filedWalls, low, high, index);
                }
            }

            return (_walls, _filedWalls);
        }

        /// <summary>
        /// Whether all a point looks across to its cell's side, so far off, is held by no room of
        /// hers (RoomSpace), over her sheer where no plating of hers walls it in: open deck
        /// inside a cell's box, as her promenade forward of her lounge
        /// is inside her A deck's — which the Godot game, sorting by her rooms and not her
        /// cells, draws in the open air (#204).
        /// </summary>
        private bool Roomless(Vec3 point, Vec3 way, double far)
        {
            if (!OverSheer(point))
            {
                return false;
            }

            _rooms ??= new RoomSpace(_layout);
            for (double onward = Past; onward < far + Step; onward += Step)
            {
                Vec3 at = point + (way * Math.Min(onward, far));
                if (!OverSheer(at) || _rooms.Holds(at))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether a ship point stands over her sheer, where no plating of hers walls it in (HullShape).</summary>
        private bool OverSheer(Vec3 at)
        {
            return OverSheer(_shell, at);
        }

        /// <summary>Whether a ship point stands over a drawn shell's sheer, where no plating walls it in.</summary>
        public static bool OverSheer(HullShape shell, Vec3 at)
        {
            double x = Math.Max(shell.Stations[0], Math.Min(shell.Stations[shell.Stations.Count - 1], at.X));
            return double.IsNaN(shell.Breadth(x, at.Y, at.Z >= 0.0 ? 1 : -1));
        }

        /// <summary>
        /// Whether what a point looks out at past its cell's side is a promenade open to the sea
        /// (#187): going on out the same way a Step at a time, in the open air (OpenAir) and through
        /// no blocker of hers standing at the point's height, it comes out from under every deck
        /// and roof of hers within PromenadeOut — and there no deck of hers lies under it, so it
        /// has come out over her side, to the sea. It may go through one wall on the way, a
        /// screen along her side (#228). A recess roofed over that opens onto an open deck of
        /// hers, as under her B deck's overhang aft over her after well deck, is not one.
        /// </summary>
        private bool Promenade(Vec3 point, Vec3 way, double far)
        {
            ShipBlocker? screen = null;
            for (double onward = far + Past; onward <= far + PromenadeOut; onward += Step)
            {
                Vec3 at = point + (way * onward);
                if (!OpenAir(_cells, _shell, at))
                {
                    return false;
                }

                bool over = false;
                bool under = false;
                bool screened = false;
                foreach (ShipBlocker blocker in Near(at))
                {
                    if (!Holds(blocker, at))
                    {
                        continue;
                    }

                    // One wall at the point's height it goes through: a screen along her side, as
                    // her A deck's forward of her lounge, windowed to the sea (#228) — so long as
                    // past it, it comes out over the sea.
                    if (blocker.Bottom <= point.Y && blocker.Top > point.Y)
                    {
                        if ((screen != null && screen != blocker) || !RoomWalls.IsWall(blocker))
                        {
                            return false;
                        }

                        screen = blocker;
                        screened = true;
                        continue;
                    }

                    over |= blocker.Bottom > point.Y;
                    under |= blocker.Top <= point.Y;
                }

                foreach (ShipPlatform platform in DecksNear(at))
                {
                    if (platform.Contains(at.X, at.Z))
                    {
                        over |= platform.Height > point.Y;
                        under |= platform.Height <= point.Y;
                    }
                }

                if (!over && !screened)
                {
                    return !under;
                }
            }

            return false;
        }

        /// <summary>The side of a square of her plan her blockers and decks are filed by, for Promenade, in metres.</summary>
        private const double Square = 2.0;

        /// <summary>Per square of her plan, her blockers and her decks whose plans reach into it, in her layout's order; filed when first asked for.</summary>
        private Dictionary<(int, int), List<ShipBlocker>>? _blockers;
        private Dictionary<(int, int), List<ShipPlatform>>? _decks;

        private static readonly List<ShipBlocker> NoBlockers = new List<ShipBlocker>();
        private static readonly List<ShipPlatform> NoDecks = new List<ShipPlatform>();

        private static int Key(double along)
        {
            return (int)Math.Floor(along / Square);
        }

        /// <summary>
        /// Her blockers whose plan may hold a point's, in her layout's order: Promenade asks it
        /// at every step out from every point near a cell's side, and went through all of a
        /// Titanic's blockers each time, most of her load (#298).
        /// </summary>
        private List<ShipBlocker> Near(Vec3 at)
        {
            if (_blockers == null)
            {
                _blockers = new Dictionary<(int, int), List<ShipBlocker>>();
                foreach (ShipBlocker blocker in _layout.Blockers)
                {
                    bool square = blocker.Shape == ShipBlocker.BlockerShape.Box;
                    Vec2 radius = new Vec2(blocker.Radius, blocker.Radius);
                    Vec2 low = square ? blocker.Area.Position : blocker.Centre - radius;
                    Vec2 high = square ? blocker.Area.End : blocker.Centre + radius;
                    File(_blockers, low, high, blocker);
                }
            }

            return _blockers.TryGetValue((Key(at.X), Key(at.Z)), out List<ShipBlocker>? near) ? near : NoBlockers;
        }

        /// <summary>Her decks whose plan may hold a point's, in her layout's order.</summary>
        private List<ShipPlatform> DecksNear(Vec3 at)
        {
            if (_decks == null)
            {
                _decks = new Dictionary<(int, int), List<ShipPlatform>>();
                foreach (ShipPlatform platform in _layout.Platforms)
                {
                    File(_decks, platform.Area.Position, platform.Area.End, platform);
                }
            }

            return _decks.TryGetValue((Key(at.X), Key(at.Z)), out List<ShipPlatform>? near) ? near : NoDecks;
        }

        /// <summary>Files a thing under every square its plan, from its low corner to its high one, reaches into, edges and all.</summary>
        private static void File<T>(Dictionary<(int, int), List<T>> squares, Vec2 low, Vec2 high, T thing)
        {
            for (int x = Key(low.X); x <= Key(high.X); x++)
            {
                for (int z = Key(low.Y); z <= Key(high.Y); z++)
                {
                    if (!squares.TryGetValue((x, z), out List<T>? held))
                    {
                        held = new List<T>();
                        squares[(x, z)] = held;
                    }

                    held.Add(thing);
                }
            }
        }

        /// <summary>Whether a blocker's plan holds a point's.</summary>
        private static bool Holds(ShipBlocker blocker, Vec3 at)
        {
            return blocker.Shape == ShipBlocker.BlockerShape.Box
                ? at.X >= blocker.Area.Position.X && at.X <= blocker.Area.End.X && at.Z >= blocker.Area.Position.Y && at.Z <= blocker.Area.End.Y
                : new Vec2(at.X, at.Z).DistanceTo(blocker.Centre) <= blocker.Radius;
        }

        private List<Box> RoundOf(int cell)
        {
            if (_round.TryGetValue(cell, out List<Box>? round))
            {
                return round;
            }

            FloodCell box = _cells.Structure.Cells[cell];
            double reach = Reach + Past + Clear + 0.01;
            double fromX = box.Low.X - reach;
            double toX = box.High.X + reach;
            double fromZ = box.Low.Z - reach;
            double toZ = box.High.Z + reach;
            round = new List<Box>();
            foreach (ShipBlocker blocker in _layout.Blockers)
            {
                bool square = blocker.Shape == ShipBlocker.BlockerShape.Box;
                Vec2 radius = new Vec2(blocker.Radius, blocker.Radius);
                Vec2 low = square ? blocker.Area.Position : blocker.Centre - radius;
                Vec2 high = square ? blocker.Area.End : blocker.Centre + radius;
                if (low.X < toX && high.X > fromX && low.Y < toZ && high.Y > fromZ && blocker.Top > box.Low.Y)
                {
                    round.Add(new Box(new Vec3(low.X, blocker.Bottom, low.Y), new Vec3(high.X, blocker.Top, high.Y), false));
                }
            }

            foreach (ShipPlatform platform in _layout.Platforms)
            {
                Vec2 low = platform.Area.Position;
                Vec2 high = platform.Area.End;
                if (low.X < toX && high.X > fromX && low.Y < toZ && high.Y > fromZ && platform.Height > box.Low.Y)
                {
                    round.Add(new Box(new Vec3(low.X, platform.Height, low.Y), new Vec3(high.X, platform.Height, high.Y), true));
                }
            }

            _round[cell] = round;
            return round;
        }

        /// <summary>A blocker's box, or a deck's sheet (Deck): a roof to what is under it, never a wall.</summary>
        private readonly struct Box
        {
            public readonly Vec3 Low;
            public readonly Vec3 High;
            public readonly bool Deck;

            public Box(Vec3 low, Vec3 high, bool deck)
            {
                Low = low;
                High = high;
                Deck = deck;
            }

            /// <summary>Whether the plan of a level run from one point to another, along her or across her, passes through the box's.</summary>
            public bool Crosses(Vec3 from, Vec3 to)
            {
                return Math.Min(from.X, to.X) < High.X && Math.Max(from.X, to.X) > Low.X
                    && Math.Min(from.Z, to.Z) < High.Z && Math.Max(from.Z, to.Z) > Low.Z;
            }
        }
    }
}
