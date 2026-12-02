using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her passages and first-class corridors dressed (the Godot game's RoomDressing._passage,
    /// Handrail and _signs), in the models of tools/models/corridors.py, from her data alone: a
    /// teak handrail on brass brackets along each long wall, a hand's height over the floor or
    /// over a stair beside it — straight between where a stair begins and ends — and stopping
    /// short of the wall's top; a lifebelt on the longest stretch with no stair beside it, and
    /// fire buckets over a head's height across from it. And over each doorway out of a
    /// passage, a corridor, a machinery space or a hold into another room, on the doorway's
    /// head, an enamel plate in a brass rim naming the room beyond as the HUD names it, in the
    /// language played (Language.Titled), its letters laid out from the SignFont and gathered
    /// with her fittings. Under a head's height everything stands flat on a wall; nothing is
    /// set where a door's leaf lies open. Drawn only (D6).
    /// </summary>
    public static class CorridorFittings
    {
        public const string Rail = "handrail";
        public const string Bracket = "handrail_bracket";
        public const string Plate = "sign_plate";
        public const string Lifebelt = "lifebelt";

        private static readonly string[] Parts = { Rail, Bracket, Plate, Lifebelt, MachineryFittings.Buckets };

        /// <summary>A rail's height over the floor or stair under its foot, how far out of the wall its foot is looked for, and how far past a stair's end it comes down plumb (Handrail).</summary>
        public const double RailHeight = 0.92;
        public const double RailOut = 0.065;
        public const double Foot = 0.1;
        public const double Drop = 0.01;

        /// <summary>A length of rail shorter than this is not drawn: a stub left between a door's leaf and its doorway.</summary>
        public const double ShortestRail = 0.4;

        /// <summary>A rail stops this far short of its wall's ends, and under this over its floor.</summary>
        public const double RailEnds = 0.1;
        public const double RailTop = 2.4;

        /// <summary>A lifebelt's middle over its floor and its radius; the fire buckets' reach either side of their middle and their height over their shelf (MachineryFittings).</summary>
        public const double LifebeltHeight = 1.35;
        public const double LifebeltRadius = 0.34;
        public const double BucketsHalf = 0.45;
        public const double BucketsHigh = 0.5;

        /// <summary>A sign: its plate's middle over the floor at most, its height, its margin past its letters; its letters' em at most and at least, and their ink's lift off the enamel.</summary>
        public const double SignHeight = 2.24;
        public const double PlateHigh = 0.15;
        public const double PlateMargin = 0.05;
        public const double Em = 0.112;
        public const double LeastEm = 0.06;
        public const double Ink = 0.0155;

        /// <summary>
        /// How far a doorway's frame reaches past its opening, at each side and over its head
        /// (DoorFittings: a wooden casing 0.075 wide, its corner blocks 0.082): a plate stands over
        /// the frame, and no wider than it, or the frame's casing and blocks stand in front of it
        /// and cut its letters ("tateroom", #233).
        /// </summary>
        public const double FrameSide = 0.075;
        public const double FrameHead = 0.09;

        /// <summary>The words a name shortened on a plate does not end on.</summary>
        private static readonly string[] Dangling = { "of", "the", "and", "de", "du", "des", "la", "le", "à", "et", "en", "del", "y", "a", "el", "los", "las" };

        /// <summary>The kinds of room whose doorways are signed (RoomDressing.build).</summary>
        private static readonly RoomKind[] Signed = { RoomKind.Engine, RoomKind.Boiler, RoomKind.Hold, RoomKind.Passage, RoomKind.FirstCorridor };

        /// <summary>One part set down: which, where, the room it dresses; whether it hangs wholly over a head's height.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipRoom Room = null!;
            public bool Overhead;
        }

        /// <summary>A sign: the words on it, its plate's middle on its doorway's head in her ship space, the way into its room, its plate's width and its letters' em; and its doorway.</summary>
        public sealed class Sign
        {
            public string Words = string.Empty;
            public ShipRoom Room = null!;
            public Vec3 Centre;
            public Vec2 Normal;
            public double Wide;
            public double Em;

            /// <summary>Its doorway's width, and the height its head comes down to over the door, in her ship space.</summary>
            public double Opening;
            public double Head;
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

            RoomWalls walls = new RoomWalls(fittings.Layout);
            foreach (Placed placed in Placements(walls, fittings.Leaves, fittings.LeavesAt))
            {
                fittings.Add(placed.Part, placed.Place, fittings.Inside(Probe(placed.Room)));
            }

            SignFont? font = fittings.Kit.Letters;
            if (font == null || font.Empty)
            {
                return;
            }

            foreach (Sign sign in Signs(walls, font, Language.Titled))
            {
                bool inside = fittings.Inside(Probe(sign.Room));
                Vec2 right = new Vec2(sign.Normal.Y, -sign.Normal.X);
                fittings.Add(Plate, Stand(sign.Centre, right, sign.Normal, new Vector3((float)sign.Wide, 1f, 1f)), inside);
                Letter(fittings, font, sign, right, inside);
            }
        }

        /// <summary>The handrails, lifebelts and fire buckets of a layout's passages and corridors, each with its place.</summary>
        public static List<Placed> Placements(RoomWalls walls, IList<Rect2>? leaves = null, IList<double>? leavesAt = null)
        {
            List<Placed> placed = new List<Placed>();
            ShipLayout layout = walls.Layout;
            RoomKind[] kinds = walls.Kinds;
            for (int index = 0; index < kinds.Length; index++)
            {
                if (kinds[index] == RoomKind.Passage || kinds[index] == RoomKind.FirstCorridor)
                {
                    Passage(walls, layout.Rooms[index], placed, leaves, leavesAt);
                }
            }

            return placed;
        }

        /// <summary>A passage's own (RoomDressing._passage): a handrail along each long wall, a lifebelt on the longest clear of a stair, fire buckets across from it.</summary>
        private static void Passage(RoomWalls walls, ShipRoom room, List<Placed> placed, IList<Rect2>? leaves, IList<double>? leavesAt)
        {
            bool alongX = room.Area.Size.X >= room.Area.Size.Y;
            RoomWalls.Wall? longest = null;
            List<RoomWalls.Wall> around = walls.Of(room);
            foreach (RoomWalls.Wall wall in around)
            {
                if (wall.AlongX != alongX || wall.Length < 0.5)
                {
                    continue;
                }

                Handrail(walls, wall, placed, Leaves(wall, leaves, leavesAt));
                if (StairBeside(walls, wall) || (longest != null && wall.Length <= longest.Length))
                {
                    continue;
                }

                longest = wall;
            }

            if (longest == null)
            {
                return;
            }

            double middle = longest.Middle;
            if (longest.Length >= 2.0 * LifebeltRadius + 0.2
                && walls.Clear(longest.Rect(middle - LifebeltRadius, middle + LifebeltRadius, 0.0, 0.15), room.FloorHeight + 0.05, room.FloorHeight + LifebeltHeight + LifebeltRadius)
                && !LeafOver(leaves, leavesAt, longest.Rect(middle - LifebeltRadius, middle + LifebeltRadius, 0.0, 0.15), room.FloorHeight))
            {
                // Over its handrail, clear of it.
                Put(placed, Lifebelt, room, longest.At(middle, LifebeltHeight + 0.08), longest.Right, longest.Normal, false);
            }

            foreach (RoomWalls.Wall wall in around)
            {
                if (wall.Side != (longest.Side + 2) % 4 || wall.Length < 1.0 || StairBeside(walls, wall))
                {
                    continue;
                }

                Vec3 at = wall.At(wall.Middle, RoomWalls.Headroom, 0.15);
                double ceiling = walls.Ceiling(room, at.X, at.Z) - ShipDrawing.DeckThickness;
                Rect2 shelf = wall.Rect(wall.Middle - BucketsHalf, wall.Middle + BucketsHalf, 0.0, 0.3);
                if (ceiling >= room.FloorHeight + RoomWalls.Headroom + BucketsHigh
                    && walls.Clear(shelf, room.FloorHeight + RoomWalls.Headroom, room.FloorHeight + RoomWalls.Headroom + BucketsHigh))
                {
                    // Their shelf at a head's height, as a public room's (PublicFittings.BucketsFoot): set
                    // down at it, the rack stood 0.8 m higher, up through the deck over a low passage (#282).
                    Put(placed, MachineryFittings.Buckets, room, wall.At(wall.Middle, RoomWalls.Headroom - PublicFittings.BucketsFoot), wall.Right, wall.Normal, true);
                    return;
                }
            }
        }

        /// <summary>
        /// A wall's handrail, stop to stop (Handrail.build): a length of rail between each two,
        /// cut where it would rise past RailTop, on a bracket every metre or nearer; none along
        /// a stretch where a door's leaf lies open against the wall (the Godot game has no leaves).
        /// </summary>
        private static void Handrail(RoomWalls walls, RoomWalls.Wall wall, List<Placed> placed, List<(double From, double To)> leaves)
        {
            double top = wall.Floor + RailTop;
            List<double> stops = Stops(walls, wall);
            foreach ((double from, double to) in leaves)
            {
                foreach (double end in new[] { from, to })
                {
                    if (end > stops[0] && end < stops[stops.Count - 1] && !stops.Contains(end))
                    {
                        stops.Add(end);
                    }
                }
            }

            stops.Sort();
            List<Vec3> rail = new List<Vec3>();
            foreach (double along in stops)
            {
                rail.Add(Height(walls, wall, along));
            }

            for (int index = 0; index + 1 < rail.Count; index++)
            {
                Vec3 from = rail[index];
                Vec3 to = rail[index + 1];
                double halfway = (stops[index] + stops[index + 1]) * 0.5;
                if ((from.Y > top && to.Y > top) || leaves.Exists(leaf => halfway > leaf.From && halfway < leaf.To))
                {
                    continue;
                }

                if (to.Y > top)
                {
                    to = from + ((to - from) * ((top - from.Y) / (to.Y - from.Y)));
                }
                else if (from.Y > top)
                {
                    from = to + ((from - to) * ((top - to.Y) / (from.Y - to.Y)));
                }

                Vec3 span = to - from;
                double length = span.Length();
                if (length < ShortestRail)
                {
                    continue;
                }

                Vector3 along = Axes.Point(span).normalized;
                Vector3 middle = Axes.Point((from + to) * 0.5);
                placed.Add(new Placed
                {
                    Part = Rail,
                    Place = Fittings.Stand(middle, along, Way(wall.Normal), Vector3.up, new Vector3((float)length, 1f, 1f)),
                    Room = wall.Room,
                });
                int brackets = Math.Max(1, (int)Math.Floor(length));
                for (int bracket = 0; bracket <= brackets; bracket++)
                {
                    Vec3 at = from + (span * ((double)bracket / brackets));
                    Put(placed, Bracket, wall.Room, at, wall.Right, wall.Normal, false);
                }
            }
        }

        /// <summary>
        /// Where along a wall its rail turns, in order (Handrail.stops): just short of either
        /// end, and where each stair beside it that rises over its floor begins and ends — and,
        /// where a stair ends in a step, Drop past that end, so the rail comes down there plumb.
        /// </summary>
        public static List<double> Stops(RoomWalls walls, RoomWalls.Wall wall)
        {
            List<double> stops = new List<double> { wall.From + RailEnds, wall.To - RailEnds };
            Rect2 probe = wall.Rect(wall.From, wall.To, RailOut + Foot, RailOut + Foot);
            foreach (ShipRamp ramp in walls.Layout.Ramps)
            {
                double rampTop = Math.Max(ramp.StartHeight, ramp.EndHeight);
                if (rampTop <= wall.Floor || !ramp.Area.Intersects(probe, true))
                {
                    continue;
                }

                double low = wall.AlongX ? ramp.Area.Position.X : ramp.Area.Position.Y;
                double high = wall.AlongX ? ramp.Area.End.X : ramp.Area.End.Y;
                foreach ((double end, double past) in new[] { (low, low - Drop), (high, high + Drop) })
                {
                    foreach (double at in new[] { end, past })
                    {
                        bool step = at != past || Math.Abs(Height(walls, wall, end).Y - Height(walls, wall, past).Y) > 0.05;
                        if (step && at > wall.From + RailEnds && at < wall.To - RailEnds && !stops.Contains(at))
                        {
                            stops.Add(at);
                        }
                    }
                }
            }

            stops.Sort();
            return stops;
        }

        /// <summary>Where a wall's rail runs at a distance along it, on the wall's face: a hand's height over the floor, or over a stair under its foot.</summary>
        public static Vec3 Height(RoomWalls walls, RoomWalls.Wall wall, double along)
        {
            Vec3 at = wall.At(along, 0.0);
            Vec2 foot = new Vec2(at.X, at.Z) + (wall.Normal * (RailOut + Foot));
            double surface = wall.Floor;
            foreach (ShipRamp ramp in walls.Layout.Ramps)
            {
                if (ramp.Contains(foot.X, foot.Y))
                {
                    surface = Math.Max(surface, ramp.HeightAt(foot.X, foot.Y));
                }
            }

            return new Vec3(at.X, surface + RailHeight, at.Z);
        }

        /// <summary>
        /// Every sign of a layout (RoomDressing._signs): one over each doorway out of a signed
        /// room into another, on the head over it, its words the room's beyond as words names
        /// them; none where a stair comes through under it, nor where no head stands over the
        /// doorway or no deckhead leaves it room. A name too long for its doorway is lettered
        /// smaller, down to LeastEm, then shortened to what comes before its first comma (the
        /// Godot game letters every one at one size, however far past its doorway it runs).
        /// </summary>
        public static List<Sign> Signs(RoomWalls walls, SignFont font, Func<string, string> words)
        {
            List<Sign> signs = new List<Sign>();
            ShipLayout layout = walls.Layout;
            RoomKind[] kinds = walls.Kinds;
            for (int index = 0; index < kinds.Length; index++)
            {
                if (Array.IndexOf(Signed, kinds[index]) < 0)
                {
                    continue;
                }

                ShipRoom room = layout.Rooms[index];
                for (int side = 0; side < 4; side++)
                {
                    foreach ((double From, double To) gap in walls.Gaps(room, side))
                    {
                        int other = walls.Beyond(room, side, gap);
                        if (other == -1 || other == index)
                        {
                            continue;
                        }

                        Sign? sign = SignOver(walls, font, room, side, gap, words(layout.Rooms[other].Name));
                        if (sign != null)
                        {
                            signs.Add(sign);
                        }
                    }
                }
            }

            return signs;
        }

        private static Sign? SignOver(RoomWalls walls, SignFont font, ShipRoom room, int side, (double From, double To) gap, string text)
        {
            double middle = (gap.From + gap.To) * 0.5;
            Vec2 inward = -RoomWalls.Outward[side];

            // The doorway's head: a wall across its middle from over a door's height up to the plate's top.
            Vec2 line = RoomWalls.OnSide(room, side, middle, 0.0);
            ShipBlocker? head = null;
            foreach (ShipBlocker blocker in walls.Near(new Rect2(line, Vec2.Zero).Grow(RoomWalls.WallMax)))
            {
                if (RoomWalls.IsWall(blocker) && blocker.Area.Grow(0.01).HasPoint(line) && blocker.Bottom > room.FloorHeight + 1.7
                    && blocker.Bottom < room.FloorHeight + SignHeight + PlateHigh && (head == null || blocker.Bottom < head.Bottom))
                {
                    head = blocker;
                }
            }

            if (head == null)
            {
                return null;
            }

            double under = walls.Ceiling(room, line.X + (inward.X * 0.2), line.Y + (inward.Y * 0.2)) - ShipDrawing.DeckThickness;
            // Over the frame round the door, and under the deckhead.
            double centreHeight = Math.Max(SignHeight, head.Bottom - room.FloorHeight + FrameHead + (PlateHigh * 0.5));
            if (centreHeight > under - room.FloorHeight - (PlateHigh * 0.5) - 0.01
                || head.Top < room.FloorHeight + centreHeight + (PlateHigh * 0.5) - 0.01)
            {
                return null;
            }

            // Its face toward the room.
            double face = side % 2 == 0
                ? (inward.Y > 0.0 ? head.Area.End.Y : head.Area.Position.Y)
                : (inward.X > 0.0 ? head.Area.End.X : head.Area.Position.X);
            double depth = (face - RoomWalls.LineOf(room, side)) * (side % 2 == 0 ? inward.Y : inward.X);
            Vec2 at = RoomWalls.OnSide(room, side, middle, depth + 0.002);

            // Lettered to fit over its doorway's frame and no wider: the name cut at its first comma
            // if it will not go, then word by word from its end; a word that will not go, none.
            double roomFor = (gap.To - gap.From) + (2.0 * FrameSide) - (2.0 * PlateMargin);
            text = Fitted(font, text, roomFor);
            if (text.Length == 0)
            {
                return null;
            }

            double em = Math.Min(Em, roomFor / Math.Max(font.Width(text), 0.01));
            double wide = (font.Width(text) * em) + (2.0 * PlateMargin);

            // None where a flight comes through under it: a body on it would stand in the sign.
            Vec2 alongPlan = side % 2 == 0 ? new Vec2(1.0, 0.0) : new Vec2(0.0, 1.0);
            Rect2 plate = new Rect2(at, Vec2.Zero).Grow(0.25).Expand(at + (alongPlan * (wide * 0.5 + 0.25))).Expand(at - (alongPlan * (wide * 0.5 + 0.25)));
            if (walls.OverARamp(plate, room.FloorHeight, room.FloorHeight + centreHeight))
            {
                return null;
            }

            return new Sign
            {
                Words = text, Room = room, Centre = new Vec3(at.X, room.FloorHeight + centreHeight, at.Y), Normal = inward, Wide = wide, Em = em,
                Opening = gap.To - gap.From, Head = head.Bottom,
            };
        }

        /// <summary>
        /// A name as it goes on a plate so wide at no less than the least em: whole, else up to
        /// its first comma, else without its last words (and never ending on "of" or "de"); empty
        /// when not even its first word goes.
        /// </summary>
        public static string Fitted(SignFont font, string text, double roomFor)
        {
            bool Goes(string words) => font.Width(words) * LeastEm <= roomFor;
            if (Goes(text))
            {
                return text;
            }

            int comma = text.IndexOf(", ", StringComparison.Ordinal);
            if (comma > 0)
            {
                text = text.Substring(0, comma);
            }

            List<string> words = new List<string>(text.Split(' '));
            while (words.Count > 0 && !Goes(string.Join(" ", words)))
            {
                words.RemoveAt(words.Count - 1);
                while (words.Count > 1 && Array.IndexOf(Dangling, words[words.Count - 1].ToLowerInvariant()) >= 0)
                {
                    words.RemoveAt(words.Count - 1);
                }
            }

            return string.Join(" ", words);
        }

        /// <summary>A sign's letters on its plate: a quad to each glyph, centred on it, its capitals' middle at the plate's.</summary>
        private static void Letter(Fittings fittings, SignFont font, Sign sign, Vec2 right, bool inside)
        {
            float em = (float)sign.Em;
            Vector3 across = Way(right);
            Vector3 normal = Way(sign.Normal);
            Vector3 centre = Axes.Point(sign.Centre) + (normal * (float)Ink);
            Lettering.Line(fittings, font, sign.Words, centre, across, normal, em, inside, Finish.Letters);
        }

        /// <summary>Where along a wall a door's leaf lies open against it on its floor, a little grown.</summary>
        private static List<(double From, double To)> Leaves(RoomWalls.Wall wall, IList<Rect2>? leaves, IList<double>? leavesAt)
        {
            List<(double, double)> found = new List<(double, double)>();
            if (leaves == null || leavesAt == null)
            {
                return found;
            }

            Rect2 strip = wall.Rect(wall.From, wall.To, 0.0, 0.25);
            for (int index = 0; index < leaves.Count; index++)
            {
                Rect2 leaf = leaves[index].Grow(0.05);
                if (Math.Abs(leavesAt[index] - wall.Floor) < 0.3 && leaf.Intersects(strip))
                {
                    found.Add(wall.AlongX ? (leaf.Position.X, leaf.End.X) : (leaf.Position.Y, leaf.End.Y));
                }
            }

            return found;
        }

        private static bool StairBeside(RoomWalls walls, RoomWalls.Wall wall)
        {
            return walls.OverARamp(wall.Rect(wall.From, wall.To, 0.0, 0.5), wall.Floor, wall.Floor + 2.5);
        }

        private static bool LeafOver(IList<Rect2>? leaves, IList<double>? leavesAt, Rect2 strip, double floor)
        {
            if (leaves == null || leavesAt == null)
            {
                return false;
            }

            for (int index = 0; index < leaves.Count; index++)
            {
                if (Math.Abs(leavesAt[index] - floor) < 0.3 && leaves[index].Grow(0.05).Intersects(strip))
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 Probe(ShipRoom room)
        {
            Vec2 middle = room.Area.GetCenter();
            return Axes.Point(middle.X, room.FloorHeight + 1.0, middle.Y);
        }

        private static void Put(List<Placed> placed, string part, ShipRoom room, Vec3 at, Vec2 across, Vec2 front, bool overhead)
        {
            placed.Add(new Placed { Part = part, Place = Stand(at, across, front, Vector3.one), Room = room, Overhead = overhead });
        }

        private static Matrix4x4 Stand(Vec3 at, Vec2 across, Vec2 front, Vector3 scale)
        {
            return Fittings.Stand(Axes.Point(at), Way(across), Way(front), Vector3.up, scale);
        }

        private static Vector3 Way(Vec2 way)
        {
            return Axes.Point(new Vec3(way.X, 0.0, way.Y));
        }
    }
}
