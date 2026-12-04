namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// A square system of linear equations solved (SinkStepper's solve together): row by row
    /// in a fixed order, so the same system gives the same answer to the last bit (D4). Only
    /// +, −, ×, ÷ on 64-bit floats run here (R21).
    /// </summary>
    public static class LinearSystem
    {
        /// <summary>
        /// The x for which the matrix (rows of count) times x is the values:
        /// Gauss's elimination, the largest pivot first. A row is taken from another only where
        /// the pivot's row is not 0, and only from a row whose own entry under the pivot is not 0:
        /// taking factor × 0 leaves every number as it was — none is ever -0, the slopes starting
        /// at +0 and a difference that comes to 0 being +0 — and a factor of 0 takes nothing.
        /// Where the factor is not finite, or the pivot is not a number (so every factor is
        /// not, 0 over it too), the whole row is taken as it stands.
        /// </summary>
        public static double[] Solved(double[] matrix, double[] values, int count)
        {
            double[] x = new double[count];
            Solve((double[])matrix.Clone(), (double[])values.Clone(), count, new int[count], x);
            return x;
        }

        /// <summary>
        /// Solved() worked in place, with nothing made: the matrix (its first count rows of count)
        /// and the values eliminated where they stand — neither of any use after — and the x put
        /// into solution, its first count places; filled a place per column to work in. What
        /// SinkStepper's solve together asks thousands of times a bake, on matrices it fills
        /// afresh each time.
        /// </summary>
        public static void Solve(double[] m, double[] v, int count, int[] filled, double[] solution)
        {
            for (int column = 0; column < count; column++)
            {
                int pivot = column;
                for (int row = column + 1; row < count; row++)
                {
                    if (SimMath.Abs(m[(row * count) + column]) > SimMath.Abs(m[(pivot * count) + column]))
                    {
                        pivot = row;
                    }
                }

                if (pivot != column)
                {
                    for (int at = 0; at < count; at++)
                    {
                        double kept = m[(column * count) + at];
                        m[(column * count) + at] = m[(pivot * count) + at];
                        m[(pivot * count) + at] = kept;
                    }

                    double keptValue = v[column];
                    v[column] = v[pivot];
                    v[pivot] = keptValue;
                }

                double lead = m[(column * count) + column];
                if (lead == 0.0)
                {
                    continue;
                }

                // Over a pivot not a number, 0 is no factor of 0: every row is taken whole.
                bool known = !double.IsNaN(lead);
                int from = column * count;
                int filledCount = 0;
                for (int at = column; at < count; at++)
                {
                    if (m[from + at] != 0.0)
                    {
                        filled[filledCount] = at;
                        filledCount++;
                    }
                }

                for (int row = column + 1; row < count; row++)
                {
                    int to = row * count;
                    if (known && m[to + column] == 0.0)
                    {
                        continue;
                    }

                    double factor = m[to + column] / lead;
                    if (factor == 0.0)
                    {
                        continue;
                    }

                    if (!double.IsNaN(factor) && !double.IsInfinity(factor))
                    {
                        for (int index = 0; index < filledCount; index++)
                        {
                            int at = filled[index];
                            m[to + at] -= factor * m[from + at];
                        }
                    }
                    else
                    {
                        for (int at = column; at < count; at++)
                        {
                            m[to + at] -= factor * m[from + at];
                        }
                    }

                    v[row] -= factor * v[column];
                }
            }

            for (int row = count - 1; row > -1; row--)
            {
                double sum = v[row];
                for (int at = row + 1; at < count; at++)
                {
                    sum -= m[(row * count) + at] * solution[at];
                }

                double lead = m[(row * count) + row];
                solution[row] = lead != 0.0 ? sum / lead : 0.0;
            }
        }

        /// <summary>
        /// The largest of the values whatever its sign, 0 for none: how far a system's
        /// surpluses stand from solved.
        /// </summary>
        public static double Largest(double[] values)
        {
            return Largest(values, values.Length);
        }

        /// <summary>Largest() of the first count of the values.</summary>
        public static double Largest(double[] values, int count)
        {
            double most = 0.0;
            for (int index = 0; index < count; index++)
            {
                most = SimMath.Max(most, SimMath.Abs(values[index]));
            }

            return most;
        }
    }
}
