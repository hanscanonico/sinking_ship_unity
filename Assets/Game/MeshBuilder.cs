using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// Flat-shaded quads gathered into one mesh, a submesh per paint. Every face is given the
    /// way it looks, so its winding is worked out here and never by the caller: the mirror
    /// between the sim's axes and Unity's (Axes) cannot turn a face inside out.
    /// </summary>
    public sealed class MeshBuilder
    {
        /// <summary>How far in front of a face its copy in Inside stands.</summary>
        public const float Proud = 0.004f;

        /// <summary>How far in front of a face the point Indoors is asked about lies.</summary>
        public const float Probe = 0.05f;

        /// <summary>
        /// Whether a point is indoors, and the builder that takes a copy of every face looking
        /// at such a point (the sea's excluder); neither for a builder that keeps none.
        /// </summary>
        public Func<Vector3, bool>? Indoors;
        public MeshBuilder? Inside;

        /// <summary>While set, no face is copied to Inside whatever it looks at: her shell's outside.</summary>
        public bool Outdoors;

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

            int first = _points.Count;
            _points.Add(a);
            _points.Add(b);
            _points.Add(c);
            _points.Add(d);
            for (int corner = 0; corner < 4; corner++)
            {
                _normals.Add(normal);
            }

            List<int> into = _triangles[paint];
            into.Add(first);
            into.Add(first + 1);
            into.Add(first + 2);
            into.Add(first);
            into.Add(first + 2);
            into.Add(first + 3);
            if (Inside != null && Indoors != null && !Outdoors)
            {
                Vector3 centre = (a + b + c + d) * 0.25f;
                if (Indoors(centre + (normal * Probe)))
                {
                    Vector3 lift = normal * Proud;
                    Inside.Quad(0, a + lift, b + lift, c + lift, d + lift, normal);
                }
            }
        }

        /// <summary>A face seen from both sides, each in its own paint.</summary>
        public void Sheet(int front, int back, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            Quad(front, a, b, c, d, facing);
            bool outdoors = Outdoors;
            Outdoors = false;
            Quad(back, a, b, c, d, -facing);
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
            Face(topPaint, centre + up, right, forward, up);
            Face(paint, centre - up, right, forward, -up);
            Face(paint, centre + right, up, forward, right);
            Face(paint, centre - right, up, forward, -right);
            Face(paint, centre + forward, right, up, forward);
            Face(paint, centre - forward, right, up, -forward);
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

        /// <summary>An upright cylinder, its sides smooth and its top closed.</summary>
        public void Cylinder(int paint, Vector3 foot, float radius, float height, int sides)
        {
            Vector3 rise = Vector3.up * height;
            int first = _points.Count;
            for (int step = 0; step <= sides; step++)
            {
                float angle = step * Mathf.PI * 2f / sides;
                Vector3 out_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                _points.Add(foot + (out_ * radius));
                _points.Add(foot + (out_ * radius) + rise);
                _normals.Add(out_);
                _normals.Add(out_);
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
                Quad(paint, foot + rise, a, b, foot + rise, Vector3.up);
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

        private void Face(int paint, Vector3 centre, Vector3 across, Vector3 along, Vector3 facing)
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
