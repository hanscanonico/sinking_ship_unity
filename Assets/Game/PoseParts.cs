using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Whether she is still in one piece at a pose. A hull that will break keeps a pose for
    /// each of its pieces all match long (ShipPose.Pieces, the first the whole ship's own), so
    /// what tells she has parted is the pieces she stands in at that tick (ShipPose.Standing):
    /// the whole ship's alone until she breaks. Ask this, never whether she has pieces.
    /// </summary>
    public static class PoseParts
    {
        public static bool Whole(ShipPose pose)
        {
            return pose.Standing.Length == 1 && pose.Standing[0] == 0;
        }
    }
}
