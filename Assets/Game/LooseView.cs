using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her lifebuoys and the bonuses aboard, drawn from two snapshots (D5) in her ship space,
    /// beside what MatchView draws. A lifebuoy is a ring, quartered in two paints: hung on
    /// its railing's outboard face under the cap rail, facing the sea; held before its
    /// holder's chest, out ahead of it where it looks, facing that way — before the eyes of
    /// the player holding it —; lying flat where it lies loose, afloat or not; and hidden
    /// once lost. A bonus is its kind's model (BonusModels: a life jacket, a spring, a
    /// stopwatch, a horseshoe…) fitted into its kind's size and standing on its spot, its
    /// painted pieces in its kind's colour and lit from within so it shows in a dark room —
    /// or, for a kind with no model, an upright cylinder of its size in that colour, lit
    /// alike —, and over it its kind's
    /// badge (BonusIcons, drawn into a picture by BadgeRaster) turned to the eye, so what it is
    /// reads from afar; walls hide it as they hide the shape. Inside one of her cells
    /// each is copied in the sea's excluder (StructureView.Twin), so the sea is never drawn
    /// over it there, below her waterline or not. Once her hull has parted, each hangs under
    /// the piece of her it is on, where that piece goes: a held ring its holder's, the rest the
    /// one its point lies along (MatchView.PieceAlong) — never none, so one between two torn
    /// ends is not left on a piece no longer drawn. The Godot game's PropPlacing (its rings)
    /// and BonusGreybox. It decides nothing of the match.
    /// </summary>
    public sealed class LooseView : MonoBehaviour
    {
        /// <summary>How high over its holder's feet a held ring's middle is carried, and how far ahead.</summary>
        public const float HeldHeight = 1.05f;
        public const float HeldAhead = 0.45f;

        /// <summary>How far under the cap rail a hung ring's top is, and how far outboard of the rail's line its face is.</summary>
        public const float UnderCap = 0.03f;
        public const float HungOut = 0.035f;

        /// <summary>How many quarters a ring is painted in, alternating its two paints.</summary>
        public const int RingBands = 4;

        /// <summary>
        /// How bright a bonus's own light is, in nits for a mark of full white: enough to show in
        /// a dark room in its kind's colour. At 40 a room's exposure opened to it and it blew out
        /// to a white featureless cylinder (#234).
        /// </summary>
        public const float BonusGlow = 5f;

        /// <summary>
        /// How far over a bonus's top its badge's middle floats, how wide the badge is, in
        /// metres (the Godot game's BonusGreybox), and how many pixels a side its picture is.
        /// </summary>
        public const float BadgeLift = 0.3f;
        public const float BadgeSize = 0.32f;
        public const int BadgePixels = 128;

        /// <summary>How bright a badge shows on the screen, whatever the exposure, as a share of its picture: a sign, read in the sun and in a dark room alike.</summary>
        public const float BadgeBright = 0.9f;

        /// <summary>Unity's cylinder mesh: two high, one across.</summary>
        private const float CylinderHeight = 2f;
        private const float CylinderRadius = 0.5f;

        private const int RingSegments = 48;
        private const int TubeSegments = 12;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");
        private static readonly int BaseColorMap = Shader.PropertyToID("_BaseColorMap");
        private static readonly int EmissiveColorMap = Shader.PropertyToID("_EmissiveColorMap");

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        [SerializeField]
        [Tooltip("A lifebuoy's two paints: its white and its bands.")]
        private Material[] ring = Array.Empty<Material>();

        /// <summary>A lifebuoy's two paints, for one thrown on the sea (Flotsam).</summary>
        public Material[] Belt => ring;

        [SerializeField]
        [Tooltip("What a bonus is drawn in: its colour and its light are set per bonus.")]
        private Material glow = null!;

        [SerializeField]
        [Tooltip("What a bonus's badge is drawn in: its picture, given off as it is, is set per kind.")]
        private Material badge = null!;

        /// <summary>
        /// Bonuses drawn as well as the snapshot's, each a kind at a spot of hers, or null: a
        /// picture's (CaptureRun), as a bonus aboard comes only where the match brings it.
        /// </summary>
        public IReadOnlyList<(int Kind, int Spot)>? Staged { get; set; }

        /// <summary>
        /// Bonuses drawn loose as well, each a kind at a point of her space, on her deck or afloat
        /// on the sea there, or null: a picture's (CaptureRun), as one comes loose only where the
        /// match knocks, drops or spills it.
        /// </summary>
        public IReadOnlyList<(int Kind, Vec3 At, bool Afloat)>? StagedLoose { get; set; }

        /// <summary>Every bonus drawn this frame: its kind and the middle of its shape in the world, where the Finder's arrows point (FinderLayer).</summary>
        public IReadOnlyList<(int Kind, Vector3 At)> Drawn => _drawn;

        private readonly List<(int Kind, Vector3 At)> _drawn = new List<(int Kind, Vector3 At)>();

        /// <summary>How deep a bonus afloat rides in the drawn sea, a share of its height.</summary>
        public const double AfloatDraught = 0.3;

        private readonly List<(int Prop, MeshRenderer Drawn)> _rings = new List<(int, MeshRenderer)>();
        private readonly List<MeshRenderer> _bonuses = new List<MeshRenderer>();

        /// <summary>The part each of _bonuses is drawn as now: a model's name, or "" for the cylinder.</summary>
        private readonly List<string> _shapes = new List<string>();

        /// <summary>Each part a bonus is drawn as, made once into one mesh.</summary>
        private readonly Dictionary<string, Mesh> _models = new Dictionary<string, Mesh>();
        private Material[]? _coats;
        private readonly List<MeshRenderer> _badges = new List<MeshRenderer>();
        private readonly Dictionary<int, Texture2D> _pictures = new Dictionary<int, Texture2D>();
        private Mesh _quad = null!;
        private readonly Dictionary<MeshRenderer, MeshRenderer> _twins = new Dictionary<MeshRenderer, MeshRenderer>();
        private Material? _excluder;
        private Mesh _cylinder = null!;
        private CellMap? _cells;
        private bool _made;

        /// <summary>Place's piece for a thing that hangs under whichever piece of her its point is over.</summary>
        public const int Along = -2;

        private void LateUpdate()
        {
            MatchSim? sim = loop.Sim;
            if (sim == null || view.Ship == null)
            {
                return;
            }

            MatchConfig config = sim.Config;
            if (!_made)
            {
                Make(config);
            }

            Dictionary<string, object> previous = loop.Previous;
            Dictionary<string, object> current = loop.Current;
            ShowRings(config, previous, current, loop.Alpha);
            ShowBonuses(config, current);
        }

        /// <summary>One ring for every lifebuoy of hers, under her ship's node; the bonuses' shapes are made as they come.</summary>
        private void Make(MatchConfig config)
        {
            _made = true;
            StructureView? structure = GetComponent<StructureView>();
            _excluder = structure != null ? structure.Excluder : null;
            ShipLayout layout = config.Ship;
            if (layout.Structure != null)
            {
                _cells = new CellMap(layout.Structure);
            }

            _cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            Mesh? mesh = null;
            for (int index = 0; index < layout.Props.Count; index++)
            {
                ShipProp prop = layout.Props[index];
                if (prop.Kind != ShipDrawing.Lifebuoy)
                {
                    continue;
                }

                mesh ??= Ring((float)(prop.Radius - prop.Height), (float)prop.Height);
                MeshRenderer drawn = Made("Lifebuoy " + index, mesh, ring);
                _rings.Add((index, drawn));
            }
        }

        private void ShowRings(
            MatchConfig config,
            Dictionary<string, object> previous,
            Dictionary<string, object> current,
            float alpha)
        {
            ShipLayout layout = config.Ship;
            List<Dictionary<string, object>> propsThen = (List<Dictionary<string, object>>)previous["props"];
            List<Dictionary<string, object>> propsNow = (List<Dictionary<string, object>>)current["props"];
            List<Dictionary<string, object>> seatsThen = (List<Dictionary<string, object>>)previous["seats"];
            List<Dictionary<string, object>> seatsNow = (List<Dictionary<string, object>>)current["seats"];
            foreach ((int index, MeshRenderer drawn) in _rings)
            {
                if (index >= propsNow.Count)
                {
                    drawn.enabled = false;
                    continue;
                }

                ShipProp prop = layout.Props[index];
                Dictionary<string, object> now = propsNow[index];
                Dictionary<string, object> then = index < propsThen.Count ? propsThen[index] : now;
                PropState.PropBody state = (PropState.PropBody)(int)now["state"];
                drawn.enabled = state != PropState.PropBody.Lost;
                if (!drawn.enabled)
                {
                    continue;
                }

                bool steady = (int)then["state"] == (int)now["state"] && (int)then["holder"] == (int)now["holder"];
                Vec3 pos = steady ? ((Vec3)then["pos"]).Lerp((Vec3)now["pos"], alpha) : (Vec3)now["pos"];
                Vec3 middle;
                Vec3 facing;
                int on = Along;
                switch (state)
                {
                    case PropState.PropBody.Hung:
                        Vec2 outward = layout.RailingOutward(prop.Railing);
                        facing = new Vec3(outward.X, 0.0, outward.Y);
                        double drop = ShipDrawing.RailThickness + UnderCap + prop.Radius;
                        middle = pos
                            + new Vec3(0.0, config.Rules.RailingHeight - drop, 0.0)
                            + (facing * (HungOut + (ShipDrawing.RailThickness * 0.5)));
                        break;
                    case PropState.PropBody.Held:
                        int holder = (int)now["holder"];
                        Dictionary<string, object>? holderNow = MatchState.EntryOf(seatsNow, holder);
                        if (holderNow == null)
                        {
                            facing = Vec3.Up;
                            middle = pos + new Vec3(0.0, HeldHeight, 0.0);
                            break;
                        }

                        Dictionary<string, object> holderThen = MatchState.EntryOf(seatsThen, holder) ?? holderNow;
                        on = (int)holderNow["piece"];
                        if ((int)holderThen["piece"] != on)
                        {
                            holderThen = holderNow;
                        }

                        Vec3 feet = ((Vec3)holderThen["pos"]).Lerp((Vec3)holderNow["pos"], alpha);
                        double from = (double)holderThen["facing"];
                        double yaw = holder == loop.LocalSeat && loop.Local != null
                            ? loop.Local.Yaw
                            : from + (SimMath.AngleDifference(from, (double)holderNow["facing"]) * alpha);
                        facing = new Vec3(Math.Cos(yaw), 0.0, Math.Sin(yaw));
                        middle = feet + new Vec3(0.0, HeldHeight, 0.0) + (facing * HeldAhead);
                        break;
                    default:
                        facing = Vec3.Up;
                        middle = pos + new Vec3(0.0, prop.Height, 0.0);
                        break;
                }

                Vector3 normal = Axes.Point(facing);
                Vector3 across = Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up;
                drawn.transform.SetLocalPositionAndRotation(Axes.Point(middle), Quaternion.LookRotation(normal, across));
                Place(drawn, middle, on);
            }

            foreach ((int _, MeshRenderer drawn) in _rings)
            {
                if (!drawn.enabled && _twins.TryGetValue(drawn, out MeshRenderer twin))
                {
                    twin.enabled = false;
                }
            }
        }

        /// <summary>
        /// Every bonus the snapshot has — at its spot, loose on a deck or afloat (the Rust game's
        /// ADR 0105) — and any staged, where it lies, its badge over it; every other shape hidden.
        /// One at a spot hangs under the piece of her the spot lies along, one loose or afloat
        /// under the piece it says.
        /// </summary>
        private void ShowBonuses(MatchConfig config, Dictionary<string, object> current)
        {
            List<(int Kind, Vec3? At, int Piece, bool Afloat)> aboard = Lying(current, Staged, StagedLoose, config.Ship);
            List<BonusKind> kinds = config.BonusRules?.Kinds ?? new List<BonusKind>();
            while (_bonuses.Count < aboard.Count)
            {
                _badges.Add(Made("Badge " + _bonuses.Count, _quad, new[] { badge }));
                _badges[_badges.Count - 1].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _bonuses.Add(Made("Bonus " + _bonuses.Count, _cylinder, new[] { glow }));
                _shapes.Add(string.Empty);
            }

            ModelKit? kit = view.Kit;

            Camera? eye = Camera.main;
            _drawn.Clear();

            for (int index = 0; index < _bonuses.Count; index++)
            {
                MeshRenderer drawn = _bonuses[index];
                int kindAt = index < aboard.Count ? aboard[index].Kind : -1;
                Vec3? lies = index < aboard.Count ? aboard[index].At : null;
                MeshRenderer sign = _badges[index];
                drawn.enabled = kindAt >= 0 && kindAt < kinds.Count && lies != null;
                sign.enabled = drawn.enabled;
                if (!drawn.enabled)
                {
                    foreach (MeshRenderer gone in new[] { drawn, sign })
                    {
                        if (_twins.TryGetValue(gone, out MeshRenderer twin))
                        {
                            twin.enabled = false;
                        }
                    }

                    continue;
                }

                BonusKind kind = kinds[kindAt];
                string shape = BonusModels.PartOf(kit, kind) ?? string.Empty;
                if (shape != _shapes[index])
                {
                    drawn = Reshaped(index, kit!, shape);
                }

                Vec3 foot = lies!.Value;
                int piece = aboard[index].Piece;
                Vec3 middle = foot + new Vec3(0.0, kind.Height * 0.5, 0.0);
                Transform placed = drawn.transform;
                Color mark = new Color((float)kind.Mark.X, (float)kind.Mark.Y, (float)kind.Mark.Z);
                MaterialPropertyBlock coat = new MaterialPropertyBlock();
                coat.SetColor(BaseColor, mark);
                coat.SetColor(EmissiveColor, mark.linear * BonusGlow);
                if (shape.Length == 0)
                {
                    placed.SetLocalPositionAndRotation(Axes.Point(middle), Quaternion.identity);
                    placed.localScale = new Vector3(
                        (float)kind.Radius / CylinderRadius,
                        (float)kind.Height / CylinderHeight,
                        (float)kind.Radius / CylinderRadius);
                    drawn.SetPropertyBlock(coat);
                }
                else
                {
                    (float scale, Vector3 shift) = BonusModels.Fit(PropModels.Size(kit!, shape), kind.Radius, kind.Height);
                    placed.SetLocalPositionAndRotation(Axes.Point(foot) + shift, Quaternion.identity);
                    placed.localScale = Vector3.one * scale;
                    drawn.SetPropertyBlock(coat, BonusModels.PaintedSubmesh);
                }

                Place(drawn, middle, piece);

                // Its badge floats over it, square to the eye, as big wherever it is seen from.
                Vec3 over = foot + new Vec3(0.0, kind.Height + BadgeLift, 0.0);
                sign.transform.SetLocalPositionAndRotation(Axes.Point(over), Quaternion.identity);
                sign.transform.localScale = Vector3.one * BadgeSize;
                MaterialPropertyBlock face = new MaterialPropertyBlock();
                Texture2D picture = Picture(kindAt, kind);
                face.SetTexture(BaseColorMap, picture);
                face.SetTexture(EmissiveColorMap, picture);
                face.SetColor(EmissiveColor, Color.white * BadgeBright);
                sign.SetPropertyBlock(face);
                Place(sign, over, piece);
                if (aboard[index].Afloat)
                {
                    // Afloat, it rides the drawn sea's face where it lies, as white water does, not
                    // the sea's mean level the match floats it on.
                    Transform? hung = placed.parent;
                    Vector3 lying = hung != null ? hung.TransformPoint(Axes.Point(foot)) : Axes.Point(foot);
                    float rise = view.SeaAt(lying) - (float)(kind.Height * AfloatDraught) - lying.y;
                    placed.position += Vector3.up * rise;
                    sign.transform.position += Vector3.up * rise;
                }

                Transform? under = placed.parent;
                Vector3 drawnMiddle = under != null ? under.TransformPoint(Axes.Point(middle)) : Axes.Point(middle);
                if (aboard[index].Afloat)
                {
                    drawnMiddle.y = view.SeaAt(drawnMiddle) - (float)(kind.Height * AfloatDraught) + (float)(kind.Height * 0.5);
                }

                _drawn.Add((kindAt, drawnMiddle));

                if (eye != null)
                {
                    Vector3 at = sign.transform.position;
                    Vector3 away = at - eye.transform.position;
                    if (away.sqrMagnitude > 1e-6f)
                    {
                        sign.transform.rotation = Quaternion.LookRotation(away, eye.transform.up);
                    }
                }
            }
        }

        /// <summary>
        /// Every bonus of a snapshot and every staged one (a picture's: a kind at a spot of hers,
        /// or loose at a point): its kind, where it lies in her space — its spot's point, or its
        /// own for one loose or afloat; null for a spot she has not —, the piece it hangs under —
        /// Along for one at a spot or staged, its own for one loose or afloat — and whether it
        /// floats.
        /// </summary>
        public static List<(int Kind, Vec3? At, int Piece, bool Afloat)> Lying(
            Dictionary<string, object> current,
            IReadOnlyList<(int Kind, int Spot)>? staged,
            IReadOnlyList<(int Kind, Vec3 At, bool Afloat)>? stagedLoose,
            ShipLayout layout)
        {
            List<(int Kind, Vec3? At, int Piece, bool Afloat)> lying = new List<(int Kind, Vec3? At, int Piece, bool Afloat)>();
            if (current.TryGetValue("bonuses", out object? listed))
            {
                foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)listed)
                {
                    int piece = (int)entry["spot"] >= 0 ? Along : (int)entry["piece"];
                    lying.Add(((int)entry["kind"], BonusState.PointOf(entry, layout), piece, (bool)entry["afloat"]));
                }
            }

            if (staged != null)
            {
                foreach ((int kind, int spot) in staged)
                {
                    Vec3? at = spot >= 0 && spot < layout.BonusSpots.Count ? layout.BonusSpots[spot].Point : (Vec3?)null;
                    lying.Add((kind, at, Along, false));
                }
            }

            if (stagedLoose != null)
            {
                foreach ((int kind, Vec3 at, bool afloat) in stagedLoose)
                {
                    lying.Add((kind, at, Along, afloat));
                }
            }

            return lying;
        }

        /// <summary>
        /// A bonus's shape made again as another part — a model of the kit, or "" the cylinder —,
        /// its sea excluder's copy with it: the shape it was and its copy are destroyed, as a
        /// copy is made of a mesh once and a cylinder's coat is laid on every submesh.
        /// </summary>
        private MeshRenderer Reshaped(int index, ModelKit kit, string shape)
        {
            MeshRenderer old = _bonuses[index];
            if (_twins.TryGetValue(old, out MeshRenderer twin))
            {
                _twins.Remove(old);
                Destroy(twin.gameObject);
            }

            Destroy(old.gameObject);
            MeshRenderer made;
            if (shape.Length == 0)
            {
                made = Made("Bonus " + index, _cylinder, new[] { glow });
            }
            else
            {
                if (!_models.TryGetValue(shape, out Mesh model))
                {
                    model = BonusModels.Made(kit, shape);
                    _models[shape] = model;
                }

                _coats ??= BonusModels.Coats(kit, glow);
                made = Made("Bonus " + index + " " + shape, model, _coats);
            }

            _bonuses[index] = made;
            _shapes[index] = shape;
            return made;
        }

        /// <summary>The badge of a kind, drawn the first time it is wanted.</summary>
        private Texture2D Picture(int index, BonusKind kind)
        {
            if (!_pictures.TryGetValue(index, out Texture2D picture))
            {
                Color mark = new Color((float)kind.Mark.X, (float)kind.Mark.Y, (float)kind.Mark.Z);
                picture = BadgeRaster.Badge(kind.Icon, mark, BadgePixels);
                _pictures[index] = picture;
            }

            return picture;
        }

        /// <summary>
        /// A thing drawn at a point of her, sorted as her body's faces are: inside one of her
        /// cells, on the rendering layers the sky does not light, and with a copy in the sea's
        /// excluder, so that the sea is not drawn over it there. It hangs under the node of a
        /// piece of her, its point in that piece's space (MatchView.Hang): Along, the one its
        /// point lies along.
        /// </summary>
        private void Place(MeshRenderer drawn, Vec3 point, int piece)
        {
            view.Hang(drawn.transform, piece == Along ? view.PieceAlong(point.X) : piece);
            bool inside = _cells.Covered(point);
            drawn.renderingLayerMask = inside ? MatchView.Indoors : MatchView.OpenAir;
            if (!_twins.TryGetValue(drawn, out MeshRenderer twin))
            {
                if (_excluder == null)
                {
                    return;
                }

                twin = StructureView.Twin(drawn, _excluder);
                _twins[drawn] = twin;
            }

            twin.enabled = inside;
        }

        private MeshRenderer Made(string named, Mesh mesh, Material[] materials)
        {
            GameObject made = MeshNode.Made(named);
            made.transform.SetParent(view.Ship, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterials = materials;
            return drawn;
        }

        /// <summary>
        /// A ring round its own z, its middle at the origin: a tube of a radius about a circle
        /// of another, in RingBands quarters that alternate between two submeshes.
        /// </summary>
        public static Mesh Ring(float radius, float tube)
        {
            List<Vector3> points = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            for (int around = 0; around <= RingSegments; around++)
            {
                float turn = around * 2f * Mathf.PI / RingSegments;
                Vector3 out1 = new Vector3(Mathf.Cos(turn), Mathf.Sin(turn), 0f);
                for (int about = 0; about <= TubeSegments; about++)
                {
                    float roll = about * 2f * Mathf.PI / TubeSegments;
                    Vector3 normal = (out1 * Mathf.Cos(roll)) + (Vector3.forward * Mathf.Sin(roll));
                    points.Add((out1 * radius) + (normal * tube));
                    normals.Add(normal);
                }
            }

            List<int>[] bands = { new List<int>(), new List<int>() };
            int row = TubeSegments + 1;
            for (int around = 0; around < RingSegments; around++)
            {
                List<int> band = bands[around * RingBands / RingSegments % 2];
                for (int about = 0; about < TubeSegments; about++)
                {
                    int a = (around * row) + about;
                    int b = a + row;
                    // Unity's front face is the one cross(v1 - v0, v2 - v0) points out of: out of the tube.
                    band.Add(a);
                    band.Add(b);
                    band.Add(a + 1);
                    band.Add(b);
                    band.Add(b + 1);
                    band.Add(a + 1);
                }
            }

            Mesh mesh = new Mesh { name = "ring", subMeshCount = 2 };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetTriangles(bands[0], 0);
            mesh.SetTriangles(bands[1], 1);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
