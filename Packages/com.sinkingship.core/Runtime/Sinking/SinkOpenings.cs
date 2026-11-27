using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The openings water can pass in her, as SinkStepper reads them (§5b.1): compiled once
    /// from her structure and the hit, in her openings' order then the gash's, each added to
    /// her air (SinkAir) and, once it can fail, watched by her failures (SinkFailures). Ship-
    /// local metres.
    /// </summary>
    public sealed class SinkOpenings
    {
        /// <summary>
        /// Per opening: its name and kind, its sides — each a cell or SinkStepper.Outside; a hole
        /// in a floor's first side is the one under it — whether it is a hole in a floor, its
        /// middle and its half extents along x, y and z, the area water passes through, and the
        /// seconds it takes to shut from the hit — 0 for one that stays as it is, under 0 for one
        /// shut until it fails.
        /// </summary>
        public List<string> Names = new List<string>();
        public List<int> Kinds = new List<int>();
        public List<int> First = new List<int>();
        public List<int> Second = new List<int>();
        public List<byte> InFloor = new List<byte>();
        public List<double> Middle = new List<double>();
        public List<double> Half = new List<double>();
        public List<double> FlowArea = new List<double>();
        public List<double> ShutTime = new List<double>();

        /// <summary>
        /// Adds an opening of a structure to the openings water can pass, and to
        /// the air — one shut until it fails, with the failures stage on — watched by
        /// the failures (null without that stage) for failing once it can fail and is shut,
        /// or is a door the ship shuts and did not jam.
        /// </summary>
        public void Add(
            ShipStructure structure,
            ShipOpening opening,
            HitDamage damage,
            SinkAir air,
            SinkFailures? failures,
            bool shut = false)
        {
            int[] sides = new int[opening.Joins.Count];
            for (int at = 0; at < opening.Joins.Count; at++)
            {
                string place = opening.Joins[at];
                sides[at] = !(place == ShipOpening.Sea || place == ShipOpening.Sky)
                    ? structure.CellNamed(place)
                    : SinkStepper.Outside;
            }

            bool floorHole = opening.Facing() == 1;
            if (floorHole)
            {
                // The side under the hole first: a cell whose middle stands below it.
                bool firstUnder = Under(structure, sides[0], opening.Centre.Y);
                if (!firstUnder)
                {
                    sides = new int[] { sides[1], sides[0] };
                }
            }

            for (int along = 0; along < 3; along++)
            {
                Middle.Add(opening.Centre[along]);
                Half.Add(opening.Size[along] * 0.5);
            }

            FlowArea.Add(opening.FlowArea());
            Names.Add(opening.Name);
            Kinds.Add((int)opening.Kind);
            First.Add(sides[0]);
            Second.Add(sides[1]);
            InFloor.Add(floorHole ? (byte)1 : (byte)0);
            bool shuts = opening.ShutsAtHit && !damage.Jammed.Contains(opening.Name);
            double shutsIn = shut ? -1.0 : (shuts ? opening.ShutTime : 0.0);
            ShutTime.Add(shutsIn);
            int axis = opening.Facing();
            double facing = axis >= 0 ? Side(structure, sides, axis, opening) : 0.0;
            air.AddOpening(sides[0], sides[1], shutsIn, axis, facing);
            if (failures != null && opening.CanFail() && shutsIn != 0.0)
            {
                failures.Watch(Names.Count - 1, opening, new Vec2i(sides[0], sides[1]), shutsIn);
            }
        }

        /// <summary>
        /// Which way along a ship axis the first of the sides lies from
        /// an opening's plane: 1 or -1, by where its cell's middle stands — or, for the sea
        /// or the sky, the way the cell on the other side does not.
        /// </summary>
        private static double Side(ShipStructure structure, int[] sides, int axis, ShipOpening opening)
        {
            double plane = opening.Centre[axis];
            if (sides[0] != SinkStepper.Outside)
            {
                FloodCell cell = structure.Cells[sides[0]];
                return (cell.Low[axis] + cell.High[axis]) * 0.5 > plane ? 1.0 : -1.0;
            }

            FloodCell other = structure.Cells[sides[1]];
            return (other.Low[axis] + other.High[axis]) * 0.5 > plane ? -1.0 : 1.0;
        }

        /// <summary>
        /// Whether a side lies under a hole in a floor at a height: a cell whose
        /// middle is below it; the outside is under a hole only when a cell is over it.
        /// </summary>
        private static bool Under(ShipStructure structure, int side, double height)
        {
            if (side == SinkStepper.Outside)
            {
                return false;
            }

            FloodCell cell = structure.Cells[side];
            return (cell.Low.Y + cell.High.Y) * 0.5 < height;
        }

        /// <summary>
        /// How open, 0…1, an opening is seconds after the hit: one the ship shuts in
        /// shutTime slides shut evenly, one that jammed or that is not shut — 0 —
        /// stays as it is, one shut from the start — under 0 — stays shut; and none is less
        /// open than a failure has made it, opened (FloodState.Opened). The schedule's
        /// doors and the physics' read this one answer.
        /// </summary>
        public static double OpenShare(double shutTime, double seconds, double opened = 0.0)
        {
            if (shutTime < 0.0)
            {
                return opened;
            }

            if (shutTime == 0.0)
            {
                return 1.0;
            }

            return SimMath.Max(SimMath.Clamp(1.0 - (seconds / shutTime), 0.0, 1.0), opened);
        }
    }
}
