namespace SinkingShip.Game
{
    /// <summary>
    /// What a room of hers is (RoomKinds): the Godot game's RoomDressing.Kind, in its order. A
    /// liner's own kinds — a dining saloon, a public room, a grand staircase's landing, a
    /// first-class corridor, a room of the ship's service, a block of berths, a boiler room, a
    /// bath, a squash court — come by name; the rest by name or by shape.
    /// </summary>
    public enum RoomKind
    {
        /// <summary>A narrow room that opens onto two rooms or more, or one named a passage, a corridor, a stair.</summary>
        Passage,

        /// <summary>A narrow room too small for furniture that opens onto fewer.</summary>
        Cuddy,

        /// <summary>An engine room or a stokehold: by name, or by the machinery standing in it.</summary>
        Engine,

        /// <summary>A hold, a store, a bunker: by name, or a large room below her main deck.</summary>
        Hold,

        /// <summary>A small room below her main deck.</summary>
        Steerage,

        /// <summary>Her wheelhouse: by name, or a small room on her top floor when none is named.</summary>
        Helm,

        /// <summary>A large room over her main deck, a mess, a bar, a suite's sitting room.</summary>
        Saloon,

        /// <summary>A small room over her main deck, a stateroom, a crew's or an officer's own room.</summary>
        Cabin,

        /// <summary>A liner's dining saloon.</summary>
        Dining,

        /// <summary>A liner's public room: her lounges, smoking and reading rooms, restaurant, café, entrances.</summary>
        Public,

        /// <summary>A landing of her grand staircase.</summary>
        Staircase,

        /// <summary>A first-class corridor: a deck corridor.</summary>
        FirstCorridor,

        /// <summary>A room of her service: a galley, a pantry, a lavatory, an office, a shop.</summary>
        Service,

        /// <summary>A block of berths: third class's, the officers' and the crew's quarters, a hospital.</summary>
        Berths,

        /// <summary>A liner's boiler room.</summary>
        Boiler,

        /// <summary>A bath: the Turkish bath, the swimming bath, a bathroom.</summary>
        Bath,

        /// <summary>A squash court.</summary>
        Squash,

        /// <summary>A tank, a double bottom, a side passage in her old voids, a tank or machinery room.</summary>
        Tank,

        /// <summary>A shaft tunnel.</summary>
        Shaft,

        /// <summary>The steering gear's room.</summary>
        Steering,

        /// <summary>A chain locker.</summary>
        Locker,

        /// <summary>A ferry's vehicle deck.</summary>
        Vehicle,
    }
}
