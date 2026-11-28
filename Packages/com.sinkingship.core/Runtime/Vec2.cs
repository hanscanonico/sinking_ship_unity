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

        /// <summary>Godot's UP, DOWN, LEFT and RIGHT: y grows downward in its 2D.</summary>
        public static readonly Vec2 Up = new Vec2(0.0, -1.0);
        public static readonly Vec2 Down = new Vec2(0.0, 1.0);
        public static readonly Vec2 Left = new Vec2(-1.0, 0.0);
        public static readonly Vec2 Right = new Vec2(1.0, 0.0);
        public static readonly Vec2 One = new Vec2(1.0, 1.0);
        public static readonly Vec2 Inf = new Vec2(double.PositiveInfinity, double.PositiveInfinity);

        /// <summary>A component by its axis, 0 for x and 1 for y.</summary>
        public double this[int axis] => axis == 0 ? X : Y;

        public double Dot(Vec2 other) => (X * other.X) + (Y * other.Y);

        public double DistanceTo(Vec2 to) => SimMath.Sqrt(((X - to.X) * (X - to.X)) + ((Y - to.Y) * (Y - to.Y)));

        /// <summary>Godot's normalized: this vector at length one, itself where it has none.</summary>
        public Vec2 Normalized()
        {
            double l = (X * X) + (Y * Y);
            if (l != 0.0)
            {
                l = SimMath.Sqrt(l);
                return new Vec2(X / l, Y / l);
            }

            return this;
        }

        /// <summary>Godot's move_toward: this vector moved toward another by delta, never past it.</summary>
        public Vec2 MoveToward(Vec2 to, double delta)
        {
            Vec2 vd = to - this;
            double len = vd.Length();
            return len <= delta || len < SimMath.Epsilon ? to : this + (vd / len * delta);
        }

        /// <summary>Godot's angle: the angle from +x to this vector, atan2(y, x).</summary>
        public double Angle() => SimMath.Atan2(Y, X);

        /// <summary>Godot's angle_to: the signed angle from this vector to another.</summary>
        public double AngleTo(Vec2 to) => SimMath.Atan2((X * to.Y) - (Y * to.X), Dot(to));

        /// <summary>Godot's is_zero_approx: both components within its epsilon of zero.</summary>
        public bool IsZeroApprox() => SimMath.IsZeroApprox(X) && SimMath.IsZeroApprox(Y);

        /// <summary>Godot's orthogonal: (y, -x).</summary>
        public Vec2 Orthogonal() => new Vec2(Y, -X);

        /// <summary>Godot's Vector2.cross: the z of the two as 3D vectors' cross product.</summary>
        public double Cross(Vec2 other) => (X * other.Y) - (Y * other.X);

        /// <summary>Godot's Vector2.floor.</summary>
        public Vec2 Floor() => new Vec2(SimMath.Floor(X), SimMath.Floor(Y));

        public double DistanceSquaredTo(Vec2 to) => ((X - to.X) * (X - to.X)) + ((Y - to.Y) * (Y - to.Y));

        /// <summary>Godot's Vector2.rotated: turned by an angle, in radians.</summary>
        public Vec2 Rotated(double by)
        {
            double sine = SimMath.Sin(by);
            double cosine = SimMath.Cos(by);
            return new Vec2((X * cosine) - (Y * sine), (X * sine) + (Y * cosine));
        }

        /// <summary>Each component held between two vectors' own.</summary>
        public Vec2 Clamp(Vec2 min, Vec2 max) => new Vec2(SimMath.Clamp(X, min.X, max.X), SimMath.Clamp(Y, min.Y, max.Y));

        /// <summary>Godot's lerp: each component from + (to - from) * weight.</summary>
        public Vec2 Lerp(Vec2 to, double weight) => new Vec2(SimMath.Lerp(X, to.X, weight), SimMath.Lerp(Y, to.Y, weight));

        public bool IsEqualApprox(Vec2 other) => SimMath.IsEqualApprox(X, other.X) && SimMath.IsEqualApprox(Y, other.Y);

        /// <summary>This vector with one component another, by its axis.</summary>
        public Vec2 With(int axis, double value) => axis == 0 ? new Vec2(value, Y) : new Vec2(X, value);

        /// <summary>Godot's order of two vectors: by x, then by y.</summary>
        public static int Compare(Vec2 a, Vec2 b)
        {
            if (a.X == b.X)
            {
                return a.Y < b.Y ? -1 : (a.Y > b.Y ? 1 : 0);
            }

            return a.X < b.X ? -1 : 1;
        }

        /// <summary>
        /// This vector as a Godot vector holds it: each number the 32-bit float nearest it.
        /// For the few places a rounding of Godot's decides something of the ship's own shape
        /// — which deck a wall's top is walked as — never a body's place (docs/porting.md).
        /// </summary>
        public Vec2 Held() => new Vec2(SimMath.RoundToSingle(X), SimMath.RoundToSingle(Y));

        public bool Equals(Vec2 other) => X == other.X && Y == other.Y;

        public override bool Equals(object? obj) => obj is Vec2 other && Equals(other);

        public override int GetHashCode() => unchecked((X.GetHashCode() * 397) ^ Y.GetHashCode());

        public override string ToString() =>
            "(" + X.ToString("R", CultureInfo.InvariantCulture) + ", " + Y.ToString("R", CultureInfo.InvariantCulture) + ")";
    }
}
