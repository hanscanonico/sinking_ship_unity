using System;
using System.Globalization;

namespace SinkingShip.Core
{
    /// <summary>A plane vector of the sim: two doubles, a value.</summary>
    public readonly struct Vec2 : IEquatable<Vec2>
    {
        public static readonly Vec2 Zero = new Vec2(0.0, 0.0);

        public readonly double X;
        public readonly double Y;

        public Vec2(double x, double y)
        {
            X = x;
            Y = y;
        }

        /// <summary>The unit vector at an angle in radians from the x axis toward y.</summary>
        public static Vec2 FromAngle(double angle) => new Vec2(SimMath.Cos(angle), SimMath.Sin(angle));

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);

        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);

        public static Vec2 operator -(Vec2 a) => new Vec2(-a.X, -a.Y);

        public static Vec2 operator *(Vec2 a, double scale) => new Vec2(a.X * scale, a.Y * scale);

        public static Vec2 operator *(double scale, Vec2 a) => new Vec2(a.X * scale, a.Y * scale);

        public static Vec2 operator /(Vec2 a, double divisor) => new Vec2(a.X / divisor, a.Y / divisor);

        public static bool operator ==(Vec2 a, Vec2 b) => a.Equals(b);

        public static bool operator !=(Vec2 a, Vec2 b) => !a.Equals(b);

        public double LengthSquared() => X * X + Y * Y;

        public double Length() => SimMath.Sqrt(LengthSquared());

        /// <summary>This vector, shortened to at most the given length.</summary>
        public Vec2 LimitLength(double maxLength = 1.0)
        {
            double length = Length();
            if (length > 0.0 && maxLength < length)
            {
                return this / length * maxLength;
            }

            return this;
        }

        public bool Equals(Vec2 other) => X == other.X && Y == other.Y;

        public override bool Equals(object? obj) => obj is Vec2 other && Equals(other);

        public override int GetHashCode() => unchecked((X.GetHashCode() * 397) ^ Y.GetHashCode());

        public override string ToString() =>
            "(" + X.ToString("R", CultureInfo.InvariantCulture) + ", " + Y.ToString("R", CultureInfo.InvariantCulture) + ")";
    }
}
