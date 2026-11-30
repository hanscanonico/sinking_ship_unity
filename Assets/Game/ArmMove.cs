namespace SinkingShip.Game
{
    /// <summary>
    /// What the arms of the seat looked out of are drawn doing, framed for its own eye
    /// (FirstPersonArms): the Godot game's FirstPersonArms.POSES, by the move they stand for.
    /// </summary>
    public enum ArmMove
    {
        /// <summary>Fists low at the bottom edge: standing, walking, running, easing out of a shove.</summary>
        AtRest,

        /// <summary>Open hands thrown up either side: a jump and a fall.</summary>
        Spread,

        /// <summary>Fists drawn up close: a shove's wind-up.</summary>
        Windup,

        /// <summary>Fists drawn up closer: a charged shove held.</summary>
        Charge,

        /// <summary>Palms thrust out ahead: the shove.</summary>
        Shove,

        /// <summary>A raised guard, the backs of the fists to the eye.</summary>
        Brace,

        /// <summary>Knocked aside: the left arm flung down out of view, the right fist out to the edge.</summary>
        Stagger,

        /// <summary>A breaststroke: both hands out together under the crosshair, then apart and down.</summary>
        Swim,

        /// <summary>One hand reaching high, the other gripping low: hauled up out of the sea.</summary>
        Climb,
    }
}
