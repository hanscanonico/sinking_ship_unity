namespace SinkingShip.Game
{
    /// <summary>
    /// A control of a pad that plays the game (LocalInputSource.PadOf): its face buttons by
    /// where they sit — South is Xbox's A and PlayStation's cross —, its shoulders and
    /// triggers, its Start and Select, its sticks pressed in, the d-pad's four ways and its two
    /// sticks pushed. The hints name it as the pad in hand labels it (InputPrompts.PadWord).
    /// </summary>
    public enum PadButton
    {
        South,
        East,
        West,
        North,
        LeftShoulder,
        RightShoulder,
        LeftTrigger,
        RightTrigger,
        Start,
        Select,
        LeftStickPress,
        RightStickPress,
        DpadUp,
        DpadDown,
        DpadLeft,
        DpadRight,
        LeftStick,
        RightStick,
    }
}
