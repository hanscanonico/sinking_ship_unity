using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Where the lights on her open decks go (the Godot game's DeckLights), placed by rules on
    /// her layout and never by hand: a caged lamp over every door out onto an open deck — a
    /// doorway (DoorFittings.Doorways) with one of her cells on its one side and the sky over
    /// the deck on the other —, on the wall over the door's head; a red sidelight in its
    /// screen board on the port wall of every helm and a green one on its starboard wall,
    /// each as far forward as it stands on the wall clear of her glass, its top SidelightUnder
    /// under the wall's head; and a white stern light on her taffrail, the railing across her
    /// decks' aft end across her middle line. The Godot game hung its stern light on an ensign
    /// staff this port does not draw; the taffrail is where a ship of 1912 carried it. Each
    /// light's power is read at a point behind it (Behind): the cell it is wired from.
    /// Drawn only: the match reads none of it (D6).
    /// </summary>
    public static class DeckLightPlaces
    {
        public enum Kind
        {
            Door,
            Port,
            Starboard,
            Stern,
        }

        /// <summary>
        /// A light: what it is, where it stands on its face (a lamp's mounting face, a
        /// screen's middle on its wall, a lantern's foot on the rail), the way out of that face
        /// (ship space, unit), the middle of what glows, and the point its power is read at.
        /// </summary>
        public readonly struct Light
        {
            public readonly Kind Kind;
            public readonly Vec3 Mount;
            public readonly Vec3 Out;
            public readonly Vec3 Glass;
            public readonly Vec3 Behind;

            public Light(Kind kind, Vec3 mount, Vec3 outward, Vec3 glass, Vec3 behind)
            {
                Kind = kind;
                Mount = mount;
                Out = outward;
                Glass = glass;
                Behind = behind;
            }
        }

        /// <summary>The power of a light is read this far behind its face, and this high over the floor there: a body's middle.</summary>
        public const double Behind = 0.3;
        public const double BehindUp = 1.0;

        /// <summary>A door is lit only where the deck before it lies open to the sky this far out from it: not a door under her decks.</summary>
        public const double SkyOut = 1.2;

        /// <summary>A door lamp's mounting face's middle over the door's head, and how far round it its base and guard reach on the wall.</summary>
        public const double OverHead = 0.17;
        public const double LampRadius = 0.09;

        /// <summary>
        /// A sidelight: its screen board (size and depth), its lantern (size, its middle's height
        /// over the screen's), its cap, its glass on the lantern's face — all within
        /// LanternDepth of the wall's face. The stern light is the same lantern without its
        /// board, on a plinth on the rail.
        /// </summary>
        public static readonly Vec2 Screen = new Vec2(0.4, 0.34);
        public const double ScreenDepth = 0.02;
        public static readonly Vec3 Lantern = new Vec3(0.16, 0.2, 0.06);
        public const double LanternLift = -0.02;
        public static readonly Vec3 LanternCap = new Vec3(0.2, 0.025, 0.075);
        public static readonly Vec3 LanternGlass = new Vec3(0.11, 0.13, 0.01);
        public static readonly double LanternDepth = ScreenDepth + Lantern.Z + LanternGlass.Z;
        public const double SternPlinth = 0.04;

        /// <summary>A sidelight's screen's top so far under its wall's head, so far clear of the wall's ends and of her glass, tried so far at a time aft from as far forward as it can.</summary>
        public const double SidelightUnder = 0.1;
        public const double SidelightMargin = 0.15;
        public const double SidelightStep = 0.1;

        /// <summary>A helm with no wheelhouse aboard: a room on her highest room floor smaller than this, no narrower than a corridor (the Godot game's RoomDressing).</summary>
        public const double HelmArea = 15.0;
        public const double Corridor = 1.8;

        /// <summary>A wall is a box no thicker than this and at least so high; one stands along a room's side within WallNear of it.</summary>
        public const double WallThick = 0.3;
        public const double WallLowest = 1.7;
        public const double WallNear = 0.35;

        private const double Sliver = 0.01;

        /// <summary>A deck this near a door's sill is the deck it opens onto (DoorFittings' floor under a doorway).</summary>
        public const double DeckNear = 0.05;

        /// <summary>Every light on a layout's open decks; none for a layout without her cells, which say what is indoors.</summary>
        public static List<Light> All(ShipLayout layout, double railingHeight)
        {
            List<Light> found = new List<Light>();
            if (layout.Structure == null)
            {
                return found;
            }

            CellMap cells = new CellMap(layout.Structure);
            foreach (DoorFittings.Doorway doorway in DoorFittings.Doorways(layout))
            {
                DoorLamp(layout, cells, doorway, found);
            }

            foreach (ShipRoom room in layout.Rooms)
            {
                if (IsHelm(layout, room))
                {
                    Sidelight(layout, cells, room, -1.0, found);
                    Sidelight(layout, cells, room, 1.0, found);
                }
            }

            Stern(layout, railingHeight, found);
            return found;
        }

        /// <summary>Whether a room is a helm: named a wheelhouse or a pilothouse, or, with none aboard, a small room on her highest room floor.</summary>
        public static bool IsHelm(ShipLayout layout, ShipRoom room)
        {
            if (room.CrawlSpace)
            {
                return false;
            }

            if (Named(room))
            {
                return true;
            }

            double top = double.NegativeInfinity;
            foreach (ShipRoom other in layout.Rooms)
            {
                if (Named(other))
                {
                    return false;
                }

                top = other.CrawlSpace ? top : Math.Max(top, other.FloorHeight);
            }

            Vec2 size = room.Area.Size;
            return room.FloorHeight >= top && size.X * size.Y < HelmArea && Math.Min(size.X, size.Y) >= Corridor;
        }

        private static bool Named(ShipRoom room)
        {
            string name = room.Name.ToLowerInvariant();
            return name.Contains("wheelhouse") || name.Contains("pilothouse");
        }

        /// <summary>A lamp over a doorway with one of her cells on its one side and on its other a deck under the open sky, or a covered deck that opens out to the sky or the sea (Covered), on the wall over its head on the outer face.</summary>
        private static void DoorLamp(ShipLayout layout, CellMap cells, DoorFittings.Doorway doorway, List<Light> found)
        {
            double middle = (doorway.From + doorway.To) * 0.5;
            double body = doorway.Sill + BehindUp;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                double face = side < 0.0 ? doorway.Low : doorway.High;
                double back = side < 0.0 ? doorway.High : doorway.Low;
                Vec3 outside = doorway.Point(middle, face + (side * Behind), body);
                Vec3 inside = doorway.Point(middle, back - (side * Behind), body);
                if (cells.CellAt(outside) != CellMap.None || cells.CellAt(inside) == CellMap.None)
                {
                    continue;
                }

                if (!DeckBefore(layout, doorway.Point(middle, face + (side * Behind), doorway.Sill))
                    || (!OpenToTheSky(layout, doorway.Point(middle, face + (side * SkyOut), doorway.Sill), doorway.Sill)
                        && !Covered(layout, cells, doorway.Point(middle, face + (side * Behind), body), doorway.AlongX ? new Vec3(0.0, 0.0, side) : new Vec3(side, 0.0, 0.0), doorway.Sill)))
                {
                    return;
                }

                Vec3 outward = doorway.AlongX ? new Vec3(0.0, 0.0, side) : new Vec3(side, 0.0, 0.0);

                // On the wall over the door, all round its base: OverHead over its head, or in
                // the middle of a wall too low for that that still bears it.
                double top = WallOver(layout, doorway.Point(middle, face - (side * Sliver), doorway.Head + Sliver));
                double height = top >= doorway.Head + OverHead + LampRadius ? doorway.Head + OverHead : (doorway.Head + top) * 0.5;
                if (top - doorway.Head < 2.0 * LampRadius)
                {
                    return;
                }

                Vec3 mount = doorway.Point(middle, face, height);

                found.Add(new Light(Kind.Door, mount, outward, mount + (outward * LampPlaces.LampOut), inside));
                return;
            }
        }

        /// <summary>A room's sidelight on its side's wall (-1 port, its least z; 1 starboard): as far forward as it stands on a wall clear of her glass with the sky behind it.</summary>
        private static void Sidelight(ShipLayout layout, CellMap cells, ShipRoom room, double side, List<Light> found)
        {
            double edge = side < 0.0 ? room.Area.Position.Y : room.Area.End.Y;
            Vec3 outward = new Vec3(0.0, 0.0, side);
            List<ShipBlocker> walls = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                Rect2 area = blocker.Area;
                if (blocker.Shape == ShipBlocker.BlockerShape.Box
                    && area.Size.Y <= WallThick && area.Size.X > area.Size.Y
                    && blocker.Top - blocker.Bottom >= WallLowest
                    && Math.Abs(blocker.Bottom - room.FloorHeight) < WallNear
                    && Math.Abs(area.GetCenter().Y - edge) <= WallNear
                    && area.Position.X < room.Area.End.X && area.End.X > room.Area.Position.X)
                {
                    walls.Add(blocker);
                }
            }

            walls.Sort((a, b) => b.Area.End.X.CompareTo(a.Area.End.X));
            foreach (ShipBlocker wall in walls)
            {
                double z = side < 0.0 ? wall.Area.Position.Y : wall.Area.End.Y;
                double middle = wall.Top - SidelightUnder - (Screen.Y * 0.5);
                double least = Math.Max(wall.Area.Position.X, room.Area.Position.X) + SidelightMargin + (Screen.X * 0.5);
                for (double along = Math.Min(wall.Area.End.X, room.Area.End.X) - SidelightMargin - (Screen.X * 0.5); along >= least; along -= SidelightStep)
                {
                    Vec3 at = new Vec3(along, middle, z);
                    if (cells.CellAt(at + (outward * Behind)) != CellMap.None || !ClearOfGlass(layout.Structure!, at, side))
                    {
                        continue;
                    }

                    Vec3 glass = at + new Vec3(0.0, LanternLift, side * (LanternDepth - (LanternGlass.Z * 0.5)));
                    Vec3 behind = new Vec3(along, room.FloorHeight + BehindUp, edge - (side * Behind));
                    found.Add(new Light(side < 0.0 ? Kind.Port : Kind.Starboard, at, outward, glass, behind));
                    return;
                }
            }
        }

        /// <summary>Whether a screen board at a point of a wall facing a side stands SidelightMargin clear of every pane of her glass in that wall.</summary>
        public static bool ClearOfGlass(ShipStructure structure, Vec3 at, double side)
        {
            foreach (ShipOpening opening in structure.Openings)
            {
                if ((opening.Kind != ShipOpening.OpeningKind.Window && opening.Kind != ShipOpening.OpeningKind.Porthole) || opening.Facing() != 2)
                {
                    continue;
                }

                if (Math.Abs(opening.Centre.Z - at.Z) > WallThick + SidelightMargin)
                {
                    continue;
                }

                double apartX = Math.Abs(opening.Centre.X - at.X);
                double apartY = Math.Abs(opening.Centre.Y - at.Y);
                if (apartX < (Screen.X + opening.Size.X) * 0.5 + SidelightMargin && apartY < (Screen.Y + opening.Size.Y) * 0.5 + SidelightMargin)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The stern light on her taffrail: the railing across her decks' aft end across her middle line, standing on its rail at her middle line, facing aft, wired from her aftmost cell with rooms in it.</summary>
        private static void Stern(ShipLayout layout, double railingHeight, List<Light> found)
        {
            double end = double.PositiveInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                end = Math.Min(end, platform.Area.Position.X);
            }

            foreach (ShipRailing railing in layout.Railings)
            {
                if (Math.Abs(railing.From.X - end) > Sliver || Math.Abs(railing.To.X - end) > Sliver
                    || Math.Min(railing.From.Y, railing.To.Y) > 0.0 || Math.Max(railing.From.Y, railing.To.Y) <= 0.0)
                {
                    continue;
                }

                double deck = layout.Platforms[railing.Platform].Height;
                Vec3 mount = new Vec3(end, deck + railingHeight, 0.0);
                Vec3 outward = new Vec3(-1.0, 0.0, 0.0);
                Vec3 glass = mount + new Vec3(-((Lantern.Z + LanternGlass.Z) * 0.5), SternPlinth + (Lantern.Y * 0.5), 0.0);
                // Wired from her aftmost cell with rooms in it, whose lamps burn as it is powered:
                // the space right under her taffrail is often a tank or a store with none.
                Vec3 behind = new Vec3(end + Behind, deck - Behind, 0.0);
                double aft = double.PositiveInfinity;
                foreach (FloodCell cell in layout.Structure!.Cells)
                {
                    if (cell.Rooms.Count != 0 && cell.Low.X < aft)
                    {
                        aft = cell.Low.X;
                        behind = (cell.Low + cell.High) * 0.5;
                    }
                }

                found.Add(new Light(Kind.Stern, mount, outward, glass, behind));
                return;
            }
        }

        /// <summary>How far out from a door across a covered deck its open side is looked for, a step at a time.</summary>
        public const double CoveredOut = 6.0;
        public const double CoveredStep = 0.25;

        /// <summary>
        /// Whether a covered deck before a door opens out, straight on from it within
        /// CoveredOut, to the open sky or past its edge to the sea, through none of her cells and
        /// no wall at a body's height: a promenade under the deck over it, as the Titanic's A deck
        /// under her boat deck, whose doors had stood dark at dusk (#282) — not a door under her
        /// decks with more of her before it.
        /// </summary>
        public static bool Covered(ShipLayout layout, CellMap cells, Vec3 from, Vec3 outward, double deck)
        {
            for (double onward = CoveredStep; onward <= CoveredOut + 1e-9; onward += CoveredStep)
            {
                Vec3 at = from + (outward * onward);
                if (cells.CellAt(at) != CellMap.None)
                {
                    return false;
                }

                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    if (blocker.Bottom <= at.Y && blocker.Top > at.Y && blocker.Area.HasPoint(new Vec2(at.X, at.Z)))
                    {
                        return false;
                    }
                }

                if (OpenToTheSky(layout, at, deck) || !Over(layout, at, deck))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether any deck of hers stands under a ship point no higher than a deck's height: not yet past her side.</summary>
        private static bool Over(ShipLayout layout, Vec3 point, double deck)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height <= deck + Sliver && platform.Contains(point.X, point.Z))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether no deck stands over a ship point higher than a deck's height.</summary>
        public static bool OpenToTheSky(ShipLayout layout, Vec3 point, double deck)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height > deck + Sliver && platform.Contains(point.X, point.Z))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Whether a deck of hers lies at a point's height under it: a door out onto a deck, not
        /// a gap in the walls along her side with the sea beyond it, where the Titanic's door
        /// lamps had stood out of her plating in rows, deck under deck.
        /// </summary>
        public static bool DeckBefore(ShipLayout layout, Vec3 point)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (Math.Abs(platform.Height - point.Y) < DeckNear && platform.Contains(point.X, point.Z))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>How high the wall over a point of a doorway's head reaches: the top of the highest box of hers standing over it from there, or the point's own height for none.</summary>
        private static double WallOver(ShipLayout layout, Vec3 point)
        {
            double top = point.Y;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Box && blocker.Bottom <= point.Y && blocker.Top > top
                    && blocker.Area.HasPoint(new Vec2(point.X, point.Z)))
                {
                    top = blocker.Top;
                }
            }

            return top;
        }
    }
}
