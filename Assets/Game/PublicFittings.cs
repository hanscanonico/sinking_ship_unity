using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A liner's dining saloons, public rooms and the landings of her grand staircase dressed
    /// (the Godot game's LinerDining and LinerPublic), in the models of tools/models/public.py,
    /// from her data alone. Their panelling is their lining (RoomLining); on it:
    ///
    /// the first-class dining saloon pilasters on a FirstPitch from end to end of each wall,
    /// gilt capitals under the deckhead, a sconce in each bay between and a sideboard on each
    /// inside wall long enough, and a chandelier round each lamp; the other dining saloons
    /// plain pilasters on a PlainPitch, a serving hatch on the wall nearest the galley, a
    /// clock on the forward wall and fire buckets over a side wall. A public room by the
    /// first word of Styles its name holds: the smoking room mahogany pilasters with a picture
    /// between each two and sconces along it; the lounge and the restaurant gilt mirrors with
    /// sconces between, the lounge a chandelier round each lamp; the reading room bookcases
    /// on its inside walls about a clock; the café baskets of green from its deckhead; the
    /// reception room white pilasters and a mirror; third class's rooms a notice board, a clock
    /// and fire buckets; a landing the carved clock panel on its forward wall and a chandelier
    /// round each lamp, the boat deck's under its glass dome.
    ///
    /// Under a head's height everything stands flat on a wall, on a stretch of it with nothing
    /// standing before it — no box, no stair, no pane, no door's leaf —, so nothing stands in
    /// a body's way where her data says it can walk; what hangs from a deckhead hangs over a
    /// head's height, and a basket over a head on a table. The coffered deckheads the Godot game
    /// draws are left to her deckhead's own beams. Drawn only (D6).
    /// </summary>
    public static class PublicFittings
    {
        public const string Base = "pilaster_base";
        public const string Shaft = "pilaster_shaft";
        public const string Capital = "capital";
        public const string Sconce = "sconce";
        public const string Mirror = "wall_mirror";
        public const string Bookcase = "bookcase";
        public const string Clock = "wall_clock";
        public const string ClockPanel = "clock_panel";
        public const string Sideboard = "sideboard";
        public const string Hatch = "serving_hatch";
        public const string Buckets = MachineryFittings.Buckets;
        public const string Notices = "notice_board";
        public const string Basket = "hanging_basket";
        public const string Chandelier = "chandelier";
        public const string Dome = "dome";

        private static readonly string[] Parts =
        {
            Base, Shaft, Capital, Sconce, Mirror, Bookcase, Clock, ClockPanel, Sideboard, Hatch, Buckets, Notices, Basket, Chandelier, Dome,
            CabinFittings.Picture,
        };

        /// <summary>What a public room is dressed as, by its name (LinerPublic.Style).</summary>
        public enum Style
        {
            Saloon,
            Landing,
            Entrance,
            Smoking,
            Lounge,
            Reading,
            Cafe,
            Restaurant,
            Reception,
            Third,
        }

        /// <summary>The first of these a room's name holds, any case, says its Style (LinerPublic.STYLES).</summary>
        private static readonly (string Word, Style Style)[] Styles =
        {
            ("third-class entrance", Style.Third), ("third-class smoking", Style.Third), ("staircase", Style.Landing),
            ("entrance", Style.Entrance), ("smoking", Style.Smoking), ("lounge", Style.Lounge), ("reading", Style.Reading),
            ("library", Style.Reading), ("café", Style.Cafe), ("restaurant", Style.Restaurant), ("reception", Style.Reception),
            ("general room", Style.Third), ("open space", Style.Third),
        };

        /// <summary>The parts as made (tools/models/public.py): each one's reach along its wall either side of its pivot, and its heights.</summary>
        public const double PilasterHalf = 0.15;
        public const double BaseHeight = 0.15;
        public const double CapitalHeight = 0.16;
        public const double SconceHalf = 0.16;
        public const double SconceHeight = 1.7;
        public const double MirrorHalf = 0.49;
        public const double MirrorHeight = 1.55;
        public const double MirrorTop = 2.31;
        public const double BayWidth = 1.0;
        public const double BookcaseTop = 2.35;
        public const double ClockRadius = 0.16;
        public const double PanelHalf = 0.9;
        public const double PanelTop = 2.55;
        public const double SideboardHalf = 0.9;
        public const double SideboardTop = 1.13;
        public const double HatchHalf = 0.65;
        public const double HatchHeight = 1.3;
        public const double BucketsHalf = 0.45;
        /// <summary>The fire buckets' shelf, the machinery's (MachineryFittings): its reach either side of its middle, how high it stands over its pivot at a head's height.</summary>
        public const double BucketsHigh = CorridorFittings.BucketsHigh;

        /// <summary>How far over its pivot the machinery's fire buckets' brackets start: it is set down this far under a head's height.</summary>
        public const double BucketsFoot = 0.8;
        public const double NoticesHalf = 0.33;
        public const double NoticesHeight = 1.45;
        public const double BasketDrop = 0.51;
        public const double BasketReach = 0.24;
        public const double ChandelierDrop = 0.4;
        public const double ChandelierReach = 0.55;
        public const double DomeRadius = 1.5;
        public const double DomeReach = 1.92;

        /// <summary>A public room's picture is the cabins' drawn this much larger, its middle this high.</summary>
        public const float PictureScale = 2f;
        public const double PictureHeight = 1.45;

        /// <summary>The Godot game's pitches: the first-class saloon's pilasters, the others', the public rooms' pilasters, sconces, mirrors and baskets.</summary>
        public const double FirstPitch = 3.0;
        public const double PlainPitch = 4.0;
        public const double PilasterPitch = 2.5;
        public const double SconcePitch = 3.0;
        public const double MirrorPitch = 2.5;
        public const double BasketPitch = 3.0;

        /// <summary>A sideboard stands on an inside wall this long at least; a bookcase's bay is this wide at most.</summary>
        public const double SideboardRun = 3.0;
        public const double Bay = 1.3;

        /// <summary>How far round what hangs from a deckhead a stair keeps it off, and how far past a basket a body on a table reaches.</summary>
        public const double Beside = 0.5;
        public const double BodyReach = 0.4;

        /// <summary>How far out from a wall what stands there leaves no room for a fitting; how far either side of a pane's middle beyond its half width a fitting keeps clear of it.</summary>
        public const double FittingOut = 0.15;
        public const double GlassClear = 0.15;

        /// <summary>How far before a wall a body's height must stand open for a fitting on it to be seen: none behind a screen of her data a step in front of it.</summary>
        public const double Screened = 1.2;

        /// <summary>One part set down: which, where, the room it dresses; whether it hangs wholly over a head's height.</summary>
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

        public static void Dress(Fittings fittings)
        {
            if (!Has(fittings.Kit))
            {
                return;
            }

            foreach (Placed placed in Placements(fittings.Layout, fittings.Inside, fittings.Leaves, fittings.LeavesAt))
            {
                Vec2 middle = placed.Room.Area.GetCenter();
                bool inside = fittings.Inside(Axes.Point(middle.X, placed.Room.FloorHeight + 1.0, middle.Y));
                Finish? painted = null;
                if (placed.Part == Capital && placed.Room.Name.ToLowerInvariant().Contains("dining"))
                {
                    painted = Finish.Brass;
                }
                else if ((placed.Part == Base || placed.Part == Shaft || placed.Part == Capital) && StyleOf(placed.Room) == Style.Smoking)
                {
                    painted = Finish.Wood;
                }

                fittings.Add(placed.Part, placed.Place, inside, null, painted);
            }
        }

        /// <summary>What a public room is dressed as: the first of Styles its name holds.</summary>
        public static Style StyleOf(ShipRoom room)
        {
            string named = room.Name.ToLowerInvariant();
            foreach ((string word, Style style) in Styles)
            {
                if (named.Contains(word))
                {
                    return style;
                }
            }

            return Style.Saloon;
        }

        /// <summary>Every part her dining saloons, public rooms and landings are dressed in, each with its place; a door's leaves lie open over the rectangles given, at their sills.</summary>
        public static List<Placed> Placements(ShipLayout layout, Func<Vector3, bool>? indoors, IList<Rect2>? leaves = null, IList<double>? leavesAt = null)
        {
            Dresser dresser = new Dresser(layout, indoors, leaves, leavesAt);
            dresser.Dress();
            return dresser.Placed;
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
            private readonly Dictionary<ShipRoom, List<CabinFittings.Pane>> _glass = new Dictionary<ShipRoom, List<CabinFittings.Pane>>();
            private ShipRoom? _galley;
            private LampPlaces.Overhead? _over;

            /// <summary>Her platforms and blockers indexed for placing her lamps, once first asked (LampPlaces.Overhead).</summary>
            private LampPlaces.Overhead LampIndex => _over ??= new LampPlaces.Overhead(_layout);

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
                    any = any || kind == RoomKind.Dining || kind == RoomKind.Public || kind == RoomKind.Staircase;
                }

                if (!any)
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

                foreach (ShipRoom room in _layout.Rooms)
                {
                    if (room.Name.ToLowerInvariant().Contains("galley") && (_galley == null || room.Area.Size.X * room.Area.Size.Y > _galley.Area.Size.X * _galley.Area.Size.Y))
                    {
                        _galley = room;
                    }
                }

                for (int index = 0; index < kinds.Length; index++)
                {
                    ShipRoom room = _layout.Rooms[index];
                    List<CabinFittings.Pane> glass = _glass.TryGetValue(room, out List<CabinFittings.Pane>? found) ? found : new List<CabinFittings.Pane>();
                    if (kinds[index] == RoomKind.Dining)
                    {
                        Dining(room, glass);
                    }
                    else if (kinds[index] == RoomKind.Public || kinds[index] == RoomKind.Staircase)
                    {
                        Public(room, glass);
                    }
                }
            }

            /// <summary>A dining saloon (LinerDining.build): the first-class one grand, the others plain.</summary>
            private void Dining(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                bool first = room.Name.ToLowerInvariant().Contains("first");
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    List<double> posts = Pilasters(wall, first ? FirstPitch : PlainPitch, first);
                    if (posts.Count < 2)
                    {
                        continue;
                    }

                    foreach (double along in posts)
                    {
                        Pilaster(wall, along, glass, first);
                    }

                    if (!first)
                    {
                        continue;
                    }

                    foreach (double along in Bays(posts))
                    {
                        WallPart(Sconce, wall, along, SconceHeight, SconceHalf, SconceHalf, SconceHeight - 0.12, SconceHeight + 0.17, glass);
                    }

                    if (wall.Length >= SideboardRun && !OutdoorsBeyond(wall))
                    {
                        WallPart(Sideboard, wall, wall.Middle, 0.0, SideboardHalf, SideboardHalf, 0.0, SideboardTop, glass);
                    }
                }

                if (first)
                {
                    Chandeliers(room);
                    return;
                }

                // The plain saloon's own: a hatch nearest the galley, a clock forward, fire buckets on a side.
                RoomWalls.Wall? nearest = null;
                RoomWalls.Wall? forward = null;
                RoomWalls.Wall? side = null;
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    if (wall.Length < (HatchHalf + PilasterHalf) * 2.0)
                    {
                        continue;
                    }

                    if (_galley != null && !OutdoorsBeyond(wall) && (nearest == null || FromGalley(wall) < FromGalley(nearest)))
                    {
                        nearest = wall;
                    }

                    if (wall.Side == 1 && (forward == null || wall.Length > forward.Length))
                    {
                        forward = wall;
                    }

                    if (wall.AlongX && (side == null || wall.Length > side.Length))
                    {
                        side = wall;
                    }
                }

                if (nearest != null)
                {
                    WallPart(Hatch, nearest, BayByMiddle(nearest), HatchHeight, HatchHalf, HatchHalf, HatchHeight - 0.5, HatchHeight + 0.47, glass);
                }

                if (forward != null)
                {
                    WallPart(Clock, forward, BayByMiddle(forward), 2.05, ClockRadius, ClockRadius, 1.85, 2.25, glass);
                }

                if (side != null)
                {
                    HangBuckets(side, BayByMiddle(side), glass);
                }
            }

            /// <summary>A public room or a landing, by its style (LinerPublic.build).</summary>
            private void Public(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                Style style = StyleOf(room);
                List<RoomWalls.Wall> around = _walls.Of(room);
                switch (style)
                {
                    case Style.Landing:
                    case Style.Entrance:
                        PanelledClock(room, glass);
                        if (style == Style.Landing)
                        {
                            bool domed = room.Name.ToLowerInvariant().Contains("boat deck") && HangDome(room);
                            Chandeliers(room, domed);
                        }

                        break;
                    case Style.Smoking:
                        foreach (RoomWalls.Wall wall in around)
                        {
                            List<double> posts = new List<double>();
                            foreach (double along in Spots(wall, PilasterPitch, PilasterHalf, 0.05))
                            {
                                if (Pilaster(wall, along, glass, true))
                                {
                                    posts.Add(along);
                                }
                            }

                            if (!OutdoorsBeyond(wall))
                            {
                                for (int index = 0; index + 1 < posts.Count; index++)
                                {
                                    if (posts[index + 1] - posts[index] <= PilasterPitch * 1.01)
                                    {
                                        WallPart(CabinFittings.Picture, wall, (posts[index] + posts[index + 1]) * 0.5, PictureHeight, 0.3, 0.3, 1.2, 1.7, glass, PictureScale);
                                    }
                                }
                            }

                            Sconces(wall, SconcePitch, posts, PilasterHalf + 0.25, glass);
                        }

                        break;
                    case Style.Lounge:
                    case Style.Restaurant:
                        foreach (RoomWalls.Wall wall in around)
                        {
                            List<double> mirrors = new List<double>();
                            foreach (double along in Spots(wall, MirrorPitch, MirrorHalf + 0.04, 0.3))
                            {
                                if (WallPart(Mirror, wall, along, MirrorHeight, MirrorHalf, MirrorHalf, 0.85, MirrorTop, glass))
                                {
                                    mirrors.Add(along);
                                }
                            }

                            Sconces(wall, MirrorPitch * 0.5, mirrors, MirrorHalf + 0.3, glass);
                        }

                        if (style == Style.Lounge)
                        {
                            Chandeliers(room);
                        }

                        break;
                    case Style.Reading:
                        Reading(room, glass);
                        break;
                    case Style.Cafe:
                        Baskets(room);
                        break;
                    case Style.Reception:
                        foreach (RoomWalls.Wall wall in around)
                        {
                            foreach (double along in Spots(wall, PilasterPitch, PilasterHalf, 0.05))
                            {
                                Pilaster(wall, along, glass, true);
                            }

                            if (wall.Side == 3)
                            {
                                WallPart(Mirror, wall, wall.Middle, MirrorHeight, MirrorHalf, MirrorHalf, 0.85, MirrorTop, glass);
                            }
                        }

                        break;
                    case Style.Third:
                        Third(room, glass);
                        break;
                }
            }

            /// <summary>The reading and writing room: bookcases on its inside walls, either side of a clock in the middle of the longest.</summary>
            private void Reading(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                List<RoomWalls.Wall> inside = new List<RoomWalls.Wall>();
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    if (!OutdoorsBeyond(wall) && !Glazed(wall, glass))
                    {
                        inside.Add(wall);
                    }
                }

                RoomWalls.Wall? longest = null;
                foreach (RoomWalls.Wall wall in inside)
                {
                    longest = longest == null || wall.Length > longest.Length ? wall : longest;
                }

                foreach (RoomWalls.Wall wall in inside)
                {
                    if (wall == longest && WallPart(Clock, wall, wall.Middle, 1.6, ClockRadius, ClockRadius, 1.4, 1.8, glass))
                    {
                        Bookcases(wall, wall.From + 0.2, wall.Middle - 0.4, glass);
                        Bookcases(wall, wall.Middle + 0.4, wall.To - 0.2, glass);
                    }
                    else
                    {
                        Bookcases(wall, wall.From + 0.2, wall.To - 0.2, glass);
                    }
                }
            }

            /// <summary>Third class's rooms: a notice board and a clock on the longest clear wall, fire buckets on the next.</summary>
            private void Third(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                List<RoomWalls.Wall> clear = new List<RoomWalls.Wall>();
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    if (wall.Length >= 2.0)
                    {
                        clear.Add(wall);
                    }
                }

                clear.Sort((a, b) => b.Length.CompareTo(a.Length));
                bool boarded = false;
                foreach (RoomWalls.Wall wall in clear)
                {
                    foreach (double along in Spots(wall, 1.6, 0.6, 1.2))
                    {
                        if (WallPart(Notices, wall, along, NoticesHeight, NoticesHalf, NoticesHalf, 1.15, 1.75, glass))
                        {
                            WallPart(Clock, wall, along, 2.05, ClockRadius, ClockRadius, 1.85, 2.25, glass);
                            boarded = true;
                            break;
                        }
                    }

                    if (boarded)
                    {
                        clear.Remove(wall);
                        break;
                    }
                }

                if (clear.Count > 0)
                {
                    HangBuckets(clear[0], clear[0].Middle, glass);
                }
            }

            /// <summary>
            /// The carved clock panel on a landing's or an entrance's wall: its longest forward
            /// wall, else its longest, whose middle has room for it clear of glass, stairs and doors.
            /// </summary>
            private void PanelledClock(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                List<RoomWalls.Wall> walls = new List<RoomWalls.Wall>(_walls.Of(room));
                walls.Sort((a, b) => Score(b).CompareTo(Score(a)));
                foreach (RoomWalls.Wall wall in walls)
                {
                    if (wall.Length >= 2.0 && HeadOver(wall, wall.Middle) >= PanelTop + 0.02
                        && WallPart(PublicFittings.ClockPanel, wall, wall.Middle, 0.0, PanelHalf, PanelHalf, 0.0, PanelTop, glass))
                    {
                        return;
                    }
                }
            }

            private static double Score(RoomWalls.Wall wall)
            {
                return wall.Length + (wall.Side == 1 ? 100.0 : 0.0);
            }

            /// <summary>A chandelier round each lamp hung from her deckhead in a room (LampPlaces), over a head's height and clear of her stairs; none within the dome.</summary>
            private void Chandeliers(ShipRoom room, bool domed = false)
            {
                double floor = room.FloorHeight;
                foreach (LampPlaces.Hung hung in LampPlaces.All(_layout, room, null, LampIndex))
                {
                    if (!hung.Fitted || hung.Out.Y > -0.9)
                    {
                        continue;
                    }

                    Vec3 mount = hung.Mount;
                    Vec2 at = new Vec2(mount.X, mount.Z);
                    if (mount.Y - ChandelierDrop < floor + RoomWalls.Headroom
                        || (domed && (at - room.Area.GetCenter()).Length() < DomeReach + ChandelierReach)
                        || _walls.OverARamp(new Rect2(at, Vec2.Zero).Grow(ChandelierReach + Beside), floor - 0.01, mount.Y))
                    {
                        continue;
                    }

                    Put(Chandelier, room, mount, new Vec2(1.0, 0.0), new Vec2(0.0, -1.0), Vector3.one, true);
                }
            }

            /// <summary>The boat-deck landing's glass dome over its middle, where the room is broad enough and high enough for it.</summary>
            private bool HangDome(ShipRoom room)
            {
                Vec2 middle = room.Area.GetCenter();
                if (Math.Min(room.Area.Size.X, room.Area.Size.Y) < DomeReach * 2.0)
                {
                    return false;
                }

                double top = Deckhead(room, middle);
                if (double.IsNaN(top) || top - 0.1 < room.FloorHeight + RoomWalls.Headroom + 0.1
                    || _walls.OverARamp(new Rect2(middle, Vec2.Zero).Grow(DomeReach), room.FloorHeight + 0.3, top))
                {
                    return false;
                }

                Put(Dome, room, new Vec3(middle.X, top, middle.Y), new Vec2(1.0, 0.0), new Vec2(0.0, -1.0), Vector3.one, true);
                return true;
            }

            /// <summary>The café's baskets of green from its deckhead, BasketPitch apart, none by a lamp and each over the head of a body standing under it — on the floor or on its furniture.</summary>
            private void Baskets(ShipRoom room)
            {
                Rect2 area = room.Area.Grow(-1.0);
                if (area.Size.X <= 0.0 || area.Size.Y <= 0.0)
                {
                    return;
                }

                List<Vec2> lamps = new List<Vec2>();
                foreach (LampPlaces.Hung hung in LampPlaces.All(_layout, room, null, LampIndex))
                {
                    lamps.Add(new Vec2(hung.Mount.X, hung.Mount.Z));
                }

                int across = Math.Max(1, (int)Math.Round(area.Size.X / BasketPitch));
                int down = Math.Max(1, (int)Math.Round(area.Size.Y / BasketPitch));
                for (int i = 0; i < across; i++)
                {
                    for (int j = 0; j < down; j++)
                    {
                        Vec2 at = area.Position + new Vec2(area.Size.X * (i + 0.5) / across, area.Size.Y * (j + 0.5) / down);
                        bool byLamp = false;
                        foreach (Vec2 lamp in lamps)
                        {
                            byLamp = byLamp || (lamp - at).Length() < 1.0;
                        }

                        double hook = Deckhead(room, at);
                        if (byLamp || double.IsNaN(hook))
                        {
                            continue;
                        }

                        double stood = room.FloorHeight;
                        Rect2 under = new Rect2(at, Vec2.Zero).Grow(BasketReach + BodyReach);
                        foreach (ShipBlocker piece in _walls.Near(under))
                        {
                            if (!RoomWalls.IsWall(piece) && piece.Top < room.FloorHeight + 1.5 && piece.Top > room.FloorHeight + RoomWalls.Sliver)
                            {
                                stood = Math.Max(stood, piece.Top);
                            }
                        }

                        if (hook - BasketDrop < stood + RoomWalls.Headroom + 0.05
                            || _walls.OverARamp(under.Grow(Beside), room.FloorHeight - 0.01, hook))
                        {
                            continue;
                        }

                        Put(Basket, room, new Vec3(at.X, hook, at.Y), new Vec2(1.0, 0.0), new Vec2(0.0, -1.0), Vector3.one, true);
                    }
                }
            }

            /// <summary>Bookcases on a wall from one point along it to another, bays no wider than Bay, each where nothing stands before it and its deckhead leaves it room.</summary>
            private void Bookcases(RoomWalls.Wall wall, double a, double b, List<CabinFittings.Pane> glass)
            {
                if (b - a < 0.6)
                {
                    return;
                }

                int bays = Math.Max(1, (int)Math.Ceiling((b - a) / Bay));
                double width = (b - a) / bays;
                for (int bay = 0; bay < bays; bay++)
                {
                    double middle = a + (width * (bay + 0.5));
                    if (HeadOver(wall, middle) >= BookcaseTop + 0.02)
                    {
                        WallPart(Bookcase, wall, middle, 0.0, width * 0.5, width * 0.5, 0.0, BookcaseTop, glass, 1f, new Vector3((float)(width / BayWidth), 1f, 1f));
                    }
                }
            }

            /// <summary>A sconce on every pitch of a wall, further than keep from each of beside.</summary>
            private void Sconces(RoomWalls.Wall wall, double pitch, List<double> beside, double keep, List<CabinFittings.Pane> glass)
            {
                foreach (double along in Spots(wall, pitch, SconceHalf, 0.25))
                {
                    bool near = false;
                    foreach (double other in beside)
                    {
                        near = near || Math.Abs(other - along) < keep;
                    }

                    if (!near)
                    {
                        WallPart(Sconce, wall, along, SconceHeight, SconceHalf, SconceHalf, SconceHeight - 0.12, SconceHeight + 0.17, glass);
                    }
                }
            }

            /// <summary>Fire buckets on their shelf over a head's height on a wall at a point along it, where the deckhead leaves room and nothing a body may stand on is under them.</summary>
            private void HangBuckets(RoomWalls.Wall wall, double along, List<CabinFittings.Pane> glass)
            {
                if (HeadOver(wall, along) < RoomWalls.Headroom + BucketsHigh)
                {
                    return;
                }

                Rect2 under = wall.Rect(along - BucketsHalf, along + BucketsHalf, 0.0, 0.3).Grow(BodyReach);
                foreach (ShipBlocker blocker in _walls.Near(under))
                {
                    double above = blocker.Top - wall.Floor;
                    if (above > 0.1 && above < 1.0 && blocker.Area.Intersects(under))
                    {
                        return;
                    }
                }

                WallPart(Buckets, wall, along, RoomWalls.Headroom - BucketsFoot, BucketsHalf, BucketsHalf, RoomWalls.Headroom, RoomWalls.Headroom + BucketsHigh, glass);
            }

            /// <summary>A pilaster on a wall at a point along it, from its floor to its deckhead: its base, its shaft and its capital where told — none where nothing roofs it.</summary>
            private bool Pilaster(RoomWalls.Wall wall, double along, List<CabinFittings.Pane> glass, bool capital)
            {
                double head = HeadOver(wall, along);
                if (double.IsNaN(head) || head < RoomWalls.Headroom + CapitalHeight
                    || !Clear(wall, along - PilasterHalf, along + PilasterHalf, 0.0, head - 0.05, glass))
                {
                    return false;
                }

                double top = capital ? head - CapitalHeight : head;
                Put(Base, wall.Room, wall.At(along, 0.0), wall.Right, wall.Normal, Vector3.one, false);
                Put(Shaft, wall.Room, wall.At(along, BaseHeight), wall.Right, wall.Normal, new Vector3(1f, 1f, (float)(top - BaseHeight)), false);
                if (capital)
                {
                    Put(Capital, wall.Room, wall.At(along, head), wall.Right, wall.Normal, Vector3.one, false);
                }

                return true;
            }

            /// <summary>A part flat on a wall, its pivot so far along it and so high, reaching so far either side and from low to high over its floor: set down only where nothing stands before it.</summary>
            private bool WallPart(
                string part, RoomWalls.Wall wall, double along, double height, double before, double after, double low, double high,
                List<CabinFittings.Pane> glass, float size = 1f, Vector3? scale = null)
            {
                double a = along - Math.Max(before, after);
                double b = along + Math.Max(before, after);
                if (a < wall.From - 0.001 || b > wall.To + 0.001 || !Clear(wall, a, b, low, high, glass))
                {
                    return false;
                }

                Put(part, wall.Room, wall.At(along, height), wall.Right, wall.Normal, scale ?? Vector3.one * size, low >= RoomWalls.Headroom - 0.001);
                return true;
            }

            /// <summary>Whether nothing stands before a stretch of a wall from one height over its floor to another — no blocker, no stair, no door's leaf — and no pane is within reach of it.</summary>
            private bool Clear(RoomWalls.Wall wall, double a, double b, double low, double high, List<CabinFittings.Pane> glass)
            {
                foreach (CabinFittings.Pane pane in glass)
                {
                    double reach = (pane.Wide * 0.5) + GlassClear;
                    if (pane.Side == wall.Side && b > pane.Along - reach && a < pane.Along + reach
                        && pane.Centre.Y - (pane.High * 0.5) - GlassClear < wall.Floor + high && pane.Centre.Y + (pane.High * 0.5) + GlassClear > wall.Floor + low)
                    {
                        return false;
                    }
                }

                Rect2 strip = wall.Rect(a, b, 0.0, FittingOut);
                if (!_walls.Clear(strip, wall.Floor + low, wall.Floor + Math.Max(high, low + 0.1))
                    || _walls.OverARamp(wall.Rect(a, b, 0.0, Beside), wall.Floor - 0.01, wall.Floor + 2.5)
                    || !_walls.Clear(wall.Rect(a, b, FittingOut, Screened), wall.Floor + 1.2, wall.Floor + 1.8))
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

            /// <summary>Whether a pane stands in a wall.</summary>
            private static bool Glazed(RoomWalls.Wall wall, List<CabinFittings.Pane> glass)
            {
                foreach (CabinFittings.Pane pane in glass)
                {
                    if (pane.Side == wall.Side && pane.Along >= wall.From - 0.3 && pane.Along <= wall.To + 0.3)
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>Where along a wall pieces so wide either side stand, pitch apart and centred on it, clear of its ends by end (LinerPublic._spots, but for what stands before them, which the piece's own check reads).</summary>
            private static List<double> Spots(RoomWalls.Wall wall, double pitch, double half, double end)
            {
                List<double> found = new List<double>();
                double length = wall.Length - ((half + end) * 2.0);
                if (length < 0.0)
                {
                    return found;
                }

                int count = (int)Math.Floor(length / pitch) + 1;
                for (int index = 0; index < count; index++)
                {
                    found.Add(wall.Middle + ((index - ((count - 1) * 0.5)) * pitch));
                }

                return found;
            }

            /// <summary>Where along a wall its pilasters stand from end to end about pitch apart — an odd number of bays between them when told, so a bay is in its middle (LinerDining.pilasters).</summary>
            private static List<double> Pilasters(RoomWalls.Wall wall, double pitch, bool odd)
            {
                List<double> found = new List<double>();
                double from = wall.From + PilasterHalf;
                double span = wall.Length - (PilasterHalf * 2.0);
                if (span <= 0.0)
                {
                    return found;
                }

                int count = Math.Max(1, (int)Math.Round(span / pitch));
                if (odd && count % 2 == 0)
                {
                    count += span / pitch > count ? 1 : -1;
                }

                for (int index = 0; index <= count; index++)
                {
                    found.Add(from + (span * index / count));
                }

                return found;
            }

            private static List<double> Bays(List<double> posts)
            {
                List<double> found = new List<double>();
                for (int index = 0; index + 1 < posts.Count; index++)
                {
                    found.Add((posts[index] + posts[index + 1]) * 0.5);
                }

                return found;
            }

            /// <summary>The middle of the bay between a wall's plain pilasters nearest its middle.</summary>
            private static double BayByMiddle(RoomWalls.Wall wall)
            {
                double best = wall.Middle;
                double gap = double.PositiveInfinity;
                foreach (double along in Bays(Pilasters(wall, PlainPitch, false)))
                {
                    if (Math.Abs(along - wall.Middle) < gap)
                    {
                        gap = Math.Abs(along - wall.Middle);
                        best = along;
                    }
                }

                return best;
            }

            private double FromGalley(RoomWalls.Wall wall)
            {
                return (wall.OnPlan(wall.Middle, 0.0) - _galley!.Area.GetCenter()).Length();
            }

            /// <summary>The underside of the deck over a point of a room, or NaN where none roofs it.</summary>
            private double Deckhead(ShipRoom room, Vec2 at)
            {
                double ceiling = _walls.Ceiling(room, at.X, at.Y);
                if (Math.Abs(ceiling - (room.FloorHeight + RoomWalls.OpenRoom)) < 1e-6)
                {
                    return double.NaN;
                }

                return ceiling - ShipDrawing.DeckThickness;
            }

            /// <summary>How high over its floor a room is roofed a step in from a wall at a point along it; NaN where nothing roofs it.</summary>
            private double HeadOver(RoomWalls.Wall wall, double along)
            {
                Vec2 inside = wall.OnPlan(along, wall.Half + 0.3);
                return Deckhead(wall.Room, inside) - wall.Floor;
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
            private void Put(string part, ShipRoom room, Vec3 at, Vec2 across, Vec2 front, Vector3 scale, bool overhead)
            {
                Matrix4x4 place = Fittings.Stand(Axes.Point(at), Way(across), Way(front), Vector3.up, scale);
                Placed.Add(new Placed { Part = part, Place = place, Room = room, Overhead = overhead });
            }

            private static Vector3 Way(Vec2 way)
            {
                return Axes.Point(new Vec3(way.X, 0.0, way.Y));
            }
        }
    }
}
