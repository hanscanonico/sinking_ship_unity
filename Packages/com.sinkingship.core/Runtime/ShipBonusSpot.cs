namespace SinkingShip.Core
{
    /// <summary>
    /// A bonus spot of hers (D6, #307): a point on a floor in a room below her main deck —
    /// a room whose floor stands under zero — where a bonus can come aboard, one in each
    /// such room. Her layout puts it there; the seed says which spot and when (BonusPlan).
    /// </summary>
    public sealed class ShipBonusSpot
    {
        /// <summary>Where a bonus there lies, ship-local: a point on its room's floor.</summary>
        public Vec3 Point;

        /// <summary>
        /// The room it lies in, by its index in ShipLayout.Rooms. Left unset, -1, it lies
        /// in none, which ShipLayout.Problems() refuses.
        /// </summary>
        public int Room = -1;
    }
}
