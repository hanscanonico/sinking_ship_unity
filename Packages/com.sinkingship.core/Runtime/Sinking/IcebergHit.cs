using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The iceberg scraping one side of her, once a match (§5b.1): when, which side,
    /// where the gash starts and how far forward it runs, how far under her waterline
    /// each end of it is, how wide it would be as one even slit, and how deep it bites
    /// inboard. A match's is drawn from the sinking stream before anything else is (D4), so
    /// it is a pure function of (scenario, seed); an explicit one — a ship's sure hit, a
    /// test's, a tool's HIT= — is data, and says itself which doors jam and which openings
    /// were left open. HitMapper turns either into what it opens on a ship. Ship-local
    /// metres (D6).
    /// </summary>
    public sealed class IcebergHit
    {
        /// <summary>The stream's bits that make the width's place on its log scale.</summary>
        public const int WidthBits = 32;

        /// <summary>Seconds after the scenario's start.</summary>
        public double Moment;

        /// <summary>1 for her starboard side (+z), -1 for her port side.</summary>
        public int Side = 1;
        public double StartX;
        public double Length;

        /// <summary>Metres under her waterline at the gash's start and at its end; below 0, above it.</summary>
        public double DepthStart;
        public double DepthEnd;

        /// <summary>Metres: the gash as one even slit.</summary>
        public double Width;

        /// <summary>Metres inboard from her shell.</summary>
        public double Bite;

        /// <summary>
        /// An explicit hit's watertight doors that jam open and openings that were left open,
        /// by name; a drawn hit's are drawn (HitMapper).
        /// </summary>
        public List<string> Jammed = new List<string>();
        public List<string> LeftOpen = new List<string>();

        /// <summary>
        /// A hit drawn from some bands off the sinking stream, in a fixed order: moment,
        /// side, start, length, the depth at the start then at the end, width, bite.
        /// </summary>
        public static IcebergHit Draw(HitBands bands, SimRng sinkStream)
        {
            IcebergHit hit = new IcebergHit();
            hit.Moment = sinkStream.RandfRange(bands.Moment.X, bands.Moment.Y);
            hit.Side = sinkStream.Randf() < bands.Starboard ? 1 : -1;
            hit.StartX = sinkStream.RandfRange(bands.StartX.X, bands.StartX.Y);
            hit.Length = sinkStream.RandfRange(bands.Length.X, bands.Length.Y);
            hit.DepthStart = sinkStream.RandfRange(bands.Depth.X, bands.Depth.Y);
            hit.DepthEnd = sinkStream.RandfRange(bands.Depth.X, bands.Depth.Y);
            hit.Width = LogEven(bands.Width, sinkStream.Randi());
            hit.Bite = sinkStream.RandfRange(bands.Bite.X, bands.Bite.Y);
            return hit;
        }

        /// <summary>
        /// The value at some bits — WidthBits of them, read as a binary fraction u from
        /// the highest — of a scale even in the logarithm from the band's x to its y:
        /// x · (y / x)^u. The power is built bit by bit from the ratio's square root, its
        /// square root's, and so on, so only ×, ÷ and square roots run and every platform
        /// rounds it alike (D4, R21).
        /// </summary>
        public static double LogEven(Vec2 band, long bits)
        {
            double value = band.X;
            double root = band.Y / band.X;
            for (int place = 0; place < WidthBits; place++)
            {
                root = SimMath.Sqrt(root);
                if ((bits & (1L << (WidthBits - 1 - place))) != 0)
                {
                    value *= root;
                }
            }

            return value;
        }

        /// <summary>Godot's duplicate(): another IcebergHit of the same numbers, its lists its own.</summary>
        public IcebergHit Copy()
        {
            IcebergHit made = (IcebergHit)MemberwiseClone();
            made.Jammed = new List<string>(Jammed);
            made.LeftOpen = new List<string>(LeftOpen);
            return made;
        }

        public double EndX()
        {
            return StartX + Length;
        }

        /// <summary>Metres under her waterline at an x, along the gash's straight line.</summary>
        public double DepthAt(double x)
        {
            return DepthStart + ((DepthEnd - DepthStart) * (x - StartX) / Length);
        }

        public string SideName()
        {
            return Side == 1 ? "starboard" : "port";
        }
    }
}
