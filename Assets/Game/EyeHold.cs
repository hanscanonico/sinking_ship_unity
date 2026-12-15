using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Where a seat's eye may stand (the Godot game's EyeHold, D14). It stands over the feet
    /// along the world's up, so on a ship that lists it leans off the body's own upright
    /// toward her high side — half a metre at 17°, more than the body's radius — and the eye
    /// of a body against a wall there would stand in the wall or past it, seeing through it.
    /// The eye is held short of whatever hides one eye from another (Surfaces.LineOfSight):
    /// a wall, a shut door, the hull, a fallen funnel. A drawn figure's crown is held the same
    /// way (CrownBack): a shove's lunge carries its head past the body's radius, through the
    /// wall it shoves at.
    /// </summary>
    public static class EyeHold
    {
        /// <summary>How far short of what holds it the eye stands: the camera's near plane, out to its corners at the widest field of view, with room to spare.</summary>
        public const double Clearance = 0.15;

        /// <summary>The halvings that find how far the eye may lean: to under a centimetre of a 1 m lean.</summary>
        public const int Steps = 7;

        /// <summary>How far short of what holds it a figure's crown stands, in metres: a head's half-width, with its hair.</summary>
        public const double CrownClearance = 0.14;

        /// <summary>A crown leaning less than this off the body's upright is not asked about: with its clearance it is within the body's radius, which the sim holds off every wall.</summary>
        public const double CrownLean = 0.2;

        /// <summary>
        /// Where the eye of the body with its feet at a point stands, wanting to stand at another
        /// — both in the frame of the surfaces given, under a pose: where it wants while nothing
        /// stands within Clearance of it along its lean from the body's upright, else back along
        /// that lean, Clearance short of what does — on the upright itself at the nearest.
        /// </summary>
        public static Vec3 Held(Surfaces here, ShipPose pose, Vec3 feet, Vec3 eye)
        {
            return Held(here, pose, feet, eye, Clearance);
        }

        /// <summary>
        /// How far back, level, a figure with its feet at a point stands so its crown — posed at
        /// another, both in the frame of the surfaces given, under a pose — is held CrownClearance
        /// short of what blocks sight along its lean from over its feet: 0 where nothing does, or
        /// for a lean under CrownLean; never more than the lean, so never back past its feet.
        /// Drawn only: the sim's body, and the eyes others look from, stand where they stood.
        /// The Rust game's ADR 0094.
        /// </summary>
        public static double CrownBack(Surfaces here, ShipPose pose, Vec3 feet, Vec3 crown)
        {
            Vec3 upright = new Vec3(feet.X, crown.Y, feet.Z);
            double lean = upright.DistanceTo(crown);
            if (lean < CrownLean)
            {
                return 0.0;
            }

            return lean - upright.DistanceTo(Held(here, pose, feet, crown, CrownClearance));
        }

        private static Vec3 Held(Surfaces here, ShipPose pose, Vec3 feet, Vec3 eye, double clearance)
        {
            Vec3 upright = new Vec3(feet.X, eye.Y, feet.Z);
            double lean = upright.DistanceTo(eye);
            if (lean < 1e-6)
            {
                return eye;
            }

            Vec3 way = (eye - upright) / lean;
            double blocked = lean + clearance;
            if (here.LineOfSight(upright, upright + (way * blocked), pose))
            {
                return eye;
            }

            double clear = 0.0;
            for (int step = 0; step < Steps; step++)
            {
                double middle = (clear + blocked) * 0.5;
                if (here.LineOfSight(upright, upright + (way * middle), pose))
                {
                    clear = middle;
                }
                else
                {
                    blocked = middle;
                }
            }

            double kept = clear - clearance;
            return upright + (way * (kept > 0.0 ? kept : 0.0));
        }
    }
}
