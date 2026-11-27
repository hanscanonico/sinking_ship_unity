using System;

namespace SinkingShip.Core
{
    /// <summary>A rectangle in a plane (Godot's Rect2): its least corner and its size, a value.</summary>
    public readonly struct Rect2 : IEquatable<Rect2>
    {
        public readonly Vec2 Position;
        public readonly Vec2 Size;

        public Rect2(Vec2 position, Vec2 size)
        {
            Position = position;
            Size = size;
        }

        public Rect2(double x, double y, double width, double height)
        {
            Position = new Vec2(x, y);
            Size = new Vec2(width, height);
        }

        /// <summary>Its greatest corner: its position plus its size.</summary>
        public Vec2 End => Position + Size;

        public static bool operator ==(Rect2 a, Rect2 b) => a.Equals(b);

        public static bool operator !=(Rect2 a, Rect2 b) => !a.Equals(b);

        /// <summary>This rectangle with every side moved out by an amount.</summary>
        public Rect2 Grow(double amount) =>
            new Rect2(Position.X - amount, Position.Y - amount, Size.X + (amount * 2.0), Size.Y + (amount * 2.0));

        /// <summary>Whether a point is in it: its least sides in, its greatest out.</summary>
        public bool HasPoint(Vec2 point)
        {
            if (point.X < Position.X)
            {
                return false;
            }

            if (point.Y < Position.Y)
            {
                return false;
            }

            if (point.X >= Position.X + Size.X)
            {
                return false;
            }

            if (point.Y >= Position.Y + Size.Y)
            {
                return false;
            }

            return true;
        }

        public bool Equals(Rect2 other) => Position == other.Position && Size == other.Size;

        public override bool Equals(object? obj) => obj is Rect2 other && Equals(other);

        public override int GetHashCode() => unchecked((Position.GetHashCode() * 397) ^ Size.GetHashCode());

        public override string ToString() => "[P: " + Position + ", S: " + Size + "]";
    }
}
