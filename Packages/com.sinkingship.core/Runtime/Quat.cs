namespace SinkingShip.Core
{
    /// <summary>
    /// A turn of space as four numbers (Godot's Quaternion): a value, read only to make a
    /// Basis of (SinkTimeline.Blend).
    /// </summary>
    public readonly struct Quat
    {
        public readonly double X;
        public readonly double Y;
        public readonly double Z;
        public readonly double W;

        public Quat(double x, double y, double z, double w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }
    }
}
