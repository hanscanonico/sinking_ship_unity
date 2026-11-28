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

        /// <summary>The turn a quaternion is (Godot's Basis(Quaternion)).</summary>
        public Basis(Quat q)
        {
            double d = (q.X * q.X) + (q.Y * q.Y) + (q.Z * q.Z) + (q.W * q.W);
            double s = 2.0 / d;
            double xs = q.X * s;
            double ys = q.Y * s;
            double zs = q.Z * s;
            double wx = q.W * xs;
            double wy = q.W * ys;
            double wz = q.W * zs;
            double xx = q.X * xs;
            double xy = q.X * ys;
            double xz = q.X * zs;
            double yy = q.Y * ys;
            double yz = q.Y * zs;
            double zz = q.Z * zs;
            Row0 = new Vec3(1.0 - (yy + zz), xy - wz, xz + wy);
            Row1 = new Vec3(xy + wz, 1.0 - (xx + zz), yz - wx);
            Row2 = new Vec3(xz - wy, yz + wx, 1.0 - (xx + yy));
        }

        /// <summary>Its columns: where it takes x, y and z (Godot's basis.x, basis.y, basis.z).</summary>
        public Vec3 X => new Vec3(Row0.X, Row1.X, Row2.X);

        public Vec3 Y => new Vec3(Row0.Y, Row1.Y, Row2.Y);

        public Vec3 Z => new Vec3(Row0.Z, Row1.Z, Row2.Z);

        public static Vec3 operator *(Basis basis, Vec3 vector) =>
            new Vec3(basis.Row0.Dot(vector), basis.Row1.Dot(vector), basis.Row2.Dot(vector));

        /// <summary>One turn after another: the second, then the first.</summary>
        public static Basis operator *(Basis a, Basis b) =>
            new Basis(
                new Vec3(b.X.Dot(a.Row0), b.Y.Dot(a.Row0), b.Z.Dot(a.Row0)),
                new Vec3(b.X.Dot(a.Row1), b.Y.Dot(a.Row1), b.Z.Dot(a.Row1)),
                new Vec3(b.X.Dot(a.Row2), b.Y.Dot(a.Row2), b.Z.Dot(a.Row2)));

        /// <summary>Godot's inverse: by its cofactors, whatever it is.</summary>
        public Basis Inverse()
        {
            double co0 = Cofactor(1, 1, 2, 2);
            double co1 = Cofactor(1, 2, 2, 0);
            double co2 = Cofactor(1, 0, 2, 1);
            double det = (Row0.X * co0) + (Row0.Y * co1) + (Row0.Z * co2);
            double s = 1.0 / det;
            return new Basis(
                new Vec3(co0 * s, Cofactor(0, 2, 2, 1) * s, Cofactor(0, 1, 1, 2) * s),
                new Vec3(co1 * s, Cofactor(0, 0, 2, 2) * s, Cofactor(0, 2, 1, 0) * s),
                new Vec3(co2 * s, Cofactor(0, 1, 2, 0) * s, Cofactor(0, 0, 1, 1) * s));
        }

        private Vec3 Row(int row) => row == 0 ? Row0 : (row == 1 ? Row1 : Row2);

        private double Cofactor(int row1, int col1, int row2, int col2) =>
            (Row(row1)[col1] * Row(row2)[col2]) - (Row(row1)[col2] * Row(row2)[col1]);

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
