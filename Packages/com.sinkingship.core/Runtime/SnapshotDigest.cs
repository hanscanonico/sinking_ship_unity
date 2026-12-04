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
    /// The text a fold hashes — the digest so far, then the snapshot's — is written into one
    /// kept from fold to fold, and read into bytes kept too: a liner's is a hundred thousand
    /// characters, and each copy of it was garbage.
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

        /// <summary>The text a fold hashes, and its characters and its UTF-8 bytes as they are hashed.</summary>
        private readonly StringBuilder _text = new StringBuilder();
        private char[] _chars = Array.Empty<char>();
        private byte[] _bytes = Array.Empty<byte>();

        /// <summary>
        /// Folds a snapshot in when its tick is on the digest's beat, or when final says it is
        /// the match's last.
        /// </summary>
        public void Add(Dictionary<string, object> snapshot, bool final = false)
        {
            if (final || (int)snapshot["tick"] % Ticks.Rate == 0)
            {
                StringBuilder text = _text;
                text.Clear();
                text.Append(_hash);
                Record(text, MatchState.Fields, snapshot, _texts);
                _hash = Sha256Text(text);
            }
        }

        public string Hex()
        {
            return _hash;
        }

        /// <summary>A snapshot's digested fields, each at its quantum, as text.</summary>
        public static string Quantized(Dictionary<string, object> snapshot)
        {
            StringBuilder text = new StringBuilder();
            Record(text, MatchState.Fields, snapshot, new Dictionary<string, Told>());
            return text.ToString();
        }

        /// <summary>
        /// A record's digested fields in fields' order, as text, onto text; texts the lists of
        /// records last made text, by key, and where this one's go.
        /// </summary>
        private static void Record(
            StringBuilder text,
            IReadOnlyList<SnapshotField.Row> fields,
            Dictionary<string, object> record,
            Dictionary<string, Told> texts)
        {
            text.Append('(');
            bool first = true;
            foreach (SnapshotField.Row row in fields)
            {
                if (SnapshotField.Digested(row))
                {
                    if (!first)
                    {
                        text.Append(',');
                    }

                    first = false;
                    Field(text, row, record[SnapshotField.KeyOf(row)], texts);
                }
            }

            text.Append(')');
        }

        /// <summary>A record of a list's own text, as Record writes it: what the next fold may take again.</summary>
        private static string RecordText(IReadOnlyList<SnapshotField.Row> fields, Dictionary<string, object> record)
        {
            StringBuilder text = new StringBuilder();
            Record(text, fields, record, new Dictionary<string, Told>());
            return text.ToString();
        }

        private static void Field(StringBuilder text, SnapshotField.Row row, object value, Dictionary<string, Told> texts)
        {
            SnapshotField.Kind kind = row.Kind;
            switch (kind)
            {
                case SnapshotField.Kind.Bool:
                    text.Append((bool)value ? "1" : "0");
                    return;
                case SnapshotField.Kind.Ints:
                    {
                        text.Append('[');
                        bool first = true;
                        foreach (int whole in (IEnumerable<int>)value)
                        {
                            if (!first)
                            {
                                text.Append(',');
                            }

                            first = false;
                            text.Append(whole.ToString(CultureInfo.InvariantCulture));
                        }

                        text.Append(']');
                        return;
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
                                records.Add(RecordText(row.Fields!, entry));
                            }
                        }

                        texts[key] = new Told(entries, records);
                        text.Append('[');
                        foreach (string told in records)
                        {
                            text.Append(told);
                        }

                        text.Append(']');
                        return;
                    }
            }

            if (!SnapshotField.Quantized(kind))
            {
                text.Append(Plain(value));
                return;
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
                text.Append(quanta[0].ToString(CultureInfo.InvariantCulture));
                return;
            }

            text.Append('[');
            for (int index = 0; index < quanta.Length; index++)
            {
                if (index != 0)
                {
                    text.Append(',');
                }

                text.Append(quanta[index].ToString(CultureInfo.InvariantCulture));
            }

            text.Append(']');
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

        /// <summary>
        /// A text's SHA-256, as sixty-four hexadecimal digits: its UTF-8 bytes worked out in the
        /// arrays kept for them, made longer only when a text is.
        /// </summary>
        private string Sha256Text(StringBuilder text)
        {
            int length = text.Length;
            if (_chars.Length < length)
            {
                _chars = new char[SimMath.Max(length, _chars.Length * 2)];
            }

            text.CopyTo(0, _chars, 0, length);
            int count = Encoding.UTF8.GetByteCount(_chars, 0, length);
            if (_bytes.Length < count)
            {
                _bytes = new byte[SimMath.Max(count, _bytes.Length * 2)];
            }

            Encoding.UTF8.GetBytes(_chars, 0, length, _bytes, 0);
            using (SHA256 hashing = SHA256.Create())
            {
                byte[] hashed = hashing.ComputeHash(_bytes, 0, count);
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
