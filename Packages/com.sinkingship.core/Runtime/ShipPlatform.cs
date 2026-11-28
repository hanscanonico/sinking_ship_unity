namespace SinkingShip.Core
{
    /// <summary>
    /// A flat, standable rectangle in ship space (D6): x toward the bow, z to
    /// starboard, at a height above the main deck.
    /// </summary>
    public sealed class ShipPlatform
    {
        /// <summary>How far off an edge a railing's end may lie and still be on it.</summary>
        public const double Edge = 0.001;

        /// <summary>
        /// What the deck is called, for people reading the data and the tests, and what a
        /// scenario's collapse names it by (D7).
        /// </summary>
        public string Name = "";

        /// <summary>The rectangle in the ship's x/z plane: position is its (x, z) minimum corner.</summary>
        public Rect2 Area;
        public double Height;

        /// <summary>
        /// A slab, its underside at its height whatever stands under it: a face of the ship
        /// turned to a floor (Faces), whose solid is a blocker of its own. Else a deck over
        /// none is the top of the hull, solid all the way down (Surfaces).
        /// </summary>
        public bool Slab;

        /// <summary>
        /// Fitted inside her lines: her hull (ShipHull) is lofted round her decks and what
        /// stood in her before, never round this, which stands where her hull already lets it
        /// (#148). No rule reads it; bots leave it out of her deck area (WalkGraph).
        /// </summary>
        public bool Fitted;

        public bool Contains(double x, double z)
        {
            return x >= Area.Position.X && x <= Area.End.X && z >= Area.Position.Y && z <= Area.End.Y;
        }

        /// <summary>
        /// Whether the segment from one point to another (x/z) lies along one of
        /// this platform's four edges, to within float precision: an edge's end is its
        /// corner plus its size, which single precision does not always land exactly.
        /// </summary>
        public bool EdgeHolds(Vec2 from, Vec2 to)
        {
            Rect2 reach = Area.Grow(Edge);
            if (!reach.HasPoint(from) || !reach.HasPoint(to))
            {
                return false;
            }

            foreach (double x in new[] { Area.Position.X, Area.End.X })
            {
                if (SimMath.IsEqualApprox(from.X, x) && SimMath.IsEqualApprox(to.X, x))
                {
                    return true;
                }
            }

            foreach (double z in new[] { Area.Position.Y, Area.End.Y })
            {
                if (SimMath.IsEqualApprox(from.Y, z) && SimMath.IsEqualApprox(to.Y, z))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A platform as this one is, its own: what a piece of her cuts (Pieces.Cut).</summary>
        public ShipPlatform Copy()
        {
            return (ShipPlatform)MemberwiseClone();
        }
    }
}
