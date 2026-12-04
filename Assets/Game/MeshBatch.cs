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
    /// Meshes made together of corners gathered in lists (MeshBuilder.ToChunks, Fittings.Begin), or in
    /// runs of lists laid one after another (Run):
    /// every mesh's numbers — its corners, its triangles, each submesh's range and bounds and its
    /// own bounds — written on workers straight into the engine's mesh data while the main thread
    /// goes on, a slice of the meshes at a time (SliceBytes), each slice handed to its meshes in
    /// one call once written (Mesh.ApplyAndDisposeWritableMeshData) and, in a match, put on the
    /// card the same frame (Step). The mesh data's room is made on the main thread and only written
    /// on workers: made on a worker, the engine never took back what the meshes let go once on the
    /// card, a gigabyte and a half of a Titanic's (#312). Each holds, to the bit, what the simple
    /// calls made of the same lists — SetVertices, SetNormals, SetTangents, SetUVs, a SetTriangles
    /// to each submesh, RecalculateBounds: its corners in one stream, each its place, normal,
    /// tangent and place on its paint in 32-bit floats; 16-bit indices up to Narrow corners; each
    /// submesh's bounds those of the corners its triangles use, its range from the least of them to
    /// the greatest; the mesh's bounds those of all its corners (MeshBatchTests) —, where on the
    /// main thread those calls laid every corner out afresh as each channel was set and read them
    /// all again for the bounds: most of a second of each of a Titanic's pieces (#312).
    /// </summary>
    public sealed class MeshBatch
    {
        /// <summary>The most corners a mesh is given 16-bit indices for: past it, 32-bit.</summary>
        public const int Narrow = 65000;

        /// <summary>
        /// The most bytes of corners and indices a batch has written and not yet on the card,
        /// unless a single mesh needs more: a slice of its meshes, made one a frame, so neither
        /// her meshes' copies in memory nor her card's uploads pile up — a Titanic's fittings
        /// are a gigabyte and more of corners.
        /// </summary>
        public const long SliceBytes = 64L << 20;

        /// <summary>A corner as the simple calls lay it out in its mesh's one stream.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Corner
        {
            public Vector3 Point;
            public Vector3 Normal;
            public Vector4 Tangent;
            public Vector2 Place;
        }

        private static readonly int CornerBytes = Marshal.SizeOf<Corner>();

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

        /// <summary>
        /// A run of a mesh's corners in lists, and its triangles numbered among its own corners, a
        /// list to each submesh: what a mesh made of runs is laid out from, one run after another
        /// (Add), as if their lists were one and each run's triangles numbered past the corners of
        /// the runs before it — her fittings' families, each dressed on a worker of its own and
        /// appended in turn, not copied into one list (Fittings.Append, #312).
        /// </summary>
        public readonly struct Run
        {
            public readonly List<Vector3> Points;
            public readonly List<Vector3> Normals;
            public readonly List<Vector4> Tangents;
            public readonly List<Vector2> Places;
            public readonly IReadOnlyList<List<int>> Subs;

            public Run(List<Vector3> points, List<Vector3> normals, List<Vector4> tangents, List<Vector2> places, IReadOnlyList<List<int>> subs)
            {
                Points = points;
                Normals = normals;
                Tangents = tangents;
                Places = places;
                Subs = subs;
            }
        }

        /// <summary>
        /// A mesh to be made: its runs, laid one after another — or the lists of a builder its
        /// corners are read from, which of them (From), and its triangles —, and how many corners,
        /// indices and submeshes it has.
        /// </summary>
        private sealed class Planned
        {
            public Mesh Mesh = null!;
            public IReadOnlyList<Run>? Runs;
            public List<Vector3> Points = null!;
            public List<Vector3> Normals = null!;
            public List<Vector4> Tangents = null!;
            public List<Vector2> Places = null!;
            public int[]? From;
            public IReadOnlyList<List<int>> Subs = null!;
            public int Corners;
            public int Indices;
            public int SubMeshes;
            public Bounds Bounds;
        }

        /// <summary>The meshes from From up to To being written on workers, into mesh data of their own.</summary>
        private sealed class Slice
        {
            public int From;
            public int To;
            public Mesh.MeshDataArray Data;
            public Task Writing = null!;
        }

        private readonly List<Planned> _planned = new List<Planned>();

        /// <summary>The batches begun before it that make meshes its own are drawn with too (Await).</summary>
        private readonly List<MeshBatch> _awaited = new List<MeshBatch>();

        private readonly bool _onCard;
        private readonly long _sliceBytes;
        private bool _begun;
        private bool _ended;

        /// <summary>The first mesh no slice has taken yet.</summary>
        private int _next;

        /// <summary>The slice being written, or null.</summary>
        private Slice? _writing;

        private Scene _scene;

        /// <summary>
        /// Every mesh of a batch begun and not yet made, by its batch (Making); and every batch
        /// begun and not ended, let go with the scene it was begun in (LetGo). The main thread's,
        /// as Begin, Step and End are.
        /// </summary>
        private static readonly Dictionary<Mesh, MeshBatch> Unmade = new Dictionary<Mesh, MeshBatch>();
        private static readonly List<MeshBatch> Begun = new List<MeshBatch>();
        private static bool _hooked;

        /// <summary>
        /// A batch whose meshes, once made, are put on the card and their copies in memory let go
        /// (Mesh.UploadMeshData) where onCard — in a match, which never reads them again; the
        /// edit-mode tests read what was made —, made a slice of sliceBytes at a time.
        /// </summary>
        public MeshBatch(bool onCard = false, long sliceBytes = SliceBytes)
        {
            _onCard = onCard;
            _sliceBytes = sliceBytes;
        }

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
            if (from == null)
            {
                Add(mesh, new[] { new Run(points, normals, tangents, places, subs) });
                return;
            }

            Adding();
            int indices = 0;
            foreach (List<int> triangles in subs)
            {
                indices += triangles.Count;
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
                Corners = from.Length,
                Indices = indices,
                SubMeshes = subs.Count,
            });
        }

        /// <summary>
        /// A mesh to be made (Begin, End) of runs laid one after another (Run), a submesh to each
        /// list of triangles a run has — every run as many —, each its runs' triangles in turn.
        /// Nothing is read till it is begun, and nothing given may change till it is ended.
        /// </summary>
        public void Add(Mesh mesh, IReadOnlyList<Run> runs)
        {
            Adding();
            int corners = 0;
            int indices = 0;
            foreach (Run run in runs)
            {
                corners += run.Points.Count;
                foreach (List<int> triangles in run.Subs)
                {
                    indices += triangles.Count;
                }
            }

            _planned.Add(new Planned
            {
                Mesh = mesh,
                Runs = runs,
                Corners = corners,
                Indices = indices,
                SubMeshes = runs.Count > 0 ? runs[0].Subs.Count : 0,
            });
        }

        private void Adding()
        {
            if (_begun || _ended)
            {
                throw new InvalidOperationException("a mesh added to a batch begun");
            }
        }

        /// <summary>The batch a mesh is still being made in — begun, its slice not yet made —, or null.</summary>
        public static MeshBatch? Making(Mesh mesh)
        {
            return Unmade.TryGetValue(mesh, out MeshBatch? batch) ? batch : null;
        }

        /// <summary>
        /// Some of its meshes' renderers are given meshes another batch, begun before it, is
        /// making (MeshShare): it is made once that one is too, and ending it ends that one, so
        /// no renderer is hung with a mesh not yet whole.
        /// </summary>
        public void Await(MeshBatch other)
        {
            if (other != this && !other._ended && !_awaited.Contains(other))
            {
                _awaited.Add(other);
            }
        }

        /// <summary>
        /// Begins making every mesh added, its first slice written on as many workers as are free
        /// while the main thread goes on with other work. Stepped a frame at a time (Step) till
        /// made and then ended (End), or let go, unended, with the scene it was begun in (LetGo).
        /// </summary>
        public void Begin()
        {
            if (_begun || _ended)
            {
                return;
            }

            _begun = true;
            if (_planned.Count == 0)
            {
                return;
            }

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
            WriteNext();
        }

        /// <summary>Whether every mesh of it is made, and every mesh of each batch it awaits: ended, it waits on nothing.</summary>
        public bool Made => _ended || (_begun && _writing == null && _next == _planned.Count && _awaited.TrueForAll(other => other.Made));

        /// <summary>
        /// A frame's making, the main thread's: the slice being written, once it is, made — its
        /// meshes handed their numbers in one call and put on the card — and the next begun
        /// being written. Whether all are made (Made).
        /// </summary>
        public bool Step()
        {
            if (!_ended && _writing != null && _writing.Writing.IsCompleted)
            {
                MakeWritten();
            }

            return Made;
        }

        /// <summary>
        /// Ends it: every slice not yet made made in turn, waiting on its workers as it must;
        /// then every batch it awaits ended too. Begun first where it was not. The main thread's.
        /// </summary>
        public void End()
        {
            if (!_ended)
            {
                Begin();
                while (_writing != null)
                {
                    MakeWritten();
                }

                _ended = true;
                Begun.Remove(this);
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
        /// The next slice of its meshes begun being written on workers, into mesh data made here
        /// with all its room (Room) — the main thread's, as the engine makes it there only, and
        /// takes back what a worker made room for never —: as many meshes as its slice's bytes
        /// hold, and at least one. None where all are taken.
        /// </summary>
        private void WriteNext()
        {
            _writing = null;
            if (_next == _planned.Count)
            {
                return;
            }

            int from = _next;
            int to = from + 1;
            long bytes = Bytes(_planned[from]);
            while (to < _planned.Count)
            {
                long more = Bytes(_planned[to]);
                if (bytes + more > _sliceBytes)
                {
                    break;
                }

                bytes += more;
                to++;
            }

            _next = to;
            Mesh.MeshDataArray data = Mesh.AllocateWritableMeshData(to - from);
            List<Planned> planned = _planned;
            for (int at = from; at < to; at++)
            {
                Room(planned[at], data[at - from]);
            }

            _writing = new Slice
            {
                From = from,
                To = to,
                Data = data,
                Writing = Task.Run(() => Parallel.For(from, to, at => Write(planned[at], data[at - from]))),
            };
        }

        /// <summary>
        /// The slice being written made, waiting on its workers as it must: its numbers handed to
        /// its meshes in one call and their bounds set, each put on the card where it is to be;
        /// then the next slice begun.
        /// </summary>
        private void MakeWritten()
        {
            Slice slice = _writing!;
            try
            {
                slice.Writing.GetAwaiter().GetResult();
            }
            catch
            {
                Abandon();
                throw;
            }

            List<Mesh> meshes = new List<Mesh>(slice.To - slice.From);
            for (int at = slice.From; at < slice.To; at++)
            {
                meshes.Add(_planned[at].Mesh);
            }

            Mesh.ApplyAndDisposeWritableMeshData(slice.Data, meshes, Given);
            for (int at = slice.From; at < slice.To; at++)
            {
                Planned planned = _planned[at];
                planned.Mesh.bounds = planned.Bounds;
                Unmade.Remove(planned.Mesh);
                if (_onCard)
                {
                    planned.Mesh.UploadMeshData(true);
                }
            }

            WriteNext();
        }

        /// <summary>Let go unended: the slice being written waited out and its mesh data, which nothing else lets go, let go.</summary>
        private void Abandon()
        {
            _ended = true;
            Begun.Remove(this);
            foreach (Planned planned in _planned)
            {
                Unmade.Remove(planned.Mesh);
            }

            Slice? slice = _writing;
            _writing = null;
            if (slice != null)
            {
                try
                {
                    slice.Writing.Wait();
                }
                catch (AggregateException)
                {
                    // Let go all the same: nothing will read what it wrote.
                }

                slice.Data.Dispose();
            }

            _planned.Clear();
        }

        /// <summary>What was begun in a scene and not ended let go with it — her load left part way, its making never stepped again.</summary>
        private static void LetGo(Scene scene)
        {
            for (int at = Begun.Count - 1; at >= 0; at--)
            {
                if (at < Begun.Count && Begun[at]._scene == scene)
                {
                    Begun[at].Abandon();
                }
            }
        }

        /// <summary>The bytes a mesh's corners and indices take in its mesh data.</summary>
        private static long Bytes(Planned planned)
        {
            long corners = planned.Corners;
            return corners * CornerBytes + planned.Indices * (long)(corners > Narrow ? sizeof(int) : sizeof(ushort));
        }

        /// <summary>
        /// A mesh's mesh data given all the room its numbers take, as the simple calls lay them
        /// out — its corners in one stream, its indices 16-bit up to Narrow corners — and a place
        /// for each submesh: the main thread's, a worker writing them in (Write).
        /// </summary>
        private static void Room(Planned planned, Mesh.MeshData data)
        {
            int count = planned.Corners;
            data.SetVertexBufferParams(count, Stream);
            data.SetIndexBufferParams(planned.Indices, count > Narrow ? IndexFormat.UInt32 : IndexFormat.UInt16);
            data.subMeshCount = planned.SubMeshes;
        }

        /// <summary>
        /// A mesh's numbers written into the room made for them (Room), as the simple calls lay
        /// them out, and its ranges and bounds worked out: each bounds grown a corner at a time
        /// in the order the engine reads them — a submesh's in its triangles' order, the mesh's
        /// in its corners' —, so where two corners are as low, a zero and a zero of the other
        /// sign, the bounds keep the one it keeps.
        /// </summary>
        private static void Write(Planned planned, Mesh.MeshData data)
        {
            if (planned.Runs != null)
            {
                Write(planned.Runs, planned, data);
                return;
            }

            int[]? from = planned.From;
            List<Vector3> points = planned.Points;
            List<Vector3> normals = planned.Normals;
            List<Vector4> tangents = planned.Tangents;
            List<Vector2> places = planned.Places;
            int count = from != null ? from.Length : points.Count;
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
            bool wide = count > Narrow;
            NativeArray<int> broad = wide ? data.GetIndexData<int>() : default;
            NativeArray<ushort> narrow = wide ? default : data.GetIndexData<ushort>();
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

        /// <summary>
        /// A mesh of runs written as Write writes one of lists (Write): its runs' corners one after
        /// another, and each submesh's triangles run by run, each numbered past the corners of the
        /// runs before it — the numbers, ranges and bounds of the one list the runs would make.
        /// </summary>
        private static void Write(IReadOnlyList<Run> runs, Planned planned, Mesh.MeshData data)
        {
            NativeArray<Corner> corners = data.GetVertexData<Corner>();
            Vector3 low = Vector3.positiveInfinity;
            Vector3 high = Vector3.negativeInfinity;
            int written = 0;
            foreach (Run run in runs)
            {
                List<Vector3> points = run.Points;
                List<Vector3> normals = run.Normals;
                List<Vector4> tangents = run.Tangents;
                List<Vector2> places = run.Places;
                for (int at = 0; at < points.Count; at++)
                {
                    Vector3 point = points[at];
                    corners[written++] = new Corner { Point = point, Normal = normals[at], Tangent = tangents[at], Place = places[at] };
                    low = Vector3.Min(low, point);
                    high = Vector3.Max(high, point);
                }
            }

            planned.Bounds = written > 0 ? Box(low, high) : default;
            bool wide = written > Narrow;
            NativeArray<int> broad = wide ? data.GetIndexData<int>() : default;
            NativeArray<ushort> narrow = wide ? default : data.GetIndexData<ushort>();
            int start = 0;
            for (int sub = 0; sub < planned.SubMeshes; sub++)
            {
                Vector3 least = Vector3.positiveInfinity;
                Vector3 most = Vector3.negativeInfinity;
                int first = int.MaxValue;
                int last = int.MinValue;
                int count = 0;
                int past = 0;
                foreach (Run run in runs)
                {
                    List<int> triangles = run.Subs[sub];
                    List<Vector3> points = run.Points;
                    for (int at = 0; at < triangles.Count; at++)
                    {
                        int own = triangles[at];
                        int index = past + own;
                        if (wide)
                        {
                            broad[start + count] = index;
                        }
                        else
                        {
                            narrow[start + count] = (ushort)index;
                        }

                        count++;
                        Vector3 point = points[own];
                        least = Vector3.Min(least, point);
                        most = Vector3.Max(most, point);
                        first = Math.Min(first, index);
                        last = Math.Max(last, index);
                    }

                    past += points.Count;
                }

                SubMeshDescriptor said = new SubMeshDescriptor(start, count, MeshTopology.Triangles);
                if (count > 0)
                {
                    said.firstVertex = first;
                    said.vertexCount = last - first + 1;
                    said.bounds = Box(least, most);
                }

                data.SetSubMesh(sub, said, Given);
                start += count;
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
