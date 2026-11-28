namespace SinkingShip.Core
{
    /// <summary>
    /// A turn and a move of space (Godot's Transform3D), a value: times a point, the point
    /// turned by its basis and moved by its origin.
    /// </summary>
    public readonly struct Transform3D
    {
        public static readonly Transform3D Identity = new Transform3D(Basis.Identity, Vec3.Zero);

        public readonly Basis Basis;
        public readonly Vec3 Origin;

        public Transform3D(Basis basis, Vec3 origin)
        {
            Basis = basis;
            Origin = origin;
        }

        public static Vec3 operator *(Transform3D transform, Vec3 point) =>
            new Vec3(
                transform.Basis.Row0.Dot(point) + transform.Origin.X,
                transform.Basis.Row1.Dot(point) + transform.Origin.Y,
                transform.Basis.Row2.Dot(point) + transform.Origin.Z);

        /// <summary>One after another: the second, then the first.</summary>
        public static Transform3D operator *(Transform3D a, Transform3D b) =>
            new Transform3D(a.Basis * b.Basis, a * b.Origin);

        /// <summary>Godot's affine_inverse: the way back, whatever its basis is.</summary>
        public Transform3D AffineInverse()
        {
            Basis inverse = Basis.Inverse();
            return new Transform3D(inverse, inverse * -Origin);
        }
    }
}
