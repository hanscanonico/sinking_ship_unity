using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// How a snapshot record's fields are persisted (D5). Each record — MatchState,
    /// PlayerState, PropState and SimEvent — declares Fields beside its ToDict() and
    /// FromDict(): one row per key ToDict() gives, in its order, written as a Row: the
    /// variable's name and its Kind, with Key where the snapshot's key is not the variable's
    /// name and Fields, the nested record's table, on a Records row. A row with no variable
    /// of its own (a derived or composite field) names its key.
    ///
    /// Every field is in the digest (SnapshotDigest, D4) at its kind's quantum, unless its
    /// row says Digest is false and gives the reason in Why.
    ///
    /// A kind's quantum is the sim's precision for it: the finest a value of that kind is
    /// told apart, 0 for one kept exactly. A field kept at a quantum is its whole quanta
    /// (Quanta) to the digest and the wire alike; the wire (WireCodec) maps them, and every
    /// other kind, to bytes.
    ///
    /// The Godot game writes a row as a Dictionary and takes a field's value as a Variant;
    /// here a row is a Row, and Quanta and its undoing are one function for each shape a
    /// value has: a number, a vector, a list of amounts.
    /// </summary>
    public static class SnapshotField
    {
        /// <summary>
        /// Lengths and Speeds are Vec3s; Amounts a double[] and Ints a list of ints; Name a
        /// string; Records a list of the row's Fields records.
        /// </summary>
        public enum Kind
        {
            Int,
            Bool,
            Length,
            Lengths,
            Speeds,
            Angle,
            Degrees,
            Amount,
            Amounts,
            Name,
            Ints,
            Records,
        }

        /// <summary>How many kinds of field there are.</summary>
        public const int KindCount = 12;

        /// <summary>1 mm.</summary>
        public const double LengthQuantum = 0.001;

        /// <summary>1 cm/s.</summary>
        public const double SpeedQuantum = 0.01;

        /// <summary>0.01°, in radians.</summary>
        public const double AngleQuantum = SimMath.Tau / 36000.0;

        /// <summary>0.01°.</summary>
        public const double DegreesQuantum = 0.01;

        /// <summary>Stamina, cold and breath seconds and a railing's hits left.</summary>
        public const double AmountQuantum = 0.001;

        /// <summary>One row of a record's Fields.</summary>
        public sealed class Row
        {
            /// <summary>The variable's name.</summary>
            public readonly string Name;
            public readonly Kind Kind;

            /// <summary>The snapshot's key where it is not the variable's name; null where it is.</summary>
            public readonly string? Key;

            /// <summary>A Records row's nested record's table.</summary>
            public readonly IReadOnlyList<Row>? Fields;

            /// <summary>Whether the digest folds the field in, and why not where it does not.</summary>
            public readonly bool Digest;
            public readonly string Why;

            public Row(
                string name,
                Kind kind,
                string? key = null,
                IReadOnlyList<Row>? fields = null,
                bool digest = true,
                string why = "")
            {
                Name = name;
                Kind = kind;
                Key = key;
                Fields = fields;
                Digest = digest;
                Why = why;
            }
        }

        /// <summary>The finest a field of a kind is told apart; 0 for one kept exactly.</summary>
        public static double Quantum(Kind kind)
        {
            switch (kind)
            {
                case Kind.Length:
                case Kind.Lengths:
                    return LengthQuantum;
                case Kind.Speeds:
                    return SpeedQuantum;
                case Kind.Angle:
                    return AngleQuantum;
                case Kind.Degrees:
                    return DegreesQuantum;
                case Kind.Amount:
                case Kind.Amounts:
                    return AmountQuantum;
                default:
                    return 0.0;
            }
        }

        /// <summary>
        /// Whether a field of a kind is kept at a quantum, as whole quanta (Quanta), rather
        /// than exactly.
        /// </summary>
        public static bool Quantized(Kind kind)
        {
            return Quantum(kind) > 0.0;
        }

        /// <summary>
        /// How many quanta a field of a quantized kind comes to: 1 for a number, 3 for a
        /// vector, -1 for a list of amounts, whose own length says.
        /// </summary>
        public static int QuantaCount(Kind kind)
        {
            switch (kind)
            {
                case Kind.Lengths:
                case Kind.Speeds:
                    return 3;
                case Kind.Amounts:
                    return -1;
                default:
                    return 1;
            }
        }

        /// <summary>
        /// A number, a field of a quantized kind, as whole quanta — what the digest folds in
        /// and the wire carries.
        /// </summary>
        public static long[] Quanta(Kind kind, double value)
        {
            double unit = Quantum(kind);
            return new[] { SimMath.RoundToLong(value / unit) };
        }

        /// <summary>A vector, a field of a quantized kind, as whole quanta: its x, y and z.</summary>
        public static long[] Quanta(Kind kind, Vec3 value)
        {
            double unit = Quantum(kind);
            return new[]
            {
                SimMath.RoundToLong(value.X / unit),
                SimMath.RoundToLong(value.Y / unit),
                SimMath.RoundToLong(value.Z / unit),
            };
        }

        /// <summary>A list of amounts, a field of a quantized kind, as whole quanta: each amount.</summary>
        public static long[] Quanta(Kind kind, double[] value)
        {
            double unit = Quantum(kind);
            long[] whole = new long[value.Length];
            for (int index = 0; index < value.Length; index++)
            {
                whole[index] = SimMath.RoundToLong(value[index] / unit);
            }

            return whole;
        }

        /// <summary>The number of a quantized kind that whole quanta make: Quanta, undone.</summary>
        public static double FromQuanta(Kind kind, long[] whole)
        {
            double unit = Quantum(kind);
            return whole[0] * unit;
        }

        /// <summary>The vector of a quantized kind that whole quanta make: Quanta, undone.</summary>
        public static Vec3 VectorFromQuanta(Kind kind, long[] whole)
        {
            double unit = Quantum(kind);
            return new Vec3(whole[0] * unit, whole[1] * unit, whole[2] * unit);
        }

        /// <summary>The amounts of a quantized kind that whole quanta make: Quanta, undone.</summary>
        public static double[] AmountsFromQuanta(Kind kind, long[] whole)
        {
            double unit = Quantum(kind);
            double[] amounts = new double[whole.Length];
            for (int index = 0; index < whole.Length; index++)
            {
                amounts[index] = whole[index] * unit;
            }

            return amounts;
        }

        /// <summary>The snapshot key of a row: its Key, else its variable's name.</summary>
        public static string KeyOf(Row row)
        {
            return row.Key ?? row.Name;
        }

        /// <summary>Whether the digest folds in a row's field.</summary>
        public static bool Digested(Row row)
        {
            return row.Digest;
        }
    }
}
