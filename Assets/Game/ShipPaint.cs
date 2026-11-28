namespace SinkingShip.Game
{
    /// <summary>The paints a ship is drawn in: one submesh and one material each, in this order.</summary>
    public enum ShipPaint
    {
        /// <summary>The planks of a deck's top.</summary>
        Deck,

        /// <summary>A deck's underside and her shell's inside: white paint.</summary>
        Ceiling,

        /// <summary>Houses, walls and hatches: painted steel.</summary>
        House,

        /// <summary>Her topsides, over the boot line.</summary>
        Hull,

        /// <summary>Her bottom, under the boot line: red oxide.</summary>
        HullBottom,

        /// <summary>Funnels.</summary>
        Funnel,

        /// <summary>Railings, ladders and masts: bare dark steel.</summary>
        Steel,

        /// <summary>Stair treads.</summary>
        Tread,
    }
}
