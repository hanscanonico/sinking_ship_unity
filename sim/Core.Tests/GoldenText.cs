using System;
using System.Globalization;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Reads what a tools/godot_goldens script printed: words and numbers a space apart, a
    /// number as its 64 bits in sixteen hexadecimal digits. GDScript's var_to_str would not
    /// do: it writes a 64-bit float that a 32-bit one holds exactly as that one's short text,
    /// which reads back here as another number, and it drops the sign of -0.
    /// </summary>
    public static class GoldenText
    {
        public static string[] Words(string line) => line.Split(' ');

        public static double Number(string word)
        {
            Assert.That(word.Length, Is.EqualTo(16), "a number is its 64 bits, sixteen hexadecimal digits: " + word);
            return BitConverter.Int64BitsToDouble(long.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        /// <summary>So many numbers of a line's words, from one on.</summary>
        public static double[] Numbers(string[] words, int from, int count)
        {
            double[] found = new double[count];
            for (int index = 0; index < count; index++)
            {
                found[index] = Number(words[from + index]);
            }

            return found;
        }

        /// <summary>The same 64-bit float to the last bit, or both not a number.</summary>
        public static void Same(double actual, double expected, string what)
        {
            if (double.IsNaN(expected) || double.IsNaN(actual))
            {
                Assert.That(double.IsNaN(actual) && double.IsNaN(expected), Is.True, what + ": " + actual + ", not " + expected);
                return;
            }

            Assert.That(
                BitConverter.DoubleToInt64Bits(actual),
                Is.EqualTo(BitConverter.DoubleToInt64Bits(expected)),
                what + ": " + actual.ToString("R", CultureInfo.InvariantCulture) + ", not "
                + expected.ToString("R", CultureInfo.InvariantCulture));
        }

        public static void Same(double[] actual, double[] expected, string what)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Length), what);
            for (int index = 0; index < expected.Length; index++)
            {
                Same(actual[index], expected[index], what + " [" + index + "]");
            }
        }

        /// <summary>
        /// Within a share of the expected number's size, and of the scale given at
        /// the least: what a difference of a 32-bit float's last digit in the inputs leaves.
        /// </summary>
        public static void Near(double actual, double expected, double share, double scale, string what)
        {
            if (double.IsInfinity(expected) || double.IsNaN(expected))
            {
                Same(actual, expected, what);
                return;
            }

            double within = share * Math.Max(Math.Abs(expected), scale);
            Assert.That(actual, Is.EqualTo(expected).Within(within), what);
        }

        public static void Near(double[] actual, double[] expected, double share, double scale, string what)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Length), what);
            for (int index = 0; index < expected.Length; index++)
            {
                Near(actual[index], expected[index], share, scale, what + " [" + index + "]");
            }
        }
    }
}
