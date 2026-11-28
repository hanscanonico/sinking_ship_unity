namespace SinkingShip.Core
{
    /// <summary>
    /// A railing span along one platform's edge, in ship space (D6). A gap in a
    /// railing is simply where no span runs.
    /// </summary>
    public sealed class ShipRailing
    {
        /// <summary>
        /// The platform, by its index in ShipLayout.Platforms, whose edge this
        /// span runs along.
        /// </summary>
        public int Platform;

        /// <summary>The span's ends in the ship's x/z plane, both on that platform's edge.</summary>
        public Vec2 From;
        public Vec2 To;

        /// <summary>A railing as this one is, its own: what a piece of her cuts (Pieces.Cut).</summary>
        public ShipRailing Copy()
        {
            return (ShipRailing)MemberwiseClone();
        }
    }
}
