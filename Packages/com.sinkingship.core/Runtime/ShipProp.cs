using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// A prop of hers where the match starts it (D6, SH10, #273) — a crate of cargo unless
    /// its kind says otherwise: an upright circle in the deck plane, as a body is, with a
    /// height, a mass and its own grip on the deck. Where it is after that is the match's
    /// state (PropState), never this.
    /// </summary>
    public sealed class ShipProp
    {
        /// <summary>
        /// The kinds there are (PropKinds), which whoever loads or makes it gives it: what
        /// PropKind.named reads off the Godot game's files. Never in her data.
        /// </summary>
        [Unsaved]
        public PropKinds? Kinds;

        /// <summary>Its kind (PropKind), by the name of its file under data/props/.</summary>
        public string Kind = "cargo";

        /// <summary>
        /// The railing span it hangs on at the start, by its index in ShipLayout.railings — a
        /// lifebuoy's station; -1 for one that starts on the deck. Hung, its pos is the point of
        /// the span it hangs from, at its deck's height.
        /// </summary>
        public int Railing = -1;

        /// <summary>Where its underside stands at the start, ship-local.</summary>
        public Vec3 Pos;

        /// <summary>
        /// The way its front faces, in degrees from her +x toward her +z as a body's facing
        /// turns: a chair's toward its table. It slides, gives way and floats without turning.
        /// </summary>
        public double FacingDeg;

        public double Radius;
        /// <summary>How high its lid stands above its underside: a body jumps onto it, as onto a hatch.</summary>
        public double Height;

        /// <summary>
        /// In kilograms, weighed against BrawlRules.body_mass: a shove sends it slower than
        /// a body, and it shares its speed with a body it runs into by the two masses.
        /// </summary>
        public double Mass;

        /// <summary>The combined deck slope it holds at; past it, the deck pulls it downhill.</summary>
        public double GripAngleDeg;

        /// <summary>How fast the deck slows it while it slides, in m/s².</summary>
        public double Friction;

        /// <summary>Its kind; null when there is no such kind.</summary>
        public PropKind? PropKind()
        {
            return Kinds?.Named(Kind);
        }

        /// <summary>Every reason this prop cannot be loaded; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            PropKind? own = PropKind();
            if (own == null)
            {
                found.Add("ship: a prop's kind " + Kind + " is not under " + PropKinds.GodotDirectory);
            }
            else if (own.Radius > 0.0
                && !(SimMath.IsEqualApprox(Radius, own.Radius) && SimMath.IsEqualApprox(Height, own.Height)))
            {
                found.Add("ship: a " + Kind + " prop must be its kind's size");
            }
            else if (Railing != -1 && !own.Holdable)
            {
                found.Add("ship: only a prop that can be held hangs on a railing");
            }

            if (Radius <= 0.0 || Height <= 0.0 || Mass <= 0.0)
            {
                found.Add("ship: a prop must have a radius, a height and a mass");
            }

            if (GripAngleDeg <= 0.0 || GripAngleDeg >= 90.0)
            {
                found.Add("ship: a prop's grip_angle_deg must be within 0…90");
            }

            if (Friction < 0.0)
            {
                found.Add("ship: a prop's friction must not be negative");
            }

            return found;
        }
    }
}
