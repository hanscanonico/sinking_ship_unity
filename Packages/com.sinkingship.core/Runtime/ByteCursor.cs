using System.Collections.Generic;
using System.Text;

namespace SinkingShip.Core
{
    /// <summary>
    /// A little-endian byte buffer written field by field, and read back the same way:
    /// whole numbers, a string, a value or a run of bytes. Reading past the end, or a
    /// field that does not decode, turns Ok off and answers a zero value, so a
    /// reader checks Ok once at the end and refuses the whole buffer — the shape of
    /// every file the match writes (InputLog, ReplayFile).
    ///
    /// The Godot game writes a value as its engine's var_to_bytes does, any Variant; the sim
    /// writes the three kinds a match's choices hold — a bool, a whole number, a string — each
    /// its kind's number and then the value, and reads no other. No file crosses between the
    /// two games (MatchConfig.DataHash), so the bytes need not be Godot's.
    /// </summary>
    public sealed class ByteCursor
    {
        /// <summary>The kinds of value PutVar writes, by the number that announces each.</summary>
        private const int KindBool = 1;
        private const int KindInt = 2;
        private const int KindString = 4;

        public bool Ok = true;
        private readonly List<byte> _bytes;
        private int _at = 0;

        public ByteCursor(byte[]? bytes = null)
        {
            _bytes = bytes != null ? new List<byte>(bytes) : new List<byte>();
        }

        public byte[] Bytes()
        {
            return _bytes.ToArray();
        }

        /// <summary>Whether every byte has been read.</summary>
        public bool AtEnd()
        {
            return _at == _bytes.Count;
        }

        public void PutS32(int value)
        {
            uint bits = unchecked((uint)value);
            for (int index = 0; index < 4; index++)
            {
                _bytes.Add((byte)((bits >> (8 * index)) & 0xFFu));
            }
        }

        public void PutS64(long value)
        {
            ulong bits = unchecked((ulong)value);
            for (int index = 0; index < 8; index++)
            {
                _bytes.Add((byte)((bits >> (8 * index)) & 0xFFul));
            }
        }

        /// <summary>The string's bytes, their length first.</summary>
        public void PutString(string value)
        {
            PutBytes(Encoding.UTF8.GetBytes(value));
        }

        /// <summary>A length, then that many bytes.</summary>
        public void PutBytes(byte[] value)
        {
            PutS32(value.Length);
            _bytes.AddRange(value);
        }

        /// <summary>A value — a bool, an int, a long or a string — as its kind and itself, its length first.</summary>
        public void PutVar(object value)
        {
            ByteCursor inner = new ByteCursor();
            switch (value)
            {
                case bool flag:
                    inner.PutS32(KindBool);
                    inner.PutS32(flag ? 1 : 0);
                    break;
                case int whole:
                    inner.PutS32(KindInt);
                    inner.PutS64(whole);
                    break;
                case long wide:
                    inner.PutS32(KindInt);
                    inner.PutS64(wide);
                    break;
                case string text:
                    inner.PutS32(KindString);
                    inner.PutString(text);
                    break;
                default:
                    throw new System.ArgumentException("a byte cursor writes a bool, a whole number or a string");
            }

            PutBytes(inner.Bytes());
        }

        public int S32()
        {
            if (!Take(4))
            {
                return 0;
            }

            uint bits = 0;
            for (int index = 0; index < 4; index++)
            {
                bits |= (uint)_bytes[_at - 4 + index] << (8 * index);
            }

            return unchecked((int)bits);
        }

        public long S64()
        {
            if (!Take(8))
            {
                return 0;
            }

            ulong bits = 0;
            for (int index = 0; index < 8; index++)
            {
                bits |= (ulong)_bytes[_at - 8 + index] << (8 * index);
            }

            return unchecked((long)bits);
        }

        public string String()
        {
            byte[] encoded = BytesNext();
            return Ok ? Encoding.UTF8.GetString(encoded) : "";
        }

        /// <summary>The next length-prefixed run of bytes.</summary>
        public byte[] BytesNext()
        {
            int count = S32();
            if (!Ok || count < 0 || !Take(count))
            {
                Ok = false;
                return System.Array.Empty<byte>();
            }

            return _bytes.GetRange(_at - count, count).ToArray();
        }

        /// <summary>
        /// The next length-prefixed value — a bool, a long or a string; null, and not Ok, when
        /// it does not decode.
        /// </summary>
        public object? Variant()
        {
            byte[] encoded = BytesNext();
            if (!Ok)
            {
                return null;
            }

            ByteCursor inner = new ByteCursor(encoded);
            object? decoded = null;
            switch (inner.S32())
            {
                case KindBool:
                    decoded = inner.S32() != 0;
                    break;
                case KindInt:
                    decoded = inner.S64();
                    break;
                case KindString:
                    decoded = inner.String();
                    break;
            }

            if (decoded == null || !inner.Ok || !inner.AtEnd())
            {
                Ok = false;
                return null;
            }

            return decoded;
        }

        /// <summary>Exactly so many raw bytes.</summary>
        public byte[] Raw(int count)
        {
            if (count < 0 || !Take(count))
            {
                Ok = false;
                return System.Array.Empty<byte>();
            }

            return _bytes.GetRange(_at - count, count).ToArray();
        }

        private bool Take(int count)
        {
            if (!Ok || (long)_at + count > _bytes.Count)
            {
                Ok = false;
                return false;
            }

            _at += count;
            return true;
        }
    }
}
