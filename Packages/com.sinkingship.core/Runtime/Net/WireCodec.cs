using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// The wire format (D11), one codec per match: every packet opens with the protocol
    /// version, the first HashBytes of the match's hash (MatchHash) and its kind, and a
    /// packet of another version or another match's hash is refused. The room protocol's
    /// kinds (SH12) ride the same opening; RoomCodec reads what follows it.
    ///
    /// An input packet carries a seat's last few frames, the newest last, so a lost packet
    /// costs nothing while a later one arrives (D3's redundancy). A snapshot carries the
    /// match quantized, each field at its kind's quantum (SnapshotField) — 1 mm, 1 cm/s,
    /// 0.01° — with the client's ack: every number a 64-bit whole number, in the order of the
    /// records' own tables (MatchState.Fields and those it nests). The walk runs once each
    /// way, every beat — a prop's only when it is not as it was (Kept): a saloon of furniture
    /// at rest costs a beat next to nothing. Seats are listed by id, so a snapshot of only
    /// some is valid (SH22). A key a record's ToDict() gains and its table does not is told
    /// in Pushed and lost on the wire, which the round trip of the codec's tests, walking
    /// the snapshot's own keys, fails on (R2).
    ///
    /// The Godot game packs the numbers as 64-bit words and compresses them with the engine's
    /// Zstandard; the sim has no compressor, so each number travels as a zigzag varint — a
    /// small one in a byte — behind their count. The numbers a snapshot carries are Godot's;
    /// its bytes are the sim's own, the same on every runtime, and no packet crosses between
    /// the two games. A match's hash is the sim's too (MatchConfig.DataHash), so a Godot
    /// client is refused DATA at its HELLO.
    /// </summary>
    public sealed class WireCodec
    {
        /// <summary>
        /// 15, the Rust port's (its ADR 0130): a client's INPUT says the newest snapshot it
        /// holds, and a SNAPSHOT is told against it — a base tick, a mask of DeltaChunk-number
        /// chunks, the changed chunks alone —, or whole where the host no longer has that tick.
        /// 14, the Rust port's: no TIMELINE goes, each player baking her sinking; a host
        /// chooses the room's match (CHOICES), which every ROSTER and BEGIN carries, BEGIN with
        /// the match's hash; and HELLO's hash covers the whole of the data but its words and
        /// the server's own rules (RoomServer.DataHash). 13: a client may ask for a quick game
        /// (QUICK), and a roster says whether its room is one and how long it waits yet (the
        /// Godot game's history of the number is in its wire_codec.gd).
        /// </summary>
        public const int ProtocolVersion = 15;

        /// <summary>
        /// The build of what plays a match — the sim, the bots and the net layer — bumped by
        /// hand whenever a change there would play the same data differently: part of every
        /// match's hash, so two builds that would not agree are refused as other data.
        /// 12: a swimmer stands, climbs out and floats over edges by stand_depth (#777), a
        /// guard follows a stagger (#776), and bots let a cornered seat be and look for the
        /// last seats (#776, #737).
        /// </summary>
        public const int SimBuild = 12;

        public const int HashBytes = 8;

        /// <summary>The snapshots' bodies each end keeps to tell against, by tick: a second of them. A client further behind is sent the whole of the next.</summary>
        public const int BodiesHeld = 32;

        /// <summary>The numbers a bit of a told snapshot's mask stands for.</summary>
        public const int DeltaChunk = 8;

        /// <summary>
        /// How far apart, in quanta, two values WithinQuantum may be: a rounding on each side,
        /// and a single-precision Vector3's own error at a few tens of metres.
        /// </summary>
        public const double QuantaApart = 1.01;

        /// <summary>The most a snapshot's numbers come to, as 64-bit words, so a forged count cannot ask for more.</summary>
        public const int MostBytes = 1 << 20;

        /// <summary>
        /// How many props in a row a codec asks at once whether they are as it last had them
        /// (Kept): a laid saloon at rest is a few such questions, not one a piece.
        /// </summary>
        public const int KeptRun = 16;

        public enum Kind
        {
            Input,
            Snapshot,
            Hello,
            Welcome,
            Refused,
            Create,
            Join,
            Leave,
            Start,
            Roster,
            Begin,
            Ping,
            Pong,

            /// <summary>The reference's sinking timeline, a page at a time (SH28): none goes, each player baking her sinking; its number reserved.</summary>
            Timeline,
            Watch,
            Quick,

            /// <summary>A host's choice of the room's match (RoomChoices), protocol 14.</summary>
            Choices,
        }

        /// <summary>How many kinds of packet there are.</summary>
        public const int KindCount = 17;

        /// <summary>
        /// Why a packet is not one of this protocol and match: too short to tell or of no kind
        /// there is, of another protocol version, or of another match's data.
        /// </summary>
        public enum Mismatch
        {
            None,
            Malformed,
            Version,
            Data,
        }

        /// <summary>One field of a section as the codec walks it: its key, its kind, for a list of records their walk, and its kind's quantum.</summary>
        private sealed class Field
        {
            public readonly string Key;
            public readonly SnapshotField.Kind Kind;
            public readonly List<Field> Walk;
            public readonly double Quantum;

            /// <summary>Whether a whole number of it is 64-bit in a snapshot (the match's seed, its rng's state), else an int.</summary>
            public readonly bool Wide;

            public Field(string key, SnapshotField.Kind kind, List<Field> walk, bool wide)
            {
                Key = key;
                Kind = kind;
                Walk = walk;
                Quantum = SnapshotField.Quantum(kind);
                Wide = wide;
            }
        }

        /// <summary>
        /// Each section — "snapshot" and the key of every list of records in it — as the codec
        /// walks it. Built once from the records' tables and never changed.
        /// </summary>
        private static readonly IReadOnlyDictionary<string, List<Field>> Walks = Compile();

        /// <summary>Reads a packet, noting rather than failing when it runs short.</summary>
        public sealed class Reader
        {
            public bool Ok = true;
            private readonly byte[] _bytes;
            private int _at;

            public Reader(byte[] bytes)
            {
                _bytes = bytes;
            }

            public int Byte()
            {
                if (_at >= _bytes.Length)
                {
                    Ok = false;
                    return 0;
                }

                _at += 1;
                return _bytes[_at - 1];
            }

            public byte[] Bytes(long count)
            {
                if (count < 0 || _at + count > _bytes.Length)
                {
                    Ok = false;
                    return Array.Empty<byte>();
                }

                byte[] run = new byte[count];
                Array.Copy(_bytes, _at, run, 0, count);
                _at += (int)count;
                return run;
            }

            /// <summary>A zigzag varint: any 64-bit whole number, small ones in a byte.</summary>
            public long Integer()
            {
                ulong zigzag = 0;
                int shift = 0;
                while (Ok && shift < 64)
                {
                    int next = Byte();
                    zigzag |= (ulong)(next & 0x7F) << shift;
                    if ((next & 0x80) == 0)
                    {
                        break;
                    }

                    shift += 7;
                }

                return (long)(zigzag >> 1) ^ -(long)(zigzag & 1);
            }

            /// <summary>Four bytes, the low first.</summary>
            public long U32()
            {
                return (long)Byte() | ((long)Byte() << 8) | ((long)Byte() << 16) | ((long)Byte() << 24);
            }

            public bool Finished()
            {
                return Ok && _at == _bytes.Length;
            }
        }

        /// <summary>A packet being written, little-endian: what Godot's StreamPeerBuffer puts.</summary>
        public sealed class Writer
        {
            private readonly List<byte> _bytes = new List<byte>();

            public void PutU8(int value)
            {
                _bytes.Add((byte)value);
            }

            public void Put8(int value)
            {
                _bytes.Add(unchecked((byte)(sbyte)value));
            }

            public void PutU16(int value)
            {
                _bytes.Add((byte)value);
                _bytes.Add((byte)(value >> 8));
            }

            public void PutU32(long value)
            {
                _bytes.Add((byte)value);
                _bytes.Add((byte)(value >> 8));
                _bytes.Add((byte)(value >> 16));
                _bytes.Add((byte)(value >> 24));
            }

            public void PutData(byte[] data)
            {
                _bytes.AddRange(data);
            }

            /// <summary>A zigzag varint, as Reader.Integer reads it.</summary>
            public void PutInt(long value)
            {
                ulong zigzag = (ulong)((value << 1) ^ (value >> 63));
                while (true)
                {
                    int low = (int)(zigzag & 0x7F);
                    zigzag >>= 7;
                    if (zigzag == 0)
                    {
                        _bytes.Add((byte)low);
                        return;
                    }

                    _bytes.Add((byte)(low | 0x80));
                }
            }

            public int Size()
            {
                return _bytes.Count;
            }

            public byte[] Data()
            {
                return _bytes.ToArray();
            }
        }

        /// <summary>A snapshot's numbers, in the tables' order, put or taken one at a time.</summary>
        private sealed class Values
        {
            public List<long> Ints;
            public bool Ok = true;
            private int _at;

            public Values(List<long>? ints = null)
            {
                Ints = ints ?? new List<long>();
            }

            public void Put(long value)
            {
                Ints.Add(value);
            }

            public long Take()
            {
                if (_at >= Ints.Count)
                {
                    Ok = false;
                    return 0;
                }

                _at += 1;
                return Ints[_at - 1];
            }

            /// <summary>The next count numbers, taken at once; none where the snapshot runs short.</summary>
            public List<long> TakeRun(int count)
            {
                if (_at + count > Ints.Count)
                {
                    Ok = false;
                    return new List<long>();
                }

                _at += count;
                return Ints.GetRange(_at - count, count);
            }

            public bool Finished()
            {
                return Ok && _at == Ints.Count;
            }
        }

        /// <summary>
        /// A snapshot's props as a codec last put or took them: each entry, and the numbers they
        /// all came to, prop after prop. A crate at rest is one entry from snapshot to snapshot
        /// (PropState.ToDict): put, a run of KeptRun props alike — each entry as it was, as
        /// GDScript's == has it — is the numbers it came to then, unwalked; and taken, a prop
        /// whose numbers come as they came before is the entry made of them then — what a
        /// client's history, prediction and view pass over by reference.
        /// </summary>
        private sealed class Kept
        {
            public List<Dictionary<string, object>?> Entries = new List<Dictionary<string, object>?>();
            public List<long> Numbers = new List<long>();

            /// <summary>
            /// The snapshot's railings' hits as last put or taken, and the numbers they came to:
            /// the Titanic's 721 are walked only on a tick that hits one (#410).
            /// </summary>
            public double[] Amounts = Array.Empty<double>();
            public List<long> AmountNumbers = new List<long>();
        }

        /// <summary>Snapshots' bodies by tick, newest last, BodiesHeld at most: what a later one is told against.</summary>
        private sealed class Bodies
        {
            private readonly List<KeyValuePair<int, long[]>> _held = new List<KeyValuePair<int, long[]>>();

            /// <summary>The newest tick held; -1 for none.</summary>
            public int Newest => _held.Count == 0 ? -1 : _held[_held.Count - 1].Key;

            public long[]? At(int tick)
            {
                for (int index = _held.Count - 1; index >= 0; index--)
                {
                    if (_held[index].Key == tick)
                    {
                        return _held[index].Value;
                    }
                }

                return null;
            }

            public void Keep(int tick, long[] body)
            {
                _held.RemoveAll(held => held.Key == tick);
                _held.Add(new KeyValuePair<int, long[]>(tick, body));
                while (_held.Count > BodiesHeld)
                {
                    _held.RemoveAt(0);
                }
            }
        }

        /// <summary>
        /// What the codec was asked to put and could not: a record with a key its table does
        /// not carry, or without one it does. Godot pushes an error; the sim logs nothing, so
        /// it is kept here for whoever drives the codec to read.
        /// </summary>
        public readonly List<string> Pushed = new List<string>();

        private readonly byte[] _hash;
        private readonly Kept _sentProps = new Kept();
        private readonly Kept _takenProps = new Kept();
        private readonly Bodies _sent = new Bodies();
        private readonly Bodies _taken = new Bodies();

        /// <summary>A codec for the match whose MatchHash() is the hash given.</summary>
        public WireCodec(string dataHash)
        {
            _hash = HexDecode(dataHash.Length > HashBytes * 2 ? dataHash.Substring(0, HashBytes * 2) : dataHash);
        }

        /// <summary>
        /// The hash both ends of a config's match must share to play it alike: its data
        /// (MatchConfig.DataHash), the net rules and SimBuild — each rule's number by its
        /// bits, where Godot writes its var_to_str.
        /// </summary>
        public static string MatchHash(MatchConfig config, NetRules netRules)
        {
            List<string> described = new List<string>
            {
                SimBuild.ToString(CultureInfo.InvariantCulture),
                config.DataHash(),
            };
            foreach (KeyValuePair<string, object> field in netRules.Fields())
            {
                described.Add(field.Key + "=" + Told(field.Value));
            }

            return Sha256Text(string.Join("|", described));
        }

        /// <summary>A number of a rule as the hash tells it: a whole number in decimal, a double by its bits.</summary>
        private static string Told(object value)
        {
            switch (value)
            {
                case double number:
                    return BitConverter.DoubleToInt64Bits(number).ToString("x16", CultureInfo.InvariantCulture);
                case bool flag:
                    return flag ? "true" : "false";
                case int whole:
                    return whole.ToString(CultureInfo.InvariantCulture);
                default:
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            }
        }

        /// <summary>A text's SHA-256, as lower-case hex: Godot's sha256_text.</summary>
        public static string Sha256Text(string text)
        {
            using (SHA256 hashing = SHA256.Create())
            {
                return HexEncode(hashing.ComputeHash(Encoding.UTF8.GetBytes(text)));
            }
        }

        /// <summary>Bytes as lower-case hex: Godot's hex_encode.</summary>
        public static string HexEncode(byte[] bytes)
        {
            StringBuilder text = new StringBuilder(bytes.Length * 2);
            foreach (byte value in bytes)
            {
                text.Append(value.ToString("x2", CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }

        /// <summary>Hex as bytes, two digits a byte: Godot's hex_decode, which gives none for a text it cannot read.</summary>
        public static byte[] HexDecode(string hex)
        {
            if (hex.Length % 2 != 0)
            {
                return Array.Empty<byte>();
            }

            byte[] bytes = new byte[hex.Length / 2];
            for (int index = 0; index < bytes.Length; index++)
            {
                int high = Digit(hex[2 * index]);
                int low = Digit(hex[(2 * index) + 1]);
                if (high < 0 || low < 0)
                {
                    return Array.Empty<byte>();
                }

                bytes[index] = (byte)((high << 4) | low);
            }

            return bytes;
        }

        private static int Digit(char letter)
        {
            if (letter >= '0' && letter <= '9')
            {
                return letter - '0';
            }

            if (letter >= 'a' && letter <= 'f')
            {
                return letter - 'a' + 10;
            }

            if (letter >= 'A' && letter <= 'F')
            {
                return letter - 'A' + 10;
            }

            return -1;
        }

        /// <summary>
        /// The packet carrying one seat's frames for consecutive ticks, oldest first, and the
        /// tick of the newest snapshot its client holds (NewestTaken), -1 for none: the host's
        /// next is told against it.
        /// </summary>
        public byte[] EncodeInputs(List<InputFrame> frames, int held = -1)
        {
            Writer output = Header(Kind.Input);
            output.PutInt(frames.Count > 0 ? frames[frames.Count - 1].Tick : 0);
            output.PutInt(held);
            output.PutU8(frames.Count);
            foreach (InputFrame frame in frames)
            {
                output.Put8(SimMath.Clamp(frame.Move.X, -InputFrame.AxisMax, InputFrame.AxisMax));
                output.Put8(SimMath.Clamp(frame.Move.Y, -InputFrame.AxisMax, InputFrame.AxisMax));
                output.PutU16(SimMath.PosMod(frame.LookYaw, InputFrame.YawSteps));
                output.PutU8(frame.Buttons & 0xFF);
            }

            return output.Data();
        }

        /// <summary>
        /// The frames an input packet carries, oldest first, for a seat; none when it is not an
        /// input packet of this match and protocol, or its ticks are past a whole number's
        /// range.
        /// </summary>
        public List<InputFrame> DecodeInputs(byte[] bytes, int seat)
        {
            List<InputFrame> frames = new List<InputFrame>();
            Reader? reader = Open(bytes, Kind.Input);
            if (reader == null)
            {
                return frames;
            }

            long newest = reader.Integer();
            reader.Integer();
            int count = reader.Byte();
            if (newest - count + 1 < int.MinValue || newest > int.MaxValue)
            {
                return frames;
            }

            for (int index = 0; index < count; index++)
            {
                Vec2i move = new Vec2i(SignedByte(reader.Byte()), SignedByte(reader.Byte()));
                int look = reader.Byte() | (reader.Byte() << 8);
                int buttons = reader.Byte();
                frames.Add(new InputFrame(seat, (int)(newest - count + 1 + index), move, buttons, look));
            }

            if (!reader.Finished())
            {
                frames.Clear();
            }

            return frames;
        }

        /// <summary>The tick of the newest snapshot this end decoded and still holds; -1 for none.</summary>
        public int NewestTaken()
        {
            return _taken.Newest;
        }

        /// <summary>The snapshot an input packet says its client holds; -1 for none, or for a packet not of this match.</summary>
        public int HeldOf(byte[] bytes)
        {
            Reader? reader = Open(bytes, Kind.Input);
            if (reader == null)
            {
                return -1;
            }

            reader.Integer();
            long held = reader.Integer();
            return reader.Ok && InInt(held) ? (int)held : -1;
        }

        /// <summary>
        /// The packet carrying a snapshot, whatever seats it lists, to a client whose input the
        /// host has applied up to ack and heard up to heard, early ticks ahead of need — told
        /// against the snapshot of tick held its client holds, when this end still has that
        /// tick's body and it is as long, else whole (the Rust port's ADR 0130). The packet
        /// names its base, -1 for none; with one, its body (the numbers past ack, heard and
        /// early) goes as a mask — a bit for each DeltaChunk numbers, set where any differs from
        /// the base's, eight to a byte, the first lowest — then those chunks' numbers alone.
        /// </summary>
        public byte[] EncodeSnapshot(Dictionary<string, object> snapshot, int ack, int heard, int early, int held = -1)
        {
            Values values = new Values();
            PutRecord(values, snapshot, Walk("snapshot"), _sentProps);
            long[] body = values.Ints.ToArray();
            int tick = TickOf(snapshot);
            long[]? kept = held >= 0 && held != tick ? _sent.At(held) : null;
            if (kept != null && kept.Length != body.Length)
            {
                kept = null;
            }

            Writer output = Header(Kind.Snapshot);
            output.PutInt(kept != null ? held : -1);
            output.PutU32(3 + body.Length);
            output.PutInt(ack);
            output.PutInt(heard);
            output.PutInt(early);
            if (kept != null)
            {
                PutChanges(output, body, kept);
            }
            else
            {
                foreach (long number in body)
                {
                    output.PutInt(number);
                }
            }

            _sent.Keep(tick, body);
            return output.Data();
        }

        /// <summary>
        /// The numbers a snapshot packet carries, in order — its ack, heard and early, then its
        /// body, whole or made over the base it names —; null when it is not one of this match
        /// and protocol, or names a base this end does not hold.
        /// </summary>
        public List<long>? SnapshotNumbers(byte[] bytes)
        {
            Reader? reader = Open(bytes, Kind.Snapshot);
            if (reader == null)
            {
                return null;
            }

            long baseTick = reader.Integer();
            long count = reader.U32();
            if (!reader.Ok || !InInt(baseTick) || count < 3 || count > MostBytes / 8)
            {
                return null;
            }

            List<long> numbers = new List<long>((int)count);
            for (int index = 0; index < 3; index++)
            {
                numbers.Add(reader.Integer());
            }

            if (baseTick < 0)
            {
                while (numbers.Count < count && reader.Ok)
                {
                    numbers.Add(reader.Integer());
                }
            }
            else
            {
                long[]? kept = _taken.At((int)baseTick);
                if (kept == null || kept.Length != count - 3)
                {
                    return null;
                }

                TakeChanges(reader, kept, numbers);
            }

            return reader.Finished() ? numbers : null;
        }

        /// <summary>A bit a chunk, set where any number differs from the base's, then those chunks' numbers.</summary>
        private static void PutChanges(Writer output, long[] body, long[] kept)
        {
            int chunks = (body.Length + DeltaChunk - 1) / DeltaChunk;
            bool[] changed = new bool[chunks];
            for (int index = 0; index < body.Length; index++)
            {
                changed[index / DeltaChunk] |= body[index] != kept[index];
            }

            for (int first = 0; first < chunks; first += 8)
            {
                int bits = 0;
                for (int at = 0; at < 8 && first + at < chunks; at++)
                {
                    bits |= changed[first + at] ? 1 << at : 0;
                }

                output.PutU8(bits);
            }

            for (int index = 0; index < body.Length; index++)
            {
                if (changed[index / DeltaChunk])
                {
                    output.PutInt(body[index]);
                }
            }
        }

        private static void TakeChanges(Reader reader, long[] kept, List<long> numbers)
        {
            int chunks = (kept.Length + DeltaChunk - 1) / DeltaChunk;
            int[] mask = new int[(chunks + 7) / 8];
            for (int index = 0; index < mask.Length; index++)
            {
                mask[index] = reader.Byte();
            }

            for (int index = 0; index < kept.Length; index++)
            {
                int chunk = index / DeltaChunk;
                numbers.Add(((mask[chunk / 8] >> (chunk % 8)) & 1) == 1 ? reader.Integer() : kept[index]);
            }
        }

        private static int TickOf(Dictionary<string, object> snapshot)
        {
            return snapshot.TryGetValue("tick", out object tick) && tick is int whole ? whole : -1;
        }

        /// <summary>The snapshot packet bytes hold; null when they are not one of this match and protocol.</summary>
        public SnapshotPacket? DecodeSnapshot(byte[] bytes)
        {
            List<long>? numbers = SnapshotNumbers(bytes);
            if (numbers == null)
            {
                return null;
            }

            long[] body = numbers.GetRange(3, numbers.Count - 3).ToArray();
            Values values = new Values(numbers);
            long ack = values.Take();
            long heard = values.Take();
            long early = values.Take();
            Dictionary<string, object> snapshot = Record(values, Walk("snapshot"), _takenProps);
            if (!values.Finished() || !InInt(ack) || !InInt(heard) || !InInt(early))
            {
                return null;
            }

            _taken.Keep(TickOf(snapshot), body);
            return new SnapshotPacket(snapshot, (int)ack, (int)heard, (int)early);
        }

        /// <summary>What bytes are, or -1 when they are no packet of this match and protocol.</summary>
        public int KindOf(byte[] bytes)
        {
            if (MismatchOf(bytes) != Mismatch.None)
            {
                return -1;
            }

            return bytes[1 + HashBytes];
        }

        /// <summary>
        /// How bytes open against this protocol and match: None when they are one of theirs.
        /// The version is read first, so any build can tell another's packet apart.
        /// </summary>
        public Mismatch MismatchOf(byte[] bytes)
        {
            if (bytes.Length < 2 + HashBytes)
            {
                return Mismatch.Malformed;
            }

            if (bytes[0] != ProtocolVersion)
            {
                return Mismatch.Version;
            }

            if (_hash.Length != HashBytes)
            {
                return Mismatch.Data;
            }

            for (int index = 0; index < HashBytes; index++)
            {
                if (bytes[1 + index] != _hash[index])
                {
                    return Mismatch.Data;
                }
            }

            if (bytes[1 + HashBytes] >= KindCount)
            {
                return Mismatch.Malformed;
            }

            return Mismatch.None;
        }

        /// <summary>
        /// The finest a snapshot's key under a section ("snapshot", "seats", "props",
        /// "bonuses" or "events") travels at: 0 for one carried exactly, -1 for one the wire
        /// does not carry at all.
        /// </summary>
        public static double Quantum(string section, string key)
        {
            if (!Walks.TryGetValue(section, out List<Field>? walk))
            {
                return -1.0;
            }

            foreach (Field field in walk)
            {
                if (field.Key == key)
                {
                    return field.Quantum;
                }
            }

            return -1.0;
        }

        /// <summary>
        /// Whether two records of a section ("seats" or "props") are one state as far as the
        /// wire can tell: every count and flag the same, every number within a quantum — one
        /// rounding on each side.
        /// </summary>
        public static bool WithinQuantum(string section, Dictionary<string, object> one, Dictionary<string, object> other)
        {
            foreach (Field field in Walk(section))
            {
                one.TryGetValue(field.Key, out object? a);
                other.TryGetValue(field.Key, out object? b);
                if (!Within(a, b, field.Quantum))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Whether two values of a snapshot's key under a section are one as far as the wire
        /// can tell, as WithinQuantum.
        /// </summary>
        public static bool FieldWithinQuantum(string section, string key, object? one, object? other)
        {
            return Within(one, other, Quantum(section, key));
        }

        private static bool Within(object? a, object? b, double quantum)
        {
            if (quantum == 0.0)
            {
                return SnapshotEntries.SameValue(a, b);
            }

            if (a == null || b == null)
            {
                return false;
            }

            if (a is Vec3 here)
            {
                if (!(b is Vec3 there))
                {
                    return false;
                }

                Vec3 off = here - there;
                return SimMath.Max(SimMath.Abs(off.X), SimMath.Max(SimMath.Abs(off.Y), SimMath.Abs(off.Z)))
                    <= quantum * QuantaApart;
            }

            if (a is double[] these)
            {
                if (!(b is double[] those) || these.Length != those.Length)
                {
                    return false;
                }

                for (int index = 0; index < these.Length; index++)
                {
                    if (SimMath.Abs(these[index] - those[index]) > quantum * QuantaApart)
                    {
                        return false;
                    }
                }

                return true;
            }

            return SimMath.Abs(ToDouble(a) - ToDouble(b)) <= quantum * QuantaApart;
        }

        private static List<Field> Walk(string section)
        {
            return Walks[section];
        }

        private static IReadOnlyDictionary<string, List<Field>> Compile()
        {
            Dictionary<string, List<Field>> walks = new Dictionary<string, List<Field>>();
            walks["snapshot"] = Compiled(MatchState.Fields, walks, true);
            return walks;
        }

        /// <summary>A record's table as the codec walks it; each list of records in it is a section of its own, by its key.</summary>
        private static List<Field> Compiled(
            IReadOnlyList<SnapshotField.Row> fields, Dictionary<string, List<Field>> walks, bool snapshot)
        {
            List<Field> walk = new List<Field>();
            foreach (SnapshotField.Row row in fields)
            {
                string key = SnapshotField.KeyOf(row);
                List<Field> nested = new List<Field>();
                if (row.Kind == SnapshotField.Kind.Records)
                {
                    nested = Compiled(row.Fields!, walks, false);
                    walks[key] = nested;
                }

                bool wide = snapshot && (key == "seed" || key == "rng");
                walk.Add(new Field(key, row.Kind, nested, wide));
            }

            return walk;
        }

        /// <summary>A packet of a kind, opened: what follows is the caller's to put.</summary>
        public Writer Header(Kind kind)
        {
            Writer output = new Writer();
            output.PutU8(ProtocolVersion);
            byte[] hash = new byte[HashBytes];
            Array.Copy(_hash, hash, SimMath.Min(_hash.Length, HashBytes));
            output.PutData(hash);
            output.PutU8((int)kind);
            return output;
        }

        /// <summary>A reader past the opening of bytes; null when they are not a packet of the kind, of this match and protocol.</summary>
        public Reader? Open(byte[] bytes, Kind kind)
        {
            if (KindOf(bytes) != (int)kind)
            {
                return null;
            }

            Reader reader = new Reader(bytes);
            reader.Bytes(2 + HashBytes);
            return reader;
        }

        private static int SignedByte(int value)
        {
            return value >= 128 ? value - 256 : value;
        }

        private static bool InInt(long value)
        {
            return value >= int.MinValue && value <= int.MaxValue;
        }

        private static long ToLong(object? value)
        {
            switch (value)
            {
                case int whole:
                    return whole;
                case long wide:
                    return wide;
                case bool flag:
                    return flag ? 1 : 0;
                default:
                    return 0;
            }
        }

        private static double ToDouble(object? value)
        {
            switch (value)
            {
                case double number:
                    return number;
                case int whole:
                    return whole;
                case long wide:
                    return wide;
                default:
                    return 0.0;
            }
        }

        /// <summary>A record's numbers, walked as its walk; its props, where it is a snapshot, as kept has them.</summary>
        private void PutRecord(Values values, Dictionary<string, object> record, List<Field> walk, Kept? kept = null)
        {
            if (record.Count != walk.Count)
            {
                Pushed.Add("wire: a record of " + string.Join(", ", record.Keys) + " has keys the codec does not carry");
            }

            foreach (Field field in walk)
            {
                if (!record.TryGetValue(field.Key, out object? value))
                {
                    Pushed.Add("wire: a record has no " + field.Key);
                    value = null;
                }

                // A seat's numbers and flags are put here, as SnapshotField.Quanta puts them.
                SnapshotField.Kind kind = field.Kind;
                if (kind == SnapshotField.Kind.Int)
                {
                    values.Ints.Add(ToLong(value));
                }
                else if (kind == SnapshotField.Kind.Bool)
                {
                    values.Ints.Add(value is bool flag && flag ? 1 : 0);
                }
                else if (kind == SnapshotField.Kind.Lengths || kind == SnapshotField.Kind.Speeds)
                {
                    Vec3 vector = value is Vec3 given ? given : Vec3.Zero;
                    values.Ints.AddRange(SnapshotField.Quanta(kind, vector));
                }
                else if (Scalar(kind))
                {
                    values.Ints.AddRange(SnapshotField.Quanta(kind, ToDouble(value)));
                }
                else if (kept != null && field.Key == "props")
                {
                    PutKept(values, value as List<Dictionary<string, object>>, field.Walk, kept);
                }
                else if (kept != null && kind == SnapshotField.Kind.Amounts)
                {
                    PutAmounts(values, value as double[] ?? Array.Empty<double>(), field, kept);
                }
                else
                {
                    PutField(values, value, field);
                }
            }
        }

        /// <summary>
        /// The railings' hits, as the numbers kept last put for them while they are as they
        /// were then; walked as the field says, into them, when not.
        /// </summary>
        private void PutAmounts(Values values, double[] amounts, Field field, Kept kept)
        {
            if (!SnapshotEntries.SameAmounts(amounts, kept.Amounts) || kept.AmountNumbers.Count == 0)
            {
                Values walked = new Values();
                PutField(walked, amounts, field);
                kept.Amounts = (double[])amounts.Clone();
                kept.AmountNumbers = walked.Ints;
            }

            values.Ints.AddRange(kept.AmountNumbers);
        }

        /// <summary>
        /// The props, as the numbers kept last put for them: only a prop not as it was is
        /// walked, into them, and kept for the next.
        /// </summary>
        private void PutKept(Values values, List<Dictionary<string, object>>? records, List<Field> walk, Kept kept)
        {
            List<Dictionary<string, object>> props = records ?? new List<Dictionary<string, object>>();
            int count = props.Count;
            int width = Width(walk);
            values.Put(count);
            if (kept.Entries.Count != count)
            {
                Resize(kept.Entries, count);
                Resize(kept.Numbers, count * width);
            }

            for (int first = 0; first < count; first += KeptRun)
            {
                int last = SimMath.Min(first + KeptRun, count);
                if (SameRun(props, kept.Entries, first, last))
                {
                    continue;
                }

                for (int index = first; index < last; index++)
                {
                    Dictionary<string, object> record = props[index];
                    if (SnapshotEntries.Same(record, kept.Entries[index]))
                    {
                        continue;
                    }

                    Values walked = new Values();
                    PutRecord(walked, record, walk);
                    for (int at = 0; at < width; at++)
                    {
                        kept.Numbers[(index * width) + at] = walked.Ints[at];
                    }

                    kept.Entries[index] = record;
                }
            }

            values.Ints.AddRange(kept.Numbers);
        }

        private static bool SameRun(
            List<Dictionary<string, object>> records, List<Dictionary<string, object>?> entries, int first, int last)
        {
            for (int index = first; index < last; index++)
            {
                if (!SnapshotEntries.Same(records[index], entries[index]))
                {
                    return false;
                }
            }

            return true;
        }

        private static void Resize<T>(List<T> list, int count)
        {
            if (list.Count > count)
            {
                list.RemoveRange(count, list.Count - count);
            }

            while (list.Count < count)
            {
                list.Add(default!);
            }
        }

        private void PutField(Values values, object? value, Field field)
        {
            switch (field.Kind)
            {
                case SnapshotField.Kind.Int:
                    values.Put(ToLong(value));
                    return;
                case SnapshotField.Kind.Bool:
                    values.Put(value is bool flag && flag ? 1 : 0);
                    return;
                case SnapshotField.Kind.Name:
                    {
                        byte[] text = Encoding.UTF8.GetBytes(value as string ?? "");
                        values.Put(text.Length);
                        foreach (byte code in text)
                        {
                            values.Put(code);
                        }

                        return;
                    }

                case SnapshotField.Kind.Ints:
                    {
                        List<int> ints = value as List<int> ?? new List<int>();
                        values.Put(ints.Count);
                        foreach (int item in ints)
                        {
                            values.Put(item);
                        }

                        return;
                    }

                case SnapshotField.Kind.Records:
                    {
                        List<Dictionary<string, object>> records =
                            value as List<Dictionary<string, object>> ?? new List<Dictionary<string, object>>();
                        values.Put(records.Count);
                        foreach (Dictionary<string, object> record in records)
                        {
                            PutRecord(values, record, field.Walk);
                        }

                        return;
                    }
            }

            long[] quanta;
            switch (value)
            {
                case Vec3 vector:
                    quanta = SnapshotField.Quanta(field.Kind, vector);
                    break;
                case double[] amounts:
                    quanta = SnapshotField.Quanta(field.Kind, amounts);
                    break;
                default:
                    quanta = SnapshotField.Quantized(field.Kind) && SnapshotField.QuantaCount(field.Kind) < 0
                        ? Array.Empty<long>()
                        : SnapshotField.Quanta(field.Kind, ToDouble(value));
                    break;
            }

            if (SnapshotField.QuantaCount(field.Kind) < 0)
            {
                values.Put(quanta.Length);
            }

            foreach (long whole in quanta)
            {
                values.Put(whole);
            }
        }

        /// <summary>
        /// The record the values hold next, walked as its walk; its props, where it is a
        /// snapshot, as kept has them. A whole number past an int's range, where the snapshot
        /// keeps an int, breaks the packet.
        /// </summary>
        private Dictionary<string, object> Record(Values values, List<Field> walk, Kept? kept = null)
        {
            Dictionary<string, object> record = new Dictionary<string, object>(walk.Count);
            foreach (Field field in walk)
            {
                SnapshotField.Kind kind = field.Kind;
                if (kind == SnapshotField.Kind.Int)
                {
                    record[field.Key] = Whole(values, field.Wide);
                }
                else if (kind == SnapshotField.Kind.Bool)
                {
                    record[field.Key] = values.Take() != 0;
                }
                else if (kind == SnapshotField.Kind.Lengths || kind == SnapshotField.Kind.Speeds)
                {
                    double unit = field.Quantum;
                    double x = values.Take() * unit;
                    double y = values.Take() * unit;
                    double z = values.Take() * unit;
                    record[field.Key] = new Vec3(x, y, z);
                }
                else if (Scalar(kind))
                {
                    record[field.Key] = values.Take() * field.Quantum;
                }
                else if (kept != null && field.Key == "props")
                {
                    record[field.Key] = TakeKept(values, field.Walk, kept);
                }
                else if (kept != null && kind == SnapshotField.Kind.Amounts)
                {
                    record[field.Key] = TakeAmounts(values, field, kept);
                }
                else
                {
                    record[field.Key] = TakeField(values, field);
                }
            }

            return record;
        }

        /// <summary>A whole number the values hold next: a long where wide, else an int, one past its range breaking the packet.</summary>
        private static object Whole(Values values, bool wide)
        {
            long value = values.Take();
            if (wide)
            {
                return value;
            }

            if (!InInt(value))
            {
                values.Ok = false;
                return 0;
            }

            return (int)value;
        }

        /// <summary>
        /// The railings' hits the values hold next: the hits kept last took while their numbers
        /// come as they came then, else walked and kept for the next.
        /// </summary>
        private static double[] TakeAmounts(Values values, Field field, Kept kept)
        {
            int count = Count(values);
            List<long> numbers = values.TakeRun(count);
            if (!values.Ok)
            {
                return Array.Empty<double>();
            }

            List<long> whole = new List<long>(count + 1) { count };
            whole.AddRange(numbers);
            if (!SameNumbers(whole, 0, kept.AmountNumbers, 0, whole.Count, kept.AmountNumbers.Count))
            {
                kept.AmountNumbers = whole;
                kept.Amounts = SnapshotField.AmountsFromQuanta(field.Kind, numbers.ToArray());
            }

            return (double[])kept.Amounts.Clone();
        }

        /// <summary>
        /// The props the values hold next: each whose numbers come as kept last took them the
        /// entry made of them then, every other walked and kept for the next.
        /// </summary>
        private List<Dictionary<string, object>> TakeKept(Values values, List<Field> walk, Kept kept)
        {
            int count = Count(values);
            int width = Width(walk);
            List<long> numbers = values.TakeRun(count * width);
            if (!values.Ok)
            {
                return new List<Dictionary<string, object>>();
            }

            if (kept.Entries.Count != count || kept.Numbers.Count != numbers.Count)
            {
                Resize(kept.Entries, count);
                kept.Numbers = new List<long>();
            }

            List<long> was = kept.Numbers;
            bool any = was.Count > 0;
            for (int first = 0; first < count; first += KeptRun)
            {
                int last = SimMath.Min(first + KeptRun, count);
                int from = first * width;
                int to = last * width;
                if (any && SameNumbers(numbers, from, was, from, to - from, to - from))
                {
                    continue;
                }

                for (int index = first; index < last; index++)
                {
                    if (any && SameNumbers(numbers, index * width, was, index * width, width, width))
                    {
                        continue;
                    }

                    Values walked = new Values(numbers.GetRange(index * width, width));
                    kept.Entries[index] = Record(walked, walk);
                    if (!walked.Ok)
                    {
                        values.Ok = false;
                    }
                }
            }

            kept.Numbers = numbers;
            if (!values.Ok)
            {
                // What a broken packet made is no entry to keep: the next is walked afresh.
                kept.Numbers = new List<long>();
                return new List<Dictionary<string, object>>();
            }

            List<Dictionary<string, object>> props = new List<Dictionary<string, object>>(count);
            foreach (Dictionary<string, object>? entry in kept.Entries)
            {
                props.Add(entry!);
            }

            return props;
        }

        /// <summary>Two runs of numbers, number for number: the same only where they are as long.</summary>
        private static bool SameNumbers(List<long> a, int fromA, List<long> b, int fromB, int countA, int countB)
        {
            if (countA != countB)
            {
                return false;
            }

            for (int index = 0; index < countA; index++)
            {
                if (a[fromA + index] != b[fromB + index])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether a field of a kind is one number kept at a quantum.</summary>
        private static bool Scalar(SnapshotField.Kind kind)
        {
            return kind == SnapshotField.Kind.Length
                || kind == SnapshotField.Kind.Angle
                || kind == SnapshotField.Kind.Degrees
                || kind == SnapshotField.Kind.Amount;
        }

        /// <summary>How many numbers a record walked so comes to: every field of a prop is of a size of its own.</summary>
        private static int Width(List<Field> walk)
        {
            int width = 0;
            foreach (Field field in walk)
            {
                if (field.Kind == SnapshotField.Kind.Int || field.Kind == SnapshotField.Kind.Bool)
                {
                    width += 1;
                    continue;
                }

                if (!SnapshotField.Quantized(field.Kind) || SnapshotField.QuantaCount(field.Kind) <= 0)
                {
                    throw new InvalidOperationException("every field of a prop of a size of its own");
                }

                width += SnapshotField.QuantaCount(field.Kind);
            }

            return width;
        }

        private object TakeField(Values values, Field field)
        {
            SnapshotField.Kind kind = field.Kind;
            switch (kind)
            {
                case SnapshotField.Kind.Bool:
                    return values.Take() != 0;
                case SnapshotField.Kind.Name:
                    {
                        int length = Count(values);
                        byte[] text = new byte[length];
                        for (int index = 0; index < length; index++)
                        {
                            long code = values.Take();
                            if (code < 0 || code > 0xFF)
                            {
                                values.Ok = false;
                            }

                            text[index] = (byte)code;
                        }

                        return Encoding.UTF8.GetString(text);
                    }

                case SnapshotField.Kind.Ints:
                    {
                        int length = Count(values);
                        List<int> ints = new List<int>(length);
                        for (int index = 0; index < length; index++)
                        {
                            ints.Add((int)Whole(values, false));
                        }

                        return ints;
                    }

                case SnapshotField.Kind.Records:
                    {
                        int length = Count(values);
                        List<Dictionary<string, object>> records = new List<Dictionary<string, object>>(length);
                        for (int index = 0; index < length; index++)
                        {
                            records.Add(Record(values, field.Walk));
                        }

                        return records;
                    }

                case SnapshotField.Kind.Int:
                    return Whole(values, field.Wide);
            }

            int count = SnapshotField.QuantaCount(kind);
            if (count < 0)
            {
                count = Count(values);
            }

            long[] quanta = new long[count];
            for (int index = 0; index < count; index++)
            {
                quanta[index] = values.Take();
            }

            if (kind == SnapshotField.Kind.Amounts)
            {
                return SnapshotField.AmountsFromQuanta(kind, quanta);
            }

            if (count == 3)
            {
                return SnapshotField.VectorFromQuanta(kind, quanta);
            }

            return SnapshotField.FromQuanta(kind, quanta);
        }

        /// <summary>A list's length; a negative or an absurd one breaks the packet.</summary>
        private static int Count(Values values)
        {
            long count = values.Take();
            if (count < 0 || count > 0xFFFF)
            {
                values.Ok = false;
                return 0;
            }

            return (int)count;
        }
    }
}
