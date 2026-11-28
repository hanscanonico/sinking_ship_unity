using System.Collections.Generic;
using System.Globalization;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Two snapshots held to each other as GDScript's == holds two dictionaries: every key,
    /// every record of every list, every number to its last bit.
    /// </summary>
    public static class Snapshots
    {
        /// <summary>Whether two snapshots are the same through and through.</summary>
        public static bool Same(Dictionary<string, object> one, Dictionary<string, object> other)
        {
            return Differs(one, other).Length == 0;
        }

        /// <summary>Where two snapshots first differ, in words; empty where they are the same.</summary>
        public static string Differs(Dictionary<string, object> one, Dictionary<string, object> other)
        {
            return Differs(one, other, "");
        }

        /// <summary>A snapshot with no events: what a match continued from one shows before it steps.</summary>
        public static Dictionary<string, object> WithoutEvents(Dictionary<string, object> snapshot)
        {
            Dictionary<string, object> copy = new Dictionary<string, object>(snapshot);
            copy["events"] = new List<Dictionary<string, object>>();
            return copy;
        }

        /// <summary>
        /// A snapshot copied through and through — its seats, props, bonuses and events each
        /// their own (GDScript's duplicate(true)): one a test may change without touching the
        /// match's.
        /// </summary>
        public static Dictionary<string, object> Deep(Dictionary<string, object> snapshot)
        {
            Dictionary<string, object> copy = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> field in snapshot)
            {
                switch (field.Value)
                {
                    case List<Dictionary<string, object>> entries:
                        List<Dictionary<string, object>> copied = new List<Dictionary<string, object>>();
                        foreach (Dictionary<string, object> entry in entries)
                        {
                            copied.Add(Deep(entry));
                        }

                        copy[field.Key] = copied;
                        break;
                    case List<int> numbers:
                        copy[field.Key] = new List<int>(numbers);
                        break;
                    case double[] amounts:
                        copy[field.Key] = (double[])amounts.Clone();
                        break;
                    default:
                        copy[field.Key] = field.Value;
                        break;
                }
            }

            return copy;
        }

        /// <summary>A snapshot's seats.</summary>
        public static List<Dictionary<string, object>> Seats(Dictionary<string, object> snapshot)
        {
            return (List<Dictionary<string, object>>)snapshot["seats"];
        }

        /// <summary>A snapshot's last tick's events.</summary>
        public static List<Dictionary<string, object>> Events(Dictionary<string, object> snapshot)
        {
            return (List<Dictionary<string, object>>)snapshot["events"];
        }

        private static string Differs(Dictionary<string, object> one, Dictionary<string, object> other, string at)
        {
            if (one.Count != other.Count)
            {
                return at + ": " + one.Count + " keys, not " + other.Count;
            }

            foreach (KeyValuePair<string, object> field in one)
            {
                if (!other.TryGetValue(field.Key, out object? value))
                {
                    return at + "." + field.Key + ": missing";
                }

                string differs = Differs(field.Value, value, at + "." + field.Key);
                if (differs.Length != 0)
                {
                    return differs;
                }
            }

            return "";
        }

        private static string Differs(object one, object other, string at)
        {
            switch (one)
            {
                case List<Dictionary<string, object>> records:
                    if (!(other is List<Dictionary<string, object>> others) || others.Count != records.Count)
                    {
                        return at + ": another list";
                    }

                    for (int index = 0; index < records.Count; index++)
                    {
                        string differs = Differs(records[index], others[index], at + "[" + index + "]");
                        if (differs.Length != 0)
                        {
                            return differs;
                        }
                    }

                    return "";
                case List<int> ints:
                    if (!(other is List<int> otherInts) || otherInts.Count != ints.Count)
                    {
                        return at + ": another list";
                    }

                    for (int index = 0; index < ints.Count; index++)
                    {
                        if (ints[index] != otherInts[index])
                        {
                            return at + "[" + index + "]: " + ints[index] + ", not " + otherInts[index];
                        }
                    }

                    return "";
                case double[] amounts:
                    if (!(other is double[] otherAmounts) || otherAmounts.Length != amounts.Length)
                    {
                        return at + ": another list";
                    }

                    for (int index = 0; index < amounts.Length; index++)
                    {
                        if (!amounts[index].Equals(otherAmounts[index]))
                        {
                            return at + "[" + index + "]: " + Told(amounts[index]) + ", not " + Told(otherAmounts[index]);
                        }
                    }

                    return "";
                default:
                    return one.Equals(other) ? "" : at + ": " + Told(one) + ", not " + Told(other);
            }
        }

        private static string Told(object value)
        {
            return value is double number
                ? number.ToString("R", CultureInfo.InvariantCulture)
                : string.Format(CultureInfo.InvariantCulture, "{0}", value);
        }
    }
}
