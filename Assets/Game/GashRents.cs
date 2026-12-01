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
        public static readonly Color BareSteel = new Color(0.36f, 0.31f, 0.27f);
        public const float LipGlow = 0.08f;
        public const float HoleGlow = 0.8f;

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
            _lip = Coat(paint, "rent lip", BareSteel, 0.5f, 0.4f, LipGlow, true);
            _hole = Coat(paint, "rent hole", Hole, 0f, 0f, HoleGlow);
        }

        /// <summary>How many rents are torn in her.</summary>
        public int Count => Math.Min(_laid, Most);

        /// <summary>Where each rent lies along her, as torn, and what draws it.</summary>
        public IReadOnlyList<(MeshRenderer Drawn, double X)> Torn => _torn;

        /// <summary>Lays the rent a cue tells of in her plating, there from now on: the oldest goes once Most are torn.</summary>
        public void Lay(FxCue cue)
        {
            Mesh mesh = Shape(cue.Position, cue.End, cue.Radius, cue.Toward);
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
        /// them, facing toward: the lip (submesh 0) and over it the hole (submesh 1), each
        /// wound both ways so it shows from either side.
        /// </summary>
        public static Mesh Shape(Vec3 a, Vec3 b, double half, Vec3 toward)
        {
            Vec3 along = b - a;
            Vec3 up = new Vec3(0.0, half * 2.0, 0.0);
            if (along.Cross(up).Dot(toward) < 0.0)
            {
                along = -along;
            }

            Vec3 facing = along.Cross(up).Normalized();
            Vec3 centre = (a + b) * 0.5;
            List<Vector3> points = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            double length = along.Length();
            List<int>[] layers = { new List<int>(), new List<int>() };
            for (int layer = 0; layer < 2; layer++)
            {
                double grown = layer == 0 ? Lip : 1.0;
                Vec3 lift = facing * (Lift * layer);
                for (int index = 0; index < Tears; index++)
                {
                    (Vec2 a0, Vec2 a1) = Tear(index, grown);
                    (Vec2 b0, Vec2 b1) = Tear(index + 1, grown);
                    Vec2[] quad = { a0, a1, b1, b0 };
                    for (int side = 0; side < 2; side++)
                    {
                        int first = points.Count;
                        Vector3 normal = Axes.Point(side == 0 ? facing : -facing);
                        foreach (Vec2 corner in quad)
                        {
                            points.Add(Axes.Point(centre + (along * corner.X) + (up * corner.Y) + lift));
                            normals.Add(normal);

                            // On its paint in metres, as MeshBuilder lays her faces.
                            uvs.Add(new Vector2((float)(corner.X * length), (float)(corner.Y * half * 2.0)));
                        }

                        // Front, then back: the mirror Axes makes flips both the winding and the cross product Unity reads it by.
                        if (side == 0)
                        {
                            layers[layer].AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                        }
                        else
                        {
                            layers[layer].AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
                        }
                    }
                }
            }

            Mesh mesh = new Mesh { name = "rent" };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(layers[0], 0);
            mesh.SetTriangles(layers[1], 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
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
            double ragged = 0.6 + (0.25 * Math.Sin((index * 2.39) + 0.7)) + (0.15 * Math.Sin((index * 0.83) + 1.9));
            double raggedToo = 0.6 + (0.25 * Math.Sin((index * 1.71) + 2.1)) + (0.15 * Math.Sin((index * 0.61) + 0.4));
            double torn = (grown - 1.0) * (0.45 + (0.55 * Math.Abs(Math.Sin((index * 3.17) + 1.3))));
            double tornToo = (grown - 1.0) * (0.45 + (0.55 * Math.Abs(Math.Sin((index * 2.83) + 0.2))));
            double half = 0.5 * pinch;
            return (new Vec2(x, -half * (ragged + torn)), new Vec2(x, half * (raggedToo + tornToo)));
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
