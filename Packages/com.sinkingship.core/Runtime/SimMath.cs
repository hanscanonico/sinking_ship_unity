using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// The sim's only door to System.Math. Rounding, roots and whole-number helpers give
    /// the same bits on every platform; Sin, Cos and Atan2 are the runtime's, so they are kept
    /// here to be replaced in one place if two machines ever disagree.
    /// </summary>
    public static class SimMath
    {
        public const double Tau = 6.2831853071795864769252867666;

        public const double Pi = 3.1415926535897932384626433833;

        /// <summary>Godot's CMP_EPSILON.</summary>
        public const double Epsilon = 0.00001;

        /// <summary>Rounds to the nearest whole number, a half going away from zero.</summary>
        public static double RoundHalfAway(double value) => Math.Round(value, MidpointRounding.AwayFromZero);

        /// <summary>Godot's roundi.</summary>
        public static int RoundToInt(double value) => (int)RoundHalfAway(value);

        /// <summary>Godot's roundi, whole: a 64-bit one.</summary>
        public static long RoundToLong(double value) => (long)RoundHalfAway(value);

        /// <summary>
        /// The 32-bit float nearest a number, a tie going to the even one, as a cast to one
        /// rounds it: worked in whole numbers of the float's last place, so every runtime
        /// agrees. Past the greatest 32-bit float it is infinite.
        /// </summary>
        public static double RoundToSingle(double value)
        {
            if (value == 0.0 || double.IsNaN(value) || double.IsInfinity(value))
            {
                return value;
            }

            int exponent = (int)((BitConverter.DoubleToInt64Bits(value) >> 52) & 0x7FF) - 1023;
            if (exponent < -126)
            {
                exponent = -126;
            }

            double place = PowerOfTwo(exponent - 23);
            double rounded = Math.Round(value / place, MidpointRounding.ToEven) * place;
            if (Math.Abs(rounded) >= PowerOfTwo(128))
            {
                return value > 0.0 ? double.PositiveInfinity : double.NegativeInfinity;
            }

            return rounded;
        }

        public static double Sqrt(double value) => Math.Sqrt(value);

        public static double Sin(double angle) => Math.Sin(angle);

        public static double Cos(double angle) => Math.Cos(angle);

        /// <summary>The runtime's, as Sin and Cos are: an angle read off a rotation, for a label or a pose.</summary>
        public static double Atan2(double y, double x) => Math.Atan2(y, x);

        /// <summary>The runtime's, as Sin and Cos are.</summary>
        public static double Tan(double angle) => Math.Tan(angle);

        /// <summary>The runtime's, as Sin and Cos are: Godot's asin holds its argument within -1…1 first.</summary>
        public static double Asin(double value) => value < -1.0 ? -Pi / 2.0 : (value > 1.0 ? Pi / 2.0 : Math.Asin(value));

        /// <summary>The runtime's, as Sin and Cos are: a cube root of a flow, a share to a power.</summary>
        public static double Pow(double value, double power) => Math.Pow(value, power);

        /// <summary>Godot's deg_to_rad and rad_to_deg.</summary>
        public static double DegToRad(double degrees) => degrees * (Pi / 180.0);

        public static double RadToDeg(double radians) => radians * (180.0 / Pi);

        /// <summary>Godot's signf: 1, -1 or 0.</summary>
        public static double Sign(double value) => value > 0.0 ? 1.0 : (value < 0.0 ? -1.0 : 0.0);

        /// <summary>Godot's is_zero_approx: nearer nothing than a hundred-thousandth.</summary>
        public static bool IsZeroApprox(double value) => Math.Abs(value) < Epsilon;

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

        /// <summary>The least whole number not under the value (Godot's ceili).</summary>
        public static int CeilToInt(double value) => (int)Math.Ceiling(value);

        /// <summary>The greatest whole number not over the value (Godot's floori).</summary>
        public static int FloorToInt(double value) => (int)Math.Floor(value);

        public static double Abs(double value) => Math.Abs(value);

        public static double Floor(double value) => Math.Floor(value);

        /// <summary>Godot's fmod: the remainder with the sign of the dividend.</summary>
        public static double Fmod(double value, double divisor) => value % divisor;

        /// <summary>Godot's angle_difference: the shortest turn from one angle to another.</summary>
        public static double AngleDifference(double from, double to)
        {
            double difference = Fmod(to - from, Tau);
            return Fmod(2.0 * difference, Tau) - difference;
        }

        /// <summary>Godot's minf: the second where the first is not under it, a NaN among them.</summary>
        public static double Min(double a, double b) => a < b ? a : b;

        /// <summary>Godot's maxf: the second where the first is not over it, a NaN among them.</summary>
        public static double Max(double a, double b) => a > b ? a : b;

        public static int Min(int a, int b) => a < b ? a : b;

        public static int Max(int a, int b) => a > b ? a : b;

        /// <summary>Godot's lerpf: from + (to - from) * weight.</summary>
        public static double Lerp(double from, double to, double weight) => from + ((to - from) * weight);

        /// <summary>Godot's clampf.</summary>
        public static double Clamp(double value, double min, double max) =>
            value < min ? min : (value > max ? max : value);

        /// <summary>
        /// Godot's is_equal_approx for two floats: equal, or within a hundred-thousandth
        /// of the first's size, and of one at the least.
        /// </summary>
        public static bool IsEqualApprox(double a, double b)
        {
            if (a == b)
            {
                return true;
            }

            double tolerance = Epsilon * Math.Abs(a);
            if (tolerance < Epsilon)
            {
                tolerance = Epsilon;
            }

            return Math.Abs(a - b) < tolerance;
        }

        public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        public static int Abs(int value) => value < 0 ? -value : value;

        public static int Sign(int value) => value > 0 ? 1 : (value < 0 ? -1 : 0);

        /// <summary>Godot's move_toward: from, moved toward to by delta and never past it.</summary>
        public static double MoveToward(double from, double to, double delta) =>
            Math.Abs(to - from) <= delta ? to : from + (Sign(to - from) * delta);

        public static double Atan(double value) => Math.Atan(value);
    }
}
