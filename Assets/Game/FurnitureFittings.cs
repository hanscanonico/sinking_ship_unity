using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The furniture of her rooms, on every box RoomFurniture says is a piece of it: the
    /// model of its kind (tools/models/furniture.py) set down on the box's foot and scaled
    /// along each of its axes to the box, so its sides stand where the box's do and its top
    /// is the box's (D6) — but an upholstered seat's arms and back, which stand over its seat
    /// under a step, as the Godot game's (FurnitureDressing). A long piece is so many of its
    /// bays (a counter's, a range's), or a part drawn out along it with its standards or its
    /// legs set at their spacing, unscaled along it (a bench, a laid table), so nothing is
    /// stretched past its look; a working space's stores are crates across the box and one
    /// on another to its top. A seat faces its table or its room, a writing desk into its room
    /// (RoomFurniture.Piece.Facing), and a smoking room's seats are in leather. A table is a
    /// top on turned legs: laid, its cloth falls Drop from its top and its legs show under
    /// it, in a room passengers dine or sit in (Laid); anywhere else — a mess, a crew's room —
    /// it is a bare board of scrubbed deal, Board thick (the Godot game hangs
    /// every cloth to HEM over the floor, a block). A box her data names for a WC, a bath, a
    /// basin, linen shelves or a baker's oven is that model (tools/models/furnishings.py, the
    /// Rust game's ADR 0123), its back to its wall, linen shelves in bays; and a partition her
    /// data stands between two WCs (Partition, its ADR 0150) a panelled mahogany partition, its
    /// box's length, thickness and height. A kit without those models leaves those boxes bare
    /// and still draws the rest. The box is what a body is held off; the model only dresses it.
    /// </summary>
    public static class FurnitureFittings
    {
        public const string Cloth = "table_cloth";
        public const string Bare = "table_board";
        public const string Leg = "table_leg";
        public const string CardTable = "card_table";
        public const string Desk = "writing_desk";
        public const string Mess = "mess_table";
        public const string Seat = "bench_seat";
        public const string BenchEnd = "bench_end";
        public const string Settee = "settee";
        public const string Armchair = "armchair";
        public const string Counter = "counter_bay";
        public const string Range = "range_bay";
        public const string Crate = "stores_crate";
        public const string Apparatus = "apparatus";
        public const string Berth = "berth";
        public const string WaterCloset = "water_closet";
        public const string Bathtub = "bathtub";
        public const string WashBasin = "wash_basin";
        public const string LinenShelves = "linen_shelves";
        public const string BakeOven = "bake_oven";

        /// <summary>The name of a partition her data stands between two WCs, and the part it is drawn as.</summary>
        public const string Partition = "wc_partition";

        /// <summary>Needed at all; the washroom's, linen room's and bakery's parts and the partition (tools/models/furnishings.py) optional.</summary>
        private static readonly string[] Parts =
        {
            Cloth, Bare, Leg, CardTable, Desk, Mess, Seat, BenchEnd, Settee, Armchair, Counter, Range, Crate, Apparatus, Berth,
        };

        /// <summary>The box each part is made to: long (its X), deep (its Y) and high (tools/models/furniture.py).</summary>
        public static readonly Vector3 ClothBox = new Vector3(0.8f, 0.8f, 0.72f);
        public static readonly Vector3 CardTableBox = new Vector3(0.9f, 0.9f, 0.75f);
        public static readonly Vector3 DeskBox = new Vector3(1.2f, 0.65f, 0.76f);
        public static readonly Vector3 MessBox = new Vector3(4.0f, 1.0f, 0.75f);
        public static readonly Vector3 SeatBox = new Vector3(1.0f, 0.5f, 0.45f);
        public static readonly Vector3 SetteeBox = new Vector3(2.0f, 0.8f, 0.45f);
        public static readonly Vector3 ArmchairBox = new Vector3(0.8f, 0.8f, 0.45f);
        public static readonly Vector3 CounterBox = new Vector3(1.0f, 0.7f, 1.0f);
        public static readonly Vector3 RangeBox = new Vector3(1.2f, 1.2f, 0.9f);
        public static readonly Vector3 CrateBox = new Vector3(0.7f, 0.7f, 0.6f);
        public static readonly Vector3 ApparatusBox = new Vector3(1.5f, 0.7f, 1.0f);
        public static readonly Vector3 BerthBox = new Vector3(1.9f, 0.7f, 0.44f);
        public static readonly Vector3 WaterClosetBox = new Vector3(0.5f, 0.7f, 1.0f);
        public static readonly Vector3 BathtubBox = new Vector3(1.7f, 0.75f, 0.6f);
        public static readonly Vector3 WashBasinBox = new Vector3(0.6f, 0.5f, 1.0f);
        public static readonly Vector3 LinenShelvesBox = new Vector3(1.0f, 0.5f, 1.15f);
        public static readonly Vector3 BakeOvenBox = new Vector3(1.6f, 1.2f, 1.2f);

        /// <summary>A partition as made: long (its X), thick (its Y) and high.</summary>
        public static readonly Vector3 PartitionBox = new Vector3(1.2f, 0.06f, 1.8f);

        /// <summary>One piece's (or one bay's) box as its model is made.</summary>
        public static Vector3 Made(FurnitureKind kind)
        {
            switch (kind)
            {
                case FurnitureKind.Table:
                    return ClothBox;
                case FurnitureKind.CardTable:
                    return CardTableBox;
                case FurnitureKind.WritingDesk:
                    return DeskBox;
                case FurnitureKind.MessTable:
                    return MessBox;
                case FurnitureKind.Bench:
                    return SeatBox;
                case FurnitureKind.Settee:
                    return SetteeBox;
                case FurnitureKind.Armchair:
                    return ArmchairBox;
                case FurnitureKind.Counter:
                    return CounterBox;
                case FurnitureKind.Range:
                    return RangeBox;
                case FurnitureKind.Apparatus:
                    return ApparatusBox;
                case FurnitureKind.Stores:
                    return CrateBox;
                case FurnitureKind.Berth:
                    return BerthBox;
                case FurnitureKind.WaterCloset:
                    return WaterClosetBox;
                case FurnitureKind.Bathtub:
                    return BathtubBox;
                case FurnitureKind.WashBasin:
                    return WashBasinBox;
                case FurnitureKind.LinenShelves:
                    return LinenShelvesBox;
                default:
                    return BakeOvenBox;
            }
        }

        /// <summary>The cloth's top and its hem over the floor as made, and a leg's height as made (furniture.py's HEM).</summary>
        public const float ClothHem = 0.15f;
        public const float LegMade = 0.16f;

        /// <summary>How far a laid table's cloth falls from its top; how thick a mess table's bare board is.</summary>
        public const float Drop = 0.16f;
        public const float Board = 0.045f;

        /// <summary>The words in a room's name that lay its tables with a cloth: where passengers dine or sit. Every other table is a bare board.</summary>
        public static readonly string[] LaidWords = { "saloon", "lounge", "dining", "café", "cafe", "restaurant", "sitting room", "stateroom", "smoking", "reading" };

        /// <summary>Whether a room's tables are laid with a cloth (LaidWords) rather than bare boards.</summary>
        public static bool Laid(ShipRoom room)
        {
            string named = room.Name.ToLowerInvariant();
            return Array.Exists(LaidWords, word => named.Contains(word));
        }

        /// <summary>A table's legs: how far in from its cloth's corners, how thick, and how far apart along a long one at most.</summary>
        public const double LegInset = 0.05;
        public const double LegSide = 0.06;
        public const double LegSpan = 2.0;

        /// <summary>A bench's standards: how far in from its ends and how far apart at most; a standard's thickness.</summary>
        public const double EndIn = 0.05;
        public const double EndSpan = 1.8;

        /// <summary>How far over its seat an upholstered seat's back stands (furniture.py): under a step.</summary>
        public const float BackRise = 0.33f;

        /// <summary>One part set down: which, where, in what covering, for which piece.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public Finish? Covered;
            public (Finish From, Finish To)[]? Recoated;
            public RoomFurniture.Piece Piece = null!;
        }

        /// <summary>A partition set down: its box, and the place of its part.</summary>
        public sealed class Partitioned
        {
            public ShipBlocker Blocker = null!;
            public Matrix4x4 Place;
        }

        /// <summary>A laid table's cloth in white damask (Finish.Damask), where the model has plain linen.</summary>
        public static readonly (Finish From, Finish To)[] Damasked = { (Finish.Linen, Finish.Damask) };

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
                if (!fittings.Kit.Has(placed.Part))
                {
                    continue;
                }

                Vec2 middle = placed.Piece.Blocker.Area.GetCenter();
                Vector3 probe = Axes.Point(middle.X, placed.Piece.Blocker.Bottom + 0.3, middle.Y);
                fittings.Add(placed.Part, placed.Place, fittings.Inside(probe), covered: placed.Covered, recoated: placed.Recoated);
            }

            if (!fittings.Kit.Has(Partition))
            {
                return;
            }

            foreach (Partitioned partition in Partitions(fittings.Layout))
            {
                Vec2 middle = partition.Blocker.Area.GetCenter();
                Vector3 probe = Axes.Point(middle.X, partition.Blocker.Bottom + 0.3, middle.Y);
                fittings.Add(Partition, partition.Place, fittings.Inside(probe));
            }
        }

        /// <summary>
        /// Every partition her data stands between two WCs (a box named Partition), its part
        /// along the box's longer side, scaled to its length, thickness and height.
        /// </summary>
        public static List<Partitioned> Partitions(ShipLayout layout)
        {
            List<Partitioned> found = new List<Partitioned>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape != ShipBlocker.BlockerShape.Box || blocker.Name != Partition)
                {
                    continue;
                }

                Rect2 area = blocker.Area;
                Vec2 along = area.Size.X >= area.Size.Y ? new Vec2(1.0, 0.0) : new Vec2(0.0, 1.0);
                Vec2 outward = new Vec2(along.Y, along.X);
                Vector3 size = new Vector3((float)Math.Abs(along.Dot(area.Size)), (float)Math.Abs(outward.Dot(area.Size)), (float)(blocker.Top - blocker.Bottom));
                Vector3 scale = new Vector3(size.x / PartitionBox.x, size.y / PartitionBox.y, size.z / PartitionBox.z);
                found.Add(new Partitioned { Blocker = blocker, Place = At(area.GetCenter(), blocker.Bottom, along, outward, scale) });
            }

            return found;
        }

        /// <summary>The boxes drawn as furniture: those ShipDrawing leaves to these models.</summary>
        public static HashSet<ShipBlocker> Furnished(ShipLayout layout)
        {
            HashSet<ShipBlocker> found = new HashSet<ShipBlocker>();
            foreach (RoomFurniture.Piece piece in RoomFurniture.Of(layout))
            {
                found.Add(piece.Blocker);
            }

            foreach (Partitioned partition in Partitions(layout))
            {
                found.Add(partition.Blocker);
            }

            return found;
        }

        /// <summary>Every part the furniture of a layout is drawn in, each with its place.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            foreach (RoomFurniture.Piece piece in RoomFurniture.Of(layout))
            {
                Place(piece, placed);
            }

            return placed;
        }

        private static void Place(RoomFurniture.Piece piece, List<Placed> placed)
        {
            ShipBlocker blocker = piece.Blocker;
            Rect2 area = blocker.Area;
            Vec2 middle = area.GetCenter();
            Vec2 outward = piece.Facing;
            Vec2 along = new Vec2(Math.Abs(outward.Y), Math.Abs(outward.X));
            float length = (float)Math.Abs(along.Dot(area.Size));
            float depth = (float)Math.Abs(outward.Dot(area.Size));
            float height = (float)(blocker.Top - blocker.Bottom);
            double foot = blocker.Bottom;
            Finish? covered = RoomFurniture.Leathered(piece.Room) ? Finish.Leather : (Finish?)null;

            void Put(string part, Vec2 at, double bottom, Vector3 size, Vector3 made)
            {
                Vector3 scale = new Vector3(size.x / made.x, size.y / made.y, size.z / made.z);
                placed.Add(new Placed { Part = part, Place = At(at, bottom, along, outward, scale), Covered = covered, Piece = piece });
            }

            Vector3 whole = new Vector3(length, depth, height);
            switch (piece.Kind)
            {
                case FurnitureKind.Table:
                    {
                        // Its top: the cloth as made from its hem up, drawn down to so deep a fall,
                        // or a bare board (made Board thick under the cloth's top) as thick.
                        bool bare = !Laid(piece.Room);
                        float top = Mathf.Min(bare ? Board : Drop, height * 0.5f);
                        float made = bare ? Board : ClothBox.z - ClothHem;
                        double bottom = foot + height - (ClothBox.z * top / made);
                        placed.Add(new Placed
                        {
                            Part = bare ? Bare : Cloth,
                            Recoated = bare ? null : Damasked,
                            Place = At(middle, bottom, along, outward, new Vector3(length / ClothBox.x, depth / ClothBox.y, top / made)),
                            Covered = covered,
                            Piece = piece,
                        });
                        foreach (Vec2 spot in Posts(area.Grow(-LegInset), LegSide, LegSpan))
                        {
                            Put(Leg, spot, foot, new Vector3(1f, 1f, height - top + 0.01f), new Vector3(1f, 1f, LegMade));
                        }

                        break;
                    }
                case FurnitureKind.CardTable:
                    Put(CardTable, middle, foot, whole, CardTableBox);
                    break;
                case FurnitureKind.WritingDesk:
                    Put(Desk, middle, foot, whole, DeskBox);
                    break;
                case FurnitureKind.MessTable:
                    Put(Mess, middle, foot, whole, MessBox);
                    break;
                case FurnitureKind.Bench:
                    Put(Seat, middle, foot, whole, SeatBox);
                    int spans = Math.Max(1, (int)Math.Ceiling((length - (2.0 * EndIn)) / EndSpan));
                    for (int index = 0; index <= spans; index++)
                    {
                        double at = -(length * 0.5) + EndIn + ((length - (2.0 * EndIn)) * index / spans);
                        Put(BenchEnd, middle + (along * at), foot, new Vector3(1f, depth, height), new Vector3(1f, SeatBox.y, SeatBox.z));
                    }

                    break;
                case FurnitureKind.Settee:
                    Put(Settee, middle, foot, whole, SetteeBox);
                    break;
                case FurnitureKind.Armchair:
                    Put(Armchair, middle, foot, whole, ArmchairBox);
                    break;
                case FurnitureKind.Counter:
                    Bays(Counter, Math.Max(1, (int)Math.Round(length / CounterBox.x)), CounterBox);
                    break;
                case FurnitureKind.Range:
                    Bays(Range, Math.Max(1, (int)Math.Floor(length / RangeBox.x)), RangeBox);
                    break;
                case FurnitureKind.Apparatus:
                    Put(Apparatus, middle, foot, whole, ApparatusBox);
                    break;
                case FurnitureKind.Berth:
                    Put(Berth, middle, foot, whole, BerthBox);
                    break;
                case FurnitureKind.WaterCloset:
                    Put(WaterCloset, middle, foot, whole, WaterClosetBox);
                    break;
                case FurnitureKind.Bathtub:
                    Put(Bathtub, middle, foot, whole, BathtubBox);
                    break;
                case FurnitureKind.WashBasin:
                    Put(WashBasin, middle, foot, whole, WashBasinBox);
                    break;
                case FurnitureKind.BakeOven:
                    Put(BakeOven, middle, foot, whole, BakeOvenBox);
                    break;
                case FurnitureKind.LinenShelves:
                    Bays(LinenShelves, Math.Max(1, (int)Math.Round(length / LinenShelvesBox.x)), LinenShelvesBox);
                    break;
                case FurnitureKind.Stores:
                    int acrossAlong = Math.Max(1, (int)Math.Round(length / CrateBox.x));
                    int acrossDeep = Math.Max(1, (int)Math.Round(depth / CrateBox.y));
                    int levels = Math.Max(1, (int)Math.Round(height / CrateBox.z));
                    Vector3 cell = new Vector3(length / acrossAlong, depth / acrossDeep, height / levels);
                    for (int i = 0; i < acrossAlong; i++)
                    {
                        for (int j = 0; j < acrossDeep; j++)
                        {
                            Vec2 spot = middle + (along * ((i + 0.5) * cell.x - (length * 0.5))) + (outward * ((j + 0.5) * cell.y - (depth * 0.5)));
                            for (int level = 0; level < levels; level++)
                            {
                                Put(Crate, spot, foot + (level * cell.z), cell, CrateBox);
                            }
                        }
                    }

                    break;
            }

            void Bays(string part, int count, Vector3 made)
            {
                for (int index = 0; index < count; index++)
                {
                    double at = -(length * 0.5) + ((index + 0.5) * length / count);
                    Put(part, middle + (along * at), foot, new Vector3(length / count, depth, height), made);
                }
            }
        }

        /// <summary>
        /// A place on her plan, a height and the piece's two ways in Unity's axes, its model's
        /// front out of the way given; turned, never mirrored, so a piece's ends are its model's.
        /// </summary>
        private static Matrix4x4 At(Vec2 middle, double bottom, Vec2 along, Vec2 outward, Vector3 scale)
        {
            Vector3 at = Axes.Point(middle.X, bottom, middle.Y);
            Vector3 across = Axes.Point(along.X, 0.0, along.Y);
            Vector3 front = Axes.Point(outward.X, 0.0, outward.Y);
            Matrix4x4 place = Fittings.Stand(at, across, front, Vector3.up, scale);
            return place.determinant < 0f ? Fittings.Stand(at, -across, front, Vector3.up, scale) : place;
        }

        /// <summary>
        /// The middles of a table's legs over an area, so thick: one at each corner, and a pair
        /// more every span along a long one (FurnitureDressing._posts).
        /// </summary>
        public static List<Vec2> Posts(Rect2 area, double side, double span)
        {
            Rect2 inner = area.Grow(-side * 0.5);
            bool alongX = inner.Size.X >= inner.Size.Y;
            double length = alongX ? inner.Size.X : inner.Size.Y;
            int spans = Math.Max(1, (int)Math.Ceiling(length / span));
            List<Vec2> spots = new List<Vec2>();
            for (int index = 0; index <= spans; index++)
            {
                double at = length * index / spans;
                if (alongX)
                {
                    spots.Add(new Vec2(inner.Position.X + at, inner.Position.Y));
                    spots.Add(new Vec2(inner.Position.X + at, inner.End.Y));
                }
                else
                {
                    spots.Add(new Vec2(inner.Position.X, inner.Position.Y + at));
                    spots.Add(new Vec2(inner.End.X, inner.Position.Y + at));
                }
            }

            return spots;
        }
    }
}
