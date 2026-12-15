using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The walls of her plain rooms dressed, the rooms no other family dresses (the Rust game's
    /// RoomDressing, its ADR 0123), on a ship whose looks ask for it (Dresses: the Titanic):
    ///
    /// a mess, a bar, a sitting room (RoomKind.Saloon) a notice board, two pictures and a coat;
    /// a bathroom (Bath, but the Turkish and the swimming baths) or a room of her service named
    /// for washing (a lavatory, a W.C., a wash place) a mirror — the public rooms', at half
    /// their size — and a coat; any other room of her service but a galley, a gymnasium or an
    /// office two shelves of tins and jars high on the wall (WallShelf); a cabin that is no
    /// stateroom (a crew's or an officer's) a picture and a coat.
    ///
    /// Each piece goes on the longest wall that has room for it, one of a part to a wall, so a
    /// mess's notices and its coat may share one: first at the wall's middle, then further out
    /// either way, and only where nothing stands before it — no box, no stair, no pane, no
    /// door's leaf lying open —, where the deckhead clears it and no other piece of this family
    /// is within Apart along that wall. The pieces are flat or high, so drawn only (D6), as
    /// every wall fitting is.
    /// </summary>
    public static class RoomDressing
    {
        /// <summary>The shelf as made (tools/models/furnishings.py): its board's reach either side of its pivot, and how high it stands over it.</summary>
        public const string WallShelf = "wall_shelf";
        public const double ShelfHalf = 0.5;
        public const double ShelfTop = 0.4;

        /// <summary>How high over its floor a shelf's pivot (the foot of its brackets) is: its board over a head's height.</summary>
        public const double ShelfFoot = 1.6;

        /// <summary>A washroom's mirror is the public rooms' drawn this much smaller, its pivot this high.</summary>
        public const float MirrorScale = 0.5f;
        public const double MirrorMiddle = 1.6;

        /// <summary>How low under its pivot the public rooms' mirror reaches as made (PublicFittings hangs it from 0.85 at a pivot of MirrorHeight).</summary>
        public const double MirrorLow = 0.85;

        /// <summary>How far apart the spots tried along a wall are, how far in from its ends the first, and how far apart two pieces of this family keep on a wall.</summary>
        public const double Pitch = 0.4;
        public const double EndClear = 0.2;
        public const double Apart = 0.3;

        /// <summary>The parts it needs; the shelf it hangs only where the kit has it.</summary>
        private static readonly string[] Parts = { PublicFittings.Mirror, CabinFittings.Picture, CabinFittings.Coat, PublicFittings.Notices };

        /// <summary>The words of a room of her service's name that say it is for washing in.</summary>
        private static readonly string[] Washing = { "lavatory", "w.c.", "wash place" };

        /// <summary>How a plain room is dressed.</summary>
        public enum Dressed
        {
            /// <summary>A mess, a bar, a sitting room: a notice board, two pictures, a coat.</summary>
            Mess,

            /// <summary>A bathroom or a lavatory: a mirror, a coat.</summary>
            Washroom,

            /// <summary>A store, a pantry, a shop: two shelves over a head.</summary>
            Store,

            /// <summary>A crew's or an officer's cabin: a picture, a coat.</summary>
            Cabin,
        }

        /// <summary>One part set down: which, where, in which room, and whether wholly over a head's height.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipRoom Room = null!;
            public bool Overhead;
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

        /// <summary>The ships whose looks ask for their plain rooms dressed, by their files' names: the Rust game's looks (its ships.json, room_dressing) ask it of the Titanic alone.</summary>
        private static readonly string[] Dressing = { "titanic" };

        /// <summary>Whether a ship's looks ask for her plain rooms dressed.</summary>
        public static bool Dresses(ShipLayout layout)
        {
            return Array.IndexOf(Dressing, layout.ResourceName) >= 0;
        }

        public static void Dress(Fittings fittings)
        {
            if (!Has(fittings.Kit) || !Dresses(fittings.Layout))
            {
                return;
            }

            foreach (Placed placed in Placements(fittings.Layout, fittings.Leaves, fittings.LeavesAt))
            {
                if (!fittings.Kit.Has(placed.Part))
                {
                    continue;
                }

                Vec2 middle = placed.Room.Area.GetCenter();
                fittings.Add(placed.Part, placed.Place, fittings.Inside(Axes.Point(middle.X, placed.Room.FloorHeight + 1.0, middle.Y)));
            }
        }

        /// <summary>How a room of a kind is dressed by this family, or null where another dresses it (or none does).</summary>
        public static Dressed? DressedAs(RoomKind kind, ShipRoom room)
        {
            string named = room.Name.ToLowerInvariant();
            switch (kind)
            {
                case RoomKind.Saloon:
                    return Dressed.Mess;
                case RoomKind.Bath:
                    return named.Contains("turkish") || named.Contains("swimming") ? (Dressed?)null : Dressed.Washroom;
                case RoomKind.Service:
                    if (named.Contains("galley") || named.Contains("gymnasium") || ServiceFittings.IsOffice(room))
                    {
                        return null;
                    }

                    return Array.Exists(Washing, word => named.Contains(word)) ? Dressed.Washroom : Dressed.Store;
                case RoomKind.Cabin:
                    return CabinFittings.IsStateroom(room) ? (Dressed?)null : Dressed.Cabin;
                default:
                    return null;
            }
        }

        /// <summary>Every part a layout's plain rooms are dressed in, each with its place, whatever her looks say; a door's leaves lie open over the rectangles given, at their sills.</summary>
        public static List<Placed> Placements(ShipLayout layout, IList<Rect2>? leaves = null, IList<double>? leavesAt = null)
        {
            Work work = new Work(layout, leaves, leavesAt);
            work.Dress();
            return work.Placed;
        }

        /// <summary>A part flat on a wall: its pivot's height, its reach either side, and how low and high over the floor it reaches.</summary>
        private readonly struct WallPart
        {
            public readonly string Part;
            public readonly double Height;
            public readonly double Half;
            public readonly double Low;
            public readonly double High;
            public readonly float Scale;

            public WallPart(string part, double height, double half, double low, double high, float scale = 1f)
            {
                Part = part;
                Height = height;
                Half = half;
                Low = low;
                High = high;
                Scale = scale;
            }
        }

        private static WallPart Picture => new WallPart(CabinFittings.Picture, CabinFittings.PictureHeight, CabinFittings.PictureHalf, 1.3, 1.7);

        private static WallPart Coat => new WallPart(CabinFittings.Coat, 0.0, CabinFittings.CoatHalf, 0.9, 1.8);

        private static WallPart Notices => new WallPart(PublicFittings.Notices, PublicFittings.NoticesHeight, PublicFittings.NoticesHalf, 1.15, 1.75);

        private static WallPart Shelf => new WallPart(WallShelf, ShelfFoot, ShelfHalf, ShelfFoot, ShelfFoot + ShelfTop);

        private static WallPart Mirror => new WallPart(
            PublicFittings.Mirror,
            MirrorMiddle,
            PublicFittings.MirrorHalf * MirrorScale,
            MirrorMiddle - ((PublicFittings.MirrorHeight - MirrorLow) * MirrorScale),
            MirrorMiddle + ((PublicFittings.MirrorTop - PublicFittings.MirrorHeight) * MirrorScale),
            MirrorScale);

        /// <summary>The work of dressing one layout's plain rooms: what it reads once, and what it has set down.</summary>
        private sealed class Work
        {
            public readonly List<Placed> Placed = new List<Placed>();
            private readonly ShipLayout _layout;
            private readonly IList<Rect2>? _leaves;
            private readonly IList<double>? _leavesAt;
            private readonly RoomWalls _walls;
            private readonly Dictionary<ShipRoom, List<CabinFittings.Pane>> _glass = new Dictionary<ShipRoom, List<CabinFittings.Pane>>();

            /// <summary>What of each wall this family has hung on already: its room, its side, and from where to where along it.</summary>
            private readonly List<(ShipRoom Room, int Side, double From, double To)> _taken = new List<(ShipRoom, int, double, double)>();

            public Work(ShipLayout layout, IList<Rect2>? leaves, IList<double>? leavesAt)
            {
                _layout = layout;
                _leaves = leaves;
                _leavesAt = leavesAt;
                _walls = new RoomWalls(layout);
            }

            public void Dress()
            {
                RoomKind[] kinds = _walls.Kinds;
                List<(ShipRoom Room, Dressed Dressed)> rooms = new List<(ShipRoom, Dressed)>();
                for (int index = 0; index < kinds.Length; index++)
                {
                    Dressed? dressed = DressedAs(kinds[index], _layout.Rooms[index]);
                    if (dressed != null)
                    {
                        rooms.Add((_layout.Rooms[index], dressed.Value));
                    }
                }

                if (rooms.Count == 0)
                {
                    return;
                }

                foreach (CabinFittings.Pane pane in CabinFittings.Glass(_layout, _walls))
                {
                    if (!_glass.TryGetValue(pane.Room, out List<CabinFittings.Pane>? own))
                    {
                        own = new List<CabinFittings.Pane>();
                        _glass[pane.Room] = own;
                    }

                    own.Add(pane);
                }

                foreach ((ShipRoom room, Dressed dressed) in rooms)
                {
                    List<CabinFittings.Pane> glass = _glass.TryGetValue(room, out List<CabinFittings.Pane>? found) ? found : new List<CabinFittings.Pane>();
                    switch (dressed)
                    {
                        case Dressed.Mess:
                            Hang(room, Notices, 1, glass);
                            Hang(room, Picture, 2, glass);
                            Hang(room, Coat, 1, glass);
                            break;
                        case Dressed.Washroom:
                            Hang(room, Mirror, 1, glass);
                            Hang(room, Coat, 1, glass);
                            break;
                        case Dressed.Store:
                            Hang(room, Shelf, 2, glass);
                            break;
                        case Dressed.Cabin:
                            Hang(room, Picture, 1, glass);
                            Hang(room, Coat, 1, glass);
                            break;
                    }
                }
            }

            /// <summary>So many of a part on a room's walls, longest wall first, one to a wall.</summary>
            private void Hang(ShipRoom room, WallPart part, int count, List<CabinFittings.Pane> glass)
            {
                List<RoomWalls.Wall> walls = _walls.Of(room);
                walls.Sort((a, b) => b.Length.CompareTo(a.Length));
                int hung = 0;
                foreach (RoomWalls.Wall wall in walls)
                {
                    if (hung == count)
                    {
                        return;
                    }

                    foreach (double along in Spots(wall, part.Half))
                    {
                        double a = along - part.Half;
                        double b = along + part.Half;
                        bool beside = _taken.Exists(taken => taken.Room == room && taken.Side == wall.Side && a < taken.To + Apart && b > taken.From - Apart);
                        if (beside || HeadOver(wall, along) < part.High + 0.05)
                        {
                            continue;
                        }

                        if (Put(part, wall, along, glass))
                        {
                            _taken.Add((room, wall.Side, a, b));
                            hung++;
                            break;
                        }
                    }
                }
            }

            /// <summary>The spots along a wall a piece reaching half either side may stand at: its middle first, then out either way in turn, Pitch apart.</summary>
            private static List<double> Spots(RoomWalls.Wall wall, double half)
            {
                List<double> found = new List<double>();
                double from = wall.From + EndClear + half;
                double to = wall.To - EndClear - half;
                if (to < from)
                {
                    return found;
                }

                double middle = (from + to) * 0.5;
                found.Add(middle);
                for (int step = 1; middle - (step * Pitch) >= from || middle + (step * Pitch) <= to; step++)
                {
                    foreach (double at in new[] { middle - (step * Pitch), middle + (step * Pitch) })
                    {
                        if (at >= from && at <= to)
                        {
                            found.Add(at);
                        }
                    }
                }

                return found;
            }

            /// <summary>A part flat on a wall at a spot along it, set down only where nothing stands before it.</summary>
            private bool Put(WallPart part, RoomWalls.Wall wall, double along, List<CabinFittings.Pane> glass)
            {
                if (along - part.Half < wall.From - 0.001 || along + part.Half > wall.To + 0.001 || !Clear(wall, along - part.Half, along + part.Half, part.Low, part.High, glass))
                {
                    return false;
                }

                Vector3 scale = Vector3.one * part.Scale;
                Matrix4x4 place = Fittings.Stand(Axes.Point(wall.At(along, part.Height)), Way(wall.Right), Way(wall.Normal), Vector3.up, scale);
                Placed.Add(new Placed { Part = part.Part, Place = place, Room = wall.Room, Overhead = part.Low >= RoomWalls.Headroom - 0.001 });
                return true;
            }

            /// <summary>Whether nothing stands before a stretch of a wall from one height over its floor to another — no blocker, no stair, no door's leaf, no screen a step before it — and no pane is within reach of it (ServiceFittings' rule).</summary>
            private bool Clear(RoomWalls.Wall wall, double a, double b, double low, double high, List<CabinFittings.Pane> glass)
            {
                foreach (CabinFittings.Pane pane in glass)
                {
                    double reach = (pane.Wide * 0.5) + PublicFittings.GlassClear;
                    if (pane.Side == wall.Side && b > pane.Along - reach && a < pane.Along + reach
                        && pane.Centre.Y - (pane.High * 0.5) - PublicFittings.GlassClear < wall.Floor + high && pane.Centre.Y + (pane.High * 0.5) + PublicFittings.GlassClear > wall.Floor + low)
                    {
                        return false;
                    }
                }

                Rect2 strip = wall.Rect(a, b, 0.0, PublicFittings.FittingOut);
                if (!_walls.Clear(strip, wall.Floor + low, wall.Floor + Math.Max(high, low + 0.1))
                    || _walls.OverARamp(wall.Rect(a, b, 0.0, PublicFittings.Beside), wall.Floor - 0.01, wall.Floor + 2.5)
                    || !_walls.Clear(wall.Rect(a, b, PublicFittings.FittingOut, PublicFittings.Screened), wall.Floor + 1.2, wall.Floor + 1.8))
                {
                    return false;
                }

                if (_leaves != null && _leavesAt != null)
                {
                    for (int index = 0; index < _leaves.Count; index++)
                    {
                        if (Math.Abs(_leavesAt[index] - wall.Floor) < 0.3 && _leaves[index].Grow(0.05).Intersects(strip))
                        {
                            return false;
                        }
                    }
                }

                return true;
            }

            /// <summary>How high over its floor a room is roofed a step in from a wall at a point along it, to its deck's underside; NaN where nothing roofs it.</summary>
            private double HeadOver(RoomWalls.Wall wall, double along)
            {
                Vec2 inside = wall.OnPlan(along, wall.Half + 0.3);
                double ceiling = _walls.Ceiling(wall.Room, inside.X, inside.Y);
                if (Math.Abs(ceiling - (wall.Floor + RoomWalls.OpenRoom)) < 1e-6)
                {
                    return double.NaN;
                }

                foreach (ShipPlatform deck in _layout.Platforms)
                {
                    if (Math.Abs(deck.Height - ceiling) < 1e-6 && deck.Contains(inside.X, inside.Y))
                    {
                        return ceiling - ShipDrawing.DeckThickness - wall.Floor;
                    }
                }

                return ceiling - wall.Floor;
            }

            private static Vector3 Way(Vec2 way)
            {
                return Axes.Point(new Vec3(way.X, 0.0, way.Y));
            }
        }
    }
}
