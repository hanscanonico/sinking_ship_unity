using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// A snapshot value told whole, for a test to compare or hash: a record's keys in their
    /// order, every number to the bit, an int and a long told apart. What the Godot tests do
    /// with var_to_bytes.
    /// </summary>
    public static class SnapshotText
    {
        public static string Told(object? value)
        {
            StringBuilder text = new StringBuilder();
            Tell(text, value);
            return text.ToString();
        }

        private static string Bits(double number)
        {
            return System.BitConverter.DoubleToInt64Bits(number).ToString("x16", CultureInfo.InvariantCulture);
        }

        private static void Tell(StringBuilder text, object? value)
        {
            switch (value)
            {
                case Dictionary<string, object> record:
                    text.Append('{');
                    foreach (KeyValuePair<string, object> entry in record)
                    {
                        text.Append(entry.Key).Append(':');
                        Tell(text, entry.Value);
                        text.Append(',');
                    }

                    text.Append('}');
                    break;
                case List<Dictionary<string, object>> records:
                    text.Append('[');
                    foreach (Dictionary<string, object> record in records)
                    {
                        Tell(text, record);
                        text.Append(',');
                    }

                    text.Append(']');
                    break;
                case List<int> whole:
                    text.Append("ints[").Append(string.Join(",", whole)).Append(']');
                    break;
                case double[] amounts:
                    text.Append("amounts[");
                    foreach (double amount in amounts)
                    {
                        text.Append(Bits(amount)).Append(',');
                    }

                    text.Append(']');
                    break;
                case Vec3 vector:
                    text.Append('(').Append(Bits(vector.X)).Append(',').Append(Bits(vector.Y)).Append(',').Append(Bits(vector.Z)).Append(')');
                    break;
                case double number:
                    text.Append(Bits(number));
                    break;
                case int number:
                    text.Append("int ").Append(number.ToString(CultureInfo.InvariantCulture));
                    break;
                case long number:
                    text.Append("long ").Append(number.ToString(CultureInfo.InvariantCulture));
                    break;
                case bool flag:
                    text.Append(flag ? "true" : "false");
                    break;
                case string name:
                    text.Append('"').Append(name).Append('"');
                    break;
                default:
                    Assert.Fail("a snapshot holds no " + (value == null ? "null" : value.GetType().Name));
                    break;
            }
        }
    }
}
