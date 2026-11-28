using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// Draws the match from two snapshots (D5): her meshes, made once from her layout
    /// (ShipDrawing), follow the pose the schedule has for the moment between them — trim,
    /// list and sinking —; the water inside her stands at each cell's level (InnerWater);
    /// every seat but the one looked out of is a capsule of a person's size, in ship space;
    /// and the camera is that seat's eyes (D14). The Godot game's MatchView and
    /// FirstPersonCamera. It never moves a body, reads no live PlayerState, and asks Unity's
    /// physics nothing. It also weathers her — a decal of rust along her waterline —, drifts
    /// the ripples of the water inside her, and brings in indoors' look as the eye goes inside.
    ///
    /// Her lifebuoys and the bonuses aboard are LooseView's; her door leaves, her funnels and
    /// the decks that collapse, StructureView's. Not drawn yet: her pieces once her hull
    /// parts — a parted ship is still drawn whole, as her
    /// first piece lies, though each seat stands where its own piece does.
    /// </summary>
    public sealed class MatchView : MonoBehaviour
    {
        /// <summary>How high over its feet a seat's eyes are, along the world's up.</summary>
        public const float EyeHeight = 1.6f;

        /// <summary>The field of view across the window, so a wider window shows more to the sides.</summary>
        public const float HorizontalFov = 90f;

        /// <summary>Close enough that a wall a body is pinned against, its radius away, is never cut.</summary>
        public const float Near = 0.05f;

        /// <summary>Her first piece's node, which follows her pose: what is drawn in her ship space hangs under it (LooseView). Null before Start.</summary>
        public Transform? Ship => _ship;

        /// <summary>Unity's capsule mesh: two high, one across.</summary>
        private const float CapsuleHeight = 2f;
        private const float CapsuleRadius = 0.5f;

        /// <summary>
        /// The rendering layers of what stands in the open air, and of what is inside her: the
        /// second layer, Inside, is the one the sky does not light (the volume profile's
        /// indirect lighting controller) and the one her lamps do, so her rooms are as dark as
        /// their lamps and the sun down a hatch leave them. The third, Weathered, is what
        /// the decal of rust along her waterline lies on: her body in the open air.
        /// </summary>
        public const uint OpenAir = 1;
        public const uint Inside = 2;
        public const uint Indoors = OpenAir | Inside;
        public const uint Weathered = 4;

        /// <summary>How far under and over her waterline the band of rust along it reaches, and how long a tile of it is.</summary>
        public const float RustBelow = 1.0f;
        public const float RustAbove = 1.8f;

        /// <summary>How far past her beam and her length the patch of foam under her reaches.</summary>
        public const float WashBeyond = 5f;

        /// <summary>Seconds the look takes to go from the open air's to indoors', or back.</summary>
        public const float IndoorsSeconds = 1.2f;

        /// <summary>How fast the ripples on the water inside her drift, in tiles a second, each of its two layers its own way.</summary>
        private static readonly Vector2 RippleDrift = new Vector2(0.021f, 0.013f);
        private static readonly Vector2 RippleDriftOver = new Vector2(-0.017f, 0.026f);

        private static readonly Color[] Coats =
        {
            new Color(0.55f, 0.16f, 0.12f), new Color(0.13f, 0.25f, 0.45f), new Color(0.62f, 0.50f, 0.18f),
            new Color(0.18f, 0.38f, 0.22f), new Color(0.42f, 0.22f, 0.45f), new Color(0.70f, 0.42f, 0.20f),
            new Color(0.25f, 0.45f, 0.50f), new Color(0.50f, 0.50f, 0.48f),
        };

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseColorMap = Shader.PropertyToID("_BaseColorMap");
        private static readonly int DetailMap = Shader.PropertyToID("_DetailMap");

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private Camera eyes = null!;

        [SerializeField]
        private WaterSurface sea = null!;

        [SerializeField]
        [Tooltip("One material per ShipPaint, in its order.")]
        private Material[] paints = Array.Empty<Material>();

        [SerializeField]
        [Tooltip("The water inside her, one material per InnerWater paint: shallow, deep.")]
        private Material[] innerWater = Array.Empty<Material>();

        [SerializeField]
        [Tooltip("The foam where she meets the sea: kept under her, her size.")]
        private WaterDecal wash = null!;

        [SerializeField]
        [Tooltip("The decal of rust along her waterline.")]
        private Material waterline = null!;

        [SerializeField]
        [Tooltip("A lamp's globe.")]
        private Material globe = null!;

        [SerializeField]
        [Tooltip("The volume of the look indoors: its weight is how far inside her the eye is.")]
        private Volume indoors = null!;

        [SerializeField]
        [Tooltip("HDRP's water exclusion material: the sea is not drawn over a face in it.")]
        private Material excluder = null!;

        [SerializeField]
        private Material body = null!;

        [SerializeField]
        [Tooltip("The models she is dressed with (Fittings); none, and she is drawn bare.")]
        private ModelKit? kit;

        /// <summary>The models she is dressed with, or null.</summary>
        public ModelKit? Kit => kit;

        [SerializeField]
        [Tooltip("The people her seats are drawn as (SeatFigures); none, and a seat is a capsule.")]
        private FigureKit? figures;

        /// <summary>People stood at places of hers for a picture, or null: the capture sweep's.</summary>
        public IReadOnlyList<SeatFigures.Staged>? Staged { get; set; }

        private SeatFigures? _figures;

        /// <summary>
        /// A place to look from instead of a seat's — feet in ship space, a look yaw from her
        /// bow toward starboard and a pitch, in radians —, or null: the capture sweep's.
        /// </summary>
        public Vec3? Station { get; set; }

        public double StationYaw { get; set; }

        public double StationPitch { get; set; }

        /// <summary>Whether the station is a point of the world — the observer's, off her — and not of ship space.</summary>
        public bool StationInWorld { get; set; }

        /// <summary>The seat looked out of while it is in, whoever plays; -1 for the player's: the capture sweep's.</summary>
        public int Watched { get; set; } = -1;

        private Transform _ship = null!;
        private Mesh _railings = null!;
        private Mesh _railingsIndoors = null!;
        private readonly MeshBuilder _railingBuilder = new MeshBuilder(ShipDrawing.Paints);
        private readonly MeshBuilder _railingIndoorBuilder = new MeshBuilder(ShipDrawing.Paints);
        private readonly MeshBuilder _railingUnsea = new MeshBuilder(1);
        private readonly MeshBuilder _propUnsea = new MeshBuilder(1);
        private Mesh _railingsUnsea = null!;
        private Mesh _propsUnsea = null!;
        private Renderer[] _bodiesUnsea = Array.Empty<Renderer>();
        private readonly HashSet<int> _gone = new HashSet<int>();
        private bool _railingsDrawn;
        private Mesh _props = null!;
        private Mesh _propsIndoors = null!;
        private readonly MeshBuilder _propBuilder = new MeshBuilder(ShipDrawing.Paints);
        private readonly MeshBuilder _propIndoorBuilder = new MeshBuilder(ShipDrawing.Paints);
        private ShipLamps? _lamps;
        private int _lampsTick = -1;
        private InnerWater? _water;
        private CellMap? _cells;
        private Renderer[] _bodies = Array.Empty<Renderer>();
        private Material[] _waters = Array.Empty<Material>();
        private float _middle;
        private float _within;

        /// <summary>The ship point the eyes look from, and where that is in the world: what a capture says of itself.</summary>
        public Vec3 EyeInShip { get; private set; }

        private void Start()
        {
            if (loop.Runner == null)
            {
                return;
            }

            MatchConfig config = loop.Runner.Sim.Config;
            ShipLayout layout = config.Ship;
            _ship = new GameObject("Ship").transform;
            _ship.SetParent(transform, false);
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder unsea = new MeshBuilder(1);
            bool stairs = kit == null || !kit.Has(StairFittings.Tread);
            ShipDrawing.Body(layout, open, indoor, unsea, DrawnApart.Of(layout, loop.Runner.Sim.Schedule), stairs);
            Draw("Body", open.ToMesh("body"), paints, OpenAir | Weathered);
            Draw("Body indoors", indoor.ToMesh("body indoors"), paints, Indoors);
            Draw("Sea excluder", unsea.ToMesh("sea excluder"), new[] { excluder }, OpenAir).shadowCastingMode = ShadowCastingMode.Off;
            _railings = new Mesh { name = "railings" };
            Draw("Railings", _railings, paints, OpenAir);
            _railingsIndoors = new Mesh { name = "railings indoors" };
            Draw("Railings indoors", _railingsIndoors, paints, Indoors);
            _props = new Mesh { name = "props" };
            _props.MarkDynamic();
            Draw("Props", _props, paints, OpenAir);
            _propsIndoors = new Mesh { name = "props indoors" };
            _propsIndoors.MarkDynamic();
            Draw("Props indoors", _propsIndoors, paints, Indoors);
            if (layout.Structure != null)
            {
                _water = new InnerWater(layout.Structure);
                _cells = new CellMap(layout.Structure);
                _propBuilder.Indoors = ShipDrawing.Indoors(layout);
                _propBuilder.Indoor = _propIndoorBuilder;
                _railingBuilder.Indoors = _propBuilder.Indoors;
                _railingBuilder.Indoor = _railingIndoorBuilder;

                // The sea is not drawn over what stands inside her either: a rail, a crate.
                _railingBuilder.Excluder = _railingUnsea;
                _propBuilder.Excluder = _propUnsea;
                _railingsUnsea = new Mesh { name = "railings' sea excluder" };
                Draw("Railings' sea excluder", _railingsUnsea, new[] { excluder }, OpenAir).shadowCastingMode = ShadowCastingMode.Off;
                _propsUnsea = new Mesh { name = "props' sea excluder" };
                _propsUnsea.MarkDynamic();
                Draw("Props' sea excluder", _propsUnsea, new[] { excluder }, OpenAir).shadowCastingMode = ShadowCastingMode.Off;
                // The water's own materials, so the drift of its ripples is not written into the assets.
                _waters = new Material[innerWater.Length];
                for (int paint = 0; paint < innerWater.Length; paint++)
                {
                    _waters[paint] = new Material(innerWater[paint]);
                }

                Draw("Inner water", _water.Mesh, _waters, Indoors).shadowCastingMode = ShadowCastingMode.Off;
                Weather(layout.Structure);
            }

            Fittings? fittings = kit != null ? new Fittings(kit, layout) : null;
            _lamps = new ShipLamps(layout, _ship, globe, excluder, fittings);
            if (fittings != null)
            {
                ShipFittings.Dress(fittings);
                fittings.Into(_ship);
                Debug.Log(fittings.Told());
            }

            Mesh capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            _bodies = new Renderer[config.Seats];
            _bodiesUnsea = new Renderer[config.Seats];
            for (int seat = 0; seat < config.Seats; seat++)
            {
                GameObject made = new GameObject("Seat " + seat, typeof(MeshFilter), typeof(MeshRenderer));
                made.transform.SetParent(transform, false);
                made.GetComponent<MeshFilter>().sharedMesh = capsule;
                MeshRenderer drawn = made.GetComponent<MeshRenderer>();
                drawn.sharedMaterial = body;
                MaterialPropertyBlock coat = new MaterialPropertyBlock();
                coat.SetColor(BaseColor, Coats[seat % Coats.Length]);
                drawn.SetPropertyBlock(coat);
                _bodies[seat] = drawn;

                // A body inside her keeps the sea off itself: the same capsule, a little larger.
                GameObject keep = new GameObject("Sea excluder", typeof(MeshFilter), typeof(MeshRenderer));
                keep.transform.SetParent(made.transform, false);
                keep.transform.localScale = Vector3.one * 1.02f;
                keep.GetComponent<MeshFilter>().sharedMesh = capsule;
                MeshRenderer kept = keep.GetComponent<MeshRenderer>();
                kept.sharedMaterial = excluder;
                kept.shadowCastingMode = ShadowCastingMode.Off;
                _bodiesUnsea[seat] = kept;
            }

            if (figures != null && !loop.Arguments.Capsules)
            {
                _figures = new SeatFigures(figures, transform, config.Seats);
            }

            eyes.nearClipPlane = Near;
        }

        /// <summary>Milliseconds the last frame's drawing of the match took: its meshes, not the renderer.</summary>
        public float DrawnMs { get; private set; }

        private readonly System.Diagnostics.Stopwatch _drawn = new System.Diagnostics.Stopwatch();

        private void LateUpdate()
        {
            _drawn.Restart();
            Drawn();
            DrawnMs = (float)_drawn.Elapsed.TotalMilliseconds;
        }

        private void Drawn()
        {
            MatchRunner? runner = loop.Runner;
            if (runner == null || _ship == null)
            {
                return;
            }

            Dictionary<string, object> previous = loop.Previous;
            Dictionary<string, object> current = loop.Current;
            float alpha = loop.Alpha;
            ShipPose then = runner.Sim.Schedule.PoseAt((int)previous["tick"]);
            ShipPose now = runner.Sim.Schedule.PoseAt((int)current["tick"]);
            Place(then.OfPiece(0), now.OfPiece(0), alpha, out Vector3 shipAt, out Quaternion shipTurn);
            _ship.SetPositionAndRotation(shipAt, shipTurn);
            ShowRailings(runner.Sim.Config.Ship, runner.Sim.Config.Rules.RailingHeight, current, now);
            if (_water != null && now.Levels.Length != 0)
            {
                double[] levels = new double[now.Levels.Length];
                for (int cell = 0; cell < levels.Length; cell++)
                {
                    double before = cell < then.Levels.Length ? then.Levels[cell] : now.Levels[cell];
                    levels[cell] = before + ((now.Levels[cell] - before) * alpha);
                }

                _water.Show(levels, shipAt, shipTurn);
            }

            _propBuilder.Clear();
            _propIndoorBuilder.Clear();
            _propUnsea.Clear();
            ShipDrawing.Props(
                _propBuilder,
                runner.Sim.Config.Ship,
                (List<Dictionary<string, object>>)previous["props"],
                (List<Dictionary<string, object>>)current["props"],
                alpha);
            _propBuilder.Into(_props);
            _propIndoorBuilder.Into(_propsIndoors);
            if (_propsUnsea != null)
            {
                _propUnsea.Into(_propsUnsea);
            }
            if (_lamps != null && _lampsTick != (int)current["tick"])
            {
                _lampsTick = (int)current["tick"];
                _lamps.Show(now);
            }

            ShowSeats(runner.Sim.Config.Rules, previous, current, then, now, alpha);

            // Indoors' look comes in as the eye goes into a cell of hers, and goes as it leaves.
            bool inside = _cells != null && _cells.CellAt(EyeInShip) != CellMap.None;
            _within = Mathf.MoveTowards(_within, inside ? 1f : 0f, Time.unscaledDeltaTime / IndoorsSeconds);
            if (indoors != null)
            {
                indoors.weight = Mathf.SmoothStep(0f, 1f, _within);
            }

            // The foam under her lies on the sea where she is, turned as she heads.
            if (wash != null)
            {
                Vector3 under = _ship.TransformPoint(new Vector3(0f, 0f, _middle));
                Vector3 heading = Vector3.ProjectOnPlane(_ship.forward, Vector3.up);
                wash.transform.SetPositionAndRotation(
                    new Vector3(under.x, 0f, under.z),
                    heading.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(heading, Vector3.up) : Quaternion.identity);
            }

            foreach (Material water in _waters)
            {
                water.SetTextureOffset(BaseColorMap, RippleDrift * Time.time);
                water.SetTextureOffset(DetailMap, RippleDriftOver * Time.time);
            }
        }

        /// <summary>
        /// The rust along her waterline: one decal thrown across her from side to side, over a
        /// band of her shell about the line she floats at as built, its tiles square.
        /// </summary>
        private void Weather(ShipStructure structure)
        {
            if (waterline == null)
            {
                return;
            }

            HullSection first = structure.Sections[0];
            HullSection last = structure.Sections[structure.Sections.Count - 1];
            double aft = first.X - (first.Length * 0.5);
            double fore = last.X + (last.Length * 0.5);
            double beam = 0.0;
            foreach (HullSection section in structure.Sections)
            {
                foreach (Vec2 point in section.Outline)
                {
                    beam = Math.Max(beam, Math.Abs(point.X));
                }
            }

            float length = (float)(fore - aft) + 1f;
            float height = RustBelow + RustAbove;
            _middle = (float)((aft + fore) * 0.5);
            if (wash != null)
            {
                wash.regionSize = new Vector2((float)(beam * 2.0) + WashBeyond, length + WashBeyond);
            }

            GameObject made = new GameObject("Waterline rust");
            made.transform.SetParent(_ship, false);
            made.transform.localPosition = Axes.Point((aft + fore) * 0.5, structure.WaterlineY + ((RustAbove - RustBelow) * 0.5), 0.0);
            made.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            DecalProjector decal = made.AddComponent<DecalProjector>();
            decal.material = waterline;
            decal.size = new Vector3(length, height, (float)(beam * 2.0) + 1f);
            decal.pivot = Vector3.zero;
            decal.uvScale = new Vector2(Mathf.Round(length / height), 1f);
            decal.decalLayerMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)Weathered;
            decal.startAngleFade = 60f;
            decal.endAngleFade = 88f;
        }

        /// <summary>Where a pose between two has her — or a piece of her — in the world.</summary>
        private static void Place(ShipPose then, ShipPose now, float alpha, out Vector3 at, out Quaternion turn)
        {
            at = Vector3.Lerp(Axes.Point(then.Transform.Origin), Axes.Point(now.Transform.Origin), alpha);
            turn = Quaternion.Slerp(Axes.Rotation(then.Transform.Basis), Axes.Rotation(now.Transform.Basis), alpha);
        }

        /// <summary>Her railings again whenever one more is gone: the pose's failed ones and those the match has broken.</summary>
        private void ShowRailings(ShipLayout layout, double railingHeight, Dictionary<string, object> current, ShipPose now)
        {
            int before = _gone.Count;
            _gone.UnionWith(now.BrokenRailings);
            _gone.UnionWith(MatchState.BrokenIn((double[])current["railing_hp"]));
            if (_railingsDrawn && _gone.Count == before)
            {
                return;
            }

            _railingsDrawn = true;
            _railingBuilder.Clear();
            _railingIndoorBuilder.Clear();
            _railingUnsea.Clear();
            ShipDrawing.Railings(_railingBuilder, layout, railingHeight, _gone);
            _railingBuilder.Into(_railings);
            _railingIndoorBuilder.Into(_railingsIndoors);
            if (_railingsUnsea != null)
            {
                _railingUnsea.Into(_railingsUnsea);
            }
        }

        /// <summary>
        /// Every seat still in where the snapshots have it, in the space of its piece of her,
        /// standing up the frame its piece stands in (Faces.Up); and the eyes in the seat looked
        /// out of, or at the station.
        /// </summary>
        private void ShowSeats(
            BrawlRules rules,
            Dictionary<string, object> previous,
            Dictionary<string, object> current,
            ShipPose then,
            ShipPose now,
            float alpha)
        {
            List<Dictionary<string, object>> seatsThen = (List<Dictionary<string, object>>)previous["seats"];
            List<Dictionary<string, object>> seatsNow = (List<Dictionary<string, object>>)current["seats"];
            int eyeSeat = Station == null ? EyeSeat(seatsNow) : -1;
            Vector3 eye = eyes.transform.position;
            if (Station is { } station)
            {
                eye = StationInWorld
                    ? Look(Vector3.zero, Quaternion.identity, (int)Faces.Up.Deck, station, StationYaw, StationPitch)
                    : Look(_ship.position, _ship.rotation, (int)Faces.Up.Deck, station, StationYaw, StationPitch);
            }

            for (int index = 0; index < seatsNow.Count && index < _bodies.Length; index++)
            {
                Dictionary<string, object> entryNow = seatsNow[index];
                Dictionary<string, object> entryThen = seatsThen[index];
                int piece = (int)entryNow["piece"];
                int up = MatchState.UpOf(current, entryNow);
                bool moved = piece != (int)entryThen["piece"];
                bool turned = moved || up != MatchState.UpOf(previous, entryThen);
                Place(then.OfPiece(piece), now.OfPiece(piece), alpha, out Vector3 pieceAt, out Quaternion pieceTurn);
                Vec3 feet = moved
                    ? (Vec3)entryNow["pos"]
                    : ((Vec3)entryThen["pos"]).Lerp((Vec3)entryNow["pos"], alpha);
                double facing = (double)entryNow["facing"];
                if (!turned)
                {
                    double from = (double)entryThen["facing"];
                    facing = from + (SimMath.AngleDifference(from, facing) * alpha);
                }

                if (index == eyeSeat)
                {
                    bool local = index == loop.LocalSeat && loop.Local != null;
                    eye = Look(
                        pieceAt, pieceTurn, up, feet, local ? loop.Local!.Yaw : facing, local ? loop.Local!.Pitch : 0.0);
                }

                // A body is as tall as the sim has it where it is: on all fours in a crawl space,
                // so nothing of it stands up through the deck over it.
                MatchSim sim = loop.Runner!.Sim;
                Vec3 inFrame = Faces.ToShip(up).Transposed() * feet;
                float tall = (float)rules.HeightAt((piece == 0 ? sim.Faces : sim.Pieces.Faces(piece)).Surfaces(up), inFrame);
                Renderer drawn = _bodies[index];
                bool shown = !(bool)entryNow["out"] && index != eyeSeat;
                drawn.enabled = shown && _figures == null;
                bool within = _cells != null && _cells.CellAt(feet + new Vec3(0.0, tall * 0.5, 0.0)) != CellMap.None;
                drawn.renderingLayerMask = within ? Indoors : OpenAir;
                _bodiesUnsea[index].enabled = shown && within;
                Quaternion stands = pieceTurn * Axes.Rotation(Faces.ToShip(up) * new Basis(Vec3.Up, -facing));
                Transform placed = drawn.transform;
                Vector3 stood = pieceAt + (pieceTurn * Axes.Point(feet));
                placed.SetPositionAndRotation(stood + (stands * Vector3.up * (tall * 0.5f)), stands);
                placed.localScale = new Vector3(
                    (float)rules.BodyRadius / CapsuleRadius,
                    tall / CapsuleHeight,
                    (float)rules.BodyRadius / CapsuleRadius);
                if (_figures != null && shown)
                {
                    float sea = up == (int)Faces.Up.Deck ? (float)(now.OfPiece(piece).WaterHeight(feet) - feet.Y) : (float)rules.SwimDepth;
                    _figures.Show(
                        index, stood, stands, within ? Indoors : OpenAir, entryNow, tall < (float)rules.BodyHeight,
                        Mathf.Clamp(sea, 0.6f, (float)rules.BodyHeight), Time.deltaTime);
                }
                else
                {
                    _figures?.Hide(index);
                }
            }

            _figures?.Stage(
                _ship,
                Staged ?? (IReadOnlyList<SeatFigures.Staged>)Array.Empty<SeatFigures.Staged>(),
                point => _cells != null && _cells.CellAt(point) != CellMap.None,
                (float)rules.SwimDepth);

            // A body the eyes stand inside is not drawn: it would fill the view with its inside.
            for (int index = 0; index < _bodies.Length; index++)
            {
                Renderer drawn = _bodies[index];
                Vector3 offset = eye - drawn.transform.position;
                Vector3 along = drawn.transform.up;
                Vector3 across = offset - (along * Vector3.Dot(offset, along));
                if (across.magnitude < (float)rules.BodyRadius + Near + 0.1f
                    && Mathf.Abs(Vector3.Dot(offset, along)) < (float)rules.BodyHeight)
                {
                    drawn.enabled = false;
                    _bodiesUnsea[index].enabled = false;
                    _figures?.Hide(index);
                }
            }

            // The sea's underwater look is on only where the sim has the eye in the sea, in no
            // cell of hers: a cell's water is its own.
            sea.underWater = _cells == null || _cells.CellAt(EyeInShip) == CellMap.None;
        }

        /// <summary>The seat looked out of: the player's while it is in, else the first seat still in; -1 for none.</summary>
        private int EyeSeat(List<Dictionary<string, object>> seats)
        {
            if (Watched >= 0 && Watched < seats.Count && !(bool)seats[Watched]["out"])
            {
                return Watched;
            }

            if (loop.LocalSeat >= 0 && !(bool)seats[loop.LocalSeat]["out"])
            {
                return loop.LocalSeat;
            }

            for (int index = 0; index < seats.Count; index++)
            {
                if (!(bool)seats[index]["out"])
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// Looks from the eye of feet in the space of a piece of her standing at a place in the
        /// world, along a yaw in the plane of the faces a frame has as floors and a pitch above
        /// the horizon: the eye stands over the feet along the world's up, and the horizon stays
        /// level while her deck tilts round it. Where the eye is, in the world.
        /// </summary>
        private Vector3 Look(Vector3 pieceAt, Quaternion pieceTurn, int up, Vec3 feet, double yaw, double pitch)
        {
            Vector3 ahead = pieceTurn * Axes.Point(Faces.ToShip(up) * Axes.Ahead(yaw));
            float heading = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
            Vector3 eye = pieceAt + (pieceTurn * Axes.Point(feet)) + (Vector3.up * EyeHeight);
            eyes.transform.SetPositionAndRotation(eye, Quaternion.Euler(-(float)pitch * Mathf.Rad2Deg, heading, 0f));
            eyes.fieldOfView = Camera.HorizontalToVerticalFieldOfView(HorizontalFov, eyes.aspect);
            EyeInShip = Axes.ToSim(Quaternion.Inverse(_ship.rotation) * (eye - _ship.position));
            return eye;
        }

        private MeshRenderer Draw(string named, Mesh mesh, Material[] materials, uint layers)
        {
            GameObject made = new GameObject(named, typeof(MeshFilter), typeof(MeshRenderer));
            made.transform.SetParent(_ship, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterials = materials;
            drawn.renderingLayerMask = layers;
            return drawn;
        }
    }
}
