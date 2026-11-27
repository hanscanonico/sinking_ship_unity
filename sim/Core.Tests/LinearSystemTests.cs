using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_linear_system.gd. LinearSystem against
    /// the dense elimination it stands in for: the same answer to the last bit (D4) on
    /// sparse systems shaped like the stepper's solve together, on ones whose pivots run
    /// out, where a factor is not finite and where a pivot is not a number; and the answer
    /// on a small system.
    /// </summary>
    public class LinearSystemTests
    {
        private const long Seed = 31;
        private const int Systems = 40;

        /// <summary>The most cells a solve together holds, and the share of a row's entries that are set.</summary>
        private const int Largest = 60;
        private const double Filled = 0.1;

        [Test]
        public void SparseSystemsSolveToTheDenseAnswersBit()
        {
            SimRng rng = new SimRng(Seed);
            for (int system = 0; system < Systems; system++)
            {
                int count = rng.RandiRange(1, Largest);
                double[] matrix = Sparse(rng, count, system % 2 == 1);
                double[] values = Values(rng, count);
                double[] found = LinearSystem.Solved(matrix, values, count);
                double[] expected = Dense(matrix, values, count);
                GoldenText.Same(found, expected, "system " + system + " of " + count);
            }
        }

        [Test]
        public void AFactorNotFiniteTakesTheWholeRow()
        {
            // Infinite over infinite: the factor is NaN, and so is factor × 0, as in the dense.
            double[] matrix = { double.PositiveInfinity, 1.0, 0.0, double.PositiveInfinity, 0.0, 2.0, 0.0, 1.0, 1.0 };
            double[] values = { 1.0, 2.0, 3.0 };
            double[] found = LinearSystem.Solved(matrix, values, 3);
            GoldenText.Same(found, Dense(matrix, values, 3), "a factor not finite");
        }

        [Test]
        public void APivotNotANumberTakesEveryRowWhole()
        {
            // A NaN pivot: 0 over it is NaN, so the dense takes even a row with 0 under it whole.
            double[] matrix = { double.NaN, 1.0, 1.0, 0.0, 2.0, 0.0, 0.0, 0.0, 3.0 };
            double[] values = { 1.0, 2.0, 3.0 };
            double[] found = LinearSystem.Solved(matrix, values, 3);
            GoldenText.Same(found, Dense(matrix, values, 3), "a pivot not a number");
        }

        [Test]
        public void ASmallSystemIsSolved()
        {
            double[] matrix = { 2.0, 1.0, 0.0, 1.0, 3.0, 1.0, 0.0, 1.0, 4.0 };
            double[] values = { 3.0, 5.0, 5.0 };
            double[] found = LinearSystem.Solved(matrix, values, 3);
            for (int row = 0; row < 3; row++)
            {
                Assert.That(found[row], Is.EqualTo(1.0).Within(1e-12));
            }
        }

        /// <summary>
        /// The matrix (rows of count) times x is the values, as SinkStepper
        /// solved it before LinearSystem: every row taken from every other, whole.
        /// </summary>
        private static double[] Dense(double[] matrix, double[] values, int count)
        {
            double[] m = (double[])matrix.Clone();
            double[] v = (double[])values.Clone();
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

                for (int row = column + 1; row < count; row++)
                {
                    double factor = m[(row * count) + column] / lead;
                    if (factor == 0.0)
                    {
                        continue;
                    }

                    for (int at = column; at < count; at++)
                    {
                        m[(row * count) + at] -= factor * m[(column * count) + at];
                    }

                    v[row] -= factor * v[column];
                }
            }

            double[] x = new double[count];
            for (int row = count - 1; row > -1; row--)
            {
                double sum = v[row];
                for (int at = row + 1; at < count; at++)
                {
                    sum -= m[(row * count) + at] * x[at];
                }

                double lead = m[(row * count) + row];
                x[row] = lead != 0.0 ? sum / lead : 0.0;
            }

            return x;
        }

        /// <summary>
        /// A system of count rows like a solve together's slopes: a strong diagonal, a
        /// few entries either side, every other +0 — or with weak its diagonal often 0,
        /// so pivots run out and rows swap.
        /// </summary>
        private static double[] Sparse(SimRng rng, int count, bool weak)
        {
            double[] matrix = new double[count * count];
            for (int row = 0; row < count; row++)
            {
                for (int column = 0; column < count; column++)
                {
                    if (row != column && rng.Randf() < Filled)
                    {
                        matrix[(row * count) + column] = rng.RandfRange(-50.0, 50.0);
                    }
                }

                if (!weak || rng.Randf() < 0.5)
                {
                    matrix[(row * count) + row] = -rng.RandfRange(100.0, 2000.0);
                }
            }

            return matrix;
        }

        private static double[] Values(SimRng rng, int count)
        {
            double[] values = new double[count];
            for (int row = 0; row < count; row++)
            {
                values[row] = rng.Randf() < 0.8 ? rng.RandfRange(-1.0, 1.0) : 0.0;
            }

            return values;
        }
    }
}
