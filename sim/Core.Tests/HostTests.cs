using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_host.gd. The authority (D11): a client's seat
    /// on the host is a buffer of its frames by tick; a missing frame repeats the seat's last,
    /// a late one is dropped and never rewound, and each snapshot acks the last frame applied.
    /// </summary>
    public class HostTests
    {
        private const int HostPeer = 0;
        private const int ClientPeer = 1;

        private LoopbackTransport _clientEnd = null!;
        private WireCodec _codec = null!;
        private NetRules _rules = null!;

        /// <summary>
        /// A host of some seats on the flat deck, seat 0 the client's and the rest standing
        /// still, over a wire that does not lie; by the rules given or the shipped ones.
        /// </summary>
        private MatchHost Host(int seats = 2, NetRules? rules = null)
        {
            MatchConfig config = TestData.Config(seats);
            _rules = rules ?? NetRules.LoadDefault(TestData.Root);
            NetClock clock = new NetClock();
            NetConditions honest = new NetConditions();
            LoopbackTransport hostEnd = new LoopbackTransport(HostPeer, clock, honest, SeedStreams.Derive(1, 0));
            _clientEnd = new LoopbackTransport(ClientPeer, clock, honest, SeedStreams.Derive(1, 1));
            LoopbackTransport.Link(hostEnd, _clientEnd);
            SeatBuffer buffer = new SeatBuffer(0);
            List<InputSource> sources = new List<InputSource> { buffer };
            for (int seat = 1; seat < seats; seat++)
            {
                sources.Add(new InputSource());
            }

            MatchRunner runner = new MatchRunner(MatchSim.Create(config), sources);
            MatchHost host = new MatchHost(runner, hostEnd, _rules);
            host.Admit(ClientPeer, buffer);
            _codec = new WireCodec(WireCodec.MatchHash(config, _rules));
            return host;
        }

        private static InputFrame Walk(int tick, Vec2 direction, int buttons = 0)
        {
            return new InputFrame(0, tick, InputFrame.Quantize(direction), buttons, 1234);
        }

        private void Send(params InputFrame[] frames)
        {
            _clientEnd.Send(HostPeer, _codec.EncodeInputs(new List<InputFrame>(frames)));
        }

        /// <summary>Every snapshot the client has been sent since the last call, decoded.</summary>
        private List<SnapshotPacket> Received()
        {
            List<SnapshotPacket> packets = new List<SnapshotPacket>();
            foreach (Transport.Packet packet in _clientEnd.Receive())
            {
                packets.Add(_codec.DecodeSnapshot(packet.Bytes)!);
            }

            return packets;
        }

        private static SnapshotPacket Last(List<SnapshotPacket> packets)
        {
            return packets[packets.Count - 1];
        }

        private static Dictionary<string, object> Seat(MatchHost host, int seat = 0)
        {
            return ((List<Dictionary<string, object>>)host.Runner.Snapshot["seats"])[seat];
        }

        [Test]
        public void MissingFrameRepeatsLast()
        {
            MatchHost host = Host();
            InputFrame walk = Walk(0, new Vec2(1.0, 0.0));
            Send(walk);
            host.Step();
            Vec3 walked = (Vec3)Seat(host)["vel"];
            host.Step();
            Assert.That(host.Runner.InputLog.Frame(1, 0), Is.Null, "no frame came for tick 1");
            Assert.That(
                Seat(host)["last_input"],
                Is.EqualTo(new List<int> { walk.Move.X, walk.Move.Y, walk.LookYaw, walk.Buttons }),
                "so tick 1 applied tick 0's again");
            Vec3 after = (Vec3)Seat(host)["vel"];
            Assert.That(after.X, Is.GreaterThan(walked.X), "and the seat kept walking");
            Send(Walk(2, Vec2.Zero));
            host.Step();
            Assert.That(Seat(host)["last_input"], Is.EqualTo(new List<int> { 0, 0, 1234, 0 }), "until a frame came");
        }

        [Test]
        public void LateFrameIsDroppedNotRewound()
        {
            MatchHost host = Host();
            MatchSim still = MatchSim.Create(host.Runner.Sim.Config);
            for (int tick = 0; tick < 5; tick++)
            {
                host.Step();
                still.Step(new List<InputFrame?>());
            }

            Send(Walk(3, new Vec2(1.0, 0.0), InputFrame.Shove));
            host.Step();
            still.Step(new List<InputFrame?>());
            Assert.That(host.Tick(), Is.EqualTo(6), "the host stepped on, not back");
            Assert.That(host.Runner.InputLog.Frame(5, 0), Is.Null, "the frame for tick 3 was not applied");
            Assert.That(
                SnapshotText.Told(host.Runner.Snapshot["seats"]),
                Is.EqualTo(SnapshotText.Told(still.Snapshot()["seats"])),
                "nor taken for a later tick: nothing moved for it");
            SnapshotPacket last = Last(Received());
            Assert.That(last.Ack, Is.EqualTo(-1), "nothing of the client's was applied");
            Assert.That(new[] { last.Heard, last.Early }, Is.EqualTo(new[] { 3, -2 }), "it came two ticks late, and the client is told");
        }

        [Test]
        public void AckTracksLastAppliedInput()
        {
            MatchHost host = Host();
            Vec2 up = new Vec2(0.0, -1.0);
            Send(Walk(0, up), Walk(1, up), Walk(2, up));
            List<int> acks = new List<int>();
            for (int tick = 0; tick < 5; tick++)
            {
                host.Step();
                acks.Add(Last(Received()).Ack);
            }

            Assert.That(acks, Is.EqualTo(new List<int> { 0, 1, 2, 2, 2 }), "each tick applied, then none");
            Send(Walk(5, new Vec2(0.0, 1.0)));
            host.Step();
            Assert.That(Last(Received()).Ack, Is.EqualTo(5), "a frame that comes in time is applied and acked");
        }

        [Test]
        public void SnapshotsEveryIntervalRepeatRecentEvents()
        {
            NetRules rules = NetRules.LoadDefault(TestData.Root).Copy();
            rules.SnapshotInterval = 3;
            MatchHost host = Host(2, rules);
            Send(Walk(0, Vec2.Zero, InputFrame.Jump));
            int landed = -1;
            List<int> sentAt = new List<int>();
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                foreach (SimEvent simEvent in host.Step())
                {
                    if (simEvent.Kind == SimEvent.EventKind.Landed)
                    {
                        landed = simEvent.Tick;
                    }
                }

                foreach (SnapshotPacket packet in Received())
                {
                    Dictionary<string, object> snapshot = packet.Snapshot;
                    int at = (int)snapshot["tick"];
                    sentAt.Add(at);
                    bool carries = false;
                    foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)snapshot["events"])
                    {
                        carries = carries || (int)entry["tick"] == landed;
                    }

                    int window = rules.InputRedundancy * rules.SnapshotInterval;
                    if (landed >= 0 && at <= landed + window)
                    {
                        Assert.That(carries, Is.True, "the snapshot of tick " + at + " repeats the landing");
                    }
                    else if (landed >= 0)
                    {
                        Assert.That(carries, Is.False, "and later ones let it go");
                    }
                }
            }

            Assert.That(landed, Is.GreaterThan(0), "the jump came down");
            foreach (int tick in sentAt)
            {
                Assert.That(tick % 3, Is.EqualTo(0), "a snapshot every third tick");
            }

            Assert.That(sentAt.Count * 3, Is.EqualTo(2 * Ticks.Rate));
        }

        [Test]
        public void AFrameBeyondThePredictionCapIsDropped()
        {
            MatchHost host = Host();
            int beyond = host.Tick() + _rules.PredictionCapTicks() + 1;
            Send(Walk(beyond, new Vec2(1.0, 0.0)));
            host.Step();
            SnapshotPacket told = Last(Received());
            Assert.That(told.Heard, Is.EqualTo(-1), "a frame that far ahead is not heard of");
            Send(Walk(host.Tick(), new Vec2(1.0, 0.0)));
            host.Step();
            told = Last(Received());
            Assert.That(new[] { told.Heard, told.Early }, Is.EqualTo(new[] { 1, 0 }), "so the next one in time is the newest heard");
            for (int tick = 0; tick < beyond; tick++)
            {
                host.Step();
            }

            Assert.That(host.Runner.InputLog.Frame(beyond, 0), Is.Null, "nor is it kept for its tick");
        }

        [Test]
        public void APacketCountsForInputRedundancyFramesAtMost()
        {
            MatchHost host = Host();
            List<InputFrame> frames = new List<InputFrame>();
            for (int tick = 0; tick < 2 * _rules.InputRedundancy; tick++)
            {
                frames.Add(Walk(tick, new Vec2(0.0, -1.0)));
            }

            Send(frames.ToArray());
            for (int tick = 0; tick < frames.Count; tick++)
            {
                host.Step();
            }

            int kept = frames.Count - _rules.InputRedundancy;
            for (int tick = 0; tick < frames.Count; tick++)
            {
                bool applied = host.Runner.InputLog.Frame(tick, 0) != null;
                Assert.That(applied, Is.EqualTo(tick >= kept), "tick " + tick + ": only the packet's newest are taken");
            }
        }
    }
}
