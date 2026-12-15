using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A room's match made ready by its server's MatchWork: her config, her sinking baked on
    /// it, her sim made — her shapes warmed whole where it was made apart from the beat — and
    /// a bot for every seat, a player's handed its seat's ClientSeat as the match begins.
    /// </summary>
    public sealed class ReadyMatch
    {
        public readonly MatchConfig Config;
        public readonly MatchSim Sim;
        public readonly List<InputSource> Bots;

        public ReadyMatch(MatchConfig config, MatchSim sim, List<InputSource> bots)
        {
            Config = config;
            Sim = sim;
            Bots = bots;
        }
    }
}
