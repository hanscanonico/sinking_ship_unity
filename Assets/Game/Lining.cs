namespace SinkingShip.Game
{
    /// <summary>
    /// What a room lines its walls, floor and deckhead with (RoomLining): a paint each, and a
    /// dado's — the paint its walls take under RoomLining.DadoHeight — where it has one.
    /// </summary>
    public readonly struct Lining
    {
        public readonly ShipPaint Wall;
        public readonly ShipPaint Floor;
        public readonly ShipPaint Overhead;

        /// <summary>The walls' paint under the dado rail; null for walls one paint from floor to deckhead.</summary>
        public readonly ShipPaint? Dado;

        public Lining(ShipPaint wall, ShipPaint floor, ShipPaint overhead, ShipPaint? dado = null)
        {
            Wall = wall;
            Floor = floor;
            Overhead = overhead;
            Dado = dado;
        }

        /// <summary>The paint of a face of the room: its floor's, its deckhead's, or its walls' over the dado or under it.</summary>
        public ShipPaint Of(bool floor, bool overhead, bool underDado)
        {
            if (floor)
            {
                return Floor;
            }

            if (overhead)
            {
                return Overhead;
            }

            return underDado && Dado != null ? Dado.Value : Wall;
        }

        public override string ToString()
        {
            return Wall + (Dado != null ? " over " + Dado : string.Empty) + ", " + Floor + " underfoot, " + Overhead + " overhead";
        }
    }
}
