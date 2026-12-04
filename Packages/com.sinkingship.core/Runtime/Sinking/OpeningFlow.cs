namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The laws water passes an opening by (§5b.1), as SinkStepper's step asks them: the
    /// orifice law where both sides stand over it, the weir law over a sill, a wall's
    /// opening part under and part over, each solved over the step where it has a closed
    /// form. Only +, −, ×, ÷ and square roots on 64-bit floats run here (D4, R21). Metres,
    /// seconds.
    /// </summary>
    public sealed class OpeningFlow
    {
        /// <summary>
        /// Under LevelHead an opening passes water in proportion to the head, not its root
        /// (Root). Metres.
        /// </summary>
        public const double LevelHead = 1e-2;

        /// <summary>√LevelHead, which Root divides by.</summary>
        private static readonly double RootLevelHead = SimMath.Sqrt(LevelHead);

        private readonly double _g;
        private readonly double _discharge;

        /// <summary>
        /// √(2g), and ⅔ × discharge — the weir law's first product — worked out once: each law
        /// takes them as it would have worked them, and the solve asks the laws millions of
        /// times a bake.
        /// </summary>
        private readonly double _rootTwoG;
        private readonly double _weirDischarge;

        public OpeningFlow(SeaPhysics sea)
        {
            _g = sea.Gravity;
            _discharge = sea.Discharge;
            _rootTwoG = SimMath.Sqrt(2.0 * _g);
            _weirDischarge = 2.0 / 3.0 * _discharge;
        }

        /// <summary>
        /// The water an opening of area passes in seconds with a difference of head
        /// across it, the two sides' heads moving give together per m³ it passes: the
        /// orifice law, discharge × area × √(2g × difference), solved over the step — the
        /// root of the difference falls evenly — so it lands on the level and never past it.
        /// </summary>
        public double Orifice(double area, double difference, double give, double seconds)
        {
            double rate = _discharge * area * _rootTwoG;
            if (give <= 0.0)
            {
                return rate * Root(difference) * seconds;
            }

            double falling = SimMath.Sqrt(difference) - (rate * give * seconds * 0.5);
            double left = falling > 0.0 ? falling * falling : 0.0;
            return (difference - left) / give;
        }

        /// <summary>
        /// The square root of the head difference across an opening, but in proportion
        /// to it under LevelHead: the root's slope runs to infinity at the level, which no real
        /// opening's flow does and no solve for a held head could follow.
        /// </summary>
        public static double Root(double difference)
        {
            if (difference >= LevelHead)
            {
                return SimMath.Sqrt(difference);
            }

            return difference / RootLevelHead;
        }

        /// <summary>
        /// The water a sill of width passes in seconds with depth of water over it,
        /// the upstream side's head falling give per m³: the weir law,
        /// ⅔ × discharge × width × √(2g) × depth^1.5, solved over the step.
        /// </summary>
        public double Weir(double width, double depth, double give, double seconds)
        {
            double rate = _weirDischarge * width * _rootTwoG;
            if (give <= 0.0)
            {
                return rate * depth * SimMath.Sqrt(depth) * seconds;
            }

            double inverseRoot = (1.0 / SimMath.Sqrt(depth)) + (rate * give * seconds * 0.5);
            return (depth - (1.0 / (inverseRoot * inverseRoot))) / give;
        }

        /// <summary>
        /// The flow through a wall's opening width wide from bottom to top, the water
        /// at high on one side and low on the other, in m³/s: the orifice law where both
        /// sides are over it, the weir law summed over the rest of its wet height.
        /// </summary>
        public double WallFlow(double width, double bottom, double top, double high, double low)
        {
            double rate = _discharge * width * _rootTwoG;
            double flow = 0.0;
            double under = SimMath.Min(low, top) - bottom;
            if (under > 0.0)
            {
                flow += rate * under * Root(high - low);
            }

            double from = SimMath.Max(bottom, low);
            double to = SimMath.Min(top, high);
            if (to > from)
            {
                double deep = high - from;
                double shallow = high - to;
                flow += rate * 2.0 / 3.0 * ((deep * SimMath.Sqrt(deep)) - (shallow * SimMath.Sqrt(shallow)));
            }

            return flow;
        }
    }
}
