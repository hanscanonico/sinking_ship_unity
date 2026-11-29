using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// The sim's only door to System.Math, and it opens on four functions: Sqrt, Floor,
    /// Ceiling and Abs, which IEEE 754 gives one answer each, on every platform and runtime.
    /// Everything else is worked here from those and from arithmetic — the rounding too —,
    /// and the trigonometry and the power are the sim's own (ExactMath): the runtime's are
    /// its platform's C library's, and two platforms parted on them (issue #24). Add no call
    /// to Math that is not one of the four.
    /// </summary>
    public static class SimMath
    {
        public const double Tau = 6.2831853071795864769252867666;

        public const double Pi = 3.1415926535897932384626433833;

        /// <summary>2^52: a double this size or over is whole.</summary>
        private const double Whole = 4503599627370496.0;

        /// <summary>Godot's CMP_EPSILON.</summary>
        public const double Epsilon = 0.00001;

        /// <summary>Rounds to the nearest whole number, a half going away from zero.</summary>
        public static double RoundHalfAway(double value)
        {
            double size = Math.Abs(value);
            if (!(size < Whole))
            {
                return value;
            }

            double rounded = Math.Floor(size);
            if (size - rounded >= 0.5)
            {
                rounded += 1.0;
            }

            return BitConverter.DoubleToInt64Bits(value) < 0 ? -rounded : rounded;
        }

        /// <summary>Rounds to the nearest whole number, a half going to the even one.</summary>
        public static double RoundHalfEven(double value)
        {
            double size = Math.Abs(value);
            if (!(size < Whole))
            {
                return value;
            }

            double rounded = Math.Floor(size);
            double rest = size - rounded;
            if (rest > 0.5 || (rest == 0.5 && rounded - (2.0 * Math.Floor(rounded * 0.5)) != 0.0))
            {
                rounded += 1.0;
            }

            return BitConverter.DoubleToInt64Bits(value) < 0 ? -rounded : rounded;
        }

        /// <summary>Godot's roundi.</summary>
        public static int RoundToInt(double value) => (int)RoundHalfAway(value);

        /// <summary>Godot's roundi, whole: a 64-bit one.</summary>
        public static long RoundToLong(double value) => (long)RoundHalfAway(value);

        /// <summary>Two to the 128th: the least a number rounds to that no 32-bit float holds.</summary>
        private static readonly double SingleOverflow = PowerOfTwo(128);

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
            double rounded = RoundHalfEven(value / place) * place;
            if (Math.Abs(rounded) >= SingleOverflow)
            {
                return value > 0.0 ? double.PositiveInfinity : double.NegativeInfinity;
            }

            return rounded;
        }

        public static double Sqrt(double value) => Math.Sqrt(value);

        /// <summary>The sim's own (ExactMath), as Cos, Tan, Atan, Atan2, Asin and Pow are: the same bits everywhere.</summary>
        public static double Sin(double angle) => ExactMath.Sin(angle);

        public static double Cos(double angle) => ExactMath.Cos(angle);

        /// <summary>An angle read off a rotation, for a label or a pose.</summary>
        public static double Atan2(double y, double x) => ExactMath.Atan2(y, x);

        public static double Tan(double angle) => ExactMath.Tan(angle);

        /// <summary>Godot's asin holds its argument within -1…1 first.</summary>
        public static double Asin(double value) => value < -1.0 ? -Pi / 2.0 : (value > 1.0 ? Pi / 2.0 : ExactMath.Asin(value));

        /// <summary>A cube root of a flow, a share to a power.</summary>
        public static double Pow(double value, double power) => ExactMath.Pow(value, power);

        /// <summary>Godot's deg_to_rad and rad_to_deg.</summary>
        public static double DegToRad(double degrees) => degrees * (Pi / 180.0);

        public static double RadToDeg(double radians) => radians * (180.0 / Pi);

        /// <summary>Godot's signf: 1, -1 or 0.</summary>
        public static double Sign(double value) => value > 0.0 ? 1.0 : (value < 0.0 ? -1.0 : 0.0);

        /// <summary>Godot's is_zero_approx: nearer nothing than a hundred-thousandth.</summary>
        public static bool IsZeroApprox(double value) => Math.Abs(value) < Epsilon;

        /// <summary>
        /// Two to a whole power, exact: a normal double's written straight in its bits, as the
        /// halvings and doublings would come to; past them, worked out by those.
        /// </summary>
        public static double PowerOfTwo(int exponent)
        {
            if (exponent >= -1022 && exponent <= 1023)
            {
                return BitConverter.Int64BitsToDouble((long)(exponent + 1023) << 52);
            }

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

        /// <summary>Godot's lerp_angle: a weight of the shortest turn from one angle to another.</summary>
        public static double LerpAngle(double from, double to, double weight) => from + (AngleDifference(from, to) * weight);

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

        public static double Atan(double value) => ExactMath.Atan(value);
    }
}
