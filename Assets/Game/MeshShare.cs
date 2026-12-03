using System.Collections.Generic;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The meshes her fittings were gathered into, kept by what they hold, so a piece of her
    /// whose stretch holds what the whole ship's held draws the whole ship's mesh again
    /// instead of a copy of it (Fittings.Draw): each piece is her own layout cut to its
    /// stretch, in her ship space, so all but the stretches at a cut come out alike, and a
    /// Titanic's halves would otherwise hold her fittings on the card twice over.
    /// </summary>
    public sealed class MeshShare
    {
        /// <summary>
        /// What a mesh holds, told apart: two hashes of every number it was made of, laid down
        /// in order, and its count of corners and of indices.
        /// </summary>
        public readonly struct Key : System.IEquatable<Key>
        {
            public readonly ulong First;
            public readonly ulong Second;
            public readonly int Corners;
            public readonly int Indices;

            public Key(ulong first, ulong second, int corners, int indices)
            {
                First = first;
                Second = second;
                Corners = corners;
                Indices = indices;
            }

            public bool Equals(Key other)
            {
                return First == other.First && Second == other.Second && Corners == other.Corners && Indices == other.Indices;
            }

            public override bool Equals(object? other)
            {
                return other is Key key && Equals(key);
            }

            public override int GetHashCode()
            {
                return (int)First ^ (int)(First >> 32) ^ Corners;
            }
        }

        /// <summary>Hashes a run of numbers in order, two ways at once (Key).</summary>
        public struct Hasher
        {
            private ulong _first;
            private ulong _second;

            public static Hasher Start()
            {
                return new Hasher { _first = 14695981039346656037UL, _second = 0x9E3779B97F4A7C15UL };
            }

            public void Add(int value)
            {
                uint bits = (uint)value;
                _first = (_first ^ bits) * 1099511628211UL;
                _second = (_second ^ bits) * 0xBF58476D1CE4E5B9UL;
                _second ^= _second >> 31;
            }

            public void Add(float value)
            {
                Add(System.BitConverter.SingleToInt32Bits(value));
            }

            public Key Done(int corners, int indices)
            {
                return new Key(_first, _second, corners, indices);
            }
        }

        private readonly Dictionary<Key, (Mesh Mesh, Material[] Materials)> _made = new Dictionary<Key, (Mesh Mesh, Material[] Materials)>();

        /// <summary>How many times a mesh was drawn again rather than made, and its corners so spared.</summary>
        public int Shared { get; private set; }

        public long SharedCorners { get; private set; }

        /// <summary>The mesh made for what a key tells, and its materials, if one was.</summary>
        public bool TryGet(Key key, out Mesh mesh, out Material[] materials)
        {
            if (_made.TryGetValue(key, out (Mesh Mesh, Material[] Materials) made))
            {
                mesh = made.Mesh;
                materials = made.Materials;
                Shared++;
                SharedCorners += key.Corners;
                return true;
            }

            mesh = null!;
            materials = null!;
            return false;
        }

        public void Add(Key key, Mesh mesh, Material[] materials)
        {
            _made[key] = (mesh, materials);
        }
    }
}
