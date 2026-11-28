using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The parts of her that move as she sinks, drawn from the schedule's pose between two
    /// snapshots (D5, D7) in her ship space, beside her one body mesh, which leaves them out
    /// (DrawnApart):
    /// <list type="bullet">
    /// <item>every door that shuts at the hit, a steel leaf sliding across its doorway as far
    /// as the pose has it shut (DoorLeaves), gone once the door has burst;</item>
    /// <item>every funnel, its casing below where it breaks off standing, and the funnel over
    /// that turned about the rim of its foot as its fall has it (the Godot game's
    /// FunnelArt.turned): leaning and shuddering from its creak, then falling faster as it goes
    /// until it lies where it lands (FunnelRest);</item>
    /// <item>every deck the schedule collapses, blinking red while it is warned, then dropping,
    /// faster as it goes and tipping on the way, to lie level on the floor beneath it (the
    /// Godot game's ShipArt.wrecked).</item>
    /// </list>
    /// It decides nothing of the match. Once her hull parts they are drawn on her first
    /// piece, as the rest of her is.
    /// </summary>
    public sealed class StructureView : MonoBehaviour
    {
        /// <summary>How thick a door's leaf is.</summary>
        public const double LeafThickness = 0.06;

        /// <summary>How far a funnel leans as it creaks, in degrees, how hard and how often it shudders, and the seconds the lean takes to come on.</summary>
        public const double LeanDeg = 3.0;
        public const double ShudderDeg = 0.5;
        public const double ShudderHz = 5.0;
        public const double Leaning = 1.0;

        /// <summary>A collapsing deck blinks this many ticks on and off while warned, and takes FallSeconds to fall.</summary>
        public const int BlinkTicks = 6;
        public const double FallSeconds = 0.5;

        /// <summary>How high over the floor beneath a fallen deck lies — a plank and a beam — and how far it tips as it falls, in radians.</summary>
        public const double WreckLift = 0.18;
        public const double WreckTilt = 0.25;

        /// <summary>The colour a warned deck blinks in, and how bright, in nits.</summary>
        public static readonly Color Flash = new Color(1.0f, 0.2f, 0.1f);
        public const float FlashGlow = 40f;

        private const int FunnelSides = 32;

        private static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        [SerializeField]
        [Tooltip("One material per ShipPaint, in its order: MatchView's.")]
        private Material[] paints = Array.Empty<Material>();

        [SerializeField]
        [Tooltip("HDRP's water exclusion material: the sea is not drawn over a face in it.")]
        private Material excluder = null!;

        /// <summary>HDRP's water exclusion material, which LooseView's things inside her are copied in too.</summary>
        public Material Excluder => excluder;

        private sealed class Leaf
        {
            public ShipOpening Door = null!;
            public MeshRenderer Drawn = null!;
            public MeshRenderer Twin = null!;

            /// <summary>Whether it is drawn as the door's model (DoorFittings.Slide), not as a slab scaled to what of it shows.</summary>
            public bool Modelled;
        }

        private sealed class Funnel
        {
            public ShipFitting Fitting = null!;
            public Transform Standing = null!;
            public double Foot;
            public Vec2 RestAlong;
            public double Rest = FunnelRest.DownDeg;
        }

        private sealed class Deck
        {
            public ShipPlatform Platform = null!;
            public SinkSchedule.Scheduled Collapse = null!;
            public Transform Node = null!;
            public MeshRenderer[] Drawn = Array.Empty<MeshRenderer>();
            public double Floor;
            public bool Lit;
        }

        private readonly List<Leaf> _leaves = new List<Leaf>();
        private readonly List<Funnel> _funnels = new List<Funnel>();
        private readonly List<Deck> _decks = new List<Deck>();

        /// <summary>What it made under her ship's node, and where along her each stands: hung under its piece's (MatchView.Hang).</summary>
        private readonly List<(Transform Node, double X)> _hung = new List<(Transform Node, double X)>();
        private CellMap? _cells;
        private bool _made;

        private void LateUpdate()
        {
            MatchRunner? runner = loop.Runner;
            if (runner == null || view.Ship == null)
            {
                return;
            }

            ShipLayout layout = runner.Sim.Config.Ship;
            SinkSchedule schedule = runner.Sim.Schedule;
            if (!_made)
            {
                Make(layout, schedule);
            }

            int tickThen = (int)loop.Previous["tick"];
            int tickNow = (int)loop.Current["tick"];
            float alpha = loop.Alpha;
            double tick = tickThen + ((tickNow - tickThen) * (double)alpha);
            ShipPose then = schedule.PoseAt(tickThen);
            ShipPose now = schedule.PoseAt(tickNow);
            ShowLeaves(then, now, alpha);
            ShowFunnels(layout, now, tick);
            ShowDecks(now, tickNow, tick);

            // Each under the piece of her it stands on, once she is in pieces.
            foreach ((Transform node, double x) in _hung)
            {
                view.Hang(node, view.PieceAt(x));
            }
        }

        private void Make(ShipLayout layout, SinkSchedule schedule)
        {
            _made = true;
            if (layout.Structure == null)
            {
                return;
            }

            _cells = new CellMap(layout.Structure);
            DrawnApart apart = DrawnApart.Of(layout, schedule);

            MeshBuilder plate = new MeshBuilder(ShipDrawing.Paints);
            plate.Box((int)ShipPaint.Steel, -0.5f * Vector3.one, 0.5f * Vector3.one);
            Mesh leafMesh = plate.ToMesh("door leaf");
            foreach (ShipOpening door in layout.Structure.Openings)
            {
                if (door.ShutsAtHit)
                {
                    // Its model where the kit has one, else a plain slab.
                    bool modelled = view.Kit != null && view.Kit.Has(DoorFittings.Sliding);
                    GameObject? model = modelled
                        ? Fittings.Loose(view.Kit!, DoorFittings.Sliding, view.Ship!, "Door " + door.Name)
                        : null;
                    MeshRenderer drawn = model != null
                        ? model.GetComponentInChildren<MeshRenderer>()
                        : Made("Door " + door.Name, view.Ship!, leafMesh, paints, MatchView.Indoors);
                    _hung.Add((model != null ? model.transform : drawn.transform, door.Centre.X));
                    drawn.enabled = false;
                    MeshRenderer twin = modelled ? drawn.transform.GetChild(0).GetComponent<MeshRenderer>() : Twin(drawn, excluder);
                    twin.enabled = false;
                    _leaves.Add(new Leaf { Door = door, Drawn = drawn, Twin = twin, Modelled = modelled });
                }
            }

            foreach (KeyValuePair<ShipBlocker, ShipFitting> standing in apart.Funnels)
            {
                ShipBlocker blocker = standing.Key;
                double foot = SimMath.Clamp(FunnelRest.BreaksAt(layout, standing.Value), blocker.Bottom, blocker.Top);
                float top = (float)blocker.Top - ShipDrawing.BlockerShort;
                Transform node = Node("Funnel " + standing.Value.Name, view.Ship!);
                _hung.Add((node, blocker.Centre.X));
                if (foot > blocker.Bottom)
                {
                    Part(layout, node, "casing", mesh => mesh.Cylinder(
                        (int)ShipPaint.Funnel,
                        Axes.Point(blocker.Centre.X, blocker.Bottom, blocker.Centre.Y),
                        (float)blocker.Radius,
                        (float)(foot - blocker.Bottom),
                        FunnelSides));
                }

                Transform upper = Node("standing", node);
                if (top > foot)
                {
                    // Buff to her black top, the fifth of her height ShipDrawing gives a funnel.
                    float band = Mathf.Max(
                        (float)foot,
                        Mathf.Lerp((float)blocker.Bottom, top, 1f - ShipDrawing.FunnelTop));
                    Part(layout, upper, "standing", mesh =>
                    {
                        if (band > (float)foot)
                        {
                            mesh.Cylinder(
                                (int)ShipPaint.Funnel,
                                Axes.Point(blocker.Centre.X, foot, blocker.Centre.Y),
                                (float)blocker.Radius,
                                band - (float)foot,
                                FunnelSides);
                        }

                        mesh.Cylinder(
                            (int)ShipPaint.FunnelTop,
                            Axes.Point(blocker.Centre.X, band, blocker.Centre.Y),
                            (float)blocker.Radius,
                            top - band,
                            FunnelSides);
                        FunnelDressing.Dress(mesh, blocker, foot, top);
                    });
                }

                _funnels.Add(new Funnel { Fitting = standing.Value, Standing = upper, Foot = foot });
            }

            foreach (KeyValuePair<ShipPlatform, SinkSchedule.Scheduled> collapse in apart.Collapses)
            {
                Transform node = Node("Deck " + collapse.Key.Name, view.Ship!);
                _hung.Add((node, collapse.Key.Area.GetCenter().X));
                MeshRenderer[] drawn = Part(layout, node, "deck", mesh => ShipDrawing.Platform(mesh, collapse.Key));
                _decks.Add(new Deck
                {
                    Platform = collapse.Key,
                    Collapse = collapse.Value,
                    Node = node,
                    Drawn = drawn,
                    Floor = FloorBeneath(layout, collapse.Key),
                });
            }
        }

        /// <summary>Each leaf across its doorway as far as the pose between two has it shut; none at all shut, or burst, not drawn.</summary>
        private void ShowLeaves(ShipPose then, ShipPose now, float alpha)
        {
            foreach (Leaf leaf in _leaves)
            {
                double shut = SimMath.Lerp(
                    DoorLeaves.ShutIn(then, leaf.Door.Name), DoorLeaves.ShutIn(now, leaf.Door.Name), alpha);
                bool burst = now.Opened.TryGetValue(leaf.Door.Name, out int opened) && opened >= 2;
                leaf.Drawn.enabled = shut > 0.0 && !burst;
                leaf.Twin.enabled = false;
                if (!leaf.Drawn.enabled)
                {
                    continue;
                }

                Aabb box = DoorLeaves.Leaf(leaf.Door, shut, LeafThickness);
                Transform placed = leaf.Drawn.transform;
                Vector3 size = Axes.Point(box.Size);
                if (leaf.Modelled)
                {
                    DoorFittings.Slide(placed, leaf.Door, shut);
                }
                else
                {
                    placed.SetLocalPositionAndRotation(Axes.Point(box.GetCenter()), Quaternion.identity);
                    placed.localScale = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                }

                bool inside = _cells != null && _cells.CellAt(box.GetCenter()) != CellMap.None;
                leaf.Drawn.renderingLayerMask = inside ? MatchView.Indoors : MatchView.OpenAir;
                leaf.Twin.enabled = inside;
            }
        }

        /// <summary>
        /// A copy of a renderer in the sea's excluder, under it so it goes where it goes: the
        /// sea is not drawn over a face of it. Off until its owner says the thing is inside her.
        /// </summary>
        public static MeshRenderer Twin(MeshRenderer drawn, Material excluder)
        {
            Mesh mesh = drawn.GetComponent<MeshFilter>().sharedMesh;
            Material[] materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int index = 0; index < materials.Length; index++)
            {
                materials[index] = excluder;
            }

            MeshRenderer twin = Made(drawn.name + " sea excluder", drawn.transform, mesh, materials, MatchView.OpenAir);
            twin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            twin.enabled = false;
            return twin;
        }

        /// <summary>Each funnel standing as its fall, if the pose has one for it, has it at a fractional tick.</summary>
        private void ShowFunnels(ShipLayout layout, ShipPose now, double tick)
        {
            foreach (Funnel funnel in _funnels)
            {
                FunnelFall? fall = now.Falls.Find(each => each.Fitting.Name == funnel.Fitting.Name);
                if (fall == null)
                {
                    funnel.Standing.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    continue;
                }

                if (funnel.RestAlong != fall.Along)
                {
                    funnel.RestAlong = fall.Along;
                    funnel.Rest = FunnelRest.Resting(layout, fall, funnel.Foot);
                }

                Transform3D turned = Turned(fall, tick, funnel.Rest, funnel.Foot);
                funnel.Standing.SetLocalPositionAndRotation(Axes.Point(turned.Origin), Axes.Rotation(turned.Basis));
            }
        }

        /// <summary>Each deck where its collapse has it at a fractional tick, blinking while warned.</summary>
        private void ShowDecks(ShipPose now, int tickNow, double tick)
        {
            foreach (Deck deck in _decks)
            {
                double fallen = tick < deck.Collapse.At
                    ? 0.0
                    : SimMath.Clamp((tick - deck.Collapse.At) * Ticks.SecondsPerTick / FallSeconds, 0.0, 1.0);
                Transform3D wrecked = Wrecked(deck.Platform, deck.Floor, fallen);
                deck.Node.SetLocalPositionAndRotation(Axes.Point(wrecked.Origin), Axes.Rotation(wrecked.Basis));
                bool lit = now.Collapsing.Contains(deck.Platform.Name) && tickNow / BlinkTicks % 2 == 0;
                if (lit == deck.Lit)
                {
                    continue;
                }

                deck.Lit = lit;
                MaterialPropertyBlock flash = new MaterialPropertyBlock();
                if (lit)
                {
                    flash.SetColor(EmissiveColor, Flash.linear * FlashGlow);
                }

                foreach (MeshRenderer drawn in deck.Drawn)
                {
                    drawn.SetPropertyBlock(flash);
                }
            }
        }

        /// <summary>
        /// Where a fall's funnel stands at a fractional tick, broken off at a foot: turned about
        /// the rim there on the side it falls — leaning and shuddering from its creak, then
        /// falling, faster as it goes, until it lies rest degrees over. Ship space to ship space.
        /// </summary>
        public static Transform3D Turned(FunnelFall fall, double tick, double rest, double foot)
        {
            double seconds = (tick - fall.WarnedAt) * Ticks.SecondsPerTick;
            double degrees = 0.0;
            if (tick >= fall.WarnedAt)
            {
                double lean = Math.Min(seconds / Leaning, 1.0);
                degrees = (LeanDeg * lean) + (ShudderDeg * lean * Math.Sin(2.0 * Math.PI * ShudderHz * seconds));
            }

            double fallen = fall.Fallen(tick);
            if (fallen > 0.0)
            {
                degrees = SimMath.Lerp(LeanDeg, Math.Max(rest, LeanDeg), fallen * fallen);
            }

            Vec3 axis = new Vec3(fall.Along.Y, 0.0, -fall.Along.X).Normalized();
            Basis turn = new Basis(axis, degrees * Math.PI / 180.0);
            Vec3 rim = FunnelRest.Rim(fall, foot);
            return new Transform3D(turn, rim - (turn * rim));
        }

        /// <summary>
        /// Where a deck is drawn fallen of the way (0…1) down from its place to its wreck:
        /// dropped, faster as it goes, to WreckLift above the floor beneath it, tipping about
        /// its middle on the way and lying level once down. Ship space to ship space.
        /// </summary>
        public static Transform3D Wrecked(ShipPlatform platform, double floorHeight, double fallen)
        {
            Vec2 middle = platform.Area.GetCenter();
            Vec3 pivot = new Vec3(middle.X, platform.Height, middle.Y);
            double drop = Math.Max(platform.Height - floorHeight - WreckLift, 0.0) * fallen * fallen;
            Basis tilt = new Basis(new Vec3(1.0, 0.0, 0.0), WreckTilt * Math.Sin(Math.PI * fallen));
            return new Transform3D(tilt, pivot - (tilt * pivot) - new Vec3(0.0, drop, 0.0));
        }

        /// <summary>The height of the highest deck under a deck's middle and lower than it — where it lands if it gives way — or its own height when none is.</summary>
        public static double FloorBeneath(ShipLayout layout, ShipPlatform platform)
        {
            Vec2 middle = platform.Area.GetCenter();
            double beneath = double.NegativeInfinity;
            foreach (ShipPlatform other in layout.Platforms)
            {
                if (other.Height < platform.Height && other.Contains(middle.X, middle.Y))
                {
                    beneath = Math.Max(beneath, other.Height);
                }
            }

            return double.IsNegativeInfinity(beneath) ? platform.Height : beneath;
        }

        /// <summary>A part drawn under a node as her body is: its open faces, those looking into a cell, and the sea's excluder over those.</summary>
        private MeshRenderer[] Part(ShipLayout layout, Transform node, string named, Action<MeshBuilder> draw)
        {
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder unsea = new MeshBuilder(1);
            ShipDrawing.Inside(layout, open, indoor, unsea);
            draw(open);
            List<MeshRenderer> drawn = new List<MeshRenderer>
            {
                Made(named, node, open.ToMesh(named), paints, MatchView.OpenAir),
                Made(named + " indoors", node, indoor.ToMesh(named + " indoors"), paints, MatchView.Indoors),
            };
            Made(named + " sea excluder", node, unsea.ToMesh(named + " sea excluder"), new[] { excluder }, MatchView.OpenAir);
            return drawn.ToArray();
        }

        private static Transform Node(string named, Transform parent)
        {
            Transform node = new GameObject(named).transform;
            node.SetParent(parent, false);
            return node;
        }

        private static MeshRenderer Made(string named, Transform parent, Mesh mesh, Material[] materials, uint layers)
        {
            GameObject made = new GameObject(named, typeof(MeshFilter), typeof(MeshRenderer));
            made.transform.SetParent(parent, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterials = materials;
            drawn.renderingLayerMask = layers;
            return drawn;
        }
    }
}
