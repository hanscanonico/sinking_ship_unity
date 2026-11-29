using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A snapshot's entries compared as GDScript's == compares two dictionaries: the same
    /// keys holding equal values — a number, a flag, a vector by its components, a list item
    /// for item — whether or not they are one object.
    /// </summary>
    internal static class SnapshotEntries
    {
        public static bool Same(Dictionary<string, object>? a, Dictionary<string, object>? b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            if (a == null || b == null || a.Count != b.Count)
            {
                return false;
            }

            foreach (KeyValuePair<string, object> entry in a)
            {
                if (!b.TryGetValue(entry.Key, out object? other) || !SameValue(entry.Value, other))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Two lists of entries, entry for entry.</summary>
        public static bool SameList(
            List<Dictionary<string, object>> a, int fromA, List<Dictionary<string, object>> b, int fromB, int count)
        {
            for (int index = 0; index < count; index++)
            {
                if (!Same(a[fromA + index], b[fromB + index]))
                {
                    return false;
                }
            }

            return true;
        }

        public static bool SameValue(object? a, object? b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            switch (a)
            {
                case null:
                    return false;
                case Dictionary<string, object> record:
                    return Same(record, b as Dictionary<string, object>);
                case List<Dictionary<string, object>> records:
                    {
                        if (!(b is List<Dictionary<string, object>> others) || others.Count != records.Count)
                        {
                            return false;
                        }

                        return SameList(records, 0, others, 0, records.Count);
                    }

                case List<int> ints:
                    {
                        if (!(b is List<int> others) || others.Count != ints.Count)
                        {
                            return false;
                        }

                        for (int index = 0; index < ints.Count; index++)
                        {
                            if (ints[index] != others[index])
                            {
                                return false;
                            }
                        }

                        return true;
                    }

                case double[] amounts:
                    return b is double[] those && SameAmounts(amounts, those);
                default:
                    return a.Equals(b);
            }
        }

        /// <summary>Two lists of amounts, number for number, as Godot compares packed arrays.</summary>
        public static bool SameAmounts(double[] a, double[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int index = 0; index < a.Length; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
