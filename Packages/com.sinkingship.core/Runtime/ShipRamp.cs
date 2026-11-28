namespace SinkingShip.Core
{
    /// <summary>
    /// A standable rectangle in ship space whose height runs linearly along one axis
    /// (D6): the stairs between two platforms. Seen from the side it is a solid wedge.
    /// </summary>
    public sealed class ShipRamp
    {
        public enum RampAxis
        {
            X,
            Z,
        }

        /// <summary>The rectangle in the ship's x/z plane: position is its (x, z) minimum corner.</summary>
        public Rect2 Area;

        /// <summary>The axis the height runs along.</summary>
        public RampAxis Axis;

        /// <summary>The height at the area's minimum along the axis.</summary>
        public double StartHeight;

        /// <summary>The height at the area's maximum along the axis.</summary>
        public double EndHeight;

        /// <summary>
        /// Fitted inside her lines: her hull (ShipHull) is lofted round her decks and what
        /// stood in her before, never round this, which stands where her hull already lets it
        /// (#148). No rule reads it.
        /// </summary>
        public bool Fitted;

        public bool Contains(double x, double z)
        {
            return x >= Area.Position.X && x <= Area.End.X && z >= Area.Position.Y && z <= Area.End.Y;
        }

        /// <summary>
        /// The height above the ship-plane point (x, z), held at the end heights beyond
        /// the ends.
        /// </summary>
        public double HeightAt(double x, double z)
        {
            double along = Axis == RampAxis.X ? x : z;
            double start = Axis == RampAxis.X ? Area.Position.X : Area.Position.Y;
            double length = Axis == RampAxis.X ? Area.Size.X : Area.Size.Y;
            return SimMath.Lerp(StartHeight, EndHeight, SimMath.Clamp((along - start) / length, 0.0, 1.0));
        }

        /// <summary>The lower of the two end heights: where the wedge stands.</summary>
        public double Base()
        {
            return SimMath.Min(StartHeight, EndHeight);
        }

        /// <summary>The two corners (x, z) of one end's edge: end 0 is the start, 1 the end.</summary>
        public Vec2[] EndEdge(int end)
        {
            if (Axis == RampAxis.X)
            {
                double x = end == 0 ? Area.Position.X : Area.End.X;
                return new[] { new Vec2(x, Area.Position.Y), new Vec2(x, Area.End.Y) };
            }

            double z = end == 0 ? Area.Position.Y : Area.End.Y;
            return new[] { new Vec2(Area.Position.X, z), new Vec2(Area.End.X, z) };
        }

        /// <summary>The middle of one end's edge, at that end's height.</summary>
        public Vec3 EndPoint(int end)
        {
            Vec2[] edge = EndEdge(end);
            Vec2 middle = (edge[0] + edge[1]) * 0.5;
            return new Vec3(middle.X, end == 0 ? StartHeight : EndHeight, middle.Y);
        }

        /// <summary>A ramp as this one is, its own: what a piece of her cuts (Pieces.Cut).</summary>
        public ShipRamp Copy()
        {
            return (ShipRamp)MemberwiseClone();
        }
    }
}
