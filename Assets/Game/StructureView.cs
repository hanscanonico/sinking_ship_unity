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

        [SerializeField]
        [Tooltip("A puff of her funnel's smoke: lit, see-through, its strength its colour's alpha.")]
        private Material? smoke = null;

        /// <summary>
        /// Her funnel's smoke, the Godot game's (FxPlanner._smoke_level, SinkingFx._show_smoke,
        /// FxGrains.funnel_smoke): from her last funnel, none before the sinking starts, thicker
        /// in SmokeSteps steps of its progress, and none once the funnel is half down. Puffs
        /// rise off its top, slow, and stream off downwind as a long trail for SmokeLife
        /// seconds, growing from SmokeBorn to SmokeGrown times their size and thinning as they
        /// go: each is drawn as the frames of the smoke's trail sheet (tools/fetch_textures.py,
        /// TRAIL_SIDE), fainter a frame at a time, since HDRP's lit material takes no colour,
        /// and so no fade, from a particle. Puffs that faded by shrinking, over a short life,
        /// stood as one dark puff on a stalk over her funnel (#234).
        /// </summary>
        public const double SmokeSteps = 12.0;
        public const float SmokeLife = 16f;
        public const int SmokeGrains = 160;
        public const float SmokeOpacity = 0.42f;
        public const float SmokeBorn = 0.5f;
        public const float SmokeGrown = 8.0f;
        public const float SmokePuff = 2.4f;

        /// <summary>How see-through the thinnest smoke is at most, as a share of SmokeOpacity.</summary>
        public const float SmokeFaintest = 0.6f;

        /// <summary>
        /// How fast a puff rises off the funnel's top, in metres a second, slowing to the
        /// wind's own rise over SmokeRising of its life. A drag on it in Unity's way, by the
        /// puff's size, stopped the puffs dead, the wind's drift with them, in one blob.
        /// </summary>
        public const float SmokeRise = 2.0f;
        public const float SmokeRising = 0.2f;

        /// <summary>The trail sheet's frames along a side: a puff ages through its square.</summary>
        public const int SmokeFrames = 4;

        /// <summary>
        /// How fast the funnel's smoke drifts downwind, in metres a second along SmokeWind, so
        /// its trail streams SmokeDrift times SmokeLife off her funnel.
        /// </summary>
        public const float SmokeDrift = 5f;

        /// <summary>The wind the smoke drifts in, in the sim's axes, as an acceleration.</summary>
        public static readonly Vec3 SmokeWind = new Vec3(-0.45, 0.1, 0.12);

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
            public ParticleSystem? Smoke;
            public double Level = -1.0;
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

            /// <summary>Its rim, its shards and where each comes to rest, its loose planks and the torn ends on the walls: none for a deck too small to break up.</summary>
            public GameObject? Rim;
            public Transform[] Shards = Array.Empty<Transform>();
            public (Vector3 At, Quaternion Turn)[] Rests = Array.Empty<(Vector3, Quaternion)>();
            public GameObject? Loose;
            public GameObject? Torn;
            public double Shown = -1.0;
        }

        private readonly List<Leaf> _leaves = new List<Leaf>();
        private readonly List<Funnel> _funnels = new List<Funnel>();
        private readonly List<Deck> _decks = new List<Deck>();

        /// <summary>What it made under her ship's node, and where along her each stands: hung under its piece's (MatchView.Hang).</summary>
        private readonly List<(Transform Node, double X)> _hung = new List<(Transform Node, double X)>();
        private CellMap? _cells;
        private bool _made;

        /// <summary>Her shell, cells, rooms and seams, while what is drawn apart of her is made over them (Part); let go once it is.</summary>
        private ShipDrawing.BodyFrame? _frame;

        private void LateUpdate()
        {
            MatchSim? sim = loop.Sim;
            if (sim == null || view.Ship == null)
            {
                return;
            }

            ShipLayout layout = sim.Config.Ship;
            SinkSchedule schedule = sim.Schedule;
            if (!_made)
            {
                Make(layout, schedule, view.Ship, view.Kit, null);
            }

            int tickThen = (int)loop.Previous["tick"];
            int tickNow = (int)loop.Current["tick"];
            float alpha = loop.Alpha;
            double tick = tickThen + ((tickNow - tickThen) * (double)alpha);
            ShipPose then = schedule.PoseAt(tickThen);
            ShipPose now = schedule.PoseAt(tickNow);
            ShowLeaves(then, now, alpha);
            ShowFunnels(layout, now, tick);
            ShowSmoke(sim, now, tick);
            ShowDecks(now, tickNow, tick);

            // Each under the piece of her it stands on, once she is in pieces.
            foreach ((Transform node, double x) in _hung)
            {
                view.Hang(node, view.PieceAt(x));
            }
        }

        /// <summary>
        /// Makes what is drawn apart of her — the doors that slide shut at her hit, the kit's
        /// where it has them, her funnels and the decks that fall — under her ship's node, over
        /// her shell, cells, rooms and seams if given, else worked out here once; once only.
        /// MatchView makes it as her load's last step, under her ship still hidden, over the
        /// frame her body was worked out on: made on her first frame shown, a frame worked out
        /// again for every part of each funnel, it held that frame for two seconds (#312).
        /// Made on her first frame where nothing made it before.
        /// </summary>
        public void Make(ShipLayout layout, SinkSchedule? schedule, Transform ship, ModelKit? kit, ShipDrawing.BodyFrame? frame)
        {
            if (_made)
            {
                return;
            }

            _made = true;
            if (layout.Structure == null)
            {
                return;
            }

            _frame = frame;
            MakeParts(layout, schedule, ship, kit);
            _frame = null;
        }

        private void MakeParts(ShipLayout layout, SinkSchedule? schedule, Transform ship, ModelKit? kit)
        {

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
                    bool modelled = kit != null && kit.Has(DoorFittings.Sliding);
                    GameObject? model = modelled
                        ? Fittings.Loose(kit!, DoorFittings.Sliding, ship, "Door " + door.Name)
                        : null;
                    MeshRenderer drawn = model != null
                        ? model.GetComponentInChildren<MeshRenderer>()
                        : Made("Door " + door.Name, ship, leafMesh, paints, MatchView.Indoors);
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
                Transform node = Node("Funnel " + standing.Value.Name, ship);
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

            // The smoke off her last funnel, as her blockers list them.
            for (int index = layout.Blockers.Count - 1; index >= 0; index--)
            {
                ShipBlocker blocker = layout.Blockers[index];
                if (smoke != null && apart.Funnels.TryGetValue(blocker, out ShipFitting? smoking))
                {
                    Funnel? funnel = _funnels.Find(each => each.Fitting == smoking);
                    if (funnel != null)
                    {
                        funnel.Smoke = Smoke(funnel.Standing, Axes.Point(blocker.Centre.X, blocker.Top, blocker.Centre.Y), (float)blocker.Radius);
                    }

                    break;
                }
            }

            foreach (KeyValuePair<ShipPlatform, SinkSchedule.Scheduled> collapse in apart.Collapses)
            {
                Transform node = Node("Deck " + collapse.Key.Name, ship);
                double x = collapse.Key.Area.GetCenter().X;
                _hung.Add((node, x));
                DeckWreck wreck = new DeckWreck(collapse.Key);
                Deck deck = new Deck
                {
                    Platform = collapse.Key,
                    Collapse = collapse.Value,
                    Node = node,
                    Floor = FloorBeneath(layout, collapse.Key),
                };
                List<MeshRenderer> drawn = new List<MeshRenderer>();
                if (!wreck.Breaks)
                {
                    drawn.AddRange(Part(layout, node, "deck", mesh => ShipDrawing.Platform(mesh, collapse.Key), MatchView.Trodden));
                }
                else
                {
                    // Every piece made up front: a mesh made as the deck falls would stall the frame.
                    Transform rim = Node("rim", node);
                    drawn.AddRange(Part(layout, rim, "rim", wreck.DrawRim, MatchView.Trodden));
                    deck.Rim = rim.gameObject;
                    deck.Shards = new Transform[wreck.Outlines.Count];
                    deck.Rests = new (Vector3, Quaternion)[wreck.Outlines.Count];
                    for (int index = 0; index < wreck.Outlines.Count; index++)
                    {
                        int shard = index;
                        deck.Shards[index] = Node("shard " + index, node);
                        drawn.AddRange(Part(layout, deck.Shards[index], "shard", mesh => wreck.DrawShard(mesh, shard), MatchView.Trodden));
                        deck.Rests[index] = (Axes.Point(wreck.Rests[index].Origin), Axes.Rotation(wreck.Rests[index].Basis));
                    }

                    Transform loose = Node("loose planks", node);
                    Part(layout, loose, "loose", wreck.DrawLoose, MatchView.Trodden);
                    deck.Loose = loose.gameObject;
                    Transform torn = Node("Torn " + collapse.Key.Name, ship);
                    _hung.Add((torn, x));
                    Part(layout, torn, "torn", wreck.DrawTorn);
                    deck.Torn = torn.gameObject;
                }

                deck.Drawn = drawn.ToArray();
                _decks.Add(deck);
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

                bool inside = _cells.Covered(box.GetCenter());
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

        /// <summary>A stream of smoke off a funnel's top, idle: puffs in the world, drifting downwind.</summary>
        private ParticleSystem Smoke(Transform standing, Vector3 top, float radius)
        {
            GameObject made = new GameObject("Smoke", typeof(ParticleSystem));
            made.transform.SetParent(standing, false);
            made.transform.localPosition = top;
            made.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
            ParticleSystem system = made.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = SmokeLife;
            main.maxParticles = SmokeGrains * 2;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.playOnAwake = false;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = Mathf.Min(radius * 0.6f, 0.45f);
            // It drifts downwind at SmokeDrift, rising off the funnel at SmokeRise first.
            ParticleSystem.VelocityOverLifetimeModule drift = system.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            Vector3 wind = Axes.Point(SmokeWind.Normalized()) * SmokeDrift;
            AnimationCurve steady = AnimationCurve.Constant(0f, 1f, 1f);
            drift.x = new ParticleSystem.MinMaxCurve(wind.x, steady);
            drift.z = new ParticleSystem.MinMaxCurve(wind.z, steady);
            float rise = Mathf.Max(SmokeRise, wind.y);
            drift.y = new ParticleSystem.MinMaxCurve(
                rise, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(SmokeRising, wind.y / rise), new Keyframe(1f, wind.y / rise)));

            // Born at SmokeBorn of its size right over the funnel, no gap under it, and spreading to SmokeGrown down its trail.
            AnimationCurve grows = new AnimationCurve(
                new Keyframe(0f, SmokeBorn / SmokeGrown, 2f, 2f), new Keyframe(1f, 1f, 0.3f, 0.3f));
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, grows);

            // Ageing through the trail sheet's frames, each fainter than the last.
            ParticleSystem.TextureSheetAnimationModule ages = system.textureSheetAnimation;
            ages.enabled = true;
            ages.mode = ParticleSystemAnimationMode.Grid;
            ages.numTilesX = SmokeFrames;
            ages.numTilesY = SmokeFrames;
            ages.animation = ParticleSystemAnimationType.WholeSheet;
            ages.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            ages.cycleCount = 1;
            ParticleSystem.RotationOverLifetimeModule turn = system.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            ParticleSystemRenderer drawn = made.GetComponent<ParticleSystemRenderer>();
            drawn.sharedMaterial = new Material(smoke);
            drawn.renderMode = ParticleSystemRenderMode.Billboard;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.renderingLayerMask = MatchView.OpenAir;
            system.Play();
            return system;
        }

        /// <summary>
        /// Each funnel's smoke as thick as the sinking's progress has it, in SmokeSteps steps,
        /// and none once the funnel is half down (FunnelArt.down) or before she is hit.
        /// </summary>
        private void ShowSmoke(MatchSim sim, ShipPose now, double tick)
        {
            double start = Ticks.FromSeconds(sim.Config.Scenario.StartsAt);
            double end = sim.Schedule.EndTick();
            double progress = end > start ? SimMath.Clamp((tick - start) / (end - start), 0.0, 1.0) : 0.0;
            foreach (Funnel funnel in _funnels)
            {
                if (funnel.Smoke == null)
                {
                    continue;
                }

                double level = Math.Round(progress * SmokeSteps) / SmokeSteps;
                FunnelFall? fall = now.Falls.Find(each => each.Fitting.Name == funnel.Fitting.Name);
                if (fall != null && fall.Fallen(tick) >= 0.5)
                {
                    level = 0.0;
                }

                if (level == funnel.Level)
                {
                    continue;
                }

                funnel.Level = level;
                float strength = (float)level;
                ParticleSystem.MainModule main = funnel.Smoke.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f + (strength * 0.2f), 0.3f + (strength * 0.4f));
                main.startSize = new ParticleSystem.MinMaxCurve(
                    SmokeGrown * SmokePuff * (0.3f + (strength * 1.1f)), SmokeGrown * SmokePuff * (0.5f + (strength * 1.9f)));
                ParticleSystem.EmissionModule emission = funnel.Smoke.emission;
                emission.rateOverTime = strength > 0f ? SmokeGrains / SmokeLife : 0f;
                Material material = funnel.Smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                Color colour = material.GetColor("_BaseColor");
                // Thin smoke is fewer, smaller puffs, never fainter ones: at a faint share of its
                // opacity a young puff over the funnel was not seen at all, only the grown ones
                // piled up over it (#232).
                colour.a = Mathf.Lerp(SmokeFaintest, 1f, Mathf.Clamp01(strength * 1.4f)) * SmokeOpacity;
                material.SetColor("_BaseColor", colour);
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
                Break(deck, fallen);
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
        /// A deck's pieces as far (0…1) down as it has fallen: its rim on the walls till it
        /// starts, the torn ends there once it has, its shards coming apart from halfway down
        /// (DeckWreck.Apart), its loose planks once it is down.
        /// </summary>
        private static void Break(Deck deck, double fallen)
        {
            if (deck.Rim == null || fallen == deck.Shown)
            {
                return;
            }

            deck.Shown = fallen;
            float apart = (float)DeckWreck.Apart(fallen);
            for (int index = 0; index < deck.Shards.Length; index++)
            {
                deck.Shards[index].SetLocalPositionAndRotation(
                    Vector3.Lerp(Vector3.zero, deck.Rests[index].At, apart),
                    Quaternion.Slerp(Quaternion.identity, deck.Rests[index].Turn, apart));
            }

            deck.Rim.SetActive(fallen <= 0.0);
            deck.Loose!.SetActive(fallen >= 1.0);
            deck.Torn!.SetActive(fallen > 0.0);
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

        /// <summary>A part drawn under a node as her body is: its open faces, those looking into a cell, and the sea's excluder over those; a deck on the layer a brace's scuffs lie on, too.</summary>
        private MeshRenderer[] Part(ShipLayout layout, Transform node, string named, Action<MeshBuilder> draw, uint trodden = 0)
        {
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder unsea = new MeshBuilder(1);
            _frame ??= ShipDrawing.BodyFrame.Of(layout);
            ShipDrawing.Inside(layout, open, indoor, unsea, _frame);
            draw(open);
            List<MeshRenderer> drawn = new List<MeshRenderer>
            {
                Made(named, node, open.ToMesh(named), paints, MatchView.OpenAir | trodden),
                Made(named + " indoors", node, indoor.ToMesh(named + " indoors"), paints, MatchView.Indoors | trodden),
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
            GameObject made = MeshNode.Made(named);
            made.transform.SetParent(parent, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterials = materials;
            drawn.renderingLayerMask = layers;
            return drawn;
        }
    }
}
