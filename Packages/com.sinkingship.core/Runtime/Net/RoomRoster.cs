using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A room as the players in it see it (SH12): its code, whether its match is on, and its
    /// players in the order they joined — the first the room's host, any whose client has
    /// gone mid-match played by a bot, and any who watch seatless (Seated() lists the rest,
    /// in seat order) —, whether it is a quick game, which starts on its own (RoomServer,
    /// QUICK), and the match it plays (RoomChoices). What a menu shows; the server sends one to each player whenever it changes.
    /// </summary>
    public sealed class RoomRoster
    {
        /// <summary>One player of the room.</summary>
        public sealed class Player
        {
            public readonly string Name;

            /// <summary>Whether this player starts the match.</summary>
            public readonly bool Host;

            /// <summary>Whether this player's client has gone and a bot plays the seat.</summary>
            public readonly bool Bot;

            /// <summary>Whether this player only watches, taking no seat.</summary>
            public readonly bool Watching;

            public Player(string displayName, bool isHost, bool isBot, bool watches = false)
            {
                Name = displayName;
                Host = isHost;
                Bot = isBot;
                Watching = watches;
            }
        }

        public string Code = "";
        public bool Playing;

        /// <summary>Whether the room is a quick game's: its match starts on its own, with whoever is in it.</summary>
        public bool Quick;

        /// <summary>Ticks until a waiting quick game starts, as the roster was sent; 0 for none counting.</summary>
        public long StartsIn;
        public List<Player> Players = new List<Player>();

        /// <summary>The receiving player's place in Players; -1 when not known.</summary>
        public int You = -1;

        /// <summary>The room's match as its host chose it, or a quick game's (protocol 14).</summary>
        public RoomChoices Choices = new RoomChoices();

        /// <summary>Whether the receiving player is the room's host.</summary>
        public bool YouHost()
        {
            return You >= 0 && You < Players.Count && Players[You].Host;
        }

        /// <summary>Whether the receiving player only watches.</summary>
        public bool YouWatch()
        {
            return You >= 0 && You < Players.Count && Players[You].Watching;
        }

        /// <summary>The players who take a seat, in seat order: every one but those who watch.</summary>
        public List<Player> Seated()
        {
            List<Player> playing = new List<Player>();
            foreach (Player player in Players)
            {
                if (!player.Watching)
                {
                    playing.Add(player);
                }
            }

            return playing;
        }
    }
}
