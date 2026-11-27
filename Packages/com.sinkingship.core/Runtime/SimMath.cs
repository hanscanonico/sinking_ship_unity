using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// The sim's only door to System.Math. Rounding, roots and whole-number helpers give
    /// the same bits on every platform; Sin and Cos are the runtime's, so they are kept
    /// here to be replaced in one place if two machines ever disagree.
    /// </summary>
    public static class SimMath
    {
        public const double Tau = 6.2831853071795864769252867666;

        public const double Pi = 3.1415926535897932384626433833;

        /// <summary>Rounds to the nearest whole number, a half going away from zero.</summary>
        public static double RoundHalfAway(double value) => Math.Round(value, MidpointRounding.AwayFromZero);

        /// <summary>Godot's roundi.</summary>
        public static int RoundToInt(double value) => (int)RoundHalfAway(value);

        public static double Sqrt(double value) => Math.Sqrt(value);

        public static double Sin(double angle) => Math.Sin(angle);

        public static double Cos(double angle) => Math.Cos(angle);

        /// <summary>Two to a whole power, exact.</summary>
        public static double PowerOfTwo(int exponent)
        {
            double value = 1.0;
            for (int i = 0; i < exponent; i++)
            {
                value *= 2.0;
            }

            for (int i = 0; i > exponent; i--)
            {
                value *= 0.5;
            }

            return value;
        }

        /// <summary>The remainder that takes the divisor's sign (Godot's posmod).</summary>
        public static int PosMod(int value, int divisor)
        {
            int remainder = value % divisor;
            if ((remainder < 0 && divisor > 0) || (remainder > 0 && divisor < 0))
            {
                remainder += divisor;
            }

            return remainder;
        }

        public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        public static int Abs(int value) => value < 0 ? -value : value;

        public static int Sign(int value) => value > 0 ? 1 : (value < 0 ? -1 : 0);
    }
}
