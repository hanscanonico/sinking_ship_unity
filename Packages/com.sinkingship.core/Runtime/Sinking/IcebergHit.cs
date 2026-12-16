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
        /// A drawn wound's cause (WoundCause), by name, and its words for the results; both
        /// empty for a lone hit (the Rust game's ADR 0146).
        /// </summary>
        public string Cause = "";
        public string Told = "";

        /// <summary>Whether it holes her; a fire's wound weakens a wall and holes nothing (WoundCause.Breach).</summary>
        public bool Breach = true;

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
        /// A match's wounds drawn from some bands' causes off the sinking stream, in a fixed
        /// order (the Rust game's ADR 0146): one moment for them all, then how many, then each
        /// wound's cause — the first by the causes' weights, each after it evenly from the
        /// first's With — and its gash. A mirrored cause gives two wounds, one a side.
        /// </summary>
        public static List<IcebergHit> DrawWounds(HitBands bands, SimRng sinkStream)
        {
            double moment = sinkStream.RandfRange(bands.Moment.X, bands.Moment.Y);
            double spread = bands.Wounds.Y - bands.Wounds.X + 1.0;
            int count = (int)SimMath.Min(bands.Wounds.X + SimMath.Floor(sinkStream.Randf() * spread), bands.Wounds.Y);
            List<IcebergHit> hits = new List<IcebergHit>();
            WoundCause? first = null;
            for (int wound = 0; wound < count; wound++)
            {
                double pick = sinkStream.Randf();
                WoundCause? cause = first == null ? Pick(bands.Causes, true, pick) : Pick(Withs(bands, first), false, pick);
                if (cause == null)
                {
                    break;
                }

                first ??= cause;
                IcebergHit hit = DrawCause(cause, moment, sinkStream);
                hits.Add(hit);
                if (cause.Mirrored)
                {
                    IcebergHit other = hit.Copy();
                    other.Side = -hit.Side;
                    hits.Add(other);
                }
            }

            return hits;
        }

        /// <summary>The causes a cause's With names, in its order; a name no cause has left out.</summary>
        private static List<WoundCause> Withs(HitBands bands, WoundCause first)
        {
            List<WoundCause> causes = new List<WoundCause>();
            foreach (string name in first.With)
            {
                WoundCause? cause = bands.Cause(name);
                if (cause != null)
                {
                    causes.Add(cause);
                }
            }

            return causes;
        }

        /// <summary>
        /// The cause at a point in 0…1 along the causes' weights — their own, or each 1 — in
        /// their order; null where they weigh nothing.
        /// </summary>
        private static WoundCause? Pick(List<WoundCause> causes, bool weighed, double at)
        {
            double total = 0.0;
            foreach (WoundCause cause in causes)
            {
                total += weighed ? cause.Weight : 1.0;
            }

            if (total <= 0.0)
            {
                return null;
            }

            double left = at * total;
            WoundCause? last = null;
            foreach (WoundCause cause in causes)
            {
                double weight = weighed ? cause.Weight : 1.0;
                if (weight <= 0.0)
                {
                    continue;
                }

                left -= weight;
                last = cause;
                if (left < 0.0)
                {
                    break;
                }
            }

            return last;
        }

        /// <summary>A cause's wound at a moment, drawn in Draw's order from the side on: side, start, length, the depths, width, bite.</summary>
        private static IcebergHit DrawCause(WoundCause cause, double moment, SimRng sinkStream)
        {
            IcebergHit hit = new IcebergHit();
            hit.Moment = moment;
            hit.Side = sinkStream.Randf() < cause.Starboard ? 1 : -1;
            hit.StartX = sinkStream.RandfRange(cause.StartX.X, cause.StartX.Y);
            hit.Length = sinkStream.RandfRange(cause.Length.X, cause.Length.Y);
            hit.DepthStart = sinkStream.RandfRange(cause.Depth.X, cause.Depth.Y);
            hit.DepthEnd = sinkStream.RandfRange(cause.Depth.X, cause.Depth.Y);
            hit.Width = LogEven(cause.Width, sinkStream.Randi());
            hit.Bite = sinkStream.RandfRange(cause.Bite.X, cause.Bite.Y);
            hit.Cause = cause.Name;
            hit.Told = cause.Told;
            hit.Breach = cause.Breach;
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
