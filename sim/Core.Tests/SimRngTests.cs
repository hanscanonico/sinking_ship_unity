using System;
using System.Globalization;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The expected values are what Godot 4.7.1's RandomNumberGenerator printed for the
    /// same calls in the same order (tools/godot_goldens/rng.gd).
    /// </summary>
    public class SimRngTests
    {
        private static readonly object[] Streams =
        {
            new object[]
            {
                0L, -8330585842245805678L, new uint[] { 881477183, 1327520283, 692503688, 2153658078 },
                5735713945700390950L, new[] { "0.35858086", "0.16886616", "0.8592844", "0.4720523" },
                new[] { 0, 2, -3, 3, 78826807, -1722911972 }, -0.9336209, 0.0007100023, 7507558396522538461L,
            },
            new object[]
            {
                1L, -1966449618399012673L, new uint[] { 1811587497, 683407368, 2033395789, 2375931748 },
                -5114255963836862429L, new[] { "0.5098096", "0.7420217", "0.5238704", "0.047453605" },
                new[] { 0, 3, -1, 5, 1007932533, -1794889190 }, 3.3896546, 0.0002960723, -6687483403167069034L,
            },
            new object[]
            {
                1701L, 7273103727351848851L, new uint[] { 3955875504, 4277695469, 767740247, 4183601152 },
                -3319028467615990729L, new[] { "0.5694602", "0.5756972", "0.61385804", "0.16884331" },
                new[] { 0, 5, 0, 8, 1519161240, -1295992676 }, -1.1542428, 0.0007882468, 8529449610303254810L,
            },
            new object[]
            {
                -5L, -3257778814060667471L, new uint[] { 1375664790, 3233470852, 2332301320, 430745047 },
                4645331272258002997L, new[] { "0.289787", "0.7223472", "0.8806126", "0.13117953" },
                new[] { 0, 1, 0, 7, 2126523628, 2076102018 }, 5.6856165, 0.0007223099, 4695791100132369472L,
            },
            new object[]
            {
                9223372036854775807L, -5471350029237822875L,
                new uint[] { 4170432008, 1676574689, 3789296211, 17063833 },
                7362311818382868521L, new[] { "0.19421153", "0.01731948", "0.82946455", "0.5758367" },
                new[] { 0, 4, 2, 2, 1177520406, -75901255 }, 1.5368915, 0.000515881, -5967515914352181468L,
            },
        };

        private static readonly int[][] Ranges =
        {
            new[] { 0, 0 }, new[] { 1, 6 }, new[] { -3, 3 }, new[] { 10, 2 },
            new[] { 0, int.MaxValue }, new[] { int.MinValue, int.MaxValue },
        };

        [TestCaseSource(nameof(Streams))]
        public void DrawsWhatGodotDraws(
            long seed,
            long seededState,
            uint[] ints,
            long stateAfterInts,
            string[] floats,
            int[] ranged,
            double floatRangeA,
            double floatRangeB,
            long finalState)
        {
            var rng = new SimRng(seed);
            Assert.That(rng.Seed, Is.EqualTo(seed));
            Assert.That(rng.State, Is.EqualTo(seededState));
            foreach (uint expected in ints)
            {
                Assert.That(rng.Randi(), Is.EqualTo(expected));
            }

            Assert.That(rng.State, Is.EqualTo(stateAfterInts));
            foreach (string expected in floats)
            {
                // Godot printed the shortest text that reads back as its 32-bit float.
                float godot = float.Parse(expected, CultureInfo.InvariantCulture);
                Assert.That((float)rng.Randf(), Is.EqualTo(godot));
            }

            for (int i = 0; i < Ranges.Length; i++)
            {
                Assert.That(rng.RandiRange(Ranges[i][0], Ranges[i][1]), Is.EqualTo(ranged[i]), "range " + i);
            }

            // Godot scales in 32-bit floats and printed the shortest text that reads back as its answer.
            Assert.That(rng.RandfRange(-2.5, 7.25), Is.EqualTo((double)(float)floatRangeA));
            Assert.That(rng.RandfRange(0.0, 1e-3), Is.EqualTo((double)(float)floatRangeB));
            Assert.That(rng.State, Is.EqualTo(finalState));
        }

        [Test]
        public void RoundToSingleRoundsAsACastToAThirtyTwoBitFloat()
        {
            var rng = new SimRng(7);
            double[] edges =
            {
                0.0, -0.0, 1.0, -1.0, 0.1, 16777217.0, 16777219.0, 1.0000000596046448, 1.0000001788139343,
                1e-40, -1e-40, 1.4e-45, 7e-46, 3.4028234663852886e38, 3.4028235677973366e38, 1e39, -1e39,
                double.PositiveInfinity, double.NegativeInfinity, 4.9e-324,
            };
            foreach (double edge in edges)
            {
                Assert.That(
                    BitConverter.DoubleToInt64Bits(SimMath.RoundToSingle(edge)),
                    Is.EqualTo(BitConverter.DoubleToInt64Bits((double)(float)edge)),
                    edge.ToString("R", CultureInfo.InvariantCulture));
            }

            Assert.That(double.IsNaN(SimMath.RoundToSingle(double.NaN)), Is.True);
            for (int i = 0; i < 20000; i++)
            {
                // Any bits at all, then numbers of every size a float holds.
                long bits = ((long)rng.Randi() << 32) | rng.Randi();
                double any = BitConverter.Int64BitsToDouble(bits);
                double sized = (rng.Randf() - 0.5) * SimMath.PowerOfTwo(rng.RandiRange(-160, 130));
                foreach (double value in new[] { any, sized })
                {
                    if (double.IsNaN(value))
                    {
                        continue;
                    }

                    Assert.That(
                        BitConverter.DoubleToInt64Bits(SimMath.RoundToSingle(value)),
                        Is.EqualTo(BitConverter.DoubleToInt64Bits((double)(float)value)),
                        value.ToString("R", CultureInfo.InvariantCulture));
                }
            }
        }

        [Test]
        public void RandfIsExactlyAThirtyTwoBitFloat()
        {
            var rng = new SimRng(42);
            for (int i = 0; i < 10000; i++)
            {
                double value = rng.Randf();
                Assert.That(value, Is.InRange(0.0, 1.0));
                Assert.That((double)(float)value, Is.EqualTo(value));
            }
        }

        [Test]
        public void StateIsTheWholeGenerator()
        {
            var rng = new SimRng();
            rng.State = 123456789L;
            Assert.That(rng.Randi(), Is.EqualTo(0u));
            Assert.That(rng.State, Is.EqualTo(1188550798228355664L));
            Assert.That((float)rng.Randf(), Is.EqualTo(0.67291796f));

            var first = new SimRng(1701);
            first.Randi();
            var second = new SimRng(9);
            second.State = first.State;
            for (int i = 0; i < 20; i++)
            {
                Assert.That(second.Randi(), Is.EqualTo(first.Randi()));
            }
        }

        [TestCase("1701:match", 2581874613u)]
        [TestCase("1701:sink", 3852827965u)]
        [TestCase("1701:bonus", 2569326671u)]
        [TestCase("1701:0", 2116696472u)]
        [TestCase("1701:7", 2116696479u)]
        [TestCase("é€😀x", 2108196338u)]
        public void HashesTextAsGodotDoes(string text, uint hash)
        {
            Assert.That(GodotHash.Of(text), Is.EqualTo(hash));
        }

        [Test]
        public void SeedStreamsDeriveTheGodotStreams()
        {
            Assert.That(SeedStreams.Derive(1701, "match").Randi(), Is.EqualTo(3750064246u));
            Assert.That(SeedStreams.Derive(1701, "sink").Randi(), Is.EqualTo(2232441634u));
            Assert.That(SeedStreams.Derive(1701, "bonus").Randi(), Is.EqualTo(1918639955u));
            Assert.That(SeedStreams.Derive(1701, 0).Randi(), Is.EqualTo(470219865u));
            Assert.That(SeedStreams.Derive(1701, 3).Randi(), Is.EqualTo(2509533441u));
            Assert.That(SeedStreams.Derive(1701, 7).Randi(), Is.EqualTo(957775267u));
        }

        [Test]
        public void OneStreamsDrawsNeverShiftAnothers()
        {
            SimRng sink = SeedStreams.Derive(5, "sink");
            SimRng match = SeedStreams.Derive(5, "match");
            for (int i = 0; i < 100; i++)
            {
                match.Randi();
            }

            Assert.That(sink.Randi(), Is.EqualTo(SeedStreams.Derive(5, "sink").Randi()));
        }
    }
}
