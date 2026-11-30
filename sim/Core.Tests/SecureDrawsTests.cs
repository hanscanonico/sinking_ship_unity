using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Net;
using SinkingShip.Socket;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/online/test_secure_draws.gd. A server's room codes
    /// come from SecureDraws (SH12, R9): every number below a count comes up and none past
    /// it, a u32 spans all 32 bits, and a CSPRNG that gives fewer bytes than asked draws
    /// nothing. Godot's test hears the error it pushes; nothing here pushes one.
    /// </summary>
    [TestFixture]
    public class SecureDrawsTests
    {
        private const int Draws = 2000;

        /// <summary>A CSPRNG that gives fewer bytes than asked.</summary>
        private sealed class Short : SecureDraws
        {
            protected override byte[] Bytes(int count)
            {
                return new byte[count - 1];
            }
        }

        [Test]
        public void BelowReachesEveryNumberAndNonePast()
        {
            SecureDraws draws = new SecureDraws();
            int count = RoomCodec.CodeLetters.Length;
            SortedSet<int> seen = new SortedSet<int>();
            for (int draw = 0; draw < Draws; draw++)
            {
                seen.Add(draws.Below(count));
            }

            List<int> every = new List<int>();
            for (int index = 0; index < count; index++)
            {
                every.Add(index);
            }

            Assert.That(seen, Is.EqualTo(every), "every letter, and nothing else");
        }

        [Test]
        public void U32Spans32Bits()
        {
            SecureDraws draws = new SecureDraws();
            long lowest = SecureDraws.Span;
            long highest = -1;
            for (int draw = 0; draw < Draws; draw++)
            {
                long drawn = draws.U32();
                lowest = System.Math.Min(lowest, drawn);
                highest = System.Math.Max(highest, drawn);
            }

            Assert.That(lowest, Is.GreaterThanOrEqualTo(0));
            Assert.That(highest, Is.LessThan(SecureDraws.Span));
            Assert.That(highest, Is.GreaterThanOrEqualTo(1L << 31), "the top bit is drawn too");
        }

        [Test]
        public void ShortBytesDrawNothing()
        {
            Short draws = new Short();
            Assert.That(draws.U32(), Is.EqualTo(-1));
            Assert.That(draws.Below(RoomCodec.CodeLetters.Length), Is.EqualTo(-1));
        }
    }
}
