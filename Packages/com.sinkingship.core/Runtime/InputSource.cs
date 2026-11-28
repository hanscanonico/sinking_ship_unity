using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// One seat's controller, whatever it is — a local player, a bot, a replay, later a
    /// remote client (D3, D10). MatchRunner asks each for one frame per tick and shows
    /// each the snapshot the tick produced; the sim never learns which kind it is.
    /// </summary>
    public class InputSource
    {
        /// <summary>This seat's frame for a tick, or null to repeat its last one.</summary>
        public virtual InputFrame? NextFrame(int tick)
        {
            return null;
        }

        /// <summary>The snapshot just produced and the ship's pose at it.</summary>
        public virtual void Observe(Dictionary<string, object> snapshot, ShipPose pose)
        {
        }
    }
}
