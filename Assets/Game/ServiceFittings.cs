using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A liner's baths, her squash court, her rooms of service and any ship's wheelhouse
    /// dressed (the Godot game's LinerBath, LinerSquash, LinerService and HelmDressing), in the
    /// models of tools/models/service.py and the wall clock, notice board, fire buckets and
    /// mirror of tools/models/public.py, from her data alone. Their tile and plaster are their
    /// lining (RoomLining); on it:
    ///
    /// the swimming bath its pool — the box on its floor broad both ways — drawn as what it is,
    /// tiled sides under a rim round blue-tiled water, the brass handles of its steps over its
    /// after end, a blue course of tile round its walls and a clock; the Turkish bath a dado of
    /// blue tile in green borders, arched niches on its inside walls, a green frieze under its
    /// deckhead and a brass lantern round each lamp; the squash court its red lines — the tin,
    /// the service line and the out line across its front wall, the out line falling along its
    /// sides to the back wall's where the gallery roofs it — and the gallery's mahogany front; a
    /// galley a blue course of tile, racks of pans over a head's height, a dresser of plates and
    /// fire buckets; a gymnasium wall bars between its windows, a tall mirror, a notice board, a
    /// plaque and a clock; an office pigeonholes, a notice board and a clock, and a post office
    /// mail sacks on hooks; a wheelhouse the wheel on its telemotor between the binnacle and the
    /// telegraph on its forward wall under a clock, voice pipes beside it, and a chart over its
    /// case on its after wall.
    ///
    /// Under a head's height everything stands flat on a wall, on a stretch of it with nothing
    /// before it — no box, no stair, no pane, no door's leaf —, but the pool, in its own box;
    /// what hangs from a deckhead or along a wall overhead hangs over a head's height. Drawn
    /// only (D6).
    /// </summary>
    public static class ServiceFittings
    {
        public const string PoolSide = "pool_side";
        public const string PoolRim = "pool_rim";
        public const string PoolWater = "pool_water";
        public const string PoolLadder = "pool_ladder";
        public const string Course = "tile_course";
        public const string Dado = "moorish_dado";
        public const string Niche = "niche";
        public const string Frieze = "frieze";
        public const string Lantern = "bath_lantern";
        public const string Line = "court_line";
        public const string Fascia = "gallery_fascia";
        public const string PanRack = "pan_rack";
        public const string Dresser = "dresser";
        public const string WallBars = "wall_bars";
        public const string Plaque = "plaque";
        public const string Pigeonholes = "pigeonholes";
        public const string MailSack = "mail_sack";
        public const string Wheel = "wheel_stand";
        public const string ChartCase = "chart_case";
        public const string VoicePipe = "voice_pipe";

        private static readonly string[] Parts =
        {
            PoolSide, PoolRim, PoolWater, PoolLadder, Course, Dado, Niche, Frieze, Lantern, Line, Fascia, PanRack, Dresser, WallBars, Plaque,
            Pigeonholes, MailSack, Wheel, ChartCase, VoicePipe, PublicFittings.Clock, PublicFittings.Notices, PublicFittings.Buckets,
            PublicFittings.Mirror,
        };

        /// <summary>A box on a bath's floor this broad both ways is its pool; its rim's width; how far under its rim its water stands.</summary>
        public const double PoolWidth = 2.0;
        public const double Rim = 0.3;
        public const double WaterDown = 0.035;

        /// <summary>The longest bay of tile, of dado or of frieze along a wall (LinerBath.BAY).</summary>
        public const double Bay = 1.2;

        /// <summary>The Turkish bath's dado's height, its niches' half width and top, how far apart they stand; its frieze's foot and depth.</summary>
        public const double DadoHeight = 1.0;
        public const double NicheHalf = 0.29;
        public const double NicheTop = 1.9;
        public const double NichePitch = 3.6;
        public const double FriezeFoot = 1.95;
        public const double FriezeDepth = 0.32;
        public const double LanternDrop = 0.62;
        public const double LanternReach = 0.22;

        /// <summary>A squash court's lines by the height of their tops (LinerSquash): the tin's, the service line's, the front wall's out line and the back wall's; how broad.</summary>
        public const double Tin = 0.48;
        public const double Service = 1.78;
        public const double FrontOut = 4.57;
        public const double BackOut = 2.13;
        public const double LineBroad = 0.05;
        public const double FasciaDeep = 0.35;

        /// <summary>A galley's rack: how far its pans hang under its bar, its bay; a dresser's half width and its top.</summary>
        public const double RackDrop = 0.34;
        public const double RackBay = 1.5;
        public const double DresserHalf = 0.72;
        public const double DresserTop = 1.8;

        /// <summary>A bay of wall bars, how many at most; a pigeonhole bay's width; a mail sack's spacing and top.</summary>
        public const double BarBay = 0.62;
        public const int BarBays = 4;

        /// <summary>How far wall bars keep off a pane's edge (LinerService._wall_bars' own margin).</summary>
        public const double BarGlass = 0.03;
        public const double HoleBay = 0.98;
        public const double SackSpacing = 0.55;
        public const double SackTop = 0.46;

        /// <summary>The wheel's stand's half width and its top, the chart case's half width and top; a voice pipe's mouth's height.</summary>
        public const double WheelHalf = 0.7;
        public const double WheelTop = 1.42;
        public const double CaseHalf = 0.52;
        public const double CaseTop = 1.76;
        public const double PipeMouth = 1.5;

        /// <summary>What a room of service's name holds when it is an office (LinerService.OFFICES).</summary>
        private static readonly string[] Offices = { "office", "marconi room", "silent room", "chart room", "navigating room" };

        /// <summary>One part set down: which, where, the room it dresses; whether it hangs wholly over a head's height; the box it stands in, if any.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipRoom Room = null!;
            public bool Overhead;
            public ShipBlocker? Blocker;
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

        /// <summary>The boxes drawn as a bath's pool: those ShipDrawing leaves to these models.</summary>
        public static void Drawn(ShipLayout layout, ISet<ShipBlocker> into)
        {
            RoomWalls walls = new RoomWalls(layout);
            RoomKind[] kinds = walls.Kinds;
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                if (kinds[index] == RoomKind.Bath)
                {
                    foreach (ShipBlocker pool in Pools(walls, layout.Rooms[index]))
                    {
                        into.Add(pool);
                    }
                }
            }
        }

        /// <summary>A bath's pools: the boxes on its floor broad both ways.</summary>
        public static List<ShipBlocker> Pools(RoomWalls walls, ShipRoom room)
        {
            List<ShipBlocker> found = new List<ShipBlocker>();
            foreach (ShipBlocker box in walls.BoxesAt(room, 0.0))
            {
                if (Math.Min(box.Area.Size.X, box.Area.Size.Y) >= PoolWidth && box.Top - box.Bottom < 2.0)
                {
                    found.Add(box);
                }
            }

            return found;
        }

        /// <summary>Whether a room of service is an office, by its name.</summary>
        public static bool IsOffice(ShipRoom room)
        {
            string named = room.Name.ToLowerInvariant().Replace("officer", string.Empty);
            foreach (string word in Offices)
            {
                if (named.Contains(word))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Every part these rooms are dressed in, each with its place; a door's leaves lie open over the rectangles given, at their sills.</summary>
        public static List<Placed> Placements(ShipLayout layout, Func<Vector3, bool>? indoors, IList<Rect2>? leaves = null, IList<double>? leavesAt = null)
        {
            Work work = new Work(layout, indoors, leaves, leavesAt);
            work.Dress();
            return work.Placed;
        }

        /// <summary>The work of dressing one layout's rooms: what it reads once, and what it has set down.</summary>
        private sealed class Work
        {
            public readonly List<Placed> Placed = new List<Placed>();
            private readonly ShipLayout _layout;
            private readonly Func<Vector3, bool>? _indoors;
            private readonly IList<Rect2>? _leaves;
            private readonly IList<double>? _leavesAt;
            private readonly RoomWalls _walls;

            /// <summary>No panes: the wheel stands before its forward windows, as a helmsman does (HelmDressing).</summary>
            private static readonly List<CabinFittings.Pane> NoGlass = new List<CabinFittings.Pane>();
            private readonly Dictionary<ShipRoom, List<CabinFittings.Pane>> _glass = new Dictionary<ShipRoom, List<CabinFittings.Pane>>();
            private LampPlaces.Overhead? _over;

            /// <summary>Her platforms and blockers indexed for placing her lamps, once first asked (LampPlaces.Overhead).</summary>
            private LampPlaces.Overhead LampIndex => _over ??= new LampPlaces.Overhead(_layout);

            public Work(ShipLayout layout, Func<Vector3, bool>? indoors, IList<Rect2>? leaves, IList<double>? leavesAt)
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
                    any = any || kind == RoomKind.Bath || kind == RoomKind.Squash || kind == RoomKind.Service || kind == RoomKind.Helm;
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

                for (int index = 0; index < kinds.Length; index++)
                {
                    ShipRoom room = _layout.Rooms[index];
                    string named = room.Name.ToLowerInvariant();
                    List<CabinFittings.Pane> glass = _glass.TryGetValue(room, out List<CabinFittings.Pane>? found) ? found : new List<CabinFittings.Pane>();
                    switch (kinds[index])
                    {
                        case RoomKind.Bath:
                            if (named.Contains("turkish"))
                            {
                                Turkish(room, glass);
                            }
                            else if (named.Contains("swimming"))
                            {
                                Swimming(room, glass);
                            }

                            break;
                        case RoomKind.Squash:
                            if (!named.Contains("gallery"))
                            {
                                Squash(room);
                            }

                            break;
                        case RoomKind.Service:
                            if (named.Contains("galley"))
                            {
                                Galley(room, glass);
                            }
                            else if (named.Contains("gymnasium"))
                            {
                                Gymnasium(room, glass);
                            }
                            else if (IsOffice(room))
                            {
                                Office(room, glass, named.Contains("post"));
                            }

                            break;
                        case RoomKind.Helm:
                            Helm(room, glass);
                            break;
                    }
                }
            }

            /// <summary>The swimming bath: its pools, a blue course of tile round its walls and a clock on its longest wall clear at its middle.</summary>
            private void Swimming(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                foreach (ShipBlocker pool in Pools(_walls, room))
                {
                    Pool(room, pool);
                }

                RoomWalls.Wall? longest = null;
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    foreach ((double a, double b) in Bays(wall))
                    {
                        if (Clear(wall, a, b, 0.0, 1.3, glass))
                        {
                            Put(Course, room, wall.At((a + b) * 0.5, 0.0), wall.Right, wall.Normal, new Vector3((float)(b - a), 1f, 1f), false);
                        }
                    }

                    if (Clear(wall, wall.Middle - 0.16, wall.Middle + 0.16, 1.85, 2.25, glass) && HeadOver(wall, wall.Middle) > 2.25
                        && (longest == null || wall.Length > longest.Length))
                    {
                        longest = wall;
                    }
                }

                if (longest != null)
                {
                    Put(PublicFittings.Clock, room, longest.At(longest.Middle, 2.05), longest.Right, longest.Normal, Vector3.one, false);
                }
            }

            /// <summary>A pool in its box: its sides, its rim, its water and its steps' handles at its after end, all inside the box.</summary>
            private void Pool(ShipRoom room, ShipBlocker box)
            {
                Rect2 area = box.Area;
                double top = box.Top;
                double height = box.Top - box.Bottom;
                Vec2 middle = area.GetCenter();
                Rect2 inner = area.Grow(-Rim);
                for (int side = 0; side < 4; side++)
                {
                    Vec2 outward = RoomWalls.Outward[side];
                    bool alongX = side % 2 == 0;
                    double length = alongX ? area.Size.X : area.Size.Y;
                    double half = alongX ? area.Size.Y * 0.5 : area.Size.X * 0.5;
                    Vec2 on = middle + (outward * half);
                    Vec2 across = new Vec2(-outward.Y, outward.X);
                    Put(PoolSide, room, new Vec3(on.X, top, on.Y), across, outward, new Vector3((float)length, 1f, (float)height), false, box);

                    // The rim: the long strips the pool's whole length, the short between them.
                    double strip = alongX ? area.Size.X : inner.Size.Y;
                    Vec2 rim = middle + (outward * (half - (Rim * 0.5)));
                    Put(PoolRim, room, new Vec3(rim.X, top, rim.Y), across, outward, new Vector3((float)strip, (float)Rim, 1f), false, box);
                }

                Put(PoolWater, room, new Vec3(middle.X, top - WaterDown, middle.Y), new Vec2(1.0, 0.0), new Vec2(0.0, -1.0),
                    new Vector3((float)inner.Size.X, (float)inner.Size.Y, (float)(height - WaterDown - 0.05)), false, box);
                Vec2 steps = new Vec2(inner.Position.X, middle.Y);
                Put(PoolLadder, room, new Vec3(steps.X, top, steps.Y), new Vec2(0.0, -1.0), new Vec2(1.0, 0.0), Vector3.one, false, box);
            }

            /// <summary>The Turkish bath: a dado and a frieze along every wall a bay at a time, niches on its inside walls, a lantern round each lamp.</summary>
            private void Turkish(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    foreach ((double a, double b) in Bays(wall))
                    {
                        double along = (a + b) * 0.5;
                        if (!Clear(wall, a, b, 0.0, DadoHeight, glass))
                        {
                            continue;
                        }

                        Put(Dado, room, wall.At(along, 0.0), wall.Right, wall.Normal, new Vector3((float)(b - a), 1f, 1f), false);
                        double head = HeadOver(wall, along);
                        double deep = Math.Min(FriezeDepth, head - FriezeFoot);
                        if (deep >= 0.1)
                        {
                            Put(Frieze, room, wall.At(along, FriezeFoot), wall.Right, wall.Normal, new Vector3((float)(b - a), 1f, (float)(deep / FriezeDepth)), true);
                        }
                    }

                    if (OutdoorsBeyond(wall))
                    {
                        continue;
                    }

                    int count = (int)Math.Floor(wall.Length / NichePitch);
                    for (int index = 0; index < count; index++)
                    {
                        double along = wall.From + (wall.Length * (index + 0.5) / count);
                        if (HeadOver(wall, along) > NicheTop && Clear(wall, along - NicheHalf, along + NicheHalf, 0.0, NicheTop, glass))
                        {
                            Put(Niche, room, wall.At(along, 0.0), wall.Right, wall.Normal, Vector3.one, false);
                        }
                    }
                }

                foreach (LampPlaces.Hung hung in LampPlaces.All(_layout, room, null, LampIndex))
                {
                    Vec3 mount = hung.Mount;
                    Vec2 at = new Vec2(mount.X, mount.Z);
                    if (!hung.Fitted || hung.Out.Y > -0.9 || mount.Y - LanternDrop < room.FloorHeight + RoomWalls.Headroom
                        || _walls.OverARamp(new Rect2(at, Vec2.Zero).Grow(LanternReach + PublicFittings.Beside), room.FloorHeight - 0.01, mount.Y))
                    {
                        continue;
                    }

                    Put(Lantern, room, mount, new Vec2(1.0, 0.0), new Vec2(0.0, -1.0), Vector3.one, true);
                }
            }

            /// <summary>
            /// A squash court's lines (LinerSquash.build): across its front wall — the end wall with
            /// the most room over it — the tin, the service line and the out line; the out line
            /// across its back wall; along each side the out line falling from the front wall's to
            /// the back wall's where the gallery roofs the court, and on at the back wall's height;
            /// and the gallery's front over the court.
            /// </summary>
            private void Squash(ShipRoom room)
            {
                List<RoomWalls.Wall> walls = _walls.Of(room);
                RoomWalls.Wall? front = null;
                double most = double.NegativeInfinity;
                foreach (RoomWalls.Wall wall in walls)
                {
                    double over = wall.AlongX ? double.NegativeInfinity : HeadOver(wall, wall.Middle);
                    if (!double.IsNaN(over) && over > most)
                    {
                        front = wall;
                        most = over;
                    }
                }

                if (front == null)
                {
                    return;
                }

                double depth = room.Area.Size.X;
                double play = depth;
                for (double out_ = 0.1; out_ < depth; out_ += 0.05)
                {
                    if (Over(room, front.OnPlan(front.Middle, front.Half + out_)) < FrontOut + LineBroad)
                    {
                        play = out_ - 0.05;
                        break;
                    }
                }

                foreach (RoomWalls.Wall wall in walls)
                {
                    if (wall == front)
                    {
                        foreach (double top in new[] { Tin, Service, FrontOut })
                        {
                            Stripe(wall, wall.From, wall.To, top, top);
                        }
                    }
                    else if (!wall.AlongX)
                    {
                        Stripe(wall, wall.From, wall.To, BackOut, BackOut);
                    }
                    else
                    {
                        // Along a side, by how far from the front wall's face.
                        Vec2 face = front.OnPlan(front.Middle, front.Half);
                        double faceAlong = face.X;
                        double toward = front.Normal.X;
                        double bend = faceAlong + (toward * play);
                        Func<double, double> tops = along => SimMath.Lerp(FrontOut, BackOut, Math.Max(0.0, Math.Min(1.0, (along - faceAlong) * toward / play)));
                        List<double> stops = new List<double> { wall.From, wall.To };
                        if (bend > wall.From && bend < wall.To)
                        {
                            stops.Insert(1, bend);
                        }

                        for (int index = 0; index + 1 < stops.Count; index++)
                        {
                            Stripe(wall, stops[index], stops[index + 1], tops(stops[index]), tops(stops[index + 1]));
                        }
                    }
                }

                if (play < depth - 0.1)
                {
                    Vec2 edge = front.OnPlan(front.Middle, front.Half + play + 0.1);
                    double deck = _walls.Ceiling(room, edge.X, edge.Y);
                    if (deck - FasciaDeep >= room.FloorHeight + RoomWalls.Headroom)
                    {
                        foreach ((double a, double b) in Spans(front.From, front.To))
                        {
                            Vec2 at = front.OnPlan((a + b) * 0.5, front.Half + play);
                            Rect2 spot = new Rect2(at, Vec2.Zero).Grow(0.2);
                            if (_walls.OverARamp(spot, room.FloorHeight + 0.5, deck + 0.1))
                            {
                                continue;
                            }

                            Put(Fascia, room, new Vec3(at.X, deck, at.Y), front.Right, -front.Normal, new Vector3((float)(b - a), 1f, 1f), true);
                        }
                    }
                }
            }

            /// <summary>A red line along a wall from one point to another, its top so high over the floor at each, a bay at a time — none of a bay the deckhead stands too low over.</summary>
            private void Stripe(RoomWalls.Wall wall, double a, double b, double fromTop, double toTop)
            {
                foreach ((double from, double to) in Spans(a, b))
                {
                    double topFrom = SimMath.Lerp(fromTop, toTop, (from - a) / (b - a));
                    double topTo = SimMath.Lerp(fromTop, toTop, (to - a) / (b - a));
                    double need = Math.Max(topFrom, topTo) + LineBroad;
                    if (HeadOver(wall, from) < need || HeadOver(wall, to) < need)
                    {
                        continue;
                    }

                    Vec3 start = wall.At(from, topFrom);
                    Vec3 end = wall.At(to, topTo);
                    Vector3 run = Axes.Point(end) - Axes.Point(start);
                    Matrix4x4 place = Fittings.Stand(Axes.Point(start), run, Way(wall.Normal), Vector3.up, Vector3.one);
                    Placed.Add(new Placed { Part = Line, Place = place, Room = wall.Room, Overhead = false });
                }
            }

            /// <summary>A galley (LinerService._galley): a blue course of tile, racks of pans over every full wall, a dresser on the widest clear stretch of each inside wall, fire buckets on the longest wall.</summary>
            private void Galley(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                List<RoomWalls.Wall> around = _walls.Of(room);
                RoomWalls.Wall? buckets = null;
                foreach (RoomWalls.Wall wall in around)
                {
                    if (wall.Length >= 2.0 && (buckets == null || wall.Length > buckets.Length))
                    {
                        buckets = wall;
                    }
                }

                foreach (RoomWalls.Wall wall in around)
                {
                    foreach ((double a, double b) in Bays(wall))
                    {
                        if (Clear(wall, a, b, 0.0, 1.3, glass))
                        {
                            Put(Course, room, wall.At((a + b) * 0.5, 0.0), wall.Right, wall.Normal, new Vector3((float)(b - a), 1f, 1f), false);
                        }
                    }

                    double start = wall.From + 0.2;
                    if (wall == buckets && HangBuckets(wall, wall.From + 0.55, glass))
                    {
                        start = wall.From + 1.2;
                    }

                    PanRacks(wall, start, wall.To - 0.2);
                    if (!OutdoorsBeyond(wall))
                    {
                        Widest(wall, glass, 0.95, DresserTop, out double from, out double to);
                        double room_ = Math.Min(1.8, to - from - 0.2);
                        if (room_ >= 1.2)
                        {
                            float wide = (float)(room_ / (DresserHalf * 2.0));
                            Put(Dresser, room, wall.At((from + to) * 0.5, 0.0), wall.Right, wall.Normal, new Vector3(wide, 1f, 1f), false);
                        }
                    }
                }
            }

            /// <summary>Racks of pans along a wall from one point to another over a head's height, a bay at a time, none by a stair or where the deckhead leaves no room.</summary>
            private void PanRacks(RoomWalls.Wall wall, double from, double to)
            {
                if (to - from < RackBay * 0.5)
                {
                    return;
                }

                int bays = Math.Max(1, (int)Math.Floor((to - from) / RackBay));
                double bay = (to - from) / bays;
                for (int index = 0; index < bays; index++)
                {
                    double along = from + (bay * (index + 0.5));
                    double bar = Math.Min(RoomWalls.Headroom + 0.4, HeadOver(wall, along) - 0.12);
                    if (double.IsNaN(bar) || bar - RackDrop < RoomWalls.Headroom
                        || _walls.OverARamp(wall.Rect(along - (bay * 0.5), along + (bay * 0.5), 0.0, 0.6), wall.Floor - 0.01, wall.Floor + bar))
                    {
                        continue;
                    }

                    Put(PanRack, wall.Room, wall.At(along, bar), wall.Right, wall.Normal, new Vector3((float)(bay / RackBay), 1f, 1f), true);
                }
            }

            /// <summary>A gymnasium (LinerService._gymnasium): wall bars on the long wall with the most glass, a tall mirror on the other's widest stretch, a notice board, a plaque and a clock on its next.</summary>
            private void Gymnasium(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                int along = room.Area.Size.X >= room.Area.Size.Y ? 0 : 1;
                int[] panes = new int[4];
                foreach (CabinFittings.Pane pane in glass)
                {
                    panes[pane.Side]++;
                }

                int bars = panes[along] >= panes[along + 2] ? along : along + 2;
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    if (wall.Side == bars)
                    {
                        // Bay after bay along each stretch clear of its glass (LinerService._wall_bars), the nearest its middle hung.
                        List<double> spots = new List<double>();
                        double half = BarBay * 0.5;
                        for (double at = wall.From + half; at <= wall.To - half + 1e-9;)
                        {
                            if (HeadOver(wall, at) > 2.36 && Clear(wall, at - half, at + half, 0.0, 2.28, glass, BarGlass))
                            {
                                spots.Add(at);
                                at += BarBay + 0.02;
                            }
                            else
                            {
                                at += 0.05;
                            }
                        }

                        spots.Sort((a, b) => Math.Abs(a - wall.Middle).CompareTo(Math.Abs(b - wall.Middle)));
                        for (int index = 0; index < Math.Min(BarBays, spots.Count); index++)
                        {
                            Put(WallBars, room, wall.At(spots[index], 0.0), wall.Right, wall.Normal, Vector3.one, false);
                        }
                    }
                    else if (wall.Side == (bars + 2) % 4)
                    {
                        Widest(wall, glass, 0.0, 2.2, out double from, out double to);
                        double wide = Math.Min(1.4, to - from - 0.4);
                        double middle = (from + to) * 0.5;
                        if (wide >= 0.6)
                        {
                            Put(PublicFittings.Mirror, room, wall.At(middle, PublicFittings.MirrorHeight), wall.Right, wall.Normal,
                                new Vector3((float)(wide / (PublicFittings.MirrorHalf * 2.0)), 1f, 1f), false);
                        }

                        double left = middle + (wide * 0.5) + 0.3;
                        if (to - left >= 1.6)
                        {
                            double spot = left + 0.4;
                            WallPart(PublicFittings.Notices, wall, spot, PublicFittings.NoticesHeight, PublicFittings.NoticesHalf, 1.15, 1.75, glass);
                            WallPart(PublicFittings.Clock, wall, spot, 2.05, PublicFittings.ClockRadius, 1.85, 2.25, glass);
                            WallPart(Plaque, wall, spot + 0.8, 1.5, 0.2, 1.3, 1.7, glass);
                        }
                    }
                }
            }

            /// <summary>An office (LinerService._office): pigeonholes on each wall's widest clear stretch, a notice board under a clock on its longest; a post office's mail sacks on hooks along its longest wall.</summary>
            private void Office(ShipRoom room, List<CabinFittings.Pane> glass, bool post)
            {
                List<RoomWalls.Wall> around = new List<RoomWalls.Wall>(_walls.Of(room));
                if (around.Count == 0)
                {
                    return;
                }

                around.Sort((a, b) => b.Length.CompareTo(a.Length));
                RoomWalls.Wall? sacks = post ? around[0] : null;
                RoomWalls.Wall board = post && around.Count > 1 ? around[1] : around[0];
                foreach (RoomWalls.Wall wall in around)
                {
                    if (wall == sacks)
                    {
                        MailSacks(wall);
                        continue;
                    }

                    Widest(wall, glass, 0.9, 1.8, out double from, out double to);
                    if (wall == board && to - from >= 2.2
                        && WallPart(PublicFittings.Notices, wall, from + 0.45, PublicFittings.NoticesHeight, PublicFittings.NoticesHalf, 1.15, 1.75, glass))
                    {
                        WallPart(PublicFittings.Clock, wall, from + 0.45, 2.05, PublicFittings.ClockRadius, 1.85, 2.25, glass);
                        from += 0.95;
                    }

                    int bays = (int)Math.Floor(Math.Min(2.4, to - from - 0.1) / HoleBay);
                    double first = ((from + to) * 0.5) - ((bays - 1) * HoleBay * 0.5);
                    for (int index = 0; index < bays; index++)
                    {
                        WallPart(Pigeonholes, wall, first + (index * HoleBay), 0.0, HoleBay * 0.5, 0.9, 1.8, glass);
                    }
                }
            }

            /// <summary>Mail sacks along a wall on their hooks over a head's height, none by a stair or under too low a deckhead.</summary>
            private void MailSacks(RoomWalls.Wall wall)
            {
                int count = (int)Math.Floor((wall.Length - 0.4) / SackSpacing);
                double first = wall.Middle - ((count - 1) * SackSpacing * 0.5);
                for (int index = 0; index < count; index++)
                {
                    double along = first + (index * SackSpacing);
                    if (HeadOver(wall, along) - 0.08 < RoomWalls.Headroom + SackTop
                        || _walls.OverARamp(wall.Rect(along - 0.3, along + 0.3, 0.0, 0.6), wall.Floor - 0.01, wall.Floor + 2.5))
                    {
                        continue;
                    }

                    Put(MailSack, wall.Room, wall.At(along, RoomWalls.Headroom), wall.Right, wall.Normal, Vector3.one, true);
                }
            }

            /// <summary>A wheelhouse (HelmDressing): the wheel at the middle of its forward wall, under its windows if it has them, a clock over it, voice pipes beside it; a chart over its case on its after wall.</summary>
            private void Helm(ShipRoom room, List<CabinFittings.Pane> glass)
            {
                foreach (RoomWalls.Wall wall in _walls.Of(room))
                {
                    if (wall.Side == 1)
                    {
                        // At its middle, else as near it as it stands clear: not over a stair's head.
                        double wheel = double.NaN;
                        for (double off = 0.0; off <= (wall.Length * 0.5) - WheelHalf + 1e-9 && double.IsNaN(wheel); off += 0.05)
                        {
                            foreach (double at in new[] { wall.Middle - off, wall.Middle + off })
                            {
                                if (double.IsNaN(wheel) && WallPart(Wheel, wall, at, 0.0, WheelHalf, 0.0, WheelTop, NoGlass))
                                {
                                    wheel = at;
                                }
                            }
                        }

                        if (double.IsNaN(wheel))
                        {
                            continue;
                        }

                        WallPart(PublicFittings.Clock, wall, wheel, 1.75, PublicFittings.ClockRadius, 1.55, 1.95, glass);
                        foreach (double beside in new[] { wheel - WheelHalf - 0.12, wheel + WheelHalf + 0.12 })
                        {
                            double head = HeadOver(wall, beside);
                            if (!double.IsNaN(head) && head > PipeMouth + 0.2 && Clear(wall, beside - 0.06, beside + 0.06, PipeMouth - 0.1, head - 0.05, glass))
                            {
                                Put(VoicePipe, room, wall.At(beside, PipeMouth), wall.Right, wall.Normal, new Vector3(1f, 1f, (float)(head - PipeMouth)), false);
                            }
                        }
                    }
                    else if (wall.Side == 3)
                    {
                        WallPart(ChartCase, wall, wall.Middle, 0.0, CaseHalf, 0.4, CaseTop, glass);
                    }
                }
            }

            /// <summary>Fire buckets on their shelf over a head's height on a wall at a point along it (PublicFittings' own).</summary>
            private bool HangBuckets(RoomWalls.Wall wall, double along, List<CabinFittings.Pane> glass)
            {
                if (HeadOver(wall, along) < RoomWalls.Headroom + PublicFittings.BucketsHigh)
                {
                    return false;
                }

                return WallPart(
                    PublicFittings.Buckets, wall, along, RoomWalls.Headroom - PublicFittings.BucketsFoot, PublicFittings.BucketsHalf,
                    RoomWalls.Headroom, RoomWalls.Headroom + PublicFittings.BucketsHigh, glass);
            }

            /// <summary>The widest stretch of a wall with nothing before it from one height to another, or (0, 0).</summary>
            private void Widest(RoomWalls.Wall wall, List<CabinFittings.Pane> glass, double low, double high, out double from, out double to)
            {
                from = 0.0;
                to = 0.0;
                double start = double.NaN;
                for (double at = wall.From + 0.1; at <= wall.To - 0.1 + 1e-9; at += 0.1)
                {
                    bool clear = Clear(wall, at - 0.05, at + 0.05, low, high, glass);
                    if (clear && double.IsNaN(start))
                    {
                        start = at - 0.05;
                    }

                    if ((!clear || at + 0.1 > wall.To - 0.1 + 1e-9) && !double.IsNaN(start))
                    {
                        double end = clear ? at + 0.05 : at - 0.05;
                        if (end - start > to - from)
                        {
                            from = start;
                            to = end;
                        }

                        start = double.NaN;
                    }
                }
            }

            /// <summary>A part flat on a wall, its pivot so far along it and so high, reaching half either side and from low to high over its floor: set down only where nothing stands before it.</summary>
            private bool WallPart(string part, RoomWalls.Wall wall, double along, double height, double half, double low, double high, List<CabinFittings.Pane> glass)
            {
                if (along - half < wall.From - 0.001 || along + half > wall.To + 0.001 || !Clear(wall, along - half, along + half, low, high, glass))
                {
                    return false;
                }

                Put(part, wall.Room, wall.At(along, height), wall.Right, wall.Normal, Vector3.one, low >= RoomWalls.Headroom - 0.001);
                return true;
            }

            /// <summary>Whether nothing stands before a stretch of a wall from one height over its floor to another — no blocker, no stair, no door's leaf, no screen a step before it — and no pane is within reach of it.</summary>
            private bool Clear(RoomWalls.Wall wall, double a, double b, double low, double high, List<CabinFittings.Pane> glass, double margin = PublicFittings.GlassClear)
            {
                foreach (CabinFittings.Pane pane in glass)
                {
                    double reach = (pane.Wide * 0.5) + margin;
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

            /// <summary>A wall cut into bays no longer than Bay, end to end.</summary>
            private static List<(double, double)> Bays(RoomWalls.Wall wall)
            {
                return Spans(wall.From, wall.To);
            }

            private static List<(double, double)> Spans(double from, double to)
            {
                List<(double, double)> found = new List<(double, double)>();
                int count = Math.Max(1, (int)Math.Ceiling((to - from) / Bay));
                for (int index = 0; index < count; index++)
                {
                    found.Add((from + ((to - from) * index / count), from + ((to - from) * (index + 1) / count)));
                }

                return found;
            }

            /// <summary>How high a room's deckhead stands over its floor at a point of her plan.</summary>
            private double Over(ShipRoom room, Vec2 at)
            {
                return _walls.Ceiling(room, at.X, at.Y) - room.FloorHeight;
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

                // A deck's underside is its thickness under it; a slab's is its bottom.
                foreach (ShipPlatform deck in _layout.Platforms)
                {
                    if (Math.Abs(deck.Height - ceiling) < 1e-6 && deck.Contains(inside.X, inside.Y))
                    {
                        return ceiling - ShipDrawing.DeckThickness - wall.Floor;
                    }
                }

                return ceiling - wall.Floor;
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
            private void Put(string part, ShipRoom room, Vec3 at, Vec2 across, Vec2 front, Vector3 scale, bool overhead, ShipBlocker? box = null)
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
