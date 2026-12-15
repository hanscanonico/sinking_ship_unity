using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// The authority (D11): it steps a MatchRunner exactly as the offline game always has —
    /// the same sim, the same one loop (D13), bots among its sources (D10) — with each
    /// client's seat a SeatBuffer fed from the wire, and every SnapshotInterval ticks it
    /// sends each client the snapshot and what it has of that client's input. Each snapshot
    /// repeats the events of the last InputRedundancy snapshots' ticks, so a lost one loses
    /// none; once the match is over, the last snapshot goes out every step.
    /// </summary>
    public sealed class MatchHost
    {
        public readonly MatchRunner Runner;

        private readonly Transport _wire;
        private readonly NetRules _rules;
        private readonly WireCodec _codec;

        /// <summary>The peers admitted, in the order they were: the order snapshots go out in.</summary>
        private readonly List<int> _peers = new List<int>();

        /// <summary>Peer id → its seat's SeatBuffer, null for one that watches.</summary>
        private readonly Dictionary<int, SeatBuffer?> _clients = new Dictionary<int, SeatBuffer?>();

        /// <summary>The events of the ticks the next snapshot repeats.</summary>
        private List<SimEvent> _recent = new List<SimEvent>();

        /// <summary>
        /// Serves a runner's match on a wire, speaking a codec — a codec for its MatchHash, a
        /// tool's own — or, with none, the match's.
        /// </summary>
        public MatchHost(MatchRunner matchRunner, Transport wire, NetRules netRules, WireCodec? codec = null)
        {
            Runner = matchRunner;
            _wire = wire;
            _rules = netRules;
            _codec = codec ?? new WireCodec(WireCodec.MatchHash(Runner.Sim.Config, netRules));
        }

        /// <summary>
        /// Seats the client at a peer on a buffer — the source the runner was handed for that
        /// seat — or, with none, lets it watch.
        /// </summary>
        public void Admit(int peer, SeatBuffer? buffer)
        {
            if (!_clients.ContainsKey(peer))
            {
                _peers.Add(peer);
            }

            _clients[peer] = buffer;
        }

        /// <summary>
        /// Stops serving a peer, gone: nothing more of its is read, nor sent to it. Its seat's
        /// source plays on — a ClientSeat hands it to a bot (SH12).
        /// </summary>
        public void Release(int peer)
        {
            if (_clients.Remove(peer))
            {
                _peers.Remove(peer);
            }
        }

        public bool IsOver()
        {
            return Runner.IsOver();
        }

        public int Tick()
        {
            return Runner.Tick();
        }

        /// <summary>
        /// Takes in what the clients sent, steps the match one tick and sends the snapshot when
        /// it is due; returns the tick's events.
        /// </summary>
        public List<SimEvent> Step()
        {
            foreach (Transport.Packet packet in _wire.Receive())
            {
                if (_clients.TryGetValue(packet.Peer, out SeatBuffer? buffer) && buffer != null)
                {
                    buffer.Take(_codec.DecodeInputs(packet.Bytes, buffer.Seat), Runner.Tick(), _rules);

                    // A packet overtaken by a later one says less: its client holds the later's.
                    buffer.Held = SimMath.Max(buffer.Held, _codec.HeldOf(packet.Bytes));
                }
            }

            List<SimEvent> events = Runner.Step();
            _recent.AddRange(events);
            if (Runner.IsOver() || Runner.Tick() % _rules.SnapshotInterval == 0)
            {
                SendSnapshots();
            }

            return events;
        }

        private void SendSnapshots()
        {
            int since = Runner.Tick() - (_rules.InputRedundancy * _rules.SnapshotInterval);
            List<SimEvent> repeated = new List<SimEvent>();
            List<Dictionary<string, object>> events = new List<Dictionary<string, object>>();
            foreach (SimEvent simEvent in _recent)
            {
                if (simEvent.Tick >= since)
                {
                    repeated.Add(simEvent);
                    events.Add(simEvent.ToDict());
                }
            }

            _recent = repeated;
            Dictionary<string, object> snapshot = new Dictionary<string, object>(Runner.Snapshot);
            snapshot["events"] = events;
            foreach (int peer in _peers)
            {
                SeatBuffer? buffer = _clients[peer];
                if (buffer == null)
                {
                    _wire.Send(peer, _codec.EncodeSnapshot(snapshot, -1, -1, 0));
                }
                else
                {
                    _wire.Send(peer, _codec.EncodeSnapshot(snapshot, buffer.Applied, buffer.Heard, buffer.Early, buffer.Held));
                }
            }
        }
    }
}
