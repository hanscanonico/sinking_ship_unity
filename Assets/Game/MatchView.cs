using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using Unity.Profiling;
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
    /// the decks that collapse, StructureView's. A hull that parts (SH33) is drawn piece by
    /// piece: every piece the schedule has — the whole ship first — is made at load from its
    /// own layout, hers cut to its stretch (Pieces.Layout), under a node of its own that
    /// follows its own pose, with its own railings, crates, water, lamps and fittings; a piece
    /// is shown while she stands in it (ShipPose.Standing). What the other views draw hangs
    /// under the node of the piece it is on (Hang).
    /// </summary>
    public sealed class MatchView : MonoBehaviour
    {
        /// <summary>How high over its feet a seat's eyes are, along the world's up, where they have the room: lower under what is low over them (EyeDuck).</summary>
        public const float EyeHeight = (float)EyeClearance.EyeHeight;

        /// <summary>The field of view across the window, so a wider window shows more to the sides.</summary>
        public const float HorizontalFov = 90f;

        /// <summary>Close enough that a wall a body is pinned against, its radius away, is never cut.</summary>
        public const float Near = 0.05f;

        /// <summary>The whole ship's node, which follows her pose: what is drawn in her ship space is made under it (Hang). Null before Start.</summary>
        public Transform? Ship => _ship;

        /// <summary>
        /// The piece of her standing now whose stretch holds an x along her (Pieces.PieceAt):
        /// the whole ship, 0, while she is whole; -1 between two pieces.
        /// </summary>
        public int PieceAt(double x)
        {
            return loop.Sim == null || _standing.Length == 1 ? _standing[0] : loop.Sim.Pieces.PieceAt(_standing, x);
        }

        /// <summary>
        /// The piece of her standing now that an x along her lies along (FxPieces.Along): never
        /// none, as PieceAt is between two torn ends — a point there goes with the fore piece.
        /// </summary>
        public int PieceAlong(double x)
        {
            return loop.Sim == null || _standing.Length == 1 ? _standing[0] : FxPieces.Along(_standing, loop.Sim.Schedule, x);
        }

        /// <summary>The node a piece of her is drawn under, which follows its pose; null for none.</summary>
        public Transform? PieceNode(int piece)
        {
            return piece >= 0 && piece < _pieces.Count ? _pieces[piece].Holder : null;
        }

        /// <summary>
        /// Hangs something drawn in her ship space under the node of a piece of her, keeping
        /// where it is in that space: it goes where the piece goes. -1 leaves it where it hangs.
        /// </summary>
        public void Hang(Transform drawn, int piece)
        {
            if (piece < 0 || piece >= _pieces.Count || drawn.parent == _pieces[piece].Holder)
            {
                return;
            }

            drawn.SetParent(_pieces[piece].Holder, false);
        }

        /// <summary>Unity's capsule mesh: two high, one across.</summary>
        private const float CapsuleHeight = 2f;
        private const float CapsuleRadius = 0.5f;

        /// <summary>
        /// The rendering layers of what stands in the open air, and of what is inside her: the
        /// second layer, Inside, is the one the sky does not light (the volume profile's
        /// indirect lighting controller) and the one her lamps do, so her rooms are as dark as
        /// their lamps and the sun down a hatch leave them. The third, Weathered, is what
        /// the decal of rust along her waterline lies on: her body in the open air. The
        /// fourth, Trodden, is what a brace's scuffs lie on (BrawlMarks): her body, indoors and out.
        /// </summary>
        public const uint OpenAir = 1;
        public const uint Inside = 2;
        public const uint Indoors = OpenAir | Inside;
        public const uint Weathered = 4;
        public const uint Trodden = 8;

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
        [Tooltip("White water, mist and foam: lit, see-through, its strength its colour's alpha (GashFx).")]
        private Material? spray = null;

        [SerializeField]
        [Tooltip("Drops of white water: as the spray, round (GashFx).")]
        private Material? drops = null;

        [SerializeField]
        [Tooltip("Puffs of mist, steam and soot: as the spray, its picture the smoke's trail sheet, thinning as they age (GashFx.Thinned).")]
        private Material? puffs = null;

        /// <summary>What the sinking shows (SinkingFx); null without the spray's material.</summary>
        private SinkingFx? _fx;
        private LensDrops? _lens;

        /// <summary>The scuffs a bracing body's boots leave on her decks (BrawlMarks).</summary>
        private BrawlMarks? _marks;

        [SerializeField]
        [Tooltip("One material per ShipPaint, in its order.")]
        private Material[] paints = Array.Empty<Material>();

        [SerializeField]
        [Tooltip("The water inside her, one material per InnerWater paint: shallow, deep, a front's lip.")]
        private Material[] innerWater = Array.Empty<Material>();

        [SerializeField]
        [Tooltip("Water pouring through an opening inside her and the froth on her water (InnerPours): each sheet takes a copy.")]
        private Material? pour;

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
        [Tooltip("The volume of the look under the water in one of her cells (EyeWater): on while the eye is under it.")]
        private Volume? underCellWater;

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

        /// <summary>The arms of the seat looked out of, from its own eyes (FirstPersonArms); null where seats are capsules.</summary>
        private FirstPersonArms? _arms;

        /// <summary>The arms' move for a picture from a station, out of the player's seat's look, or null: the capture sweep's.</summary>
        public ArmMove? StagedArms { get; set; }

        /// <summary>Whose look the staged arms are drawn in, or null for the player's seat's.</summary>
        public int? StagedArmsSeat { get; set; }

        /// <summary>
        /// While set, her hanging globes are held swung so many degrees athwart her, as at the
        /// height of a lurch (ShipLamps.Hold), for a picture: a held match stands still, and a
        /// swing dies away in the seconds a capture settles.
        /// </summary>
        public float? StagedSwing { get; set; }

        /// <summary>The eyes' kick for a shove landed or taken and their shake for the sinking (ViewKick).</summary>
        private readonly ViewKick _kick = new ViewKick();

        /// <summary>How high the eye looked through stands over its feet, ducked under what is low over it (the Rust game's ADR 0079).</summary>
        private readonly EyeDuck _duck = new EyeDuck();

        /// <summary>The iceberg she strikes, or null for a match without one.</summary>
        private Iceberg? _iceberg;

        /// <summary>Whose eyes the view is in once the player is out, or for a watcher: made with the match's stats.</summary>
        private SpectateOrder? _spectate;

        /// <summary>
        /// A place to look from instead of a seat's — feet in ship space, a look yaw from her
        /// bow toward starboard and a pitch, in radians —, or null: the capture sweep's.
        /// </summary>
        public Vec3? Station { get; set; }

        public double StationYaw { get; set; }

        public double StationPitch { get; set; }

        /// <summary>Whether the station is a point of the world — the observer's, off her — and not of ship space.</summary>
        public bool StationInWorld { get; set; }

        /// <summary>Whether the station's eye ducks under what is low over it as a seat standing still there would (EyeDuck); else it stands EyeHeight over its feet, as every shot's has.</summary>
        public bool StationDucks { get; set; }

        /// <summary>The seat looked out of while it is in, whoever plays; -1 for the player's: the capture sweep's.</summary>
        public int Watched { get; set; } = -1;

        /// <summary>The seat whose eyes the view was last drawn from; -1 for none, as from a station (MatchHud).</summary>
        public int EyeSeatShown { get; private set; } = -1;

        /// <summary>How high over its feet that seat's eye was last drawn: EyeHeight, or ducked under what is low over it (EyeDuck).</summary>
        public double EyeDucked { get; private set; } = EyeClearance.EyeHeight;

        /// <summary>The views detached from a seat's eyes — the observer's and the free camera (ViewCameras) —; null in the menu.</summary>
        public ViewCameras? Cameras { get; private set; }

        /// <summary>The seat the view watches: whose eyes it is in, or the one a detached view follows; -1 for none.</summary>
        public int Viewed { get; private set; } = -1;

        /// <summary>Whether the view was last drawn from a detached camera (Cameras) rather than a seat's eyes or a station.</summary>
        public bool Detached { get; private set; }

        /// <summary>Where each seat's feet were last drawn, in the world on the sim's axes: what a detached view follows.</summary>
        private Vec3[] _feetDrawn = Array.Empty<Vec3>();

        /// <summary>Where a seat's feet were last drawn, in the world; the world's origin for a seat there is none of.</summary>
        public Vector3 FeetDrawn(int seat)
        {
            return seat >= 0 && seat < _feetDrawn.Length ? Axes.Point(_feetDrawn[seat]) : Vector3.zero;
        }

        /// <summary>
        /// A piece of her as drawn: its layout, the node that follows its pose, and what is
        /// made again on a tick — its railings as they go, its crates — with its water and lamps.
        /// </summary>
        private sealed class Piece
        {
            /// <summary>What dressing its fittings took on a worker, family by family (LoadClock).</summary>
            public LoadClock.Parts? Dressed;

            /// <summary>Where its deck lights hang, worked out on a worker as its body is (BeginWorkers); taken as they are hung.</summary>
            public Task<List<DeckLightPlaces.Light>>? DeckPlaces;

            /// <summary>The tiles its open decks are lidded in (DeckLids.Tiles), worked out on a worker as its body is (BeginWorkers); taken as they are lidded.</summary>
            public Task<List<Vector3[]>>? LidTiles;

            /// <summary>Where its lamps hang (ShipLamps.Plan), worked out on a worker as its body is (BeginWorkers); taken as they are hung.</summary>
            public Task<ShipLamps.Planned>? LampPlan;

            public int Index;
            public ShipLayout Layout = null!;
            public Transform Holder = null!;
            /// <summary>Its railings in bins along it (RailingBins), each bin's meshes, out on deck, indoors and in the sea's excluder (none where it keeps no sea off), at its index.</summary>
            public RailingBins Bins = null!;
            public readonly List<Mesh> Railings = new List<Mesh>();
            public readonly List<MeshRenderer> RailingsDrawn = new List<MeshRenderer>();
            public readonly List<Mesh> RailingsIndoors = new List<Mesh>();
            public readonly List<MeshRenderer> RailingsIndoorsDrawn = new List<MeshRenderer>();
            public readonly List<Mesh> RailingsUnsea = new List<Mesh>();

            /// <summary>Whether its railings have been drawn once.</summary>
            public bool RailingsShown;
            public readonly MeshBuilder RailingBuilder = new MeshBuilder(ShipDrawing.Paints);
            public readonly MeshBuilder RailingIndoorBuilder = new MeshBuilder(ShipDrawing.Paints);
            public readonly MeshBuilder RailingUnsea = new MeshBuilder(1);
            /// <summary>Its props, PropsChunk to a mesh, each made again only when one of its own is drawn elsewhere.</summary>
            public readonly List<PropChunk> PropChunks = new List<PropChunk>();

            /// <summary>The pieces standing when its props were last made.</summary>
            public int[] PropsStanding = Array.Empty<int>();
            public ShipLamps? Lamps;
            public FurnaceFires? Fires;
            public DeckLights? DeckLights;
            public InnerWater? Water;
            public WaistLids? Waist;
            public DeckLids? Decks;
            public InnerPours? Pours;
            public BrokenGlass? Glass;
            public LitPanes? LitPanes;
            public WindowDaylight? Daylight;
            public EyeReflection? Reflection;
            public CellMap? Cells;

            /// <summary>What of it is left undrawn far from the eye (FarCull).</summary>
            public FarCull? Far;

            /// <summary>Whether its lamps' kept shadows are to be drawn again this frame: a crate of it moved or came to rest, a rail of it went.</summary>
            public bool Recache;

            /// <summary>Halfway along it, in ship space: where the foam under her lies while it is the first piece standing.</summary>
            public float Middle;
        }

        private Transform _ship = null!;
        private readonly List<Piece> _pieces = new List<Piece>();
        private int[] _standing = { 0 };
        private Renderer[] _bodiesUnsea = Array.Empty<Renderer>();

        /// <summary>Her railings gone, by her own numbers: the pose's failed ones and those the match has broken.</summary>
        private readonly HashSet<int> _gone = new HashSet<int>();

        /// <summary>How many of her decks had collapsed when her railings were last drawn.</summary>
        private int _collapsedDrawn;
        private bool _railingsDrawn;
        private int _lampsTick = -1;
        private CellMap? _cells;

        /// <summary>
        /// Whether a point of hers is indoors as her faces are sorted (ShipDrawing.Indoors): in a
        /// cell, not an open well, and not the strip under a roof's eaves outside its walls. A
        /// person is lit by it as the deck under it is: a person in the open air by the sky,
        /// however near a deckhouse's wall it stands (#234).
        /// </summary>
        private Func<Vector3, bool>? _indoors;
        private Renderer[] _bodies = Array.Empty<Renderer>();
        private Material[] _waters = Array.Empty<Material>();
        private float _within;

        /// <summary>The moment of the match last drawn, and how far on from it this frame's is, in seconds: what her bursts of air age by (InnerPours).</summary>
        private double _pouredAt;
        private float _poured;
        private const double MostPoured = 0.1;

        /// <summary>The look under a cell's water (EyeWater), and the light the eye lends a room gone dark (EyeFill).</summary>
        private EyeWater? _eyeWater;
        private EyeFill? _eyeFill;

        /// <summary>Whether the eye is under its cell's water, and how much of its light the eye's fill lends now: what a capture says of itself.</summary>
        public bool EyeUnderCellWater => _eyeWater?.Under ?? false;
        public float EyeFillShare => _eyeFill?.Shown ?? 0f;

        /// <summary>The piece of her the eyes look from, which EyeInShip is in the space of.</summary>
        private int _eyePiece;

        /// <summary>The ship point the eyes look from, and where that is in the world: what a capture says of itself.</summary>
        public Vec3 EyeInShip { get; private set; }

        /// <summary>
        /// Whether all of her is made, and the match free to go on (MatchLoop.Loading): until
        /// then nothing of her is drawn, and a capture or a play driver waits on it.
        /// </summary>
        /// <summary>
        /// Her fittings' meshes, kept by what they hold for every piece of her to draw again
        /// (MeshShare): a piece's stretch away from its cuts holds what the whole ship's did.
        /// </summary>
        private readonly MeshShare _share = new MeshShare();

        public bool Ready { get; private set; }

        /// <summary>The frame the whole of her body was worked out over (Bodywork.Frame), kept till what is drawn apart of her is made over it too.</summary>
        private ShipDrawing.BodyFrame? _wholeFrame;

        /// <summary>The frame she was made ready in (Time.frameCount), or -1 before: her first drawn.</summary>
        public int ReadyFrame { get; private set; } = -1;

        /// <summary>How much of her is made, 0 to 1, for the hold the HUD shows meanwhile.</summary>
        public float Built { get; private set; }

        /// <summary>
        /// The longest her making runs in a frame before it lets the frame go, in milliseconds:
        /// a Titanic took minutes in one frame, the window not answering all the while, so
        /// Windows called her hung (#298). A small ship is made in a frame or two still.
        /// </summary>
        public const double SliceMs = 50.0;

        private readonly System.Diagnostics.Stopwatch _slice = new System.Diagnostics.Stopwatch();

        /// <summary>Whether her making has run its slice of this frame.</summary>
        private bool Due()
        {
            return _slice.Elapsed.TotalMilliseconds >= SliceMs;
        }

        /// <summary>What her drawing has begun on workers for the match it draws (BeginWorkers, DrawingWork), and that match.</summary>
        private DrawingWork? _begun;
        private MatchSim? _begunFor;

        /// <summary>
        /// Begins on workers what her drawing works out of a match apart from Unity's objects
        /// (DrawingWork) — each piece's body, the whole of her and each piece she parts into, the
        /// bulk of a large ship's load; each piece's fittings, the whole of her taken as dressed
        /// ahead where she was (FittingsAhead); and where each piece's deck lights and lamps hang
        /// and the tiles its open decks are lidded in —, and gives what is done once all of it is.
        /// Taken as worked out ahead where it was, in the menu, for that very match
        /// (DrawingAhead): a Titanic's body is near five seconds on every worker, and a Play
        /// from the menu waited on it (#312). Else begun here by MatchLoop as soon as her match's
        /// shapes are warmed, while the rest of her match is made and the scene's other parts
        /// start: a Titanic's workers stood idle through those two seconds and more; begun before
        /// the warming, they took the main thread's cores from it, and it took twice as long.
        /// Begun again on the same match, nothing more is begun; Start takes it, or begins it.
        /// </summary>
        public Task BeginWorkers(MatchSim sim)
        {
            if (_begun != null && ReferenceEquals(_begunFor, sim))
            {
                return _begun.All;
            }

            DrawingWork? ahead = DrawingAhead.Take(sim.Config);
            DrawingWork begun;
            if (ahead != null)
            {
                kit?.Load();
                ahead.Dress(kit, sim.Config.Rules);
                begun = ahead;
                LoadClock.Mark("her drawing taken as worked out ahead, " + ahead.Said());
            }
            else
            {
                begun = DrawingWork.Begin(kit, sim);
                LoadClock.Mark("her bodies begun on workers, " + begun.Layouts.Count + (begun.Layouts.Count == 1 ? " piece" : " pieces"));
            }

            _begun = begun;
            _begunFor = sim;
            return begun.All;
        }

        private IEnumerator Start()
        {
            if (loop.Sim == null)
            {
                Ready = true;
                yield break;
            }

            // The match waits for her: its countdown begins once she stands to be seen.
            loop.Loading = true;
            _slice.Restart();
            LoadClock.Mark("the scene's other parts begun");
            MatchConfig config = loop.Sim.Config;
            ShipLayout layout = config.Ship;
            _eyeWater = new EyeWater(underCellWater);
            _eyeFill = new EyeFill(eyes.transform);

            // Which of her decks the sea can wet, asked of every patch of every one of them, worked
            // out on a worker while she is made and taken with her effects (DeckWetness): two
            // tenths of a second of her first frame shown, where it was worked out (#312).
            SinkSchedule schedule = loop.Sim.Schedule;
            Task<DeckWetness>? wetting = spray != null && drops != null ? Task.Run(() => new DeckWetness(layout, schedule)) : null;
            if (layout.Structure != null)
            {
                _cells = new CellMap(layout.Structure);
                _indoors = ShipDrawing.Indoors(layout);

                // The water's own materials, so the drift of its ripples is not written into the assets.
                _waters = new Material[innerWater.Length];
                for (int paint = 0; paint < innerWater.Length; paint++)
                {
                    _waters[paint] = new Material(innerWater[paint]);
                }

                Wash(layout.Structure);
                LoadClock.Mark("her cells, rooms indoors and wash found");
            }

            // Her pieces' bodies and fittings, begun on workers as soon as her sinking was made
            // (BeginWorkers), taken here: the rest of a piece, made of Unity's objects, is made
            // here in order as its body comes.
            BeginWorkers(loop.Sim);
            DrawingWork begun = _begun!;
            _begun = null;
            _begunFor = null;
            if (!loop.InMenu)
            {
                // A match loaded lets go of any drawing worked out ahead it did not take: none
                // other is played on it (DrawingAhead).
                DrawingAhead.Drop();
            }

            int count = begun.Layouts.Count;
            List<ShipLayout> layouts = begun.Layouts;
            List<Task<Bodywork>?> bodies = begun.Bodies;
            List<Task<(Fittings Dressed, LoadClock.Parts Took)>?> dressings = begun.Dressings;
            List<Task<List<DeckLightPlaces.Light>>?> deckPlaces = begun.DeckPlaces;
            List<Task<List<Vector3[]>>?> lidTiles = begun.LidTiles;
            List<Task<ShipLamps.Planned>?> lampPlans = begun.LampPlans;
            double[] workedMs = begun.WorkedMs;
            LoadClock.Mark("her drawing begun, " + count + (count == 1 ? " piece" : " pieces"));

            // Each piece begun as its body comes, whichever comes first, and the pieces being made
            // stepped in turn, a frame's share at a time, the frames going on meanwhile: the main
            // thread makes one while another's fittings are dressed on a worker (Make), and the
            // pieces she parts into, worked out long before the whole of her, are made meanwhile
            // (#312). A body let go once its piece is begun; the pieces kept in their order once
            // all are made.
            List<(Piece Piece, IEnumerator Steps, LoadClock.Parts Took)> making = new List<(Piece Piece, IEnumerator Steps, LoadClock.Parts Took)>();
            int[] frames = new int[count];
            int finished = 0;

            // The frames her making took, how long the engine's frames ran between its slices,
            // and how many of them had nothing of her to make, waiting on her bodies (#312).
            int framesMaking = 0;
            int framesWaiting = 0;
            System.Diagnostics.Stopwatch between = new System.Diagnostics.Stopwatch();
            while (finished < count)
            {
                for (int index = 0; index < count; index++)
                {
                    if (bodies[index] == null || !bodies[index]!.IsCompleted)
                    {
                        continue;
                    }

                    making.Add(Begin(index, layouts[index], bodies[index]!.Result, workedMs[index], dressings[index], deckPlaces[index], lidTiles[index], lampPlans[index]));
                    dressings[index] = null;
                    deckPlaces[index] = null;
                    lidTiles[index] = null;
                    lampPlans[index] = null;
                    bodies[index] = null;
                }

                for (int at = 0; at < making.Count; at++)
                {
                    (Piece piece, IEnumerator steps, LoadClock.Parts took) = making[at];
                    took.Resume();
                    if (steps.MoveNext())
                    {
                        frames[piece.Index]++;
                        continue;
                    }

                    LoadClock.Mark("piece " + piece.Index + " made over " + frames[piece.Index] + " frames, "
                        + took.Total().ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " ms of main thread: " + took
                        + (piece.Dressed != null ? "; its fittings dressed on a worker in "
                            + piece.Dressed.Total().ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " ms: " + piece.Dressed : string.Empty));
                    _pieces.Add(piece);
                    making.RemoveAt(at--);
                    finished++;
                    Built = (float)finished / (count + 1);
                }

                if (finished < count)
                {
                    framesMaking++;
                    framesWaiting += making.Count == 0 ? 1 : 0;
                    between.Start();
                    yield return null;
                    between.Stop();
                    _slice.Restart();
                }
            }

            LoadClock.Mark("her pieces made over " + framesMaking + " frames, " + framesWaiting + " of them waiting on her bodies; the engine's frames between "
                + between.Elapsed.TotalMilliseconds.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " ms");

            _pieces.Sort((one, other) => one.Index.CompareTo(other.Index));
            Built = (float)count / (count + 1);
            Transform ship = _pieces[0].Holder;

            // What is drawn apart of her — the doors that slide shut at her hit, her funnels and
            // the decks that fall — made under her still hidden, over the frame her body was
            // worked out on (StructureView.Make), and that frame let go.
            GetComponent<StructureView>()?.Make(layout, loop.Sim.Schedule, ship, kit, _wholeFrame);
            _wholeFrame = null;
            LoadClock.Mark("her doors, funnels and falling decks made");

            if (Due())
            {
                yield return null;
                _slice.Restart();
            }

            // What her first frame shown drew of her first (Drawn) drawn while she is still
            // hidden, the same: every piece's railings, and the crates of those standing. The
            // Titanic's held that frame near four tenths of a second (#312). The match waits on her
            // (Loading), so none is drawn again then; online, where it goes on, what moved or went
            // meanwhile is drawn again there as ever.
            ShipPose posed = loop.Sim.Schedule.PoseAt((int)loop.Current["tick"]);
            if (Gone(loop.Current, posed))
            {
                foreach (Piece piece in _pieces)
                {
                    ShowRailings(piece, config.Rules.RailingHeight, posed);
                    if (Due())
                    {
                        yield return null;
                        _slice.Restart();
                    }
                }
            }

            _standing = posed.Standing;
            List<Vec2>? walked = _standing.Length > 1 ? loop.Sim.Pieces.Walked(_standing) : null;
            foreach (Piece piece in _pieces)
            {
                if (Array.IndexOf(_standing, piece.Index) >= 0)
                {
                    ShowProps(piece, (List<Dictionary<string, object>>)loop.Previous["props"], (List<Dictionary<string, object>>)loop.Current["props"], loop.Alpha, walked, true);
                }
            }

            LoadClock.Mark("her railings and crates drawn");
            if (Due())
            {
                yield return null;
                _slice.Restart();
            }

            // Her effects made while she is still hidden: they show nothing of themselves till
            // the match is drawn on her (Drawn) and stepped on her (Show), from her first frame
            // shown, and what they make under her is hidden with her. Made on that frame, they
            // held it a third of a second (#312).
            _marks = new BrawlMarks(config.Seats, config.Rules, ship, waterline);
            if (spray != null && drops != null)
            {
                _fx = new SinkingFx(loop.Sim.Schedule, layout, transform, spray, drops, wash, eyes.transform, config.MatchSeed, SeaAt, Atmosphere(config), puffs);
                _lens = LensDrops.Make(transform);
                while (!wetting!.IsCompleted)
                {
                    yield return null;
                    _slice.Restart();
                }

                _fx.Wetness = wetting.GetAwaiter().GetResult();
                _fx.Marks = _marks;
                if (ship != null)
                {
                    List<Transform> nodes = new List<Transform>();
                    List<Vec2> spans = new List<Vec2>();
                    foreach (Piece piece in _pieces)
                    {
                        nodes.Add(piece.Holder);
                        spans.Add(loop.Sim.Schedule.SpanOf(piece.Index));
                    }

                    _fx.Wet = new WetDecks(_fx.Wetness, nodes, spans, waterline);
                    if (layout.Structure != null && layout.Structure.Sections.Count > 1)
                    {
                        Extent(layout.Structure, out _, out _, out double beam);
                        _fx.HullWetness = new HullWetness(layout, loop.Sim.Schedule);
                        _fx.WetHull = new WetHull(_fx.HullWetness, nodes, spans, beam, waterline);
                    }

                    if (paints.Length > (int)ShipPaint.Steel)
                    {
                        _fx.Rents = new GashRents(ship, paints[(int)ShipPaint.Steel], excluder);
                    }
                }
                LooseView? loose = GetComponent<LooseView>();
                _fx.Wreckage = Flotsam.Make(transform, paints.Length > (int)ShipPaint.Tread ? paints[(int)ShipPaint.Tread] : null, loose != null ? loose.Belt : Array.Empty<Material>(), SeaAt);
                if (ship != null)
                {
                    // A piece's wreckage on deck hangs under that piece, on its own decks.
                    DeckDebris[] debris = new DeckDebris[_pieces.Count];
                    for (int piece = 0; piece < _pieces.Count; piece++)
                    {
                        debris[piece] = DeckDebris.Make(_pieces[piece].Holder, paints.Length > (int)ShipPaint.Tread ? paints[(int)ShipPaint.Tread] : null, _pieces[piece].Layout);
                    }

                    _fx.Debris = debris;
                }
            }

            LoadClock.Mark("her effects made");
            if (Due())
            {
                yield return null;
                _slice.Restart();
            }

            Mesh capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            _bodies = new Renderer[config.Seats];
            _bodiesUnsea = new Renderer[config.Seats];
            for (int seat = 0; seat < config.Seats; seat++)
            {
                GameObject made = MeshNode.Made("Seat " + seat);
                made.transform.SetParent(transform, false);
                made.GetComponent<MeshFilter>().sharedMesh = capsule;
                MeshRenderer drawn = made.GetComponent<MeshRenderer>();
                drawn.sharedMaterial = body;
                MaterialPropertyBlock coat = new MaterialPropertyBlock();
                coat.SetColor(BaseColor, Coats[seat % Coats.Length]);
                drawn.SetPropertyBlock(coat);
                _bodies[seat] = drawn;

                // A body inside her keeps the sea off itself: the same capsule, a little larger.
                GameObject keep = MeshNode.Made("Sea excluder");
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
                _figures = new SeatFigures(figures, transform, config.Seats, config.Rules, config.BonusRules?.Kinds ?? new List<BonusKind>(), excluder);
                _arms = new FirstPersonArms(figures, eyes.transform, excluder, config.Rules);
            }

            eyes.nearClipPlane = Near;
            _iceberg = Iceberg.Make(loop.Sim.Schedule, layout, config.MatchSeed, kit, transform);
            _feetDrawn = new Vec3[config.Seats];
            if (!loop.InMenu)
            {
                Cameras = new ViewCameras(config, loop.Arguments.Observer, loop.Arguments.ObserverSide, loop.LocalSeat < 0);
            }

            // Only now is she drawn, and stepped ticks shown on her: none was stepped before
            // but online, where a match cannot wait and she only catches up.
            _ship = ship;
            loop.Stepped += Kick;
            if (_fx != null)
            {
                loop.Stepped += Show;
            }

            ship.gameObject.SetActive(true);

            Built = 1f;
            Ready = true;
            ReadyFrame = Time.frameCount;
            loop.Loading = false;
            LoadClock.Mark("ready, her people made");

            // Her first frames shown, each said: the engine's first draw of her and its uploads.
            System.Text.StringBuilder first = new System.Text.StringBuilder("her first frames shown:");
            for (int frame = 0; frame < FirstFramesTold; frame++)
            {
                yield return null;
                first.Append(' ').Append((Time.unscaledDeltaTime * 1000f).ToString("F0", System.Globalization.CultureInfo.InvariantCulture)).Append(" ms");
            }

            LoadClock.Mark(first.ToString());
        }

        /// <summary>A piece begun, its body come: its making, said in the load's log (LoadClock), and what that takes.</summary>
        private (Piece Piece, IEnumerator Steps, LoadClock.Parts Took) Begin(
            int index,
            ShipLayout layout,
            Bodywork body,
            double ms,
            Task<(Fittings Dressed, LoadClock.Parts Took)>? dressing,
            Task<List<DeckLightPlaces.Light>>? deckPlaces,
            Task<List<Vector3[]>>? lidTiles,
            Task<ShipLamps.Planned>? lampPlan)
        {
            System.Globalization.CultureInfo plain = System.Globalization.CultureInfo.InvariantCulture;
            LoadClock.Mark("piece " + index + "'s body worked out (" + ms.ToString("F0", plain)
                + " ms on " + (body.Runs == 1 ? "a worker" : body.Runs + " workers") + ": " + body.Took
                + (body.RunMs.Count > 1 ? "; runs " + string.Join(" ", body.RunMs.ConvertAll(run => run.ToString("F0", plain))) + " ms" : string.Empty) + ")");
            Piece piece = new Piece { Index = index, Layout = layout, DeckPlaces = deckPlaces, LidTiles = lidTiles, LampPlan = lampPlan };
            LoadClock.Parts took = new LoadClock.Parts();
            if (index == 0)
            {
                _wholeFrame = body.Frame;
            }

            return (piece, Make(piece, body, took, dressing), took);
        }

        /// <summary>How many of her first frames shown the load's log says the time of.</summary>
        public const int FirstFramesTold = 8;

        private void OnDestroy()
        {
            loop.Stepped -= Kick;
            loop.Stepped -= Show;
            _arms?.Destroy();
        }

        private WaterSearchParameters _search;

        /// <summary>
        /// How far over the sea's level a body's feet may stand for the sea still to be kept off
        /// it, in metres: as high as the drawn sea's waves rise over that level.
        /// </summary>
        public const double UnseaOver = 1.0;

        /// <summary>
        /// Whether a body in a piece of her, its feet at a point of that piece and so tall, keeps
        /// the sea off itself (its capsule in the sea's excluder): its waist in one of her cells,
        /// and its feet no higher over the sea's mean face (the world's 0) than its waves rise (UnseaOver). The
        /// excluder keeps the sea off whatever stands behind it on the screen, however far, so a
        /// body stood in a cell open to the sky, high over the sea — the trawler's working deck —
        /// would cut the sea out beyond her in its capsule's shape (#175); and so high, no sea
        /// is ever drawn over it.
        /// </summary>
        public static bool KeepsSeaOff(CellMap? cells, ShipPose pose, Vec3 feet, double tall)
        {
            Vec3 waist = feet + new Vec3(0.0, tall * 0.5, 0.0);
            return cells != null && cells.CellAt(waist) != CellMap.None && pose.WorldHeight(feet) < UnseaOver;
        }

        /// <summary>
        /// The way a body is drawn facing: a seat hanging by a railing or a deck edge (the Rust
        /// game's ADR 0106) faces its hold — off her the ship, its hands on the hold over its
        /// head; on her deck the rail it reaches for — whatever its look, which the sim keeps
        /// turning; else the way it faces. Only on her deck's own frame, where a hold's way is
        /// the ship's.
        /// </summary>
        private double HoldFacing(Dictionary<string, object> entry, int piece, int up, double facing)
        {
            int hang = (int)entry["hang"];
            if (hang == 0 || up != (int)Faces.Up.Deck)
            {
                return facing;
            }

            MatchSim sim = loop.Sim!;
            Surfaces surfaces = (piece == 0 ? sim.Faces : sim.Pieces.Faces(piece)).Surfaces(up);
            HangHolds.Hold? hold = HangHolds.Of(surfaces, sim.Config.Rules, hang);
            if (hold == null)
            {
                return facing;
            }

            bool off = (PlayerState.PlayerBody)(int)entry["state"] == PlayerState.PlayerBody.Airborne;
            return (off ? hold.Onto : -hold.Onto).Angle();
        }

        /// <summary>The highest and lowest the drawn sea's face is taken to stand, in metres: past it, an answer is no answer.</summary>
        public const float SeaReach = 6f;

        /// <summary>
        /// The height of the drawn sea's face under a point of the world: where white water lies
        /// on it, so the waves never bury it. Asked of HDRP's sea, which is only drawn; nothing
        /// of the match is ever read from it. The sea's mean plane where it cannot answer.
        /// </summary>
        public float SeaAt(Vector3 world)
        {
            if (sea == null || !sea.scriptInteractions)
            {
                return 0f;
            }

            _search.startPositionWS = new Unity.Mathematics.float3(world.x, 0f, world.z);
            _search.targetPositionWS = _search.startPositionWS;
            _search.error = 0.02f;
            _search.maxIterations = 6;
            // Where it has no answer — over her, where her excluder keeps the sea out, it can
            // answer nothing a number — the mean plane, never a NaN that would lose every grain.
            if (!sea.ProjectPointOnWaterSurface(_search, out WaterSearchResult found))
            {
                return 0f;
            }

            float height = found.projectedPositionWS.y;
            return float.IsNaN(height) || float.IsInfinity(height) || Mathf.Abs(height) > SeaReach ? 0f : height;
        }

        /// <summary>The atmosphere's pressure as metres of sea: what the air in a pocket of her squeezes past.</summary>
        private static double Atmosphere(MatchConfig config)
        {
            SeaPhysics sea = config.Sea();
            return sea.SeaDensity > 0.0 && sea.Gravity > 0.0 ? sea.AirPressure / (sea.SeaDensity * sea.Gravity) : 10.0;
        }

        /// <summary>Every pane of hers that can break shown broken, whatever the pose has (BrokenGlass.Staged): CaptureRun's pictures of them.</summary>
        public bool StagedGlass
        {
            set
            {
                foreach (Piece piece in _pieces)
                {
                    if (piece.Glass != null)
                    {
                        piece.Glass.Staged = value;
                    }
                }
            }
        }

        /// <summary>How many of her panes that can break are shown broken now, and how many there are (BrokenGlass), and whether a pocket's light is lit: what a capture says of itself.</summary>
        public string GlassAndPockets()
        {
            int broken = 0;
            int panes = 0;
            bool lit = false;
            foreach (Piece piece in _pieces)
            {
                if (!piece.Holder.gameObject.activeSelf)
                {
                    continue;
                }

                broken += piece.Glass?.Broken ?? 0;
                panes += piece.Glass?.Count ?? 0;
                lit |= piece.Pours != null && piece.Pours.PocketLit;
            }

            return broken + " of " + panes + " panes broken" + (lit ? ", a pocket lit from under its water" : string.Empty);
        }

        /// <summary>How many sheets of water pouring through her openings are drawn now, every piece's (InnerPours): what a capture says of itself.</summary>
        public int PoursShown()
        {
            int shown = 0;
            foreach (Piece piece in _pieces)
            {
                shown += piece.Pours != null && piece.Holder.gameObject.activeSelf ? piece.Pours.Showing() : 0;
            }

            return shown;
        }

        /// <summary>A stepped tick's sinking into what it shows (SinkingFx), on her as drawn.</summary>
        private void Show(Dictionary<string, object> previous, Dictionary<string, object> current, List<SimEvent> events)
        {
            _fx?.Step(previous, current, events, _ship, EyeSeatShown, PieceNode);
            _fx?.Rents?.Hang(this);
        }

        /// <summary>A stepped tick's shoves and sinking into the eyes' kick, for the seat looked out of.</summary>
        private void Kick(Dictionary<string, object> previous, Dictionary<string, object> current, List<SimEvent> events)
        {
            int seat = EyeSeatShown;
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)current["seats"];
            bool local = seat == loop.LocalSeat && loop.Local != null;
            double yaw = local ? loop.Local!.Yaw : (seat >= 0 && seat < seats.Count ? (double)seats[seat]["facing"] : 0.0);
            _kick.Follow(current, events, seat, yaw);
        }

        /// <summary>
        /// A piece of her, made from its layout under a node of its own: her body, her railings
        /// and crates' meshes, the water inside it, its lamps and fittings, and its band of rust.
        /// </summary>
        /// <summary>A piece of her made from its body, a frame's share at a time (Due): a step each time the frame is to go on.</summary>
        private IEnumerator Make(Piece piece, Bodywork body, LoadClock.Parts took, Task<(Fittings Dressed, LoadClock.Parts Took)>? dressing)
        {
            int index = piece.Index;
            ShipLayout layout = piece.Layout;
            piece.Holder = new GameObject(index == 0 ? "Ship" : "Piece " + index).transform;

            // Out of sight while made: frames go by meanwhile, and a renderer first drawn half
            // made — her railings' mesh still empty — is kept as it was then by the GPU resident
            // drawer, her railings never drawn. Shown, whole, once all of her is made (Start).
            piece.Holder.gameObject.SetActive(false);
            piece.Holder.SetParent(transform, false);
            Transform holder = piece.Holder;
            // Her body never moves within her: a lamp's shadow keeps it (ShipLamps.ShadowTurn).
            // Drawn in stretches, as her fittings are, so what is out of sight or out of a
            // shadow's reach is not drawn (MeshBuilder.ToChunks): the stretches worked out on
            // workers, and their meshes' numbers written on workers, while her other pieces are
            // made, a slice a frame put on the card (MeshBatch). Worked out here, not with her
            // body: her bodies are worked out while the managed heap is at its fullest, and it
            // never gives back what it grows to (#312).
            Bodywork cut = body;
            Task stretches = Task.Run(() => Parallel.Invoke(
                () => cut.Open.ChunkAhead(Fittings.Along, Fittings.Deck),
                () => cut.Indoor.ChunkAhead(Fittings.Along, Fittings.Deck),
                () => cut.Unsea.ChunkAhead(Fittings.Along, Fittings.Deck)));
            while (!stretches.IsCompleted)
            {
                yield return null;
            }

            stretches.GetAwaiter().GetResult();
            MeshBatch bodyMeshes = new MeshBatch(Application.isPlaying);
            List<(Mesh Mesh, Material[] Materials)> open = body.Open.ToChunks("body", Fittings.Along, Fittings.Deck, paints, bodyMeshes);
            List<(Mesh Mesh, Material[] Materials)> indoor = body.Indoor.ToChunks("body indoors", Fittings.Along, Fittings.Deck, paints, bodyMeshes);
            List<(Mesh Mesh, Material[] Materials)> unsea = body.Unsea.ToChunks("sea excluder", Fittings.Along, Fittings.Deck, new[] { excluder }, bodyMeshes);
            bodyMeshes.Begin();

            // Her body let go once its meshes are made, the batch keeping what it reads till then:
            // a Titanic's is most of a gigabyte, and the managed heap never gives back what it
            // grew to (#312).
            body = null!;
            while (!bodyMeshes.Step())
            {
                took.Took("body meshes");
                yield return null;
            }

            bodyMeshes.End();
            foreach (MeshRenderer drawn in Chunked(holder, "Body", open, OpenAir | Weathered | Trodden))
            {
                drawn.staticShadowCaster = true;
            }

            foreach (MeshRenderer drawn in Chunked(holder, "Body indoors", indoor, Indoors | Trodden))
            {
                drawn.staticShadowCaster = true;
            }

            foreach (MeshRenderer drawn in Chunked(holder, "Sea excluder", unsea, OpenAir))
            {
                drawn.shadowCastingMode = ShadowCastingMode.Off;
            }

            took.Took("body meshes");
            if (Due())
            {
                yield return null;
            }

            piece.Bins = new RailingBins(piece.Layout);
            for (int bin = 0; bin < piece.Bins.Count; bin++)
            {
                Mesh openAir = new Mesh { name = "railings " + bin };
                piece.Railings.Add(openAir);
                piece.RailingsDrawn.Add(Draw(holder, "Railings " + bin, openAir, paints, OpenAir));
                Mesh indoors = new Mesh { name = "railings indoors " + bin };
                piece.RailingsIndoors.Add(indoors);

                // What stands inside her and moves only as it is knocked about or gives way is kept
                // in her lamps' shadows as her rooms are (ShipLamps.ShadowTurn), not drawn into every
                // face of every lamp near the eye every frame: a rail as it goes, a crate while it
                // moves (Unstill) is drawn there again.
                MeshRenderer indoorsDrawn = Draw(holder, "Railings indoors " + bin, indoors, paints, Indoors);
                indoorsDrawn.staticShadowCaster = true;
                piece.RailingsIndoorsDrawn.Add(indoorsDrawn);
            }
            Func<Vector3, bool>? inside = layout.Structure != null ? ShipDrawing.Indoors(layout) : null;
            for (int from = 0; from < layout.Props.Count; from += PropsChunk)
            {
                PropChunk chunk = new PropChunk(from, Math.Min(layout.Props.Count, from + PropsChunk));
                chunk.Props.MarkDynamic();
                Draw(holder, "Props", chunk.Props, paints, OpenAir);
                chunk.PropsIndoors.MarkDynamic();
                chunk.Kept.Add(Draw(holder, "Props indoors", chunk.PropsIndoors, paints, Indoors));
                if (kit != null)
                {
                    chunk.ModelProps.MarkDynamic();
                    Draw(holder, "Props' models", chunk.ModelProps, kit.Materials, OpenAir);
                    chunk.ModelPropsIndoors.MarkDynamic();
                    chunk.Kept.Add(Draw(holder, "Props' models indoors", chunk.ModelPropsIndoors, kit.Materials, Indoors));
                }

                if (inside != null)
                {
                    // The sea is not drawn over what stands inside her either: a crate.
                    chunk.Open.Indoors = inside;
                    chunk.Open.Indoor = chunk.Indoor;
                    chunk.Open.Excluder = chunk.Unsea;
                    chunk.PropsUnsea = new Mesh { name = "props' sea excluder" };
                    chunk.PropsUnsea.MarkDynamic();
                    Draw(holder, "Props' sea excluder", chunk.PropsUnsea, new[] { excluder }, OpenAir).shadowCastingMode = ShadowCastingMode.Off;
                }

                chunk.Kept.ForEach(drawn => drawn.staticShadowCaster = true);
                piece.PropChunks.Add(chunk);
                took.Took("railings and props");
                if (Due())
                {
                    yield return null;
                }
            }

            if (layout.Structure != null)
            {
                HullShape shell = HullShape.Of(layout);
                piece.Water = new InnerWater(layout.Structure, shell);
                took.Took("inner water");
                piece.Waist = new WaistLids(shell, holder, excluder, OpenAir);
                took.Took("waist lids");
                // The tiles worked out on a worker beside its body (BeginWorkers), long done by now.
                Task<List<Vector3[]>>? tiling = piece.LidTiles;
                piece.LidTiles = null;
                while (tiling != null && !tiling.IsCompleted)
                {
                    yield return null;
                }

                List<Vector3[]> tiles = tiling != null ? tiling.GetAwaiter().GetResult() : DeckLids.Tiles(layout, inside);
                took.Took("deck lids' tiles");
                piece.Decks = new DeckLids(tiles, holder, excluder, OpenAir);
                took.Took("deck lids");
                piece.Cells = new CellMap(layout.Structure);
                took.Took("cells");
                piece.RailingBuilder.Indoors = inside;
                piece.RailingBuilder.Indoor = piece.RailingIndoorBuilder;

                // The sea is not drawn over what stands inside her either: a rail.
                piece.RailingBuilder.Excluder = piece.RailingUnsea;
                for (int bin = 0; bin < piece.Bins.Count; bin++)
                {
                    Mesh binUnsea = new Mesh { name = "railings' sea excluder " + bin };
                    piece.RailingsUnsea.Add(binUnsea);
                    Draw(holder, "Railings' sea excluder " + bin, binUnsea, new[] { excluder }, OpenAir).shadowCastingMode = ShadowCastingMode.Off;
                }

                Draw(holder, "Inner water", piece.Water.Mesh, _waters, Indoors).shadowCastingMode = ShadowCastingMode.Off;
                if (pour != null && loop.Sim != null)
                {
                    // The whole ship pours through every opening; a piece through those it keeps (AirVents.Kept).
                    SinkSchedule schedule = loop.Sim.Schedule;
                    List<ShipOpening> passages = schedule.Passages();
                    List<ShipOpening> failing = schedule.Failing();
                    if (index != 0)
                    {
                        Vec2 span = schedule.SpanOf(index);
                        passages = AirVents.Kept(passages, layout.Structure, span);
                        failing = AirVents.Kept(failing, layout.Structure, span);
                    }

                    piece.Pours = new InnerPours(new PourPlan(layout.Structure, passages, failing, layout), holder, pour, new PocketPlan(layout.Structure, passages, failing));
                }

                took.Took("pours");
                piece.Middle = Weather(layout.Structure, holder);
                took.Took("weather");
                if (Due())
                {
                    yield return null;
                }
            }

            Fittings? fittings = kit != null ? new Fittings(kit, layout, _share) : null;
            // Where they hang worked out on a worker beside its body (BeginWorkers), long done by now.
            Task<ShipLamps.Planned>? planning = piece.LampPlan;
            piece.LampPlan = null;
            while (planning != null && !planning.IsCompleted)
            {
                yield return null;
            }

            piece.Lamps = planning != null
                ? new ShipLamps(layout, planning.GetAwaiter().GetResult(), holder, globe, excluder, fittings)
                : new ShipLamps(layout, holder, globe, excluder, fittings);
            took.Took("lamps");
            piece.Fires = MachineryFittings.Has(kit) ? new FurnaceFires(layout, holder, kit) : null;
            took.Took("furnace fires");
            if (fittings != null)
            {
                // Where they hang worked out on a worker beside its body (BeginWorkers), long done by now.
                Task<List<DeckLightPlaces.Light>>? placing = piece.DeckPlaces;
                piece.DeckPlaces = null;
                while (placing != null && !placing.IsCompleted)
                {
                    yield return null;
                }

                List<DeckLightPlaces.Light> placed = placing != null
                    ? placing.GetAwaiter().GetResult()
                    : DeckLightPlaces.All(layout, loop.Sim != null ? loop.Sim.Config.Rules.RailingHeight : 1.0);
                piece.DeckLights = new DeckLights(placed, holder, fittings);
                took.Took("deck lights");
                if (Due())
                {
                    yield return null;
                }

                // Her fittings, dressed on a worker since her drawing began or before (Start), set down after
                // her lamps' as if dressed here in turn; the main thread makes her other pieces
                // meanwhile (#312).
                while (dressing != null && !dressing.IsCompleted)
                {
                    yield return null;
                }

                if (dressing != null)
                {
                    // Appended on a worker too, and the keys its meshes are shared between her pieces
                    // by worked out there (Fittings.KeyAhead), the main thread making her other
                    // pieces meanwhile: nothing here reads these fittings until they are hung (Into),
                    // and her lamps, which set theirs down first, are hung. Let go once appended, as
                    // her body is.
                    (Fittings dressed, LoadClock.Parts families) = dressing.GetAwaiter().GetResult();
                    dressing = null;
                    Fittings into = fittings;
                    Task appended = Task.Run(() =>
                    {
                        families.Resume();
                        into.Append(dressed);
                        families.Took("appended after her lamps'");
                        into.KeyAhead();
                        families.Took("keyed to be shared");
                    });
                    while (!appended.IsCompleted)
                    {
                        yield return null;
                    }

                    appended.GetAwaiter().GetResult();
                    piece.Dressed = families;
                    took.Took("fittings appended");
                }

                // Her fittings' meshes, those no other piece of hers made written on workers while
                // her other pieces are made, a slice a frame put on the card, then hung
                // (Fittings.Begin, MeshBatch).
                MeshBatch fittingsMeshes = new MeshBatch(Application.isPlaying);
                fittings.Begin(fittingsMeshes);
                fittingsMeshes.Begin();
                while (!fittingsMeshes.Step())
                {
                    took.Took("fittings' meshes");
                    yield return null;
                }

                fittingsMeshes.End();
                fittings.Hang(holder);
                took.Took("fittings' meshes");
                HungBoats.Hang(fittings.Kit, layout, holder);
                piece.Glass = new BrokenGlass(LitPanes.Others(fittings.Aparts));
                piece.LitPanes = new LitPanes(fittings.Aparts, holder);
                piece.Daylight = fittings.Daylit.Count > 0 ? new WindowDaylight(fittings.Daylit, holder) : null;
                piece.Lamps.Glaze(fittings.Daylit);
                piece.Reflection = new EyeReflection(layout, piece.Cells, holder);
                if (index == 0)
                {
                    Debug.Log(fittings.Told());
                }
            }

            piece.Far = new FarCull(holder, piece.Lamps != null ? piece.Lamps.Glowing() : new HashSet<Renderer>());
            took.Took("boats, glass and far cull");

            // What making her took collected at once — her body's builders and her fittings' lists,
            // gigabytes for a Titanic —: her workers allocate faster than the incremental collector
            // keeps up with over a load's long frames, and the heap grows to what it never gives
            // back (#312).
            GC.Collect();
            took.Took("garbage collected");
        }
        /// <summary>Milliseconds the last frame's drawing of the match took: its meshes, not the renderer.</summary>
        public float DrawnMs { get; private set; }

        private readonly System.Diagnostics.Stopwatch _drawn = new System.Diagnostics.Stopwatch();

        /// <summary>Each part of her drawing a frame, for a development player's profiler and bench (BenchRun: its markers).</summary>
        private static readonly ProfilerMarker PlacedMarker = new ProfilerMarker("MatchView.Placed");
        private static readonly ProfilerMarker WaterMarker = new ProfilerMarker("MatchView.Water");
        private static readonly ProfilerMarker PropsMarker = new ProfilerMarker("MatchView.Props");
        private static readonly ProfilerMarker LampsMarker = new ProfilerMarker("MatchView.Lamps");
        private static readonly ProfilerMarker FarMarker = new ProfilerMarker("MatchView.Far");
        private static readonly ProfilerMarker LitMarker = new ProfilerMarker("MatchView.Lit");
        private static readonly ProfilerMarker DaylightMarker = new ProfilerMarker("MatchView.Daylight");
        private static readonly ProfilerMarker ShadeMarker = new ProfilerMarker("MatchView.Shade");
        private static readonly ProfilerMarker SwingMarker = new ProfilerMarker("MatchView.Swing");
        private static readonly ProfilerMarker RecacheMarker = new ProfilerMarker("MatchView.Recache");
        private static readonly ProfilerMarker FxMarker = new ProfilerMarker("MatchView.Fx");
        private static readonly ProfilerMarker SeatsMarker = new ProfilerMarker("MatchView.Seats");
        private static readonly ProfilerMarker EyeMarker = new ProfilerMarker("MatchView.Eye");
        private static readonly ProfilerMarker RailingsMarker = new ProfilerMarker("MatchView.Railings");

        /// <summary>The scene's sun, found once: how high it stands sets how bright the day through her panes is (WindowDaylight).</summary>
        private Light? _sun;
        private bool _sunSought;

        /// <summary>How bright the day through a pane of hers is now, in nits (WindowDaylight.Nits), by how high the scene's sun stands.</summary>
        private float DaylightNits()
        {
            if (!_sunSought)
            {
                _sunSought = true;
                foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (light.type == LightType.Directional)
                    {
                        _sun = light;
                        break;
                    }
                }
            }

            return _sun == null ? WindowDaylight.Nits(WindowDaylight.HighSun) : WindowDaylight.Nits(WindowDaylight.SunDegrees(_sun.transform.forward));
        }

        private void LateUpdate()
        {
            _drawn.Restart();
            Drawn();
            DrawnMs = (float)_drawn.Elapsed.TotalMilliseconds;
        }

        private void Drawn()
        {
            MatchSim? sim = loop.Sim;
            if (sim == null || _ship == null)
            {
                return;
            }

            Dictionary<string, object> previous = loop.Previous;
            Dictionary<string, object> current = loop.Current;
            float alpha = loop.Alpha;
            loop.Smoother?.Advance(Time.deltaTime);
            ShipPose then = sim.Schedule.PoseAt((int)previous["tick"]);
            ShipPose now = sim.Schedule.PoseAt((int)current["tick"]);
            _standing = now.Standing;
            bool lampsDue = _lampsTick != (int)current["tick"];
            _lampsTick = (int)current["tick"];
            bool railingsDue = Gone(current, now);

            // The bursts of air on her water break in the match's time, not the frame's: still while
            // it is paused or held, and never more than a frame's worth at a jump (a replay sought).
            double drawnAt = ((int)previous["tick"] + (((int)current["tick"] - (int)previous["tick"]) * (double)alpha)) / Ticks.Rate;
            _poured = (float)Math.Max(0.0, Math.Min(drawnAt - _pouredAt, MostPoured));
            _pouredAt = drawnAt;
            List<Vec2>? spans = _standing.Length > 1 ? sim.Pieces.Walked(_standing) : null;
            _redrawNear.Clear();
            foreach (Piece piece in _pieces)
            {
                bool standing = Array.IndexOf(_standing, piece.Index) >= 0;
                if (piece.Holder.gameObject.activeSelf != standing)
                {
                    piece.Holder.gameObject.SetActive(standing);
                }

                if (railingsDue)
                {
                    RailingsMarker.Begin();
                    ShowRailings(piece, sim.Config.Rules.RailingHeight, now);
                    RailingsMarker.End();
                }

                if (!standing)
                {
                    continue;
                }

                PlacedMarker.Begin();
                ShipPose pieceThen = then.OfPiece(piece.Index);
                ShipPose pieceNow = now.OfPiece(piece.Index);
                Place(pieceThen, pieceNow, alpha, out Vector3 pieceAt, out Quaternion pieceTurn);
                piece.Holder.SetPositionAndRotation(pieceAt, pieceTurn);
                piece.Waist?.Show(piece.Holder);
                piece.Decks?.Show(piece.Holder);
                PlacedMarker.End();
                WaterMarker.Begin();
                if (piece.Water != null && pieceNow.Levels.Length != 0)
                {
                    double[] levels = new double[pieceNow.Levels.Length];
                    for (int cell = 0; cell < levels.Length; cell++)
                    {
                        double before = cell < pieceThen.Levels.Length ? pieceThen.Levels[cell] : pieceNow.Levels[cell];
                        levels[cell] = before + ((pieceNow.Levels[cell] - before) * alpha);
                    }

                    // At the moment drawn, so each cell's water sloshes as she turns (CellSlosh).
                    double moment = ((int)previous["tick"] + (((int)current["tick"] - (int)previous["tick"]) * (double)alpha)) / Ticks.Rate;
                    Vec3 eyeHere = Axes.ToSim(piece.Holder.InverseTransformPoint(eyes.transform.position));
                    piece.Water.Show(levels, pieceAt, pieceTurn, pieceNow, pieceThen, alpha, moment, eyeHere);
                    piece.Pours?.Show(levels, pieceThen, pieceNow, pieceAt, pieceTurn, _poured);
                }

                WaterMarker.End();
                PropsMarker.Begin();
                ShowProps(piece, (List<Dictionary<string, object>>)previous["props"], (List<Dictionary<string, object>>)current["props"], alpha, spans);
                PropsMarker.End();
                LampsMarker.Begin();
                if (piece.Lamps != null && lampsDue)
                {
                    // Shaded for the eye before she is first shown lit: else Show switches on every
                    // lamp her power lights, and Shade all but the nearest off again (ShipLamps.Shaded).
                    if (!piece.Lamps.Shaded)
                    {
                        piece.Lamps.Shade(Axes.ToSim(piece.Holder.InverseTransformPoint(eyes.transform.position)), Axes.ToSim(piece.Holder.InverseTransformDirection(eyes.transform.forward)));
                    }

                    piece.Lamps.Show(pieceNow, (int)current["tick"] / (double)Ticks.Rate);
                }

                if (piece.Recache)
                {
                    piece.Recache = false;
                    piece.Lamps?.Recache();
                }

                LampsMarker.End();

                // A lamp's kept shadow drawn while a group was undrawn lacks it: drawn again, where it reaches one, as it comes back.
                FarMarker.Begin();
                piece.Far?.Show(eyes.transform.position, _redrawNear);
                FarMarker.End();
                LitMarker.Begin();
                if (piece.DeckLights != null && lampsDue)
                {
                    piece.DeckLights.Show(pieceNow, (int)current["tick"] / (double)Ticks.Rate);
                }

                if (lampsDue)
                {
                    piece.Glass?.Show(pieceNow);
                    piece.LitPanes?.Show(pieceNow, DaylightNits());
                    piece.Lamps?.Day(pieceNow, DaylightNits());
                    piece.Fires?.Show(pieceNow);
                }

                LitMarker.End();
                DaylightMarker.Begin();
                Vec3 eyeOnPiece = Axes.ToSim(piece.Holder.InverseTransformPoint(eyes.transform.position));
                piece.Daylight?.Show(pieceNow, eyeOnPiece, DaylightNits());
                piece.Reflection?.Show(eyeOnPiece, Time.unscaledTime);
                DaylightMarker.End();
                ShadeMarker.Begin();
                piece.Lamps?.Shade(eyeOnPiece, Axes.ToSim(piece.Holder.InverseTransformDirection(eyes.transform.forward)));
                ShadeMarker.End();
                SwingMarker.Begin();
                piece.Fires?.Waver(drawnAt, eyeOnPiece);
                if (StagedSwing is float swung)
                {
                    piece.Lamps?.Hold(Quaternion.AngleAxis(swung, Vector3.forward), eyeOnPiece);
                }
                else
                {
                    piece.Lamps?.Swing(piece.Holder, Time.deltaTime, eyeOnPiece);
                }
                piece.Pours?.LightPocket(eyeOnPiece);
                SwingMarker.End();
            }

            // Her lamps near what changed, those of every piece standing: a run of props at the end of one piece lies in reach of the next's lamps.
            RecacheMarker.Begin();
            if (_redrawNear.Count > 0)
            {
                foreach (Piece piece in _pieces)
                {
                    if (piece.Holder.gameObject.activeSelf)
                    {
                        piece.Lamps?.Recache(_redrawNear);
                    }
                }
            }

            RecacheMarker.End();
            _kick.Strength = Station == null ? GameSettings.Current.viewKick : 0f;
            _kick.Advance(Time.deltaTime);
            FxMarker.Begin();
            _fx?.Advance(((int)previous["tick"] + (((int)current["tick"] - (int)previous["tick"]) * (double)alpha)) / Ticks.Rate);
            FxMarker.End();
            SeatsMarker.Begin();
            ShowSeats(sim.Config.Rules, previous, current, then, now, alpha);
            SeatsMarker.End();
            EyeMarker.Begin();
            _iceberg?.Show((int)previous["tick"] + (((int)current["tick"] - (int)previous["tick"]) * (double)alpha));

            // Indoors' look comes in as the eye goes into a cell of hers, and goes as it leaves.
            bool inside = Undercover(EyeInShip);
            _within = Mathf.MoveTowards(_within, inside ? 1f : 0f, Time.unscaledDeltaTime / IndoorsSeconds);
            if (indoors != null)
            {
                indoors.weight = Mathf.SmoothStep(0f, 1f, _within);
            }

            // The foam under her lies on the sea where she is, turned as she heads: under her
            // first piece standing, once she is in pieces.
            if (wash != null)
            {
                Piece under0 = _pieces[_standing[0]];
                Transform first = under0.Holder;
                Vector3 under = first.TransformPoint(new Vector3(0f, 0f, under0.Middle));
                Vector3 heading = Vector3.ProjectOnPlane(first.forward, Vector3.up);
                wash.transform.SetPositionAndRotation(
                    new Vector3(under.x, 0f, under.z),
                    heading.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(heading, Vector3.up) : Quaternion.identity);
            }

            foreach (Material water in _waters)
            {
                water.SetTextureOffset(BaseColorMap, RippleDrift * Time.time);
                water.SetTextureOffset(DetailMap, RippleDriftOver * Time.time);
            }

            EyeMarker.End();
        }

        /// <summary>How many of her props share a mesh: few enough that one crate knocked about makes few again.</summary>
        public const int PropsChunk = 32;

        /// <summary>
        /// Whether what stands in her rooms far from the eye is left undrawn (FarCull): off
        /// draws it all, to time the two and hold their looks side by side (CaptureRun).
        /// </summary>
        public bool FarCulling
        {
            set
            {
                List<Bounds> shown = new List<Bounds>();
                foreach (Piece piece in _pieces)
                {
                    if (piece.Far != null)
                    {
                        piece.Far.On = value;
                        piece.Far.Show(eyes.transform.position, shown);
                    }
                }

                foreach (Piece piece in _pieces)
                {
                    piece.Lamps?.Recache(shown);
                }
            }
        }

        /// <summary>Every lamp of hers casting a shadow has its kept shadow drawn again (ShipLamps.Recache): CaptureRun, before a shot.</summary>
        public void RecacheLamps()
        {
            foreach (Piece piece in _pieces)
            {
                piece.Lamps?.Recache();
            }
        }

        /// <summary>Her lamps near the eye and their shadows, piece by piece (ShipLamps.Tell), for captures.txt.</summary>
        public void TellLamps(System.Text.StringBuilder into)
        {
            foreach (Piece piece in _pieces)
            {
                if (piece.Lamps != null)
                {
                    piece.Lamps.Tell(into, Axes.ToSim(piece.Holder.InverseTransformPoint(eyes.transform.position)));
                }
            }
        }

        /// <summary>How many groups FarCull holds over her pieces, and how many it leaves undrawn now.</summary>
        public (int Held, int Culled) FarCulled()
        {
            int held = 0;
            int culled = 0;
            foreach (Piece piece in _pieces)
            {
                held += piece.Far?.Count ?? 0;
                culled += piece.Far?.Culled ?? 0;
            }

            return (held, culled);
        }

        /// <summary>
        /// Whether her props and railings inside her are kept in her lamps' shadows while still
        /// (Unstill): off draws them into every lamp's shadow every frame, as before, to time the
        /// two and hold their looks side by side (CaptureRun).
        /// </summary>
        public bool KeepingStill
        {
            set
            {
                _keepingStill = value;
                foreach (Piece piece in _pieces)
                {
                    piece.RailingsIndoorsDrawn.ForEach(drawn => drawn.staticShadowCaster = value);
                    foreach (PropChunk chunk in piece.PropChunks)
                    {
                        chunk.Kept.ForEach(drawn => drawn.staticShadowCaster = value && chunk.Still);
                    }

                    piece.Lamps?.Recache();
                }
            }
        }

        private bool _keepingStill = true;

        /// <summary>
        /// This frame, the boxes of the world round what her lamps keep in their shadows that has
        /// changed: a run of her props starting to move, come to rest or first made, a group the
        /// far culling draws again. The lamps casting their shadows whose light reaches into one
        /// draw theirs again (ShipLamps.Recache); the rest keep theirs.
        /// </summary>
        private readonly List<Bounds> _redrawNear = new List<Bounds>();

        /// <summary>
        /// A standing piece's crates: those over its stretch, while she is in pieces. Made again
        /// only when one of them is drawn elsewhere, or the pieces standing change. Hidden — her
        /// first drawing, made while she is still out of sight (Start) —, a run first made asks
        /// nothing of her lamps till she is shown (Unshown): then it asks what its first making
        /// would have, where it stands, unless it is made again first.
        /// </summary>
        private void ShowProps(
            Piece piece, List<Dictionary<string, object>> propsThen, List<Dictionary<string, object>> propsNow, float alpha, List<Vec2>? spans, bool hidden = false)
        {
            int index = piece.Index;
            bool regrouped = !Same(piece.PropsStanding, _standing);
            piece.PropsStanding = regrouped ? (int[])_standing.Clone() : piece.PropsStanding;
            Func<Vec3, bool>? onPiece = spans == null ? null : (Func<Vec3, bool>)(at => Pieces.PieceIn(_standing, spans, at.X) == index);
            foreach (PropChunk chunk in piece.PropChunks)
            {
                if (ShipDrawing.PropsMoved(propsThen, propsNow, alpha, chunk.Seen, chunk.From, chunk.To) || regrouped)
                {
                    // Its first making is no move, but her lamps may have kept their shadows
                    // before it stood there: they draw them again, with it in them.
                    chunk.MovedAt = Time.unscaledTime;
                    bool first = !chunk.Made || chunk.Unshown;
                    chunk.Made = true;
                    if (chunk.Still && !first)
                    {
                        // The lamps it stood in reach of keep it no more: it is drawn into them every frame till it rests.
                        chunk.Still = false;
                        RedrawNear(chunk);
                        chunk.Kept.ForEach(drawn => drawn.staticShadowCaster = false);
                    }

                    chunk.Open.Clear();
                    chunk.Indoor.Clear();
                    chunk.Unsea.Clear();
                    chunk.Models.Clear();
                    chunk.ModelsIndoors.Clear();
                    ShipDrawing.Props(
                        chunk.Open, piece.Layout, propsThen, propsNow, alpha, onPiece, chunk.From, chunk.To, kit, chunk.Models, chunk.ModelsIndoors);
                    chunk.Models.Into(chunk.ModelProps);
                    chunk.ModelsIndoors.Into(chunk.ModelPropsIndoors);
                    chunk.Open.Into(chunk.Props);
                    chunk.Indoor.Into(chunk.PropsIndoors);
                    if (chunk.PropsUnsea != null)
                    {
                        chunk.Unsea.Into(chunk.PropsUnsea);
                    }

                    chunk.Unshown = first && hidden;
                    if (first && !hidden)
                    {
                        RedrawNear(chunk);
                    }
                }
                else if (chunk.Unshown && !hidden)
                {
                    chunk.Unshown = false;
                    RedrawNear(chunk);
                }
            }

            foreach (PropChunk chunk in piece.PropChunks)
            {
                if (!chunk.Still && Time.unscaledTime - chunk.MovedAt > Unstill)
                {
                    chunk.Still = true;
                    chunk.Kept.ForEach(drawn => drawn.staticShadowCaster = _keepingStill);
                    RedrawNear(chunk);
                }
            }
        }

        /// <summary>A run of her props has started moving, come to rest or been made: the box round it where it is drawn now, while her lamps keep it in their shadows.</summary>
        private void RedrawNear(PropChunk chunk)
        {
            if (!_keepingStill)
            {
                return;
            }

            bool any = false;
            Bounds round = default;
            foreach (MeshRenderer drawn in chunk.Kept)
            {
                Bounds box = drawn.bounds;
                if (box.size.sqrMagnitude <= 0f)
                {
                    // An empty mesh's box is a point at its node, nowhere near the props.
                    continue;
                }

                if (any)
                {
                    round.Encapsulate(box);
                }
                else
                {
                    round = box;
                    any = true;
                }
            }

            if (any)
            {
                _redrawNear.Add(round);
            }
        }

        /// <summary>How many seconds a run of her props inside her stays drawn into her lamps' shadows every frame after one of them last moved.</summary>
        public const float Unstill = 2f;

        /// <summary>A run of her props' indices drawn as meshes of their own (Piece.PropChunks).</summary>
        private sealed class PropChunk
        {
            public readonly int From;
            public readonly int To;
            public readonly MeshBuilder Open = new MeshBuilder(ShipDrawing.Paints);
            public readonly MeshBuilder Indoor = new MeshBuilder(ShipDrawing.Paints);
            public readonly MeshBuilder Unsea = new MeshBuilder(1);
            public readonly Mesh Props = new Mesh { name = "props" };
            public readonly Mesh PropsIndoors = new Mesh { name = "props indoors" };
            public Mesh? PropsUnsea;

            /// <summary>Its props drawn as their models (PropModels): what stands in the open air, and inside her.</summary>
            public readonly PropModels.Gathered Models = new PropModels.Gathered();
            public readonly PropModels.Gathered ModelsIndoors = new PropModels.Gathered();
            public readonly Mesh ModelProps = new Mesh { name = "props' models" };
            public readonly Mesh ModelPropsIndoors = new Mesh { name = "props' models indoors" };

            /// <summary>Its renderers inside her, kept in her lamps' shadows while Still.</summary>
            public readonly List<MeshRenderer> Kept = new List<MeshRenderer>();
            public bool Still = true;
            public bool Made;
            public float MovedAt;

            /// <summary>First made while she was hidden (ShowProps): what its first making asks of her lamps is asked once she is shown.</summary>
            public bool Unshown;

            /// <summary>Where its props were drawn last (ShipDrawing.PropsMoved).</summary>
            public readonly List<(int State, Vec3 At)> Seen = new List<(int State, Vec3 At)>();

            public PropChunk(int from, int to)
            {
                From = from;
                To = to;
            }
        }

        private static bool Same(int[] a, int[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int index = 0; index < a.Length; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Where a structure runs along her, aft end to fore, and how far out it reaches either side.</summary>
        private static void Extent(ShipStructure structure, out double aft, out double fore, out double beam)
        {
            HullSection first = structure.Sections[0];
            HullSection last = structure.Sections[structure.Sections.Count - 1];
            aft = first.X - (first.Length * 0.5);
            fore = last.X + (last.Length * 0.5);
            beam = 0.0;
            foreach (HullSection section in structure.Sections)
            {
                foreach (Vec2 point in section.Outline)
                {
                    beam = Math.Max(beam, Math.Abs(point.X));
                }
            }
        }

        /// <summary>The patch of foam under her: as large as the whole of her, whatever piece it lies under.</summary>
        private void Wash(ShipStructure structure)
        {
            if (wash == null || structure.Sections.Count == 0)
            {
                return;
            }

            Extent(structure, out double aft, out double fore, out double beam);
            wash.regionSize = new Vector2((float)(beam * 2.0) + WashBeyond, (float)(fore - aft) + 1f + WashBeyond);
        }

        /// <summary>
        /// The rust along a piece's waterline, under its node: one decal thrown across it from
        /// side to side, over a band of its shell about the line she floats at as built, its
        /// tiles square. Halfway along it, in ship space.
        /// </summary>
        private float Weather(ShipStructure structure, Transform holder)
        {
            if (structure.Sections.Count == 0)
            {
                return 0f;
            }

            Extent(structure, out double aft, out double fore, out double beam);
            float middle = (float)((aft + fore) * 0.5);
            if (waterline == null)
            {
                return middle;
            }

            float length = (float)(fore - aft) + 1f;
            float height = RustBelow + RustAbove;
            GameObject made = new GameObject("Waterline rust");
            made.transform.SetParent(holder, false);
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
            return middle;
        }

        /// <summary>Where a pose between two has her — or a piece of her — in the world.</summary>
        private static void Place(ShipPose then, ShipPose now, float alpha, out Vector3 at, out Quaternion turn)
        {
            at = Vector3.Lerp(Axes.Point(then.Transform.Origin), Axes.Point(now.Transform.Origin), alpha);
            turn = Quaternion.Slerp(Axes.Rotation(then.Transform.Basis), Axes.Rotation(now.Transform.Basis), alpha);
        }

        /// <summary>
        /// Takes in her railings gone — the pose's failed ones and those the match has broken,
        /// by her own numbers — and her decks collapsed: whether her railings are to be drawn
        /// again, the first time, with one more gone or one more deck down.
        /// </summary>
        private bool Gone(Dictionary<string, object> current, ShipPose now)
        {
            int before = _gone.Count;
            _gone.UnionWith(now.BrokenRailings);
            _gone.UnionWith(MatchState.BrokenIn((double[])current["railing_hp"]));
            bool due = !_railingsDrawn || _gone.Count != before || now.Collapsed.Count != _collapsedDrawn;
            _collapsedDrawn = now.Collapsed.Count;
            _railingsDrawn = true;
            return due;
        }

        /// <summary>
        /// A piece's railings as they stand under a pose, those of hers gone drawn as what they
        /// leave and those on a deck collapsed not at all: its layout numbers them its own way
        /// (Pieces.Rail). Only the bins where a span is drawn otherwise are built again
        /// (RailingBins); her lamps whose light reaches one keep their shadows drawn again, the
        /// first time all of them.
        /// </summary>
        private void ShowRailings(Piece piece, double railingHeight, ShipPose pose)
        {
            ICollection<int> gone = _gone;
            if (piece.Index != 0)
            {
                HashSet<int> own = new HashSet<int>();
                for (int railing = 0; railing < piece.Layout.Railings.Count; railing++)
                {
                    if (_gone.Contains(loop.Sim!.Pieces.Rail(piece.Index, railing)))
                    {
                        own.Add(railing);
                    }
                }

                gone = own;
            }

            List<int> due = piece.Bins.Due(piece.Bins.Wanted(gone, RailingBins.CollapsedIn(piece.Layout, pose)));
            foreach (int bin in due)
            {
                piece.RailingBuilder.Clear();
                piece.RailingIndoorBuilder.Clear();
                piece.RailingUnsea.Clear();
                piece.Bins.Draw(piece.RailingBuilder, bin, railingHeight);
                Renderer[] drawn = { piece.RailingsDrawn[bin], piece.RailingsIndoorsDrawn[bin] };
                Bounds? round = Round(drawn, null);
                piece.RailingBuilder.Into(piece.Railings[bin]);
                piece.RailingIndoorBuilder.Into(piece.RailingsIndoors[bin]);
                if (bin < piece.RailingsUnsea.Count)
                {
                    piece.RailingUnsea.Into(piece.RailingsUnsea[bin]);
                }

                // Her lamps whose light reaches the bin, as it stood and as it stands, draw their kept shadows again.
                round = Round(drawn, round);
                if (piece.RailingsShown && _keepingStill && round != null)
                {
                    _redrawNear.Add(round.Value);
                }
            }

            if (!piece.RailingsShown)
            {
                piece.Recache |= _keepingStill;
                piece.RailingsShown = true;
            }
        }

        /// <summary>The box in the world round some renderers and another box given, if any: an empty mesh's box is a point at its node, and left out.</summary>
        private static Bounds? Round(Renderer[] drawn, Bounds? round)
        {
            foreach (Renderer each in drawn)
            {
                Bounds box = each.bounds;
                if (box.size.sqrMagnitude <= 0f)
                {
                    continue;
                }

                if (round is Bounds had)
                {
                    had.Encapsulate(box);
                    round = had;
                }
                else
                {
                    round = box;
                }
            }

            return round;
        }

        /// <summary>Whether a point in the space of the piece the eyes look from is in one of its cells: the sea's, there, is not drawn.</summary>
        private bool InCell(Vec3 point)
        {
            CellMap? cells = EyeCells();
            return cells != null && cells.CellAt(point) != CellMap.None;
        }

        /// <summary>How high over a deck an eye still stands on it, in metres: a body's eyes, or a station's over her rail.</summary>
        public const double OnDeckHeadroom = 4.0;

        /// <summary>Whether a point in the space of a piece of her stands over one of its decks, within OnDeckHeadroom of it: an eye out on her, not off her.</summary>
        public static bool OnDeck(ShipLayout? layout, Vec3 point)
        {
            if (layout == null)
            {
                return false;
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (point.Y >= platform.Height - 0.5 && point.Y <= platform.Height + OnDeckHeadroom && platform.Area.HasPoint(new Vec2(point.X, point.Z)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a point in the space of the piece the eyes look from is under cover (Cover): lit indoors, at indoors' exposure.</summary>
        private bool Undercover(Vec3 point)
        {
            return EyeCells().Covered(point);
        }

        private CellMap? EyeCells()
        {
            return _eyePiece < _pieces.Count ? _pieces[_eyePiece].Cells : _cells;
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
            int viewed = Station == null ? EyeSeat(seatsNow) : -1;
            Vec3 viewedFeet = viewed >= 0 && viewed < _feetDrawn.Length ? _feetDrawn[viewed] : Vec3.Zero;
            bool detached = false;
            if (Station == null && Cameras != null && loop.Arguments.Capture.Length == 0)
            {
                Cameras.Press(current, loop.LocalSeat, viewed, LocalInputSource.CyclePressed(), viewedFeet + new Vec3(0.0, EyeHeight, 0.0), Axes.ToSim(eyes.transform.forward));
                detached = Cameras.Detached;
                if (loop.Replay != null)
                {
                    // A replay's free camera and ghost have the pointer, as the Godot game's
                    // PointerCapture gives it them; its eyes leave it free for the plate.
                    Cursor.lockState = detached || Cameras.Walking ? CursorLockMode.Locked : CursorLockMode.None;
                }
            }

            // The ghost walks her decks from its own eyes (GhostWalk): no seat's, so every seat is drawn.
            bool walking = Station == null && Cameras != null && Cameras.Walking;
            int eyeSeat = detached || walking ? -1 : viewed;
            if (eyeSeat < 0)
            {
                _duck.Forget();
                EyeDucked = EyeHeight;
            }

            Viewed = viewed;
            Detached = detached;
            EyeSeatShown = eyeSeat;
            Vector3 eye = eyes.transform.position;
            if (Station is { } station)
            {
                int on = StationInWorld ? -1 : PieceAt(station.X);
                Transform from = _pieces[on < 0 ? _standing[0] : on].Holder;
                _eyePiece = on < 0 ? _standing[0] : on;
                double height = EyeClearance.EyeHeight;
                if (StationDucks && !StationInWorld && loop.Sim != null)
                {
                    MatchSim held = loop.Sim;
                    Surfaces here = (_eyePiece == 0 ? held.Faces : held.Pieces.Faces(_eyePiece)).Surfaces((int)Faces.Up.Deck);
                    (double room, double wanted) = _duck.Wanted(_eyePiece, (int)Faces.Up.Deck, station, Vec3.Zero, here, loop.Sim.Config.Rules);
                    height = System.Math.Min(room, wanted);
                }

                EyeDucked = height;
                eye = StationInWorld
                    ? Look(Vector3.zero, Quaternion.identity, (int)Faces.Up.Deck, station, StationYaw, StationPitch)
                    : Look(from.position, from.rotation, (int)Faces.Up.Deck, station, StationYaw, StationPitch, height: height);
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
                if (index == loop.LocalSeat && loop.Smoother != null)
                {
                    // Online, a correction of the local seat's prediction is drawn away, its eyes with it (D12).
                    feet += loop.Smoother.Offset;
                }
                double facing = (double)entryNow["facing"];
                if (!turned)
                {
                    double from = (double)entryThen["facing"];
                    facing = from + (SimMath.AngleDifference(from, facing) * alpha);
                }

                facing = HoldFacing(entryNow, piece, up, facing);

                if (index == eyeSeat)
                {
                    _eyePiece = piece;
                    bool local = index == loop.LocalSeat && loop.Local != null;
                    MatchSim held = loop.Sim!;
                    Surfaces here = (piece == 0 ? held.Faces : held.Pieces.Faces(piece)).Surfaces(up);
                    (double room, double wanted) = _duck.Wanted(entryNow, piece, up, feet, here, rules);
                    EyeDucked = _duck.Step(index, room, wanted, Time.deltaTime);
                    eye = Look(
                        pieceAt, pieceTurn, up, feet, local ? loop.Local!.Yaw : facing, local ? loop.Local!.Pitch : 0.0,
                        here, now.OfPiece(piece), EyeDucked);
                    eyes.transform.rotation *= _kick.Turn();
                }

                // A body is as tall as the sim has it where it is: on all fours in a crawl space,
                // so nothing of it stands up through the deck over it.
                MatchSim sim = loop.Sim!;
                Vec3 inFrame = Faces.ToShip(up).Transposed() * feet;
                Surfaces ground = (piece == 0 ? sim.Faces : sim.Pieces.Faces(piece)).Surfaces(up);
                float tall = (float)rules.HeightAt(ground, inFrame);
                _marks?.Show(index, entryNow, piece, up, feet, facing, index == eyeSeat, sim.Surfaces, now);
                Renderer drawn = _bodies[index];
                bool shown = !(bool)entryNow["out"] && index != eyeSeat;
                drawn.enabled = shown && _figures == null;
                Vec3 waist = feet + new Vec3(0.0, tall * 0.5, 0.0);
                uint layers = Roofed(waist) ? Indoors : OpenAir;
                drawn.renderingLayerMask = layers;
                // A figure keeps the sea off itself in its own shape; the capsule stands in for one only when none is drawn.
                bool keepsSeaOff = shown && KeepsSeaOff(_cells, now.OfPiece(piece), feet, tall);
                _bodiesUnsea[index].enabled = keepsSeaOff && _figures == null;
                Quaternion stands = pieceTurn * Axes.Rotation(Faces.ToShip(up) * new Basis(Vec3.Up, -facing));
                Transform placed = drawn.transform;
                Vector3 stood = pieceAt + (pieceTurn * Axes.Point(feet));
                _feetDrawn[index] = Axes.ToSim(stood);
                placed.SetPositionAndRotation(stood + (stands * Vector3.up * (tall * 0.5f)), stands);
                placed.localScale = new Vector3(
                    (float)rules.BodyRadius / CapsuleRadius,
                    tall / CapsuleHeight,
                    (float)rules.BodyRadius / CapsuleRadius);
                if (_figures != null && shown)
                {
                    float sea = up == (int)Faces.Up.Deck ? (float)(now.OfPiece(piece).WaterHeight(feet) - feet.Y) : (float)rules.SwimDepth;
                    _figures.Show(
                        index, stood, stands, layers, entryNow, tall < (float)rules.BodyHeight,
                        Mathf.Clamp(sea, 0.6f, (float)rules.BodyHeight), Time.deltaTime, keepsSeaOff,
                        new SeatFigures.Ground(ground, now.OfPiece(piece), pieceAt, pieceTurn, up));
                }
                else
                {
                    _figures?.Hide(index);
                }
            }

            _figures?.Stage(
                _ship,
                Staged ?? (IReadOnlyList<SeatFigures.Staged>)Array.Empty<SeatFigures.Staged>(),
                Roofed,
                (float)rules.SwimDepth,
                feet => KeepsSeaOff(_cells, now.OfPiece(0), feet, rules.BodyHeight),
                Staged != null && Staged.Count != 0
                    ? new SeatFigures.Ground(loop.Sim!.Faces.Surfaces((int)Faces.Up.Deck), now.OfPiece(0), _ship.position, _ship.rotation, (int)Faces.Up.Deck)
                    : (SeatFigures.Ground?)null);

            // The ghost's eyes stand over its feet on its piece as drawn now, held off the walls as
            // a seat's are; walked off her, the view is the free camera's from here on.
            bool looking = !loop.Paused && Cursor.lockState == CursorLockMode.Locked;
            if (walking && !Cameras!.Walk(current, looking, Time.deltaTime, Axes.ToSim(eye), Axes.ToSim(eyes.transform.forward)))
            {
                walking = false;
                detached = Cameras.Detached;
                Detached = detached;
            }

            if (walking)
            {
                GhostWalk ghost = Cameras!.Ghost;
                _eyePiece = ghost.Piece;
                Place(then.OfPiece(ghost.Piece), now.OfPiece(ghost.Piece), alpha, out Vector3 pieceAt, out Quaternion pieceTurn);
                eye = Look(pieceAt, pieceTurn, ghost.Up(), ghost.Feet(), ghost.Look.Yaw, ghost.Look.Pitch, ghost.Here(), now.OfPiece(ghost.Piece));
            }

            // A detached view looks from where it says, following the seat watched as drawn now.
            if (detached)
            {
                _eyePiece = _standing[0];
                Vec3 followed = viewed >= 0 && viewed < _feetDrawn.Length ? _feetDrawn[viewed] : Cameras!.Observer?.Target ?? Cameras.Free.Position;
                bool turning = !loop.Paused && Cursor.lockState == CursorLockMode.Locked;
                Cameras!.Place(followed, followed + new Vec3(0.0, EyeHeight, 0.0), turning, Time.deltaTime, out Vec3 at, out double yaw, out double pitch);
                eye = Look(Vector3.zero, Quaternion.identity, (int)Faces.Up.Deck, at - new Vec3(0.0, EyeHeight, 0.0), yaw, pitch);
            }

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

            ShowArms(seatsThen, seatsNow, eyeSeat, alpha);

            // The sea's underwater look is on only where the sim has the eye in the sea, in no
            // cell of hers: a cell's water is its own.
            sea.underWater = !InCell(EyeInShip);
            if (_fx != null)
            {
                // A station off her sees no spray rained on her decks (#232): only an eye over one.
                _fx.EyeOutOnDeck = !Undercover(EyeInShip) && (Station != null || eyeSeat >= 0)
                    && OnDeck(_eyePiece < _pieces.Count ? _pieces[_eyePiece].Layout : null, EyeInShip);
            }

            ShowEyeWater();
            ShowLens(eyeSeat);
        }

        /// <summary>
        /// The look under her cell's water while the eye is under it (EyeWater), its murk lit as
        /// her lamps light that cell; and the eye's own light in a cell whose lamps have failed
        /// (EyeFill). Both read the pose of the piece the eyes are on, and nothing else.
        /// </summary>
        private void ShowEyeWater()
        {
            if (loop.Sim == null)
            {
                return;
            }

            ShipPose pose = loop.Sim.Schedule.PoseAt(loop.Tick()).OfPiece(_eyePiece);
            CellMap? cells = EyeCells();
            int cell = cells != null ? cells.CellAt(EyeInShip) : CellMap.None;
            ShipPower.Power lit = (ShipPower.Power)pose.LitAt(EyeInShip);
            bool under = EyeWater.UnderCell(cell, pose.WorldHeight(EyeInShip), pose.Levels);
            bool underSea = cell == CellMap.None && eyes.transform.position.y < SeaAt(eyes.transform.position);
            _eyeWater?.Show(under, lit, underSea);
            _eyeFill?.Show(lit, Time.unscaledDeltaTime, under);
        }

        /// <summary>The water on the lens: wetted as the eye shown comes up out of the sea or her cell's water, dried as it goes, a cut to another eye finding it dry (LensDrops).</summary>
        private void ShowLens(int eyeSeat)
        {
            if (_lens == null || loop.Sim == null)
            {
                return;
            }

            // A station is a camera of its own, and so is a detached view: each its own lens.
            int eye = Station != null ? -2 : (eyeSeat >= 0 ? eyeSeat : -3);
            _lens.ShowEye(eye, EyeUnder());
        }

        /// <summary>Whether the eye is under water: the sea's, out of her, or her cell's, in one.</summary>
        public bool EyeUnder()
        {
            CellMap? cells = _eyePiece < _pieces.Count ? _pieces[_eyePiece].Cells : _cells;
            int cell = cells != null ? cells.CellAt(EyeInShip) : CellMap.None;
            if (cell == CellMap.None)
            {
                return eyes.transform.position.y < SeaAt(eyes.transform.position);
            }

            ShipPose pose = loop.Sim!.Schedule.PoseAt(loop.Tick()).OfPiece(_eyePiece);
            return EyeWater.UnderCell(cell, pose.WorldHeight(EyeInShip), pose.Levels);
        }

        /// <summary>How high the eye stands over the drawn sea's face under it, in metres: what a swimmer's arms are sized by.</summary>
        private float EyeOverSea()
        {
            Vector3 eye = eyes.transform.position;
            return eye.y - SeaAt(eye);
        }

        /// <summary>The lens's water, for a capture to hold; null where its shader is not there.</summary>
        public LensDrops? Lens => _lens;

        /// <summary>
        /// The arms of the seat looked out of, from its own eyes only: none from a detached
        /// view, a station or the menu's, nor once it is out — but a picture's from a station.
        /// </summary>
        private void ShowArms(List<Dictionary<string, object>> seatsThen, List<Dictionary<string, object>> seatsNow, int eyeSeat, float alpha)
        {
            if (_arms == null)
            {
                return;
            }

            if (Station != null && StagedArms is { } staged)
            {
                _arms.Stage(StagedArmsSeat ?? Math.Max(loop.LocalSeat, 0), staged, 0.25f, Undercover(EyeInShip), staged == ArmMove.Swim ? EyeOverSea() : 0f);
            }
            else if (Station == null && !loop.InMenu && eyeSeat >= 0 && eyeSeat < seatsNow.Count && !(bool)seatsNow[eyeSeat]["out"])
            {
                _arms.Show(eyeSeat, seatsThen[eyeSeat], seatsNow[eyeSeat], alpha, Undercover(EyeInShip), Time.deltaTime, ArmPoses.Of(seatsNow[eyeSeat]) == ArmMove.Swim ? EyeOverSea() : 0f);
            }
            else
            {
                _arms.Hide();
            }
        }

        /// <summary>The seat looked out of: the player's while it is in, else the first seat still in; -1 for none.</summary>
        private int EyeSeat(List<Dictionary<string, object>> seats)
        {
            if (Watched >= 0 && Watched < seats.Count && !(bool)seats[Watched]["out"])
            {
                return Watched;
            }

            // A replay's eyes are its own (ReplayEyes): the seat chosen while it is in.
            if (loop.Eyes != null)
            {
                return loop.Eyes.Target(loop.Current);
            }

            // The single picker (SpectateOrder): the player's own eyes while it is in, then the
            // best-placed seat's, until Q / E moves to another.
            if (loop.Stats != null && Watched < 0)
            {
                _spectate ??= new SpectateOrder(loop.LocalSeat, loop.Stats);
                int step = LocalInputSource.CyclePressed();
                if (step != 0)
                {
                    _spectate.Cycle(loop.Current, step);
                }

                return _spectate.Target(loop.Current);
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
        /// level while her deck tilts round it. A seat's eye is held this side of the wall its
        /// lean on a listing ship would stand it in (EyeHold), on the surfaces it stands on and
        /// under its piece's pose, where they are given. Where the eye is, in the world.
        /// </summary>
        private Vector3 Look(Vector3 pieceAt, Quaternion pieceTurn, int up, Vec3 feet, double yaw, double pitch, Surfaces? here = null, ShipPose? pose = null, double height = EyeClearance.EyeHeight)
        {
            Vector3 ahead = pieceTurn * Axes.Point(Faces.ToShip(up) * Axes.Ahead(yaw));
            float heading = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;

            // Ducked, the eye stands as far along the world's up as carries it height up its body's
            // upright (EyeClearance.Reach): on a listing ship it ducks only as far as it still has to.
            Vector3 bodyUp = pieceTurn * Axes.Point(Faces.ToShip(up) * Vec3.Up);
            float reach = (float)EyeClearance.Reach(bodyUp.y, height);
            Vector3 eye = pieceAt + (pieceTurn * Axes.Point(feet)) + (Vector3.up * reach);
            if (here != null && pose != null)
            {
                // In the frame the seat stands in: its feet, and the eye it would have.
                Basis toFrame = Faces.ToFrame(up);
                Vec3 wanted = toFrame * Axes.ToSim(Quaternion.Inverse(pieceTurn) * (eye - pieceAt));
                Vec3 held = EyeHold.Held(here, pose, toFrame * feet, wanted);
                eye = pieceAt + (pieceTurn * Axes.Point(Faces.ToShip(up) * held));
            }

            eyes.transform.SetPositionAndRotation(eye, Quaternion.Euler(-(float)pitch * Mathf.Rad2Deg, heading, 0f));
            eyes.fieldOfView = Camera.HorizontalToVerticalFieldOfView(
                Station == null && loop.Arguments.Capture.Length == 0 ? GameSettings.Current.fovDeg : HorizontalFov, eyes.aspect);
            // Where the eye is in the space of the piece it looks from; from off her, in her first standing piece's.
            Transform from = _pieces[_eyePiece < _pieces.Count ? _eyePiece : 0].Holder;
            EyeInShip = Axes.ToSim(Quaternion.Inverse(from.rotation) * (eye - from.position));
            return eye;
        }

        /// <summary>A builder's stretches (MeshBuilder.ToChunks), made and in a match on the card already (MeshBatch), as a renderer to each stretch of her under a node of its own.</summary>
        private static List<MeshRenderer> Chunked(Transform holder, string named, List<(Mesh Mesh, Material[] Materials)> chunks, uint layers)
        {
            GameObject node = new GameObject(named);
            node.transform.SetParent(holder, false);
            List<MeshRenderer> drawn = new List<MeshRenderer>();
            foreach ((Mesh mesh, Material[] used) in chunks)
            {
                drawn.Add(Draw(node.transform, mesh.name, mesh, used, layers));
            }

            return drawn;
        }

        /// <summary>Whether a person whose middle is at this ship point stands indoors (_indoors), else in a cell that is no open well.</summary>
        private bool Roofed(Vec3 waist)
        {
            return _indoors != null ? _indoors(Axes.Point(waist)) : _cells.Covered(waist);
        }

        private static MeshRenderer Draw(Transform holder, string named, Mesh mesh, Material[] materials, uint layers)
        {
            GameObject made = MeshNode.Made(named);
            made.transform.SetParent(holder, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterials = materials;
            drawn.renderingLayerMask = layers;
            return drawn;
        }
    }
}
