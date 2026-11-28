using System;
using System.Globalization;

namespace SinkingShip.Core
{
    /// <summary>
    /// A space vector of the sim: three doubles, a value. Ship space has x toward the bow,
    /// y up and z to starboard.
    /// </summary>
    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public static readonly Vec3 Zero = new Vec3(0.0, 0.0, 0.0);
        public static readonly Vec3 Up = new Vec3(0.0, 1.0, 0.0);
        public static readonly Vec3 Down = new Vec3(0.0, -1.0, 0.0);
        public static readonly Vec3 Right = new Vec3(1.0, 0.0, 0.0);

        /// <summary>Godot's FORWARD: toward -z.</summary>
        public static readonly Vec3 Forward = new Vec3(0.0, 0.0, -1.0);

        public readonly double X;
        public readonly double Y;
        public readonly double Z;

        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>The component along an axis: 0 x, 1 y, 2 z.</summary>
        public double this[int axis]
        {
            get
            {
                switch (axis)
                {
                    case 0:
                        return X;
                    case 1:
                        return Y;
                    case 2:
                        return Z;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(axis));
                }
            }
        }

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static Vec3 operator -(Vec3 a) => new Vec3(-a.X, -a.Y, -a.Z);

        public static Vec3 operator *(Vec3 a, double scale) => new Vec3(a.X * scale, a.Y * scale, a.Z * scale);

        public static Vec3 operator *(double scale, Vec3 a) => new Vec3(a.X * scale, a.Y * scale, a.Z * scale);

        /// <summary>Component by component, as Godot multiplies two vectors.</summary>
        public static Vec3 operator *(Vec3 a, Vec3 b) => new Vec3(a.X * b.X, a.Y * b.Y, a.Z * b.Z);

        public static Vec3 operator /(Vec3 a, double divisor) =>
            new Vec3(a.X / divisor, a.Y / divisor, a.Z / divisor);

        public static bool operator ==(Vec3 a, Vec3 b) => a.Equals(b);

        public static bool operator !=(Vec3 a, Vec3 b) => !a.Equals(b);

        public double Dot(Vec3 other) => (X * other.X) + (Y * other.Y) + (Z * other.Z);

        /// <summary>The lesser of each component.</summary>
        public Vec3 Min(Vec3 other) =>
            new Vec3(SimMath.Min(X, other.X), SimMath.Min(Y, other.Y), SimMath.Min(Z, other.Z));

        /// <summary>The greater of each component.</summary>
        public Vec3 Max(Vec3 other) =>
            new Vec3(SimMath.Max(X, other.X), SimMath.Max(Y, other.Y), SimMath.Max(Z, other.Z));

        /// <summary>This vector at another height.</summary>
        public Vec3 WithY(double y) => new Vec3(X, y, Z);

        /// <summary>This vector at another z.</summary>
        public Vec3 WithZ(double z) => new Vec3(X, Y, z);

        /// <summary>Godot's lerp: each component from + (to - from) * weight.</summary>
        public Vec3 Lerp(Vec3 to, double weight) =>
            new Vec3(SimMath.Lerp(X, to.X, weight), SimMath.Lerp(Y, to.Y, weight), SimMath.Lerp(Z, to.Z, weight));

        /// <summary>This vector at another x.</summary>
        public Vec3 WithX(double x) => new Vec3(x, Y, Z);

        public static readonly Vec3 Inf =
            new Vec3(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);

        /// <summary>Godot's BACK: +z.</summary>
        public static readonly Vec3 Back = new Vec3(0.0, 0.0, 1.0);

        public Vec3 Cross(Vec3 with) =>
            new Vec3((Y * with.Z) - (Z * with.Y), (Z * with.X) - (X * with.Z), (X * with.Y) - (Y * with.X));

        public double LengthSquared() => (X * X) + (Y * Y) + (Z * Z);

        public double Length() => SimMath.Sqrt(LengthSquared());

        public double DistanceTo(Vec3 to) => (to - this).Length();

        public double DistanceSquaredTo(Vec3 to) => (to - this).LengthSquared();

        /// <summary>Godot's normalized: this vector at length one, none where it has none.</summary>
        public Vec3 Normalized()
        {
            double lengthSq = LengthSquared();
            if (lengthSq == 0.0)
            {
                return Zero;
            }

            double length = SimMath.Sqrt(lengthSq);
            return new Vec3(X / length, Y / length, Z / length);
        }

        /// <summary>Godot's angle_to: the angle to another vector, in radians.</summary>
        public double AngleTo(Vec3 to) => SimMath.Atan2(Cross(to).Length(), Dot(to));

        /// <summary>Each component held between two vectors' own.</summary>
        public Vec3 Clamp(Vec3 min, Vec3 max) =>
            new Vec3(SimMath.Clamp(X, min.X, max.X), SimMath.Clamp(Y, min.Y, max.Y), SimMath.Clamp(Z, min.Z, max.Z));

        /// <summary>This vector with one component another, by its axis.</summary>
        public Vec3 With(int axis, double value) =>
            axis == 0 ? new Vec3(value, Y, Z) : (axis == 1 ? new Vec3(X, value, Z) : new Vec3(X, Y, value));

        /// <summary>
        /// This vector as a Godot vector holds it: each number the 32-bit float nearest it.
        /// For the few places a rounding of Godot's decides something of the ship's own shape
        /// — which deck a wall's top is walked as — never a body's place (docs/porting.md).
        /// </summary>
        public Vec3 Held() => new Vec3(SimMath.RoundToSingle(X), SimMath.RoundToSingle(Y), SimMath.RoundToSingle(Z));

        public bool Equals(Vec3 other) => X == other.X && Y == other.Y && Z == other.Z;

        public override bool Equals(object? obj) => obj is Vec3 other && Equals(other);

        public override int GetHashCode() =>
            unchecked((((X.GetHashCode() * 397) ^ Y.GetHashCode()) * 397) ^ Z.GetHashCode());

        public override string ToString() =>
            "(" + X.ToString("R", CultureInfo.InvariantCulture) + ", " + Y.ToString("R", CultureInfo.InvariantCulture)
            + ", " + Z.ToString("R", CultureInfo.InvariantCulture) + ")";
    }
}
