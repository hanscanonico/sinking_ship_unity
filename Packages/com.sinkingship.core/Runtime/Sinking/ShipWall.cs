using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// A watertight wall (§5b.2): across the hull, a bulkhead, or along it, as a hold's
    /// side. Water cannot pass it below its top; a top short of the deck above lets water
    /// spill over (an OverWall opening). From SH31 it is panels — where it parts two cells,
    /// one panel — each of which starts to leak at one head of water across it and gives way
    /// at another, a wall the hit ended beside at a share of both (§5b.1). Ship-local metres
    /// (D6).
    /// </summary>
    public sealed class ShipWall
    {
        /// <summary>Across stands at x = At, Along at z = At.</summary>
        public enum WallAxis
        {
            Across,
            Along,
        }

        public string Name = "";
        public WallAxis Axis;
        public double At;

        /// <summary>From and to along the hull's other horizontal axis: z when Across, x when Along.</summary>
        public Vec2 Span;
        public double Bottom;
        public double Top;

        /// <summary>The head of water across it, in metres, at which it gives way.</summary>
        public double CollapseHead;

        /// <summary>
        /// The head at which a panel of it starts to leak, 0 for never, and the area, in m², a
        /// leaking panel passes.
        /// </summary>
        public double LeakHead;
        public double LeakArea;

        /// <summary>The cells it parts, by name, on either side.</summary>
        public List<string> Cells = new List<string>();

        /// <summary>Godot's duplicate(): another ShipWall of the same numbers, its lists its own.</summary>
        public ShipWall Copy()
        {
            ShipWall made = (ShipWall)MemberwiseClone();
            made.Cells = new List<string>(Cells);
            return made;
        }

        /// <summary>Every reason this wall cannot be read; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Name.Length == 0)
            {
                found.Add("structure: a wall has no name");
            }

            if (Span.Y <= Span.X || Top <= Bottom)
            {
                found.Add("structure: wall " + Name + " has no area");
            }

            if (CollapseHead <= 0.0)
            {
                found.Add("structure: wall " + Name + " needs a collapse head");
            }

            if (LeakHead < 0.0 || LeakHead > CollapseHead || LeakArea < 0.0)
            {
                found.Add("structure: wall " + Name + " leaks under its collapse head, by an area");
            }

            if (Cells.Count < 2)
            {
                found.Add("structure: wall " + Name + " parts no cells");
            }

            return found;
        }
    }
}
