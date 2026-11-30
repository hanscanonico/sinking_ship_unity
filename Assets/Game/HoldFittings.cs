using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her holds and the spaces in her old voids dressed on their hull sides (the Godot game's
    /// CargoHold and LowerSpaces._frames), in the models of tools/models/holds.py: in a hold,
    /// frames FrameSpacing apart up each side her shell is beyond, floor to deckhead, and
    /// stringers StringerSpacing apart up them; along a side that runs along her, racks of
    /// stowed cargo under a net over a head's height where the deckhead leaves room for them;
    /// in a tank, her shaft tunnel, her steering gear and her chain locker, frames LowerSpacing
    /// apart. None where a body climbing a stair beside a side would reach it, and a frame
    /// starts where her shell is clear of its foot. Flat on the wall or over a head's height:
    /// nothing here stands where a body does (D6).
    /// </summary>
    public static class HoldFittings
    {
        public const string Frame = "hold_frame";
        public const string Stringer = "hold_stringer";
        public const string Rack = "cargo_rack";

        private static readonly string[] Parts = { Frame, Stringer, Rack };

        /// <summary>A hold's frames and stringers apart (CargoHold.FRAME_SPACING, STRINGER_SPACING), a lower space's frames (LowerSpaces.FRAME_SPACING).</summary>
        public const double FrameSpacing = 1.1;
        public const double StringerSpacing = 0.9;
        public const double LowerSpacing = 0.6;

        /// <summary>How far under the deck over it a frame ends, and how far under it a stringer stops at most.</summary>
        public const double Plank = 0.05;
        public const double StringerUnder = 0.3;

        /// <summary>A rack: its board's top over the floor, how much room its stowage needs over it, its length, and how far short of a stair it stops.</summary>
        public const double RackShelf = RoomSides.Headroom + 0.05;
        public const double RackStow = 0.45;
        public const double RackLength = 1.8;
        public const double RackClear = 0.4;

        /// <summary>How far up a side a frame's foot is looked for inside her shell.</summary>
        public const double FootStep = 0.2;

        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipRoom Room = null!;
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

            foreach (Placed placed in Placements(fittings.Layout))
            {
                Vec2 middle = placed.Room.Area.GetCenter();
                fittings.Add(placed.Part, placed.Place, fittings.Inside(Axes.Point(middle.X, placed.Room.FloorHeight + 1.0, middle.Y)));
            }
        }

        /// <summary>Every part her holds' and lower spaces' sides are dressed in, each with its place.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            RoomKind[] kinds = RoomKinds.Of(layout);
            Func<Vector3, bool>? indoors = null;
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                RoomKind kind = kinds[index];
                bool hold = kind == RoomKind.Hold;
                if (!hold && kind != RoomKind.Tank && kind != RoomKind.Shaft && kind != RoomKind.Steering && kind != RoomKind.Locker)
                {
                    continue;
                }

                indoors ??= ShipDrawing.Indoors(layout);
                if (indoors == null)
                {
                    return placed;
                }

                ShipRoom room = layout.Rooms[index];
                foreach (RoomSides.Side side in RoomSides.Of(layout, room, indoors))
                {
                    if (!side.Hull || side.Length < 1.0)
                    {
                        continue;
                    }

                    List<(double From, double To)> clear = side.ClearOfStairs(layout, side.From, side.To, RoomSides.Headroom + 0.5, 0.0);
                    Frames(layout, placed, room, side, clear, hold ? FrameSpacing : LowerSpacing, indoors);
                    if (hold)
                    {
                        Stringers(layout, placed, room, side, clear);
                        if (side.Outward.Y != 0.0)
                        {
                            Racks(layout, placed, room, side);
                        }
                    }
                }
            }

            return placed;
        }

        /// <summary>The height of the deck over a point of a side, over the room's floor; NaN under the sky.</summary>
        private static double Over(ShipLayout layout, ShipRoom room, Vec3 at)
        {
            double deck = Machinery.Deckhead(layout, new Vec2(at.X, at.Z), room.FloorHeight);
            return double.IsNaN(deck) ? double.NaN : deck - room.FloorHeight;
        }

        private static bool Within(List<(double From, double To)> runs, double along)
        {
            foreach ((double from, double to) in runs)
            {
                if (along > from && along < to)
                {
                    return true;
                }
            }

            return false;
        }

        private static void Frames(ShipLayout layout, List<Placed> placed, ShipRoom room, RoomSides.Side side, List<(double From, double To)> clear, double spacing, Func<Vector3, bool> indoors)
        {
            for (double along = side.From + (spacing * 0.5); along < side.To - 0.1; along += spacing)
            {
                if (!Within(clear, along))
                {
                    continue;
                }

                double top = Over(layout, room, side.At(along, 0.0)) - Plank;
                if (double.IsNaN(top))
                {
                    continue;
                }

                // Its foot where her shell is clear of it, a frame's depth off the face.
                double foot = 0.0;
                while (foot < top && !indoors(Axes.Point(side.At(along, foot, 0.07))))
                {
                    foot += FootStep;
                }

                if (top - foot > 0.3)
                {
                    Put(placed, room, side, Frame, along, foot, new Vector3(1f, 1f, (float)(top - foot)));
                }
            }
        }

        private static void Stringers(ShipLayout layout, List<Placed> placed, ShipRoom room, RoomSides.Side side, List<(double From, double To)> clear)
        {
            // Under the lowest of the deck over it along it.
            double high = double.PositiveInfinity;
            foreach (double share in new[] { 0.0, 0.5, 1.0 })
            {
                double over = Over(layout, room, side.At(side.From + (side.Length * share), 0.0));
                high = Math.Min(high, double.IsNaN(over) ? double.PositiveInfinity : over - StringerUnder);
            }

            if (double.IsInfinity(high))
            {
                return;
            }

            for (double height = StringerSpacing; height < high; height += StringerSpacing)
            {
                foreach ((double from, double to) in clear)
                {
                    if (to - from > 0.3)
                    {
                        Put(placed, room, side, Stringer, (from + to) * 0.5, height, new Vector3((float)(to - from), 1f, 1f));
                    }
                }
            }
        }

        private static void Racks(ShipLayout layout, List<Placed> placed, ShipRoom room, RoomSides.Side side)
        {
            foreach ((double from, double to) in side.ClearOfStairs(layout, side.From + 0.3, side.To - 0.2, RackShelf + RackStow, RackLength))
            {
                double start = from + RackClear;
                double end = to - RackClear;
                int count = (int)Math.Floor((end - start) / (RackLength + 0.1));
                for (int index = 0; index < count; index++)
                {
                    double along = start + ((index + 0.5) * (end - start) / count);
                    double head = Over(layout, room, side.At(along, 0.0));
                    double low = Math.Min(head, Math.Min(Over(layout, room, side.At(along - (RackLength * 0.5), 0.0)), Over(layout, room, side.At(along + (RackLength * 0.5), 0.0))));
                    if (double.IsNaN(low) || low - 0.25 < RackShelf + RackStow)
                    {
                        continue;
                    }

                    Put(placed, room, side, Rack, along, RackShelf, Vector3.one);
                }
            }
        }

        /// <summary>A part on a side's face at a distance along it and a height over the floor, scaled along its own axes.</summary>
        private static void Put(List<Placed> placed, ShipRoom room, RoomSides.Side side, string part, double along, double up, Vector3 scale)
        {
            Vec3 at = side.At(along, up);
            Vec2 facing = -side.Outward;
            Vec2 across = new Vec2(-facing.Y, facing.X);
            Matrix4x4 place = Fittings.Stand(Axes.Point(at), Way(across), Way(facing), Vector3.up, scale);
            placed.Add(new Placed { Part = part, Place = place, Room = room });
        }

        private static Vector3 Way(Vec2 way)
        {
            return Axes.Point(new Vec3(way.X, 0.0, way.Y));
        }
    }
}
