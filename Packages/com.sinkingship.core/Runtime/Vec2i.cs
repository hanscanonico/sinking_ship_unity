using System;
using System.Globalization;

namespace SinkingShip.Core
{
    /// <summary>A plane vector of whole numbers: a value.</summary>
    public readonly struct Vec2i : IEquatable<Vec2i>
    {
        public static readonly Vec2i Zero = new Vec2i(0, 0);

        public readonly int X;
        public readonly int Y;

        public Vec2i(int x, int y)
        {
            X = x;
            Y = y;
        }

        public static bool operator ==(Vec2i a, Vec2i b) => a.Equals(b);

        public static bool operator !=(Vec2i a, Vec2i b) => !a.Equals(b);

        public long LengthSquared() => ((long)X * X) + ((long)Y * Y);

        public Vec2 ToVec2() => new Vec2(X, Y);

        public bool Equals(Vec2i other) => X == other.X && Y == other.Y;

        public override bool Equals(object? obj) => obj is Vec2i other && Equals(other);

        public override int GetHashCode() => unchecked((X * 397) ^ Y);

        public override string ToString() =>
            "(" + X.ToString(CultureInfo.InvariantCulture) + ", " + Y.ToString(CultureInfo.InvariantCulture) + ")";
    }
}
