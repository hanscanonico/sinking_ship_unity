namespace SinkingShip.Core
{
    /// <summary>
    /// Four numbers (Godot's Vector4), a value: a rectangle of the ship plane by its corners,
    /// low x, low z, high x, high z (WaterFronts).
    /// </summary>
    public readonly struct Vec4
    {
        public readonly double X;
        public readonly double Y;
        public readonly double Z;
        public readonly double W;

        public Vec4(double x, double y, double z, double w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }
    }
}
