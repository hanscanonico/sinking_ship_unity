namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// How hard a bot fights, as its last think found the match (SH7d, R3). Early on, the
    /// ship level, it spars (BotProfile.SparMargin): the margin fades as her deck area goes
    /// under, and while it spars it is a shove's whole carry more: a seat sent over is a life,
    /// not position, when outliving them is the game. Late in the sinking it presses, by
    /// late_hunt_gain times the share under. Only the sinking paces it: every match is played
    /// for survival, to her end, so neither the clock nor the seats left hurry it along — the
    /// Godot game's survival pace (#61), its battle royale's gone.
    /// </summary>
    public sealed class BotPacing
    {
        /// <summary>
        /// What the hunt and line-up scores are multiplied by: 1 with every deck dry, more the
        /// more are under.
        /// </summary>
        public double Pressing = 1.0;

        /// <summary>
        /// How far from the water, an open drop or a railing it keeps whoever it shoves; none
        /// once it fights to the death.
        /// </summary>
        public double Spar = 0.0;

        private readonly BotProfile _profile;

        /// <summary>How far a shove carries an unbraced body on a level deck (BotTargeting.Carry).</summary>
        private readonly double _carry;

        /// <summary>carry is how far a shove carries an unbraced body on a level deck.</summary>
        public BotPacing(BotProfile profile, double carry = 0.0)
        {
            _profile = profile;
            _carry = carry;
        }

        /// <summary>Paces the bot with the share under of her deck area under water.</summary>
        public void Pace(double under)
        {
            Pressing = 1.0 + (_profile.LateHuntGain * under);
            double margin = _profile.SparMargin(under);
            Spar = margin > 0.0 ? margin + _carry : 0.0;
        }
    }
}
