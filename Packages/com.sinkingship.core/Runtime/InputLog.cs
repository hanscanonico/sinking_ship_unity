using System;
using System.Collections.Generic;
using System.Text;

namespace SinkingShip.Core
{
    /// <summary>
    /// Every frame a match was stepped with, as received, tick by tick — with the seed
    /// and the data hash it was played under, so a replay refuses changed numbers. Held
    /// packed, a row of FieldCount integers per seat per tick, never as frame objects: a match
    /// has no cap, and hours of eight seats' frames as objects run to gigabytes. Frame()
    /// makes the frame again, field for field as it came.
    /// </summary>
    public sealed class InputLog
    {
        /// <summary>
        /// Per seat per tick: whether a frame came, then its seat, tick, move x and y, buttons
        /// and look yaw as received.
        /// </summary>
        public const int FieldCount = 7;

        /// <summary>The bytes' first four, and the layout they announce (ToBytes).</summary>
        public const string Magic = "SSIL";
        public const int Format = 1;

        public long MatchSeed;
        public int Seats;
        public string DataHash = "";
        public int FirstTick;
        private List<int> _rows = new List<int>();

        /// <summary>
        /// The config's data its hash was made from (MatchConfig.DataFields), and that hash:
        /// Matches() takes a config holding the same data at it rather than walking her whole
        /// ship again, a second on a liner (#645). Empty for a log read from bytes.
        /// </summary>
        private readonly object?[] _hashedFields = Array.Empty<object?>();
        private readonly string _hashed = "";
        private int _count = 0;

        /// <summary>
        /// A log of config's match from a tick, under its data's hash as a warmer kept it ahead
        /// (MatchConfig.KeptDataHash); config may be null for a log about to be filled from
        /// bytes (FromBytes).
        /// </summary>
        public InputLog(MatchConfig? config, int fromTick = 0)
        {
            if (config != null)
            {
                MatchSeed = config.MatchSeed;
                Seats = config.Seats;
                DataHash = config.KeptDataHash();
                _hashedFields = config.DataFields();
                _hashed = DataHash;
            }

            FirstTick = fromTick;
        }

        /// <summary>
        /// The log as bytes: Magic, Format, the seed, the seats, the data hash, the first tick
        /// and the tick count, then the rows as they are kept.
        /// </summary>
        public byte[] ToBytes()
        {
            ByteCursor written = new ByteCursor();
            written.PutBytes(Encoding.ASCII.GetBytes(Magic));
            written.PutS32(Format);
            written.PutS64(MatchSeed);
            written.PutS32(Seats);
            written.PutString(DataHash);
            written.PutS32(FirstTick);
            written.PutS32(_count);
            byte[] rows = new byte[_rows.Count * 4];
            for (int index = 0; index < _rows.Count; index++)
            {
                uint bits = unchecked((uint)_rows[index]);
                rows[index * 4] = (byte)(bits & 0xFFu);
                rows[(index * 4) + 1] = (byte)((bits >> 8) & 0xFFu);
                rows[(index * 4) + 2] = (byte)((bits >> 16) & 0xFFu);
                rows[(index * 4) + 3] = (byte)((bits >> 24) & 0xFFu);
            }

            written.PutBytes(rows);
            return written.Bytes();
        }

        /// <summary>
        /// The log some bytes hold, as ToBytes wrote it; null for a buffer cut short,
        /// garbled, or of another layout.
        /// </summary>
        public static InputLog? FromBytes(byte[] bytes)
        {
            ByteCursor read = new ByteCursor(bytes);
            if (!Same(read.BytesNext(), Encoding.ASCII.GetBytes(Magic)) || read.S32() != Format)
            {
                return null;
            }

            long seedValue = read.S64();
            int seatCount = read.S32();
            string hash = read.String();
            int fromTick = read.S32();
            int count = read.S32();
            byte[] rows = read.BytesNext();
            if (!read.Ok || !read.AtEnd() || seatCount < 1 || count < 0 || fromTick < 0)
            {
                return null;
            }

            if (rows.Length != (long)count * seatCount * FieldCount * 4)
            {
                return null;
            }

            InputLog log = new InputLog(null, fromTick);
            log.MatchSeed = seedValue;
            log.Seats = seatCount;
            log.DataHash = hash;
            log._rows = new List<int>(rows.Length / 4);
            for (int at = 0; at < rows.Length; at += 4)
            {
                uint bits = rows[at] | ((uint)rows[at + 1] << 8) | ((uint)rows[at + 2] << 16) | ((uint)rows[at + 3] << 24);
                log._rows.Add(unchecked((int)bits));
            }

            log._count = count;
            return log;
        }

        public void Record(int tick, IReadOnlyList<InputFrame?> frames)
        {
            if (tick != FirstTick + _count)
            {
                throw new InvalidOperationException("the log records ticks in order");
            }

            for (int seat = 0; seat < Seats; seat++)
            {
                InputFrame? given = seat < frames.Count ? frames[seat] : null;
                if (given == null)
                {
                    for (int field = 0; field < FieldCount; field++)
                    {
                        _rows.Add(0);
                    }

                    continue;
                }

                InputFrame frame = given.Value;
                _rows.Add(1);
                _rows.Add(frame.Seat);
                _rows.Add(frame.Tick);
                _rows.Add(frame.Move.X);
                _rows.Add(frame.Move.Y);
                _rows.Add(frame.Buttons);
                _rows.Add(frame.LookYaw);
            }

            _count += 1;
        }

        /// <summary>The frame a seat sent on a tick, or null.</summary>
        public InputFrame? Frame(int tick, int seat)
        {
            int index = tick - FirstTick;
            if (index < 0 || index >= _count || seat < 0 || seat >= Seats)
            {
                return null;
            }

            int at = ((index * Seats) + seat) * FieldCount;
            if (_rows[at] == 0)
            {
                return null;
            }

            return new InputFrame(
                _rows[at + 1], _rows[at + 2], new Vec2i(_rows[at + 3], _rows[at + 4]), _rows[at + 5], _rows[at + 6]);
        }

        public int LastTick()
        {
            return FirstTick + _count - 1;
        }

        /// <summary>Whether this log was played under config's seed, seats and data.</summary>
        public bool Matches(MatchConfig config)
        {
            if (config.MatchSeed != MatchSeed || config.Seats != Seats)
            {
                return false;
            }

            bool known = _hashedFields.Length != 0 && config.Holds(_hashedFields);
            return (known ? _hashed : config.DataHash()) == DataHash;
        }

        /// <summary>One source per seat that answers this log's frames.</summary>
        public List<InputSource> ReplaySources()
        {
            List<InputSource> sources = new List<InputSource>();
            for (int seat = 0; seat < Seats; seat++)
            {
                sources.Add(new ReplayInputSource(this, seat));
            }

            return sources;
        }

        /// <summary>Whether two runs of bytes are the same, byte for byte.</summary>
        private static bool Same(byte[] one, byte[] other)
        {
            if (one.Length != other.Length)
            {
                return false;
            }

            for (int index = 0; index < one.Length; index++)
            {
                if (one[index] != other[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
