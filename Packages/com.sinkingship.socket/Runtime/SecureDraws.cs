using System.Security.Cryptography;
using SinkingShip.Core.Net;

namespace SinkingShip.Socket
{
    /// <summary>
    /// Draws from the system's CSPRNG, the Godot game's SecureDraws (SH12, R9): nothing a
    /// client is shown tells it the next draw. Every server draws its room codes here, and
    /// its match seeds too unless --seed asks for a run that repeats. It fails closed: given
    /// fewer bytes than it asked for, it draws nothing (-1), and the server makes no room and
    /// starts no match on it. Here rather than in the sim, whose draws are all seeded.
    /// </summary>
    public class SecureDraws : Draws
    {
        /// <summary>The draws a u32 holds.</summary>
        public const long Span = 1L << 32;

        public override int Below(int count)
        {
            if (count <= 0)
            {
                return -1;
            }

            // A draw past the last whole multiple of count is drawn again, or the low numbers
            // would come up more often than the high.
            long limit = Span - Span % count;
            while (true)
            {
                long drawn = U32();
                if (drawn < 0)
                {
                    return -1;
                }

                if (drawn < limit)
                {
                    return (int)(drawn % count);
                }
            }
        }

        public override long U32()
        {
            byte[] bytes = Bytes(4);
            if (bytes.Length < 4)
            {
                return -1;
            }

            return bytes[0] | ((long)bytes[1] << 8) | ((long)bytes[2] << 16) | ((long)bytes[3] << 24);
        }

        /// <summary>So many bytes from the CSPRNG; a test's may give fewer.</summary>
        protected virtual byte[] Bytes(int count)
        {
            byte[] bytes = new byte[count];
            using (RandomNumberGenerator generator = RandomNumberGenerator.Create())
            {
                generator.GetBytes(bytes);
            }

            return bytes;
        }
    }
}
