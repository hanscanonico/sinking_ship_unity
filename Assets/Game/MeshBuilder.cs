using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// Faces gathered into one mesh, a submesh per paint. Every face is given the way it
    /// looks, so its winding is worked out here and never by the caller: the mirror between
    /// the sim's axes and Unity's (Axes) cannot turn a face inside out. Every corner carries
    /// where it is on its paint, in metres — a flat face laid out along the two of her axes it
    /// lies nearest, so a plank or a plate is its real size wherever it is drawn and a deck's
    /// planks run fore and aft — and the tangent that goes with it.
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

        /// <summary>
        /// The paint a face sorted into Indoor takes, by the point it looks at, the way it looks,
        /// the paint it was given and the height of its highest corner: a room's own floor,
        /// walls and deckhead, and a wall's dado under its rail. Null to keep it.
        /// </summary>
        public Func<Vector3, Vector3, int, float, int>? Coat;

        /// <summary>
        /// The height of the dado rail of the room a point looks into, NaN for none: a wall a
        /// rail crosses is cut along it, so each piece lies wholly under it or over it and the
        /// Coat paints it so. Null to cut no wall there.
        /// </summary>
        public Func<Vector3, float>? Dado;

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
        private readonly List<Vector2> _places = new List<Vector2>();
        private readonly List<Vector4> _tangents = new List<Vector4>();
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
            // A face brought in onto her shell follows it only at its corners: cut it small
            // enough that her shell is all but straight from one corner to the next.
            int across = 1;
            int along = 1;
            if (Fit != null)
            {
                across = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max((b - a).magnitude, (c - d).magnitude) / FitStep));
                along = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max((d - a).magnitude, (c - b).magnitude) / FitStep));
            }

            _columns.Clear();
            _rows.Clear();
            for (int column = 0; column <= across; column++)
            {
                _columns.Add((float)column / across);
            }

            for (int row = 0; row <= along; row++)
            {
                _rows.Add((float)row / along);
            }

            if (Dado != null && Mathf.Abs(facing.normalized.y) < DadoSlope)
            {
                CutAtDado(a, b, c, d, facing);
            }

            if (Fit == null && _columns.Count == 2 && _rows.Count == 2)
            {
                Flat(paint, a, b, c, d, facing);
                return;
            }

            // Each corner of the cut fitted once, though four pieces share it.
            int wide = _columns.Count;
            int high = _rows.Count;
            if (_grid.Length < wide * high)
            {
                _grid = new Vector3[wide * high];
            }

            for (int row = 0; row < high; row++)
            {
                float share = _rows[row];
                for (int column = 0; column < wide; column++)
                {
                    float left = _columns[column];
                    Vector3 corner = Vector3.Lerp(Vector3.Lerp(a, b, left), Vector3.Lerp(d, c, left), share);
                    _grid[(row * wide) + column] = Fit != null ? Fit(corner) : corner;
                }
            }

            for (int row = 0; row < high - 1; row++)
            {
                for (int column = 0; column < wide - 1; column++)
                {
                    int at = (row * wide) + column;
                    Flat(paint, _grid[at], _grid[at + 1], _grid[at + wide + 1], _grid[at + wide], facing);
                }
            }
        }

        /// <summary>A wall no steeper off the upright than this is cut at its room's dado rail.</summary>
        public const float DadoSlope = 0.3f;

        /// <summary>How near a corner's height a rail is no cut, in metres.</summary>
        private const float DadoSliver = 0.01f;

        /// <summary>The cuts of the face Quad is drawing, as shares of the way from a to b and from a to d.</summary>
        private readonly List<float> _columns = new List<float>();
        private readonly List<float> _rows = new List<float>();

        /// <summary>A cut along the dado rail of the room a wall looks into, where the rail crosses it.</summary>
        private void CutAtDado(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            float line = Dado!(((a + b + c + d) * 0.25f) + (facing.normalized * Probe));
            if (float.IsNaN(line))
            {
                return;
            }

            // The rail runs along whichever pair of the face's edges is level.
            bool upward = Mathf.Abs((d - a).y) >= Mathf.Abs((b - a).y);
            Vector3 rise = upward ? d - a : b - a;
            if (Mathf.Abs(rise.y) < DadoSliver * 2f)
            {
                return;
            }

            float share = (line - a.y) / rise.y;
            float margin = DadoSliver / Mathf.Abs(rise.y);
            if (share <= margin || share >= 1f - margin)
            {
                return;
            }

            List<float> cuts = upward ? _rows : _columns;
            int at = cuts.FindIndex(cut => cut > share);
            if (Mathf.Abs(cuts[at] - share) < margin || Mathf.Abs(cuts[at - 1] - share) < margin)
            {
                // A cut already all but on the rail: moved onto it.
                int near = Mathf.Abs(cuts[at] - share) < Mathf.Abs(cuts[at - 1] - share) ? at : at - 1;
                if (near != 0 && near != cuts.Count - 1)
                {
                    cuts[near] = share;
                    return;
                }
            }

            cuts.Insert(at, share);
        }

        /// <summary>The fitted corners of the face Quad is cutting, row by row: kept between faces.</summary>
        private Vector3[] _grid = new Vector3[64];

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

            float top = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y));
            Sorted((a + b + c + d) * 0.25f, normal, top, ref paint, out MeshBuilder into, out MeshBuilder? copy);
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

            Sorted((a + b + c) / 3f, normal, Mathf.Max(Mathf.Max(a.y, b.y), c.y), ref paint, out MeshBuilder into, out MeshBuilder? copy);
            into.Add(paint, normal, a, b, c);
            Vector3 lift = normal * Proud;
            copy?.Add(0, normal, a + lift, b + lift, c + lift);
        }

        /// <summary>
        /// A triangle of a curved skin, seen from the side its corners' normals point to: each
        /// corner with its own normal and its own place on the paint, in metres.
        /// </summary>
        public void Curved(
            int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f)
            {
                return;
            }

            normal.Normalize();
            if (Vector3.Dot(normal, na + nb + nc) < 0f)
            {
                normal = -normal;
                (b, c) = (c, b);
                (nb, nc) = (nc, nb);
                (ub, uc) = (uc, ub);
            }

            Sorted((a + b + c) / 3f, normal, Mathf.Max(Mathf.Max(a.y, b.y), c.y), ref paint, out MeshBuilder into, out MeshBuilder? copy);
            into.Add(paint, a, b, c, na, nb, nc, ua, ub, uc);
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

        /// <summary>
        /// A round bar from one point to another, its sides smooth and its ends open: a rail, a
        /// stanchion, a rung. Sorted indoors or out by its middle, a copy of it a little wider
        /// going to Excluder with it.
        /// </summary>
        public void Rod(int paint, Vector3 from, Vector3 to, float thickness, int sides = 8)
        {
            Vector3 along = to - from;
            float length = along.magnitude;
            if (length < 1e-5f)
            {
                return;
            }

            along /= length;
            Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.99f ? Vector3.right : Vector3.up).normalized;
            Vector3 over = Vector3.Cross(along, side);
            float radius = thickness * 0.5f;
            Sorted((from + to) * 0.5f, side, Mathf.Max(from.y, to.y), ref paint, out MeshBuilder into, out MeshBuilder? copy);
            into.Tube(paint, from, to, along, side, over, radius, sides);
            copy?.Tube(0, from, to, along, side, over, radius + Proud, sides);
        }

        private void Tube(int paint, Vector3 from, Vector3 to, Vector3 along, Vector3 side, Vector3 over, float radius, int sides)
        {
            float length = (to - from).magnitude;
            int first = _points.Count;
            for (int step = 0; step <= sides; step++)
            {
                float angle = step * Mathf.PI * 2f / sides;
                Vector3 outward = (side * Mathf.Cos(angle)) + (over * Mathf.Sin(angle));
                Vector4 lengthwise = new Vector4(along.x, along.y, along.z, -1f);
                _points.Add(from + (outward * radius));
                _points.Add(to + (outward * radius));
                _normals.Add(outward);
                _normals.Add(outward);
                _places.Add(new Vector2(0f, angle * radius));
                _places.Add(new Vector2(length, angle * radius));
                _tangents.Add(lengthwise);
                _tangents.Add(lengthwise);
            }

            List<int> triangles = _triangles[paint];
            for (int step = 0; step < sides; step++)
            {
                int at = first + (step * 2);
                triangles.Add(at);
                triangles.Add(at + 3);
                triangles.Add(at + 1);
                triangles.Add(at);
                triangles.Add(at + 2);
                triangles.Add(at + 3);
            }
        }

        /// <summary>
        /// An upright cylinder, its sides smooth and its top closed unless it is open: always
        /// this builder's own. Its paint runs round it, a metre to a metre.
        /// </summary>
        public void Cylinder(int paint, Vector3 foot, float radius, float height, int sides, bool open = false)
        {
            Vector3 rise = Vector3.up * height;
            int first = _points.Count;
            for (int step = 0; step <= sides; step++)
            {
                float angle = step * Mathf.PI * 2f / sides;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector4 round = new Vector4(-outward.z, 0f, outward.x, -1f);
                _points.Add(foot + (outward * radius));
                _points.Add(foot + (outward * radius) + rise);
                _normals.Add(outward);
                _normals.Add(outward);
                _places.Add(new Vector2(angle * radius, foot.y));
                _places.Add(new Vector2(angle * radius, foot.y + height));
                _tangents.Add(round);
                _tangents.Add(round);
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

            for (int step = 0; step < sides && !open; step++)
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
            mesh.SetUVs(0, _places);
            mesh.SetTangents(_tangents);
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
            _places.Clear();
            _tangents.Clear();
            foreach (List<int> triangles in _triangles)
            {
                triangles.Clear();
            }
        }

        /// <summary>
        /// The builder a face at a centre with a normal, its highest corner at a height, is
        /// painted into, the one a copy of it goes to, if any, and the paint it takes there.
        /// </summary>
        private void Sorted(Vector3 centre, Vector3 normal, float top, ref int paint, out MeshBuilder into, out MeshBuilder? copy)
        {
            into = this;
            copy = null;
            Vector3 probe = centre + (normal * Probe);
            if (Indoors != null && !Outdoors && Indoors(probe))
            {
                into = Indoor ?? this;
                copy = Excluder;
                if (Coat != null)
                {
                    paint = Coat(probe, normal, paint, top);
                }
            }
        }

        /// <summary>
        /// Three corners of a flat face, already wound to be seen from the side their normal
        /// points to, laid out on their paint along the two axes the face lies nearest: a
        /// floor's along her and across her, a wall's along it and up.
        /// </summary>
        private void Add(int paint, Vector3 normal, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 along = Vector3.forward;
            Vector3 up = Vector3.up;
            float x = Mathf.Abs(normal.x);
            float y = Mathf.Abs(normal.y);
            float z = Mathf.Abs(normal.z);
            if (y >= x && y >= z)
            {
                up = Vector3.right;
            }
            else if (z > x)
            {
                along = Vector3.right;
            }

            Add(
                paint,
                a,
                b,
                c,
                normal,
                normal,
                normal,
                new Vector2(Vector3.Dot(a, along), Vector3.Dot(a, up)),
                new Vector2(Vector3.Dot(b, along), Vector3.Dot(b, up)),
                new Vector2(Vector3.Dot(c, along), Vector3.Dot(c, up)));
        }

        /// <summary>Three corners as they are: each its normal and its place, the tangent worked out from the places.</summary>
        private void Add(
            int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            Vector3 one = b - a;
            Vector3 other = c - a;
            Vector2 placeOne = ub - ua;
            Vector2 placeOther = uc - ua;
            float area = (placeOne.x * placeOther.y) - (placeOther.x * placeOne.y);
            Vector3 alongU = Vector3.forward;
            Vector3 alongV = Vector3.up;
            if (Mathf.Abs(area) > 1e-12f)
            {
                alongU = ((one * placeOther.y) - (other * placeOne.y)) / area;
                alongV = ((other * placeOne.x) - (one * placeOther.x)) / area;
            }

            int first = _points.Count;
            _points.Add(a);
            _points.Add(b);
            _points.Add(c);
            _normals.Add(na);
            _normals.Add(nb);
            _normals.Add(nc);
            _places.Add(ua);
            _places.Add(ub);
            _places.Add(uc);
            _tangents.Add(Tangent(na, alongU, alongV));
            _tangents.Add(Tangent(nb, alongU, alongV));
            _tangents.Add(Tangent(nc, alongU, alongV));
            List<int> into = _triangles[paint];
            into.Add(first);
            into.Add(first + 1);
            into.Add(first + 2);
        }

        /// <summary>A corner's tangent: the way its paint runs, square to its normal, and which hand its other axis is on.</summary>
        private static Vector4 Tangent(Vector3 normal, Vector3 alongU, Vector3 alongV)
        {
            Vector3 tangent = alongU - (normal * Vector3.Dot(normal, alongU));
            if (tangent.sqrMagnitude < 1e-12f)
            {
                tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.99f ? Vector3.right : Vector3.up);
            }

            tangent.Normalize();
            float hand = Vector3.Dot(Vector3.Cross(normal, tangent), alongV) < 0f ? -1f : 1f;
            return new Vector4(tangent.x, tangent.y, tangent.z, hand);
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
