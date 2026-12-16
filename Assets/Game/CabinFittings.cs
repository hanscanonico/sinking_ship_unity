using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The walls of the rooms people sleep in dressed (the Godot game's CabinDressing and
    /// LinerBerths), in the models of tools/models/cabins.py, from her data alone:
    ///
    /// a cabin below her main deck (RoomKind.Steerage) a berth slung over a head's height along
    /// one of its side walls, a washstand by her side and a locker by the door on the other,
    /// and by turns a luggage rack, a picture or a coat; a cabin too narrow for furniture
    /// (Cuddy) its berth folded up flat on the long wall with the most room, a luggage rack
    /// over it, a washstand and a coat across; a traced stateroom (Cabin, named a stateroom or
    /// a third-class room) its upper berths on their posts, the berths its name counts that
    /// no box stands for folded flat on its walls, a washstand and a locker where a wall has
    /// room left; a block of berths (Berths) berths slung along every wall long enough, a
    /// washstand and a locker under every third. Curtains are drawn back from each of their
    /// windows.
    ///
    /// Under a head's height everything stands flat on a wall, on a stretch of it with nothing
    /// standing before it — no box, no stair, no pane, no door's leaf lying open (Fittings.
    /// Leaves) —, so nothing stands in a body's way where her data says it can walk; a slung
    /// berth hangs over a head's height, where the deckhead leaves room for its chains, and an
    /// upper berth fills the box of hers it stands for. Drawn only (D6).
    /// </summary>
    public static class CabinFittings
    {
        public const string Washstand = "washstand";
        public const string Locker = "locker";
        public const string Curtains = "curtains";
        public const string Coat = "coat";
        public const string Rack = "luggage_rack";
        public const string Picture = "picture";
        public const string Folded = "folded_berth";
        public const string Chain = "berth_chain";
        public const string Post = "berth_post";

        private static readonly string[] Parts = { Washstand, Locker, Curtains, Coat, Rack, Picture, Folded, Chain, Post, FurnitureFittings.Berth };

        /// <summary>Each wall fitting's reach along its wall either side of its pivot, as made (tools/models/cabins.py): a washstand's towel rail on its right.</summary>
        public const double WashLeft = 0.3;
        public const double WashRight = 0.5;
        public const double LockerHalf = 0.32;
        public const double CoatHalf = 0.25;
        public const double RackHalf = 0.55;
        public const double RackTop = 2.27;
        public const double PictureHalf = 0.15;
        public const double PictureHeight = 1.45;

        /// <summary>The curtains as made: their inner edges this far either side of their middle, their rod this far over it and their hems this far under; how far past a window's glass its frame reaches.</summary>
        public const double CurtainInner = 0.2;
        public const double CurtainRod = 0.3;
        public const double CurtainHem = 0.3;
        public const double FrameClear = 0.1;

        /// <summary>How far out of its wall anything under a head's height stands at most.</summary>
        public const double Flat = 0.12;

        /// <summary>A berth: its length and breadth (RoomDressing.BERTH), its box's height, and an upper's foot over its floor (CabinDressing).</summary>
        public const double BerthLength = 1.9;
        public const double BerthWidth = 0.7;
        public const double BerthRise = 0.44;
        public const double UpperBottom = 1.72;
        public const double PostSide = 0.05;

        /// <summary>Where a slung berth's chains meet it, from its middle: along it, out of its wall and over its foot.</summary>
        public const double EyeAlong = 0.9;
        public const double EyeOut = 0.64;
        public const double EyeUp = 0.4;

        /// <summary>A slung berth's board stands this far under its deckhead at least, for its chains (LinerBerths.SLUNG).</summary>
        public const double Slung = 0.5;

        /// <summary>Over a body's height (the rules' 1.7), the lowest a berth is slung under a low deckhead (the Rust game's ADR 0149).</summary>
        public const double LowestSlung = 1.75;

        /// <summary>A berth cut short for a cabin too small for a whole one, down to this, in steps of SnugStep (the Rust game's SHORT_BERTH).</summary>
        public const double ShortBerth = 1.5;

        /// <summary>Off a corner's walls, and between two berths, where Corner will not fit.</summary>
        public const double Snug = 0.03;
        public const double SnugStep = 0.05;

        /// <summary>Berths along a wall (LinerBerths): this far apart, on a stretch this long at least, this clear of a corner and of a doorway; a washstand and a locker under every Fitted-th.</summary>
        public const double Pitch = BerthLength + 0.3;
        public const double Shortest = BerthLength + 0.1;
        public const double Corner = BerthWidth + 0.05;
        public const double DoorwayClear = 0.15;
        public const int Fitted = 3;

        /// <summary>How far either side of a pane's middle a fitting keeps clear of it, how far out from a wall what stands there leaves no room for one, how much wall a folded berth takes beyond its length.</summary>
        public const double GlassClear = 0.45;
        public const double FittingOut = 0.15;
        public const double FoldClear = 0.1;

        /// <summary>The names of the traced staterooms, and the counts a name's first word gives (CabinDressing.STATEROOMS, BERTH_COUNTS).</summary>
        private static readonly string[] Staterooms = { "stateroom", "third-class room" };

        private static readonly (string Word, int Count)[] Counts =
        {
            ("single", 1), ("one", 1), ("two", 2), ("three", 3), ("four", 4), ("five", 5), ("six", 6), ("eight", 8), ("ten", 10),
        };

        /// <summary>One part set down: which, where, the room it dresses; whether it hangs wholly over a head's height; the box it fills, if any.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipRoom Room = null!;
            public bool Overhead;
            public ShipBlocker? Blocker;
        }

        /// <summary>A pane in a room's side: where on the room's wall face its middle is, the way into the room, its side, how far along it, and its size.</summary>
        public sealed class Pane
        {
            public ShipRoom Room = null!;
            public int Side;
            public double Along;
            public Vec3 Centre;
            public bool Porthole;
            public double Wide;
            public double High;

            public Vec2 Normal => -RoomWalls.Outward[Side];
        }

        public static bool Has(ModelKit? kit)
        {
            if (kit == null)
            {
                return false;
            }

            foreach (string part in Parts)
            {
                if (!kit.Has(part))
                {
                    return false;
                }
            }

            return true;
        }

        public static void Dress(Fittings fittings)
        {
            if (!Has(fittings.Kit))
            {
                return;
            }

            foreach (Placed placed in Placements(fittings.Layout, fittings.Inside, fittings.Leaves, fittings.LeavesAt))
            {
                Vec2 middle = placed.Room.Area.GetCenter();
                fittings.Add(placed.Part, placed.Place, fittings.Inside(Axes.Point(middle.X, placed.Room.FloorHeight + 1.0, middle.Y)));
            }
        }

        /// <summary>The boxes drawn as upper berths: those ShipDrawing leaves to these models.</summary>
        public static void Drawn(ShipLayout layout, ISet<ShipBlocker> into)
        {
            RoomWalls walls = new RoomWalls(layout);
            RoomKind[] kinds = walls.Kinds;
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                if (kinds[index] == RoomKind.Cabin && IsStateroom(layout.Rooms[index]))
                {
                    foreach (ShipBlocker upper in Berths(walls, layout.Rooms[index], UpperBottom))
                    {
                        into.Add(upper);
                    }
                }
            }
        }

        /// <summary>Whether a room is a traced stateroom, by its name.</summary>
        public static bool IsStateroom(ShipRoom room)
        {
            string named = room.Name.ToLowerInvariant();
            foreach (string word in Staterooms)
            {
                if (named.Contains(word))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>How many berths a room's name says it sleeps ("three-berth …"), or 0.</summary>
        public static int BerthsNamed(ShipRoom room)
        {
            string named = room.Name.ToLowerInvariant();
            int dash = named.IndexOf("-berth", StringComparison.Ordinal);
            if (dash <= 0)
            {
                return 0;
            }

            string first = named.Substring(0, dash);
            foreach ((string word, int count) in Counts)
            {
                if (first == word)
                {
                    return count;
                }
            }

            return 0;
        }

        /// <summary>Whether a blocker is a berth's box: a berth's footprint, BerthRise tall.</summary>
        public static bool IsBerth(ShipBlocker blocker)
        {
            Vec2 size = blocker.Area.Size;
            return blocker.Shape == ShipBlocker.BlockerShape.Box
                && Math.Abs(Math.Max(size.X, size.Y) - BerthLength) < RoomWalls.Sliver
                && Math.Abs(Math.Min(size.X, size.Y) - BerthWidth) < RoomWalls.Sliver
                && Math.Abs(blocker.Top - blocker.Bottom - BerthRise) < RoomWalls.Sliver;
        }

        /// <summary>A room's berth boxes standing so far over its floor.</summary>
        public static List<ShipBlocker> Berths(RoomWalls walls, ShipRoom room, double over)
        {
            List<ShipBlocker> found = new List<ShipBlocker>();
            foreach (ShipBlocker box in walls.BoxesAt(room, over))
            {
                if (IsBerth(box))
                {
                    found.Add(box);
                }
            }

            return found;
        }

        /// <summary>Every part the rooms people sleep in are dressed in, each with its place; a door's leaves lie open over the rectangles given, at their sills.</summary>
        public static List<Placed> Placements(ShipLayout layout, Func<Vector3, bool>? indoors, IList<Rect2>? leaves = null, IList<double>? leavesAt = null)
        {
            Dresser dresser = new Dresser(layout, indoors, leaves, leavesAt);
            dresser.Dress();
            return dresser.Placed;
        }

        /// <summary>The panes of a layout's portholes and windows, each in the room it looks into.</summary>
        public static List<Pane> Glass(ShipLayout layout, RoomWalls walls)
        {
            List<Pane> panes = new List<Pane>();
            if (layout.Structure == null)
            {
                return panes;
            }

            foreach (ShipOpening opening in layout.Structure.Openings)
            {
                bool porthole = opening.Kind == ShipOpening.OpeningKind.Porthole;
                int axis = opening.Facing();
                if ((!porthole && opening.Kind != ShipOpening.OpeningKind.Window) || (axis != 0 && axis != 2))
                {
                    continue;
                }

                bool alongX = axis == 2;
                foreach (ShipOpening port in porthole ? PortFittings.Ports(opening) : new List<ShipOpening> { opening })
                {
                    Vec3 c = port.Centre;
                    double along = alongX ? c.X : c.Z;
                    double plane = alongX ? c.Z : c.X;
                    double wide = alongX ? port.Size.X : port.Size.Z;
                    foreach (ShipRoom room in layout.Rooms)
                    {
                        if (c.Y < room.FloorHeight + 0.3 || c.Y > room.FloorHeight + 2.4 || !room.Area.Grow(0.7).HasPoint(new Vec2(c.X, c.Z)))
                        {
                            continue;
                        }

                        double low = alongX ? room.Area.Position.X : room.Area.Position.Y;
                        double high = alongX ? room.Area.End.X : room.Area.End.Y;
                        if (along < low + 0.2 || along > high - 0.2)
                        {
                            continue;
                        }

                        foreach (int side in alongX ? new[] { 0, 2 } : new[] { 1, 3 })
                        {
                            double line = RoomWalls.LineOf(room, side);
                            Vec2 inward = -RoomWalls.Outward[side];
                            double depth = (plane - line) * (alongX ? inward.Y : inward.X);
                            if (depth < -0.6 || depth > 0.3)
                            {
                                continue;
                            }

                            double face = Math.Max(depth, 0.0);
                            foreach (RoomWalls.Wall run in walls.Of(room))
                            {
                                if (run.Side == side && along >= run.From && along <= run.To)
                                {
                                    face = run.Half;
                                }
                            }

                            Vec2 on = RoomWalls.OnSide(room, side, along, face);
                            panes.Add(new Pane
                            {
                                Room = room, Side = side, Along = along, Centre = new Vec3(on.X, c.Y, on.Y), Porthole = porthole, Wide = wide, High = port.Size.Y,
                            });
                        }
                    }
                }
            }

            return panes;
        }

        /// <summary>The work of dressing one layout's rooms: what it reads once, and what it has set down.</summary>
        private sealed class Dresser
        {
            public readonly List<Placed> Placed = new List<Placed>();
            private readonly ShipLayout _layout;
            private readonly Func<Vector3, bool>? _indoors;
            private readonly IList<Rect2>? _leaves;
            private readonly IList<double>? _leavesAt;
            private readonly RoomWalls _walls;
            private readonly Dictionary<ShipRoom, List<Pane>> _glass = new Dictionary<ShipRoom, List<Pane>>();

            public Dresser(ShipLayout layout, Func<Vector3, bool>? indoors, IList<Rect2>? leaves, IList<double>? leavesAt)
            {
                _layout = layout;
                _indoors = indoors;
                _leaves = leaves;
                _leavesAt = leavesAt;
                _walls = new RoomWalls(layout);
            }

            public void Dress()
            {
                RoomKind[] kinds = _walls.Kinds;
                bool any = false;
                foreach (RoomKind kind in kinds)
                {
                    any = any || kind == RoomKind.Steerage || kind == RoomKind.Cuddy || kind == RoomKind.Cabin || kind == RoomKind.Berths;
                }

                if (!any)
                {
                    return;
                }

                foreach (Pane pane in Glass(_layout, _walls))
                {
                    if (!_glass.TryGetValue(pane.Room, out List<Pane>? own))
                    {
                        own = new List<Pane>();
                        _glass[pane.Room] = own;
                    }

                    own.Add(pane);
                }

                int cabins = 0;
                int cuddies = 0;
                int staterooms = 0;
                for (int index = 0; index < kinds.Length; index++)
                {
                    ShipRoom room = _layout.Rooms[index];
                    List<Pane> glass = _glass.TryGetValue(room, out List<Pane>? found) ? found : new List<Pane>();
                    switch (kinds[index])
                    {
                        case RoomKind.Steerage:
                            Cabin(room, cabins++, glass);
                            break;
                        case RoomKind.Cuddy:
                            Cuddy(room, cuddies++, glass);
                            break;
                        case RoomKind.Cabin:
                            if (IsStateroom(room))
                            {
                                Stateroom(room, staterooms++, glass);
                            }

                            break;
                        case RoomKind.Berths:
                            Block(room, glass);
                            break;
                    }
                }

                SlingWhereNone(kinds);
            }

            /// <summary>
            /// A cabin with no berth on its floor, over it or folded against a wall, in any piece of
            /// it, given berths slung over heads instead, as many as its name says, one if none
            /// (the Rust game's ADR 0149): where its floor has no room for one cut short.
            /// </summary>
            private void SlingWhereNone(RoomKind[] kinds)
            {
                foreach (List<int> cells in _walls.WholeRooms())
                {
                    if (kinds[cells[0]] != RoomKind.Cabin || Berthed(cells))
                    {
                        continue;
                    }

                    int left = Math.Max(BerthsNamed(_layout.Rooms[cells[0]]), 1);
                    foreach (int cell in cells)
                    {
                        foreach ((RoomWalls.Wall wall, double from, double length) in Spots(_layout.Rooms[cell]))
                        {
                            if (left == 0)
                            {
                                break;
                            }

                            SlungBerth(wall, from, 1.0, length);
                            left -= 1;
                        }
                    }
                }
            }

            /// <summary>Whether a berth stands on the floor of any of a whole room's pieces, over it, or is drawn there slung or folded.</summary>
            private bool Berthed(List<int> cells)
            {
                foreach (int cell in cells)
                {
                    ShipRoom room = _layout.Rooms[cell];
                    List<ShipBlocker> boxes = _walls.BoxesAt(room, 0.0);
                    boxes.AddRange(_walls.BoxesAt(room, UpperBottom));
                    foreach (ShipBlocker box in boxes)
                    {
                        if (box.Name == FurnitureFittings.Berth || IsBerth(box))
                        {
                            return true;
                        }
                    }

                    foreach (Placed placed in Placed)
                    {
                        if (placed.Room == room && (placed.Part == FurnitureFittings.Berth || placed.Part == Folded))
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            /// <summary>A cabin below her main deck, the number-th (RoomDressing._cabin).</summary>
            private void Cabin(ShipRoom room, int number, List<Pane> glass)
            {
                List<RoomWalls.Wall> around = _walls.Of(room);
                int hull = -1;
                foreach (RoomWalls.Wall wall in around)
                {
                    if (OutdoorsBeyond(wall))
                    {
                        hull = wall.Side;
                    }
                }

                int door = -1;
                for (int side = 0; side < 4; side++)
                {
                    if (side == hull)
                    {
                        continue;
                    }

                    foreach ((double, double) gap in _walls.Gaps(room, side))
                    {
                        if (_walls.Beyond(room, side, gap) != -1)
                        {
                            door = side;
                        }
                    }
                }

                List<RoomWalls.Wall> sides = new List<RoomWalls.Wall>();
                foreach (RoomWalls.Wall wall in around)
                {
                    if (wall.Side != hull && wall.Side != door && wall.Length >= BerthLength + 0.1)
                    {
                        sides.Add(wall);
                    }
                }

                Curtained(glass);
                if (hull == -1 || door == -1 || sides.Count < 2)
                {
                    return;
                }

                RoomWalls.Wall berth = sides[number % 2];
                RoomWalls.Wall stand = sides[(number + 1) % 2];
                double head = berth.EndBy(hull);
                double way = Math.Abs(head - berth.From) < 1e-9 ? 1.0 : -1.0;
                SlungBerth(berth, head + (way * 0.02), way, BerthLength);
                double wash = stand.EndBy(hull);
                bool fromEnd = Math.Abs(wash - stand.From) < 1e-9;
                WallPart(Washstand, stand, Fit(stand, stand.From + 0.05, stand.To - 0.05, WashLeft, WashRight, fromEnd ? -1 : 1), 0.0, WashLeft, WashRight, 1.8);
                WallPart(Locker, stand, Fit(stand, stand.From + 0.08, stand.To - 0.08, LockerHalf, LockerHalf, fromEnd ? 1 : -1), 0.0, LockerHalf, LockerHalf, 1.9);
                switch (number % 3)
                {
                    case 0:
                        foreach (RoomWalls.Wall wall in around)
                        {
                            if (wall.Side == door && wall.Length >= RackHalf * 2.0 + 0.1 && HangRack(wall, wall.Middle))
                            {
                                break;
                            }
                        }

                        break;
                    case 1:
                        double free = berth.EndBy(hull) == berth.From ? berth.To - 0.5 : berth.From + 0.5;
                        WallPart(Picture, berth, free, PictureHeight, PictureHalf, PictureHalf, PictureHeight + 0.12);
                        break;
                    default:
                        double away = berth.EndBy(hull) > berth.Middle ? -0.7 : 0.7;
                        WallPart(Coat, berth, berth.Middle + away, 0.0, CoatHalf, CoatHalf, 1.8);
                        break;
                }
            }

            /// <summary>A cabin too narrow for furniture, the number-th (CabinDressing.cuddy).</summary>
            private void Cuddy(ShipRoom room, int number, List<Pane> glass)
            {
                bool alongX = room.Area.Size.X >= room.Area.Size.Y;
                List<RoomWalls.Wall> longs = new List<RoomWalls.Wall>();
                List<(double From, double To)> clear = new List<(double, double)>();
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    if (wall.AlongX == alongX)
                    {
                        longs.Add(wall);
                        clear.Add(Longest(Open(wall, glass, null)));
                    }
                }

                Curtained(glass);
                if (longs.Count < 2)
                {
                    return;
                }

                int first = Span(clear[0]) >= Span(clear[1]) ? 0 : 1;
                RoomWalls.Wall berth = longs[first];
                (double From, double To) span = clear[first];
                if (Span(span) >= BerthLength + 0.1)
                {
                    double middle = (span.From + span.To) * 0.5;
                    FoldedBerth(berth, middle);
                    HangRack(berth, middle);
                }

                RoomWalls.Wall stand = longs[1 - first];
                (double From, double To) other = clear[1 - first];
                double roomFor = Span(other);
                if (roomFor >= WashLeft + WashRight + 0.1)
                {
                    double wash = Fit(stand, other.From + 0.05, other.To - 0.05, WashLeft, WashRight, number % 2 == 0 ? 1 : -1);
                    WallPart(Washstand, stand, wash, 0.0, WashLeft, WashRight, 1.8);
                }

                if (roomFor >= 1.5)
                {
                    WallPart(Coat, stand, number % 2 == 0 ? other.From + CoatHalf + 0.05 : other.To - CoatHalf - 0.05, 0.0, CoatHalf, CoatHalf, 1.8);
                }
                else if (roomFor >= CoatHalf * 2.0 + 0.05 && roomFor < WashLeft + WashRight + 0.1)
                {
                    WallPart(Coat, stand, (other.From + other.To) * 0.5, 0.0, CoatHalf, CoatHalf, 1.8);
                }
            }

            /// <summary>A traced stateroom (CabinDressing.stateroom): its uppers on their posts, its other berths folded, a washstand and a locker where a wall has room.</summary>
            private void Stateroom(ShipRoom room, int number, List<Pane> glass)
            {
                List<ShipBlocker> lowers = Berths(_walls, room, 0.0);
                List<ShipBlocker> uppers = Berths(_walls, room, UpperBottom);
                foreach (ShipBlocker upper in uppers)
                {
                    UpperBerth(room, upper, lowers);
                }

                Curtained(glass);
                List<ShipBlocker> standing = _walls.BoxesAt(room, 0.0);
                standing.AddRange(uppers);
                List<(RoomWalls.Wall Wall, List<(double From, double To)> Open)> left = new List<(RoomWalls.Wall, List<(double, double)>)>();
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    left.Add((wall, Open(wall, glass, standing)));
                }

                int folds = Math.Max(0, BerthsNamed(room) - lowers.Count - uppers.Count);
                for (int fold = 0; fold < folds; fold++)
                {
                    (int which, int at) = Best(left);
                    if (which < 0 || Span(left[which].Open[at]) < BerthLength + FoldClear)
                    {
                        break;
                    }

                    (double from, double to) = left[which].Open[at];
                    double start = from + (FoldClear * 0.5);
                    FoldedBerth(left[which].Wall, start + (BerthLength * 0.5));
                    left[which].Open[at] = (start + BerthLength, to);
                }

                // A washstand on the longest stretch left, a locker on the next (the Godot game stands no locker here).
                foreach ((string part, double before, double after, double top) in new[] { (Washstand, WashLeft, WashRight, 1.8), (Locker, LockerHalf, LockerHalf, 1.9) })
                {
                    (int which, int at) = Best(left);
                    if (which < 0 || Span(left[which].Open[at]) < before + after + 0.1)
                    {
                        continue;
                    }

                    (double from, double to) = left[which].Open[at];
                    double middle = Fit(left[which].Wall, from, to, before, after, 0);
                    if (WallPart(part, left[which].Wall, middle, 0.0, before, after, top))
                    {
                        left[which].Open[at] = number % 2 == 0 ? (from, middle - Math.Max(before, after) - 0.05) : (middle + Math.Max(before, after) + 0.05, to);
                    }
                }
            }

            /// <summary>A block of berths (LinerBerths.build): berths slung along its walls, a washstand and a locker under every third, curtains at its portholes.</summary>
            private void Block(ShipRoom room, List<Pane> glass)
            {
                int number = 0;
                foreach ((RoomWalls.Wall wall, double from, double length) in Spots(room))
                {
                    SlungBerth(wall, from, 1.0, length);
                    double middle = from + (length * 0.5);
                    if (number % Fitted == 0 && !ByGlass(wall, from, glass))
                    {
                        WallPart(Washstand, wall, middle - 0.45, 0.0, WashLeft, WashRight, 1.8);
                        WallPart(Locker, wall, middle + 0.55, 0.0, LockerHalf, LockerHalf, 1.9);
                    }

                    number++;
                }

                Curtained(glass);
            }

            /// <summary>
            /// Where a block of berths hangs its berths (LinerBerths.spots), each with how long it is:
            /// Pitch apart along each stretch of its walls long enough, none over a stair, over
            /// furniture or too near its deckhead; where none is, from its corners, cut short to fit
            /// if need be (SnugSpots).
            /// </summary>
            private List<(RoomWalls.Wall Wall, double From, double Length)> Spots(ShipRoom room)
            {
                List<(RoomWalls.Wall, double, double)> found = new List<(RoomWalls.Wall, double, double)>();
                double floor = room.FloorHeight;
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    double low = wall.AlongX ? room.Area.Position.X : room.Area.Position.Y;
                    double high = wall.AlongX ? room.Area.End.X : room.Area.End.Y;
                    double from = wall.From + (wall.From - low < 0.2 ? Corner : DoorwayClear);
                    double to = wall.To - (high - wall.To < 0.2 ? Corner : DoorwayClear);
                    if (to - from < Shortest)
                    {
                        continue;
                    }

                    int count = (int)Math.Floor((to - from - Shortest) / Pitch) + 1;
                    double start = from + ((to - from - ((count - 1) * Pitch) - BerthLength) * 0.5);
                    for (int index = 0; index < count; index++)
                    {
                        double a = start + (index * Pitch);
                        Rect2 area = wall.Rect(a, a + BerthLength, 0.0, BerthWidth);
                        if (_walls.OverARamp(area, floor - 0.5, floor + 2.4) || OverFurniture(area, floor) || SlungAt(wall, a + (BerthLength * 0.5)) == null)
                        {
                            continue;
                        }

                        found.Add((wall, a, BerthLength));
                    }
                }

                if (found.Count == 0)
                {
                    int cuts = (int)Math.Round((BerthLength - ShortBerth) / SnugStep);
                    for (int cut = 0; cut <= cuts && found.Count == 0; cut++)
                    {
                        found = SnugSpots(room, BerthLength - (cut * SnugStep));
                    }
                }

                return found;
            }

            /// <summary>
            /// A room too small to keep Corner clear of its corners: a berth of the length given from
            /// a corner of each wall, the longest walls first, none crossing another nor over a
            /// door's leaf.
            /// </summary>
            private List<(RoomWalls.Wall Wall, double From, double Length)> SnugSpots(ShipRoom room, double length)
            {
                double floor = room.FloorHeight;
                List<RoomWalls.Wall> walls = new List<RoomWalls.Wall>(_walls.Of(room));
                walls.Sort((a, b) =>
                {
                    int longer = b.Length.CompareTo(a.Length);
                    if (longer != 0)
                    {
                        return longer;
                    }

                    int side = a.Side.CompareTo(b.Side);
                    return side != 0 ? side : a.From.CompareTo(b.From);
                });
                List<(RoomWalls.Wall, double, double)> found = new List<(RoomWalls.Wall, double, double)>();
                List<Rect2> lain = new List<Rect2>();
                foreach (RoomWalls.Wall wall in walls)
                {
                    double low = wall.AlongX ? room.Area.Position.X : room.Area.Position.Y;
                    double high = wall.AlongX ? room.Area.End.X : room.Area.End.Y;
                    double from = wall.From + (Math.Abs(wall.From - low) < 0.2 ? Snug : DoorwayClear);
                    double to = wall.To - (Math.Abs(wall.To - high) < 0.2 ? Snug : DoorwayClear);
                    foreach (double a in new[] { from, to - length })
                    {
                        Rect2 lies = wall.Rect(a, a + length, 0.0, BerthWidth);
                        bool crosses = false;
                        foreach (Rect2 other in lain)
                        {
                            crosses = crosses || other.Intersects(lies);
                        }

                        if (a < from - RoomWalls.Sliver
                            || a + length > to + RoomWalls.Sliver
                            || crosses
                            || _walls.OverARamp(lies, floor - 0.5, floor + 2.4)
                            || OverFurniture(lies, floor)
                            || LeafOver(lies, floor)
                            || SlungAt(wall, a + (length * 0.5)) == null)
                        {
                            continue;
                        }

                        lain.Add(lies.Grow(Snug));
                        found.Add((wall, a, length));
                        break;
                    }
                }

                return found;
            }

            /// <summary>How high over its floor a berth slung on a wall with its middle so far along it hangs: a head's height, lower under a low deckhead, but never under LowestSlung; null where it cannot hang.</summary>
            private double? SlungAt(RoomWalls.Wall wall, double middle)
            {
                Vec3 hook = wall.At(middle, 0.0, BerthWidth * 0.5);
                double head = _walls.Ceiling(wall.Room, hook.X, hook.Z) - ShipDrawing.DeckThickness - wall.Floor;
                double rise = Math.Min(RoomWalls.Headroom, head - Slung);
                return rise >= LowestSlung ? rise : (double?)null;
            }

            /// <summary>Whether something lower than a head stands on a floor under an area: a berth slung there would stand over it.</summary>
            private bool OverFurniture(Rect2 area, double floor)
            {
                foreach (ShipBlocker blocker in _walls.Near(area))
                {
                    if (blocker.Shape == ShipBlocker.BlockerShape.Box && Math.Abs(blocker.Bottom - floor) < RoomWalls.Sliver
                        && !RoomWalls.IsWall(blocker) && blocker.Top < floor + 1.5 && blocker.Area.Intersects(area))
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>Whether a pane is in a wall under a berth hung from a distance along it, where its washstand and locker would stand.</summary>
            private static bool ByGlass(RoomWalls.Wall wall, double from, List<Pane> glass)
            {
                foreach (Pane pane in glass)
                {
                    if (pane.Side == wall.Side && pane.Along + (pane.Wide * 0.5) > from - 0.1 && pane.Along - (pane.Wide * 0.5) < from + 2.0)
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>A berth slung over a head's height along a wall (SlungAt), its head so far along it and its foot as long as given the way given, cut short to that, a chain from each end up to its deckhead.</summary>
            private void SlungBerth(RoomWalls.Wall wall, double head, double way, double length)
            {
                double cut = length / BerthLength;
                double middle = head + (way * length * 0.5);
                double? slung = SlungAt(wall, middle);
                if (slung == null)
                {
                    return;
                }

                double rise = slung.Value;
                Vec3 at = wall.At(middle, rise, BerthWidth * 0.5);
                Put(FurnitureFittings.Berth, wall.Room, at, wall.Right * -way, wall.Normal, new Vector3((float)cut, 1f, 1f), true, null);
                foreach (double end in new[] { -1.0, 1.0 })
                {
                    Vec3 eye = wall.At(middle + (end * EyeAlong * cut), rise + EyeUp, EyeOut);
                    double ceiling = _walls.Ceiling(wall.Room, eye.X, eye.Z) - ShipDrawing.DeckThickness;
                    if (ceiling > eye.Y + 0.05)
                    {
                        Put(Chain, wall.Room, eye, wall.Right, wall.Normal, new Vector3(1f, 1f, (float)(ceiling - eye.Y)), true, null);
                    }
                }
            }

            /// <summary>An upper berth in its box, its back to its wall, on a post at each outer corner down to the berth under it or the floor.</summary>
            private void UpperBerth(ShipRoom room, ShipBlocker box, List<ShipBlocker> lowers)
            {
                Vec2 centre = box.Area.GetCenter();
                Vec2 off = room.Area.GetCenter() - centre;
                bool alongX = box.Area.Size.X >= box.Area.Size.Y;
                Vec2 normal = alongX ? new Vec2(0.0, off.Y >= 0.0 ? 1.0 : -1.0) : new Vec2(off.X >= 0.0 ? 1.0 : -1.0, 0.0);
                Vec2 along = new Vec2(normal.Y, -normal.X);
                Vector3 scale = new Vector3(
                    (float)(Math.Max(box.Area.Size.X, box.Area.Size.Y) / FurnitureFittings.BerthBox.x),
                    (float)(Math.Min(box.Area.Size.X, box.Area.Size.Y) / FurnitureFittings.BerthBox.y),
                    (float)((box.Top - box.Bottom) / FurnitureFittings.BerthBox.z));
                Put(FurnitureFittings.Berth, room, new Vec3(centre.X, box.Bottom, centre.Y), along, normal, scale, false, box);
                double foot = room.FloorHeight;
                foreach (ShipBlocker lower in lowers)
                {
                    if (lower.Area.Intersects(box.Area))
                    {
                        foot = Math.Max(foot, lower.Top);
                    }
                }

                Vec2 outer = centre + (normal * ((BerthWidth * 0.5) - (PostSide * 0.5)));
                foreach (double end in new[] { -1.0, 1.0 })
                {
                    Vec2 at = outer + (along * end * ((BerthLength * 0.5) - (PostSide * 0.5)));
                    Put(Post, room, new Vec3(at.X, foot, at.Y), along, normal, new Vector3(1f, 1f, (float)(box.Bottom - foot)), false, box);
                }
            }

            /// <summary>A berth folded flat on a wall with its middle so far along it.</summary>
            private void FoldedBerth(RoomWalls.Wall wall, double middle)
            {
                WallPart(Folded, wall, middle, 0.0, BerthLength * 0.5, BerthLength * 0.5, 1.7);
            }

            /// <summary>A luggage rack on a wall about a distance along it, over a head's height, where its deckhead leaves it room.</summary>
            private bool HangRack(RoomWalls.Wall wall, double along)
            {
                Vec3 at = wall.At(along, 0.0, 0.15);
                if (_walls.Ceiling(wall.Room, at.X, at.Z) - ShipDrawing.DeckThickness < wall.Floor + RackTop)
                {
                    return false;
                }

                if (along - RackHalf < wall.From || along + RackHalf > wall.To)
                {
                    return false;
                }

                Put(Rack, wall.Room, wall.At(along, 0.0), wall.Right, wall.Normal, Vector3.one, true, null);
                return true;
            }

            /// <summary>
            /// Curtains drawn back from each window, clear of its frame, their rod over it. A
            /// porthole has none: its deadlight swings up over it, where their rod would run (the
            /// Godot game's portholes have no deadlight, and hang curtains at every one).
            /// </summary>
            private void Curtained(List<Pane> glass)
            {
                foreach (Pane pane in glass)
                {
                    if (pane.Porthole)
                    {
                        continue;
                    }

                    Vec2 right = new Vec2(pane.Normal.Y, -pane.Normal.X);
                    Vector3 scale = new Vector3(
                        (float)(((pane.Wide * 0.5) + FrameClear) / CurtainInner), 1f, (float)(((pane.High * 0.5) + FrameClear + 0.02) / CurtainRod));
                    double under = CurtainHem * scale.z;
                    if (pane.Centre.Y - under < pane.Room.FloorHeight + 0.05 || Behind(pane.Room, pane.Centre, pane.Wide))
                    {
                        continue;
                    }

                    Put(Curtains, pane.Room, pane.Centre, right, pane.Normal, scale, false, null);
                }
            }

            /// <summary>A part flat on a wall with its pivot so far along it and so high, reaching so far before and after along it and up to top: set down only where nothing stands before it.</summary>
            private bool WallPart(string part, RoomWalls.Wall wall, double along, double height, double before, double after, double top)
            {
                // Its reach along the wall, by which way its across runs along the side's coordinate.
                double sign = wall.AlongX ? wall.Right.X : wall.Right.Y;
                double a = along - (sign > 0.0 ? before : after);
                double b = along + (sign > 0.0 ? after : before);
                if (a < wall.From - 0.001 || b > wall.To + 0.001 || !Free(wall, a, b, height, top))
                {
                    return false;
                }

                Put(part, wall.Room, wall.At(along, height), wall.Right, wall.Normal, Vector3.one, height >= RoomWalls.Headroom, null);
                return true;
            }

            /// <summary>Where along a wall the pivot of a part reaching so far before and after it stands, within a stretch: at its start (-1), its end (1) or its middle (0).</summary>
            private static double Fit(RoomWalls.Wall wall, double from, double to, double before, double after, int where)
            {
                double sign = wall.AlongX ? wall.Right.X : wall.Right.Y;
                double low = sign > 0.0 ? before : after;
                double high = sign > 0.0 ? after : before;
                if (where < 0)
                {
                    return from + low;
                }

                return where > 0 ? to - high : ((from + to) * 0.5) + ((low - high) * 0.5);
            }

            /// <summary>Whether nothing stands before a stretch of a wall from one height over its floor to another: no blocker, no stair, no door's leaf.</summary>
            private bool Free(RoomWalls.Wall wall, double a, double b, double low, double high)
            {
                Rect2 strip = wall.Rect(a, b, 0.0, FittingOut);
                if (!_walls.Clear(strip, wall.Floor + low, wall.Floor + Math.Max(high, low + 0.1)))
                {
                    return false;
                }

                return !LeafOver(strip, wall.Floor);
            }

            private bool LeafOver(Rect2 strip, double floor)
            {
                if (_leaves == null || _leavesAt == null)
                {
                    return false;
                }

                for (int index = 0; index < _leaves.Count; index++)
                {
                    if (Math.Abs(_leavesAt[index] - floor) < 0.3 && _leaves[index].Grow(0.05).Intersects(strip))
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>Whether a door's leaf lies open over a pane's place.</summary>
            private bool Behind(ShipRoom room, Vec3 centre, double wide)
            {
                Rect2 spot = new Rect2(new Vec2(centre.X, centre.Z), Vec2.Zero).Grow((wide * 0.5) + FrameClear + 0.2);
                return LeafOver(spot, room.FloorHeight);
            }

            /// <summary>
            /// The stretches along a wall nothing stands before up to a head's height, a fitting's
            /// depth out — nor any of the boxes given there, nor a pane within GlassClear, nor a
            /// door's leaf (CabinDressing._open_stretch and _clear_stretch) —, longest first.
            /// </summary>
            private List<(double From, double To)> Open(RoomWalls.Wall wall, List<Pane> glass, List<ShipBlocker>? standing)
            {
                List<(double From, double To)> cuts = new List<(double, double)>();
                Rect2 strip = wall.Rect(wall.From, wall.To, 0.0, FittingOut);
                double floor = wall.Floor;
                foreach (ShipBlocker blocker in _walls.Near(strip))
                {
                    bool given = standing != null && standing.Contains(blocker);
                    if (!given && (blocker.Top <= floor + RoomWalls.Sliver || blocker.Bottom >= floor + RoomWalls.Headroom))
                    {
                        continue;
                    }

                    Rect2 area = blocker.Shape == ShipBlocker.BlockerShape.Box
                        ? blocker.Area
                        : new Rect2(blocker.Centre - new Vec2(blocker.Radius, blocker.Radius), new Vec2(blocker.Radius * 2.0, blocker.Radius * 2.0));
                    if (!strip.Grow(-RoomWalls.Sliver).Intersects(area))
                    {
                        continue;
                    }

                    cuts.Add(wall.AlongX ? (area.Position.X, area.End.X) : (area.Position.Y, area.End.Y));
                }

                foreach (ShipRamp ramp in _layout.Ramps)
                {
                    if (ramp.Area.Intersects(strip) && ramp.Base() < floor + RoomWalls.Headroom && Math.Max(ramp.StartHeight, ramp.EndHeight) > floor)
                    {
                        cuts.Add(wall.AlongX ? (ramp.Area.Position.X, ramp.Area.End.X) : (ramp.Area.Position.Y, ramp.Area.End.Y));
                    }
                }

                foreach (Pane pane in glass)
                {
                    if (pane.Side == wall.Side)
                    {
                        double clear = Math.Max(GlassClear, (pane.Wide * 0.5) + 0.25);
                        cuts.Add((pane.Along - clear, pane.Along + clear));
                    }
                }

                if (_leaves != null && _leavesAt != null)
                {
                    for (int index = 0; index < _leaves.Count; index++)
                    {
                        Rect2 leaf = _leaves[index].Grow(0.05);
                        if (Math.Abs(_leavesAt[index] - floor) < 0.3 && leaf.Intersects(strip))
                        {
                            cuts.Add(wall.AlongX ? (leaf.Position.X, leaf.End.X) : (leaf.Position.Y, leaf.End.Y));
                        }
                    }
                }

                cuts.Sort((x, y) => x.From.CompareTo(y.From));
                List<(double From, double To)> open = new List<(double, double)>();
                double reached = wall.From;
                cuts.Add((wall.To, wall.To));
                foreach ((double from, double to) in cuts)
                {
                    double end = Math.Min(from, wall.To);
                    if (end - reached > 0.05)
                    {
                        open.Add((reached, end));
                    }

                    reached = Math.Max(reached, to);
                }

                open.Sort((x, y) => Span(y).CompareTo(Span(x)));
                return open;
            }

            private static (double From, double To) Longest(List<(double From, double To)> open)
            {
                return open.Count > 0 ? open[0] : (0.0, 0.0);
            }

            /// <summary>The wall and the stretch of it with the most room left, or (-1, -1).</summary>
            private static (int Which, int At) Best(List<(RoomWalls.Wall Wall, List<(double From, double To)> Open)> left)
            {
                (int, int) best = (-1, -1);
                double most = 0.0;
                for (int which = 0; which < left.Count; which++)
                {
                    for (int at = 0; at < left[which].Open.Count; at++)
                    {
                        if (Span(left[which].Open[at]) > most)
                        {
                            most = Span(left[which].Open[at]);
                            best = (which, at);
                        }
                    }
                }

                return best;
            }

            private static double Span((double From, double To) span)
            {
                return span.To - span.From;
            }

            /// <summary>Whether what stands beyond a wall, at a body's middle, is outdoors: her side.</summary>
            private bool OutdoorsBeyond(RoomWalls.Wall wall)
            {
                if (_indoors == null)
                {
                    return false;
                }

                Vec2 beyond = wall.OnPlan(wall.Middle, -wall.Half - 0.3);
                return !_indoors(Axes.Point(beyond.X, wall.Floor + 1.0, beyond.Y));
            }

            /// <summary>A part set down at a point of her ship space, its across and its front ways of her plan, scaled along its own axes.</summary>
            private void Put(string part, ShipRoom room, Vec3 at, Vec2 across, Vec2 front, Vector3 scale, bool overhead, ShipBlocker? box)
            {
                Matrix4x4 place = Fittings.Stand(Axes.Point(at), Way(across), Way(front), Vector3.up, scale);
                Placed.Add(new Placed { Part = part, Place = place, Room = room, Overhead = overhead, Blocker = box });
            }

            private static Vector3 Way(Vec2 way)
            {
                return Axes.Point(new Vec3(way.X, 0.0, way.Y));
            }
        }
    }
}
