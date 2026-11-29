using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// One user's share of a Transport several share (SH12): a room's match on the server,
    /// or the match beside its room on a client. The owner reads the transport and hands in
    /// the packets that are this share's; what the share sends goes straight out, counted
    /// per peer.
    /// </summary>
    public sealed class SharedTransport : Transport
    {
        /// <summary>Peer id → the bytes, and the packets, this share has sent it.</summary>
        public readonly Dictionary<int, long> SentBytes = new Dictionary<int, long>();
        public readonly Dictionary<int, int> SentPackets = new Dictionary<int, int>();

        private readonly Transport _through;
        private List<Packet> _arrived = new List<Packet>();

        public SharedTransport(Transport through)
        {
            _through = through;
        }

        /// <summary>Hands this share a packet, as if it had come to it alone.</summary>
        public void Deliver(Packet packet)
        {
            _arrived.Add(packet);
        }

        public override void Send(int peer, byte[] bytes)
        {
            SentBytes.TryGetValue(peer, out long bytesSent);
            SentBytes[peer] = bytesSent + bytes.Length;
            SentPackets.TryGetValue(peer, out int packetsSent);
            SentPackets[peer] = packetsSent + 1;
            _through.Send(peer, bytes);
        }

        public override List<Packet> Receive()
        {
            List<Packet> arrived = _arrived;
            _arrived = new List<Packet>();
            return arrived;
        }

        public override bool Instant()
        {
            return _through.Instant();
        }
    }
}
