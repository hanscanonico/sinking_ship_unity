using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What her lower spaces are for (the Godot game's LowerSpaces), on the boxes of her data
    /// standing on their floors, in the models of tools/models/holds.py: in her shaft tunnel,
    /// each low box is her propeller shaft's run — the shaft along the box between its guards,
    /// on a plummer block every PlummerSpacing, a coupling every CouplingSpacing —; in her
    /// steering gear, each machinery box is the steering engine with her rudder's head and its
    /// quadrant on it; in her chain locker, each is a bin, its cable hanging down the face
    /// toward the room's middle; in a tank room, each is a tank. Each part is scaled along its
    /// axes to the box it dresses: the box is what a body is held off (D6).
    /// </summary>
    public static class LowerFittings
    {
        public const string Shaft = "shaft_run";
        public const string Plummer = "plummer_block";
        public const string Coupling = "shaft_coupling";
        public const string Steering = "steering_engine";
        public const string Bin = "chain_bin";
        public const string Tank = "tank_body";

        private static readonly string[] Parts = { Shaft, Plummer, Coupling, Steering, Bin, Tank };

        /// <summary>The box each part is made to: long (its X), deep (its Y) and high (tools/models/holds.py).</summary>
        public static readonly Vector3 ShaftBox = new Vector3(1.0f, 0.45f, 0.85f);
        public static readonly Vector3 PlummerBox = new Vector3(0.35f, 0.45f, 0.85f);
        public static readonly Vector3 SteeringBox = new Vector3(0.8f, 1.6f, 1.25f);
        public static readonly Vector3 BinBox = new Vector3(2.6f, 0.45f, 3.0f);
        public static readonly Vector3 TankBox = new Vector3(2.0f, 2.0f, 1.5f);

        /// <summary>The shaft's axis this far under its box's top, so its plummer blocks' caps stay in the box; its plummer blocks and couplings apart (LowerSpaces).</summary>
        public const double ShaftAxis = 0.22;
        public const double PlummerSpacing = 2.4;
        public const double CouplingSpacing = 4.0;

        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipRoom Room = null!;
            public ShipBlocker Blocker = null!;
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

        /// <summary>The boxes drawn as what her lower spaces hold, added to those given: what ShipDrawing leaves to these models.</summary>
        public static void Drawn(ShipLayout layout, ISet<ShipBlocker> into)
        {
            foreach ((ShipRoom _, RoomKind _, ShipBlocker box) in Boxes(layout))
            {
                into.Add(box);
            }
        }

        /// <summary>Every box her lower spaces hold that these models draw, with its room and the room's kind.</summary>
        public static List<(ShipRoom Room, RoomKind Kind, ShipBlocker Box)> Boxes(ShipLayout layout)
        {
            List<(ShipRoom, RoomKind, ShipBlocker)> found = new List<(ShipRoom, RoomKind, ShipBlocker)>();
            RoomKind[] kinds = RoomKinds.Of(layout);
            HashSet<ShipBlocker> taken = new HashSet<ShipBlocker>();
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                RoomKind kind = kinds[index];
                if (kind != RoomKind.Shaft && kind != RoomKind.Steering && kind != RoomKind.Locker && kind != RoomKind.Tank)
                {
                    continue;
                }

                ShipRoom room = layout.Rooms[index];
                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    if (blocker.Shape != ShipBlocker.BlockerShape.Box || RoomFurniture.IsWall(blocker) || taken.Contains(blocker)
                        || Math.Abs(blocker.Bottom - room.FloorHeight) >= RoomFurniture.OnFloor || !room.Area.HasPoint(blocker.Area.GetCenter()))
                    {
                        continue;
                    }

                    // Her shaft is low, as furniture; the rest is machinery (ShipSpace.furniture, machinery).
                    bool tall = blocker.Top - blocker.Bottom > Machinery.FurnitureHeight;
                    if (kind == RoomKind.Shaft ? tall : !tall)
                    {
                        continue;
                    }

                    taken.Add(blocker);
                    found.Add((room, kind, blocker));
                }
            }

            return found;
        }

        /// <summary>Every part her lower spaces' boxes are drawn in, each with its place.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            foreach ((ShipRoom room, RoomKind kind, ShipBlocker box) in Boxes(layout))
            {
                Rect2 area = box.Area;
                Vec2 middle = area.GetCenter();
                float height = (float)(box.Top - box.Bottom);
                bool alongX = area.Size.X >= area.Size.Y;
                Vec2 along = alongX ? new Vec2(1.0, 0.0) : new Vec2(0.0, 1.0);
                float length = (float)Math.Max(area.Size.X, area.Size.Y);
                float breadth = (float)Math.Min(area.Size.X, area.Size.Y);
                switch (kind)
                {
                    case RoomKind.Shaft:
                        {
                            Vec2 facing = new Vec2(-along.Y, along.X) * -1.0;
                            Put(placed, room, box, Shaft, middle, box.Bottom, facing, new Vector3(length / ShaftBox.x, breadth / ShaftBox.y, height / ShaftBox.z));
                            double from = -length * 0.5;
                            for (double at = from + (PlummerSpacing * 0.5); at < (length * 0.5) - (PlummerBox.x * 0.5); at += PlummerSpacing)
                            {
                                Put(placed, room, box, Plummer, middle + (along * at), box.Bottom, facing, new Vector3(1f, breadth / PlummerBox.y, height / PlummerBox.z));
                            }

                            for (double at = from + (CouplingSpacing * 0.5); at < length * 0.5; at += CouplingSpacing)
                            {
                                Put(placed, room, box, Coupling, middle + (along * at), box.Top - ShaftAxis, facing, Vector3.one * Mathf.Min(1f, breadth / ShaftBox.y));
                            }

                            break;
                        }

                    case RoomKind.Steering:
                        // Made fore and aft along its X, its handwheel forward.
                        Put(placed, room, box, Steering, middle, box.Bottom, new Vec2(0.0, -1.0), new Vector3((float)area.Size.X / SteeringBox.x, (float)area.Size.Y / SteeringBox.y, height / SteeringBox.z));
                        break;
                    case RoomKind.Locker:
                    case RoomKind.Tank:
                        {
                            // Its face toward the room's middle across it.
                            Vec2 across = new Vec2(-along.Y, along.X);
                            Vec2 facing = (room.Area.GetCenter() - middle).Dot(across) >= 0.0 ? across : -across;
                            Vector3 made = kind == RoomKind.Locker ? BinBox : TankBox;
                            Put(placed, room, box, kind == RoomKind.Locker ? Bin : Tank, middle, box.Bottom, facing, new Vector3(length / made.x, breadth / made.y, height / made.z));
                            break;
                        }
                }
            }

            return placed;
        }

        /// <summary>A part set down at a point of her plan and a height, its front facing a way of her plan, scaled along its own axes.</summary>
        private static void Put(List<Placed> placed, ShipRoom room, ShipBlocker box, string part, Vec2 at, double bottom, Vec2 facing, Vector3 scale)
        {
            Vec2 across = new Vec2(-facing.Y, facing.X);
            Matrix4x4 place = Fittings.Stand(Axes.Point(new Vec3(at.X, bottom, at.Y)), Way(across), Way(facing), Vector3.up, scale);
            placed.Add(new Placed { Part = part, Place = place, Room = room, Blocker = box });
        }

        private static Vector3 Way(Vec2 way)
        {
            return Axes.Point(new Vec3(way.X, 0.0, way.Y));
        }
    }
}
