using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A match as one player's client plays it, a beat at a time: what a scene steps,
    /// whether its host is in this process (LoopbackMatch) or on a server (RemoteMatch).
    /// </summary>
    public abstract class PlayedMatch
    {
        public MatchClient Client;

        protected PlayedMatch(MatchClient client)
        {
            Client = client;
        }

        /// <summary>One beat of the match's 30 Hz; returns the events the client's view reached.</summary>
        public abstract List<SimEvent> Step();
    }
}
