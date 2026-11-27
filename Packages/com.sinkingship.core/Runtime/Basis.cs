using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// A turn of space (Godot's Basis): three rows, a value. Times a vector, each row's
    /// dot with it.
    /// </summary>
    public readonly struct Basis : IEquatable<Basis>
    {
        public static readonly Basis Identity = new Basis(Vec3.Right, Vec3.Up, new Vec3(0.0, 0.0, 1.0));

        public readonly Vec3 Row0;
        public readonly Vec3 Row1;
        public readonly Vec3 Row2;

        public Basis(Vec3 row0, Vec3 row1, Vec3 row2)
        {
            Row0 = row0;
            Row1 = row1;
            Row2 = row2;
        }

        /// <summary>The turn by an angle in radians about an axis of length one.</summary>
        public Basis(Vec3 axis, double angle)
        {
            Vec3 axisSq = new Vec3(axis.X * axis.X, axis.Y * axis.Y, axis.Z * axis.Z);
            double cosine = SimMath.Cos(angle);
            double r00 = axisSq.X + (cosine * (1.0 - axisSq.X));
            double r11 = axisSq.Y + (cosine * (1.0 - axisSq.Y));
            double r22 = axisSq.Z + (cosine * (1.0 - axisSq.Z));

            double sine = SimMath.Sin(angle);
            double t = 1 - cosine;

            double xyzt = axis.X * axis.Y * t;
            double zyxs = axis.Z * sine;
            double r01 = xyzt - zyxs;
            double r10 = xyzt + zyxs;

            xyzt = axis.X * axis.Z * t;
            zyxs = axis.Y * sine;
            double r02 = xyzt + zyxs;
            double r20 = xyzt - zyxs;

            xyzt = axis.Y * axis.Z * t;
            zyxs = axis.X * sine;
            double r12 = xyzt - zyxs;
            double r21 = xyzt + zyxs;

            Row0 = new Vec3(r00, r01, r02);
            Row1 = new Vec3(r10, r11, r12);
            Row2 = new Vec3(r20, r21, r22);
        }

        public static Vec3 operator *(Basis basis, Vec3 vector) =>
            new Vec3(basis.Row0.Dot(vector), basis.Row1.Dot(vector), basis.Row2.Dot(vector));

        public static bool operator ==(Basis a, Basis b) => a.Equals(b);

        public static bool operator !=(Basis a, Basis b) => !a.Equals(b);

        /// <summary>Rows for columns: the turn back, for a basis that only turns.</summary>
        public Basis Transposed() =>
            new Basis(
                new Vec3(Row0.X, Row1.X, Row2.X),
                new Vec3(Row0.Y, Row1.Y, Row2.Y),
                new Vec3(Row0.Z, Row1.Z, Row2.Z));

        public bool Equals(Basis other) => Row0 == other.Row0 && Row1 == other.Row1 && Row2 == other.Row2;

        public override bool Equals(object? obj) => obj is Basis other && Equals(other);

        public override int GetHashCode() =>
            unchecked((((Row0.GetHashCode() * 397) ^ Row1.GetHashCode()) * 397) ^ Row2.GetHashCode());

        public override string ToString() => "[" + Row0 + ", " + Row1 + ", " + Row2 + "]";
    }
}
