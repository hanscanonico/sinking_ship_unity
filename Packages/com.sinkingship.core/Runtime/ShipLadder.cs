namespace SinkingShip.Core
{
    /// <summary>
    /// A boarding ladder down the side of the ship (D6, SH5): a stretch of one
    /// platform's edge that a swimmer can climb up onto it from the sea, however high
    /// the platform stands. Nothing else uses it — a body on deck never climbs down one.
    /// </summary>
    public sealed class ShipLadder
    {
        /// <summary>The platform, by its index in ShipLayout.Platforms, it climbs up to.</summary>
        public int Platform;

        /// <summary>The stretch's ends in the ship's x/z plane, both on that platform's edge.</summary>
        public Vec2 From;
        public Vec2 To;

        /// <summary>A ladder as this one is, its own: what a piece of her cuts (Pieces.Cut).</summary>
        public ShipLadder Copy()
        {
            return (ShipLadder)MemberwiseClone();
        }
    }
}
