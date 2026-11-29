using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A match played from a server (SH12): this player's MatchClient, over its share of
    /// the connection RoomClient holds. Each Step() is one beat: this seat's frames sent,
    /// then what the server sent taken in — read off the wire by RoomClient.Poll() before.
    /// </summary>
    public sealed class RemoteMatch : PlayedMatch
    {
        public RemoteMatch(MatchClient matchClient)
            : base(matchClient)
        {
        }

        public override List<SimEvent> Step()
        {
            Client.Sample();
            return Client.Step();
        }
    }
}
