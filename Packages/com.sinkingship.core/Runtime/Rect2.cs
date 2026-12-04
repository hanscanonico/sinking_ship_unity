using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// A rectangle in a plane (Godot's Rect2): its least corner and its size, a value. Held
    /// as Godot holds one — each number the 32-bit float nearest it, and every sum of its own
    /// (its end, its middle, what it merges and holds) rounded to one: a deck's end is where
    /// the next deck starts only as Godot adds them, and two that touch there must touch
    /// here, where a body stands on the seam. The one place the sim rounds what it works out.
    /// </summary>
    public readonly struct Rect2 : IEquatable<Rect2>
    {
        public readonly Vec2 Position;
        public readonly Vec2 Size;

        /// <summary>
        /// Its end, worked out once as it is made, never again each time it is asked: the
        /// spatial questions ask it of every area they pass, each time two roundings to 32 bits.
        /// Not a public field, so the data's hash (MatchConfig.DataHash) walks it as before.
        /// </summary>
        private readonly Vec2 _end;

        public Rect2(Vec2 position, Vec2 size)
        {
            Position = Held(position);
            Size = Held(size);
            _end = Held(Position + Size);
        }

        public Rect2(double x, double y, double width, double height)
        {
            Position = new Vec2(SimMath.RoundToSingle(x), SimMath.RoundToSingle(y));
            Size = new Vec2(SimMath.RoundToSingle(width), SimMath.RoundToSingle(height));
            _end = Held(Position + Size);
        }

        /// <summary>Its greatest corner: its position plus its size.</summary>
        public Vec2 End => _end;

        /// <summary>Godot's get_area: its width by its depth, as one 32-bit float.</summary>
        public double GetArea() => SimMath.RoundToSingle(Size.X * Size.Y);

        public static bool operator ==(Rect2 a, Rect2 b) => a.Equals(b);

        public static bool operator !=(Rect2 a, Rect2 b) => !a.Equals(b);

        /// <summary>Its middle: its position plus half its size.</summary>
        public Vec2 GetCenter() => Held(Position + (Size * 0.5));

        /// <summary>Godot's merge: the least rectangle round this one and another.</summary>
        public Rect2 Merge(Rect2 other)
        {
            Vec2 low = new Vec2(SimMath.Min(other.Position.X, Position.X), SimMath.Min(other.Position.Y, Position.Y));
            Vec2 otherEnd = other.End;
            Vec2 end = End;
            Vec2 high = new Vec2(SimMath.Max(otherEnd.X, end.X), SimMath.Max(otherEnd.Y, end.Y));
            return new Rect2(low, high - low);
        }

        /// <summary>Godot's expand: this rectangle grown to hold a point.</summary>
        public Rect2 Expand(Vec2 to)
        {
            double beginX = Position.X;
            double beginY = Position.Y;
            Vec2 end = End;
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
            Vec2 end = End;
            Vec2 otherEnd = other.End;
            if (includeBorders)
            {
                if (Position.X > otherEnd.X)
                {
                    return false;
                }

                if (end.X < other.Position.X)
                {
                    return false;
                }

                if (Position.Y > otherEnd.Y)
                {
                    return false;
                }

                if (end.Y < other.Position.Y)
                {
                    return false;
                }
            }
            else
            {
                if (Position.X >= otherEnd.X)
                {
                    return false;
                }

                if (end.X <= other.Position.X)
                {
                    return false;
                }

                if (Position.Y >= otherEnd.Y)
                {
                    return false;
                }

                if (end.Y <= other.Position.Y)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Godot's encloses: whether another rectangle lies wholly in this one, edges with it.</summary>
        public bool Encloses(Rect2 other)
        {
            Vec2 end = End;
            Vec2 otherEnd = other.End;
            return other.Position.X >= Position.X && other.Position.Y >= Position.Y
                && otherEnd.X <= end.X
                && otherEnd.Y <= end.Y;
        }

        /// <summary>This rectangle with every side moved out by an amount.</summary>
        public Rect2 Grow(double amount)
        {
            double by = SimMath.RoundToSingle(amount);
            return new Rect2(Position.X - by, Position.Y - by, Size.X + (by * 2.0), Size.Y + (by * 2.0));
        }

        /// <summary>Whether a point is in it: its least sides in, its greatest out.</summary>
        public bool HasPoint(Vec2 point)
        {
            Vec2 end = End;
            if (point.X < Position.X)
            {
                return false;
            }

            if (point.Y < Position.Y)
            {
                return false;
            }

            if (point.X >= end.X)
            {
                return false;
            }

            if (point.Y >= end.Y)
            {
                return false;
            }

            return true;
        }

        /// <summary>A vector as a Godot vector holds it: each number the 32-bit float nearest it.</summary>
        private static Vec2 Held(Vec2 value) => new Vec2(SimMath.RoundToSingle(value.X), SimMath.RoundToSingle(value.Y));

        public bool Equals(Rect2 other) => Position == other.Position && Size == other.Size;

        public override bool Equals(object? obj) => obj is Rect2 other && Equals(other);

        public override int GetHashCode() => unchecked((Position.GetHashCode() * 397) ^ Size.GetHashCode());

        public override string ToString() => "[P: " + Position + ", S: " + Size + "]";
    }
}
