using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The sim's own trigonometry, power and rounding (ExactMath, SimMath), three ways: to
    /// the bit against a table every platform and runtime is held to
    /// (sim/Core.Tests/Golden/exact_math.txt, which the editor's Mono reads too:
    /// Assets/Tests/EditMode/MonoMatchTests), within a unit in the last place of this
    /// platform's own library over seeded numbers, and at the edges — zeros and their signs,
    /// the infinities, NaN, the quarter turns.
    /// </summary>
    public class ExactMathTests
    {
        private const int Sampled = 200000;

        private static readonly double[] Edges =
        {
            0.0, -0.0, double.Epsilon, -double.Epsilon, 2.2250738585072014e-308, 1e-300, -1e-300, 1e-20, 7.450580596923828e-09,
            3.725290298461914e-09, 1e-5, 0.1, 0.25, 0.4375, 0.5, -0.5, 0.6744, 0.6875, 0.7853981633974483, 0.7853981633974484,
            0.975, 0.9999999999999999, 1.0, -1.0, 1.0000000000000002, 1.1875, 1.5, 1.5707963267948966, -1.5707963267948966,
            2.0, 2.4375, 2.356194490192345, 3.0, 3.141592653589793, -3.141592653589793, 4.71238898038469, 6.283185307179586,
            10.0, 100.0, 1e5, 1647099.3291652855, 1647099.3291652858, 1e10, 1e15, 9007199254740992.0, 1e22, 7.378697629483821e19,
            1e100, 1e300, double.MaxValue, -double.MaxValue, double.PositiveInfinity, double.NegativeInfinity, double.NaN,
        };

        private static readonly string[] OfOne = { "sin", "cos", "tan", "atan", "asin", "round", "even", "single" };

        private static readonly string[] OfTwo = { "atan2", "pow" };

        /// <summary>A function of the table's by its name there; MonoMatchTests names them the same.</summary>
        public static double Worked(string name, double a, double b)
        {
            switch (name)
            {
                case "sin":
                    return SimMath.Sin(a);
                case "cos":
                    return SimMath.Cos(a);
                case "tan":
                    return SimMath.Tan(a);
                case "atan":
                    return SimMath.Atan(a);
                case "asin":
                    return ExactMath.Asin(a);
                case "round":
                    return SimMath.RoundHalfAway(a);
                case "even":
                    return SimMath.RoundHalfEven(a);
                case "single":
                    return SimMath.RoundToSingle(a);
                case "atan2":
                    return SimMath.Atan2(a, b);
                case "pow":
                    return SimMath.Pow(a, b);
                default:
                    throw new ArgumentException(name);
            }
        }

        [Test]
        [Category("Golden")]
        public void EveryPlatformWorksTheTableToTheBit()
        {
            StringBuilder text = new StringBuilder();
            foreach (string name in OfOne)
            {
                Numbers numbers = new Numbers(name.Length + 77);
                List<double> asked = new List<double>(Edges);
                for (int i = 0; i < 100; i++)
                {
                    asked.Add(i % 2 == 0 ? numbers.Within(name == "asin" ? 1.0 : 12.0) : numbers.Any());
                }

                foreach (double a in asked)
                {
                    text.Append(name).Append(' ').Append(Hex(a)).Append(' ').Append(Hex(Worked(name, a, 0.0))).Append('\n');
                }
            }

            foreach (string name in OfTwo)
            {
                Numbers numbers = new Numbers(name.Length + 78);
                List<double[]> asked = new List<double[]>();
                for (int edge = 0; edge < Edges.Length; edge += 4)
                {
                    foreach (double b in new[] { 0.0, -0.0, 0.5, -1.0, 3.0, 1.0 / 3.0, 4294967297.0, double.NegativeInfinity, double.NaN })
                    {
                        asked.Add(new[] { Edges[edge], b });
                        asked.Add(new[] { b, Edges[edge] });
                    }
                }

                for (int i = 0; i < 250; i++)
                {
                    asked.Add(Pair(name, numbers, i));
                }

                foreach (double[] pair in asked)
                {
                    text.Append(name).Append(' ').Append(Hex(pair[0])).Append(' ').Append(Hex(pair[1])).Append(' ')
                        .Append(Hex(Worked(name, pair[0], pair[1]))).Append('\n');
                }
            }

            Assert.That(Goldens.Check("exact_math", text.ToString(), "table of the sim's maths"), Is.True, "the table is recorded");
        }

        [Test]
        public void TheSineCosineAndTangentAreThePlatformsWithinAUnitInTheLastPlace()
        {
            Held("sin", Math.Sin, x => x);
            Held("cos", Math.Cos, x => x);
            Held("tan", Math.Tan, x => x);
        }

        /// <summary>
        /// The doubles nearest a whole count of quarter turns, where what is left of the angle
        /// is all cancellation, and those nearest a great count, past where π/2 in three parts
        /// is enough (2^20 quarter turns).
        /// </summary>
        [Test]
        public void TheQuarterTurnsAreThePlatformsWithinAUnitInTheLastPlace()
        {
            long off = 0;
            int asked = 0;
            for (int turn = 1; turn <= 40000; turn++)
            {
                foreach (double angle in new[] { turn * 1.5707963267948966, -turn * 1.5707963267948966, turn * 1048576.0 * 1.5707963267948966 })
                {
                    off += Apart("sin", angle, 0.0, Math.Sin(angle));
                    off += Apart("cos", angle, 0.0, Math.Cos(angle));
                    off += Apart("tan", angle, 0.0, Math.Tan(angle));
                    asked += 3;
                }
            }

            TestContext.Out.WriteLine("quarter turns: one ulp from the platform's at " + off + " of " + asked + ", never more");
        }

        [Test]
        public void TheArcsAreThePlatformsWithinAUnitInTheLastPlace()
        {
            Held("atan", Math.Atan, x => x);
            Held("asin", Math.Asin, x => SimMath.Clamp(x, -1.0, 1.0));
            Numbers numbers = new Numbers(5);
            long off = 0;
            for (int i = 0; i < Sampled; i++)
            {
                double[] pair = Pair("atan2", numbers, i);
                off += Apart("atan2", pair[0], pair[1], Math.Atan2(pair[0], pair[1]));
            }

            TestContext.Out.WriteLine("atan2: one ulp from the platform's at " + off + " of " + Sampled + ", never more");
        }

        [Test]
        public void ThePowerIsThePlatformsWithinAUnitInTheLastPlace()
        {
            Numbers numbers = new Numbers(6);
            long off = 0;
            for (int i = 0; i < Sampled; i++)
            {
                double[] pair = Pair("pow", numbers, i);
                off += Apart("pow", pair[0], pair[1], Math.Pow(pair[0], pair[1]));
            }

            TestContext.Out.WriteLine("pow: one ulp from the platform's at " + off + " of " + Sampled + ", never more");
        }

        [Test]
        public void TheRoundingIsTheRuntimesToTheBit()
        {
            Numbers numbers = new Numbers(7);
            List<double> asked = new List<double>(Edges);
            asked.AddRange(new[] { 0.49999999999999994, -0.49999999999999994, 0.5, 1.5, 2.5, -2.5, 4503599627370495.5, 4503599627370496.5, -0.3 });
            for (int i = 0; i < Sampled; i++)
            {
                double any = numbers.Any();
                asked.Add(i % 3 == 0 ? any : (i % 3 == 1 ? numbers.Within(1e6) : SimMath.Floor(numbers.Within(1e6)) + 0.5));
            }

            foreach (double a in asked)
            {
                Assert.That(Hex(SimMath.RoundHalfAway(a)), Is.EqualTo(Hex(Math.Round(a, MidpointRounding.AwayFromZero))), "half away, " + Hex(a));
                Assert.That(Hex(SimMath.RoundHalfEven(a)), Is.EqualTo(Hex(Math.Round(a, MidpointRounding.ToEven))), "half to even, " + Hex(a));
                if (!double.IsNaN(a))
                {
                    Assert.That(Hex(SimMath.RoundToSingle(a)), Is.EqualTo(Hex((double)(float)a)), "to a 32-bit float, " + Hex(a));
                }
            }
        }

        /// <summary>
        /// Every place a double can round to a 32-bit float awkwardly — a float, the halfway
        /// point between it and the next, a double's last place either side of both — at every
        /// exponent a float has, through its subnormals, to the edge of its overflow and under
        /// its least step, rounds as a cast to a float rounds it.
        /// </summary>
        [Test]
        public void EveryFloatsEdgesRoundAsACastRoundsThem()
        {
            Numbers numbers = new Numbers(11);
            List<double> asked = new List<double>
            {
                SimMath.PowerOfTwo(-150), SimMath.PowerOfTwo(-151), SimMath.PowerOfTwo(-149) * 1.5,
                SimMath.PowerOfTwo(-1022), SimMath.PowerOfTwo(-1074), (double)float.MaxValue,
                SimMath.PowerOfTwo(128) - SimMath.PowerOfTwo(103), SimMath.PowerOfTwo(128) - SimMath.PowerOfTwo(104),
                SimMath.PowerOfTwo(128), SimMath.PowerOfTwo(1023), double.MaxValue, double.Epsilon,
            };
            for (int exponent = -150; exponent <= 128; exponent++)
            {
                for (int i = 0; i < 64; i++)
                {
                    // A float of that exponent, or a subnormal one under 2^-126.
                    double step = SimMath.PowerOfTwo(SimMath.Max(exponent, -126) - 23);
                    double whole = SimMath.Floor(numbers.Within(1.0) * 8388608.0) + 8388608.0;
                    double near = exponent < -126 ? SimMath.Floor(numbers.Within(1.0) * 8388608.0) * step : whole * step;
                    double halfway = near + (step * 0.5);
                    foreach (double at in new[] { near, halfway })
                    {
                        long bits = BitConverter.DoubleToInt64Bits(at);
                        asked.Add(at);
                        asked.Add(BitConverter.Int64BitsToDouble(bits + 1));
                        asked.Add(BitConverter.Int64BitsToDouble(bits - 1));
                    }
                }
            }

            foreach (double a in asked)
            {
                foreach (double signed in new[] { a, -a })
                {
                    Assert.That(Hex(SimMath.RoundToSingle(signed)), Is.EqualTo(Hex((double)(float)signed)), "to a 32-bit float, " + Hex(signed));
                }
            }
        }

        /// <summary>
        /// Two to every whole power is what doubling or halving one that many times comes to,
        /// written in its bits or not: down through the subnormals to nothing, up to infinity.
        /// </summary>
        [Test]
        public void ThePowersOfTwoAreTheDoublingsAndHalvings()
        {
            for (int exponent = -1100; exponent <= 1100; exponent++)
            {
                double halved = 1.0;
                for (int i = 0; i < exponent; i++)
                {
                    halved *= 2.0;
                }

                for (int i = 0; i > exponent; i--)
                {
                    halved *= 0.5;
                }

                Assert.That(Hex(SimMath.PowerOfTwo(exponent)), Is.EqualTo(Hex(halved)), "two to the " + exponent);
            }
        }

        /// <summary>
        /// The sim counts on a * b + c being a product rounded and then a sum rounded, which
        /// is what .NET and Mono compile it to. A compiler that fuses the two (a C++ one may,
        /// under IL2CPP, where the processor has the instruction: every ARM64 one) answers
        /// 2^-54 here, and every digest with it. This is the test's own code, not the sim's:
        /// it tells of the compiler and the runtime it runs under.
        /// </summary>
        [Test]
        public void AProductIsRoundedBeforeItIsAddedTo()
        {
            double a = 1.0 + 7.450580596923828e-09;
            Assert.That(TimesPlus(a, a, -(1.0 + 1.4901161193847656e-08)), Is.EqualTo(0.0), "(1 + 2^-27)² − (1 + 2^-26), the square rounded first");
        }

        [Test]
        public void TheEdgesAreC99s()
        {
            double inf = double.PositiveInfinity;
            double nan = double.NaN;
            double halfPi = 1.5707963267948966;
            double pi = 3.141592653589793;

            Same(SimMath.Sin(0.0), 0.0);
            Same(SimMath.Sin(-0.0), -0.0);
            Same(SimMath.Sin(double.Epsilon), double.Epsilon);
            Same(SimMath.Cos(0.0), 1.0);
            Same(SimMath.Cos(-0.0), 1.0);
            Same(SimMath.Tan(-0.0), -0.0);
            Same(SimMath.Atan(-0.0), -0.0);
            Same(SimMath.Atan(inf), halfPi);
            Same(SimMath.Atan(-inf), -halfPi);
            Same(ExactMath.Asin(-0.0), -0.0);
            Same(ExactMath.Asin(1.0), halfPi);
            Same(ExactMath.Asin(-1.0), -halfPi);
            Same(SimMath.Asin(2.0), SimMath.Pi / 2.0);
            Same(SimMath.Asin(-2.0), -SimMath.Pi / 2.0);
            foreach (double none in new[] { SimMath.Sin(inf), SimMath.Cos(-inf), SimMath.Tan(inf), SimMath.Sin(nan), SimMath.Atan(nan), ExactMath.Asin(1.0000000000000002), ExactMath.Asin(nan), SimMath.Atan2(nan, 1.0), SimMath.Atan2(1.0, nan), SimMath.Pow(-8.0, 1.0 / 3.0), SimMath.Pow(nan, 2.0), SimMath.Pow(2.0, nan), SimMath.Pow(-1.0, 0.5) })
            {
                Assert.That(Hex(none), Is.EqualTo("fff8000000000000"), "the one NaN");
            }

            Same(SimMath.Atan2(0.0, 1.0), 0.0);
            Same(SimMath.Atan2(-0.0, 1.0), -0.0);
            Same(SimMath.Atan2(0.0, -1.0), pi);
            Same(SimMath.Atan2(-0.0, -1.0), -pi);
            Same(SimMath.Atan2(0.0, 0.0), 0.0);
            Same(SimMath.Atan2(-0.0, 0.0), -0.0);
            Same(SimMath.Atan2(0.0, -0.0), pi);
            Same(SimMath.Atan2(-0.0, -0.0), -pi);
            Same(SimMath.Atan2(1.0, 0.0), halfPi);
            Same(SimMath.Atan2(-1.0, -0.0), -halfPi);
            Same(SimMath.Atan2(inf, inf), pi / 4.0);
            Same(SimMath.Atan2(-inf, inf), -pi / 4.0);
            Same(SimMath.Atan2(inf, -inf), 3.0 * (pi / 4.0));
            Same(SimMath.Atan2(1.0, inf), 0.0);
            Same(SimMath.Atan2(-1.0, inf), -0.0);
            Same(SimMath.Atan2(1.0, -inf), pi);
            Same(SimMath.Atan2(-1.0, -inf), -pi);
            Same(SimMath.Atan2(inf, 1.0), halfPi);
            Same(SimMath.Atan2(1e300, -1e-300), halfPi);
            Same(SimMath.Atan2(-1e300, -1e-300), -halfPi);
            Same(SimMath.Atan2(1e-300, -1e300), pi);

            Same(SimMath.Pow(0.0, 0.0), 1.0);
            Same(SimMath.Pow(nan, 0.0), 1.0);
            Same(SimMath.Pow(1.0, nan), 1.0);
            Same(SimMath.Pow(-1.0, inf), 1.0);
            Same(SimMath.Pow(-1.0, -inf), 1.0);
            Same(SimMath.Pow(0.5, inf), 0.0);
            Same(SimMath.Pow(0.5, -inf), inf);
            Same(SimMath.Pow(2.0, inf), inf);
            Same(SimMath.Pow(2.0, -inf), 0.0);
            Same(SimMath.Pow(0.0, -1.0), inf);
            Same(SimMath.Pow(-0.0, -1.0), -inf);
            Same(SimMath.Pow(-0.0, -2.0), inf);
            Same(SimMath.Pow(-0.0, 3.0), -0.0);
            Same(SimMath.Pow(-0.0, 2.0), 0.0);
            Same(SimMath.Pow(-inf, 3.0), -inf);
            Same(SimMath.Pow(-inf, -3.0), -0.0);
            Same(SimMath.Pow(inf, -1.0), 0.0);
            Same(SimMath.Pow(-2.0, 3.0), -8.0);
            Same(SimMath.Pow(-2.0, 4.0), 16.0);
            Same(SimMath.Pow(-2.0, -1.0), -0.5);
            Same(SimMath.Pow(2.0, 10.0), 1024.0);
            Same(SimMath.Pow(2.0, -1074.0), double.Epsilon);
            Same(SimMath.Pow(2.0, -1075.0), 0.0);
            Same(SimMath.Pow(2.0, 1023.0), 8.98846567431158e307);
            Same(SimMath.Pow(2.0, 1024.0), inf);
            Same(SimMath.Pow(-2.0, 1025.0), -inf);
            Same(SimMath.Pow(10.0, 2.0), 100.0);
            Same(SimMath.Pow(9.0, 0.5), 3.0);
            Same(SimMath.Pow(8.0, 1.0 / 3.0), 2.0);
            Same(SimMath.Pow(1e-320, 0.5), Math.Sqrt(1e-320));
            Same(SimMath.Pow(0.999999, 1e15), 0.0);
            Same(SimMath.Pow(1.000001, 1e15), inf);
            Same(SimMath.Pow(-1.000001, 4294967297.0), -inf);
            Assert.That(Apart("pow", -1.0000000001, 4294967297.0, Math.Pow(-1.0000000001, 4294967297.0)), Is.LessThanOrEqualTo(1));
        }

        /// <summary>A function of one number against the platform's, over seeded numbers of every size.</summary>
        private static void Held(string name, Func<double, double> platforms, Func<double, double> asked)
        {
            Numbers numbers = new Numbers(name.Length);
            long off = 0;
            foreach (double edge in Edges)
            {
                off += Apart(name, asked(edge), 0.0, platforms(asked(edge)));
            }

            for (int i = 0; i < Sampled; i++)
            {
                double a = asked(i % 4 == 3 ? numbers.Any() : numbers.Within(i % 4 == 0 ? 1.0 : (i % 4 == 1 ? 12.0 : 1e6)));
                off += Apart(name, a, 0.0, platforms(a));
            }

            TestContext.Out.WriteLine(name + ": one ulp from the platform's at " + off + " of " + (Sampled + Edges.Length) + ", never more");
        }

        /// <summary>
        /// How many doubles apart the sim's answer and the platform's are, nothing when both
        /// are NaN: none or one, and more fails.
        /// </summary>
        private static long Apart(string name, double a, double b, double platforms)
        {
            double ours = Worked(name, a, b);
            if (double.IsNaN(ours) || double.IsNaN(platforms))
            {
                Assert.That(double.IsNaN(ours), Is.EqualTo(double.IsNaN(platforms)), name + " " + Hex(a) + " " + Hex(b) + ": NaN for one alone");
                return 0;
            }

            long apart = Math.Abs(Place(ours) - Place(platforms));
            if (apart > 1)
            {
                Assert.Fail(name + " " + Hex(a) + " " + Hex(b) + ": " + Hex(ours) + ", the platform's " + Hex(platforms));
            }

            return apart;
        }

        /// <summary>A double's place in their order, so two neighbours are one apart.</summary>
        private static long Place(double value)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            return bits < 0 ? long.MinValue - bits : bits;
        }

        private static double[] Pair(string name, Numbers numbers, int i)
        {
            if (name == "atan2")
            {
                return i % 3 == 0 ? new[] { numbers.Any(), numbers.Any() } : new[] { numbers.Within(10.0), numbers.Within(10.0) };
            }

            switch (i % 5)
            {
                case 0:
                    return new[] { Math.Abs(numbers.Within(50.0)), numbers.Within(8.0) };
                case 1:
                    return new[] { Math.Abs(numbers.Any()), numbers.Within(3.0) };
                case 2:
                    // A number near one to a great power, past 2^31 as often as not: fdlibm's
                    // own constants are a hundred units in the last place out here.
                    return new[] { 1.0 + (numbers.Within(1.0) * (i % 2 == 0 ? 1e-6 : 3e-10)), numbers.Within(i % 2 == 0 ? 1e10 : 1e13) };
                case 3:
                    return new[] { numbers.Within(20.0), SimMath.Floor(numbers.Within(40.0)) };
                default:
                    return new[] { Math.Abs(numbers.Within(4.0)), numbers.Within(700.0) };
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double TimesPlus(double a, double b, double c)
        {
            return (a * b) + c;
        }

        private static void Same(double worked, double expected)
        {
            Assert.That(Hex(worked), Is.EqualTo(Hex(expected)));
        }

        private static string Hex(double value)
        {
            return BitConverter.DoubleToInt64Bits(value).ToString("x16", CultureInfo.InvariantCulture);
        }

        /// <summary>Seeded numbers from whole-number arithmetic alone (splitmix64), so every runtime draws the same.</summary>
        private sealed class Numbers
        {
            private ulong _state;

            public Numbers(int seed)
            {
                _state = (ulong)seed;
            }

            /// <summary>A number within a span either side of nothing.</summary>
            public double Within(double span)
            {
                return (((Next() >> 11) * (1.0 / 9007199254740992.0) * 2.0) - 1.0) * span;
            }

            /// <summary>Any finite double: its bits drawn, so every size comes as often.</summary>
            public double Any()
            {
                while (true)
                {
                    double drawn = BitConverter.Int64BitsToDouble(unchecked((long)Next()));
                    if (!double.IsNaN(drawn) && !double.IsInfinity(drawn))
                    {
                        return drawn;
                    }
                }
            }

            private ulong Next()
            {
                unchecked
                {
                    _state += 0x9E3779B97F4A7C15UL;
                    ulong z = _state;
                    z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                    z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                    return z ^ (z >> 31);
                }
            }
        }
    }
}
