using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The bands a match's iceberg hit is drawn from (§5b.2): a scenario's, not a ship's —
    /// where on her shell a gash can be at all is her hit zone (ShipStructure). Each band
    /// is from x to y. Ship-local metres (D6).
    /// </summary>
    public sealed class HitBands
    {
        /// <summary>Seconds after the scenario's start.</summary>
        public Vec2 Moment;

        /// <summary>The chance it strikes her starboard side; the rest of the time, her port side.</summary>
        public double Starboard = 0.5;

        /// <summary>Where along her the gash starts, and how far forward it runs from there.</summary>
        public Vec2 StartX;
        public Vec2 Length;

        /// <summary>How far under her waterline each end of the gash is; below 0, above it.</summary>
        public Vec2 Depth;

        /// <summary>
        /// How wide the gash would be as one even slit, in metres: drawn evenly on a log
        /// scale, so a pinhole is as likely as a little more than one.
        /// </summary>
        public Vec2 Width;

        /// <summary>How deep it reaches inboard from her shell, in metres.</summary>
        public Vec2 Bite;

        /// <summary>
        /// Each cell's share of the gash is its share of the length times a factor from this
        /// band: real damage is uneven.
        /// </summary>
        public Vec2 Unevenness;

        /// <summary>
        /// A cell the gash runs through for less than this many metres is not holed: a sliver
        /// of a run opens nothing worth the name.
        /// </summary>
        public double LeastRun;

        /// <summary>
        /// A watertight wall within this many metres of either end of the gash keeps this
        /// share of its strength.
        /// </summary>
        public double WeakensWithin;
        public double WeakenedTo;

        /// <summary>
        /// How many wounds a match draws, from x to y (the Rust game's ADR 0146): each from one
        /// of Causes, the first by their weights, each after it from the first's With. Bands
        /// without causes — the reference's — draw one hit from the bands above, as before.
        /// </summary>
        public Vec2 Wounds;
        public List<WoundCause> Causes = new List<WoundCause>();

        /// <summary>The cause of a name, or null for none.</summary>
        public WoundCause? Cause(string name)
        {
            foreach (WoundCause cause in Causes)
            {
                if (cause.Name == name)
                {
                    return cause;
                }
            }

            return null;
        }

        /// <summary>Every reason these bands cannot be drawn from; empty when they can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            foreach (Vec2 band in new[] { Moment, StartX, Length, Depth, Width, Bite, Unevenness })
            {
                if (band.Y < band.X)
                {
                    found.Add("hit: every band must run from its least to its most");
                    break;
                }
            }

            if (Moment.X < 0.0)
            {
                found.Add("hit: its moment must not come before the scenario starts");
            }

            if (Starboard < 0.0 || Starboard > 1.0)
            {
                found.Add("hit: the chance of her starboard side must be within 0…1");
            }

            if (Length.X <= 0.0 || Width.X <= 0.0 || Bite.X <= 0.0 || Unevenness.X <= 0.0)
            {
                found.Add("hit: its length, width, bite and unevenness must be more than 0");
            }

            if (LeastRun < 0.0)
            {
                found.Add("hit: the least run must not be negative");
            }

            if (WeakensWithin < 0.0 || WeakenedTo <= 0.0 || WeakenedTo > 1.0)
            {
                found.Add("hit: a weakened wall keeps a share of its strength within 0…1");
            }

            if (Causes.Count != 0)
            {
                if (Wounds.X < 1.0 || Wounds.Y < Wounds.X)
                {
                    found.Add("hit: wounds must run up from 1");
                }

                bool first = false;
                foreach (WoundCause cause in Causes)
                {
                    first = first || cause.Weight > 0.0;
                }

                if (!first)
                {
                    found.Add("hit: some cause must be able to come first");
                }

                foreach (WoundCause cause in Causes)
                {
                    found.AddRange(cause.Problems());
                    foreach (string name in cause.With)
                    {
                        if (Cause(name) == null)
                        {
                            found.Add("hit cause " + cause.Name + ": no cause " + name);
                        }
                    }
                }
            }

            return found;
        }
    }
}
