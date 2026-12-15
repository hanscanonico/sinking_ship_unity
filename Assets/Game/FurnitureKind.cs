namespace SinkingShip.Game
{
    /// <summary>
    /// What a low box on a room's floor is drawn as (RoomFurniture): the Godot game's
    /// FurnitureDressing.Piece, with the tables told apart by the room they stand in and a
    /// working space's apparatus its stack of stores — or, whatever its shape, the kind its
    /// blocker's name names (RoomFurniture.Named, the Rust game's ADR 0123): the last five are
    /// only ever named.
    /// </summary>
    public enum FurnitureKind
    {
        /// <summary>A table under its white cloth.</summary>
        Table,

        /// <summary>A smoking room's table, under its baize.</summary>
        CardTable,

        /// <summary>A reading and writing room's table: a writing desk facing into the room.</summary>
        WritingDesk,

        /// <summary>A long table in a crew's room or a dining saloon: a bare board on trestles, its benches under it.</summary>
        MessTable,

        /// <summary>A long low seat: a slatted bench on iron standards.</summary>
        Bench,

        /// <summary>A low seat as deep as a body sits: a settee, its back to its room's side or its table.</summary>
        Settee,

        /// <summary>A low seat no larger than a chair: an armchair facing its table.</summary>
        Armchair,

        /// <summary>A tall, narrow piece: a counter under a teak top.</summary>
        Counter,

        /// <summary>A tall, deep piece: a galley range.</summary>
        Range,

        /// <summary>A tall, short piece: a gymnasium's apparatus.</summary>
        Apparatus,

        /// <summary>The apparatus's shape in a working space: its stores, in stacked crates.</summary>
        Stores,

        /// <summary>A berth's box.</summary>
        Berth,

        /// <summary>A WC: a glazed pan under a mahogany seat, its cistern on the wall behind it.</summary>
        WaterCloset,

        /// <summary>A roll-top bath on its feet, its taps at its head.</summary>
        Bathtub,

        /// <summary>A glazed basin on its pedestal before a splashback.</summary>
        WashBasin,

        /// <summary>An open press of shelves stacked with folded linen, in bays.</summary>
        LinenShelves,

        /// <summary>A baker's oven, its iron front and two doors.</summary>
        BakeOven,
    }
}
