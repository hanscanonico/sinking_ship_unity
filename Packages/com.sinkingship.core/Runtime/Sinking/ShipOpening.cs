using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// A way water or air gets from one cell to another, or to the sea or the sky
    /// (§5b.1): a doorway, a watertight door, a porthole, a window, a stairwell, a hatch,
    /// the gap over a low wall, the gaps in a floor, a small leak. A rectangle in ship
    /// space, flat across one axis. Ship-local metres (D6).
    /// </summary>
    public sealed class ShipOpening
    {
        /// <summary>
        /// Open joins two cells of one space with nothing between them: the hold and the
        /// space under the forecastle over it. Gash is the iceberg's, to the sea: never in a
        /// ship's data, made by HitMapper for the cells a hit crosses. Panel is a watertight
        /// wall's where it parts two cells: never in a ship's data either, made by SinkFailures
        /// from her walls, shut until it leaks or gives way (SH31). Torn is a broken hull's cut
        /// face, to the sea: made by PieceStructure for each cell the cut opens (SH33).
        /// </summary>
        public enum OpeningKind
        {
            Door,
            WatertightDoor,
            Porthole,
            Window,
            Stairwell,
            Hatch,
            OverWall,
            FloorGaps,
            Leak,
            Vent,
            FreeingPort,
            Open,
            Gash,
            Panel,
            Torn,
        }

        /// <summary>How many kinds of opening there are.</summary>
        public const int KindCount = 15;

        public enum OpeningStart
        {
            Open,
            Shut,
        }

        /// <summary>
        /// What Joins names for the outside of the hull: the sea against its shell,
        /// the sky over its decks. Which the outside is at any moment is its height's to say.
        /// </summary>
        public const string Sea = "sea";
        public const string Sky = "sky";

        public string Name = "";
        public OpeningKind Kind;

        /// <summary>The two cells it joins, or a cell and Sea or Sky.</summary>
        public List<string> Joins = new List<string>();
        public Vec3 Centre;

        /// <summary>Its extent along x, y and z: zero along the one axis it is flat across.</summary>
        public Vec3 Size;

        /// <summary>
        /// The area water passes through, in m², where the rectangle only says where it is —
        /// the gaps in a floor, a leak; 0 takes the rectangle's own.
        /// </summary>
        public double Area;
        public OpeningStart Starts;

        /// <summary>
        /// The chance the hit finds it the other way: a porthole left open, a watertight door
        /// jammed open.
        /// </summary>
        public double FlipChance;

        /// <summary>Whether the ship shuts it at the hit, and the seconds that takes.</summary>
        public bool ShutsAtHit;
        public double ShutTime;

        /// <summary>
        /// Heads of water across it, in metres, at which, shut, it starts to leak and gives way;
        /// 0 for never (SinkFailures, SH31).
        /// </summary>
        public double LeakHead;
        public double CollapseHead;

        /// <summary>What it passes, in m², once it leaks.</summary>
        public double LeakArea;

        /// <summary>
        /// A hinged door's: the cell it swings open into; empty for none. Water pushing it that
        /// way opens it at its leak head; against it, it holds to its collapse head.
        /// </summary>
        public string OpensToward = "";

        /// <summary>Godot's duplicate(): another ShipOpening of the same numbers, its lists its own.</summary>
        public ShipOpening Copy()
        {
            ShipOpening made = (ShipOpening)MemberwiseClone();
            made.Joins = new List<string>(Joins);
            return made;
        }

        /// <summary>The axis (0 x, 1 y, 2 z) it is flat across; -1 when it is not flat across one.</summary>
        public int Facing()
        {
            int flat = -1;
            for (int axis = 0; axis < 3; axis++)
            {
                if (Size[axis] == 0.0)
                {
                    if (flat != -1)
                    {
                        return -1;
                    }

                    flat = axis;
                }
            }

            return flat;
        }

        /// <summary>The area water passes through, in m².</summary>
        public double FlowArea()
        {
            if (Area > 0.0)
            {
                return Area;
            }

            int across = Facing();
            if (across == -1)
            {
                return 0.0;
            }

            return Size[(across + 1) % 3] * Size[(across + 2) % 3];
        }

        /// <summary>Every reason this opening cannot be read; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Name.Length == 0)
            {
                found.Add("structure: an opening has no name");
            }

            if (Joins.Count != 2 || Joins[0] == Joins[1])
            {
                found.Add("structure: opening " + Name + " must join two places");
            }
            else if (IsOutside(Joins[0]) && IsOutside(Joins[1]))
            {
                found.Add("structure: opening " + Name + " joins no cell");
            }

            if (Facing() == -1 || FlowArea() <= 0.0)
            {
                found.Add("structure: opening " + Name + " must be a rectangle flat across one axis");
            }

            if (FlipChance < 0.0 || FlipChance > 1.0)
            {
                found.Add("structure: opening " + Name + "'s flip chance must be within 0…1");
            }

            if (ShutTime < 0.0 || LeakHead < 0.0 || CollapseHead < 0.0 || LeakArea < 0.0)
            {
                found.Add("structure: opening " + Name + "'s times, heads and areas must not be negative");
            }

            if (CollapseHead > 0.0 && LeakHead > CollapseHead)
            {
                found.Add("structure: opening " + Name + " must leak before it gives way");
            }

            if (OpensToward.Length != 0 && !Joins.Contains(OpensToward))
            {
                found.Add("structure: opening " + Name + " opens into " + OpensToward + ", which it does not join");
            }

            return found;
        }

        /// <summary>Whether, shut, it can leak or give way.</summary>
        public bool CanFail()
        {
            return LeakHead > 0.0 || CollapseHead > 0.0;
        }

        /// <summary>Whether a place is the sea or the sky: Godot's "in [SEA, SKY]".</summary>
        private static bool IsOutside(string place)
        {
            return place == Sea || place == Sky;
        }
    }
}
