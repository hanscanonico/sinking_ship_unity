using System;
using System.Globalization;
using System.Numerics;

namespace SinkingShip.Core
{
    /// <summary>How the sim writes a number into a message, the same on every machine.</summary>
    public static class SimText
    {
        /// <summary>A float as GDScript's %s writes it: a whole one with its ".0".</summary>
        public static string Num(double value)
        {
            if (double.IsNaN(value))
            {
                return "nan";
            }

            if (double.IsInfinity(value))
            {
                return value > 0.0 ? "inf" : "-inf";
            }

            string text = value.ToString("R", CultureInfo.InvariantCulture);
            return text.IndexOf('.') < 0 && text.IndexOf('E') < 0 ? text + ".0" : text;
        }

        /// <summary>
        /// A float as GDScript's %.Nf writes it — %+.Nf with plus — to so many decimals: the
        /// number's own digits, exactly, a tie rounded to the even digit as C's printf rounds
        /// it, and its sign the float's own, a zero's too. Worked in whole numbers, so every
        /// runtime writes the same text.
        /// </summary>
        public static string Fixed(double value, int decimals, bool plus = false)
        {
            bool negative = BitConverter.DoubleToInt64Bits(value) < 0;
            string sign = negative ? "-" : (plus ? "+" : "");
            if (double.IsNaN(value))
            {
                return "nan";
            }

            if (double.IsInfinity(value))
            {
                return sign + "inf";
            }

            long bits = BitConverter.DoubleToInt64Bits(value) & 0x7FFFFFFFFFFFFFFFL;
            int exponent = (int)(bits >> 52);
            long mantissa = bits & 0xFFFFFFFFFFFFFL;
            if (exponent == 0)
            {
                exponent = 1;
            }
            else
            {
                mantissa |= 1L << 52;
            }

            // The number is mantissa × 2^(exponent − 1075); scaled by 10^decimals it is a whole
            // number over a power of two, rounded here to the nearest whole, ties to even.
            int power = exponent - 1075;
            BigInteger scaled = new BigInteger(mantissa) * BigInteger.Pow(new BigInteger(10), decimals);
            BigInteger whole;
            if (power >= 0)
            {
                whole = scaled << power;
            }
            else
            {
                BigInteger divisor = BigInteger.One << -power;
                whole = BigInteger.DivRem(scaled, divisor, out BigInteger rest);
                BigInteger twice = rest * 2;
                if (twice > divisor || (twice == divisor && !whole.IsEven))
                {
                    whole += BigInteger.One;
                }
            }

            string digits = whole.ToString(CultureInfo.InvariantCulture);
            if (decimals == 0)
            {
                return sign + digits;
            }

            if (digits.Length <= decimals)
            {
                digits = new string('0', decimals - digits.Length + 1) + digits;
            }

            return sign + digits.Substring(0, digits.Length - decimals) + "." + digits.Substring(digits.Length - decimals);
        }
    }
}
