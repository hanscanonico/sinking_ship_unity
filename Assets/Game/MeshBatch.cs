using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SinkingShip.Game
{
    /// <summary>
    /// Meshes made together of corners gathered in lists (MeshBuilder.ToChunks, Fittings.Begin):
    /// every mesh's numbers — its corners, its triangles, each submesh's range and bounds and
    /// its own bounds — written on workers straight into the engine's mesh data while the main
    /// thread goes on (Begin), and handed to the meshes in one call once written (End,
    /// Mesh.ApplyAndDisposeWritableMeshData). Each holds, to the bit, what the simple calls made
    /// of the same lists — SetVertices, SetNormals, SetTangents, SetUVs, a SetTriangles to each
    /// submesh, RecalculateBounds: its corners in one stream, each its place, normal, tangent
    /// and place on its paint in 32-bit floats; 16-bit indices up to Narrow corners; each
    /// submesh's bounds those of the corners its triangles use, its range from the least of
    /// them to the greatest; the mesh's bounds those of all its corners (MeshBatchTests) —,
    /// where on the main thread those calls laid every corner out afresh as each channel was
    /// set and read them all again for the bounds: most of a second of each of a Titanic's
    /// pieces (#312).
    /// </summary>
    public sealed class MeshBatch
    {
        /// <summary>The most corners a mesh is given 16-bit indices for: past it, 32-bit.</summary>
        public const int Narrow = 65000;

        /// <summary>A corner as the simple calls lay it out in its mesh's one stream.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Corner
        {
            public Vector3 Point;
            public Vector3 Normal;
            public Vector4 Tangent;
            public Vector2 Place;
        }

        private static readonly VertexAttributeDescriptor[] Stream =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };

        /// <summary>Nothing checked or worked out again by the engine: every range and bound is given, worked out here as it would.</summary>
        private const MeshUpdateFlags Given = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontValidateLodRanges;

        /// <summary>A mesh to be made: the lists its corners are read from, which of them, and its triangles.</summary>
        private sealed class Planned
        {
            public Mesh Mesh = null!;
            public List<Vector3> Points = null!;
            public List<Vector3> Normals = null!;
            public List<Vector4> Tangents = null!;
            public List<Vector2> Places = null!;
            public int[]? From;
            public IReadOnlyList<List<int>> Subs = null!;
            public Bounds Bounds;
        }

        private readonly List<Planned> _planned = new List<Planned>();

        /// <summary>The batches begun before it that make meshes its own are drawn with too (Await).</summary>
        private readonly List<MeshBatch> _awaited = new List<MeshBatch>();

        private Mesh.MeshDataArray _data;
        private Task? _writing;
        private bool _ended;
        private Scene _scene;

        /// <summary>
        /// Every mesh of a batch begun and not yet ended, by its batch (Making); and every such
        /// batch, let go with the scene it was begun in (LetGo). The main thread's, as Begin and
        /// End are.
        /// </summary>
        private static readonly Dictionary<Mesh, MeshBatch> Unmade = new Dictionary<Mesh, MeshBatch>();
        private static readonly List<MeshBatch> Begun = new List<MeshBatch>();
        private static bool _hooked;

        /// <summary>How many meshes are to be made.</summary>
        public int Count => _planned.Count;

        /// <summary>
        /// A mesh to be made (Begin, End) of corners in lists and triangles over them, a submesh
        /// to each list of triangles in order: its corners those of the lists From numbers, in
        /// its order — or all of them, in theirs, for none —, each triangle's corners numbered by
        /// their place among its own. Nothing is read till it is begun, and nothing given may
        /// change till it is ended.
        /// </summary>
        public void Add(
            Mesh mesh, List<Vector3> points, List<Vector3> normals, List<Vector4> tangents, List<Vector2> places, int[]? from, IReadOnlyList<List<int>> subs)
        {
            if (_writing != null || _ended)
            {
                throw new InvalidOperationException("a mesh added to a batch begun");
            }

            _planned.Add(new Planned
            {
                Mesh = mesh,
                Points = points,
                Normals = normals,
                Tangents = tangents,
                Places = places,
                From = from,
                Subs = subs,
            });
        }

        /// <summary>The batch a mesh is still being made in — begun, not yet ended —, or null.</summary>
        public static MeshBatch? Making(Mesh mesh)
        {
            return Unmade.TryGetValue(mesh, out MeshBatch? batch) ? batch : null;
        }

        /// <summary>
        /// Some of its meshes' renderers are given meshes another batch, begun before it, is
        /// making (MeshShare): it is written once that one is too, and ending it ends that one,
        /// so no renderer is hung with a mesh not yet whole.
        /// </summary>
        public void Await(MeshBatch other)
        {
            if (other != this && !other._ended && !_awaited.Contains(other))
            {
                _awaited.Add(other);
            }
        }

        /// <summary>
        /// Begins making every mesh added: their mesh data allocated here — the main thread's, as
        /// the engine allocates it there only — and their numbers written into it on as many
        /// workers as are free, while the main thread goes on with other work. Ended (End) once
        /// Written, or let go, unended, with the scene it was begun in (LetGo).
        /// </summary>
        public void Begin()
        {
            if (_writing != null || _ended)
            {
                return;
            }

            if (_planned.Count == 0)
            {
                _writing = Task.CompletedTask;
                return;
            }

            Mesh.MeshDataArray data = Mesh.AllocateWritableMeshData(_planned.Count);
            _data = data;
            List<Planned> planned = _planned;
            _writing = Task.Run(() => Parallel.For(0, planned.Count, at => Write(planned[at], data[at])));
            foreach (Planned each in _planned)
            {
                Unmade[each.Mesh] = this;
            }

            if (!_hooked)
            {
                _hooked = true;
                SceneManager.sceneUnloaded += LetGo;
            }

            _scene = SceneManager.GetActiveScene();
            Begun.Add(this);
        }

        /// <summary>Whether it can be ended without waiting: begun, its numbers all written, and those of every batch it awaits.</summary>
        public bool Written => _ended || (_writing != null && _writing.IsCompleted && _awaited.TrueForAll(other => other.Written));

        /// <summary>
        /// Ends it: its numbers handed to its meshes in one call, waiting first for any its
        /// workers are still writing, and their bounds set; then every batch it awaits ended too.
        /// Begun first where it was not. The main thread's.
        /// </summary>
        public void End()
        {
            if (!_ended)
            {
                Begin();
                _ended = true;
                Begun.Remove(this);
                foreach (Planned planned in _planned)
                {
                    Unmade.Remove(planned.Mesh);
                }

                if (_planned.Count > 0)
                {
                    List<Mesh> meshes = new List<Mesh>(_planned.Count);
                    try
                    {
                        _writing!.GetAwaiter().GetResult();
                        foreach (Planned planned in _planned)
                        {
                            meshes.Add(planned.Mesh);
                        }
                    }
                    catch
                    {
                        _data.Dispose();
                        throw;
                    }

                    Mesh.ApplyAndDisposeWritableMeshData(_data, meshes, Given);
                    foreach (Planned planned in _planned)
                    {
                        planned.Mesh.bounds = planned.Bounds;
                    }
                }

                _planned.Clear();
            }

            foreach (MeshBatch other in _awaited)
            {
                other.End();
            }

            _awaited.Clear();
        }

        /// <summary>Every mesh added made at once: begun and ended, the main thread waiting on its workers.</summary>
        public void Make()
        {
            Begin();
            End();
        }

        /// <summary>
        /// What was begun in a scene and not ended let go with it — her load left part way, its
        /// making never stepped again —: each batch's writing waited out and its mesh data,
        /// which nothing else lets go, let go.
        /// </summary>
        private static void LetGo(Scene scene)
        {
            for (int at = Begun.Count - 1; at >= 0; at--)
            {
                MeshBatch batch = Begun[at];
                if (batch._scene != scene)
                {
                    continue;
                }

                Begun.RemoveAt(at);
                batch._ended = true;
                foreach (Planned planned in batch._planned)
                {
                    Unmade.Remove(planned.Mesh);
                }

                try
                {
                    batch._writing?.Wait();
                }
                catch (AggregateException)
                {
                    // Let go all the same: nothing will read what it wrote.
                }

                batch._data.Dispose();
                batch._planned.Clear();
            }
        }

        /// <summary>
        /// A mesh's numbers written into its mesh data, as the simple calls lay them out and work
        /// out its ranges and bounds: each bounds grown a corner at a time in the order the
        /// engine reads them — a submesh's in its triangles' order, the mesh's in its corners' —,
        /// so where two corners are as low, a zero and a zero of the other sign, the bounds keep
        /// the one it keeps.
        /// </summary>
        private static void Write(Planned planned, Mesh.MeshData data)
        {
            int[]? from = planned.From;
            List<Vector3> points = planned.Points;
            List<Vector3> normals = planned.Normals;
            List<Vector4> tangents = planned.Tangents;
            List<Vector2> places = planned.Places;
            int count = from != null ? from.Length : points.Count;
            data.SetVertexBufferParams(count, Stream);
            NativeArray<Corner> corners = data.GetVertexData<Corner>();
            Vector3 low = Vector3.positiveInfinity;
            Vector3 high = Vector3.negativeInfinity;
            for (int at = 0; at < count; at++)
            {
                int index = from != null ? from[at] : at;
                Vector3 point = points[index];
                corners[at] = new Corner { Point = point, Normal = normals[index], Tangent = tangents[index], Place = places[index] };
                low = Vector3.Min(low, point);
                high = Vector3.Max(high, point);
            }

            planned.Bounds = count > 0 ? Box(low, high) : default;
            IReadOnlyList<List<int>> subs = planned.Subs;
            int indices = 0;
            for (int sub = 0; sub < subs.Count; sub++)
            {
                indices += subs[sub].Count;
            }

            bool wide = count > Narrow;
            data.SetIndexBufferParams(indices, wide ? IndexFormat.UInt32 : IndexFormat.UInt16);
            NativeArray<int> broad = wide ? data.GetIndexData<int>() : default;
            NativeArray<ushort> narrow = wide ? default : data.GetIndexData<ushort>();
            data.subMeshCount = subs.Count;
            int start = 0;
            for (int sub = 0; sub < subs.Count; sub++)
            {
                List<int> triangles = subs[sub];
                Vector3 least = Vector3.positiveInfinity;
                Vector3 most = Vector3.negativeInfinity;
                int first = int.MaxValue;
                int last = int.MinValue;
                for (int at = 0; at < triangles.Count; at++)
                {
                    int index = triangles[at];
                    if (wide)
                    {
                        broad[start + at] = index;
                    }
                    else
                    {
                        narrow[start + at] = (ushort)index;
                    }

                    Vector3 point = points[from != null ? from[index] : index];
                    least = Vector3.Min(least, point);
                    most = Vector3.Max(most, point);
                    first = Math.Min(first, index);
                    last = Math.Max(last, index);
                }

                SubMeshDescriptor said = new SubMeshDescriptor(start, triangles.Count, MeshTopology.Triangles);
                if (triangles.Count > 0)
                {
                    said.firstVertex = first;
                    said.vertexCount = last - first + 1;
                    said.bounds = Box(least, most);
                }

                data.SetSubMesh(sub, said, Given);
                start += triangles.Count;
            }
        }

        /// <summary>The bounds from the lowest corner to the highest, as the engine works them out of the two.</summary>
        private static Bounds Box(Vector3 low, Vector3 high)
        {
            Bounds box = default;
            box.center = (high + low) * 0.5f;
            box.extents = (high - low) * 0.5f;
            return box;
        }
    }
}
