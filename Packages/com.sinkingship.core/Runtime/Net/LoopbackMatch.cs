using System.Collections.Generic;
using System.Globalization;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A match served and played in one process (SH11): a MatchHost, and one MatchClient
    /// joined to it by a LoopbackTransport that lies as NetConditions say. The offline game
    /// is this with no lie at all, so playing alone and playing online are one code path,
    /// and over the honest wire the client's view is the host's snapshot of the same beat;
    /// each Step() is one beat of the match's 30 Hz, the wire's clock moved on with it.
    /// </summary>
    public sealed class LoopbackMatch : PlayedMatch
    {
        public const int HostPeer = 0;
        public const int ClientPeer = 1;

        public readonly MatchHost Host;
        public readonly NetClock Clock;

        /// <summary>
        /// A config's match, the client playing a seat with a source — or only watching when
        /// it is -1 — and the host running the sources, one per seat by id, the client's
        /// seat's left null; both from the match's first tick, or from a snapshot a tool
        /// jumped it to (MatchJump). Both ends speak a codec when one is given — a tool's own —
        /// else the match's.
        /// </summary>
        public LoopbackMatch(
            MatchConfig config,
            NetRules netRules,
            NetConditions conditions,
            int seat,
            InputSource? source,
            List<InputSource?> sources,
            Dictionary<string, object>? from = null,
            WireCodec? codec = null)
            : this(config, netRules, conditions, seat, source, sources, from, codec, new NetClock())
        {
        }

        private LoopbackMatch(
            MatchConfig config,
            NetRules netRules,
            NetConditions conditions,
            int seat,
            InputSource? source,
            List<InputSource?> sources,
            Dictionary<string, object>? from,
            WireCodec? codec,
            NetClock clock)
            : base(Joined(config, netRules, conditions, seat, source, sources, from, codec, clock, out MatchHost host))
        {
            Clock = clock;
            Host = host;
        }

        /// <summary>The client of the match, with its host made beside it over the two linked ends, the host first.</summary>
        private static MatchClient Joined(
            MatchConfig config,
            NetRules netRules,
            NetConditions conditions,
            int seat,
            InputSource? source,
            List<InputSource?> sources,
            Dictionary<string, object>? from,
            WireCodec? codec,
            NetClock clock,
            out MatchHost host)
        {
            LoopbackTransport hostEnd = End(HostPeer, config, conditions, clock);
            LoopbackTransport clientEnd = End(ClientPeer, config, conditions, clock);
            LoopbackTransport.Link(hostEnd, clientEnd);
            List<InputSource> served = new List<InputSource>(sources.Count);
            foreach (InputSource? each in sources)
            {
                served.Add(each ?? new InputSource());
            }

            SeatBuffer? buffer = null;
            if (seat >= 0)
            {
                buffer = new SeatBuffer(seat);
                served[seat] = buffer;
            }

            MatchSim sim = from == null || from.Count == 0 ? MatchSim.Create(config) : MatchSim.FromSnapshot(from, config);
            WireCodec spoken = codec ?? new WireCodec(WireCodec.MatchHash(config, netRules));
            host = new MatchHost(new MatchRunner(sim, served), hostEnd, netRules, spoken);
            host.Admit(ClientPeer, buffer);
            return new MatchClient(config, netRules, clientEnd, HostPeer, seat, source, from, spoken);
        }

        /// <summary>
        /// One beat: the client samples and sends, the host takes it in and steps, the client
        /// takes in what came back. Returns the events the client's view reached.
        /// </summary>
        public override List<SimEvent> Step()
        {
            Clock.Advance(Ticks.SecondsPerTick);
            Client.Sample();
            Host.Step();
            return Client.Step();
        }

        private static LoopbackTransport End(int peer, MatchConfig config, NetConditions conditions, NetClock clock)
        {
            SimRng stream = SeedStreams.Derive(config.MatchSeed, "wire " + peer.ToString(CultureInfo.InvariantCulture));
            return new LoopbackTransport(peer, clock, conditions, stream);
        }
    }
}
