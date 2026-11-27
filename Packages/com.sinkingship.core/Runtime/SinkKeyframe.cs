namespace SinkingShip.Core
{
    /// <summary>
    /// One point on a sinking's timeline. Signed, so no end or side is assumed (D7):
    /// positive trim is bow down, positive heel is starboard down.
    /// </summary>
    public sealed class SinkKeyframe
    {
        /// <summary>Seconds after the scenario's start.</summary>
        public double At;

        /// <summary>Metres the pivot has dropped below its level-and-unsunk height.</summary>
        public double Sink;
        public double TrimDeg;
        public double HeelDeg;

        /// <summary>
        /// The name of the phase that begins here, for the HUD's banner; empty carries the
        /// one before on.
        /// </summary>
        public string Phase = "";
    }
}
