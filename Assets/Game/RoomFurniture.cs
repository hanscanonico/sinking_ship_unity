using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Which of her boxes are a room's furniture, and what each is, from her ShipLayout alone:
    /// the Godot game's rule (ShipSpace.furniture, FurnitureDressing.piece_of). A room's
    /// furniture is every box thicker than a wall (WallMax), unnamed or named for a kind of
    /// furniture (Named; never a piece of her gear), standing on its floor with its middle
    /// inside it, no taller than FurnitureHeight —
    /// but in a room whose boxes are its own (an engine room, a hold, the shaft tunnel, a
    /// chain locker: RoomDressing.kind_of), a hatch's cover (DeckFurniture.is_hatch_cover)
    /// and a bath's pool (LinerBath.is_pool). What it is drawn as is the kind its name names
    /// (the Rust game's ADR 0123: a WC, a bath, a basin, linen shelves and a baker's oven are
    /// only ever named), else read off its height and its footprint, and a table off the room
    /// it stands in too. Drawn only: the match reads none of it (D6).
    /// </summary>
    public static class RoomFurniture
    {
        /// <summary>A box no thicker than this either way is a wall.</summary>
        public const double WallMax = 0.3;

        /// <summary>A box taller than this on a room's floor is machinery, not furniture.</summary>
        public const double FurnitureHeight = 1.2;

        /// <summary>How near a box's foot is to a room's floor to stand on it.</summary>
        public const double OnFloor = 0.05;

        /// <summary>Heights are read within this: a deck's height in single precision is a hair off its own.</summary>
        public const double Sliver = 0.01;

        public const double BenchTop = 0.5;
        public const double ArmchairSide = 0.9;
        public const double SetteeDepth = 0.7;
        public const double CounterTop = 0.9;
        public const double RangeDepth = 1.0;
        public const double ApparatusLength = 2.0;

        /// <summary>A berth's box: its footprint and its height (RoomDressing.BERTH, CabinDressing.BERTH_RISE).</summary>
        public const double BerthLength = 1.9;
        public const double BerthWidth = 0.7;
        public const double BerthRise = 0.44;

        /// <summary>A table at least this many times as long as it is wide is a mess table's.</summary>
        public const double Long = 2.0;

        /// <summary>A box in a bath this wide or wider is its pool.</summary>
        public const double PoolWidth = 2.0;

        /// <summary>How near the deck a box stands on a hatch opening lies, to be its cover.</summary>
        public const double HatchAt = 0.1;

        /// <summary>A seat faces the nearest table within this of its middle; a settee this near its room's side stands back to it.</summary>
        public const double SeatReach = 1.6;
        public const double BackReach = 0.25;

        /// <summary>Sides of a room this near as near as the nearest, which a piece against a wall may stand back to.</summary>
        public const double WallTie = 0.05;

        /// <summary>The name her data gives a box of each kind of furniture (ShipBlocker.Name), in FurnitureKind's order.</summary>
        private static readonly string[] Names =
        {
            "table", "card_table", "writing_desk", "mess_table", "bench", "settee", "armchair", "counter", "range",
            "apparatus", "stores", "berth", "water_closet", "bathtub", "wash_basin", "linen_shelves", "bake_oven",
        };

        /// <summary>An unnamed room narrower than this is a passage; one below her main deck this big a hold.</summary>
        public const double Corridor = 1.8;
        public const double HoldArea = 40.0;

        /// <summary>One piece of furniture: its box, the room it stands in, what it is, and the way it faces in her plan.</summary>
        public sealed class Piece
        {
            public ShipBlocker Blocker = null!;
            public ShipRoom Room = null!;
            public FurnitureKind Kind;

            /// <summary>The way out of its front, a unit vector of her plan (x, z): a seat's, a desk's; along one of the box's axes.</summary>
            public Vec2 Facing;
        }

        private enum Use
        {
            Furnished,
            Own,
            Dining,
            Bath,
        }

        private enum Style
        {
            Other,
            Smoking,
            Reading,
        }

        /// <summary>
        /// RoomDressing.NAMED in its order, each word with what its kind does with the boxes on
        /// the floor: furnishes them, keeps them as its own (ENGINE, HOLD, SHAFT, LOCKER), or
        /// furnishes them its way (DINING's mess tables, BATH's pool).
        /// </summary>
        private static readonly (string Word, Use Use)[] Words =
        {
            ("dining", Use.Dining), ("staircase", Use.Furnished), ("deck corridor", Use.Furnished),
            ("berths", Use.Furnished), ("quarters", Use.Furnished), ("cabins", Use.Furnished),
            ("stateroom", Use.Furnished), ("printer's room", Use.Furnished), ("'s room", Use.Furnished),
            ("s' room", Use.Furnished), ("'s cabin", Use.Furnished), ("s' cabin", Use.Furnished), ("third-class room", Use.Furnished), ("hospital", Use.Furnished),
            ("'s mess", Use.Furnished), ("s' mess", Use.Furnished), ("sitting room", Use.Furnished),
            ("lavatory", Use.Furnished), ("pantry", Use.Furnished), ("servery", Use.Furnished),
            ("cloak room", Use.Furnished), ("darkroom", Use.Furnished), ("marconi room", Use.Furnished),
            ("silent room", Use.Furnished), ("chart room", Use.Furnished), ("navigating room", Use.Furnished),
            ("vestibule", Use.Furnished), ("tank room", Use.Furnished), ("machinery room", Use.Furnished),
            ("galley", Use.Furnished), ("gymnasium", Use.Furnished), ("office", Use.Furnished),
            ("shop", Use.Furnished), ("surgery", Use.Furnished), ("lamp room", Use.Furnished),
            ("linen room", Use.Furnished), ("drying room", Use.Furnished), ("potato", Use.Furnished),
            ("ash place", Use.Furnished), ("instrument room", Use.Furnished), ("wardrobe room", Use.Furnished),
            ("bake", Use.Furnished), ("bread room", Use.Furnished), ("vegetable", Use.Furnished),
            ("larder", Use.Furnished), ("knives", Use.Furnished), ("cold store", Use.Furnished),
            ("wash place", Use.Furnished), ("w.c.", Use.Furnished), ("t.r.s.", Use.Furnished),
            ("room marked l", Use.Furnished), ("café", Use.Furnished), ("restaurant", Use.Furnished),
            ("lounge", Use.Furnished), ("smoking", Use.Furnished), ("reading", Use.Furnished),
            ("reception", Use.Furnished), ("entrance", Use.Furnished), ("general room", Use.Furnished),
            ("open space", Use.Furnished), ("library", Use.Furnished), ("double bottom", Use.Furnished),
            ("side passage", Use.Furnished), ("peak tank", Use.Furnished), ("passage", Use.Furnished),
            ("ladder", Use.Furnished), ("stair", Use.Furnished), ("landing", Use.Furnished),
            ("shaft tunnel", Use.Own), ("steering gear", Use.Furnished), ("chain locker", Use.Own),
            ("car deck", Use.Furnished), ("store", Use.Own), ("bunker", Use.Own), ("coal", Use.Own),
            ("coke", Use.Own), ("engine", Use.Own), ("stokehold", Use.Own), ("dynamo", Use.Own),
            ("hold", Use.Own), ("baggage", Use.Own), ("mail room", Use.Own), ("wheelhouse", Use.Furnished),
            ("corridor", Use.Furnished), ("road", Use.Furnished), ("bar", Use.Furnished),
            ("saloon", Use.Furnished), ("boiler", Use.Furnished), ("bath", Use.Bath), ("court", Use.Furnished),
        };

        /// <summary>LinerPublic.STYLES in its order, as far as a table's kind reads it.</summary>
        private static readonly (string Word, Style Style)[] Styles =
        {
            ("third-class entrance", Style.Other), ("third-class smoking", Style.Other), ("staircase", Style.Other),
            ("entrance", Style.Other), ("smoking", Style.Smoking), ("lounge", Style.Other),
            ("reading", Style.Reading), ("library", Style.Reading),
        };

        /// <summary>A crew's room sits at mess tables; a working space keeps its stores in stacks.</summary>
        private const string Crew = "quarters";
        private const string Working = "working";

        /// <summary>Every piece of furniture of a layout, room by room in her rooms' order.</summary>
        public static List<Piece> Of(ShipLayout layout)
        {
            List<ShipBlocker> boxes = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Box && !IsWall(blocker))
                {
                    boxes.Add(blocker);
                }
            }

            List<Piece> found = new List<Piece>();
            HashSet<ShipBlocker> taken = new HashSet<ShipBlocker>();
            foreach (ShipRoom room in layout.Rooms)
            {
                Use use = UseOf(room, boxes);
                if (use == Use.Own)
                {
                    continue;
                }

                List<Piece> pieces = new List<Piece>();
                foreach (ShipBlocker blocker in boxes)
                {
                    FurnitureKind? named = Named(blocker.Name);
                    if (taken.Contains(blocker) || blocker.Top - blocker.Bottom > FurnitureHeight || (named == null && blocker.Name.Length != 0)
                        || !Stands(blocker, room) || IsHatchCover(layout, blocker)
                        || (use == Use.Bath && Math.Min(blocker.Area.Size.X, blocker.Area.Size.Y) >= PoolWidth))
                    {
                        continue;
                    }

                    taken.Add(blocker);
                    pieces.Add(new Piece { Blocker = blocker, Room = room, Kind = named ?? KindOf(blocker, room, use == Use.Dining) });
                }

                foreach (Piece piece in pieces)
                {
                    piece.Facing = FacingOf(piece, pieces);
                }

                found.AddRange(pieces);
            }

            return found;
        }

        /// <summary>The kind of furniture a blocker's name names, or null for a name of none (or none at all).</summary>
        public static FurnitureKind? Named(string name)
        {
            int at = Array.IndexOf(Names, name);
            return at < 0 ? (FurnitureKind?)null : (FurnitureKind)at;
        }

        /// <summary>The name her data gives a box of a kind.</summary>
        public static string NameOf(FurnitureKind kind)
        {
            return Names[(int)kind];
        }

        /// <summary>Whether a kind stands against its room's wall, facing out of it: the washroom's, the linen room's and the bakery's.</summary>
        public static bool AgainstAWall(FurnitureKind kind)
        {
            return kind == FurnitureKind.WaterCloset || kind == FurnitureKind.Bathtub || kind == FurnitureKind.WashBasin
                || kind == FurnitureKind.LinenShelves || kind == FurnitureKind.BakeOven;
        }

        /// <summary>Whether a blocker is a wall: a box no thicker than WallMax either way.</summary>
        public static bool IsWall(ShipBlocker blocker)
        {
            return blocker.Shape == ShipBlocker.BlockerShape.Box && Math.Min(blocker.Area.Size.X, blocker.Area.Size.Y) <= WallMax;
        }

        /// <summary>What a box of a room is, by its height and its footprint, and a table by its room (in a dining saloon when dining).</summary>
        public static FurnitureKind KindOf(ShipBlocker blocker, ShipRoom room, bool dining)
        {
            double height = blocker.Top - blocker.Bottom;
            Vec2 size = blocker.Area.Size;
            double longer = Math.Max(size.X, size.Y);
            double shorter = Math.Min(size.X, size.Y);
            string named = room.Name.ToLowerInvariant();
            if (Math.Abs(longer - BerthLength) < Sliver && Math.Abs(shorter - BerthWidth) < Sliver && Math.Abs(height - BerthRise) < Sliver)
            {
                return FurnitureKind.Berth;
            }

            if (height <= BenchTop + Sliver)
            {
                if (longer <= ArmchairSide)
                {
                    return FurnitureKind.Armchair;
                }

                return shorter >= SetteeDepth ? FurnitureKind.Settee : FurnitureKind.Bench;
            }

            if (height < CounterTop - Sliver)
            {
                if ((dining || named.Contains(Crew)) && longer >= Long * shorter)
                {
                    return FurnitureKind.MessTable;
                }

                Style style = StyleOf(named);
                return style == Style.Smoking ? FurnitureKind.CardTable : (style == Style.Reading ? FurnitureKind.WritingDesk : FurnitureKind.Table);
            }

            if (longer <= ApparatusLength)
            {
                return named.Contains(Working) ? FurnitureKind.Stores : FurnitureKind.Apparatus;
            }

            return shorter >= RangeDepth ? FurnitureKind.Range : FurnitureKind.Counter;
        }

        /// <summary>Whether a box stands on a room's floor with its middle inside it.</summary>
        private static bool Stands(ShipBlocker blocker, ShipRoom room)
        {
            return Math.Abs(blocker.Bottom - room.FloorHeight) < OnFloor && room.Area.HasPoint(blocker.Area.GetCenter());
        }

        private static Use UseOf(ShipRoom room, List<ShipBlocker> boxes)
        {
            string named = room.Name.ToLowerInvariant().Replace("officer", string.Empty).Replace("engineer", string.Empty);
            foreach ((string word, Use use) in Words)
            {
                if (named.Contains(word))
                {
                    return use;
                }
            }

            // A room her data names for none of them: an engine room by its machinery, a hold by its size below her main deck.
            foreach (ShipBlocker blocker in boxes)
            {
                if (blocker.Top - blocker.Bottom > FurnitureHeight && Stands(blocker, room))
                {
                    return Use.Own;
                }
            }

            Vec2 size = room.Area.Size;
            if (Math.Min(size.X, size.Y) < Corridor)
            {
                return Use.Furnished;
            }

            return room.FloorHeight < 0.0 && size.X * size.Y >= HoldArea ? Use.Own : Use.Furnished;
        }

        /// <summary>Whether a room's seats are in leather: a smoking room's (FurnitureDressing._coverings).</summary>
        public static bool Leathered(ShipRoom room)
        {
            return StyleOf(room.Name.ToLowerInvariant()) == Style.Smoking;
        }

        private static Style StyleOf(string named)
        {
            foreach ((string word, Style style) in Styles)
            {
                if (named.Contains(word))
                {
                    return style;
                }
            }

            return Style.Other;
        }

        /// <summary>Whether a box stands over one of her structure's hatch openings, at its deck: the hatch's cover.</summary>
        private static bool IsHatchCover(ShipLayout layout, ShipBlocker blocker)
        {
            if (layout.Structure == null)
            {
                return false;
            }

            Rect2 area = blocker.Area.Grow(Sliver);
            foreach (ShipOpening opening in layout.Structure.Openings)
            {
                if (opening.Kind == ShipOpening.OpeningKind.Hatch && Math.Abs(opening.Centre.Y - blocker.Bottom) <= HatchAt
                    && area.HasPoint(new Vec2(opening.Centre.X, opening.Centre.Z)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsTable(FurnitureKind kind)
        {
            return kind == FurnitureKind.Table || kind == FurnitureKind.CardTable || kind == FurnitureKind.WritingDesk || kind == FurnitureKind.MessTable;
        }

        /// <summary>
        /// The way a piece faces (FurnitureDressing.facing_of, front_of): a settee with its back
        /// to its room's side within BackReach, across its length; else a seat toward the nearest
        /// table within SeatReach; else away from its room's nearest side. A writing desk faces
        /// out of the long side that has more of the room before it; a piece against a wall out
        /// of it (OutOfItsWall); anything else across its length.
        /// </summary>
        private static Vec2 FacingOf(Piece piece, List<Piece> pieces)
        {
            Rect2 area = piece.Blocker.Area;
            Rect2 sides = piece.Room.Area;
            Vec2 middle = area.GetCenter();
            bool alongX = area.Size.X >= area.Size.Y;
            Vec2 across = alongX ? new Vec2(0.0, 1.0) : new Vec2(1.0, 0.0);
            if (piece.Kind == FurnitureKind.WritingDesk)
            {
                double half = Math.Abs(across.Dot(area.Size)) * 0.5;
                double ahead = SideOff(sides, middle + (across * half), across);
                double behind = SideOff(sides, middle - (across * half), -across);
                return ahead >= behind ? across : -across;
            }

            if (AgainstAWall(piece.Kind))
            {
                return OutOfItsWall(piece);
            }

            if (piece.Kind != FurnitureKind.Settee && piece.Kind != FurnitureKind.Armchair)
            {
                return across;
            }

            bool settee = piece.Kind == FurnitureKind.Settee;
            Vec2[] ways = settee
                ? new[] { across, -across }
                : new[] { new Vec2(1.0, 0.0), new Vec2(-1.0, 0.0), new Vec2(0.0, 1.0), new Vec2(0.0, -1.0) };
            if (settee)
            {
                foreach (Vec2 way in ways)
                {
                    Vec2 back = middle - (way * (Math.Abs(way.Dot(area.Size)) * 0.5));
                    if (SideOff(sides, back, -way) <= BackReach)
                    {
                        return way;
                    }
                }
            }

            double nearest = double.PositiveInfinity;
            Vec2 toward = new Vec2(0.0, 0.0);
            foreach (Piece other in pieces)
            {
                if (!IsTable(other.Kind))
                {
                    continue;
                }

                Vec2 apart = other.Blocker.Area.GetCenter() - middle;
                if (apart.Length() < Math.Min(nearest, SeatReach))
                {
                    nearest = apart.Length();
                    toward = apart;
                }
            }

            if (toward.X != 0.0 || toward.Y != 0.0)
            {
                Vec2 best = ways[0];
                foreach (Vec2 way in ways)
                {
                    if (way.Dot(toward) > best.Dot(toward))
                    {
                        best = way;
                    }
                }

                return best;
            }

            Vec2 away = ways[0];
            double closest = double.PositiveInfinity;
            foreach (Vec2 way in ways)
            {
                Vec2 back = middle - (way * (Math.Abs(way.Dot(area.Size)) * 0.5));
                double off = SideOff(sides, back, -way);
                if (off < closest)
                {
                    closest = off;
                    away = way;
                }
            }

            return away;
        }

        /// <summary>
        /// The way out of the side of a piece nearest its room's side behind it (the Rust game's
        /// room_furniture::out_of_its_wall); of sides as near within WallTie, the one that makes it
        /// as deep as its model was made (FurnitureFittings.Made), so a WC in a corner faces out of
        /// the wall its cistern is on.
        /// </summary>
        private static Vec2 OutOfItsWall(Piece piece)
        {
            Rect2 area = piece.Blocker.Area;
            Vec2 middle = area.GetCenter();
            double made = FurnitureFittings.Made(piece.Kind).y;
            Vec2[] ways = { new Vec2(1.0, 0.0), new Vec2(-1.0, 0.0), new Vec2(0.0, 1.0), new Vec2(0.0, -1.0) };
            double Off(Vec2 way)
            {
                Vec2 back = middle - (way * (Math.Abs(way.Dot(area.Size)) * 0.5));
                return SideOff(piece.Room.Area, back, -way);
            }

            double nearest = double.PositiveInfinity;
            foreach (Vec2 way in ways)
            {
                nearest = Math.Min(nearest, Off(way));
            }

            Vec2 best = ways[0];
            double misfit = double.PositiveInfinity;
            foreach (Vec2 way in ways)
            {
                double depth = Math.Abs(way.Dot(area.Size));
                if (Off(way) <= nearest + WallTie && Math.Abs(depth - made) < misfit)
                {
                    misfit = Math.Abs(depth - made);
                    best = way;
                }
            }

            return best;
        }

        /// <summary>How far a point stands from a rectangle's edge the way a unit vector points.</summary>
        private static double SideOff(Rect2 sides, Vec2 point, Vec2 outward)
        {
            if (outward.X > 0.0)
            {
                return sides.End.X - point.X;
            }

            if (outward.X < 0.0)
            {
                return point.X - sides.Position.X;
            }

            return outward.Y > 0.0 ? sides.End.Y - point.Y : point.Y - sides.Position.Y;
        }
    }
}
