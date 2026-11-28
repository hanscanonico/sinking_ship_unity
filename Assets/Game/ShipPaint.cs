namespace SinkingShip.Game
{
    /// <summary>
    /// The paints a ship is drawn in: one submesh and one material each, in this order. The
    /// first of them are what a face is given as it is drawn; the last are what a face inside
    /// her takes from the room it looks into (ShipDrawing.Coat).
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
    }
}
