namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Which way the ship points as a whole (§5b.1): a rotation from ship space to the
    /// world, nine numbers row by row, never three angles. She pitches about the world's
    /// athwartships axis and rolls about her own length, so her bow never swings off its
    /// heading (she never yaws); each turn is a small one, built from a power series and
    /// squared back up, and every step leaves the rotation square — its columns unit and
    /// at right angles. Only +, −, ×, ÷ and square roots on 64-bit floats run here — no
    /// sine or cosine (D4, R21).
    /// </summary>
    public static class Attitude
    {
        /// <summary>Upright: ship space is the world's.</summary>
        public static double[] Level()
        {
            return new double[] { 1.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 1.0 };
        }

        /// <summary>
        /// A rotation pitched by an angle in radians about the world's athwartships
        /// axis (+z): a positive angle lifts her bow.
        /// </summary>
        public static double[] Pitched(double[] rotation, double angle)
        {
            double[] turn = Turn(angle);
            double c = turn[0];
            double s = turn[1];
            double[] made = (double[])rotation.Clone();
            for (int column = 0; column < 3; column++)
            {
                double x = rotation[column];
                double y = rotation[3 + column];
                made[column] = (c * x) - (s * y);
                made[3 + column] = (s * x) + (c * y);
            }

            return made;
        }

        /// <summary>
        /// A rotation rolled by an angle in radians about her own length (+x): a
        /// positive angle puts her starboard side down.
        /// </summary>
        public static double[] Rolled(double[] rotation, double angle)
        {
            double[] turn = Turn(angle);
            double c = turn[0];
            double s = turn[1];
            double[] made = (double[])rotation.Clone();
            for (int row = 0; row < 3; row++)
            {
                double y = rotation[(row * 3) + 1];
                double z = rotation[(row * 3) + 2];
                made[(row * 3) + 1] = (c * y) + (s * z);
                made[(row * 3) + 2] = (-s * y) + (c * z);
            }

            return made;
        }

        /// <summary>
        /// A rotation squared back up: her length made a unit, her up made a unit at
        /// right angles to it, her beam the two's cross product.
        /// </summary>
        public static double[] Squared(double[] rotation)
        {
            double ax = rotation[0];
            double ay = rotation[3];
            double az = rotation[6];
            double length = SimMath.Sqrt((ax * ax) + (ay * ay) + (az * az));
            ax /= length;
            ay /= length;
            az /= length;
            double bx = rotation[1];
            double by = rotation[4];
            double bz = rotation[7];
            double along = (ax * bx) + (ay * by) + (az * bz);
            bx -= along * ax;
            by -= along * ay;
            bz -= along * az;
            length = SimMath.Sqrt((bx * bx) + (by * by) + (bz * bz));
            bx /= length;
            by /= length;
            bz /= length;
            return new double[]
            {
                ax,
                bx,
                (ay * bz) - (az * by),
                ay,
                by,
                (az * bx) - (ax * bz),
                az,
                bz,
                (ax * by) - (ay * bx),
            };
        }

        /// <summary>
        /// How far a rotation is from square: the most any entry of its transpose
        /// times itself stands off the identity's.
        /// </summary>
        public static double Squareness(double[] rotation)
        {
            double worst = 0.0;
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    double dot = 0.0;
                    for (int k = 0; k < 3; k++)
                    {
                        dot += rotation[(k * 3) + i] * rotation[(k * 3) + j];
                    }

                    worst = SimMath.Max(worst, SimMath.Abs(dot - (i == j ? 1.0 : 0.0)));
                }
            }

            return worst;
        }

        /// <summary>The world's up in a rotation's ship axes: x, y, z.</summary>
        public static double[] Up(double[] rotation)
        {
            return new double[] { rotation[3], rotation[4], rotation[5] };
        }

        /// <summary>
        /// Where ship point (x, y, z) stands from her origin along the world's horizontal
        /// axes under a rotation: forward (x), and athwartships (z).
        /// </summary>
        public static double Ahead(double[] rotation, double x, double y, double z)
        {
            return (rotation[0] * x) + (rotation[1] * y) + (rotation[2] * z);
        }

        public static double Abeam(double[] rotation, double x, double y, double z)
        {
            return (rotation[6] * x) + (rotation[7] * y) + (rotation[8] * z);
        }

        /// <summary>
        /// The sine of an angle in degrees, within a right angle either way: its power
        /// series to the fifteenth power, always the same eight terms in the same order, so a
        /// limit in degrees from the data is read inside the bake without a sine (R21).
        /// </summary>
        public static double SineOfDegrees(double degrees)
        {
            double x = degrees * SimMath.Pi / 180.0;
            double term = x;
            double sum = x;
            for (int power = 3; power < 16; power += 2)
            {
                term *= -x * x / (power * (power - 1));
                sum += term;
            }

            return sum;
        }

        /// <summary>
        /// The cosine and sine of a small turn of an angle in radians: their power series
        /// to the seventh power, made exactly a unit.
        /// </summary>
        private static double[] Turn(double angle)
        {
            double square = angle * angle;
            double c = 1.0 - (square / 2.0 * (1.0 - (square / 12.0 * (1.0 - (square / 30.0)))));
            double s = angle * (1.0 - (square / 6.0 * (1.0 - (square / 20.0 * (1.0 - (square / 42.0))))));
            double length = SimMath.Sqrt((c * c) + (s * s));
            return new double[] { c / length, s / length };
        }
    }
}
