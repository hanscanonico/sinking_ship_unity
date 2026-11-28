using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// Flat-shaded faces gathered into one mesh, a submesh per paint. Every face is given the
    /// way it looks, so its winding is worked out here and never by the caller: the mirror
    /// between the sim's axes and Unity's (Axes) cannot turn a face inside out.
    /// </summary>
    public sealed class MeshBuilder
    {
        /// <summary>How far in front of a face its copy in Excluder stands.</summary>
        public const float Proud = 0.004f;

        /// <summary>How far in front of a face the point Indoors is asked about lies.</summary>
        public const float Probe = 0.05f;

        /// <summary>The longest edge of a piece a face is cut in where its corners are fitted (Fit).</summary>
        public const float FitStep = 0.5f;

        /// <summary>
        /// Whether a point is indoors — in one of her cells —, for a builder that sorts its
        /// faces by it: a face looking at such a point is painted into Indoor in place of this
        /// builder, and a copy of it, a little proud of it, goes to Excluder: what the sea is
        /// not drawn over.
        /// </summary>
        public Func<Vector3, bool>? Indoors;
        public MeshBuilder? Indoor;
        public MeshBuilder? Excluder;

        /// <summary>While set, every face is this builder's own whatever it looks at: her shell's outside.</summary>
        public bool Outdoors;

        /// <summary>
        /// Where a corner is drawn, for a builder that keeps what it draws inside her shell: a
        /// deck's rectangle or a wall's box stands past her plating where she narrows, and its
        /// corners out there are brought in onto it. Null to draw every corner where it is given.
        /// </summary>
        public Func<Vector3, Vector3>? Fit;

        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<int>[] _triangles;

        public MeshBuilder(int paints)
        {
            _triangles = new List<int>[paints];
            for (int paint = 0; paint < paints; paint++)
            {
                _triangles[paint] = new List<int>();
            }
        }

        /// <summary>A flat face through four corners in order round it, seen from the side facing points to.</summary>
        public void Quad(int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            if (Fit == null)
            {
                Flat(paint, a, b, c, d, facing);
                return;
            }

            // A face brought in onto her shell follows it only at its corners: cut it small
            // enough that her shell is all but straight from one corner to the next.
            int across = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max((b - a).magnitude, (c - d).magnitude) / FitStep));
            int along = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max((d - a).magnitude, (c - b).magnitude) / FitStep));
            for (int row = 0; row < along; row++)
            {
                float low = (float)row / along;
                float high = (float)(row + 1) / along;
                for (int column = 0; column < across; column++)
                {
                    float left = (float)column / across;
                    float right = (float)(column + 1) / across;
                    Flat(
                        paint,
                        Fit(Vector3.Lerp(Vector3.Lerp(a, b, left), Vector3.Lerp(d, c, left), low)),
                        Fit(Vector3.Lerp(Vector3.Lerp(a, b, right), Vector3.Lerp(d, c, right), low)),
                        Fit(Vector3.Lerp(Vector3.Lerp(a, b, right), Vector3.Lerp(d, c, right), high)),
                        Fit(Vector3.Lerp(Vector3.Lerp(a, b, left), Vector3.Lerp(d, c, left), high)),
                        facing);
                }
            }
        }

        /// <summary>A quad's corners as they are drawn, wound to be seen from the side facing points to.</summary>
        private void Flat(int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f)
            {
                normal = Vector3.Cross(c - a, d - a);
            }

            if (normal.sqrMagnitude < 1e-12f)
            {
                return;
            }

            normal.Normalize();
            if (Vector3.Dot(normal, facing) < 0f)
            {
                normal = -normal;
                Vector3 swap = b;
                b = d;
                d = swap;
            }

            Sorted((a + b + c + d) * 0.25f, normal, out MeshBuilder into, out MeshBuilder? copy);
            into.Add(paint, normal, a, b, c);
            into.Add(paint, normal, a, c, d);
            Vector3 lift = normal * Proud;
            copy?.Add(0, normal, a + lift, b + lift, c + lift);
            copy?.Add(0, normal, a + lift, c + lift, d + lift);
        }

        /// <summary>A triangle, seen from the side facing points to.</summary>
        public void Triangle(int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f)
            {
                return;
            }

            normal.Normalize();
            if (Vector3.Dot(normal, facing) < 0f)
            {
                normal = -normal;
                Vector3 swap = b;
                b = c;
                c = swap;
            }

            Sorted((a + b + c) / 3f, normal, out MeshBuilder into, out MeshBuilder? copy);
            into.Add(paint, normal, a, b, c);
            Vector3 lift = normal * Proud;
            copy?.Add(0, normal, a + lift, b + lift, c + lift);
        }

        /// <summary>A quad seen from both sides, each in its own paint.</summary>
        public void Sheet(int front, int back, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            Quad(front, a, b, c, d, facing);
            bool outdoors = Outdoors;
            Outdoors = false;
            Quad(back, a, b, c, d, -facing);
            Outdoors = outdoors;
        }

        /// <summary>A triangle seen from both sides, each in its own paint.</summary>
        public void Sheet(int front, int back, Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            Triangle(front, a, b, c, facing);
            bool outdoors = Outdoors;
            Outdoors = false;
            Triangle(back, a, b, c, -facing);
            Outdoors = outdoors;
        }

        /// <summary>A box square to the axes, its top in one paint and the rest in another.</summary>
        public void Box(int paint, int topPaint, Vector3 low, Vector3 high)
        {
            Vector3 centre = (low + high) * 0.5f;
            Vector3 half = (high - low) * 0.5f;
            Block(paint, topPaint, centre, Vector3.right * half.x, Vector3.up * half.y, Vector3.forward * half.z);
        }

        public void Box(int paint, Vector3 low, Vector3 high)
        {
            Box(paint, paint, low, high);
        }

        /// <summary>A box about a centre, given half its extent along each of its three edges.</summary>
        public void Block(int paint, int topPaint, Vector3 centre, Vector3 right, Vector3 up, Vector3 forward)
        {
            Side(topPaint, centre + up, right, forward, up);
            Side(paint, centre - up, right, forward, -up);
            Side(paint, centre + right, up, forward, right);
            Side(paint, centre - right, up, forward, -right);
            Side(paint, centre + forward, right, up, forward);
            Side(paint, centre - forward, right, up, -forward);
        }

        public void Block(int paint, Vector3 centre, Vector3 right, Vector3 up, Vector3 forward)
        {
            Block(paint, paint, centre, right, up, forward);
        }

        /// <summary>A bar of a square section from one point to another.</summary>
        public void Bar(int paint, Vector3 from, Vector3 to, float thickness)
        {
            Vector3 along = to - from;
            if (along.sqrMagnitude < 1e-10f)
            {
                return;
            }

            Vector3 side = Vector3.Cross(along, Mathf.Abs(along.normalized.y) > 0.99f ? Vector3.right : Vector3.up).normalized;
            Vector3 over = Vector3.Cross(along, side).normalized;
            float half = thickness * 0.5f;
            Block(paint, (from + to) * 0.5f, side * half, over * half, along * 0.5f);
        }

        /// <summary>An upright cylinder, its sides smooth and its top closed: always this builder's own.</summary>
        public void Cylinder(int paint, Vector3 foot, float radius, float height, int sides)
        {
            Vector3 rise = Vector3.up * height;
            int first = _points.Count;
            for (int step = 0; step <= sides; step++)
            {
                float angle = step * Mathf.PI * 2f / sides;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                _points.Add(foot + (outward * radius));
                _points.Add(foot + (outward * radius) + rise);
                _normals.Add(outward);
                _normals.Add(outward);
            }

            List<int> into = _triangles[paint];
            for (int step = 0; step < sides; step++)
            {
                int at = first + (step * 2);
                into.Add(at);
                into.Add(at + 1);
                into.Add(at + 3);
                into.Add(at);
                into.Add(at + 3);
                into.Add(at + 2);
            }

            for (int step = 0; step < sides; step++)
            {
                float angle = step * Mathf.PI * 2f / sides;
                float next = (step + 1) * Mathf.PI * 2f / sides;
                Vector3 a = foot + rise + (new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
                Vector3 b = foot + rise + (new Vector3(Mathf.Cos(next), 0f, Mathf.Sin(next)) * radius);
                Vector3 normal = Vector3.Cross(a - (foot + rise), b - (foot + rise));
                if (normal.y < 0f)
                {
                    Add(paint, Vector3.up, foot + rise, b, a);
                }
                else
                {
                    Add(paint, Vector3.up, foot + rise, a, b);
                }
            }
        }

        public bool IsEmpty()
        {
            return _points.Count == 0;
        }

        public Mesh ToMesh(string name)
        {
            Mesh mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            Into(mesh);
            return mesh;
        }

        /// <summary>Fills a mesh kept from frame to frame with what was gathered.</summary>
        public void Into(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(_points);
            mesh.SetNormals(_normals);
            mesh.subMeshCount = _triangles.Length;
            for (int paint = 0; paint < _triangles.Length; paint++)
            {
                mesh.SetTriangles(_triangles[paint], paint, false);
            }

            mesh.RecalculateBounds();
        }

        public void Clear()
        {
            _points.Clear();
            _normals.Clear();
            foreach (List<int> triangles in _triangles)
            {
                triangles.Clear();
            }
        }

        /// <summary>The builder a face at a centre with a normal is painted into, and the one a copy of it goes to, if any.</summary>
        private void Sorted(Vector3 centre, Vector3 normal, out MeshBuilder into, out MeshBuilder? copy)
        {
            into = this;
            copy = null;
            if (Indoors != null && !Outdoors && Indoors(centre + (normal * Probe)))
            {
                into = Indoor ?? this;
                copy = Excluder;
            }
        }

        /// <summary>Three corners, already wound to be seen from the side their normal points to.</summary>
        private void Add(int paint, Vector3 normal, Vector3 a, Vector3 b, Vector3 c)
        {
            int first = _points.Count;
            _points.Add(a);
            _points.Add(b);
            _points.Add(c);
            _normals.Add(normal);
            _normals.Add(normal);
            _normals.Add(normal);
            List<int> into = _triangles[paint];
            into.Add(first);
            into.Add(first + 1);
            into.Add(first + 2);
        }

        private void Side(int paint, Vector3 centre, Vector3 across, Vector3 along, Vector3 facing)
        {
            Quad(
                paint,
                centre - across - along,
                centre + across - along,
                centre + across + along,
                centre - across + along,
                facing);
        }
    }
}
