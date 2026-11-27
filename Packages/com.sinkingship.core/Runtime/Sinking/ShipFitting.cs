using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Something the ship carries that the sinking acts on (§5b.2): from SH27 her
    /// lifeboats — which side they hang on, where along her, and the list past which those
    /// on the high side cannot be swung out and lowered (15° on old davits, 20° under
    /// modern rules). That is a label and a sight, never a rule (§5b.1). From SH31 the
    /// fittings the physics can fail (§5b.1, "Things that give way"): a funnel, whose stays
    /// hold it until she lists or trims past what they take or the sea reaches its foot; her
    /// generator, which lights her while its foot
    /// is dry enough and she stands within what machinery tolerates, then her emergency
    /// power for its minutes; and her pumps, which lift water out of their cell while the
    /// generator runs. Ship-local metres (D6).
    /// </summary>
    public sealed class ShipFitting
    {
        public enum FittingKind
        {
            Lifeboat,
            Funnel,
            Generator,
            Pump,
        }

        public FittingKind Kind;
        public string Name = "";

        /// <summary>1 for her starboard side (+z), -1 for her port side.</summary>
        public int Side = 1;
        public double X;

        /// <summary>
        /// LIFEBOAT: the list, in degrees, past which the high side's boats are useless.
        /// FUNNEL: the list past which its stays let it go; GENERATOR: past which it stops.
        /// </summary>
        public double ListLimitDeg;

        /// <summary>FUNNEL, GENERATOR: the trim, in degrees, past which the same.</summary>
        public double TrimLimitDeg;

        /// <summary>FUNNEL, GENERATOR: where its foot stands.</summary>
        public Vec3 Base;

        /// <summary>
        /// FUNNEL: how tall it stands over its foot and how wide round it is, its radius, in
        /// metres; the seconds it takes to come down once its stays let it go; and the platforms,
        /// by name, too light to take it — a roof it lands on gives way under it.
        /// </summary>
        public double Height;
        public double Radius;
        public double FallTime;
        public List<string> Crushes = new List<string>();

        /// <summary>
        /// GENERATOR: the water this deep over its foot drowns it, in metres, for good; the
        /// degrees under its limits she must come back to before it runs again; the minutes its
        /// emergency power lasts once it stops; and the cells, by name, that power lights.
        /// </summary>
        public double DrownsAt;
        public double RecoversDeg;
        public double EmergencyMinutes;
        public List<string> EmergencyCells = new List<string>();

        /// <summary>
        /// GENERATOR: the cells, by name, whose boilers raise its steam: it stops for good once
        /// none of them aboard stays dry — DrownsAt of water over its floor's middle — and runs
        /// as its own limits say when none is named.
        /// </summary>
        public List<string> BoilerCells = new List<string>();

        /// <summary>
        /// GENERATOR, PUMP: the cell it stands in, by name. PUMP: the water it lifts out of it
        /// to the sea, in m³ a second, while the generator runs.
        /// </summary>
        public string Cell = "";
        public double Rate;

        /// <summary>Godot's duplicate(): another ShipFitting of the same numbers, its lists its own.</summary>
        public ShipFitting Copy()
        {
            ShipFitting made = (ShipFitting)MemberwiseClone();
            made.Crushes = new List<string>(Crushes);
            made.EmergencyCells = new List<string>(EmergencyCells);
            made.BoilerCells = new List<string>(BoilerCells);
            return made;
        }

        /// <summary>Every reason this fitting cannot be read; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Name.Length == 0 || SimMath.Abs(Side) != 1)
            {
                found.Add("structure: a fitting needs a name and a side, 1 or -1");
            }

            if (Kind == FittingKind.Lifeboat && (ListLimitDeg <= 0.0 || ListLimitDeg >= 90.0))
            {
                found.Add("structure: lifeboat " + Name + "'s list limit must be within 0…90°");
            }

            if (Kind == FittingKind.Funnel || Kind == FittingKind.Generator)
            {
                if (ListLimitDeg <= 0.0 || ListLimitDeg >= 90.0 || TrimLimitDeg <= 0.0)
                {
                    found.Add("structure: " + Name + "'s limits must be within 0…90°");
                }
                else if (TrimLimitDeg >= 90.0)
                {
                    found.Add("structure: " + Name + "'s limits must be within 0…90°");
                }
            }

            if (Kind == FittingKind.Funnel && (Height <= 0.0 || Radius <= 0.0 || FallTime <= 0.0))
            {
                found.Add("structure: funnel " + Name + " needs a height, a radius and a fall");
            }

            if (Kind == FittingKind.Generator)
            {
                if (DrownsAt <= 0.0 || RecoversDeg < 0.0 || EmergencyMinutes < 0.0)
                {
                    found.Add("structure: generator " + Name + " needs a depth, a margin and minutes");
                }

                if (Cell.Length == 0)
                {
                    found.Add("structure: generator " + Name + " stands in no cell");
                }
            }

            if (Kind == FittingKind.Pump && (Cell.Length == 0 || Rate <= 0.0))
            {
                found.Add("structure: pump " + Name + " needs a cell and a rate");
            }

            return found;
        }
    }
}
