using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The water a body off its feet is in (D6, D7), asked the one way by all that Movement
    /// floats, sinks or drops into it. Her cells are boxes cut to her shell, and her walls
    /// stand inside them: alongside her, under the turn of her side or past the wall of a hold
    /// narrower than she is, a body's feet are in a cell's box with no floor of hers under
    /// them. That body is outside her walls, in the sea, and the cell's water — or its want of
    /// any — is not its own. Nor is the water of the cell under a floor it lies on (OverFloor).
    /// </summary>
    public static class BodyWater
    {
        /// <summary>
        /// How far over a body's feet the floor under them is looked for, in metres (est.): feet
        /// lying on a floor are at its height as a Godot vector keeps it, which may round to a
        /// hair under the floor — the trawler's lower deck, 2.2 m down — and that floor is
        /// theirs still.
        /// </summary>
        public const double OnFloor = 0.001;

        /// <summary>
        /// Whether feet are outside her walls though in one of her cells' boxes under a pose:
        /// in a cell, with no floor of the surfaces under them.
        /// </summary>
        public static bool Outside(Surfaces surfaces, ShipPose pose, Vec3 feet)
        {
            return pose.CellAt(feet) != CellMap.None && FloorUnder(surfaces, feet) == Surfaces.None;
        }

        /// <summary>
        /// The floor of the surfaces under feet, or the one they lie on (Surfaces.Landing, from
        /// OnFloor over them): Surfaces.None where there is none.
        /// </summary>
        public static int FloorUnder(Surfaces surfaces, Vec3 feet)
        {
            return surfaces.Landing(new Vec3(feet.X, feet.Y + OnFloor, feet.Z));
        }

        /// <summary>
        /// The ship-local height the water feet are in stands at over them
        /// (ShipPose.WaterHeight): the sea's, outside her walls; the water's they hang in from
        /// under its floor (HungIn), where their own cell has none for them.
        /// </summary>
        public static double Height(Surfaces surfaces, BrawlRules rules, ShipPose pose, Vec3 feet)
        {
            if (Outside(surfaces, pose, feet))
            {
                return pose.HeightOf(0.0, feet);
            }

            if (surfaces.Wet(feet, pose))
            {
                return pose.WaterHeight(feet);
            }

            double over = HungIn(rules, pose, feet);
            return double.IsNaN(over) ? pose.WaterHeight(feet) : over;
        }

        /// <summary>
        /// Whether feet are under the water they are in (Surfaces.Wet): the sea's, outside her
        /// walls; the water's they hang in from under its floor (HungIn).
        /// </summary>
        public static bool Wet(Surfaces surfaces, BrawlRules rules, ShipPose pose, Vec3 feet)
        {
            if (Outside(surfaces, pose, feet))
            {
                return pose.WetAt(feet, pose.WorldHeight(feet), CellMap.None);
            }

            return surfaces.Wet(feet, pose) || !double.IsNaN(HungIn(rules, pose, feet));
        }

        /// <summary>
        /// The ship-local height of the water feet, dry in their own cell, hang in from under
        /// its floor; NaN where there is none. Her cells are stacked boxes, each with its own
        /// water: over an open stairwell or a hatch, a deck's water stands on that deck's height
        /// with the dry air of the cell under it right below. A body off its feet in that water
        /// whose feet sink through the opening — onto the head of the stair, a hair under the
        /// deck — has not left it: within a step (step_height) under the floor of a cell whose
        /// water is deep enough there to swim in (stand_depth, as any swimmer), it is in that
        /// water still — and from there it swims back onto the deck, up the stair or beside the
        /// opening, as onto any edge a step up (Movement.SwimStep). Whatever of hers stands in
        /// that step over its feet is its bottom, not a lid on the water: a stair it swims up
        /// rises over its feet each tick before the water lifts them onto the tread
        /// (Movement.ComeToRest), and read as out of the water under that tread it was in the
        /// air there, thrown back down the stair and in the water again, several times a second.
        /// Read as out of the water on the stair's head, it stood up on the top tread, dry, a
        /// step from water it swam in again — and whatever pushed it back that step, a railing
        /// or a crate, had it in and out several times a second (#777). A body on its feet is
        /// asked none of this (Movement.InTheSea): it swims from the deck down, and stands a
        /// step under it.
        /// </summary>
        public static double HungIn(BrawlRules rules, ShipPose pose, Vec3 feet)
        {
            Vec3 over = new Vec3(feet.X, feet.Y + rules.StepHeight, feet.Z);
            int cell = pose.CellAt(over);
            if (cell == CellMap.None || cell == pose.CellAt(feet))
            {
                return double.NaN;
            }

            double water = pose.WaterHeight(over);
            return water - pose.Cells!.FloorOf(cell) >= rules.StandDepth ? water : double.NaN;
        }

        /// <summary>
        /// Feet, or the point over them on the surface they went under this tick, come from
        /// feetBefore's height: under a flooded room's floor lies another cell, with its own
        /// water or none, and a swimmer sunk a hair under that floor is in the room's.
        /// </summary>
        public static Vec3 OverFloor(Surfaces surfaces, Vec3 feet, double feetBefore)
        {
            if (feet.Y >= feetBefore)
            {
                return feet;
            }

            int crossed = FloorUnder(surfaces, new Vec3(feet.X, feetBefore, feet.Z));
            if (crossed == Surfaces.None)
            {
                return feet;
            }

            // Held as a Godot Vector3 holds it: the floor's height as a 32-bit float is the
            // floor of the room's cell as her data has it, and the double, a hair lower, lies
            // in the cell under the room (test_swimming, the ferry's crew quarters).
            return new Vec3(feet.X, SimMath.Max(feet.Y, surfaces.HeightAt(crossed, feet)), feet.Z).Held();
        }

        /// <summary>
        /// The floor a swimmer with its feet at a point, come from feetBefore's height, has left
        /// the water over: the one under it, when its feet are out of the water and what stands
        /// over that floor is shallow enough to find its feet in (stand_depth, short of the
        /// wade_depth that swims it again, #777) — a compartment the water has not reached, a
        /// room it has run out of. Surfaces.None while it is in water, or over water it falls
        /// back into, or over the sea.
        /// </summary>
        public static int DryFloor(Surfaces surfaces, BrawlRules rules, ShipPose pose, Vec3 feet, double feetBefore)
        {
            Vec3 at = OverFloor(surfaces, feet, feetBefore);
            int under = FloorUnder(surfaces, new Vec3(at.X, SimMath.Max(at.Y, feetBefore), at.Z));
            if (under == Surfaces.None || Wet(surfaces, rules, pose, at))
            {
                return Surfaces.None;
            }

            double depth = pose.WaterHeight(at) - surfaces.HeightAt(under, at);
            return depth < rules.StandDepth ? under : Surfaces.None;
        }
    }
}
