using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// How much bending her hull carries along her length (§5b.2): the moment, in N·m, at
    /// which a station gives way hogging — the middle up, the ends down — and sagging — the
    /// middle down. The bending her flooding loads put on her is measured against it every
    /// step (HullGirder); from SH33 a weak spot past its share of it starts a hinge
    /// (HullBreak). Est. for every ship (5b.1: a 30 m trawler holds about 66 MN·m).
    /// </summary>
    public sealed class GirderStrength
    {
        public double Hog;
        public double Sag;

        /// <summary>Where along her she can break (WeakSpot), aft to fore: none for a hull that cannot.</summary>
        public List<WeakSpot> Weak = new List<WeakSpot>();

        /// <summary>Godot's duplicate(): another GirderStrength of the same numbers, its lists its own.</summary>
        public GirderStrength Copy()
        {
            GirderStrength made = (GirderStrength)MemberwiseClone();
            made.Weak = new List<WeakSpot>(Weak);
            return made;
        }

        /// <summary>Every reason this strength cannot be read; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Hog <= 0.0 || Sag <= 0.0)
            {
                found.Add("structure: her strength must be positive hogging and sagging");
            }

            double aft = double.NegativeInfinity;
            foreach (WeakSpot spot in Weak)
            {
                if (spot == null || spot.Name.Length == 0 || spot.Share <= 0.0 || spot.Share > 1.0)
                {
                    found.Add("structure: a weak spot needs a name and a share of her strength within 0…1");
                }
                else if (spot.X <= aft)
                {
                    found.Add("structure: her weak spots must run aft to fore");
                }
                else
                {
                    aft = spot.X;
                }
            }

            return found;
        }
    }
}
