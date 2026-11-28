namespace SinkingShip.Core
{
    /// <summary>
    /// One prop of hers as the match has it (SH10, #273): a crate of cargo, a lifebuoy, …
    /// Every field is in the snapshot (D5): what the prop is — its kind, size, mass and
    /// grip — is the layout's ShipProp at the same index.
    ///
    /// Its fields only, as the Godot game's PropState declares them, with the two answers
    /// Surfaces' stands ask of one (is_lost, is_loose): within_grasp, held_in, from_layout,
    /// some_of, from_snapshot, its FIELDS and its to_dict and from_dict — and the entry it
    /// keeps for them — come with the match's state.
    /// </summary>
    public sealed class PropState
    {
        /// <summary>
        /// Lost: gone into the sea, for the rest of the match. Floating: lifted off its floor
        /// by its cell's water, riding on it (Hazards). Hung: on the railing span its layout
        /// entry names, until a Grab press takes it or the span goes. Held: in its holder's
        /// hands. Appended, so the others keep their numbers in the snapshot. Hung or held, it
        /// is not in the world: no surface, no blocker, nothing a shove lands on, and it meets
        /// nothing.
        /// </summary>
        public enum PropBody
        {
            Grounded,
            Airborne,
            Lost,
            Floating,
            Hung,
            Held,
        }

        /// <summary>Its index in ShipLayout.Props.</summary>
        public int Prop;

        /// <summary>Ship-local; y is its underside's height.</summary>
        public Vec3 Pos;
        public Vec3 Vel;
        public PropBody Body = PropBody.Grounded;

        /// <summary>What it stands on — afloat, the floor under it.</summary>
        public int Surface = Surfaces.None;

        /// <summary>The seat whose shove last sent it, or -1.</summary>
        public int ShovedBy = -1;

        /// <summary>The tick that shove landed on, or -1.</summary>
        public int ShovedAt = -1;

        /// <summary>
        /// The seat holding it, or -1: the one truth of who holds what — what a seat holds is
        /// asked of the props, never kept on the seat. Held, its pos rides at its holder's feet.
        /// </summary>
        public int Holder = -1;

        public PropState(int index = 0)
        {
            Prop = index;
        }

        public bool IsLost()
        {
            return Body == PropBody.Lost;
        }

        /// <summary>
        /// Whether it is loose in the world — standing, falling or afloat — rather than hung,
        /// held or lost: what the cargo step moves and Surfaces may stand.
        /// </summary>
        public bool IsLoose()
        {
            return Body == PropBody.Grounded || Body == PropBody.Airborne || Body == PropBody.Floating;
        }
    }
}
