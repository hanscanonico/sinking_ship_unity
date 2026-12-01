using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What her machinery spaces hold, by the Godot game's EngineRoom and LinerBoiler: in each
    /// engine room or stokehold (RoomKinds), each machinery box on its floor — a box thicker
    /// than a wall and taller than furniture, its middle in the room — is an engine where it
    /// is the room's largest or its like, or two metres long or more and broad enough for its
    /// cylinders; else a condenser where it is long and narrow, a pump or a dynamo where not
    /// (the Godot game draws every one an engine); its boilers are set in its forward bulkhead
    /// (EngineRoom.boilers), as many as the bulkhead holds side by side, each the largest
    /// front its deckhead has room for, none in a doorway or before a machine. In a liner's
    /// boiler room each machinery box is a double-ended Scotch boiler, fired from each end
    /// with an aisle more than AisleLeast wide before it (LinerBoiler._fronts); a boiler room
    /// with no machinery is an engine room's, and a ship with boiler rooms of her own has no
    /// boilers set in an engine room's bulkhead (the Godot game sets them in every one). In a
    /// room her data names a turbine room, its largest box is the turbine (the Godot game draws
    /// it an engine).
    /// Read from her data alone; drawn only.
    /// </summary>
    public static class Machinery
    {
        public enum Piece
        {
            Engine,
            Condenser,
            Auxiliary,
            Boiler,
            Turbine,
        }

        /// <summary>A room whose name has this in it holds a turbine: its largest machinery box (the Titanic's low-pressure turbine).</summary>
        public const string TurbineName = "turbine";

        /// <summary>A box taller than this on a room's floor is machinery (ShipSpace.FURNITURE_HEIGHT).</summary>
        public const double FurnitureHeight = 1.2;

        /// <summary>An engine: at least this long, and this broad, else smaller machinery.</summary>
        public const double EngineLength = 2.0;
        public const double EngineBreadth = 1.4;

        /// <summary>A box of smaller machinery this many times as long as it is broad, or more, is a condenser.</summary>
        public const double CondenserShape = 2.5;

        /// <summary>A boiler's end is fired where the aisle before it is wider than this (LinerBoiler.AISLE_LEAST).</summary>
        public const double AisleLeast = 1.0;

        /// <summary>The boiler fronts set in a bulkhead, their radii, largest first (EngineRoom.BOILER_FRONTS); one drawn the largest its room has space for.</summary>
        public static readonly double[] Fronts = { 1.0, 0.85, 0.65, 0.5 };

        /// <summary>Boilers stand along a bulkhead this far apart at least past their breadth, and keep this clear of its ends (EngineRoom.BOILER_GAP).</summary>
        public const double BoilerGap = 0.6;
        public const double BoilerEnds = 0.2;

        /// <summary>How deep a deck and its beams are under its height, over a boiler set in a bulkhead (ShipArt.PLANK and BEAM_DEPTH).</summary>
        public const double Beams = 0.2;

        /// <summary>A machinery box, the room it stands in, and what it is; a boiler's ends that are fired (ways of her plan).</summary>
        public sealed class Found
        {
            public ShipBlocker Blocker = null!;
            public ShipRoom Room = null!;
            public Piece Piece;
            public readonly List<Vec2> Fired = new List<Vec2>();
        }

        /// <summary>A boiler set in a bulkhead: the side it is set in, how far along it its middle stands, and its front's radius.</summary>
        public sealed class SetIn
        {
            public RoomSides.Side Side = null!;
            public double Along;
            public double Radius;
        }

        /// <summary>A machinery space of hers and what is in it.</summary>
        public sealed class Space
        {
            public ShipRoom Room = null!;
            public RoomKind Kind;
            public readonly List<Found> Machines = new List<Found>();
            public readonly List<SetIn> Boilers = new List<SetIn>();
            public List<RoomSides.Side> Sides = new List<RoomSides.Side>();
        }

        /// <summary>Every machinery space of a layout, in her rooms' order, with what is in it.</summary>
        public static List<Space> Of(ShipLayout layout)
        {
            List<Space> spaces = new List<Space>();
            RoomKind[] kinds = RoomKinds.Of(layout);
            HashSet<ShipBlocker> boilersOwn = new HashSet<ShipBlocker>();
            bool boilerRooms = false;
            for (int index = 0; index < kinds.Length; index++)
            {
                boilerRooms = boilerRooms || (kinds[index] == RoomKind.Boiler && MachinesIn(layout, layout.Rooms[index], boilersOwn).Count > 0);
            }

            Func<Vector3, bool>? indoors = null;
            bool asked = false;
            HashSet<ShipBlocker> taken = new HashSet<ShipBlocker>();
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                RoomKind kind = kinds[index];
                if (kind != RoomKind.Engine && kind != RoomKind.Boiler)
                {
                    continue;
                }

                if (!asked)
                {
                    indoors = ShipDrawing.Indoors(layout);
                    asked = true;
                }

                ShipRoom room = layout.Rooms[index];
                Space space = new Space { Room = room, Kind = kind, Sides = RoomSides.Of(layout, room, indoors) };
                List<ShipBlocker> boxes = MachinesIn(layout, room, taken);
                bool boilers = kind == RoomKind.Boiler && boxes.Count > 0;
                ShipBlocker? largest = null;
                foreach (ShipBlocker box in boxes)
                {
                    largest = largest == null || box.Area.GetArea() > largest.Area.GetArea() ? box : largest;
                }

                bool turbine = room.Name.IndexOf(TurbineName, StringComparison.OrdinalIgnoreCase) >= 0;
                foreach (ShipBlocker box in boxes)
                {
                    Piece piece = boilers ? Piece.Boiler : (turbine && box == largest ? Piece.Turbine : (Alike(box, largest!) ? Piece.Engine : PieceOf(box)));
                    Found found = new Found { Blocker = box, Room = room, Piece = piece };
                    if (boilers)
                    {
                        Fire(found, room, boxes);
                    }

                    space.Machines.Add(found);
                }

                // A ship with boiler rooms of her own has no boilers set in an engine room's bulkhead.
                if (!boilers && !boilerRooms)
                {
                    SetInBulkhead(layout, space, boxes);
                }

                spaces.Add(space);
            }

            return spaces;
        }

        /// <summary>The boxes drawn as her machinery, added to those given: what ShipDrawing leaves to these models.</summary>
        public static void Drawn(ShipLayout layout, ISet<ShipBlocker> into)
        {
            foreach (Space space in Of(layout))
            {
                foreach (Found found in space.Machines)
                {
                    into.Add(found.Blocker);
                }
            }
        }

        /// <summary>What smaller or larger machinery a box is, by its shape.</summary>
        public static Piece PieceOf(ShipBlocker box)
        {
            Vec2 size = box.Area.Size;
            double longer = Math.Max(size.X, size.Y);
            double shorter = Math.Min(size.X, size.Y);
            if (longer >= EngineLength && shorter >= EngineBreadth)
            {
                return Piece.Engine;
            }

            return longer >= shorter * CondenserShape ? Piece.Condenser : Piece.Auxiliary;
        }

        /// <summary>Whether a box is the size of another, each way within a tenth: a twin engine of the room's largest machine.</summary>
        public static bool Alike(ShipBlocker box, ShipBlocker other)
        {
            Vec2 a = box.Area.Size;
            Vec2 b = other.Area.Size;
            double longer = Math.Max(a.X, a.Y);
            double shorter = Math.Min(a.X, a.Y);
            return Math.Abs(longer - Math.Max(b.X, b.Y)) <= 0.1 * longer && Math.Abs(shorter - Math.Min(b.X, b.Y)) <= 0.1 * shorter
                && Math.Abs((box.Top - box.Bottom) - (other.Top - other.Bottom)) <= 0.1 * (other.Top - other.Bottom);
        }

        /// <summary>How many cylinders' bays an engine is drawn in along its length: as near square each as they come.</summary>
        public static int Bays(ShipBlocker box)
        {
            Vec2 size = box.Area.Size;
            return Math.Max(1, (int)Math.Round(Math.Max(size.X, size.Y) / Math.Min(size.X, size.Y)));
        }

        /// <summary>The largest boiler front no larger than a radius, or NaN where even the least is (EngineRoom.front_for).</summary>
        public static double FrontFor(double roomFor)
        {
            foreach (double front in Fronts)
            {
                if (front <= roomFor + 0.0001)
                {
                    return front;
                }
            }

            return double.NaN;
        }

        /// <summary>The height of the lowest deck over a point of her plan, over a floor, a gallery's among them (ShipSpace.ceiling); NaN under the sky.</summary>
        public static double Deckhead(ShipLayout layout, Vec2 point, double floor)
        {
            double lowest = double.NaN;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height > floor + 0.5 && platform.Contains(point.X, point.Y) && !(platform.Height >= lowest))
                {
                    lowest = platform.Height;
                }
            }

            return lowest;
        }

        private static List<ShipBlocker> MachinesIn(ShipLayout layout, ShipRoom room, HashSet<ShipBlocker> taken)
        {
            List<ShipBlocker> found = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Box && !RoomFurniture.IsWall(blocker) && !taken.Contains(blocker)
                    && blocker.Top - blocker.Bottom > FurnitureHeight && Math.Abs(blocker.Bottom - room.FloorHeight) < RoomFurniture.OnFloor
                    && room.Area.HasPoint(blocker.Area.GetCenter()))
                {
                    taken.Add(blocker);
                    found.Add(blocker);
                }
            }

            return found;
        }

        /// <summary>A boiler's fired ends: along her, each with an aisle wider than AisleLeast before it to the room's side or the next machine.</summary>
        private static void Fire(Found boiler, ShipRoom room, List<ShipBlocker> machines)
        {
            Rect2 area = boiler.Blocker.Area;
            bool alongX = area.Size.X >= area.Size.Y;
            int axis = alongX ? 0 : 1;
            int other = 1 - axis;
            foreach (double way in new[] { 1.0, -1.0 })
            {
                double face = way > 0.0 ? area.End[axis] : area.Position[axis];
                double aisle = way > 0.0 ? room.Area.End[axis] - face : face - room.Area.Position[axis];
                foreach (ShipBlocker machine in machines)
                {
                    bool beside = machine.Area.End[other] <= area.Position[other] || machine.Area.Position[other] >= area.End[other];
                    if (machine == boiler.Blocker || beside)
                    {
                        continue;
                    }

                    double gap = way > 0.0 ? machine.Area.Position[axis] - face : face - machine.Area.End[axis];
                    if (gap >= 0.0)
                    {
                        aisle = Math.Min(aisle, gap);
                    }
                }

                if (aisle > AisleLeast)
                {
                    boiler.Fired.Add(alongX ? new Vec2(way, 0.0) : new Vec2(0.0, way));
                }
            }
        }

        /// <summary>The boilers set in a room's forward bulkhead (EngineRoom.boilers): only where machinery stands in it.</summary>
        private static void SetInBulkhead(ShipLayout layout, Space space, List<ShipBlocker> machines)
        {
            if (machines.Count == 0)
            {
                return;
            }

            foreach (RoomSides.Side side in space.Sides)
            {
                if (side.Outward.X <= 0.0 || side.Length < 1.0)
                {
                    continue;
                }

                Vec3 middle = side.At(side.Middle, 0.0);
                double deckhead = Deckhead(layout, new Vec2(middle.X, middle.Z), space.Room.FloorHeight);
                double height = double.IsNaN(deckhead) ? 3.0 : deckhead - space.Room.FloorHeight - Beams;
                double radius = FrontFor(Math.Min(side.Length - BoilerEnds, height - 0.3) * 0.5);
                if (double.IsNaN(radius))
                {
                    continue;
                }

                int count = Math.Max(1, (int)Math.Floor((side.Length - BoilerEnds) / ((Fronts[0] * 2.0) + BoilerGap)));
                for (int index = 0; index < count; index++)
                {
                    double along = side.From + (side.Length * (index + 0.5) / count);
                    Vec3 low = side.At(along - radius, 0.0);
                    Vec3 high = side.At(along + radius, 0.0, MachineryFittings.FrontDepth * radius * 2.0 / MachineryFittings.FrontCircle);
                    Rect2 front = new Rect2(new Vec2(Math.Min(low.X, high.X), Math.Min(low.Z, high.Z)), Vec2.Zero).Expand(new Vec2(Math.Max(low.X, high.X), Math.Max(low.Z, high.Z)));
                    bool clear = side.Backed(along - radius, along + radius, 0.0, Math.Min(height, radius * 2.0));
                    foreach (ShipBlocker machine in machines)
                    {
                        clear = clear && !front.Grow(0.05).Intersects(machine.Area);
                    }

                    if (clear)
                    {
                        space.Boilers.Add(new SetIn { Side = side, Along = along, Radius = radius });
                    }
                }
            }
        }
    }
}
