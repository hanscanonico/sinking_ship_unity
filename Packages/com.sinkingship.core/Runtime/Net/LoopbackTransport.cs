using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// One end of an in-process wire that lies as NetConditions say: each packet it sends is
    /// lost, or comes latency ± jitter later by the clock, rolled from this end's own seeded
    /// stream — so the same seed loses and delays the same packets (D4's habit, though
    /// nothing here is the sim's). Jitter can deliver packets out of order, as a real network
    /// may.
    /// </summary>
    public class LoopbackTransport : Transport
    {
        /// <summary>A packet on its way here: when it arrives, the order it was sent in, and itself.</summary>
        private readonly struct Flight
        {
            public readonly double ArrivesAt;
            public readonly int Order;
            public readonly Packet Packet;

            public Flight(double arrivesAt, int order, Packet packet)
            {
                ArrivesAt = arrivesAt;
                Order = order;
                Packet = packet;
            }
        }

        /// <summary>Who this end is to the ends it is linked to.</summary>
        public readonly int Peer;

        private readonly NetClock _clock;
        private readonly NetConditions _conditions;
        private readonly SimRng _rng;

        /// <summary>Peer id → the LoopbackTransport at the other end.</summary>
        private readonly Dictionary<int, LoopbackTransport> _links = new Dictionary<int, LoopbackTransport>();

        /// <summary>Packets on their way here, unsorted.</summary>
        private List<Flight> _inFlight = new List<Flight>();
        private int _queued;
        private List<int> _opened = new List<int>();
        private List<int> _closed = new List<int>();

        public LoopbackTransport(int peerId, NetClock clock, NetConditions conditions, SimRng stream)
        {
            Peer = peerId;
            _clock = clock;
            _conditions = conditions;
            _rng = stream;
        }

        /// <summary>Joins two ends, each reaching the other by its peer id.</summary>
        public static void Link(LoopbackTransport a, LoopbackTransport b)
        {
            a._links[b.Peer] = b;
            b._links[a.Peer] = a;
            a._opened.Add(b.Peer);
            b._opened.Add(a.Peer);
        }

        /// <summary>
        /// Parts two ends, each told the other has gone. What is already on its way still
        /// arrives, as a closing socket delivers what was sent before it closed.
        /// </summary>
        public static void Unlink(LoopbackTransport a, LoopbackTransport b)
        {
            if (!a._links.ContainsKey(b.Peer))
            {
                return;
            }

            a._links.Remove(b.Peer);
            b._links.Remove(a.Peer);
            a._closed.Add(b.Peer);
            b._closed.Add(a.Peer);
        }

        public override void Send(int toPeer, byte[] bytes)
        {
            if (!_links.TryGetValue(toPeer, out LoopbackTransport? other))
            {
                return;
            }

            if (_conditions.Loss > 0.0 && _rng.Randf() < _conditions.Loss)
            {
                return;
            }

            double delay = _conditions.Latency;
            if (_conditions.Jitter > 0.0)
            {
                delay += _rng.RandfRange(-_conditions.Jitter, _conditions.Jitter);
            }

            other._queued += 1;
            other._inFlight.Add(new Flight(_clock.Now + SimMath.Max(delay, 0.0), other._queued, new Packet(Peer, bytes)));
        }

        public override bool Instant()
        {
            return _conditions.Latency == 0.0 && _conditions.Jitter == 0.0 && _conditions.Loss == 0.0;
        }

        public override List<int> Opened()
        {
            List<int> peers = _opened;
            _opened = new List<int>();
            return peers;
        }

        public override List<int> Closed()
        {
            List<int> peers = _closed;
            _closed = new List<int>();
            return peers;
        }

        public override void Close(int toPeer)
        {
            if (_links.TryGetValue(toPeer, out LoopbackTransport? other))
            {
                Unlink(this, other);
            }
        }

        public override List<Packet> Receive()
        {
            List<Flight> due = new List<Flight>();
            List<Flight> waiting = new List<Flight>();
            foreach (Flight flight in _inFlight)
            {
                if (flight.ArrivesAt <= _clock.Now)
                {
                    due.Add(flight);
                }
                else
                {
                    waiting.Add(flight);
                }
            }

            _inFlight = waiting;
            due.Sort(ArrivesFirst);
            List<Packet> packets = new List<Packet>(due.Count);
            foreach (Flight flight in due)
            {
                packets.Add(flight.Packet);
            }

            return packets;
        }

        /// <summary>Sooner first, and of two as soon the one sent first: a total order, each sent once.</summary>
        private static int ArrivesFirst(Flight a, Flight b)
        {
            if (a.ArrivesAt != b.ArrivesAt)
            {
                return a.ArrivesAt < b.ArrivesAt ? -1 : 1;
            }

            return a.Order.CompareTo(b.Order);
        }
    }
}
