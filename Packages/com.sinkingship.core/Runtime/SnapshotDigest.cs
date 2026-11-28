using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SinkingShip.Core
{
    /// <summary>
    /// The digest of a match (D4): the snapshot, walked through its records' field
    /// tables (SnapshotField) and each field rounded at its kind's quantum, folded in every
    /// Rate ticks and at the end. A field is in unless its row leaves it out, with its
    /// reason. Same seed + same input log on the same build and platform ⇒ the same digest.
    /// A record of a list the last snapshot folded in shared — a crate at rest, the same
    /// entry from snapshot to snapshot (PropState.ToDict) — is its text again, unwalked.
    /// </summary>
    public sealed class SnapshotDigest
    {
        /// <summary>The records of a list last folded in, and their text.</summary>
        private sealed class Told
        {
            public readonly List<Dictionary<string, object>> Were;
            public readonly List<string> Was;

            public Told(List<Dictionary<string, object>> were, List<string> was)
            {
                Were = were;
                Was = was;
            }
        }

        private string _hash = "";

        /// <summary>Per list of records, by its key: the records last folded in, and their text.</summary>
        private readonly Dictionary<string, Told> _texts = new Dictionary<string, Told>();

        /// <summary>
        /// Folds a snapshot in when its tick is on the digest's beat, or when final says it is
        /// the match's last.
        /// </summary>
        public void Add(Dictionary<string, object> snapshot, bool final = false)
        {
            if (final || (int)snapshot["tick"] % Ticks.Rate == 0)
            {
                _hash = Sha256Text(_hash + Record(MatchState.Fields, snapshot, _texts));
            }
        }

        public string Hex()
        {
            return _hash;
        }

        /// <summary>A snapshot's digested fields, each at its quantum, as text.</summary>
        public static string Quantized(Dictionary<string, object> snapshot)
        {
            return Record(MatchState.Fields, snapshot, new Dictionary<string, Told>());
        }

        /// <summary>
        /// A record's digested fields in fields' order, as text; texts the lists of records
        /// last made text, by key, and where this one's go.
        /// </summary>
        private static string Record(
            IReadOnlyList<SnapshotField.Row> fields, Dictionary<string, object> record, Dictionary<string, Told> texts)
        {
            StringBuilder parts = new StringBuilder("(");
            bool first = true;
            foreach (SnapshotField.Row row in fields)
            {
                if (SnapshotField.Digested(row))
                {
                    if (!first)
                    {
                        parts.Append(',');
                    }

                    first = false;
                    parts.Append(Field(row, record[SnapshotField.KeyOf(row)], texts));
                }
            }

            return parts.Append(')').ToString();
        }

        private static string Field(SnapshotField.Row row, object value, Dictionary<string, Told> texts)
        {
            SnapshotField.Kind kind = row.Kind;
            switch (kind)
            {
                case SnapshotField.Kind.Bool:
                    return (bool)value ? "1" : "0";
                case SnapshotField.Kind.Ints:
                    {
                        List<string> text = new List<string>();
                        foreach (int whole in (IEnumerable<int>)value)
                        {
                            text.Add(whole.ToString(CultureInfo.InvariantCulture));
                        }

                        return "[" + string.Join(",", text) + "]";
                    }

                case SnapshotField.Kind.Records:
                    {
                        string key = row.Name;
                        List<Dictionary<string, object>> entries = (List<Dictionary<string, object>>)value;
                        texts.TryGetValue(key, out Told? last);
                        List<string> records = new List<string>(entries.Count);
                        for (int index = 0; index < entries.Count; index++)
                        {
                            Dictionary<string, object> entry = entries[index];
                            if (last != null && index < last.Were.Count && ReferenceEquals(last.Were[index], entry))
                            {
                                records.Add(last.Was[index]);
                            }
                            else
                            {
                                records.Add(Record(row.Fields!, entry, new Dictionary<string, Told>()));
                            }
                        }

                        texts[key] = new Told(entries, records);
                        return "[" + string.Concat(records) + "]";
                    }
            }

            if (!SnapshotField.Quantized(kind))
            {
                return Plain(value);
            }

            long[] quanta;
            switch (value)
            {
                case double number:
                    quanta = SnapshotField.Quanta(kind, number);
                    break;
                case Vec3 vector:
                    quanta = SnapshotField.Quanta(kind, vector);
                    break;
                default:
                    quanta = SnapshotField.Quanta(kind, (double[])value);
                    break;
            }

            if (SnapshotField.QuantaCount(kind) == 1)
            {
                return quanta[0].ToString(CultureInfo.InvariantCulture);
            }

            List<string> listed = new List<string>(quanta.Length);
            foreach (long whole in quanta)
            {
                listed.Add(whole.ToString(CultureInfo.InvariantCulture));
            }

            return "[" + string.Join(",", listed) + "]";
        }

        /// <summary>A whole number or a name as text, the same on every machine.</summary>
        private static string Plain(object value)
        {
            switch (value)
            {
                case int whole:
                    return whole.ToString(CultureInfo.InvariantCulture);
                case long wide:
                    return wide.ToString(CultureInfo.InvariantCulture);
                case string name:
                    return name;
                default:
                    throw new InvalidOperationException("snapshot digest: nothing writes a " + value.GetType().FullName);
            }
        }

        /// <summary>A text's SHA-256, as sixty-four hexadecimal digits.</summary>
        private static string Sha256Text(string text)
        {
            using (SHA256 hashing = SHA256.Create())
            {
                byte[] hashed = hashing.ComputeHash(Encoding.UTF8.GetBytes(text));
                StringBuilder hex = new StringBuilder(hashed.Length * 2);
                foreach (byte value in hashed)
                {
                    hex.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                }

                return hex.ToString();
            }
        }
    }
}
