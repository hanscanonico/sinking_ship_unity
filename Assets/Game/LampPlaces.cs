using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Where a room's lamp hangs and on what, from her layout alone: under the deckhead over
    /// the room's middle where there is one within reach — an opal globe in a brass gallery
    /// where people live, a caged well-glass fitting everywhere else —, else the caged
    /// fitting on the nearest of the room's walls, else under whatever deckhead there is,
    /// however high. A room with none of them keeps its light where it always was, with no
    /// fitting to show for it. The fitting's sizes are its model's (tools/models/lamps.py).
    /// Ship space, the sim's axes.
    /// </summary>
    public static class LampPlaces
    {
        /// <summary>How far under its base on the deckhead the middle of the globe hangs.</summary>
        public const double GlobeDrop = 0.159;

        /// <summary>How far out of its mounting face the middle of the caged fitting's lamp is.</summary>
        public const double LampOut = 0.115;

        /// <summary>The radius of the opal globe, and of the caged fitting's bulb: what glows.</summary>
        public const double GlobeRadius = 0.085;
        public const double BulbRadius = 0.030;

        /// <summary>A deckhead is one a lamp hangs from when it is at least this far over the floor, and within reach when no further.</summary>
        public const double Headroom = 1.7;
        public const double Reach = 3.2;

        /// <summary>How high over the floor a lamp on a wall is, how much wall it needs to each side of it, and how thick a wall may be.</summary>
        public const double OnWall = 2.0;
        public const double WallClear = 0.12;
        public const double WallThick = 0.5;

        private static readonly double[] Shares = { 0.0, 0.5, -0.5, 0.8, -0.8 };

        /// <summary>Where a lamp of no fitting hangs over its room's floor: ShipLamps' old height.</summary>
        public const double Bare = 2.12;

        public readonly struct Hung
        {
            /// <summary>The middle of what glows: where the light is.</summary>
            public readonly Vec3 Light;

            /// <summary>The middle of the fitting's mounting face, and the way out of it toward the light.</summary>
            public readonly Vec3 Mount;
            public readonly Vec3 Out;

            /// <summary>Whether it is the opal globe, and whether there is a fitting at all.</summary>
            public readonly bool Globe;
            public readonly bool Fitted;

            /// <summary>How many filament lamps it carries — a great room's electrolier more than one —, and how far it must light: 0 for a lamp's own reach (ShipLamps.Reaching).</summary>
            public readonly int Bulbs;
            public readonly double Reach;

            public Hung(Vec3 light, Vec3 mount, Vec3 outward, bool globe, bool fitted, int bulbs = 1, double reach = 0.0)
            {
                Light = light;
                Mount = mount;
                Out = outward;
                Globe = globe;
                Fitted = fitted;
                Bulbs = bulbs;
                Reach = reach;
            }

            /// <summary>The same lamp with so many bulbs, lighting so far.</summary>
            public Hung Carrying(int bulbs, double reach)
            {
                return new Hung(Light, Mount, Out, Globe, Fitted, bulbs, reach);
            }

            /// <summary>The radius of what glows.</summary>
            public double Radius => Globe ? GlobeRadius : BulbRadius;
        }

        /// <summary>
        /// A room is lit by one lamp for every so many metres of it each way, so no corner of
        /// the square each lights is further from it, along the floor, than a lamp lights
        /// (ShipLamps.Range): a cabin or a corridor has the one, a liner's saloon a score. Any
        /// closer and the lamps near the eye outrun the shadows kept for them (ShipLamps.Shadowed).
        /// </summary>
        public const double Spacing = 8.0;

        /// <summary>Where in its square a lamp may hang, as shares of the square from its middle: the middle first.</summary>
        private static readonly Vec2[] Within =
        {
            new Vec2(0.0, 0.0), new Vec2(0.0, 0.3), new Vec2(0.0, -0.3), new Vec2(0.3, 0.0), new Vec2(-0.3, 0.0),
            new Vec2(0.3, 0.3), new Vec2(-0.3, 0.3), new Vec2(0.3, -0.3), new Vec2(-0.3, -0.3),
            new Vec2(0.0, 0.45), new Vec2(0.0, -0.45), new Vec2(0.45, 0.0), new Vec2(-0.45, 0.0),
            new Vec2(0.45, 0.45), new Vec2(-0.45, 0.45), new Vec2(0.45, -0.45), new Vec2(-0.45, -0.45),
        };

        /// <summary>
        /// A great room — a dining saloon, a public room, a saloon, a landing, an engine room or a
        /// stokehold (Great) — is lit as a cabin is: each of its lamps an electrolier of as many
        /// bulbs as give the floor of its square Lighting lumens to the square metre, a cabin's
        /// one lamp over a cabin's floor; and reaching Margin times as far as the far corner of
        /// its square, as HDRP's light falls away to nothing at its range — at a lamp's own
        /// reach a saloon stood near black between its lamps (the Godot game's PendantGrid). A
        /// lamp hung higher than ShipLamps.Height carries as many more again as the square of how
        /// much higher it is, so the floor under a boiler room's deckhead is lit as a cabin's.
        /// Never more than MostBulbs, nor further than ReachMost.
        /// </summary>
        public const double Lighting = 90.0;
        public const int MostBulbs = 16;
        public const double Margin = 1.4;
        public const double ReachMost = 12.0;

        /// <summary>Whether a room of a kind is a great room, lit by electroliers.</summary>
        public static bool Great(RoomKind kind)
        {
            return kind == RoomKind.Dining || kind == RoomKind.Public || kind == RoomKind.Saloon || kind == RoomKind.Staircase
                || kind == RoomKind.Engine || kind == RoomKind.Boiler;
        }

        /// <summary>How many bulbs a great room's lamp carries over a square of its floor so large, hung so high over it.</summary>
        public static int Bulbs(Vec2 square, double drop)
        {
            double over = Math.Max(1.0, drop / ShipLamps.Height);
            double bulbs = square.X * square.Y * Lighting / ShipLamps.Lumens * over * over;
            return Math.Max(1, Math.Min(MostBulbs, (int)Math.Round(bulbs)));
        }

        /// <summary>How far a great room's lamp must light, hung so high over the middle of a square of its floor so large.</summary>
        public static double Reaching(Vec2 square, double drop)
        {
            double far = Math.Sqrt((square.X * square.X * 0.25) + (square.Y * square.Y * 0.25) + (drop * drop));
            return Math.Max(ShipLamps.Range, Math.Min(ReachMost, far * Margin));
        }

        /// <summary>Every lamp of a room of a kind (All), a great room's each an electrolier lighting its square (Great).</summary>
        public static List<Hung> All(ShipLayout layout, ShipRoom room, CellMap? cells, RoomKind kind, Overhead? overhead = null)
        {
            List<Hung> lamps = All(layout, room, cells, overhead);
            if (!Great(kind))
            {
                return lamps;
            }

            Vec2 square = new Vec2(room.Area.Size.X / Along(room.Area.Size.X), room.Area.Size.Y / Along(room.Area.Size.Y));
            for (int index = 0; index < lamps.Count; index++)
            {
                double drop = lamps[index].Light.Y - room.FloorHeight;
                lamps[index] = lamps[index].Carrying(Bulbs(square, drop), Reaching(square, drop));
            }

            return lamps;
        }

        /// <summary>How many lamps a room has along a side of it so long.</summary>
        public static int Along(double length)
        {
            return Math.Max(1, (int)Math.Ceiling(length / Spacing));
        }

        /// <summary>
        /// Every lamp of a room: the one of Of where it needs only one; else one over the middle
        /// of each square of a grid laid over it, under the deckhead there wherever one is within
        /// reach, else under however high a deckhead it has — none where it is open to the
        /// sky —, or the one of Of where no square has a deckhead at all.
        /// </summary>
        public static List<Hung> All(ShipLayout layout, ShipRoom room, CellMap? cells, Overhead? overhead = null)
        {
            int across = Along(room.Area.Size.X);
            int down = Along(room.Area.Size.Y);
            List<Hung> lamps = new List<Hung>();
            if (across * down == 1)
            {
                lamps.Add(Of(layout, room, cells, overhead));
                return lamps;
            }

            double floor = room.FloorHeight;
            for (int i = 0; i < across; i++)
            {
                for (int j = 0; j < down; j++)
                {
                    // The square's middle, else the first of a few points about it under a deckhead
                    // within reach; else under the first deckhead there is, however high (as Of).
                    Vec2 square = new Vec2(room.Area.Size.X / across, room.Area.Size.Y / down);
                    Vec2? high = null;
                    double highest = double.NaN;
                    bool hung = false;
                    foreach (Vec2 share in Within)
                    {
                        Vec2 at = room.Area.Position + new Vec2(square.X * (i + 0.5 + share.X), square.Y * (j + 0.5 + share.Y));
                        double deckhead = Deckhead(layout, at, floor, overhead);
                        if (double.IsNaN(deckhead))
                        {
                            continue;
                        }

                        if (deckhead - floor > Reach)
                        {
                            if (high == null)
                            {
                                high = at;
                                highest = deckhead;
                            }

                            continue;
                        }

                        lamps.Add(Under(at, deckhead, Lived(layout, cells, new Vec3(at.X, floor + Bare, at.Y))));
                        hung = true;
                        break;
                    }

                    if (!hung && high is Vec2 over)
                    {
                        lamps.Add(Under(over, highest, false));
                    }
                }
            }

            if (lamps.Count == 0)
            {
                lamps.Add(Of(layout, room, cells, overhead));
            }

            return lamps;
        }

        private static bool Lived(ShipLayout layout, CellMap? cells, Vec3 point)
        {
            int cell = cells == null ? CellMap.None : cells.CellAt(point);
            return cell != CellMap.None && layout.Structure!.Cells[cell].Kind == FloodCell.CellKind.Accommodation;
        }

        public static Hung Of(ShipLayout layout, ShipRoom room, CellMap? cells, Overhead? overhead = null)
        {
            Vec2 middle = room.Area.GetCenter();
            double floor = room.FloorHeight;
            Vec3 bare = new Vec3(middle.X, floor + Bare, middle.Y);
            int cell = cells == null ? CellMap.None : cells.CellAt(bare);
            bool lived = cell != CellMap.None
                && layout.Structure!.Cells[cell].Kind == FloodCell.CellKind.Accommodation;
            double deckhead = Deckhead(layout, middle, floor, overhead);
            if (!double.IsNaN(deckhead) && deckhead - floor <= Reach)
            {
                return Under(middle, deckhead, lived);
            }

            if (Wall(layout, room, floor + OnWall, out Vec3 mount, out Vec3 outward, overhead))
            {
                return new Hung(mount + (outward * LampOut), mount, outward, false, true);
            }

            return double.IsNaN(deckhead)
                ? new Hung(bare, bare, Vec3.Down, false, false)
                : Under(middle, deckhead, false);
        }

        private static Hung Under(Vec2 middle, double deckhead, bool globe)
        {
            Vec3 mount = new Vec3(middle.X, deckhead, middle.Y);
            double drop = globe ? GlobeDrop : LampOut;
            return new Hung(mount + (Vec3.Down * drop), mount, Vec3.Down, globe, true);
        }

        /// <summary>
        /// A layout's platforms and box blockers indexed over her plane (SpatialIndex), so that
        /// Deckhead and Wall look only at those near a point and not at every one she has: each
        /// handed back in the order a scan of every one meets them, so each answers as that
        /// scan does, to the bit (LampPlacesTests). A Titanic's lamps took 1.7 s of the main
        /// thread scanning her thousand platforms and thirty thousand blockers for each of some
        /// twenty thousand points (#312). Made for one layout, and asked on one thread at a time.
        /// </summary>
        public sealed class Overhead
        {
            /// <summary>How many metres square a cell of the index is: a cabin or two.</summary>
            public const double Cell = 4.0;

            /// <summary>How far past a wall's reach (WallClear) the blockers about a point are asked for: well past what rounding moves a sum by.</summary>
            public const double Slack = 0.01;

            public readonly ShipLayout Layout;
            private readonly SpatialIndex _platforms;
            private readonly SpatialIndex _blockers;

            public Overhead(ShipLayout layout)
            {
                Layout = layout;
                Rect2 bounds = SpatialIndex.BoundsOf(layout);
                _platforms = new SpatialIndex(bounds, Cell);
                _blockers = new SpatialIndex(bounds, Cell);
                for (int at = 0; at < layout.Platforms.Count; at++)
                {
                    _platforms.Insert(at, layout.Platforms[at].Area);
                }

                for (int at = 0; at < layout.Blockers.Count; at++)
                {
                    ShipBlocker blocker = layout.Blockers[at];
                    if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                    {
                        _blockers.Insert(at, blocker.Area);
                    }
                }
            }

            /// <summary>The platforms that may stand over a point, by number, ascending: every one whose area holds it is among them.</summary>
            public List<int> PlatformsOver(Vec2 point)
            {
                return _platforms.Near(new Rect2(point, Vec2.Zero));
            }

            /// <summary>The box blockers that may reach a box, by number, ascending: every one whose area meets it is among them.</summary>
            public List<int> BlockersNear(Rect2 box)
            {
                return _blockers.Near(box);
            }
        }

        /// <summary>
        /// The underside of the lowest deck or roof over a point that leaves headroom over a
        /// floor — a platform's, DeckThickness under its height as it is drawn, or a blocker's
        /// that stands over the point —, or NaN where the point is open to the sky; asked of
        /// those near it alone where her layout is indexed (Overhead).
        /// </summary>
        public static double Deckhead(ShipLayout layout, Vec2 point, double floor, Overhead? overhead = null)
        {
            double lowest = double.NaN;
            List<int>? near = overhead?.PlatformsOver(point);
            int count = near?.Count ?? layout.Platforms.Count;
            for (int at = 0; at < count; at++)
            {
                ShipPlatform platform = layout.Platforms[near != null ? near[at] : at];
                double under = platform.Height - ShipDrawing.DeckThickness;
                if (under >= floor + Headroom && platform.Contains(point.X, point.Y) && !(under >= lowest))
                {
                    lowest = under;
                }
            }

            near = overhead?.BlockersNear(new Rect2(point, Vec2.Zero));
            count = near?.Count ?? layout.Blockers.Count;
            for (int at = 0; at < count; at++)
            {
                ShipBlocker blocker = layout.Blockers[near != null ? near[at] : at];
                if (blocker.Shape == ShipBlocker.BlockerShape.Box
                    && blocker.Bottom >= floor + Headroom
                    && blocker.Area.HasPoint(point)
                    && !(blocker.Bottom >= lowest))
                {
                    lowest = blocker.Bottom;
                }
            }

            return lowest;
        }

        /// <summary>
        /// The nearest of a room's four sides that has a wall where a lamp would hang — a box
        /// blocker standing through that height at the side's middle, with room for the
        /// fitting to each side —: the point on its face toward the room, and the way into
        /// the room.
        /// </summary>
        public static bool Wall(ShipLayout layout, ShipRoom room, double height, out Vec3 mount, out Vec3 outward, Overhead? overhead = null)
        {
            Vec2 middle = room.Area.GetCenter();
            Vec2 half = room.Area.Size * 0.5;
            List<Vec2> ways = new List<Vec2> { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) };
            ways.Sort((a, b) => Away(a, half).CompareTo(Away(b, half)));
            foreach (Vec2 way in ways)
            {
                // The side's middle first, then a quarter and most of the way to each end of it.
                Vec2 runs = new Vec2(Math.Abs(way.Y), Math.Abs(way.X));
                double length = Math.Abs(way.X) > 0.0 ? half.Y : half.X;
                foreach (double share in Shares)
                {
                Vec2 side = middle + (way * Away(way, half)) + (runs * (length * share));
                double about = WallClear + Overhead.Slack;
                List<int>? near = overhead?.BlockersNear(new Rect2(side.X - about, side.Y - about, about * 2.0, about * 2.0));
                int count = near?.Count ?? layout.Blockers.Count;
                for (int at = 0; at < count; at++)
                {
                    ShipBlocker blocker = layout.Blockers[near != null ? near[at] : at];
                    if (blocker.Shape != ShipBlocker.BlockerShape.Box
                        || blocker.Bottom > height - WallClear
                        || blocker.Top < height + WallClear)
                    {
                        continue;
                    }

                    Rect2 area = blocker.Area;
                    bool alongX = way.X == 0.0;
                    double thick = alongX ? area.Size.Y : area.Size.X;
                    double from = alongX ? area.Position.X : area.Position.Y;
                    double to = alongX ? area.End.X : area.End.Y;
                    double along = alongX ? side.X : side.Y;
                    double across = alongX ? side.Y : side.X;
                    double low = alongX ? area.Position.Y : area.Position.X;
                    double high = alongX ? area.End.Y : area.End.X;
                    if (thick > WallThick
                        || along < from + WallClear
                        || along > to - WallClear
                        || across < low - WallClear
                        || across > high + WallClear)
                    {
                        continue;
                    }

                    // Its face toward the room: the one the way out of the room comes to first.
                    double face = (alongX ? way.Y : way.X) > 0.0 ? low : high;
                    mount = alongX ? new Vec3(along, height, face) : new Vec3(face, height, along);
                    outward = new Vec3(-way.X, 0.0, -way.Y);
                    return true;
                }
                }
            }

            mount = Vec3.Zero;
            outward = Vec3.Zero;
            return false;
        }

        private static double Away(Vec2 way, Vec2 half)
        {
            return Math.Abs(way.X) > 0.0 ? half.X : half.Y;
        }
    }
}
