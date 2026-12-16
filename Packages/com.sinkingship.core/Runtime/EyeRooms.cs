using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// The solids of each piece of hers in each frame (EyeRoom), kept until its layout changes:
    /// what the game's eye asks every frame (the Rust game's ADR 0079).
    /// </summary>
    public sealed class EyeRooms
    {
        private readonly Dictionary<(int Piece, int Up), EyeRoom> _rooms = new Dictionary<(int Piece, int Up), EyeRoom>();

        /// <summary>The solids of a piece in a frame whose layout is that given: built at the first asking, and again once the layout is another.</summary>
        public EyeRoom Of(int piece, int up, ShipLayout layout)
        {
            if (!_rooms.TryGetValue((piece, up), out EyeRoom? room) || !ReferenceEquals(room.Layout, layout))
            {
                room = new EyeRoom(layout);
                _rooms[(piece, up)] = room;
            }

            return room;
        }
    }
}
