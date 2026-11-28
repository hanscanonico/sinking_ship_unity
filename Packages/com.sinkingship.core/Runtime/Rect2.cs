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

        /// <summary>Its middle: its position plus half its size.</summary>
        public Vec2 GetCenter() => Position + (Size * 0.5);

        /// <summary>Godot's merge: the least rectangle round this one and another.</summary>
        public Rect2 Merge(Rect2 other)
        {
            Vec2 low = new Vec2(SimMath.Min(other.Position.X, Position.X), SimMath.Min(other.Position.Y, Position.Y));
            Vec2 otherEnd = other.Position + other.Size;
            Vec2 end = Position + Size;
            Vec2 high = new Vec2(SimMath.Max(otherEnd.X, end.X), SimMath.Max(otherEnd.Y, end.Y));
            return new Rect2(low, high - low);
        }

        /// <summary>Godot's expand: this rectangle grown to hold a point.</summary>
        public Rect2 Expand(Vec2 to)
        {
            double beginX = Position.X;
            double beginY = Position.Y;
            Vec2 end = Position + Size;
            double endX = end.X;
            double endY = end.Y;
            if (to.X < beginX)
            {
                beginX = to.X;
            }

            if (to.Y < beginY)
            {
                beginY = to.Y;
            }

            if (to.X > endX)
            {
                endX = to.X;
            }

            if (to.Y > endY)
            {
                endY = to.Y;
            }

            return new Rect2(beginX, beginY, endX - beginX, endY - beginY);
        }

        /// <summary>Godot's intersects: whether two rectangles overlap — or touch, with their borders.</summary>
        public bool Intersects(Rect2 other, bool includeBorders = false)
        {
            if (includeBorders)
            {
                if (Position.X > other.Position.X + other.Size.X)
                {
                    return false;
                }

                if (Position.X + Size.X < other.Position.X)
                {
                    return false;
                }

                if (Position.Y > other.Position.Y + other.Size.Y)
                {
                    return false;
                }

                if (Position.Y + Size.Y < other.Position.Y)
                {
                    return false;
                }
            }
            else
            {
                if (Position.X >= other.Position.X + other.Size.X)
                {
                    return false;
                }

                if (Position.X + Size.X <= other.Position.X)
                {
                    return false;
                }

                if (Position.Y >= other.Position.Y + other.Size.Y)
                {
                    return false;
                }

                if (Position.Y + Size.Y <= other.Position.Y)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Godot's encloses: whether another rectangle lies wholly in this one, edges with it.</summary>
        public bool Encloses(Rect2 other) =>
            other.Position.X >= Position.X && other.Position.Y >= Position.Y
            && other.Position.X + other.Size.X <= Position.X + Size.X
            && other.Position.Y + other.Size.Y <= Position.Y + Size.Y;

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
