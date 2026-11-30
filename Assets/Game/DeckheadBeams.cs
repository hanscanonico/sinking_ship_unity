using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The beams under each room's deckhead (the Godot game's ShipArt._deck, which beams every
    /// deck that roofs another BEAM_SPACING apart, painted by the room under it): one across
    /// her at each frame the room's kind shows — in a hold at its frames (HoldFittings), in her
    /// tanks, shaft tunnel, steering gear and chain locker at every other frame, a metre apart
    /// elsewhere, as the Godot game lays them — from side to side of the room, under the deck
    /// that is its deckhead. Each in the room's own: riveted steel of a web and a flange in her
    /// machinery's spaces, her crew's and her plain cabins', painted as their deckhead is;
    /// squared timber in a hold; boxed in and painted as the ceiling in her fine rooms — a
    /// dining saloon, a public room, a landing, a first-class corridor —; none in a squash
    /// court. Machinery.Beams deep under the deck's top, as her machinery keeps clear of
    /// them, and never where a body stands a head's height (RoomSides.Headroom) under it on
    /// any floor or tread. Under a deck drawn apart (StructureView), none: it falls alone.
    /// Ship space, the sim's axes, until Draw turns each corner (Axes).
    /// </summary>
    public static class DeckheadBeams
    {
        /// <summary>How a room's beams are made.</summary>
        public enum Make
        {
            None,
            Steel,
            Timber,
            Cased,
        }

        /// <summary>A metre apart where no frames of a room are drawn to say otherwise (ShipArt.BEAM_SPACING).</summary>
        public const double Spacing = 1.0;

        /// <summary>How deep a beam is under the deck's underside: down to Machinery.Beams under its top.</summary>
        public const double Depth = Machinery.Beams - ShipDrawing.DeckThickness;

        /// <summary>A steel beam: its web's thickness, its flange's width and thickness.</summary>
        public const double Web = 0.012;
        public const double Flange = 0.085;
        public const double FlangeThick = 0.014;

        /// <summary>A timber beam's width, and a cased one's.</summary>
        public const double Timber = 0.16;
        public const double Cased = 0.22;

        /// <summary>A beam keeps this far off a lamp hung under the deckhead (LampPlaces), and is no shorter than this.</summary>
        public const double LampClear = 0.12;
        public const double Shortest = 0.3;

        /// <summary>One beam: its footprint in her plan, the underside of the deck over it, its own underside, how it is made and painted.</summary>
        public readonly struct Beam
        {
            public readonly Rect2 Area;
            public readonly double Top;
            public readonly double Bottom;
            public readonly Make Make;
            public readonly ShipPaint Paint;
            public readonly int Room;

            public Beam(Rect2 area, double top, double bottom, Make make, ShipPaint paint, int room)
            {
                Area = area;
                Top = top;
                Bottom = bottom;
                Make = make;
                Paint = paint;
                Room = room;
            }
        }

        /// <summary>How a room of a kind makes its beams.</summary>
        public static Make For(RoomKind kind)
        {
            switch (kind)
            {
                case RoomKind.Hold:
                    return Make.Timber;
                case RoomKind.Dining:
                case RoomKind.Public:
                case RoomKind.Staircase:
                case RoomKind.FirstCorridor:
                    return Make.Cased;
                case RoomKind.Squash:
                    return Make.None;
                default:
                    return Make.Steel;
            }
        }

        /// <summary>The width of a beam made so.</summary>
        public static double Width(Make make)
        {
            return make == Make.Timber ? Timber : make == Make.Cased ? Cased : Flange;
        }

        /// <summary>Where a room's first beam may stand along her, and how far apart they are: at its frames, else on the metre.</summary>
        private static (double First, double Step) Frames(RoomKind kind, ShipRoom room)
        {
            switch (kind)
            {
                case RoomKind.Hold:
                    return (room.Area.Position.X + (HoldFittings.FrameSpacing * 0.5), HoldFittings.FrameSpacing);
                case RoomKind.Tank:
                case RoomKind.Shaft:
                case RoomKind.Steering:
                case RoomKind.Locker:
                    return (room.Area.Position.X + (HoldFittings.LowerSpacing * 0.5), HoldFittings.LowerSpacing * 2.0);
                default:
                    return (Math.Ceiling(room.Area.Position.X / Spacing) * Spacing, Spacing);
            }
        }

        /// <summary>The lowest deck over a point of her plan at least RoomLining.LeastHead over a floor; null under the sky.</summary>
        public static ShipPlatform? Over(ShipLayout layout, Vec2 point, double floor)
        {
            ShipPlatform? lowest = null;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height >= floor + RoomLining.LeastHead && platform.Contains(point.X, point.Y)
                    && (lowest == null || platform.Height < lowest.Height))
                {
                    lowest = platform;
                }
            }

            return lowest;
        }

        /// <summary>The highest floor or tread of hers under a footprint, lower than a height; -infinity where none is.</summary>
        public static double Underfoot(ShipLayout layout, Rect2 area, double under)
        {
            double highest = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height < under && platform.Area.Intersects(area))
                {
                    highest = Math.Max(highest, platform.Height);
                }
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                if (!ramp.Area.Intersects(area))
                {
                    continue;
                }

                Rect2 both = Overlap(ramp.Area, area);
                foreach (Vec2 corner in new[] { both.Position, both.End, new Vec2(both.Position.X, both.End.Y), new Vec2(both.End.X, both.Position.Y) })
                {
                    double height = ramp.HeightAt(corner.X, corner.Y);
                    if (height < under)
                    {
                        highest = Math.Max(highest, height);
                    }
                }
            }

            return highest;
        }

        /// <summary>Where two rectangles of her plan overlap; empty-sized where they do not.</summary>
        public static Rect2 Overlap(Rect2 one, Rect2 other)
        {
            double x = Math.Max(one.Position.X, other.Position.X);
            double z = Math.Max(one.Position.Y, other.Position.Y);
            double toX = Math.Min(one.End.X, other.End.X);
            double toZ = Math.Min(one.End.Y, other.End.Y);
            return new Rect2(x, z, Math.Max(0.0, toX - x), Math.Max(0.0, toZ - z));
        }

        /// <summary>Every beam of her rooms, under their deckheads.</summary>
        public static List<Beam> Of(ShipLayout layout, RoomLining linings, CellMap cells, DrawnApart? apart = null)
        {
            List<Beam> beams = new List<Beam>();
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                RoomKind kind = linings.Kinds[index];
                Make make = For(kind);
                if (make == Make.None)
                {
                    continue;
                }

                ShipRoom room = layout.Rooms[index];
                ShipPaint paint = linings.OfRoom(index, cells).Overhead;
                double half = Width(make) * 0.5;
                List<Vec3> lamps = new List<Vec3>();
                foreach (LampPlaces.Hung hung in LampPlaces.All(layout, room, cells))
                {
                    if (hung.Fitted && hung.Out.Y < -0.5)
                    {
                        lamps.Add(hung.Mount);
                    }
                }

                (double first, double step) = Frames(kind, room);
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    if (platform.Slab || platform.Height < room.FloorHeight + RoomLining.LeastHead || (apart != null && apart.Platforms.Contains(platform)))
                    {
                        continue;
                    }

                    Rect2 under = Overlap(room.Area, platform.Area);
                    if (under.Size.X < half * 2.0 || under.Size.Y < Shortest)
                    {
                        continue;
                    }

                    double top = platform.Height - ShipDrawing.DeckThickness;
                    double bottom = platform.Height - Machinery.Beams;
                    double x = first + (Math.Ceiling((under.Position.X + half - first) / step) * step);
                    for (; x <= under.End.X - half; x += step)
                    {
                        Rect2 area = new Rect2(x - half, under.Position.Y, half * 2.0, under.Size.Y);
                        if (Over(layout, new Vec2(x, under.GetCenter().Y), room.FloorHeight) != platform
                            || Underfoot(layout, area, bottom) + RoomSides.Headroom > bottom
                            || NearALamp(lamps, area, top))
                        {
                            continue;
                        }

                        beams.Add(new Beam(area, top, bottom, make, paint, index));
                    }
                }
            }

            return beams;
        }

        private static bool NearALamp(List<Vec3> lamps, Rect2 area, double top)
        {
            Rect2 near = area.Grow(LampClear);
            foreach (Vec3 lamp in lamps)
            {
                if (Math.Abs(lamp.Y - top) < 0.05 && near.HasPoint(new Vec2(lamp.X, lamp.Z)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Beams into a builder, each as it is made, in its own paint whatever the room's coat
        /// would make of it: not cut at a dado, and not fitted to her shell where it stands
        /// wholly inside it.
        /// </summary>
        public static void Draw(MeshBuilder mesh, IEnumerable<Beam> beams)
        {
            Func<Vector3, Vector3, int, float, int>? coat = mesh.Coat;
            Func<Vector3, float>? dado = mesh.Dado;
            Func<Vector3, Vector3>? fit = mesh.Fit;
            mesh.Coat = null;
            mesh.Dado = null;
            foreach (Beam beam in beams)
            {
                mesh.Fit = fit != null && !Inside(fit, beam) ? fit : null;
                int paint = (int)beam.Paint;
                Rect2 area = beam.Area;
                if (beam.Make == Make.Steel)
                {
                    double x = area.GetCenter().X;
                    Hanging(mesh, paint, new Rect2(x - (Web * 0.5), area.Position.Y, Web, area.Size.Y), beam.Bottom + FlangeThick, beam.Top);
                    Hanging(mesh, paint, area, beam.Bottom, beam.Bottom + FlangeThick);
                }
                else
                {
                    Hanging(mesh, paint, area, beam.Bottom, beam.Top);
                }
            }

            mesh.Fit = fit;
            mesh.Coat = coat;
            mesh.Dado = dado;
        }

        /// <summary>Whether every corner of a beam stands where her shell leaves it be.</summary>
        private static bool Inside(Func<Vector3, Vector3> fit, Beam beam)
        {
            foreach (double y in new[] { beam.Bottom, beam.Top })
            {
                foreach (Vec2 corner in new[] { beam.Area.Position, beam.Area.End, new Vec2(beam.Area.Position.X, beam.Area.End.Y), new Vec2(beam.Area.End.X, beam.Area.Position.Y) })
                {
                    Vector3 point = Axes.Point(corner.X, y, corner.Y);
                    if ((fit(point) - point).sqrMagnitude > 1e-10f)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>A box under a deck over a footprint from one height to another: its underside, its sides and its ends; its top against the deck, unseen.</summary>
        private static void Hanging(MeshBuilder mesh, int paint, Rect2 area, double low, double high)
        {
            Vector3 a = Axes.Point(area.Position.X, low, area.Position.Y);
            Vector3 b = Axes.Point(area.End.X, low, area.Position.Y);
            Vector3 c = Axes.Point(area.End.X, low, area.End.Y);
            Vector3 d = Axes.Point(area.Position.X, low, area.End.Y);
            Vector3 rise = Vector3.up * (float)(high - low);
            mesh.Quad(paint, a, b, c, d, Vector3.down);
            mesh.Quad(paint, a, b, b + rise, a + rise, Axes.Point(0.0, 0.0, -1.0));
            mesh.Quad(paint, d, c, c + rise, d + rise, Axes.Point(0.0, 0.0, 1.0));
            mesh.Quad(paint, a, d, d + rise, a + rise, Axes.Point(-1.0, 0.0, 0.0));
            mesh.Quad(paint, b, c, c + rise, b + rise, Axes.Point(1.0, 0.0, 0.0));
        }
    }
}
