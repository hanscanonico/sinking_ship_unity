using System;

namespace SinkingShip.Core
{
    /// <summary>A box along the axes (Godot's AABB): its least corner and its size, a value.</summary>
    public readonly struct Aabb : IEquatable<Aabb>
    {
        public readonly Vec3 Position;
        public readonly Vec3 Size;

        public Aabb(Vec3 position, Vec3 size)
        {
            Position = position;
            Size = size;
        }

        /// <summary>Its greatest corner: its position plus its size.</summary>
        public Vec3 End => Position + Size;

        /// <summary>Its middle: its position plus half its size.</summary>
        public Vec3 GetCenter() => Position + (Size * 0.5);

        public static bool operator ==(Aabb a, Aabb b) => a.Equals(b);

        public static bool operator !=(Aabb a, Aabb b) => !a.Equals(b);

        /// <summary>The least box round this one and another.</summary>
        public Aabb Merge(Aabb other)
        {
            Vec3 beg1 = Position;
            Vec3 beg2 = other.Position;
            Vec3 end1 = Size + beg1;
            Vec3 end2 = other.Size + beg2;
            Vec3 min = new Vec3(
                beg1.X < beg2.X ? beg1.X : beg2.X,
                beg1.Y < beg2.Y ? beg1.Y : beg2.Y,
                beg1.Z < beg2.Z ? beg1.Z : beg2.Z);
            Vec3 max = new Vec3(
                end1.X > end2.X ? end1.X : end2.X,
                end1.Y > end2.Y ? end1.Y : end2.Y,
                end1.Z > end2.Z ? end1.Z : end2.Z);
            return new Aabb(min, max - min);
        }

        public bool Equals(Aabb other) => Position == other.Position && Size == other.Size;

        public override bool Equals(object? obj) => obj is Aabb other && Equals(other);

        public override int GetHashCode() => unchecked((Position.GetHashCode() * 397) ^ Size.GetHashCode());

        public override string ToString() => "[P: " + Position + ", S: " + Size + "]";
    }
}
