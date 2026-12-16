using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// One realistic way she is holed (the Rust game's ADR 0146): an iceberg's scrape, a bow
    /// crushed head-on, a spur raking her bottom, sprung seams, a boiler burst, a ram, a fire
    /// that weakens a bulkhead. A match's wounds are drawn from her scenario's causes
    /// (HitBands.Causes, IcebergHit.DrawWounds); each band is from x to y, as the bands' are.
    /// Ship-local metres (D6).
    /// </summary>
    public sealed class WoundCause
    {
        /// <summary>Its name, which With names it by.</summary>
        public string Name = "";

        /// <summary>Its words for the results, lower case: "struck head-on, her bow crushed".</summary>
        public string Told = "";

        /// <summary>Its weight as a match's first wound; 0 for a cause that only ever comes with another.</summary>
        public double Weight;

        /// <summary>
        /// Whether it holes her; else it makes no hole and the watertight wall across her
        /// nearest its start is weakened (a bunker or engine-room fire).
        /// </summary>
        public bool Breach = true;

        /// <summary>Whether it holes both her sides alike, as a bow crushed head-on does.</summary>
        public bool Mirrored;

        /// <summary>The chance it strikes her starboard side; the rest of the time, her port side.</summary>
        public double Starboard = 0.5;

        /// <summary>Its gash's bands, as HitBands' own.</summary>
        public Vec2 StartX;
        public Vec2 Length;
        public Vec2 Depth;
        public Vec2 Width;
        public Vec2 Bite;

        /// <summary>The causes a wound after it is drawn from, by name, so a match's wounds belong together.</summary>
        public List<string> With = new List<string>();

        /// <summary>Every reason this cause cannot be drawn from; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            string named = "hit cause " + Name;
            foreach (Vec2 band in new[] { StartX, Length, Depth, Width, Bite })
            {
                if (band.Y < band.X)
                {
                    found.Add(named + ": every band must run from its least to its most");
                    break;
                }
            }

            if (Length.X <= 0.0 || Width.X <= 0.0 || Bite.X <= 0.0)
            {
                found.Add(named + ": its length, width and bite must be more than 0");
            }

            if (Weight < 0.0 || (!Breach && Weight > 0.0))
            {
                found.Add(named + ": a weight of 0 or more, 0 when it holes nothing");
            }

            if (Starboard < 0.0 || Starboard > 1.0)
            {
                found.Add(named + ": the chance of her starboard side must be within 0…1");
            }

            return found;
        }
    }
}
