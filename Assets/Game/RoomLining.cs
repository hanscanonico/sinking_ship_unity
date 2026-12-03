using System;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Each room's lining (Lining), by its kind (RoomKinds) and its name, as the Godot game lines
    /// it (RoomDressing._linings and the liner dressers' linings()): an engine room's grey-green
    /// plate over chequer plate, a hold's rough timber, a wheelhouse panelled in teak, a dining
    /// saloon's white enamel over a panelled dado, a public room's own panelling — mahogany in a
    /// smoking room, walnut in a restaurant, oak on a landing —, a first-class corridor's white
    /// over a dado on a carpet, white glazed tile in a bath and the rooms of her service, pine
    /// in third class's berths; and every other room the ship's own, cream over a dark panelled
    /// dado on boards. And the room a point of her stands in, so a face is painted in the
    /// lining of the room it looks into (ShipDrawing.Line).
    /// </summary>
    public sealed class RoomLining
    {
        /// <summary>How high over its floor a dado rises: the Godot game's cabin finish's rail.</summary>
        public const double DadoHeight = 0.95;

        /// <summary>How far under a point a floor may lie, and over a deckhead it may be, for the point to be in the room.</summary>
        public const double Reach = 0.12;

        /// <summary>The headroom of a room no deck covers, in metres.</summary>
        public const double OpenHead = 4.0;

        /// <summary>A deck lower than this over a room's floor is no deckhead of it.</summary>
        public const double LeastHead = 1.0;

        /// <summary>The ship's own cabin finish: cream matchboard over a dark panelled dado, on boards.</summary>
        public static readonly Lining Cabin = new Lining(ShipPaint.CabinWall, ShipPaint.CabinFloor, ShipPaint.CabinWall, ShipPaint.Panelling);

        /// <summary>Her machinery's: grey-green plate over chequer plate.</summary>
        public static readonly Lining Machinery = new Lining(ShipPaint.EngineWall, ShipPaint.EngineFloor, ShipPaint.EngineWall);

        /// <summary>A hold's: rough timber round and over worn planks.</summary>
        public static readonly Lining Hold = new Lining(ShipPaint.HoldLining, ShipPaint.HoldFloor, ShipPaint.HoldLining);

        /// <summary>A tank's, a store's, a void's: worn steel over worn planks.</summary>
        public static readonly Lining Bare = new Lining(ShipPaint.HoldWall, ShipPaint.HoldFloor, ShipPaint.HoldWall);

        private readonly ShipLayout _layout;
        private readonly RoomIndex _index;
        private readonly RoomKind[] _kinds;
        private readonly double[] _heads;

        /// <summary>Per room and kind of cell, its lining (For), worked out when first asked for: her drawing asks it of every face it paints inside her.</summary>
        private readonly Lining?[] _linings;

        public RoomLining(ShipLayout layout, Func<ShipRoom, int>? doorways = null)
        {
            _layout = layout;
            _index = new RoomIndex(layout);
            _kinds = RoomKinds.Of(layout, doorways);
            _linings = new Lining?[layout.Rooms.Count * FloodCell.KindCount];
            _heads = new double[layout.Rooms.Count];
            for (int room = 0; room < _heads.Length; room++)
            {
                _heads[room] = double.NaN;
            }
        }

        /// <summary>Every room's kind, in her rooms' order.</summary>
        public RoomKind[] Kinds => _kinds;

        /// <summary>
        /// The room a point of her space stands in — over its floor, under its deckhead —, or -1:
        /// of the rooms whose area holds it, the one with the highest floor under it.
        /// </summary>
        public int RoomAt(Vec3 shipPoint)
        {
            int room = _index.RoomAround(shipPoint, Reach);
            if (room == -1 || shipPoint.Y > Head(room) + Reach)
            {
                return -1;
            }

            return room;
        }

        /// <summary>The lining of the room a point stands in, in a cell of a kind; the cell's own where it is in none.</summary>
        public Lining At(Vec3 shipPoint, FloodCell.CellKind cell)
        {
            return In(RoomAt(shipPoint), cell);
        }

        /// <summary>The lining of one of her rooms (RoomAt) in a cell of a kind; the cell's own for -1, no room.</summary>
        public Lining In(int room, FloodCell.CellKind cell)
        {
            if (room == -1)
            {
                return OfCell(cell);
            }

            int slot = (room * FloodCell.KindCount) + (int)cell;
            Lining? kept = _linings[slot];
            if (kept == null)
            {
                kept = For(_kinds[room], _layout.Rooms[room].Name, cell);
                _linings[slot] = kept;
            }

            return kept.Value;
        }

        /// <summary>The lining of one of her rooms, in the cell over the middle of its floor.</summary>
        public Lining OfRoom(int room, CellMap cells)
        {
            ShipRoom of = _layout.Rooms[room];
            Vec2 middle = of.Area.GetCenter();
            int cell = cells.CellAt(new Vec3(middle.X, of.FloorHeight + 1.0, middle.Y));
            FloodCell.CellKind kind = cell == CellMap.None ? FloodCell.CellKind.Accommodation : cells.Structure.Cells[cell].Kind;
            return For(_kinds[room], of.Name, kind);
        }

        /// <summary>The height of the dado rail of the room a point stands in, in her space; NaN where it has no dado.</summary>
        public double DadoAt(Vec3 shipPoint, FloodCell.CellKind cell)
        {
            return DadoIn(RoomAt(shipPoint), cell);
        }

        /// <summary>The height of the dado rail of one of her rooms (RoomAt) in a cell of a kind, in her space; NaN where it has none, or for -1, no room.</summary>
        public double DadoIn(int room, FloodCell.CellKind cell)
        {
            if (room == -1 || In(room, cell).Dado == null)
            {
                return double.NaN;
            }

            return _layout.Rooms[room].FloorHeight + DadoHeight;
        }

        /// <summary>
        /// What a room of a kind and a name lines itself with, in a cell of a kind. A room of no
        /// kind of its own — a passage, a cuddy, a cabin, a saloon, a room in steerage — keeps the
        /// ship's own: cream over a dado where people live, and in her machinery's spaces and her
        /// holds' the cell's (OfCell), where the Godot game's cream walls would stand among boilers.
        /// </summary>
        public static Lining For(RoomKind kind, string name, FloodCell.CellKind cell)
        {
            string named = name.ToLowerInvariant();
            switch (kind)
            {
                case RoomKind.Engine:
                case RoomKind.Boiler:
                case RoomKind.Shaft:
                case RoomKind.Steering:
                    return Machinery;
                case RoomKind.Vehicle:
                    return new Lining(ShipPaint.EngineWall, ShipPaint.EngineWall, ShipPaint.EngineWall);
                case RoomKind.Hold:
                    return Hold;
                case RoomKind.Tank:
                case RoomKind.Locker:
                    return Bare;
                case RoomKind.Helm:
                    return new Lining(ShipPaint.Panelling, ShipPaint.CabinFloor, ShipPaint.CabinWall);
                case RoomKind.Dining:
                    return new Lining(
                        ShipPaint.CabinWall, named.Contains("first") ? ShipPaint.Carpet : ShipPaint.CabinFloor, ShipPaint.CabinWall, ShipPaint.Panelling);
                case RoomKind.Public:
                case RoomKind.Staircase:
                    return Public(named);
                case RoomKind.FirstCorridor:
                    return new Lining(ShipPaint.CabinWall, ShipPaint.Carpet, ShipPaint.CabinWall, ShipPaint.Panelling);
                case RoomKind.Service:
                    // A gymnasium's floor is a chequer of linoleum tiles, not a galley's red quarry
                    // tile: under its two lamps the red stood black down its length (#279).
                    return new Lining(ShipPaint.WallTile, named.Contains("gymnasium") ? ShipPaint.FloorTile : ShipPaint.QuarryTile, ShipPaint.Ceiling);
                case RoomKind.Bath:
                    return new Lining(ShipPaint.WallTile, ShipPaint.FloorTile, ShipPaint.Ceiling);
                case RoomKind.Squash:
                    return new Lining(ShipPaint.CabinWall, ShipPaint.CabinFloor, ShipPaint.Ceiling);
                case RoomKind.Berths:
                    if (named.Contains("officers"))
                    {
                        return Cabin;
                    }

                    return named.Contains("third")
                        ? new Lining(ShipPaint.Pine, ShipPaint.CabinFloor, ShipPaint.CabinWall, ShipPaint.Panelling)
                        : new Lining(ShipPaint.CabinWall, ShipPaint.CabinFloor, ShipPaint.CabinWall);
                default:
                    return OfCell(cell);
            }
        }

        /// <summary>A cell's own lining, for a face in no room: by what her structure says the cell is.</summary>
        public static Lining OfCell(FloodCell.CellKind cell)
        {
            switch (cell)
            {
                case FloodCell.CellKind.Accommodation:
                    return Cabin;
                case FloodCell.CellKind.Machinery:
                    return Machinery;
                default:
                    return Bare;
            }
        }

        /// <summary>
        /// A public room's, by the first of LinerPublic.STYLES its name holds: the panelling the
        /// Godot game draws over its walls, here its lining. Third class's rooms enamel; a landing
        /// and an entrance oak; the smoking room mahogany and the restaurant walnut; the lounge,
        /// the reading room, the reception room and the café pale; a carpet in the first class's.
        /// </summary>
        private static Lining Public(string named)
        {
            if (named.Contains("third-class entrance") || named.Contains("third-class smoking")
                || named.Contains("general room") || named.Contains("open space"))
            {
                return new Lining(ShipPaint.CabinWall, ShipPaint.CabinFloor, ShipPaint.CabinWall);
            }

            if (named.Contains("staircase") || named.Contains("entrance"))
            {
                return new Lining(ShipPaint.OakPanelling, ShipPaint.CabinFloor, ShipPaint.CabinWall);
            }

            if (named.Contains("smoking"))
            {
                return new Lining(ShipPaint.Panelling, ShipPaint.CabinFloor, ShipPaint.CabinWall);
            }

            if (named.Contains("lounge") || named.Contains("reading") || named.Contains("library"))
            {
                return new Lining(ShipPaint.CabinWall, ShipPaint.Carpet, ShipPaint.CabinWall, ShipPaint.OakPanelling);
            }

            if (named.Contains("café"))
            {
                return new Lining(ShipPaint.CabinWall, ShipPaint.CabinFloor, ShipPaint.CabinWall);
            }

            if (named.Contains("restaurant"))
            {
                return new Lining(ShipPaint.Panelling, ShipPaint.Carpet, ShipPaint.CabinWall);
            }

            if (named.Contains("reception"))
            {
                return new Lining(ShipPaint.CabinWall, ShipPaint.Carpet, ShipPaint.CabinWall);
            }

            return Cabin;
        }

        /// <summary>
        /// A room's deckhead: the highest, over its corners and its middle, of the lowest deck
        /// over each at least LeastHead over its floor — or OpenHead over its floor where none is.
        /// </summary>
        private double Head(int index)
        {
            if (!double.IsNaN(_heads[index]))
            {
                return _heads[index];
            }

            ShipRoom room = _layout.Rooms[index];
            Rect2 area = room.Area.Grow(-0.02);
            Vec2[] points = { area.Position, area.End, new Vec2(area.Position.X, area.End.Y), new Vec2(area.End.X, area.Position.Y), area.GetCenter() };
            double head = room.FloorHeight;
            foreach (Vec2 point in points)
            {
                double over = room.FloorHeight + OpenHead;
                foreach (ShipPlatform platform in _layout.Platforms)
                {
                    if (platform.Height >= room.FloorHeight + LeastHead && platform.Height < over && platform.Contains(point.X, point.Y))
                    {
                        over = platform.Height;
                    }
                }

                head = Math.Max(head, over);
            }

            _heads[index] = head;
            return head;
        }
    }
}
