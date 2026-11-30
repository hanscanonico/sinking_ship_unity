using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A ferry's vehicle deck dressed (the Godot game's VehicleDeck), in the models of
    /// tools/models/holds.py: down its length the yellow lines of its lanes, Lane apart from
    /// its middle and LineOffWall and more off its sides, broken round every stair up from it
    /// or down through it, which is kept clear inside a yellow box, and round everything
    /// standing on it; a lashing point LashingOff either side of a line every Lashing; up each
    /// of its sides along her a stiffener every StiffenerPitch and a fire hose box every
    /// FireHoseSpacing, clear of her stairs; and on a side long enough NO SMOKING NoticeIn
    /// from either end and amidships that no passenger is to stay on it at sea. All of it flat:
    /// paint on the deck, the rest no deeper on the wall than a wall fitting.
    /// </summary>
    public static class VehicleFittings
    {
        public const string Line = "lane_line";
        public const string Lashing = "lashing_point";
        public const string Stiffener = "stiffener";
        public const string HoseBox = "hose_box";
        public const string NoSmoking = "notice_smoking";
        public const string AtSea = "notice_at_sea";

        private static readonly string[] Parts = { Line, Lashing, Stiffener, HoseBox, NoSmoking, AtSea };

        /// <summary>A lane's breadth, a line's width, how far its lines stay off the walls (VehicleDeck.LANE, LINE, LINE_OFF_WALL).</summary>
        public const double Lane = 2.7;
        public const double LineWidth = 0.1;
        public const double LineOffWall = 0.9;

        /// <summary>How far round a stair its keep-clear box runs; how far apart a line is tried; the shortest drawn.</summary>
        public const double KeepClear = 0.4;
        public const double Step = 0.2;
        public const double Shortest = 0.6;

        /// <summary>A lashing point every Lashing along a line, LashingOff either side of it.</summary>
        public const double LashingSpan = 2.4;
        public const double LashingOff = 0.45;

        /// <summary>Stiffeners apart, a fire hose box every so far at most and its middle's height, the notices' height and how far in from a side's ends.</summary>
        public const double StiffenerPitch = 0.75;
        public const double FireHoseSpacing = 12.0;
        public const double FireHoseFoot = 1.35 - 0.375;
        public const double NoticeHeight = 2.4;
        public const double NoticeIn = 4.0;

        /// <summary>A notice stands this far off its wall, in front of its stiffeners.</summary>
        public const double NoticeOff = 0.075;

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

        /// <summary>Every part a layout's vehicle decks are dressed in, each with its place.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            RoomKind[] kinds = RoomKinds.Of(layout);
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                if (kinds[index] != RoomKind.Vehicle)
                {
                    continue;
                }

                ShipRoom room = layout.Rooms[index];
                List<Rect2> stairs = StairsOf(layout, room);
                foreach (double z in Lines(room))
                {
                    Vec2 from = new Vec2(room.Area.Position.X + LineOffWall, z);
                    Vec2 to = new Vec2(room.Area.End.X - LineOffWall, z);
                    foreach ((Vec2 a, Vec2 b) in Runs(layout, room, stairs, from, to))
                    {
                        Paint(placed, room, a, b);
                        Lashings(layout, placed, room, stairs, a, b);
                    }
                }

                foreach (Rect2 stair in stairs)
                {
                    KeepClearBox(layout, placed, room, stairs, stair);
                }

                foreach (RoomSides.Side side in RoomSides.Of(layout, room, ShipDrawing.Indoors(layout)))
                {
                    // Its sides along her are her sides.
                    if (side.Length < 2.0 || side.Outward.Y == 0.0)
                    {
                        continue;
                    }

                    foreach ((double from, double to) in side.ClearOfStairs(layout, side.From + 0.3, side.To - 0.3, RoomSides.Headroom, 1.0))
                    {
                        Stiffeners(layout, placed, room, side, from, to);
                        int hoses = (int)Math.Floor((to - from) / FireHoseSpacing);
                        for (int hose = 0; hose < hoses; hose++)
                        {
                            Put(placed, room, side, HoseBox, from + ((to - from) * (hose + 0.5) / hoses), FireHoseFoot, 0.0, Vector3.one);
                        }
                    }

                    if (side.Length >= (NoticeIn * 2.0) + 4.0)
                    {
                        Put(placed, room, side, NoSmoking, side.From + NoticeIn, NoticeHeight, NoticeOff, Vector3.one);
                        Put(placed, room, side, NoSmoking, side.To - NoticeIn, NoticeHeight, NoticeOff, Vector3.one);
                        Put(placed, room, side, AtSea, side.Middle, NoticeHeight, NoticeOff, Vector3.one);
                    }
                }
            }

            return placed;
        }

        /// <summary>The areas of a room's stairs: every ramp with an end at its floor and its middle over it.</summary>
        public static List<Rect2> StairsOf(ShipLayout layout, ShipRoom room)
        {
            List<Rect2> found = new List<Rect2>();
            foreach (ShipRamp ramp in layout.Ramps)
            {
                bool atFloor = Math.Abs(ramp.StartHeight - room.FloorHeight) < 0.05 || Math.Abs(ramp.EndHeight - room.FloorHeight) < 0.05;
                if (atFloor && room.Area.HasPoint(ramp.Area.GetCenter()))
                {
                    found.Add(ramp.Area);
                }
            }

            return found;
        }

        /// <summary>Where across a room its lane lines run: Lane apart from its middle, LineOffWall and more off its sides.</summary>
        public static List<double> Lines(ShipRoom room)
        {
            double middle = room.Area.GetCenter().Y;
            double reach = (room.Area.Size.Y * 0.5) - LineOffWall;
            int count = (int)Math.Floor(reach / Lane);
            List<double> found = new List<double>();
            for (int k = -count; k <= count; k++)
            {
                found.Add(middle + (k * Lane));
            }

            return found;
        }

        /// <summary>Whether a point of her plan is the room's deck to paint: her deck at its floor under it, clear of its stairs and of everything standing on it.</summary>
        public static bool OnDeck(ShipLayout layout, ShipRoom room, List<Rect2> stairs, Vec2 at)
        {
            bool under = false;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (Math.Abs(platform.Height - room.FloorHeight) < 0.05 && platform.Contains(at.X, at.Y))
                {
                    under = true;
                    break;
                }
            }

            if (!under)
            {
                return false;
            }

            foreach (Rect2 stair in stairs)
            {
                if (stair.Grow(KeepClear + LineWidth).HasPoint(at))
                {
                    return false;
                }
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Bottom > room.FloorHeight + 0.05 || blocker.Top <= room.FloorHeight + 0.05)
                {
                    continue;
                }

                bool on = blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                    ? at.DistanceTo(blocker.Centre) <= blocker.Radius + LineWidth
                    : blocker.Area.Grow(LineWidth).HasPoint(at);
                if (on)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The stretches of a line over the room's deck, each Shortest or longer.</summary>
        public static List<(Vec2 From, Vec2 To)> Runs(ShipLayout layout, ShipRoom room, List<Rect2> stairs, Vec2 from, Vec2 to)
        {
            List<(Vec2, Vec2)> found = new List<(Vec2, Vec2)>();
            double length = from.DistanceTo(to);
            int count = Math.Max(1, (int)Math.Ceiling(length / Step));
            double start = double.NaN;
            for (int i = 0; i <= count; i++)
            {
                double along = length * i / count;
                bool on = OnDeck(layout, room, stairs, from.Lerp(to, (double)i / count));
                if (on && double.IsNaN(start))
                {
                    start = along;
                }

                if ((!on || i == count) && !double.IsNaN(start))
                {
                    double end = on ? along : length * (i - 1) / count;
                    if (end - start >= Shortest)
                    {
                        found.Add((from.Lerp(to, start / length), from.Lerp(to, end / length)));
                    }

                    start = double.NaN;
                }
            }

            return found;
        }

        private static void Paint(List<Placed> placed, ShipRoom room, Vec2 a, Vec2 b)
        {
            Vec2 way = (b - a).Normalized();
            Vec2 facing = new Vec2(way.Y, -way.X);
            Vec2 middle = (a + b) * 0.5;
            Matrix4x4 place = Fittings.Stand(Axes.Point(new Vec3(middle.X, room.FloorHeight, middle.Y)), Way(way), Way(facing), Vector3.up, new Vector3((float)a.DistanceTo(b), 1f, 1f));
            placed.Add(new Placed { Part = Line, Place = place, Room = room });
        }

        private static void Lashings(ShipLayout layout, List<Placed> placed, ShipRoom room, List<Rect2> stairs, Vec2 a, Vec2 b)
        {
            double length = a.DistanceTo(b);
            Vec2 along = (b - a) / length;
            Vec2 across = new Vec2(-along.Y, along.X);
            int count = (int)Math.Floor(length / LashingSpan);
            for (int k = 0; k <= count; k++)
            {
                Vec2 onLine = a + (along * ((length - (count * LashingSpan)) * 0.5)) + (along * (k * LashingSpan));
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    Vec2 at = onLine + (across * (side * LashingOff));
                    if (OnDeck(layout, room, stairs, at))
                    {
                        Matrix4x4 place = Fittings.Stand(Axes.Point(new Vec3(at.X, room.FloorHeight, at.Y)), Way(along), Way(new Vec2(along.Y, -along.X)), Vector3.up, Vector3.one);
                        placed.Add(new Placed { Part = Lashing, Place = place, Room = room });
                    }
                }
            }
        }

        /// <summary>A yellow box round a stair, KeepClear out from it, where the deck is under it.</summary>
        private static void KeepClearBox(ShipLayout layout, List<Placed> placed, ShipRoom room, List<Rect2> stairs, Rect2 stair)
        {
            Rect2 area = stair.Grow(KeepClear);
            Vec2[] corners = { area.Position, new Vec2(area.End.X, area.Position.Y), area.End, new Vec2(area.Position.X, area.End.Y) };
            List<Rect2> others = stairs.FindAll(other => other != stair);
            for (int index = 0; index < 4; index++)
            {
                foreach ((Vec2 a, Vec2 b) in Runs(layout, room, others, corners[index], corners[(index + 1) % 4]))
                {
                    Paint(placed, room, a, b);
                }
            }
        }

        private static void Stiffeners(ShipLayout layout, List<Placed> placed, ShipRoom room, RoomSides.Side side, double from, double to)
        {
            int count = (int)Math.Floor((to - from) / StiffenerPitch);
            for (int k = 0; k <= count; k++)
            {
                double along = from + (((to - from) - (count * StiffenerPitch)) * 0.5) + (k * StiffenerPitch);
                Vec3 foot = side.At(along, 0.0);
                double deck = Machinery.Deckhead(layout, new Vec2(foot.X, foot.Z), room.FloorHeight);
                if (double.IsNaN(deck))
                {
                    continue;
                }

                Put(placed, room, side, Stiffener, along, 0.0, 0.0, new Vector3(1f, 1f, (float)(deck - HoldFittings.Plank - room.FloorHeight)));
            }
        }

        /// <summary>A part on a side's face at a distance along it, a height over the floor and so far off it, scaled along its own axes.</summary>
        private static void Put(List<Placed> placed, ShipRoom room, RoomSides.Side side, string part, double along, double up, double off, Vector3 scale)
        {
            Vec3 at = side.At(along, up, off);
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
