using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// The sim's only door to System.Math: every function here gives the same bits on every
    /// platform the game runs on. Nothing else in the sim calls Math or MathF.
    /// </summary>
    public static class SimMath
    {
        /// <summary>Rounds to the nearest whole number, a half going away from zero.</summary>
        public static double RoundHalfAway(double value) => Math.Round(value, MidpointRounding.AwayFromZero);
    }
}
