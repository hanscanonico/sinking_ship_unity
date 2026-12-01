using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The steel gratings of her machinery's galleries (new: the Godot game lays none): a deck
    /// of her data that is a machinery space's floor and stands more than Over over the floor of
    /// another, under it, where machinery stands, and a stair comes up to it from that floor —
    /// the steamer's engine room flat round the
    /// stokehold's opening — is laid with floor_grating (tools/models/machinery.py) in near-
    /// square panels of about a metre, its bars along her, flush with the deck: their top
    /// machinery.py's GRATING_PROUD over it, nothing a body stands on moved (D6).
    /// </summary>
    public static class EngineGratings
    {
        public const string Grating = "floor_grating";

        /// <summary>A gallery stands at least this far over the floor of the machinery space under it.</summary>
        public const double Over = 1.0;

        /// <summary>A panel is laid about this big, and none narrower than Least.</summary>
        public const double Panel = 1.0;
        public const double Least = 0.3;

        /// <summary>A panel laid: where, and the room it is in.</summary>
        public sealed class Placed
        {
            public Matrix4x4 Place;
            public ShipRoom Room = null!;

            /// <summary>Its footprint in her plan, and the height of the deck it lies on.</summary>
            public Rect2 Area;
            public double Height;
        }

        public static void Dress(Fittings fittings)
        {
            if (fittings.Kit == null || !fittings.Kit.Has(Grating))
            {
                return;
            }

            foreach (Placed placed in Placements(fittings.Layout))
            {
                Vec2 middle = placed.Area.GetCenter();
                fittings.Add(Grating, placed.Place, fittings.Inside(Axes.Point(middle.X, placed.Height + 1.0, middle.Y)));
            }
        }

        /// <summary>Every panel of grating her galleries are laid with.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            RoomKind[] kinds = RoomKinds.Of(layout);
            List<Machinery.Space> under = Machinery.Of(layout).FindAll(space => space.Machines.Count > 0);
            if (under.Count == 0)
            {
                return placed;
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                for (int index = 0; index < layout.Rooms.Count; index++)
                {
                    ShipRoom room = layout.Rooms[index];
                    if ((kinds[index] != RoomKind.Engine && kinds[index] != RoomKind.Boiler) || Math.Abs(room.FloorHeight - platform.Height) > 0.05)
                    {
                        continue;
                    }

                    Rect2? floor = Overlap(platform.Area, room.Area);
                    if (floor == null)
                    {
                        continue;
                    }

                    foreach (Machinery.Space space in under)
                    {
                        Rect2? gallery = space.Room.FloorHeight < platform.Height - Over && Ladder(layout, space.Room, platform.Height) ? Overlap(floor.Value, space.Room.Area) : null;
                        if (gallery != null)
                        {
                            Lay(gallery.Value, platform.Height, room, placed);
                        }
                    }
                }
            }

            return placed;
        }

        /// <summary>Whether a stair comes up from a room's floor to a height, inside it: a gallery's, open over the room.</summary>
        private static bool Ladder(ShipLayout layout, ShipRoom room, double height)
        {
            foreach (ShipRamp ramp in layout.Ramps)
            {
                double low = Math.Min(ramp.StartHeight, ramp.EndHeight);
                double high = Math.Max(ramp.StartHeight, ramp.EndHeight);
                if (Math.Abs(low - room.FloorHeight) < 0.1 && Math.Abs(high - height) < 0.1 && room.Area.Intersects(ramp.Area))
                {
                    return true;
                }
            }

            return false;
        }

        private static void Lay(Rect2 area, double height, ShipRoom room, List<Placed> placed)
        {
            if (area.Size.X < Least || area.Size.Y < Least)
            {
                return;
            }

            int across = Math.Max(1, (int)Math.Round(area.Size.X / Panel));
            int down = Math.Max(1, (int)Math.Round(area.Size.Y / Panel));
            double wide = area.Size.X / across;
            double deep = area.Size.Y / down;
            for (int i = 0; i < across; i++)
            {
                for (int j = 0; j < down; j++)
                {
                    Rect2 panel = new Rect2(area.Position.X + (i * wide), area.Position.Y + (j * deep), wide, deep);
                    Vec2 middle = panel.GetCenter();
                    Vector3 foot = Axes.Point(middle.X, height, middle.Y);
                    Vector3 along = Axes.Point(1.0, 0.0, 0.0);
                    Vector3 side = Axes.Point(0.0, 0.0, 1.0);
                    Matrix4x4 place = Fittings.Stand(foot, along, side, Vector3.up, new Vector3((float)(wide / Panel), (float)(deep / Panel), 1f));
                    placed.Add(new Placed { Place = place, Room = room, Area = panel, Height = height });
                }
            }
        }

        private static Rect2? Overlap(Rect2 a, Rect2 b)
        {
            Vec2 low = new Vec2(Math.Max(a.Position.X, b.Position.X), Math.Max(a.Position.Y, b.Position.Y));
            Vec2 high = new Vec2(Math.Min(a.End.X, b.End.X), Math.Min(a.End.Y, b.End.Y));
            if (high.X - low.X < 0.01 || high.Y - low.Y < 0.01)
            {
                return null;
            }

            return new Rect2(low, high - low);
        }
    }
}
