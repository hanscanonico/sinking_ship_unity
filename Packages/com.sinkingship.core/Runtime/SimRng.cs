namespace SinkingShip.Core
{
    /// <summary>
    /// The sim's random numbers: PCG32, draw for draw what Godot's RandomNumberGenerator
    /// gives for the same seed, so a stream derived as the Godot game derives it deals
    /// the same spawns, hits and bonuses. State is the whole generator (D5).
    /// </summary>
    public sealed class SimRng
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = (1442695040888963407UL << 1) | 1UL;

        private ulong state;
        private ulong seed;

        public SimRng(long seed = 0)
        {
            Seed = seed;
        }

        public long Seed
        {
            get => unchecked((long)seed);
            set
            {
                seed = unchecked((ulong)value);
                state = 0UL;
                Randi();
                state = unchecked(state + seed);
                Randi();
            }
        }

        public long State
        {
            get => unchecked((long)state);
            set => state = unchecked((ulong)value);
        }

        /// <summary>The next 32 bits.</summary>
        public uint Randi()
        {
            ulong old = state;
            state = unchecked(old * Multiplier + Increment);
            uint xorshifted = unchecked((uint)(((old >> 18) ^ old) >> 27));
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        /// <summary>
        /// A number in 0…1, the value Godot's randf answers (a 32-bit float there, held
        /// exactly here). Two draws.
        /// </summary>
        public double Randf()
        {
            uint exponentSource = Randi();
            if (exponentSource == 0)
            {
                return 0.0;
            }

            // Godot: ldexp((float)(rand() | 0x80000001), -32 - clz(exponentSource)). The
            // cast to a 32-bit float keeps 24 bits, rounding to nearest; the low bit is
            // always set, so a tie cannot happen. Done in whole numbers so every runtime
            // agrees.
            uint mantissaSource = Randi() | 0x80000001u;
            uint mantissa = (mantissaSource >> 8) + ((mantissaSource & 0xFFu) > 0x80u ? 1u : 0u);
            int shift = 8 - 32 - LeadingZeros(exponentSource);
            return mantissa * SimMath.PowerOfTwo(shift);
        }

        /// <summary>
        /// A number in from…to, as Godot's randf_range: one Randf, scaled. Godot takes both
        /// ends as 32-bit floats and scales in them — the difference, the product and the sum
        /// each rounded to one — so the answer is a 32-bit float's, held exactly here: each
        /// step is worked in doubles, where it is exact, and rounded as Godot's is
        /// (SimMath.RoundToSingle).
        /// </summary>
        public double RandfRange(double from, double to)
        {
            double least = SimMath.RoundToSingle(from);
            double span = SimMath.RoundToSingle(SimMath.RoundToSingle(to) - least);
            return SimMath.RoundToSingle(SimMath.RoundToSingle(Randf() * span) + least);
        }

        /// <summary>A whole number in from…to, both ends included, in either order.</summary>
        public int RandiRange(int from, int to)
        {
            if (from == to)
            {
                return from;
            }

            long min = from < to ? from : to;
            long max = from < to ? to : from;
            uint span = (uint)(max - min);
            if (span == uint.MaxValue)
            {
                return (int)(Randi() + min);
            }

            return (int)(Bounded(span + 1u) + min);
        }

        private uint Bounded(uint bound)
        {
            uint threshold = unchecked(0u - bound) % bound;
            while (true)
            {
                uint draw = Randi();
                if (draw >= threshold)
                {
                    return draw % bound;
                }
            }
        }

        private static int LeadingZeros(uint value)
        {
            int zeros = 0;
            while ((value & 0x80000000u) == 0)
            {
                value <<= 1;
                zeros++;
            }

            return zeros;
        }
    }
}
