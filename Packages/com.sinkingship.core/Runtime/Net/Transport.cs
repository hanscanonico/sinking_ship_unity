using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// One end of a wire between a host and its clients (D11): packets out to a peer,
    /// packets in from any. A packet may be late, out of order or never arrive; nothing
    /// above this assumes otherwise. LoopbackTransport is the in-process one; the one
    /// between processes (the Godot game's WebSocketTransport, SH12, Q8) is the engine's and
    /// not the sim's. Each peer is a connection that opens and closes, and whoever holds the
    /// other end may be hostile.
    /// </summary>
    public class Transport
    {
        /// <summary>A packet that has arrived: who sent it, and its bytes.</summary>
        public sealed class Packet
        {
            public readonly int Peer;
            public readonly byte[] Bytes;

            public Packet(int fromPeer, byte[] payload)
            {
                Peer = fromPeer;
                Bytes = payload;
            }
        }

        /// <summary>Sends bytes to a peer.</summary>
        public virtual void Send(int peer, byte[] bytes)
        {
        }

        /// <summary>Every packet that has arrived since the last call, in the order it arrived.</summary>
        public virtual List<Packet> Receive()
        {
            return new List<Packet>();
        }

        /// <summary>
        /// Whether every packet arrives, in order, the moment it is sent — as between a host
        /// and a client in one process with nothing in between: a client then needs neither
        /// a lead nor an interpolation delay.
        /// </summary>
        public virtual bool Instant()
        {
            return false;
        }

        /// <summary>The peers whose connection has opened since the last call.</summary>
        public virtual List<int> Opened()
        {
            return new List<int>();
        }

        /// <summary>
        /// The peers whose connection has closed since the last call, whichever end closed
        /// it; a connection that never opened is reported closed too.
        /// </summary>
        public virtual List<int> Closed()
        {
            return new List<int>();
        }

        /// <summary>Ends the connection to a peer; it is reported closed.</summary>
        public virtual void Close(int peer)
        {
        }

        /// <summary>
        /// The bytes sent to a peer that have not yet left this end: what a peer that has
        /// stopped reading leaves behind.
        /// </summary>
        public virtual int Backlog(int peer)
        {
            return 0;
        }
    }
}
