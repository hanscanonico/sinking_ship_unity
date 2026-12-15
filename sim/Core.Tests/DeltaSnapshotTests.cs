using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Snapshots told against one the client holds (protocol 15, the Rust port's ADR 0130): an
    /// INPUT says the newest snapshot its client holds, and the next snapshot goes as what
    /// changed since it — or whole, where the host no longer holds that tick — each end keeping
    /// its last WireCodec.BodiesHeld bodies.
    /// </summary>
    public class DeltaSnapshotTests
    {
        private static MatchConfig Config()
        {
            return TestData.Config(3, null, 1, TestData.Layout("steamer"));
        }

        private static WireCodec Codec(MatchConfig config)
        {
            return new WireCodec(config.DataHash());
        }

        private static List<InputFrame?> Idle(MatchConfig config)
        {
            return new List<InputFrame?>(new InputFrame?[config.Seats]);
        }

        /// <summary>Told against a snapshot its client holds, it is smaller and makes the same; a client without the base drops it.</summary>
        [Test]
        public void ASnapshotGoesAsWhatChangedSinceOneHeld()
        {
            MatchConfig config = Config();
            WireCodec sender = Codec(config);
            WireCodec taker = Codec(config);
            MatchSim sim = MatchSim.Create(config);
            int held = sim.State.Tick;
            Assert.That(taker.NewestTaken(), Is.EqualTo(-1), "none held yet");
            Assert.That(taker.DecodeSnapshot(sender.EncodeSnapshot(sim.Snapshot(), -1, -1, 0)), Is.Not.Null);
            Assert.That(taker.NewestTaken(), Is.EqualTo(held));

            sim.Step(Idle(config));
            sim.State.Props[1].Pos = sim.State.Props[1].Pos + new Vec3(0.25, 0.0, -0.5);
            Dictionary<string, object> sent = sim.Snapshot();
            byte[] whole = Codec(config).EncodeSnapshot(sent, 3, 4, 1);
            byte[] told = sender.EncodeSnapshot(sent, 3, 4, 1, held);
            Assert.That(told.Length * 2, Is.LessThan(whole.Length), told.Length + " of " + whole.Length + " bytes");
            SnapshotPacket made = taker.DecodeSnapshot(told)!;
            SnapshotPacket fromWhole = Codec(config).DecodeSnapshot(whole)!;
            Assert.That(new[] { made.Ack, made.Heard, made.Early }, Is.EqualTo(new[] { 3, 4, 1 }));
            Assert.That(SnapshotText.Told(made.Snapshot), Is.EqualTo(SnapshotText.Told(fromWhole.Snapshot)), "the same snapshot");
            Assert.That(taker.NewestTaken(), Is.EqualTo(sim.State.Tick));

            Assert.That(sender.EncodeSnapshot(sent, 3, 4, 1, held + 1000), Is.EqualTo(whole), "a tick never sent: the whole of it");
            Assert.That(sender.EncodeSnapshot(sent, 3, 4, 1, sim.State.Tick), Is.EqualTo(whole), "its own tick: the whole of it");
            Assert.That(Codec(config).DecodeSnapshot(told), Is.Null, "a client without the base drops it");
        }

        /// <summary>Each end holds its last BodiesHeld: a base older than that is sent whole by the host, and dropped by a client.</summary>
        [Test]
        public void EachEndHoldsItsLastThirtyTwoBodies()
        {
            Assert.That(WireCodec.BodiesHeld, Is.EqualTo(32));
            Assert.That(WireCodec.DeltaChunk, Is.EqualTo(8));
            MatchConfig config = Config();
            WireCodec sender = Codec(config);
            WireCodec taker = Codec(config);
            WireCodec late = Codec(config);
            MatchSim sim = MatchSim.Create(config);
            int first = sim.State.Tick;
            byte[] opening = sender.EncodeSnapshot(sim.Snapshot(), -1, -1, 0);
            taker.DecodeSnapshot(opening);
            late.DecodeSnapshot(opening);
            List<int> ticks = new List<int>();
            for (int each = 0; each < WireCodec.BodiesHeld; each++)
            {
                sim.Step(Idle(config));
                ticks.Add(sim.State.Tick);
                byte[] bytes = sender.EncodeSnapshot(sim.Snapshot(), -1, -1, 0, first);
                Assert.That(taker.DecodeSnapshot(bytes), Is.Not.Null, "told against the first: tick " + sim.State.Tick);
            }

            sim.Step(Idle(config));
            Dictionary<string, object> sent = sim.Snapshot();
            Assert.That(
                sender.EncodeSnapshot(sent, -1, -1, 0, first), Is.EqualTo(Codec(config).EncodeSnapshot(sent, -1, -1, 0)),
                "the first is past the sender's 32: whole");
            // Keeping the last made its 32 the ticks after the first but one.
            byte[] told = sender.EncodeSnapshot(sent, -1, -1, 0, ticks[1]);
            Assert.That(told.Length, Is.LessThan(Codec(config).EncodeSnapshot(sent, -1, -1, 0).Length), "the oldest of its 32 is told against");
            Assert.That(taker.DecodeSnapshot(told), Is.Not.Null, "and the taker holds it");

            WireCodec forgetful = Codec(config);
            forgetful.DecodeSnapshot(opening);
            for (int each = 0; each < WireCodec.BodiesHeld; each++)
            {
                MatchSim later = MatchSim.Create(config);
                for (int step = 0; step <= each; step++)
                {
                    later.Step(Idle(config));
                }

                forgetful.DecodeSnapshot(Codec(config).EncodeSnapshot(later.Snapshot(), -1, -1, 0));
            }

            WireCodec fresh = Codec(config);
            fresh.EncodeSnapshot(MatchSim.Create(config).Snapshot(), -1, -1, 0);
            byte[] againstFirst = fresh.EncodeSnapshot(sent, -1, -1, 0, first);
            Assert.That(late.DecodeSnapshot(againstFirst), Is.Not.Null, "a client holding the first takes it");
            Assert.That(forgetful.DecodeSnapshot(againstFirst), Is.Null, "one past its 32 since drops it");
        }

        /// <summary>An INPUT carries the snapshot its client holds after its newest tick, as the Rust port lays it; a packet overtaken says less.</summary>
        [Test]
        public void InputsSayTheSnapshotTheirClientHolds()
        {
            WireCodec codec = new WireCodec("0123456789abcdef");
            List<InputFrame> frames = new List<InputFrame>
            {
                new InputFrame(0, 5, new Vec2i(3, -4), 1, 900),
                new InputFrame(0, 6, new Vec2i(-200, 127), 255 + 16, -1),
                new InputFrame(0, 7, new Vec2i(0, -127), 9, 65535),
            };
            Assert.That(WireCodec.HexEncode(codec.EncodeInputs(frames)), Is.EqualTo("0f0123456789abcdef000e010303fc840301817fffff0f0081ffff09"));
            Assert.That(
                WireCodec.HexEncode(codec.EncodeInputs(new List<InputFrame> { new InputFrame(0, int.MaxValue, new Vec2i(1, 1), 0, 0) })),
                Is.EqualTo("0f0123456789abcdef00feffffff0f01010101000000"));
            Assert.That(WireCodec.HexEncode(codec.EncodeInputs(new List<InputFrame>())), Is.EqualTo("0f0123456789abcdef00000100"));
            byte[] holding = codec.EncodeInputs(frames, 1701);
            Assert.That(codec.HeldOf(holding), Is.EqualTo(1701));
            Assert.That(codec.HeldOf(codec.EncodeInputs(frames)), Is.EqualTo(-1), "none held");
            Assert.That(codec.DecodeInputs(holding, 2).Count, Is.EqualTo(3), "the frames as ever");
            Assert.That(codec.HeldOf(new WireCodec("fedcba9876543210").EncodeInputs(frames, 5)), Is.EqualTo(-1), "another match's");
        }

        /// <summary>
        /// A match played over a lossy loopback: the client says what it holds, the host tells
        /// against it, and the client's view still reaches the host's state.
        /// </summary>
        [Test]
        public void AMatchOverALossyWirePlaysOnToldSnapshots()
        {
            MatchConfig config = Config();
            NetRules rules = NetRules.LoadDefault(TestData.Root);
            NetConditions lossy = new NetConditions(0.06, 0.02, 0.2);
            List<InputSource?> sources = new List<InputSource?>();
            for (int seat = 0; seat < config.Seats; seat++)
            {
                sources.Add(null);
            }

            LoopbackMatch match = new LoopbackMatch(config, rules, lossy, 0, new InputSource(), sources);
            for (int beat = 0; beat < 300; beat++)
            {
                match.Step();
            }

            Assert.That(match.Client.Sim.State.Tick, Is.GreaterThan(200), "the client keeps up");
            Assert.That(match.Host.Tick() - match.Client.Sim.State.Tick, Is.LessThan(30), "within a second of the host");
        }
    }
}
