namespace SinkingShip.Core
{
    /// <summary>
    /// The sim's only clock (D2): a duration is a count of ticks at a fixed 30 Hz.
    /// Data is authored in seconds and converted here, once per match. Rate is code, not
    /// tuning: changing it moves every timing, the wire format and the goldens.
    /// </summary>
    public static class Ticks
    {
        public const int Rate = 30;

        public const double SecondsPerTick = 1.0 / Rate;

        /// <summary>Rounds half away from zero, so 0.25 s is 8 ticks and -0.25 s is -8.</summary>
        public static int FromSeconds(double seconds) => (int)SimMath.RoundHalfAway(seconds * Rate);

        public static double ToSeconds(int ticks) => (double)ticks / Rate;
    }
}
