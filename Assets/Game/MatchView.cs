using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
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
    /// physics nothing.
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
        /// second layer is the one the sky does not light (the volume profile's indirect
        /// lighting controller), so her rooms are as dark as their lamps leave them.
        /// </summary>
        public const uint OpenAir = 1;
        public const uint Indoors = 3;

        private static readonly Color[] Coats =
        {
            new Color(0.55f, 0.16f, 0.12f), new Color(0.13f, 0.25f, 0.45f), new Color(0.62f, 0.50f, 0.18f),
            new Color(0.18f, 0.38f, 0.22f), new Color(0.42f, 0.22f, 0.45f), new Color(0.70f, 0.42f, 0.20f),
            new Color(0.25f, 0.45f, 0.50f), new Color(0.50f, 0.50f, 0.48f),
        };

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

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
        private Material innerWater = null!;

        [SerializeField]
        [Tooltip("HDRP's water exclusion material: the sea is not drawn over a face in it.")]
        private Material excluder = null!;

        [SerializeField]
        private Material body = null!;

        /// <summary>
        /// A place to look from instead of a seat's — feet in ship space, a look yaw from her
        /// bow toward starboard and a pitch, in radians —, or null: the capture sweep's.
        /// </summary>
        public Vec3? Station { get; set; }

        public double StationYaw { get; set; }

        public double StationPitch { get; set; }

        /// <summary>Whether the station is a point of the world — the observer's, off her — and not of ship space.</summary>
        public bool StationInWorld { get; set; }

        private Transform _ship = null!;
        private Mesh _railings = null!;
        private Mesh _railingsIndoors = null!;
        private readonly MeshBuilder _railingBuilder = new MeshBuilder(ShipDrawing.Paints);
        private readonly MeshBuilder _railingIndoorBuilder = new MeshBuilder(ShipDrawing.Paints);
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
            ShipDrawing.Body(layout, open, indoor, unsea, DrawnApart.Of(layout, loop.Runner.Sim.Schedule));
            Draw("Body", open.ToMesh("body"), paints, OpenAir);
            Draw("Body indoors", indoor.ToMesh("body indoors"), paints, Indoors);
            Draw("Sea excluder", unsea.ToMesh("sea excluder"), new[] { excluder }, OpenAir);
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
                Draw("Inner water", _water.Mesh, new[] { innerWater }, Indoors);
            }

            _lamps = new ShipLamps(layout, _ship);
            Mesh capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            _bodies = new Renderer[config.Seats];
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
            }

            eyes.nearClipPlane = Near;
        }

        private void LateUpdate()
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
            ShipDrawing.Props(
                _propBuilder,
                runner.Sim.Config.Ship,
                (List<Dictionary<string, object>>)previous["props"],
                (List<Dictionary<string, object>>)current["props"],
                alpha);
            _propBuilder.Into(_props);
            _propIndoorBuilder.Into(_propsIndoors);
            if (_lamps != null && _lampsTick != (int)current["tick"])
            {
                _lampsTick = (int)current["tick"];
                _lamps.Show(now);
            }

            ShowSeats(runner.Sim.Config.Rules, previous, current, then, now, alpha);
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
            ShipDrawing.Railings(_railingBuilder, layout, railingHeight, _gone);
            _railingBuilder.Into(_railings);
            _railingIndoorBuilder.Into(_railingsIndoors);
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

                Renderer drawn = _bodies[index];
                drawn.enabled = !(bool)entryNow["out"] && index != eyeSeat;
                bool within = _cells != null && _cells.CellAt(feet + new Vec3(0.0, rules.BodyHeight * 0.5, 0.0)) != CellMap.None;
                drawn.renderingLayerMask = within ? Indoors : OpenAir;
                Quaternion stands = pieceTurn * Axes.Rotation(Faces.ToShip(up) * new Basis(Vec3.Up, -facing));
                Transform placed = drawn.transform;
                placed.SetPositionAndRotation(
                    pieceAt + (pieceTurn * Axes.Point(feet)) + (stands * Vector3.up * ((float)rules.BodyHeight * 0.5f)),
                    stands);
                placed.localScale = new Vector3(
                    (float)rules.BodyRadius / CapsuleRadius,
                    (float)rules.BodyHeight / CapsuleHeight,
                    (float)rules.BodyRadius / CapsuleRadius);
            }

            // A body the eyes stand inside is not drawn: it would fill the view with its inside.
            foreach (Renderer drawn in _bodies)
            {
                Vector3 offset = eye - drawn.transform.position;
                Vector3 along = drawn.transform.up;
                Vector3 across = offset - (along * Vector3.Dot(offset, along));
                if (across.magnitude < (float)rules.BodyRadius + Near + 0.1f
                    && Mathf.Abs(Vector3.Dot(offset, along)) < (float)rules.BodyHeight)
                {
                    drawn.enabled = false;
                }
            }

            // The sea's underwater look is on only where the sim has the eye in the sea, in no
            // cell of hers: a cell's water is its own.
            sea.underWater = _cells == null || _cells.CellAt(EyeInShip) == CellMap.None;
        }

        /// <summary>The seat looked out of: the player's while it is in, else the first seat still in; -1 for none.</summary>
        private int EyeSeat(List<Dictionary<string, object>> seats)
        {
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

        private void Draw(string named, Mesh mesh, Material[] materials, uint layers)
        {
            GameObject made = new GameObject(named, typeof(MeshFilter), typeof(MeshRenderer));
            made.transform.SetParent(_ship, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterials = materials;
            drawn.renderingLayerMask = layers;
        }
    }
}
