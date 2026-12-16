using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_wire_codec.gd. The wire format (D11): input
    /// packets that repeat their frames, snapshots quantized to the stated quanta, the
    /// protocol version and the data hash on every packet, and seats listed by id.
    ///
    /// A snapshot's whole numbers are C# ints here but for the match's seed and its rng's
    /// state, so a scrambled int is rolled over an int's range and those two over a long's.
    /// The pinned digests are the sim's own: the numbers a snapshot travels as are hashed as
    /// 64-bit words, little-endian, and the snapshots made of them as SnapshotText tells them
    /// (Godot hashes its var_to_bytes) — so they pin this codec's walk, never Godot's bytes.
    /// A field the codec forgets is told in WireCodec.Pushed, where Godot pushes an error.
    /// </summary>
    public class WireCodecTests
    {
        private const long Seed = 11;

        /// <summary>What a Vector3's single precision may add to a quantum's rounding, at 50 m.</summary>
        private const double VectorRounding = 4e-6;

        /// <summary>What SnapshotBytesAndWhatTheyMakeArePinned's snapshots come to.</summary>
        private const string PinnedPayloads = "0e384cdbb305b70c0522838bd328059a591455160561d3bd10a3ecd3dfcb3c8c";
        private const string PinnedMade = "45d9c6cdfb36d24b3f7c629c6f92d6ec1186aaa5b75679b2d8c71a96c4fd200a";

        private SimRng _rng = new SimRng();

        [SetUp]
        public void BeforeEach()
        {
            _rng = new SimRng();
            _rng.Seed = Seed;
        }

        private static WireCodec Codec(MatchConfig config)
        {
            return new WireCodec(config.DataHash());
        }

        /// <summary>Three seats on the steamer: crates, railings and every seat field there is.</summary>
        private static MatchConfig Config()
        {
            return TestData.Config(3, null, 1, TestData.Layout("steamer"));
        }

        /// <summary>
        /// A snapshot of a config's match carrying an event of every shape and two bonuses
        /// aboard (#310), with every number in it, however deep, replaced by a roll of the same
        /// type — each seat's bonus among them.
        /// </summary>
        private Dictionary<string, object> Scrambled(MatchConfig config)
        {
            Dictionary<string, object> snapshot = MatchSim.Create(config).Snapshot();
            SinkEvent collapse = TestData.Collapse(4.0, "bridge");
            snapshot["events"] = new List<Dictionary<string, object>>
            {
                SimEvent.Sinking(9, collapse, true).ToDict(),
                SimEvent.SeatOut(9, 1, 3, PlayerState.Cause.Cold, 2, 0).ToDict(),
                SimEvent.BonusCame(9, 0, 3).ToDict(),
            };
            snapshot["bonuses"] = new List<Dictionary<string, object>>
            {
                new BonusState(0, 0, 3).ToDict(),
                new BonusState(2, 0, 11).ToDict(),
                BonusState.Loose(0, 4, 0, new Vec3(3.25, 1.5, -2.75), true).ToDict(),
            };
            Assert.That(((List<Dictionary<string, object>>)snapshot["props"]).Count, Is.GreaterThan(0), "the steamer carries crates");
            Assert.That(((double[])snapshot["railing_hp"]).Length, Is.GreaterThan(0), "and railings");
            return (Dictionary<string, object>)Scramble(snapshot);
        }

        private object Scramble(object value)
        {
            switch (value)
            {
                case bool _:
                    return _rng.Randf() < 0.5;
                case int _:
                    return unchecked((int)_rng.Randi());
                case long _:
                    // Any 64-bit number, the rng's state and the match seed among them.
                    return ((long)_rng.Randi() << 32) | _rng.Randi();
                case double _:
                    return _rng.RandfRange(-50.0, 50.0);
                case Vec3 _:
                    return new Vec3((double)Scramble(0.0), (double)Scramble(0.0), (double)Scramble(0.0));
                case string _:
                    return "deck_" + _rng.RandiRange(0, 99).ToString(CultureInfo.InvariantCulture);
            }

            return ScrambleEach(value);
        }

        /// <summary>A value's items scrambled, when it holds any.</summary>
        private object ScrambleEach(object value)
        {
            switch (value)
            {
                case double[] amounts:
                    {
                        double[] scrambled = new double[amounts.Length];
                        for (int index = 0; index < amounts.Length; index++)
                        {
                            scrambled[index] = (double)Scramble(0.0);
                        }

                        return scrambled;
                    }

                case List<int> ints:
                    {
                        List<int> scrambled = new List<int>(ints.Count);
                        foreach (int item in ints)
                        {
                            scrambled.Add((int)Scramble(item));
                        }

                        return scrambled;
                    }

                case List<Dictionary<string, object>> records:
                    {
                        List<Dictionary<string, object>> scrambled = new List<Dictionary<string, object>>(records.Count);
                        foreach (Dictionary<string, object> record in records)
                        {
                            scrambled.Add((Dictionary<string, object>)Scramble(record));
                        }

                        return scrambled;
                    }

                case Dictionary<string, object> record:
                    {
                        Dictionary<string, object> scrambled = new Dictionary<string, object>();
                        foreach (KeyValuePair<string, object> entry in record)
                        {
                            scrambled[entry.Key] = Scramble(entry.Value);
                        }

                        return scrambled;
                    }
            }

            return value;
        }

        /// <summary>
        /// Every key of what was sent, however deep, as what was received has it: there, and
        /// within half its quantum. Names what is not.
        /// </summary>
        internal static void WithinQuantum(
            Dictionary<string, object> sent, Dictionary<string, object> received, string section, string path)
        {
            foreach (KeyValuePair<string, object> entry in sent)
            {
                string where = path + "." + entry.Key;
                if (!received.TryGetValue(entry.Key, out object? back))
                {
                    Assert.Fail(where + " lost on the wire");
                    continue;
                }

                double quantum = WireCodec.Quantum(section, entry.Key);
                Assert.That(quantum, Is.GreaterThanOrEqualTo(0.0), where + " is in the codec's tables");
                object value = entry.Value;
                if (value is List<Dictionary<string, object>> records
                    && Array.IndexOf(new[] { "seats", "props", "bonuses", "events" }, entry.Key) >= 0)
                {
                    List<Dictionary<string, object>> backs = (List<Dictionary<string, object>>)back;
                    Assert.That(backs.Count, Is.EqualTo(records.Count), where);
                    for (int index = 0; index < Math.Min(backs.Count, records.Count); index++)
                    {
                        WithinQuantum(records[index], backs[index], entry.Key, where + "[" + index + "]");
                    }
                }
                else if (value is double || value is Vec3 || value is double[])
                {
                    double off = Farthest(value, back);
                    Assert.That(off <= (quantum * 0.5) + VectorRounding, Is.True, where + " off by " + off);
                }
                else
                {
                    Assert.That(back, Is.EqualTo(value), where);
                }
            }

            Assert.That(received.Count, Is.EqualTo(sent.Count), path + " carries what was sent and nothing else");
        }

        internal static double Farthest(object sent, object received)
        {
            switch (sent)
            {
                case Vec3 vector:
                    {
                        Vec3 off = vector - (Vec3)received;
                        return Math.Max(Math.Abs(off.X), Math.Max(Math.Abs(off.Y), Math.Abs(off.Z)));
                    }

                case double[] amounts:
                    {
                        double[] back = (double[])received;
                        if (back.Length != amounts.Length)
                        {
                            return double.PositiveInfinity;
                        }

                        double most = 0.0;
                        for (int index = 0; index < amounts.Length; index++)
                        {
                            most = Math.Max(most, Math.Abs(amounts[index] - back[index]));
                        }

                        return most;
                    }
            }

            return Math.Abs((double)sent - (double)received);
        }

        [Test]
        public void SnapshotRoundTripWithinQuantum()
        {
            Assert.That(WireCodec.Quantum("seats", "pos"), Is.EqualTo(0.001), "1 mm");
            Assert.That(WireCodec.Quantum("seats", "vel"), Is.EqualTo(0.01), "1 cm/s");
            Assert.That(WireCodec.Quantum("seats", "facing"), Is.EqualTo(SimMath.DegToRad(0.01)).Within(1e-12), "0.01°");
            Assert.That(WireCodec.Quantum("props", "pos"), Is.EqualTo(0.001), "a crate's 1 mm");
            MatchConfig config = Config();
            WireCodec codec = Codec(config);
            for (int round = 0; round < 5; round++)
            {
                Dictionary<string, object> sent = Scrambled(config);
                SnapshotPacket? packet = codec.DecodeSnapshot(codec.EncodeSnapshot(sent, 41, 44, 2));
                Assert.That(packet, Is.Not.Null, "the snapshot decodes");
                Assert.That(new[] { packet!.Ack, packet.Heard, packet.Early }, Is.EqualTo(new[] { 41, 44, 2 }), "the client's ack");
                WithinQuantum(sent, packet.Snapshot, "snapshot", "snapshot");
            }

            // A match carried on the wire continues as the sim would from where it is.
            MatchSim sim = MatchSim.Create(config);
            SnapshotPacket carried = codec.DecodeSnapshot(codec.EncodeSnapshot(sim.Snapshot(), -1, -1, 0))!;
            MatchSim resumed = MatchSim.FromSnapshot(carried.Snapshot, config);
            Assert.That(resumed.State.Tick, Is.EqualTo(sim.State.Tick));
            Assert.That(resumed.State.Rng.State, Is.EqualTo(sim.State.Rng.State), "the match stream exactly");
        }

        [Test]
        public void SnapshotBytesAndWhatTheyMakeArePinned()
        {
            // The numbers a codec puts for scrambled snapshots, one after another — props as
            // they were among them — and the snapshots it makes of them: a faster walk must put
            // and make exactly these (#563).
            MatchConfig config = Config();
            WireCodec sender = Codec(config);
            WireCodec taker = Codec(config);
            StringBuilder payloads = new StringBuilder();
            StringBuilder made = new StringBuilder();
            Dictionary<string, object> sent = Scrambled(config);
            for (int round = 0; round < 3; round++)
            {
                if (round == 1)
                {
                    sent = new Dictionary<string, object>(sent);
                    List<Dictionary<string, object>> props =
                        new List<Dictionary<string, object>>((List<Dictionary<string, object>>)sent["props"]);
                    props[0] = (Dictionary<string, object>)Scramble(props[0]);
                    sent["props"] = props;
                }

                byte[] bytes = sender.EncodeSnapshot(sent, 41 + round, 44, 2);
                foreach (long number in sender.SnapshotNumbers(bytes)!)
                {
                    payloads.Append(number.ToString(CultureInfo.InvariantCulture)).Append(',');
                }

                SnapshotPacket packet = taker.DecodeSnapshot(bytes)!;
                made.Append(packet.Ack).Append(',').Append(packet.Heard).Append(',').Append(packet.Early).Append(',');
                made.Append(SnapshotText.Told(packet.Snapshot)).Append('\n');
            }

            string payloadsHash = WireCodec.Sha256Text(payloads.ToString());
            string madeHash = WireCodec.Sha256Text(made.ToString());
            TestContext.Out.WriteLine("payloads " + payloadsHash + " made " + madeHash);
            Assert.That(payloadsHash, Is.EqualTo(PinnedPayloads), "the numbers put");
            Assert.That(madeHash, Is.EqualTo(PinnedMade), "the snapshots made of them");
        }

        [Test]
        public void APropAsItWasIsCarriedAsTheEntryItWas()
        {
            MatchConfig config = Config();
            WireCodec codec = Codec(config);
            MatchSim sim = MatchSim.Create(config);
            Dictionary<string, object> taken = codec.DecodeSnapshot(codec.EncodeSnapshot(sim.Snapshot(), -1, -1, 0))!.Snapshot;
            sim.State.Props[1].Pos += new Vec3(0.25, 0.0, -0.5);
            Dictionary<string, object> sent = sim.Snapshot();
            byte[] bytes = codec.EncodeSnapshot(sent, -1, -1, 0);
            Assert.That(bytes, Is.EqualTo(Codec(config).EncodeSnapshot(sent, -1, -1, 0)), "as a new codec puts it");
            Dictionary<string, object> again = codec.DecodeSnapshot(bytes)!.Snapshot;
            WithinQuantum(sent, again, "snapshot", "snapshot");
            List<Dictionary<string, object>> props = (List<Dictionary<string, object>>)again["props"];
            List<Dictionary<string, object>> before = (List<Dictionary<string, object>>)taken["props"];
            Assert.That(props.Count, Is.GreaterThan(2));
            for (int index = 0; index < props.Count; index++)
            {
                bool same = ReferenceEquals(props[index], before[index]);
                Assert.That(same, Is.EqualTo(index != 1), "prop " + index + " the entry taken before: " + same);
            }
        }

        [Test]
        public void RailingsAsTheyWereAreCarriedAsANewCodecCarriesThem()
        {
            // The codec keeps the railings' hits it last put and took (#410): snapshot after
            // snapshot, a hit or none, the bytes are a new codec's and the hits come back as sent.
            MatchConfig config = Config();
            WireCodec codec = Codec(config);
            MatchSim sim = MatchSim.Create(config);
            Assert.That(sim.State.RailingHp.Length, Is.GreaterThan(1), "the steamer has railings");
            for (int round = 0; round < 4; round++)
            {
                if (round == 2)
                {
                    double[] hit = (double[])sim.State.RailingHp.Clone();
                    hit[1] -= 0.75;
                    sim.State.RailingHp = hit;
                }

                Dictionary<string, object> sent = sim.Snapshot();
                byte[] bytes = codec.EncodeSnapshot(sent, -1, -1, 0);
                Assert.That(bytes, Is.EqualTo(Codec(config).EncodeSnapshot(sent, -1, -1, 0)), "round " + round);
                Dictionary<string, object> taken = codec.DecodeSnapshot(bytes)!.Snapshot;
                Dictionary<string, object> fresh = Codec(config).DecodeSnapshot(bytes)!.Snapshot;
                Assert.That(taken["railing_hp"], Is.EqualTo(fresh["railing_hp"]), "round " + round + " as taken afresh");
                WithinQuantum(sent, taken, "snapshot", "snapshot");
            }
        }

        [Test]
        public void AFieldTheCodecForgetsIsLostLoudly()
        {
            MatchConfig config = Config();
            WireCodec codec = Codec(config);
            Dictionary<string, object> sent = MatchSim.Create(config).Snapshot();
            Dictionary<string, object> seat = ((List<Dictionary<string, object>>)sent["seats"])[1];
            seat["grudge"] = 3;
            byte[] bytes = codec.EncodeSnapshot(sent, -1, -1, 0);
            Assert.That(codec.Pushed.Exists(line => line.StartsWith("wire:", StringComparison.Ordinal)), Is.True, "the codec says so as it encodes");
            Dictionary<string, object> received = ((List<Dictionary<string, object>>)codec.DecodeSnapshot(bytes)!.Snapshot["seats"])[1];
            Assert.That(received.ContainsKey("grudge"), Is.False, "and the field never arrives");
        }

        [Test]
        public void InputRedundancyRecoversALostPacket()
        {
            WireCodec codec = Codec(Config());
            List<InputFrame> played = new List<InputFrame>();
            for (int tick = 20; tick < 30; tick++)
            {
                Vec2 stick = new Vec2(_rng.RandfRange(-1.0, 1.0), _rng.RandfRange(-1.0, 1.0));
                int look = _rng.RandiRange(0, InputFrame.YawSteps - 1);
                int buttons = _rng.RandiRange(0, 15);
                played.Add(new InputFrame(0, tick, InputFrame.Quantize(stick), buttons, look));
            }

            int redundancy = NetRules.LoadDefault(TestData.Root).InputRedundancy;
            Assert.That(redundancy, Is.GreaterThan(1), "each packet repeats frames");

            // One packet per tick, each with the last frames; the one sent at tick 25 is lost.
            Dictionary<int, InputFrame> heard = new Dictionary<int, InputFrame>();
            for (int newest = redundancy - 1; newest < played.Count; newest++)
            {
                List<InputFrame> frames = played.GetRange(newest - redundancy + 1, redundancy);
                byte[] bytes = codec.EncodeInputs(frames);
                if (played[newest].Tick == 25)
                {
                    continue;
                }

                foreach (InputFrame frame in codec.DecodeInputs(bytes, 2))
                {
                    heard[frame.Tick] = frame;
                }
            }

            for (int index = redundancy - 1; index < played.Count; index++)
            {
                InputFrame frame = played[index];
                Assert.That(heard.TryGetValue(frame.Tick, out InputFrame got), Is.True, "tick " + frame.Tick + " is heard");
                Assert.That(got.Seat, Is.EqualTo(2), "for the seat the host reads it as");
                Assert.That(
                    new object[] { got.Move, got.LookYaw, got.Buttons },
                    Is.EqualTo(new object[] { frame.Move, frame.LookYaw, frame.Buttons }),
                    "tick " + frame.Tick + " exactly");
            }
        }

        [Test]
        public void VersionAndDataHashAreCarried()
        {
            MatchConfig config = Config();
            WireCodec codec = Codec(config);
            List<InputFrame> frames = new List<InputFrame> { new InputFrame(0, 5, new Vec2i(3, -4), 1, 900) };
            byte[] inputs = codec.EncodeInputs(frames);
            byte[] snapshot = codec.EncodeSnapshot(MatchSim.Create(config).Snapshot(), 4, 5, 1);
            Assert.That(inputs[0], Is.EqualTo(WireCodec.ProtocolVersion), "the version opens a packet");
            Assert.That(snapshot[0], Is.EqualTo(WireCodec.ProtocolVersion));
            Assert.That(codec.KindOf(inputs), Is.EqualTo((int)WireCodec.Kind.Input));
            Assert.That(codec.KindOf(snapshot), Is.EqualTo((int)WireCodec.Kind.Snapshot));
            Assert.That(codec.DecodeInputs(inputs, 0).Count, Is.EqualTo(1));
            Assert.That(codec.DecodeSnapshot(snapshot), Is.Not.Null);

            MatchConfig changed = Config();
            changed.Rules = changed.Rules.Copy();
            changed.Rules.Knockback += 1.0;
            WireCodec other = Codec(changed);
            Assert.That(other.KindOf(inputs), Is.EqualTo(-1), "another match's data is refused");
            Assert.That(other.DecodeInputs(inputs, 0).Count, Is.EqualTo(0));
            Assert.That(other.DecodeSnapshot(snapshot), Is.Null);

            foreach (byte[] packet in new[] { inputs, snapshot })
            {
                byte[] newer = (byte[])packet.Clone();
                newer[0] = WireCodec.ProtocolVersion + 1;
                Assert.That(codec.KindOf(newer), Is.EqualTo(-1), "another protocol is refused");
            }

            byte[] shortened = new byte[snapshot.Length - 3];
            Array.Copy(snapshot, shortened, shortened.Length);
            Assert.That(codec.DecodeSnapshot(shortened), Is.Null, "and so is a packet cut short");
        }

        [Test]
        public void PartialSeatListRoundTrips()
        {
            MatchConfig config = TestData.Config(6, null, 1, TestData.Layout("steamer"));
            WireCodec codec = Codec(config);
            Dictionary<string, object> sent = (Dictionary<string, object>)Scramble(MatchSim.Create(config).Snapshot());
            List<Dictionary<string, object>> all = (List<Dictionary<string, object>>)sent["seats"];
            List<Dictionary<string, object>> some = new List<Dictionary<string, object>> { all[4], all[1], all[5] };
            some[0]["seat"] = 4;
            some[1]["seat"] = 1;
            some[2]["seat"] = 5;
            sent["seats"] = some;
            Dictionary<string, object> received = codec.DecodeSnapshot(codec.EncodeSnapshot(sent, -1, -1, 0))!.Snapshot;
            List<int> ids = new List<int>();
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)received["seats"])
            {
                ids.Add((int)entry["seat"]);
            }

            Assert.That(ids, Is.EqualTo(new List<int> { 4, 1, 5 }), "the seats it lists, by id, in its order");
            WithinQuantum(sent, received, "snapshot", "snapshot");
        }

        /// <summary>
        /// A packet of any bytes after a good opening never breaks the codec: it decodes to a
        /// snapshot or to none, never a throw (R9).
        /// </summary>
        [Test]
        public void RandomBytesNeverBreakTheCodec()
        {
            MatchConfig config = Config();
            WireCodec codec = Codec(config);
            byte[] good = codec.EncodeSnapshot(MatchSim.Create(config).Snapshot(), -1, -1, 0);
            for (int round = 0; round < 200; round++)
            {
                byte[] spoilt = (byte[])good.Clone();
                for (int flip = 0; flip < 4; flip++)
                {
                    int at = _rng.RandiRange(1 + WireCodec.HashBytes + 1, spoilt.Length - 1);
                    spoilt[at] = (byte)_rng.RandiRange(0, 255);
                }

                Assert.DoesNotThrow(() => codec.DecodeSnapshot(spoilt));
                Assert.DoesNotThrow(() => codec.DecodeInputs(spoilt, 0));
            }
        }
    }
}
