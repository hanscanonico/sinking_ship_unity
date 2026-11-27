using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// A share of the ship's weight (§5b.2): how heavy, where its centre is, and the
    /// stretch of hull it bears on. Ship-local metres (D6).
    /// </summary>
    public sealed class MassItem
    {
        public string Name = "";

        /// <summary>In kilograms.</summary>
        public double Mass;
        public Vec3 Centre;

        /// <summary>The x it bears on the hull from and to.</summary>
        public Vec2 Along;

        /// <summary>Godot's duplicate(): another MassItem of the same numbers, its lists its own.</summary>
        public MassItem Copy()
        {
            MassItem made = (MassItem)MemberwiseClone();
            return made;
        }

        /// <summary>Every reason this item cannot be read; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Mass <= 0.0)
            {
                found.Add("structure: mass item " + Name + " must weigh something");
            }

            if (Along.Y <= Along.X || Centre.X < Along.X || Centre.X > Along.Y)
            {
                found.Add("structure: mass item " + Name + " must bear on the hull about its centre");
            }

            return found;
        }
    }
}
