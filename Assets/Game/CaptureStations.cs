using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The capture's stations carried from the ship they were set on to the ship shot (#230):
    /// a station in a room of hers goes to the room of the same kind on the other ship most
    /// like it in size, at the same share across it and the same height over its floor; one
    /// on an open deck to the open deck of hers most like it in height, the same way; one off
    /// her drawn out with her length. The people stood about a station keep their places
    /// round it, held inside the room or deck it went to, and each is stood clear of what
    /// stands there — a hatch, a wall, a rail — and so is the eye. Nothing here is read for the
    /// match: it places pictures.
    /// </summary>
    public sealed class CaptureStations
    {
        /// <summary>How far in from a room's walls or a deck's edge a station is held, in metres; a person, and a body's reach clear of what stands there.</summary>
        public const double Margin = 0.5;
        public const double PersonMargin = 0.6;
        public const double Clear = 0.45;

        /// <summary>How high over a station's feet nothing of a stair may stand: a head, and a hand over it.</summary>
        public const double Headroom = 2.0;

        /// <summary>The kinds of room that stand in for one another when a ship has none of a kind.</summary>
        private static readonly RoomKind[][] Akin =
        {
            new[] { RoomKind.Cabin, RoomKind.Steerage, RoomKind.Cuddy },
            new[] { RoomKind.Saloon, RoomKind.Dining, RoomKind.Public },
            new[] { RoomKind.Hold, RoomKind.Engine },
            new[] { RoomKind.Engine, RoomKind.Hold },
            new[] { RoomKind.Passage, RoomKind.FirstCorridor },
        };

        private readonly ShipLayout _from;
        private readonly ShipLayout _to;
        private readonly RoomKind[] _fromKinds;
        private readonly RoomKind[] _toKinds;
        private readonly bool _same;
        private readonly ICollection<ShipRoom> _slept;

        /// <summary>
        /// Stations carried from one ship to another; slept, the rooms of the ship shot that have a
        /// berth in them (CabinFittings), where a room people sleep in goes when she has any: by size
        /// alone the Titanic's cabin shots stood in a bare locker of hers 2 m square (#274).
        /// </summary>
        public CaptureStations(ShipLayout from, ShipLayout to, ICollection<ShipRoom>? slept = null)
        {
            _from = from;
            _to = to;
            _slept = slept ?? Array.Empty<ShipRoom>();
            _same = ReferenceEquals(from, to) || (from.ResourceName.Length != 0 && from.ResourceName == to.ResourceName);
            _fromKinds = _same ? Array.Empty<RoomKind>() : RoomKinds.Of(from);
            _toKinds = _same ? Array.Empty<RoomKind>() : RoomKinds.Of(to);
        }

        /// <summary>Whether the stations are the ship's own, and go nowhere.</summary>
        public bool Same => _same;

        /// <summary>A place carried over: the room or deck it went to (its plan, its floor) and the station in it.</summary>
        public readonly struct Moved
        {
            public readonly Vec3 Station;
            public readonly Rect2 Plan;
            public readonly double Floor;
            public readonly bool Found;

            public Moved(Vec3 station, Rect2 plan, double floor, bool found)
            {
                Station = station;
                Plan = plan;
                Floor = floor;
                Found = found;
            }
        }

        /// <summary>A station aboard: where it goes on the ship shot; Found false where nothing of hers is like it, and it stays.</summary>
        public Moved Aboard(Vec3 station)
        {
            if (_same)
            {
                return new Moved(station, default, station.Y, false);
            }

            int room = RoomUnder(_from, station);
            if (room >= 0)
            {
                ShipRoom source = _from.Rooms[room];
                ShipRoom? target = RoomLike(source, _fromKinds[room]);
                if (target != null)
                {
                    return Into(station, source.Area, source.FloorHeight, target.Area, target.FloorHeight);
                }
            }

            ShipPlatform? under = DeckUnder(_from, station);
            if (under != null)
            {
                ShipPlatform? deck = DeckLike(under);
                if (deck != null)
                {
                    // Across the whole of that deck, not the piece of it the station stands on.
                    Rect2 whole = under.Area;
                    foreach (ShipPlatform piece in _from.Platforms)
                    {
                        if (piece.Name == under.Name && Math.Abs(piece.Height - under.Height) < 0.01)
                        {
                            whole = whole.Merge(piece.Area);
                        }
                    }

                    return Into(station, whole, under.Height, deck.Area, deck.Height);
                }
            }

            return new Moved(station, default, station.Y, false);
        }

        /// <summary>A point off her, drawn out with her length about her middle.</summary>
        public Vec3 Off(Vec3 point)
        {
            if (_same)
            {
                return point;
            }

            (double fromMiddle, double fromLength) = Length(_from);
            (double toMiddle, double toLength) = Length(_to);
            double scale = toLength / Math.Max(fromLength, 1.0);
            return new Vec3(toMiddle + ((point.X - fromMiddle) * scale), point.Y * scale, point.Z * scale);
        }

        /// <summary>How far before the eye, in metres, and how far to either side of the way it looks, in degrees, a person it was set to see is held.</summary>
        public const double Before = 0.8;
        public const double InView = 40.0;

        /// <summary>
        /// A person stood about a moved station, where the eye (Eye) and its yaw see it: where it
        /// stood from the station, now from the eye — the eye is stood clear of what stands there,
        /// and the people go with it —, held inside the room or deck the station went to, its feet
        /// on that floor, and stood clear of what stands there and of the people stood before it.
        /// One the eye looked at is brought in toward the eye, not across its look, where it stood
        /// past a wall, and stood clear only where the eye still sees it (#247 left the steamer's
        /// people level with the eye or behind it in a narrow room). One in the air or the sea is
        /// just where it was from the eye.
        /// </summary>
        public Vec3 Person(Vec3 person, Vec3 station, Moved moved, Vec3 eye, double yawDeg, List<Vec3> others, bool aloft = false)
        {
            if (_same || !moved.Found)
            {
                return person;
            }

            // One in the air or in the sea keeps its place from the eye: a swimmer off her side.
            Vec3 at = eye + (person - station);
            if (aloft)
            {
                return at;
            }

            at = new Vec3(at.X, moved.Floor, at.Z);
            Rect2 inside = Inner(moved.Plan, PersonMargin);
            Func<Vec3, bool>? seen = null;
            if (Seen(person - station, yawDeg))
            {
                seen = place => Seen(place - eye, yawDeg);
                at = Toward(eye, at, inside);
            }

            at = new Vec3(Clamp(at.X, inside.Position.X, inside.End.X), at.Y, Clamp(at.Z, inside.Position.Y, inside.End.Y));
            return ClearOf(at, inside, others, Clear, seen);
        }

        /// <summary>Whether a point so far from an eye looking along a yaw (0 her bow, 90 her starboard side) is before it and within InView of its look.</summary>
        public static bool Seen(Vec3 from, double yawDeg)
        {
            double yaw = yawDeg * Math.PI / 180.0;
            double ahead = (from.X * SimMath.Cos(yaw)) + (from.Z * SimMath.Sin(yaw));
            double side = (from.Z * SimMath.Cos(yaw)) - (from.X * SimMath.Sin(yaw));
            return ahead >= Before && Math.Abs(side) <= ahead * Math.Tan(InView * Math.PI / 180.0);
        }

        /// <summary>A point brought in along the line from an eye till it is inside a plan, no nearer than Before; the point itself where it is inside, or the eye is not.</summary>
        private static Vec3 Toward(Vec3 eye, Vec3 at, Rect2 inside)
        {
            Vec2 from = new Vec2(eye.X, eye.Z);
            Vec2 way = new Vec2(at.X, at.Z) - from;
            if (inside.HasPoint(new Vec2(at.X, at.Z)) || !inside.HasPoint(from) || way.Length() < 1e-6)
            {
                return at;
            }

            double share = 1.0;
            share = Math.Min(share, Reach(from.X, way.X, inside.Position.X, inside.End.X));
            share = Math.Min(share, Reach(from.Y, way.Y, inside.Position.Y, inside.End.Y));
            share = Math.Max(share, Math.Min(1.0, Before / way.Length()));
            return new Vec3(eye.X + (way.X * share), at.Y, eye.Z + (way.Y * share));
        }

        /// <summary>How much of a way from a point inside a span it goes before it leaves the span.</summary>
        private static double Reach(double from, double way, double low, double high)
        {
            if (way > 1e-9)
            {
                return (high - from) / way;
            }

            return way < -1e-9 ? (low - from) / way : 1.0;
        }

        /// <summary>How far before the eye, in metres, its look is held clear of what stands at a head's height and inside the room or deck it went to.</summary>
        public const double LookClear = 2.0;

        /// <summary>
        /// The eye's station stood clear of what stands there, and, looking along a yaw (0 her bow,
        /// 90 her starboard side) where its look was clear on the ship it was set on (LookedClear),
        /// with LookClear before it clear too where any such place is near: the barque's and the
        /// freighter's eyes stood against a mast or a machine (#274). A look set close on a wall —
        /// a porthole, a door's plate — is left as it was.
        /// </summary>
        public Vec3 Eye(Moved moved, Vec3 station = default, double yawDeg = double.NaN)
        {
            if (_same || !moved.Found)
            {
                return moved.Station;
            }

            Func<Vec3, bool>? looking = double.IsNaN(yawDeg) || !LookedClear(station, yawDeg)
                ? null
                : (Func<Vec3, bool>)(at => LooksClear(_to, at, moved.Plan, yawDeg));
            return ClearOf(moved.Station, Inner(moved.Plan, Margin), new List<Vec3>(), 0.3, looking);
        }

        /// <summary>Whether the look from a station along a yaw was clear for LookClear on the ship it was set on: in the room or on the deck it stands on.</summary>
        public bool LookedClear(Vec3 station, double yawDeg)
        {
            int room = RoomUnder(_from, station);
            if (room >= 0)
            {
                return LooksClear(_from, station, _from.Rooms[room].Area, yawDeg);
            }

            ShipPlatform? deck = DeckUnder(_from, station);
            return deck != null && LooksClear(_from, station, deck.Area.Grow(LookClear), yawDeg);
        }

        /// <summary>
        /// Whether the look from an eye's feet along a yaw is clear for LookClear: inside a plan,
        /// through no blocker of a ship's at a head's height, and under no stair of hers rising
        /// across it between a hand over the feet and a head's height and more: the Titanic's people
        /// shots looked into the underside of a flight up to her boat deck (#274).
        /// </summary>
        public static bool LooksClear(ShipLayout layout, Vec3 at, Rect2 plan, double yawDeg)
        {
            double yaw = yawDeg * Math.PI / 180.0;
            Vec2 way = new Vec2(SimMath.Cos(yaw), SimMath.Sin(yaw));
            for (double ahead = 0.25; ahead <= LookClear + 1e-9; ahead += 0.25)
            {
                Vec2 point = new Vec2(at.X, at.Z) + (way * ahead);
                if (!plan.HasPoint(point))
                {
                    return false;
                }

                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    if (blocker.Bottom < at.Y + 1.8 && blocker.Top > at.Y + 1.2 && blocker.Area.HasPoint(point))
                    {
                        return false;
                    }
                }

                foreach (ShipRamp ramp in layout.Ramps)
                {
                    if (!ramp.Area.HasPoint(point))
                    {
                        continue;
                    }

                    double over = ramp.HeightAt(point.X, point.Y) - at.Y;
                    if (over > StairLow && over < StairHigh)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>How high over an eye's feet a stair before it stands in its look: over a hand's height, under a head's and a reach more.</summary>
        public const double StairLow = 0.3;
        public const double StairHigh = 2.4;

        private Moved Into(Vec3 station, Rect2 fromPlan, double fromFloor, Rect2 toPlan, double toFloor)
        {
            double u = (station.X - fromPlan.Position.X) / Math.Max(fromPlan.Size.X, 0.01);
            double v = (station.Z - fromPlan.Position.Y) / Math.Max(fromPlan.Size.Y, 0.01);
            Rect2 inside = Inner(toPlan, Margin);
            double x = Clamp(toPlan.Position.X + (u * toPlan.Size.X), inside.Position.X, inside.End.X);
            double z = Clamp(toPlan.Position.Y + (v * toPlan.Size.Y), inside.Position.Y, inside.End.Y);
            return new Moved(new Vec3(x, toFloor + (station.Y - fromFloor), z), toPlan, toFloor, true);
        }

        /// <summary>What a room named so is not, to stand a picture in, whatever its kind: a way up or down through her, a casing.</summary>
        private static readonly string[] Shafts = { "trunk", "stair", "ladder", "escape", "lift", "shaft", "tunnel", "casing", "funnel" };

        /// <summary>
        /// The room of the other ship most like one of this: of its kind, else of a kind akin, and of
        /// a size nearest its; of those, first one that is no shaft by its name (Shafts) and stands
        /// as this one does over or under her waterline — the steamer's cabins, over hers, went to
        /// the Titanic's firemen's spiral trunk, a room of her steerage by its name, under hers (#274).
        /// </summary>
        private ShipRoom? RoomLike(ShipRoom source, RoomKind kind)
        {
            List<RoomKind> wanted = new List<RoomKind> { kind };
            foreach (RoomKind[] akin in Akin)
            {
                if (akin[0] == kind)
                {
                    wanted.AddRange(akin);
                }
            }

            // Else any room a person lives or works in, but a passage: the tug has no cabin, and her mess stands in for one.
            wanted.Add(kind);
            double size = Math.Max(source.Area.GetArea(), 1.0);
            // A hold or an engine room lies low in any ship: only a room people live in keeps its side of her waterline.
            bool? dry = kind == RoomKind.Hold || kind == RoomKind.Engine ? null : Dry(_from, source.FloorHeight);
            bool sleeps = _slept.Count > 0 && (kind == RoomKind.Cabin || kind == RoomKind.Steerage);
            for (int strict = sleeps ? 3 : 2; strict >= 0; strict--)
            {
                for (int pass = 0; pass < wanted.Count; pass++)
                {
                    RoomKind each = wanted[pass];
                    bool any = pass == wanted.Count - 1;
                    ShipRoom? best = null;
                    double bestScore = double.MaxValue;
                    for (int index = 0; index < _to.Rooms.Count; index++)
                    {
                        ShipRoom room = _to.Rooms[index];
                        bool fits = any ? _toKinds[index] != RoomKind.Passage && _toKinds[index] != RoomKind.FirstCorridor : _toKinds[index] == each;
                        if (!fits || room.CrawlSpace || room.Area.Size.X < 2.0 * Margin + 0.5 || room.Area.Size.Y < 2.0 * Margin + 0.5
                            || (strict >= 1 && Shaft(room.Name))
                            || (strict >= 2 && dry != null && Dry(_to, room.FloorHeight) is bool over && over != dry)
                            || (strict >= 3 && !_slept.Contains(room)))
                        {
                            continue;
                        }

                        double score = Math.Abs(Math.Log(Math.Max(room.Area.GetArea(), 1.0) / size));
                        if (score < bestScore - 1e-9)
                        {
                            best = room;
                            bestScore = score;
                        }
                    }

                    if (best != null)
                    {
                        return best;
                    }
                }
            }

            return null;
        }

        /// <summary>Whether a room's name says it is a shaft (Shafts).</summary>
        public static bool Shaft(string name)
        {
            string lower = name.ToLowerInvariant();
            return Array.Exists(Shafts, word => lower.Contains(word));
        }

        /// <summary>Whether an eye on a floor so high stands over her waterline; null where her data has none.</summary>
        private static bool? Dry(ShipLayout layout, double floor)
        {
            return layout.Structure != null ? floor + 1.6 > layout.Structure.WaterlineY : (bool?)null;
        }

        /// <summary>The open deck of the other ship most like one of this: as high among her open decks, and large enough to stand on.</summary>
        private ShipPlatform? DeckLike(ShipPlatform source)
        {
            List<ShipPlatform> fromDecks = OpenDecks(_from);
            List<ShipPlatform> toDecks = OpenDecks(_to);
            double share = Share(fromDecks, source.Height);
            ShipPlatform? best = null;
            double bestScore = double.MaxValue;
            double largest = 1.0;
            foreach (ShipPlatform deck in toDecks)
            {
                largest = Math.Max(largest, deck.Area.GetArea());
            }

            foreach (ShipPlatform deck in toDecks)
            {
                double score = Math.Abs(Share(toDecks, deck.Height) - share) + (0.5 * (1.0 - (deck.Area.GetArea() / largest)));
                if (score < bestScore - 1e-9)
                {
                    best = deck;
                    bestScore = score;
                }
            }

            return best;
        }

        private static double Share(List<ShipPlatform> decks, double height)
        {
            double low = double.MaxValue;
            double high = double.MinValue;
            foreach (ShipPlatform deck in decks)
            {
                low = Math.Min(low, deck.Height);
                high = Math.Max(high, deck.Height);
            }

            return high - low < 0.01 ? 0.0 : (height - low) / (high - low);
        }

        /// <summary>
        /// Her decks open to the sky, large enough to stand people on: no room holds their middle,
        /// and no deck of hers stands over it (EndDeck.Roofed) — a liner's boiler rooms are in no
        /// room of her data, and her tank top, the lowest of her decks, took the steamer's main
        /// deck's stations eighteen metres down into a stokehold.
        /// </summary>
        private static List<ShipPlatform> OpenDecks(ShipLayout layout)
        {
            List<ShipPlatform> decks = new List<ShipPlatform>();
            foreach (ShipPlatform deck in layout.Platforms)
            {
                Vec2 middle = deck.Area.GetCenter();
                if (deck.Area.Size.X < 3.0 || deck.Area.Size.Y < 2.0
                    || layout.RoomAt(new Vec3(middle.X, deck.Height, middle.Y), 0.4) >= 0
                    || EndDeck.Roofed(layout, deck))
                {
                    continue;
                }

                decks.Add(deck);
            }

            return decks;
        }

        /// <summary>The room whose floor a station stands on: its plan holds the station, its floor at the station's feet.</summary>
        private static int RoomUnder(ShipLayout layout, Vec3 point)
        {
            int found = -1;
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                ShipRoom room = layout.Rooms[index];
                if (room.Area.HasPoint(new Vec2(point.X, point.Z)) && room.FloorHeight <= point.Y + 0.2 && point.Y - room.FloorHeight < 0.6
                    && (found == -1 || room.FloorHeight > layout.Rooms[found].FloorHeight))
                {
                    found = index;
                }
            }

            return found;
        }

        /// <summary>The deck a station stands on, or the nearest one as high within two metres: a station may stand over a hatch between two.</summary>
        private static ShipPlatform? DeckUnder(ShipLayout layout, Vec3 point)
        {
            ShipPlatform? found = null;
            double nearest = 2.0;
            Vec2 plan = new Vec2(point.X, point.Z);
            foreach (ShipPlatform deck in layout.Platforms)
            {
                if (deck.Height > point.Y + 0.4 || point.Y - deck.Height >= 1.0)
                {
                    continue;
                }

                double dx = Math.Max(Math.Max(deck.Area.Position.X - plan.X, plan.X - deck.Area.End.X), 0.0);
                double dz = Math.Max(Math.Max(deck.Area.Position.Y - plan.Y, plan.Y - deck.Area.End.Y), 0.0);
                double off = SimMath.Sqrt((dx * dx) + (dz * dz));
                if (off < nearest - 1e-9 || (off <= 1e-9 && found != null && deck.Height > found.Height))
                {
                    found = deck;
                    nearest = off;
                }
            }

            return found;
        }

        /// <summary>Her middle along her and her length, from her decks.</summary>
        private static (double Middle, double Length) Length(ShipLayout layout)
        {
            double aft = double.MaxValue;
            double fore = double.MinValue;
            foreach (ShipPlatform deck in layout.Platforms)
            {
                aft = Math.Min(aft, deck.Area.Position.X);
                fore = Math.Max(fore, deck.Area.End.X);
            }

            return aft > fore ? (0.0, 1.0) : ((aft + fore) * 0.5, fore - aft);
        }

        /// <summary>A point stood where a body that wide is clear of her blockers, her rails and the others, searched outward from it inside a plan.</summary>
        private Vec3 ClearOf(Vec3 at, Rect2 inside, List<Vec3> others, double radius, Func<Vec3, bool>? seen = null)
        {
            if (IsClear(at, others, radius) && (seen == null || seen(at)))
            {
                return at;
            }

            // Where the eye sees it, if it saw it, else anywhere: inside the room or deck it went
            // to; else anywhere near on a deck of hers as high.
            for (int pass = seen == null ? 2 : 0; pass < 4; pass++)
            {
                for (double reach = 0.25; reach <= (pass % 2 == 0 ? 5.0 : 8.0); reach += 0.25)
                {
                    for (int turn = 0; turn < 16; turn++)
                    {
                        double angle = turn * Math.PI / 8.0;
                        Vec3 tried = new Vec3(at.X + (reach * SimMath.Cos(angle)), at.Y, at.Z + (reach * SimMath.Sin(angle)));
                        Vec2 plan = new Vec2(tried.X, tried.Z);
                        bool within = pass % 2 == 0
                            ? inside.HasPoint(plan)
                            : _to.Platforms.Exists(deck => Math.Abs(deck.Height - at.Y) < 0.05 && Inner(deck.Area, radius).HasPoint(plan));
                        if (within && (pass >= 2 || seen!(tried)) && IsClear(tried, others, radius))
                        {
                            return tried;
                        }
                    }
                }
            }

            return at;
        }

        private bool IsClear(Vec3 at, List<Vec3> others, double radius)
        {
            // On a deck of hers, not over a hatch or a hole in it.
            Vec2 feet = new Vec2(at.X, at.Z);
            if (!_to.Platforms.Exists(deck => Math.Abs(deck.Height - at.Y) < 0.05 && deck.Area.HasPoint(feet)))
            {
                return false;
            }

            Rect2 body = new Rect2(feet, Vec2.Zero).Grow(radius);
            foreach (ShipBlocker blocker in _to.Blockers)
            {
                if (blocker.Bottom < at.Y + 1.8 && blocker.Top > at.Y + 0.05 && blocker.Area.Intersects(body))
                {
                    return false;
                }
            }

            // Nor under a stair or in its flight: a hold's eye was stood a hand under a ladder-way's
            // treads, which then filled the picture as plate tiled five times too coarse (#282).
            foreach (ShipRamp ramp in _to.Ramps)
            {
                if (!ramp.Area.Intersects(body))
                {
                    continue;
                }

                double x0 = Math.Max(body.Position.X, ramp.Area.Position.X);
                double x1 = Math.Min(body.End.X, ramp.Area.End.X);
                double z0 = Math.Max(body.Position.Y, ramp.Area.Position.Y);
                double z1 = Math.Min(body.End.Y, ramp.Area.End.Y);
                double a = ramp.HeightAt(x0, z0);
                double b = ramp.HeightAt(x1, z1);
                if (Math.Max(a, b) > at.Y + 0.05 && Math.Min(a, b) < at.Y + Headroom)
                {
                    return false;
                }
            }

            foreach (ShipRailing rail in _to.Railings)
            {
                if (rail.Platform >= 0 && rail.Platform < _to.Platforms.Count
                    && Math.Abs(_to.Platforms[rail.Platform].Height - at.Y) < 1.2
                    && Geometry2D.GetClosestPointToSegment(new Vec2(at.X, at.Z), rail.From, rail.To).DistanceTo(new Vec2(at.X, at.Z)) < radius + 0.15)
                {
                    return false;
                }
            }

            foreach (Vec3 other in others)
            {
                if (Math.Abs(other.Y - at.Y) < 1.5 && new Vec2(other.X - at.X, other.Z - at.Z).Length() < 2.0 * radius)
                {
                    return false;
                }
            }

            return true;
        }

        private static Rect2 Inner(Rect2 plan, double margin)
        {
            double inX = Math.Min(margin, plan.Size.X * 0.5);
            double inZ = Math.Min(margin, plan.Size.Y * 0.5);
            return new Rect2(plan.Position.X + inX, plan.Position.Y + inZ, plan.Size.X - (2.0 * inX), plan.Size.Y - (2.0 * inZ));
        }

        private static double Clamp(double value, double low, double high)
        {
            return value < low ? low : (value > high ? high : value);
        }
    }
}
