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
        /// <summary>
        /// How far in front of a face its copy in Excluder stands: not at all, its depth drawn a
        /// hair toward the eye instead (SeaExcluder.shader). Lifted 4 mm along each face's own
        /// normal, the copies of two faces meeting at an outside corner parted there, and the sea
        /// showed through the crack as cyan slivers down a door's jamb and along a dado rail (#226).
        /// </summary>
        public const float Proud = 0f;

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

        /// <summary>
        /// The paint of the rail a wall cut at its dado carries along the cut, by the point the
        /// wall looks at and the paint it was given; -1 for none. Null to draw no rail.
        /// </summary>
        public Func<Vector3, int, int>? DadoRail;

        /// <summary>While set, every face is this builder's own whatever it looks at: her shell's outside.</summary>
        public bool Outdoors;

        /// <summary>
        /// Where a corner is drawn, for a builder that keeps what it draws inside her shell: a
        /// deck's rectangle or a wall's box stands past her plating where she narrows, and its
        /// corners out there are brought in onto it. Null to draw every corner where it is given.
        /// </summary>
        public Func<Vector3, Vector3>? Fit;

        /// <summary>
        /// Where a face is cut besides its FitStep grid: given its corner and its two edges from
        /// it, it adds the shares of the way along each edge where it is cut (ShipDrawing.Seams:
        /// the outside faces of the walls of her houses). A piece that ran on past one, from a
        /// room out to the open air, was sorted all one way by its middle, and where that lay
        /// outside, the strip of it in the room was drawn in the sky's light (#236): white dashes
        /// along the foot of a deckhouse's wall, where a piece of her deck ran on under it, and a
        /// white slit floor to deckhead in a corner of her verandah café, where a piece of the
        /// wall across it ran on behind the next. Null to cut it on the grid alone.
        /// </summary>
        public Action<Vector3, Vector3, Vector3, List<float>, List<float>>? Seams;

        /// <summary>The nearest two cuts of a face stand, in metres: a seam nearer a cut than this is not cut again.</summary>
        public const float SeamNear = 0.01f;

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

            if (Seams != null)
            {
                Seams(a, b - a, d - a, _columns, _rows);
                Tidy(_columns, (b - a).magnitude);
                Tidy(_rows, (d - a).magnitude);
            }

            float rail = float.NaN;
            bool upward = false;
            if (Dado != null && Mathf.Abs(facing.normalized.y) < DadoSlope)
            {
                rail = CutAtDado(a, b, c, d, facing, out upward);
            }

            if (Fit == null && _columns.Count == 2 && _rows.Count == 2)
            {
                Flat(paint, a, b, c, d, facing);
            }
            else
            {
                Gridded(paint, a, b, c, d, facing);
            }

            // After the face: the rail is drawn in faces of its own, which cut afresh.
            if (!float.IsNaN(rail) && DadoRail != null)
            {
                RailAcross(paint, a, b, c, d, facing, rail, upward);
            }
        }

        /// <summary>A face's cuts along an edge so long, in order, none within SeamNear of the one before it or of the edge's far end.</summary>
        private static void Tidy(List<float> cuts, float length)
        {
            cuts.Sort();
            float near = SeamNear / Mathf.Max(length, SeamNear);
            for (int index = cuts.Count - 2; index >= 1; index--)
            {
                if (cuts[index] - cuts[index - 1] < near || cuts[cuts.Count - 1] - cuts[index] < near)
                {
                    cuts.RemoveAt(index);
                }
            }
        }

        /// <summary>The face Quad is drawing, in the pieces its cuts make, each corner fitted.</summary>
        private void Gridded(int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            // Each corner of the cut fitted once, though four pieces share it.
            int wide = _columns.Count;
            int high = _rows.Count;
            if (_grid.Length < wide * high)
            {
                _grid = new Vector3[wide * high];
            }

            if (_moved.Length < wide * high)
            {
                _moved = new bool[_grid.Length];
            }

            for (int row = 0; row < high; row++)
            {
                float share = _rows[row];
                for (int column = 0; column < wide; column++)
                {
                    float left = _columns[column];
                    Vector3 corner = Vector3.Lerp(Vector3.Lerp(a, b, left), Vector3.Lerp(d, c, left), share);
                    Vector3 fitted = Fit != null ? Fit(corner) : corner;
                    _grid[(row * wide) + column] = fitted;
                    _moved[(row * wide) + column] = fitted != corner;
                }
            }

            // A piece none of whose corners the fit moved lies in the face's own plane, and the
            // cut's lines run straight across the face: a block of such pieces side by side,
            // each sorted alike (the same builder, copy and paint), is one quad through the
            // block's outer corners, drawn once. Only the pieces along her shell, which the fit
            // bends, are drawn piece by piece: else a Titanic's every deck and wall was drawn in
            // half-metre squares, gigabytes of corners while she loaded (#298).
            _runs.Clear();
            for (int row = 0; row < high - 1; row++)
            {
                _cells.Clear();
                for (int column = 0; column < wide - 1; column++)
                {
                    int at = (row * wide) + column;
                    _cells.Add(Plain(at, wide, paint, facing, out Piece piece) ? piece : null);
                    if (_cells[column] == null)
                    {
                        Flat(paint, _grid[at], _grid[at + 1], _grid[at + wide + 1], _grid[at + wide], facing);
                    }
                }

                _row.Clear();
                for (int column = 0; column < wide - 1;)
                {
                    Piece? piece = _cells[column];
                    int end = column + 1;
                    while (piece != null && end < wide - 1 && piece.Value.Alike(_cells[end]))
                    {
                        end++;
                    }

                    if (piece != null)
                    {
                        _row.Add(new Run { From = column, To = end, Top = row, Piece = piece.Value });
                    }

                    column = end;
                }

                // A run of the row above carries on down where this row has the same run.
                for (int open = _runs.Count - 1; open >= 0; open--)
                {
                    Run run = _runs[open];
                    int same = Same(_row, run);
                    if (same >= 0)
                    {
                        _row.RemoveAt(same);
                    }
                    else
                    {
                        Merged(run, row, wide);
                        _runs.RemoveAt(open);
                    }
                }

                _runs.AddRange(_row);
            }

            foreach (Run run in _runs)
            {
                Merged(run, high - 1, wide);
            }

            _runs.Clear();
        }

        /// <summary>
        /// The first run of a row the same as a run of the row above it — the same columns, its
        /// pieces sorted alike —, or -1: walked by hand, where a lambda made a delegate and its
        /// closure for every run open on every row of every face, and Mono's collector takes one
        /// lock for every object made, which a Titanic's body's workers queued on (#312).
        /// </summary>
        private static int Same(List<Run> row, Run run)
        {
            for (int index = 0; index < row.Count; index++)
            {
                Run next = row[index];
                if (next.From == run.From && next.To == run.To && next.Piece.Alike(run.Piece))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>Which grid corners of the face Quad is cutting the fit moved: kept between faces.</summary>
        private bool[] _moved = new bool[64];

        /// <summary>The pieces of a row of the cut, each sorted (Piece) or null where it is drawn by itself.</summary>
        private readonly List<Piece?> _cells = new List<Piece?>();

        private readonly List<Run> _row = new List<Run>();
        private readonly List<Run> _runs = new List<Run>();

        /// <summary>How a piece of a cut face is drawn: into which builder, its copy, its paint, its normal and whether its corners are wound the other way.</summary>
        private struct Piece
        {
            public MeshBuilder Into;
            public MeshBuilder? Copy;
            public int Paint;
            public Vector3 Normal;
            public bool Swapped;

            public bool Alike(Piece? other)
            {
                return other != null && other.Value.Into == Into && other.Value.Copy == Copy && other.Value.Paint == Paint && other.Value.Swapped == Swapped;
            }
        }

        /// <summary>A block of a cut face's pieces drawn as one: its columns From to To, its rows from Top to the row it is closed on.</summary>
        private struct Run
        {
            public int From;
            public int To;
            public int Top;
            public Piece Piece;
        }

        /// <summary>
        /// Whether the piece of the cut at a grid corner lies in the face's plane, no corner of
        /// it fitted elsewhere, and how Flat would draw it.
        /// </summary>
        private bool Plain(int at, int wide, int paint, Vector3 facing, out Piece piece)
        {
            piece = default;
            if (_moved[at] || _moved[at + 1] || _moved[at + wide] || _moved[at + wide + 1])
            {
                return false;
            }

            Vector3 a = _grid[at];
            Vector3 b = _grid[at + 1];
            Vector3 c = _grid[at + wide + 1];
            Vector3 d = _grid[at + wide];
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f)
            {
                normal = Vector3.Cross(c - a, d - a);
            }

            if (normal.sqrMagnitude < 1e-12f)
            {
                return false;
            }

            normal.Normalize();
            piece.Swapped = Vector3.Dot(normal, facing) < 0f;
            if (piece.Swapped)
            {
                normal = -normal;
            }

            float top = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y));
            Sorted((a + b + c + d) * 0.25f, normal, top, ref paint, out piece.Into, out piece.Copy);
            piece.Paint = paint;
            piece.Normal = normal;
            return true;
        }

        /// <summary>A block of pieces drawn as one quad, from its top row down to the row before last.</summary>
        private void Merged(Run run, int last, int wide)
        {
            Vector3 a = _grid[(run.Top * wide) + run.From];
            Vector3 b = _grid[(run.Top * wide) + run.To];
            Vector3 c = _grid[(last * wide) + run.To];
            Vector3 d = _grid[(last * wide) + run.From];
            if (run.Piece.Swapped)
            {
                (b, d) = (d, b);
            }

            Piece piece = run.Piece;
            piece.Into.Square(piece.Paint, piece.Normal, a, b, c, d);
            Vector3 lift = piece.Normal * Proud;
            piece.Copy?.Square(0, piece.Normal, a + lift, b + lift, c + lift, d + lift);
        }

        /// <summary>A wall no steeper off the upright than this is cut at its room's dado rail.</summary>
        public const float DadoSlope = 0.3f;

        /// <summary>How near a corner's height a rail is no cut, in metres.</summary>
        private const float DadoSliver = 0.01f;

        /// <summary>The cuts of the face Quad is drawing, as shares of the way from a to b and from a to d.</summary>
        private readonly List<float> _columns = new List<float>();
        private readonly List<float> _rows = new List<float>();

        /// <summary>
        /// A cut along the dado rail of the room a wall looks into, where the rail crosses it:
        /// the share of the way from a to d (upward) or from a to b it lies at, NaN for none.
        /// </summary>
        private float CutAtDado(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, out bool upward)
        {
            // The rail runs along whichever pair of the face's edges is level.
            upward = Mathf.Abs((d - a).y) >= Mathf.Abs((b - a).y);
            float line = Dado!(((a + b + c + d) * 0.25f) + (facing.normalized * Probe));
            if (float.IsNaN(line))
            {
                return float.NaN;
            }

            Vector3 rise = upward ? d - a : b - a;
            if (Mathf.Abs(rise.y) < DadoSliver * 2f)
            {
                return float.NaN;
            }

            // Held to a float's precision as the field of the closure it was once kept in held it:
            // a runtime may keep a local's arithmetic finer (#312).
            float share = (float)((line - a.y) / rise.y);
            float margin = DadoSliver / Mathf.Abs(rise.y);
            if (share <= margin || share >= 1f - margin)
            {
                return float.NaN;
            }

            // The first cut past the rail, walked by hand: no delegate made for it (Same).
            List<float> cuts = upward ? _rows : _columns;
            int at = -1;
            for (int index = 0; index < cuts.Count; index++)
            {
                if (cuts[index] > share)
                {
                    at = index;
                    break;
                }
            }

            if (Mathf.Abs(cuts[at] - share) < margin || Mathf.Abs(cuts[at - 1] - share) < margin)
            {
                // A cut already all but on the rail: moved onto it.
                int near = Mathf.Abs(cuts[at] - share) < Mathf.Abs(cuts[at - 1] - share) ? at : at - 1;
                if (near != 0 && near != cuts.Count - 1)
                {
                    cuts[near] = share;
                    return share;
                }
            }

            cuts.Insert(at, share);
            return share;
        }

        /// <summary>
        /// The dado rail along the cut a share of the way up a wall Quad drew, where its room's
        /// lining has a rail (DadoRail) and the wall stands a wall's height over it — not a
        /// counter's side the rail happens to cross.
        /// </summary>
        private void RailAcross(int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, float share, bool upward)
        {
            float top = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y));
            float bottom = Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y));
            Vector3 from = upward ? Vector3.Lerp(a, d, share) : Vector3.Lerp(a, b, share);
            Vector3 to = upward ? Vector3.Lerp(b, c, share) : Vector3.Lerp(d, c, share);
            float line = (from.y + to.y) * 0.5f;
            if (top < line + RailWall || bottom > line - RailFloor)
            {
                return;
            }

            int rail = DadoRail!(((a + b + c + d) * 0.25f) + (facing.normalized * Probe), paint);
            if (rail >= 0)
            {
                Moulding(rail, from, to, facing, RailProfile, RailAnchor, true);
            }
        }

        /// <summary>A rail along a dado cut is drawn on a wall at least this high over it and this deep under it.</summary>
        public const float RailWall = 0.8f;
        public const float RailFloor = 0.5f;

        /// <summary>
        /// A dado rail's moulding, from the wall under the rail round to the wall over it, as
        /// (how far proud of the wall, how far over the rail's line): a square fillet under a
        /// rounded nose, chamfered back to the wall over it. 55 mm high, 22 mm proud.
        /// </summary>
        public static readonly Vector2[] RailProfile =
        {
            new Vector2(0f, -0.028f), new Vector2(0.016f, -0.028f), new Vector2(0.022f, -0.016f),
            new Vector2(0.022f, 0.006f), new Vector2(0.012f, 0.018f), new Vector2(0f, 0.027f),
        };

        private static readonly Vector2 RailAnchor = Vector2.zero;

        /// <summary>
        /// A moulding run along a wall from one point to another: its profile — points across it
        /// as (how far out of the wall, how far up it) — swept between them, each facet facing
        /// away from the anchor, a point of the profile on the wall; its ends closed, when
        /// capped, by a fan from the anchor. Never cut at a dado itself.
        /// </summary>
        public void Moulding(int paint, Vector3 from, Vector3 to, Vector3 outward, Vector2[] profile, Vector2 anchor, bool capped)
        {
            Vector3 along = to - from;
            if (along.sqrMagnitude < 1e-8f)
            {
                return;
            }

            along.Normalize();
            Vector3 outOf = (outward - (along * Vector3.Dot(outward, along))).normalized;
            Vector3 up = Vector3.Cross(outOf, along);
            if (up.y < 0f)
            {
                up = -up;
            }

            Func<Vector3, float>? dado = Dado;
            Func<Vector3, int, int>? rail = DadoRail;
            Dado = null;
            DadoRail = null;
            for (int point = 0; point + 1 < profile.Length; point++)
            {
                Vector2 one = profile[point];
                Vector2 other = profile[point + 1];
                Vector2 run = other - one;
                Vector2 normal = new Vector2(run.y, -run.x);
                if (Vector2.Dot(normal, ((one + other) * 0.5f) - anchor) < 0f)
                {
                    normal = -normal;
                }

                Vector3 near = (outOf * one.x) + (up * one.y);
                Vector3 far = (outOf * other.x) + (up * other.y);
                Quad(paint, from + near, to + near, to + far, from + far, (outOf * normal.x) + (up * normal.y));
            }

            for (int point = 0; capped && point + 1 < profile.Length; point++)
            {
                Vector3 root = (outOf * anchor.x) + (up * anchor.y);
                Vector3 near = (outOf * profile[point].x) + (up * profile[point].y);
                Vector3 far = (outOf * profile[point + 1].x) + (up * profile[point + 1].y);
                Triangle(paint, from + root, from + near, from + far, -along);
                Triangle(paint, to + root, to + near, to + far, along);
            }

            Dado = dado;
            DadoRail = rail;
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
            into.Square(paint, normal, a, b, c, d);
            Vector3 lift = normal * Proud;
            copy?.Square(0, normal, a + lift, b + lift, c + lift, d + lift);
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

            if (Dado != null && !Outdoors && Mathf.Abs(normal.y) < DadoSlope
                && CutCurved(paint, normal, a, b, c, na, nb, nc, ua, ub, uc))
            {
                return;
            }

            Sorted(Looking(a, b, c, normal), normal, Mathf.Max(Mathf.Max(a.y, b.y), c.y), ref paint, out MeshBuilder into, out MeshBuilder? copy);
            into.Add(paint, a, b, c, na, nb, nc, ua, ub, uc);
            Vector3 lift = normal * Proud;
            copy?.Add(0, normal, a + lift, b + lift, c + lift);
        }

        /// <summary>
        /// Where a triangle of a curved skin is sorted from: its middle, or, where that looks
        /// into none of her cells, toward its highest corner if that looks into one. Her shell
        /// is lofted from section to section, so between two its chord stands in from her
        /// curve and, at her bilge, up through a hold's floor fitted onto the curve: a sliver
        /// whose middle is under the floor and whose tip is in the hold, which drawn as her
        /// open plating stood as white darts on the floor (#171). Sorted from its tip, it takes
        /// the hold's floor.
        /// </summary>
        private Vector3 Looking(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            Vector3 middle = (a + b + c) / 3f;
            if (Indoors == null || Outdoors || Indoors(middle + (normal * Probe)))
            {
                return middle;
            }

            Vector3 highest = a.y >= b.y && a.y >= c.y ? a : (b.y >= c.y ? b : c);
            Vector3 toward = Vector3.Lerp(middle, highest, TipShare);
            return Indoors(toward + (normal * Probe)) ? toward : middle;
        }

        /// <summary>How far from a skin triangle's middle to its highest corner Looking probes, as a share.</summary>
        private const float TipShare = 0.8f;

        /// <summary>
        /// A triangle of a curved skin the dado rail of the room it looks into crosses — her
        /// shell where it is a lined room's wall —, in the pieces under the rail and over it,
        /// each its own corners' normals and places, and the rail along the cut. False, drawing
        /// nothing, where no rail crosses it.
        /// </summary>
        private bool CutCurved(
            int paint, Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            Vector3 probe = ((a + b + c) / 3f) + (normal * Probe);
            float line = Dado!(probe);
            if (float.IsNaN(line)
                || line <= Mathf.Min(a.y, Mathf.Min(b.y, c.y)) + DadoSliver
                || line >= Mathf.Max(a.y, Mathf.Max(b.y, c.y)) - DadoSliver)
            {
                return false;
            }

            // The corner alone on its side of the rail first, the order round kept.
            bool under = a.y < line;
            if ((b.y < line) == under)
            {
                (a, b, c) = (c, a, b);
                (na, nb, nc) = (nc, na, nb);
                (ua, ub, uc) = (uc, ua, ub);
            }
            else if ((c.y < line) == under)
            {
                (a, b, c) = (b, c, a);
                (na, nb, nc) = (nb, nc, na);
                (ua, ub, uc) = (ub, uc, ua);
            }

            float toB = (line - a.y) / (b.y - a.y);
            float toC = (line - a.y) / (c.y - a.y);
            Vector3 ab = Vector3.Lerp(a, b, toB);
            Vector3 ac = Vector3.Lerp(a, c, toC);
            Vector3 nab = Vector3.Lerp(na, nb, toB).normalized;
            Vector3 nac = Vector3.Lerp(na, nc, toC).normalized;
            Vector2 uab = Vector2.Lerp(ua, ub, toB);
            Vector2 uac = Vector2.Lerp(ua, uc, toC);
            Func<Vector3, float>? dado = Dado;
            Dado = null;
            Curved(paint, a, ab, ac, na, nab, nac, ua, uab, uac);
            Curved(paint, ab, b, c, nab, nb, nc, uab, ub, uc);
            Curved(paint, ab, c, ac, nab, nc, nac, uab, uc, uac);
            Dado = dado;
            int rail = DadoRail == null ? -1 : DadoRail(probe, paint);
            if (rail >= 0)
            {
                Moulding(rail, ab, ac, normal, RailProfile, RailAnchor, false);
            }

            return true;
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

        /// <summary>Adds what another builder of as many paints gathered, as it is: a part kept from an earlier frame.</summary>
        public void Append(MeshBuilder other)
        {
            int first = _points.Count;
            _points.AddRange(other._points);
            _normals.AddRange(other._normals);
            _places.AddRange(other._places);
            _tangents.AddRange(other._tangents);
            for (int paint = 0; paint < _triangles.Length && paint < other._triangles.Length; paint++)
            {
                List<int> into = _triangles[paint];
                foreach (int corner in other._triangles[paint])
                {
                    into.Add(first + corner);
                }
            }
        }

        /// <summary>Room made at once for what others hold, to be appended (Append): no list grown twice over on the way.</summary>
        public void Reserve(IReadOnlyList<MeshBuilder> others)
        {
            int points = _points.Count;
            int[] corners = new int[_triangles.Length];
            for (int paint = 0; paint < corners.Length; paint++)
            {
                corners[paint] = _triangles[paint].Count;
            }

            foreach (MeshBuilder other in others)
            {
                points += other._points.Count;
                for (int paint = 0; paint < corners.Length && paint < other._triangles.Length; paint++)
                {
                    corners[paint] += other._triangles[paint].Count;
                }
            }

            _points.Capacity = Math.Max(_points.Capacity, points);
            _normals.Capacity = Math.Max(_normals.Capacity, points);
            _places.Capacity = Math.Max(_places.Capacity, points);
            _tangents.Capacity = Math.Max(_tangents.Capacity, points);
            for (int paint = 0; paint < corners.Length; paint++)
            {
                _triangles[paint].Capacity = Math.Max(_triangles[paint].Capacity, corners[paint]);
            }
        }

        /// <summary>
        /// A digest of everything gathered — every corner's place, normal, place on its paint
        /// and tangent, and each paint's triangles — and how many corners and triangles: what a
        /// change made for speed leaves as it was (BodyworkTests).
        /// </summary>
        public string Digest()
        {
            ulong hash = 14695981039346656037UL;
            int triangles = 0;
            void Mix(int bits)
            {
                unchecked
                {
                    for (int shift = 0; shift < 32; shift += 8)
                    {
                        hash = (hash ^ (byte)(bits >> shift)) * 1099511628211UL;
                    }
                }
            }

            void Float(float value)
            {
                Mix(BitConverter.SingleToInt32Bits(value));
            }

            for (int at = 0; at < _points.Count; at++)
            {
                Float(_points[at].x);
                Float(_points[at].y);
                Float(_points[at].z);
                Float(_normals[at].x);
                Float(_normals[at].y);
                Float(_normals[at].z);
                Float(_places[at].x);
                Float(_places[at].y);
                Float(_tangents[at].x);
                Float(_tangents[at].y);
                Float(_tangents[at].z);
                Float(_tangents[at].w);
            }

            for (int paint = 0; paint < _triangles.Length; paint++)
            {
                Mix(paint);
                Mix(_triangles[paint].Count);
                foreach (int corner in _triangles[paint])
                {
                    Mix(corner);
                }

                triangles += _triangles[paint].Count / 3;
            }

            return _points.Count + " corners, " + triangles + " triangles, " + hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        }

        public Mesh ToMesh(string name)
        {
            Mesh mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            Into(mesh);
            return mesh;
        }

        /// <summary>
        /// What was gathered, cut into meshes of a stretch of her each — Along of her length
        /// (Unity's z) by Deck of her height —, every triangle in the stretch its middle lies in,
        /// each mesh with a submesh only for each paint it has and those paints' materials: so a
        /// camera or a light draws only the stretches it sees, where one mesh of the whole of
        /// her is drawn whole whatever of her is seen. The stretches are those worked out ahead
        /// (ChunkAhead) where they were for these and nothing was gathered since, else worked out
        /// here; the meshes are made at once (MeshBatch).
        /// </summary>
        public List<(Mesh Mesh, Material[] Materials)> ToChunks(string name, float along, float deck, Material[] paints)
        {
            MeshBatch meshes = new MeshBatch();
            List<(Mesh Mesh, Material[] Materials)> made = ToChunks(name, along, deck, paints, meshes);
            meshes.Make();
            return made;
        }

        /// <summary>The same meshes, added to a batch: whole once it is ended.</summary>
        public List<(Mesh Mesh, Material[] Materials)> ToChunks(string name, float along, float deck, Material[] paints, MeshBatch meshes)
        {
            Chunking chunking = _chunking != null && _chunking.Holds(this, along, deck) ? _chunking : Cut(along, deck);
            _chunking = null;
            List<(Mesh Mesh, Material[] Materials)> made = new List<(Mesh Mesh, Material[] Materials)>(chunking.Chunks.Count);
            foreach (Chunk chunk in chunking.Chunks)
            {
                Mesh mesh = new Mesh { name = name + " " + chunk.Along + " " + chunk.Up };
                Material[] materials = new Material[chunk.Paints.Count];
                for (int sub = 0; sub < materials.Length; sub++)
                {
                    materials[sub] = paints[Mathf.Min(chunk.Paints[sub], paints.Length - 1)];
                }

                meshes.Add(mesh, _points, _normals, _tangents, _places, chunk.From, chunk.Subs);
                made.Add((mesh, materials));
            }

            return made;
        }

        /// <summary>
        /// Works out ahead how ToChunks cuts what was gathered into stretches of this size — the
        /// stretch every triangle lies in, each stretch's corners and its triangles over them —,
        /// for ToChunks to take: arithmetic over what was gathered alone, touching no Unity
        /// object, so a worker does it as her piece is begun (MatchView.Make) and the main thread
        /// only makes the meshes. Gathering more after it, ToChunks works them out anew.
        /// </summary>
        public void ChunkAhead(float along, float deck)
        {
            _chunking = Cut(along, deck);
        }

        /// <summary>How ToChunks cuts what was gathered, worked out ahead, or null.</summary>
        private Chunking? _chunking;

        /// <summary>What was gathered cut into stretches of a size: each stretch's mesh, in their order.</summary>
        private sealed class Chunking
        {
            public readonly float Along;
            public readonly float Deck;
            public readonly List<Chunk> Chunks = new List<Chunk>();

            /// <summary>How many corners and indices were gathered when it was worked out.</summary>
            private readonly int _points;
            private readonly int _indices;

            public Chunking(MeshBuilder of, float along, float deck)
            {
                Along = along;
                Deck = deck;
                _points = of._points.Count;
                _indices = of.Indices();
            }

            /// <summary>Whether it cuts the builder as it now is into stretches of this size.</summary>
            public bool Holds(MeshBuilder of, float along, float deck)
            {
                return Along.Equals(along) && Deck.Equals(deck) && _points == of._points.Count && _indices == of.Indices();
            }
        }

        /// <summary>A stretch's mesh: where it lies, each of its corners' number in the builder, and each paint's triangles over them, the paints in order.</summary>
        private sealed class Chunk
        {
            public int Along;
            public int Up;
            public int[] From = Array.Empty<int>();
            public readonly List<int> Paints = new List<int>();
            public readonly List<List<int>> Subs = new List<List<int>>();
        }

        private int Indices()
        {
            int indices = 0;
            foreach (List<int> triangles in _triangles)
            {
                indices += triangles.Count;
            }

            return indices;
        }

        /// <summary>
        /// What was gathered cut into stretches of a size: every triangle into the stretch its
        /// middle lies in, the stretches in order of their place along her then up her; a
        /// stretch's corners in the order its triangles first use them, its paints' in turn and
        /// each paint's triangles in the order they were gathered, each corner once.
        /// </summary>
        private Chunking Cut(float along, float deck)
        {
            Chunking chunking = new Chunking(this, along, deck);
            int paints = _triangles.Length;

            // The stretch every triangle lies in, numbered as first met; then put in order.
            Dictionary<long, int> numbered = new Dictionary<long, int>();
            List<(int Along, int Up)> places = new List<(int Along, int Up)>();
            int[][] stretchOf = new int[paints][];
            for (int paint = 0; paint < paints; paint++)
            {
                List<int> triangles = _triangles[paint];
                int[] stretches = new int[triangles.Count / 3];
                for (int at = 0; at + 2 < triangles.Count; at += 3)
                {
                    Vector3 middle = (_points[triangles[at]] + _points[triangles[at + 1]] + _points[triangles[at + 2]]) / 3f;
                    int stretchAlong = Mathf.FloorToInt(middle.z / along);
                    int stretchUp = Mathf.FloorToInt(middle.y / deck);
                    long key = ((long)stretchAlong << 32) | (uint)stretchUp;
                    if (!numbered.TryGetValue(key, out int stretch))
                    {
                        stretch = places.Count;
                        numbered[key] = stretch;
                        places.Add((stretchAlong, stretchUp));
                    }

                    stretches[at / 3] = stretch;
                }

                stretchOf[paint] = stretches;
            }

            int[] order = new int[places.Count];
            for (int stretch = 0; stretch < order.Length; stretch++)
            {
                order[stretch] = stretch;
            }

            Array.Sort(order, (one, other) => places[one].CompareTo(places[other]));
            int[] rank = new int[order.Length];
            for (int at = 0; at < order.Length; at++)
            {
                rank[order[at]] = at;
            }

            // Each stretch's triangles, paint by paint, in the order gathered: their starts laid
            // out stretch after stretch, each stretch's paints in turn.
            int[] counts = new int[(order.Length * paints) + 1];
            for (int paint = 0; paint < paints; paint++)
            {
                foreach (int stretch in stretchOf[paint])
                {
                    counts[(rank[stretch] * paints) + paint + 1]++;
                }
            }

            for (int at = 1; at < counts.Length; at++)
            {
                counts[at] += counts[at - 1];
            }

            int[] starts = new int[counts[counts.Length - 1]];
            int[] next = new int[counts.Length - 1];
            Array.Copy(counts, next, next.Length);
            for (int paint = 0; paint < paints; paint++)
            {
                int[] stretches = stretchOf[paint];
                for (int triangle = 0; triangle < stretches.Length; triangle++)
                {
                    starts[next[(rank[stretches[triangle]] * paints) + paint]++] = triangle * 3;
                }
            }

            // Each stretch's corners, each once, in the order its triangles first use them: what
            // each of hers is in the stretch, none till it is met, and none again after.
            int[] remap = new int[_points.Count];
            Array.Fill(remap, -1);
            List<int> from = new List<int>();
            for (int at = 0; at < order.Length; at++)
            {
                from.Clear();
                Chunk chunk = new Chunk { Along = places[order[at]].Along, Up = places[order[at]].Up };
                for (int paint = 0; paint < paints; paint++)
                {
                    int first = counts[(at * paints) + paint];
                    int end = counts[(at * paints) + paint + 1];
                    if (first == end)
                    {
                        continue;
                    }

                    List<int> triangles = _triangles[paint];
                    List<int> corners = new List<int>((end - first) * 3);
                    for (int start = first; start < end; start++)
                    {
                        for (int corner = 0; corner < 3; corner++)
                        {
                            int index = triangles[starts[start] + corner];
                            if (remap[index] < 0)
                            {
                                remap[index] = from.Count;
                                from.Add(index);
                            }

                            corners.Add(remap[index]);
                        }
                    }

                    chunk.Paints.Add(paint);
                    chunk.Subs.Add(corners);
                }

                chunk.From = from.ToArray();
                foreach (int index in chunk.From)
                {
                    remap[index] = -1;
                }

                chunking.Chunks.Add(chunk);
            }

            return chunking;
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
            _chunking = null;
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

        /// <summary>
        /// A flat quad, already wound, as Add lays out a triangle: its two triangles share the
        /// corners on their diagonal, four corners where two triangles apart took six — a
        /// third of a flat face's corners, kept while she loads and on the card (#298).
        /// </summary>
        private void Square(int paint, Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int first = _points.Count;
            Add(paint, normal, a, b, c);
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

            _points.Add(d);
            _normals.Add(normal);
            _places.Add(new Vector2(Vector3.Dot(d, along), Vector3.Dot(d, up)));
            _tangents.Add(_tangents[first]);
            List<int> into = _triangles[paint];
            into.Add(first);
            into.Add(first + 2);
            into.Add(first + 3);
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
