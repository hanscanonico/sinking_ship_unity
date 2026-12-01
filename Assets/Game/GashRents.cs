using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// The rents the iceberg tore in her plating along the gash (the Godot game's BreachFx
    /// rents): each a dark hole, ragged along its top and bottom and pinched to nothing at its
    /// ends, ringed by a torn lip of bare steel, lying on a room's lining or on her hull from
    /// the strike on (GashPlanner's Rent cues). The lip and the sea behind the hole light
    /// themselves faintly, so a dark room still shows the wound. Each is a small mesh of its
    /// own in her ship space, made once as it is torn, under the piece of her it lies in.
    /// </summary>
    public sealed class GashRents
    {
        /// <summary>How many rents are drawn at once, at most.</summary>
        public const int Most = 24;

        /// <summary>The lip is this much bigger than the hole it rings, and the hole stands this far off it, in metres, so the lip never hides it.</summary>
        public const double Lip = 1.3;
        public const double Lift = 0.02;

        /// <summary>How many points round each of a rent's torn edges.</summary>
        public const int Tears = 30;

        /// <summary>The hole's dark sea and the lip's bare steel (the Godot game's), and how brightly each lights itself, in nits.</summary>
        public static readonly Color Hole = new Color(0.051f, 0.133f, 0.161f);
        public static readonly Color BareSteel = new Color(0.3f, 0.29f, 0.28f);
        public const float LipGlow = 0.08f;
        public const float HoleGlow = 0.8f;

        /// <summary>How smooth the sea behind the hole is: wet, catching the light of the room.</summary>
        public const float HoleSmoothness = 0.9f;

        private readonly Transform _holder;
        private readonly Material _lip;
        private readonly Material _hole;
        private readonly List<(MeshRenderer Drawn, double X)> _torn = new List<(MeshRenderer, double)>();
        private int _laid;

        /// <summary>The sea's excluder, a copy of each rent inside her drawn in it (null for none): the hole stands in front of her lining, and the HDRP ocean would be drawn through it.</summary>
        private readonly Material? _excluder;

        public GashRents(Transform ship, Material paint, Material? excluder = null)
        {
            _excluder = excluder;
            _holder = new GameObject("Rents").transform;
            _holder.SetParent(ship, false);
            _lip = Coat(paint, "rent lip", BareSteel, 0.6f, 0.45f, LipGlow, true);
            _hole = Coat(paint, "rent hole", Hole, 0f, HoleSmoothness, HoleGlow);
        }

        /// <summary>How many rents are torn in her.</summary>
        public int Count => Math.Min(_laid, Most);

        /// <summary>Where each rent lies along her, as torn, and what draws it.</summary>
        public IReadOnlyList<(MeshRenderer Drawn, double X)> Torn => _torn;

        /// <summary>Lays the rent a cue tells of in her plating, there from now on: the oldest goes once Most are torn.</summary>
        public void Lay(FxCue cue)
        {
            Mesh mesh = Shape(cue.Position, cue.End, cue.Radius, cue.Toward, cue.Inside);
            int index = _laid % Most;
            _laid++;
            MeshRenderer drawn;
            if (index >= _torn.Count)
            {
                GameObject made = new GameObject("Rent " + index);
                made.transform.SetParent(_holder, false);
                made.AddComponent<MeshFilter>();
                drawn = made.AddComponent<MeshRenderer>();
                drawn.sharedMaterials = new[] { _lip, _hole };
                drawn.shadowCastingMode = ShadowCastingMode.Off;
                _torn.Add((drawn, 0.0));
            }
            else
            {
                drawn = _torn[index].Drawn;
                UnityEngine.Object.Destroy(drawn.GetComponent<MeshFilter>().sharedMesh);
                drawn.transform.SetParent(_holder, false);
                drawn.gameObject.SetActive(true);
            }

            drawn.GetComponent<MeshFilter>().sharedMesh = mesh;
            drawn.renderingLayerMask = cue.Inside ? MatchView.Indoors : MatchView.OpenAir;
            if (_excluder != null)
            {
                // Inside her it is in the sea's excluder, as her lining is; on her hull the sea covers it once it is under.
                MeshRenderer twin = drawn.transform.childCount > 0 ? drawn.transform.GetChild(0).GetComponent<MeshRenderer>() : StructureView.Twin(drawn, _excluder);
                twin.GetComponent<MeshFilter>().sharedMesh = mesh;
                twin.sharedMaterials = new[] { _excluder, _excluder };
                twin.enabled = cue.Inside;
            }

            _torn[index] = (drawn, (cue.Position.X + cue.End.X) * 0.5);
        }

        /// <summary>Each rent under the piece of her it lies in, once she is in pieces.</summary>
        public void Hang(MatchView view)
        {
            foreach ((MeshRenderer drawn, double x) in _torn)
            {
                if (drawn.gameObject.activeSelf)
                {
                    view.Hang(drawn.transform, view.PieceAt(x));
                }
            }
        }

        /// <summary>Nothing torn: a replay sought back past the strike tears them again.</summary>
        public void Clear()
        {
            foreach ((MeshRenderer drawn, double _) in _torn)
            {
                drawn.transform.SetParent(_holder, false);
                drawn.gameObject.SetActive(false);
            }

            _laid = 0;
        }

        /// <summary>
        /// A rent from a to b in her ship space (the sim's axes), half as tall either side of
        /// them, facing toward: her torn plate (submesh 0) — its edges round the hole bent out
        /// toward where it faces in petals, each torn from the next, Plate thick, each lip
        /// curled over, and a row of rivets along the tear's foot, some sprung — and the dark
        /// sea behind it (submesh 1), with the sprung rivets' holes. A rent inside her is bent
        /// in, as the sea burst it; one on her hull only Outward as far. Every face is drawn
        /// both ways, so it shows from either side.
        /// </summary>
        public static Mesh Shape(Vec3 a, Vec3 b, double half, Vec3 toward, bool inside = true)
        {
            Vec3 along = b - a;
            Vec3 up = new Vec3(0.0, half * 2.0, 0.0);
            if (along.Cross(up).Dot(toward) < 0.0)
            {
                along = -along;
            }

            Vec3 facing = along.Cross(up).Normalized();
            Vec3 centre = (a + b) * 0.5;
            Plating torn = new Plating(centre, along, up, facing, along.Length(), half);
            double bent = inside ? 1.0 : Outward;

            // The petals of each edge, top and bottom: so many tears each, bent each its own.
            for (int edge = 0; edge < 2; edge++)
            {
                int from = 0;
                int petal = 0;
                while (from < Tears)
                {
                    int span = 2 + (int)(Hash((petal * 7) + (edge * 31)) * 3.0);
                    int to = Math.Min(Tears, from + span);
                    double bend = bent * (PetalLeast + ((PetalMost - PetalLeast) * Hash((petal * 13) + (edge * 17) + 5)));
                    double curl = bent * (CurlLeast + ((CurlMost - CurlLeast) * Hash((petal * 5) + (edge * 11) + 3)));
                    torn.Petal(from, to, edge == 1, bend, curl);
                    from = to;
                    petal++;
                }
            }

            torn.Rivets();
            torn.Hole();
            return torn.Made();
        }

        /// <summary>How far a petal stands out at its tip, at least and at most, as a share of the rent's height there; a rent on her hull, Outward of that.</summary>
        public const double PetalLeast = 0.12;
        public const double PetalMost = 0.32;
        public const double Outward = 0.3;

        /// <summary>How far each petal's lip curls over past its tip, at least and at most, in metres; how thick her plate is.</summary>
        public const double CurlLeast = 0.015;
        public const double CurlMost = 0.05;
        public const double Plate = 0.014;

        /// <summary>Her rivets along a tear's foot: how far apart, how far out from the torn edge, how big, how proud; about one in Sprung is sprung.</summary>
        public const double RivetSpan = 0.075;
        public const double RivetOut = 0.035;
        public const double RivetRadius = 0.011;
        public const double RivetHead = 0.008;
        public const int Sprung = 3;

        /// <summary>A number in [0, 1) from another, the same every time.</summary>
        private static double Hash(int index)
        {
            double x = Math.Sin((index * 12.9898) + 78.233) * 43758.5453;
            return x - Math.Floor(x);
        }

        /// <summary>A rent's mesh as it is built, from points in a rent a unit long and a unit tall and how far out of her side, in metres.</summary>
        private sealed class Plating
        {
            private readonly Vec3 _centre;
            private readonly Vec3 _along;
            private readonly Vec3 _up;
            private readonly Vec3 _facing;
            private readonly double _length;
            private readonly double _half;
            private readonly List<Vector3> _points = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int>[] _layers = { new List<int>(), new List<int>() };

            public Plating(Vec3 centre, Vec3 along, Vec3 up, Vec3 facing, double length, double half)
            {
                _centre = centre;
                _along = along;
                _up = up;
                _facing = facing;
                _length = Math.Max(length, 1e-6);
                _half = Math.Max(half, 1e-6);
            }

            /// <summary>A point of the rent: (along, up) in the unit rent, out of her side in metres.</summary>
            private Vector3 At(Vec2 place, double outward)
            {
                return Axes.Point(_centre + (_along * place.X) + (_up * place.Y) + (_facing * (Lift + outward)));
            }

            /// <summary>Its place on the paint, in metres.</summary>
            private Vector2 Uv(Vec2 place, double outward)
            {
                return new Vector2((float)(place.X * _length), (float)((place.Y * _half * 2.0) + outward));
            }

            /// <summary>
            /// A petal of torn plate from tear to tear along one edge: from its foot on her side
            /// (the lip's tear) out to its tip (the hole's), bent out a share of the rent's height
            /// there, its lip curled over so far; a skin each side, Plate apart, its curled edge
            /// and its torn ends closed.
            /// </summary>
            public void Petal(int from, int to, bool top, double bend, double curl)
            {
                int columns = to - from + 1;
                Vec2[,] place = new Vec2[columns, 4];
                double[,] outward = new double[columns, 4];
                for (int column = 0; column < columns; column++)
                {
                    int index = from + column;
                    (Vec2 footBottom, Vec2 footTop) = Tear(index, Lip);
                    (Vec2 tipBottom, Vec2 tipTop) = Tear(index, 1.0);
                    Vec2 foot = top ? footTop : footBottom;
                    Vec2 tip = top ? tipTop : tipBottom;
                    double tall = (tipTop.Y - tipBottom.Y) * _half * 2.0;
                    double out0 = bend * tall;
                    double pinch = Math.Sin(Math.PI * index / Tears);
                    place[column, 0] = foot;
                    outward[column, 0] = 0.0;
                    place[column, 1] = foot + ((tip - foot) * 0.5);
                    outward[column, 1] = out0 * 0.3;
                    place[column, 2] = tip;
                    outward[column, 2] = out0;

                    // The lip curled over its tip: back toward its foot, and further out.
                    double back = curl * pinch / (_half * 2.0);
                    place[column, 3] = new Vec2(tip.X, tip.Y + (top ? back : -back));
                    outward[column, 3] = out0 + (curl * pinch * 1.4);
                }

                for (int column = 0; column + 1 < columns; column++)
                {
                    for (int row = 0; row < 3; row++)
                    {
                        Quad(place[column, row], outward[column, row], place[column + 1, row], outward[column + 1, row],
                            place[column + 1, row + 1], outward[column + 1, row + 1], place[column, row + 1], outward[column, row + 1], true);
                    }

                    // The plate's edge along its curled lip.
                    Quad(place[column, 3], outward[column, 3], place[column + 1, 3], outward[column + 1, 3],
                        place[column + 1, 3], outward[column + 1, 3] - Plate, place[column, 3], outward[column, 3] - Plate, false);
                }

                // Its torn ends: the plate's thickness along each, from its foot to its lip.
                foreach (int column in new[] { 0, columns - 1 })
                {
                    for (int row = 0; row < 3; row++)
                    {
                        Quad(place[column, row], outward[column, row], place[column, row + 1], outward[column, row + 1],
                            place[column, row + 1], Math.Max(outward[column, row + 1] - Plate, 0.0), place[column, row], Math.Max(outward[column, row] - Plate, 0.0), false);
                    }
                }
            }

            /// <summary>A four-cornered face of her plate, both ways; with under, its plate's other skin too, Plate in.</summary>
            private void Quad(Vec2 a, double oa, Vec2 b, double ob, Vec2 c, double oc, Vec2 d, double od, bool under)
            {
                Face(0, a, oa, b, ob, c, oc);
                Face(0, a, oa, c, oc, d, od);
                if (under)
                {
                    double ua = Math.Max(oa - Plate, 0.0);
                    double ub = Math.Max(ob - Plate, 0.0);
                    double uc = Math.Max(oc - Plate, 0.0);
                    double ud = Math.Max(od - Plate, 0.0);
                    Face(0, a, ua, b, ub, c, uc);
                    Face(0, a, ua, c, uc, d, ud);
                }
            }

            /// <summary>A triangle drawn both ways, each its own flat normal.</summary>
            private void Face(int layer, Vec2 a, double oa, Vec2 b, double ob, Vec2 c, double oc)
            {
                Vector3 pa = At(a, oa);
                Vector3 pb = At(b, ob);
                Vector3 pc = At(c, oc);
                Vector3 normal = Vector3.Cross(pb - pa, pc - pa);
                if (normal.sqrMagnitude < 1e-14f)
                {
                    return;
                }

                normal.Normalize();
                for (int side = 0; side < 2; side++)
                {
                    int first = _points.Count;
                    Vector3 shown = side == 0 ? normal : -normal;
                    _points.Add(pa);
                    _points.Add(side == 0 ? pb : pc);
                    _points.Add(side == 0 ? pc : pb);
                    _normals.Add(shown);
                    _normals.Add(shown);
                    _normals.Add(shown);
                    _uvs.Add(Uv(a, oa));
                    _uvs.Add(side == 0 ? Uv(b, ob) : Uv(c, oc));
                    _uvs.Add(side == 0 ? Uv(c, oc) : Uv(b, ob));
                    _layers[layer].AddRange(new[] { first, first + 1, first + 2 });
                }
            }

            /// <summary>
            /// The rivets along each tear's foot, RivetOut beyond it on her side and RivetSpan
            /// apart: a low head each, but about one in Sprung sprung — gone, its hole left dark,
            /// or half drawn out of it, standing proud on its shank.
            /// </summary>
            public void Rivets()
            {
                double span = RivetSpan / _length;
                int count = (int)Math.Floor(1.0 / span);
                for (int edge = 0; edge < 2; edge++)
                {
                    for (int at = 1; at < count; at++)
                    {
                        double x = (at * span) - 0.5;
                        double share = (x / Lip) + 0.5;
                        if (share <= 0.04 || share >= 0.96)
                        {
                            continue;
                        }

                        double index = share * Tears;
                        int whole = Math.Min(Tears - 1, (int)Math.Floor(index));
                        (Vec2 b0, Vec2 t0) = Tear(whole, Lip);
                        (Vec2 b1, Vec2 t1) = Tear(whole + 1, Lip);
                        double between = index - whole;
                        double foot = edge == 1 ? t0.Y + ((t1.Y - t0.Y) * between) : b0.Y + ((b1.Y - b0.Y) * between);
                        if (Math.Abs(foot) * _half * 2.0 < 0.04)
                        {
                            continue;
                        }

                        Vec2 spot = new Vec2(x, foot + ((edge == 1 ? 1.0 : -1.0) * RivetOut / (_half * 2.0)));
                        int which = (at * 3) + (edge * 101);
                        bool sprung = Hash(which) * Sprung < 1.0;
                        if (sprung && Hash(which + 1) < 0.5)
                        {
                            Disc(spot, RivetRadius * 0.8);
                            continue;
                        }

                        Head(spot, sprung ? RivetHead * 3.0 : RivetHead);
                    }
                }
            }

            /// <summary>A rivet's head, a low cone of six sides, its top so proud; drawn half out, its shank under it.</summary>
            private void Head(Vec2 at, double proud)
            {
                double across = RivetRadius / _length;
                double tall = RivetRadius / (_half * 2.0);
                double foot = proud - RivetHead;
                for (int side = 0; side < 6; side++)
                {
                    double a0 = side * Math.PI / 3.0;
                    double a1 = (side + 1) * Math.PI / 3.0;
                    Vec2 p0 = new Vec2(at.X + (Math.Cos(a0) * across), at.Y + (Math.Sin(a0) * tall));
                    Vec2 p1 = new Vec2(at.X + (Math.Cos(a1) * across), at.Y + (Math.Sin(a1) * tall));
                    Vec2 q0 = new Vec2(at.X + (Math.Cos(a0) * across * 0.5), at.Y + (Math.Sin(a0) * tall * 0.5));
                    Vec2 q1 = new Vec2(at.X + (Math.Cos(a1) * across * 0.5), at.Y + (Math.Sin(a1) * tall * 0.5));
                    Face(0, p0, foot, p1, foot, q1, proud);
                    Face(0, p0, foot, q1, proud, q0, proud);
                    Face(0, q0, proud, q1, proud, at, proud + (RivetHead * 0.2));
                    if (foot > 0.0)
                    {
                        Vec2 s0 = new Vec2(at.X + (Math.Cos(a0) * across * 0.45), at.Y + (Math.Sin(a0) * tall * 0.45));
                        Vec2 s1 = new Vec2(at.X + (Math.Cos(a1) * across * 0.45), at.Y + (Math.Sin(a1) * tall * 0.45));
                        Face(0, s0, 0.0, s1, 0.0, s1, foot);
                        Face(0, s0, 0.0, s1, foot, s0, foot);
                    }
                }
            }

            /// <summary>A sprung rivet's hole: a dark disc of six sides on her side.</summary>
            private void Disc(Vec2 at, double radius)
            {
                double across = radius / _length;
                double tall = radius / (_half * 2.0);
                for (int side = 0; side < 6; side++)
                {
                    double a0 = side * Math.PI / 3.0;
                    double a1 = (side + 1) * Math.PI / 3.0;
                    Face(1, at, 0.001, new Vec2(at.X + (Math.Cos(a0) * across), at.Y + (Math.Sin(a0) * tall)), 0.001,
                        new Vec2(at.X + (Math.Cos(a1) * across), at.Y + (Math.Sin(a1) * tall)), 0.001);
                }
            }

            /// <summary>The dark sea behind the hole, filling the hole's tear from end to end.</summary>
            public void Hole()
            {
                for (int index = 0; index < Tears; index++)
                {
                    (Vec2 a0, Vec2 a1) = Tear(index, 1.0);
                    (Vec2 b0, Vec2 b1) = Tear(index + 1, 1.0);
                    Face(1, a0, 0.0, b0, 0.0, b1, 0.0);
                    Face(1, a0, 0.0, b1, 0.0, a1, 0.0);
                }
            }

            public Mesh Made()
            {
                Mesh mesh = new Mesh { name = "rent" };
                mesh.SetVertices(_points);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.subMeshCount = 2;
                mesh.SetTriangles(_layers[0], 0);
                mesh.SetTriangles(_layers[1], 1);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>
        /// The index-th of Tears + 1 points along a rent's bottom and top edges, grown times its
        /// size, as (along, up) in a rent a unit long and a unit tall: ragged, the same every
        /// time. The lip's edge is torn on its own, never the hole's again a size up, so the
        /// two never run as one sawtooth.
        /// </summary>
        public static (Vec2 Bottom, Vec2 Top) Tear(int index, double grown)
        {
            double along = (double)index / Tears;
            double x = (along - 0.5) * grown;
            double pinch = Math.Sin(along * Math.PI);
            // Torn plate, not a sawtooth: the edge wanders slowly, with a sharp notch here and there.
            double ragged = 0.7 + (0.16 * Math.Sin((index * 0.73) + 0.7)) + (0.06 * Math.Sin((index * 1.9) + 1.9)) + Notch(index * 3);
            double raggedToo = 0.7 + (0.16 * Math.Sin((index * 0.57) + 2.1)) + (0.06 * Math.Sin((index * 1.6) + 0.4)) + Notch((index * 3) + 1);
            double torn = (grown - 1.0) * (0.45 + (0.55 * Math.Abs(Math.Sin((index * 0.9) + 1.3))));
            double tornToo = (grown - 1.0) * (0.45 + (0.55 * Math.Abs(Math.Sin((index * 0.7) + 0.2))));
            double half = 0.5 * pinch;
            return (new Vec2(x, -half * (ragged + torn)), new Vec2(x, half * (raggedToo + tornToo)));
        }

        /// <summary>A sharp notch torn into an edge at about one point in six, else nothing.</summary>
        private static double Notch(int index)
        {
            return Hash(index) > 0.83 ? 0.1 : 0.0;
        }

        /// <summary>A copy of her steel's paint in a colour of its own: its scan kept where it is torn steel (scanned), plain for the dark of the hole.</summary>
        private static Material Coat(Material paint, string name, Color colour, float metallic, float smoothness, float glow, bool scanned = false)
        {
            Material made = new Material(paint) { name = name };
            if (!scanned)
            {
                made.SetTexture("_BaseColorMap", null);
                made.SetTexture("_NormalMap", null);
                made.SetTexture("_MaskMap", null);
                made.DisableKeyword("_NORMALMAP");
                made.DisableKeyword("_MASKMAP");
            }

            made.SetColor("_BaseColor", colour);
            made.SetFloat("_Metallic", metallic);
            made.SetFloat("_Smoothness", smoothness);
            made.SetColor("_EmissiveColor", colour.linear * glow);
            return made;
        }
    }
}
