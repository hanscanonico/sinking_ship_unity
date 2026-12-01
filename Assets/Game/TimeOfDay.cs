namespace SinkingShip.Game
{
    /// <summary>
    /// The light a match is played in (Dusk, SkyClock): the afternoon's high sun, the game's
    /// own, or the Godot game's dusk. A look and nothing more: no sim, snapshot or digest
    /// knows of it.
    /// </summary>
    public enum TimeOfDay
    {
        /// <summary>A clear afternoon's sun, high astern of her to port: the look as it was tuned.</summary>
        Afternoon,

        /// <summary>The Godot game's: a low sun off her port bow, its haze, dimming as she goes down.</summary>
        Dusk,
    }
}
