namespace SinkingShip.Game
{
    /// <summary>
    /// The paints a ship is drawn in: one submesh and one material each, in this order. The
    /// first of them are what a face is given as it is drawn; the last are what a face inside
    /// her takes from the room it looks into (RoomLining, ShipDrawing.Line).
    /// </summary>
    public enum ShipPaint
    {
        /// <summary>The planks of a weather deck's top.</summary>
        Deck,

        /// <summary>A deck's underside and her shell's inside: white-painted plate.</summary>
        Ceiling,

        /// <summary>Houses, walls and hatches: white-painted plate.</summary>
        House,

        /// <summary>Her topsides, over the boot line: black.</summary>
        Hull,

        /// <summary>Her bottom, under the boot line: red oxide.</summary>
        HullBottom,

        /// <summary>A funnel: buff.</summary>
        Funnel,

        /// <summary>A funnel's top: black.</summary>
        FunnelTop,

        /// <summary>Ladders, stair stringers, masts and deck gear: dark painted iron.</summary>
        Steel,

        /// <summary>Stair treads and crates: worn planks.</summary>
        Tread,

        /// <summary>Railings: white painted iron.</summary>
        Rail,

        /// <summary>The walls and deckhead of a room people live in: white matchboard.</summary>
        CabinWall,

        /// <summary>The floor of a room people live in: dark boards.</summary>
        CabinFloor,

        /// <summary>The sides, bulkheads and deckhead of a hold, a store or a tank: worn steel.</summary>
        HoldWall,

        /// <summary>The floor of a hold or a store: worn planks.</summary>
        HoldFloor,

        /// <summary>The floor of her engine room and stokehold: chequer plate.</summary>
        EngineFloor,

        /// <summary>Dark panelled wood: a cabin's dado, a smoking room's mahogany, a restaurant's walnut, a wheelhouse's teak.</summary>
        Panelling,

        /// <summary>Oak panelling: her grand staircase's landings and her entrances.</summary>
        OakPanelling,

        /// <summary>Pine matchboard: third class's berths.</summary>
        Pine,

        /// <summary>White glazed tile: a bath's walls, a galley's, a pantry's, a lavatory's.</summary>
        WallTile,

        /// <summary>Chequered floor tile: a bath's floor.</summary>
        FloorTile,

        /// <summary>Red quarry tile: the floor of a room of her service.</summary>
        QuarryTile,

        /// <summary>Red carpet: a first-class corridor, dining saloon or public room.</summary>
        Carpet,

        /// <summary>The walls and deckhead of her engine and boiler rooms, shaft tunnel and steering gear: grey-green plate.</summary>
        EngineWall,

        /// <summary>A hold's sides, bulkheads and deckhead: rough timber.</summary>
        HoldLining,
    }
}
