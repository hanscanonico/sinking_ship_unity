using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// How hard a bot fights, as its last think found the match (SH7d, R3). Early on, the
    /// ship level, it spars (BotProfile.SparMargin): the margin fades as her deck area
    /// goes under and as the match goes on from going live. Late in the sinking it
    /// presses, by late_hunt_gain times the share under. Down to the last hunt_at_seats
    /// seats left — as the HUD counts them for every player — it hunts them: no spar margin
    /// and the hunt and line-up pressed as hard as late in the sinking. Under survival
    /// (#61) only the sinking paces it: a match that plays to her end is not hurried along,
    /// so neither the clock nor the seats left take its spar margin away — and while it
    /// spars, the margin is a shove's whole carry more: a seat sent over is a life, not
    /// position, when outliving them is the game.
    /// </summary>
    public sealed class BotPacing
    {
        /// <summary>
        /// What the hunt and line-up scores are multiplied by: 1 with every deck dry, more the
        /// more are under, the most when hunting the last seats.
        /// </summary>
        public double Pressing = 1.0;

        /// <summary>
        /// How far from the water, an open drop or a railing it keeps whoever it shoves; none
        /// once it fights to the death.
        /// </summary>
        public double Spar = 0.0;

        /// <summary>
        /// Whether it hunts the last seats left, another among them: it goes looking for them
        /// (BotSearch).
        /// </summary>
        public bool Hunts = false;

        private readonly BotProfile _profile;
        private readonly MatchRules.MatchGoal _playsFor;

        /// <summary>How far a shove carries an unbraced body on a level deck (BotTargeting.Carry).</summary>
        private readonly double _carry;

        /// <summary>The tick of the first snapshot its view showed the match live on, or -1 before.</summary>
        private int _liveFrom = -1;

        /// <summary>
        /// playsFor is what the match is played for (MatchRules.MatchGoal); carry
        /// how far a shove carries an unbraced body on a level deck.
        /// </summary>
        public BotPacing(
            BotProfile profile, MatchRules.MatchGoal playsFor = MatchRules.MatchGoal.LastStanding, double carry = 0.0)
        {
            _profile = profile;
            _playsFor = playsFor;
            _carry = carry;
        }

        /// <summary>
        /// Paces the bot for the snapshot its view shows, with the share
        /// under of her deck area under water and so many seats
        /// left in the match.
        /// </summary>
        public void Pace(Dictionary<string, object> seen, double under, int seatsLeft)
        {
            int tick = (int)seen["tick"];
            if (_liveFrom < 0 && (int)seen["phase"] != (int)MatchState.MatchPhase.Countdown)
            {
                _liveFrom = tick;
            }

            Hunts = false;
            if (_playsFor == MatchRules.MatchGoal.Survival)
            {
                Pressing = 1.0 + (_profile.LateHuntGain * under);
                double margin = _profile.SparMargin(under, 0.0);
                Spar = margin > 0.0 ? margin + _carry : 0.0;
                return;
            }

            if (seatsLeft <= _profile.HuntAtSeats)
            {
                Pressing = 1.0 + _profile.LateHuntGain;
                Spar = 0.0;
                Hunts = seatsLeft > 1;
                return;
            }

            Pressing = 1.0 + (_profile.LateHuntGain * under);
            double liveS = _liveFrom >= 0 ? Ticks.ToSeconds(tick - _liveFrom) : 0.0;
            Spar = _profile.SparMargin(under, liveS);
        }
    }
}
