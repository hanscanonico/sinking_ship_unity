using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A snapshot as one client receives it (D11): the snapshot itself — the seats it lists,
    /// by id, which may be only some of the match's — and what the host says of that
    /// client's input.
    /// </summary>
    public sealed class SnapshotPacket
    {
        public readonly Dictionary<string, object> Snapshot;

        /// <summary>The tick of the last frame of this client's the host applied, or -1.</summary>
        public readonly int Ack;

        /// <summary>The newest tick this client has sent a frame for that the host has heard, or -1.</summary>
        public readonly int Heard;

        /// <summary>
        /// How many ticks before its tick was stepped that newest frame arrived: below zero,
        /// it came late and was dropped.
        /// </summary>
        public readonly int Early;

        public SnapshotPacket(Dictionary<string, object> matchSnapshot, int acked, int newest, int ahead)
        {
            Snapshot = matchSnapshot;
            Ack = acked;
            Heard = newest;
            Early = ahead;
        }
    }
}
