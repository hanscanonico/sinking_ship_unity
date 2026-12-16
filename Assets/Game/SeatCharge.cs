using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// A shove coming and a bonus worn, drawn on one person (the Godot game's BrawlerCharge and
    /// Brawler's hands, heat and marks), as ChargeLook reads them off its seat's entry: its
    /// hands glowing on its skin (the skin's map of where they are, FigureAuthoring.HandsGlow),
    /// warm white through a wind-up and hotter as a charge fills; while a charge is held,
    /// sparks streaming up and back off its fists and shoulders — more, faster and longer as it
    /// fills — and, once it walks, speed lines running back past it; and round its chest a band
    /// for each kind of bonus it has, in the kind's colour, lit from within. Sparks and lines
    /// ride the body, in the space of a holder that stands where it does; nothing of it is read
    /// for the match. A seat's own arms (FirstPersonArms) show half the glow and sparks off their
    /// fists only, rising and spreading away from the eye rather than back through it.
    /// </summary>
    public sealed class SeatCharge
    {
        /// <summary>A charge's ember and its white-hot core (the Godot game's ArtPalette.CHARGE and CHARGE_CORE).</summary>
        public static readonly Color Hot = new Color(1f, 0.416f, 0.078f);
        public static readonly Color Core = new Color(1f, 0.94f, 0.76f);

        /// <summary>How bright glowing hands, sparks and speed lines are on the screen at their fullest, before tonemapping, whatever the exposure.</summary>
        public const float HandsBright = 3f;
        public const float SparksBright = 4f;
        public const float LinesBright = 1.2f;

        /// <summary>
        /// A spark: how many stream off each point a second at an empty charge and a full one,
        /// the share of them flying at an empty one, how far up and back each flies a second, in
        /// metres, give or take, and how wide it is. Three times the Godot game's, as one of these
        /// is a mote and not a streak the width of a fist.
        /// </summary>
        public const float SparksPerSecond = 22f;
        public const float SparksPerSecondFull = 41f;
        public const float SparksFrom = 0.3f;
        public const float SparkRise = 0.6f;
        public const float SparkBack = 0.36f;
        public const float SparkWidth = 0.022f;

        /// <summary>A spark's streak as a share of the Godot game's, and of that before a seat's own eye, its width too.</summary>
        public const float Streak = 0.5f;
        public const float OwnStreak = 0.25f;

        /// <summary>A spark's life, in seconds, at an empty charge and a full one.</summary>
        public const float SparkLife = 0.55f;
        public const float SparkLifeFull = 0.3f;

        /// <summary>
        /// A speed line: how many a second, how far behind the chest each starts, how fast it
        /// runs back, m/s, and its life; how long it is at a charge's full walk; how wide; and
        /// how far under and over the chest, and to each side, they run.
        /// </summary>
        public const float LinesPerSecond = 13f;
        public const float LineFrom = 0.3f;
        public const float LineSpeed = 2f;
        public const float LineLife = 0.45f;
        public const float LineLength = 0.55f;
        public const float LineWidth = 0.02f;
        public const float LineLow = -0.85f;
        public const float LineHigh = 0.2f;
        public const float LineSide = 0.35f;

        /// <summary>
        /// A bonus's band: its middle the share of the way up the spine from the hips to the
        /// neck a chest is, and the metres ahead of the spine the middle of the chest is, each
        /// next one under the last by Step of the way where they fit, the lowest no lower than
        /// Lowest of the way, a band's depth Fill of the room it is given at most (BandRows);
        /// its half-widths across and front to back, how thick and how deep, in metres; how
        /// bright it gives off its colour, in nits for full white.
        /// </summary>
        public const float BandAt = 0.66f;
        public const float BandAhead = 0.05f;
        public const float BandStep = 0.15f;
        public const float BandLowest = 0.08f;
        public const float BandFill = 0.85f;
        public const float BandAcross = 0.205f;
        public const float BandFront = 0.155f;
        public const float BandThick = 0.016f;
        public const float BandDeep = 0.055f;
        public const float BandGlow = 40f;

        private const int BandSegments = 40;
        private const int DotSide = 32;

        private static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");
        private static readonly int AlbedoAffectEmissive = Shader.PropertyToID("_AlbedoAffectEmissive");

        /// <summary>How much of the skin's own colour its glow is given off through: all of it on a seat's own arms, under its eye (#277), none on a person seen across a room.</summary>
        public float ThroughSkin => _own ? 1f : 0f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseColorMap = Shader.PropertyToID("_BaseColorMap");

        private static Texture2D? _dot;
        private static Mesh? _band;

        private readonly FigureKit _kit;
        private readonly Transform _holder;
        private readonly bool _own;
        private readonly ParticleSystem _sparks;
        private readonly ParticleSystemRenderer _sparksDrawn;
        private readonly ParticleSystem? _lines;
        private readonly ParticleSystemRenderer? _linesDrawn;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly System.Random _random;
        private readonly List<(SkinnedMeshRenderer Mesh, int Slot)> _skin = new List<(SkinnedMeshRenderer, int)>();
        private readonly List<Transform> _points = new List<Transform>();
        private readonly List<MeshRenderer> _bands = new List<MeshRenderer>();
        private readonly List<ChargeLook.Band> _worn = new List<ChargeLook.Band>();
        private readonly List<float> _depths = new List<float>();

        private Transform? _chest;
        private Transform? _root;
        private Transform? _hips;
        private Transform? _neck;

        private PlayerState.PlayerAction _action;
        private float _since;
        private float _glow = -1f;
        private float _heat = -1f;
        private float _sparksOwed;
        private float _linesOwed;
        private int _next;
        private bool _flowing;

        /// <summary>
        /// The charge of one person, its sparks and lines in a holder made under a parent — a
        /// person's, kept where it stands (Follow) — or, for a seat's own arms, in the holder
        /// given, which they hang from.
        /// </summary>
        public SeatCharge(FigureKit kit, Transform parent, bool own, int seed, string named)
        {
            _kit = kit;
            _own = own;
            _random = new System.Random(seed);
            _holder = own ? parent : new GameObject(named + " charge").transform;
            if (!own)
            {
                _holder.SetParent(parent, false);
            }

            _sparks = System(_holder, "Sparks", kit.Charge, own ? 200 : 400, out _sparksDrawn, Shrinking());
            if (!own)
            {
                _lines = System(_holder, "Speed lines", kit.Charge, 40, out ParticleSystemRenderer lines, Swelling());
                _linesDrawn = lines;
            }
        }

        /// <summary>
        /// Takes the person drawn: its hands' skin to glow, its fists — and, but on a seat's own
        /// arms, its shoulders — to stream sparks off, and where its chest is at rest to hang its
        /// bands from. Called as it is made, before anything poses it.
        /// </summary>
        public void Track(Animator person, IEnumerable<SkinnedMeshRenderer> meshes)
        {
            _skin.Clear();
            foreach (SkinnedMeshRenderer mesh in meshes)
            {
                Material[] slots = mesh.sharedMaterials;
                for (int slot = 0; slot < slots.Length; slot++)
                {
                    if (_kit.IsSkin(slots[slot]))
                    {
                        _skin.Add((mesh, slot));
                    }
                }
            }

            _glow = -1f;
            _heat = -1f;
            _points.Clear();
            HumanBodyBones[] from = _own
                ? new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand }
                : new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm };
            foreach (HumanBodyBones bone in from)
            {
                Transform? found = person.GetBoneTransform(bone);
                if (found != null)
                {
                    _points.Add(found);
                }
            }

            if (_own)
            {
                return;
            }

            // Where a band hangs: on the line from the hips up to the neck (Hang).
            _root = person.transform;
            _chest = person.GetBoneTransform(HumanBodyBones.Chest) ?? person.GetBoneTransform(HumanBodyBones.Spine);
            _hips = person.GetBoneTransform(HumanBodyBones.Hips);
            _neck = person.GetBoneTransform(HumanBodyBones.Neck) ?? person.GetBoneTransform(HumanBodyBones.Head);
        }

        /// <summary>
        /// Shows a seat in an action, a charge of so many ticks held — so full —, going at a
        /// share of a charge's walk, so many seconds on from the last frame: the hands' glow, at
        /// a share of its own for a seat's own arms; the sparks and lines.
        /// </summary>
        public void Show(PlayerState.PlayerAction action, int charge, float fill, float moving, float seconds)
        {
            if (action != _action)
            {
                _action = action;
                _since = 0f;
            }
            else
            {
                _since += seconds;
            }

            Hang();
            float glow = ChargeLook.Glow(action, _since) * (_own ? ChargeLook.OwnGlow : 1f);
            float heat = action == PlayerState.PlayerAction.Charge || (action == PlayerState.PlayerAction.Active && charge > 0) ? fill : 0f;
            Glow(glow, heat);

            bool sparks = ChargeLook.Sparks(action, charge);
            if (!sparks && !_flowing)
            {
                return;
            }

            Follow();
            if (sparks)
            {
                Stream(fill, moving, seconds);
            }
            else
            {
                _sparksOwed = 0f;
                _linesOwed = 0f;
            }

            // What has flown goes on to its end, and then nothing is stepped until a charge again.
            _sparks.Simulate(seconds, true, false, false);
            _lines?.Simulate(seconds, true, false, false);
            _flowing = sparks || _sparks.particleCount > 0 || (_lines != null && _lines.particleCount > 0);
        }

        /// <summary>Draws none of it: a person not drawn, its hands cold and nothing in the air.</summary>
        public void Hide()
        {
            Glow(0f, 0f);
            if (_flowing)
            {
                _sparks.Clear(true);
                _lines?.Clear(true);
                _flowing = false;
            }

            _action = PlayerState.PlayerAction.Idle;
        }

        /// <summary>
        /// Wears a band round the chest for each kind of bonus a seat has (ChargeLook.Bands),
        /// each in its kind's mark and deeper for its copies; the bands of kinds no longer held
        /// come off.
        /// </summary>
        public void Wear(IEnumerable<int> held, IReadOnlyList<BonusKind> kinds)
        {
            List<ChargeLook.Band> worn = ChargeLook.Bands(held);
            if (Same(worn, _worn) || _hips == null || _neck == null)
            {
                return;
            }

            _worn.Clear();
            _worn.AddRange(worn);
            while (_bands.Count < worn.Count)
            {
                _bands.Add(MakeBand(_bands.Count));
            }

            for (int at = 0; at < _bands.Count; at++)
            {
                bool shown = at < worn.Count && worn[at].Kind >= 0 && worn[at].Kind < kinds.Count;
                _bands[at].enabled = shown;
                if (!shown)
                {
                    continue;
                }

                Vec4 mark = kinds[worn[at].Kind].Mark;
                Color colour = new Color((float)mark.X, (float)mark.Y, (float)mark.Z);
                MaterialPropertyBlock coat = new MaterialPropertyBlock();
                coat.SetColor(BaseColor, colour);
                coat.SetColor(EmissiveColor, colour.linear * BandGlow);
                _bands[at].SetPropertyBlock(coat);
            }

            Hang();
        }

        /// <summary>The bands, on the rendering layers of where the person stands.</summary>
        public void Layers(uint layers)
        {
            foreach (MeshRenderer band in _bands)
            {
                band.renderingLayerMask = layers;
            }
        }

        /// <summary>Destroys what it made, whatever of it is not gone already with what it hung under.</summary>
        public void Destroy()
        {
            if (!_own && _holder != null)
            {
                Gone(_holder.gameObject);
            }
            else if (_own && _sparks != null)
            {
                Gone(_sparks.gameObject);
            }

            foreach (MeshRenderer band in _bands)
            {
                if (band != null)
                {
                    Gone(band.gameObject);
                }
            }
        }

        /// <summary>Whether sparks are in the air: the tests' look.</summary>
        public int Sparks => _sparks.particleCount;

        /// <summary>How brightly the hands glow now, 0…1 of their fullest.</summary>
        public float HandsGlow => Mathf.Max(_glow, 0f);

        /// <summary>How many bands are worn now.</summary>
        public int Bands => _worn.Count;

        /// <summary>The bands worn now, a kind each with its copies.</summary>
        public IReadOnlyList<ChargeLook.Band> Worn => _worn;

        /// <summary>
        /// Where each band of so many times its own depth lies on a spine so long, in the
        /// figure's metres: the share of the way up it from the hips and the multiple of
        /// BandDepth it is drawn at. BandStep apart from BandAt down, as three always lay,
        /// where they fit above BandLowest; else closer, each pair no nearer than their depths
        /// over BandFill; else all thinner alike so none touch, the deepest keeping its lead
        /// (the Rust game's ADR 0112).
        /// </summary>
        public static List<(float Share, float Deep)> BandRows(IReadOnlyList<float> depths, float spine)
        {
            List<(float Share, float Deep)> rows = new List<(float, float)>();
            if (depths.Count == 0)
            {
                return rows;
            }

            float length = Mathf.Max(spine, 1e-3f);
            float room = (BandAt - BandLowest) * length;
            float[] needs = new float[depths.Count - 1];
            float needed = 0f;
            float stepped = 0f;
            for (int at = 0; at < needs.Length; at++)
            {
                needs[at] = (depths[at] + depths[at + 1]) * 0.5f * BandDeep / BandFill;
                needed += needs[at];
                stepped += Mathf.Max(needs[at], BandStep * length);
            }

            float fit = 1f;
            float[] gaps = new float[needs.Length];
            for (int at = 0; at < needs.Length; at++)
            {
                if (needed > room)
                {
                    fit = room / needed;
                    gaps[at] = needs[at] * fit;
                }
                else if (stepped <= room)
                {
                    gaps[at] = Mathf.Max(needs[at], BandStep * length);
                }
                else
                {
                    gaps[at] = needs[at] + ((room - needed) / needs.Length);
                }
            }

            float share = BandAt;
            rows.Add((share, depths[0] * fit));
            for (int at = 0; at < gaps.Length; at++)
            {
                share -= gaps[at] / length;
                rows.Add((share, depths[at + 1] * fit));
            }

            return rows;
        }

        /// <summary>Stands a person's holder where the person stands, upright with it: sparks and lines ride the body.</summary>
        private void Follow()
        {
            if (!_own && _root != null)
            {
                _holder.SetPositionAndRotation(_root.position, _root.rotation);
            }
        }

        private void Stream(float fill, float moving, float seconds)
        {
            if (_points.Count == 0)
            {
                return;
            }

            // Sparks: a share of them at an empty charge, all at a full one, faster and longer.
            float share = Mathf.Lerp(SparksFrom, 1f, fill);
            float rate = Mathf.Lerp(SparksPerSecond, SparksPerSecondFull, fill) * share * _points.Count * (_own ? 0.5f : 1f);
            float life = Mathf.Lerp(SparkLife, SparkLifeFull, fill);
            float speed = 1f / life;
            _sparksOwed += rate * seconds;
            while (_sparksOwed >= 1f)
            {
                _sparksOwed -= 1f;
                Transform from = _points[_next++ % _points.Count];
                Vector3 at = _holder.InverseTransformPoint(from.position);
                float lift = 0.7f + (0.6f * (float)_random.NextDouble());
                float lateral = (float)_random.NextDouble() - 0.5f;
                Vector3 flight;
                if (_own)
                {
                    // Off a seat's own fists: up and out to its side, a little ahead, never back through its eye.
                    float outward = at.x >= 0f ? 1f : -1f;
                    flight = (Vector3.up * SparkRise * 2f * lift) + (Vector3.right * outward * SparkBack * (0.4f + lateral + 0.5f)) + (Vector3.forward * 0.15f);
                }
                else
                {
                    flight = (Vector3.up * SparkRise * 2.5f * lift) - (Vector3.forward * SparkBack * 2.5f) + (Vector3.right * lateral);
                }

                ParticleSystem.EmitParams spark = new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = flight * 0.4f * speed,
                    startLifetime = life * (0.8f + (0.4f * (float)_random.NextDouble())),
                    startSize = SparkWidth * (_own ? OwnStreak : 1f) * (0.7f + (0.6f * (float)_random.NextDouble())),
                };
                _sparks.Emit(spark, 1);
            }

            // Its streak's length, half the Godot game's — a mote, not a bolt —, longer as the charge
            // fills; and shorter still before the eye, where a spark is a hand's breadth away.
            _sparksDrawn.velocityScale = (_own ? OwnStreak : Streak) * (0.03f + (0.04f * fill)) / (0.4f * speed);
            Bright(_sparksDrawn, Color.Lerp(Hot, Core, 0.25f * fill) * (SparksBright * (0.6f + (0.4f * fill))));

            if (_lines == null || _linesDrawn == null || _chest == null || moving <= 0.05f)
            {
                _linesOwed = 0f;
                return;
            }

            Vector3 chest = _holder.InverseTransformPoint(_chest.position);
            _linesOwed += LinesPerSecond * seconds;
            while (_linesOwed >= 1f)
            {
                _linesOwed -= 1f;
                float height = Mathf.Lerp(LineLow, LineHigh, (float)_random.NextDouble());
                float side = ((float)_random.NextDouble() - 0.5f) * 2f * LineSide;
                ParticleSystem.EmitParams line = new ParticleSystem.EmitParams
                {
                    position = new Vector3(side, chest.y + height, chest.z - LineFrom),
                    velocity = Vector3.back * LineSpeed,
                    startLifetime = LineLife,
                    startSize = LineWidth,
                };
                _lines.Emit(line, 1);
            }

            _linesDrawn.velocityScale = LineLength * moving / LineSpeed;
            Bright(_linesDrawn, Color.Lerp(Core, Hot, 0.4f) * (LinesBright * moving * (0.4f + (0.6f * fill))));
        }

        /// <summary>The hands' skin given off so brightly, 0…1, warm white going toward a charge's ember as it fills.</summary>
        private void Glow(float glow, float heat)
        {
            if (Mathf.Approximately(glow, _glow) && Mathf.Approximately(heat, _heat))
            {
                return;
            }

            _glow = glow;
            _heat = heat;
            Color colour = Color.Lerp(Core, Hot, 0.25f + (0.5f * heat)).linear * (HandsBright * glow);
            foreach ((SkinnedMeshRenderer mesh, int slot) in _skin)
            {
                if (mesh == null)
                {
                    continue;
                }

                mesh.GetPropertyBlock(_block, slot);
                _block.SetColor(EmissiveColor, colour);
                _block.SetFloat(AlbedoAffectEmissive, ThroughSkin);
                mesh.SetPropertyBlock(_block, slot);
            }
        }

        private void Bright(Renderer drawn, Color colour)
        {
            drawn.GetPropertyBlock(_block);
            _block.SetColor(EmissiveColor, colour.linear);
            drawn.SetPropertyBlock(_block);
        }

        /// <summary>
        /// Hangs each band round the body as it is posed now: on the line from its hips to its
        /// neck, as far up it as a chest is and a little ahead of it, each next one lower
        /// (BandRows), square to that line and facing the way the person does — so a band stays
        /// round the chest of a body bent, crawling, scrambling or swimming —, as deep as its
        /// copies make it.
        /// </summary>
        private void Hang()
        {
            if (_worn.Count == 0 || _root == null || _hips == null || _neck == null)
            {
                return;
            }

            Vector3 hips = _hips.position;
            Vector3 neck = _neck.position;
            Vector3 up = neck - hips;
            if (up.sqrMagnitude < 1e-6f)
            {
                return;
            }

            Vector3 ahead = Vector3.ProjectOnPlane(_root.forward, up);
            Quaternion turn = Quaternion.LookRotation(ahead.sqrMagnitude > 1e-6f ? ahead : _root.forward, up);
            Vector3 before = turn * Vector3.forward * (BandAhead * _root.lossyScale.z);
            float scale = Mathf.Max(_root.lossyScale.y, 1e-3f);
            _depths.Clear();
            foreach (ChargeLook.Band band in _worn)
            {
                _depths.Add(band.Depth());
            }

            List<(float Share, float Deep)> rows = BandRows(_depths, up.magnitude / scale);
            for (int at = 0; at < rows.Count && at < _bands.Count; at++)
            {
                Transform placed = _bands[at].transform;
                placed.SetPositionAndRotation(Vector3.LerpUnclamped(hips, neck, rows[at].Share) + before, turn);
                placed.localScale = new Vector3(1f, rows[at].Deep, 1f);
            }
        }

        /// <summary>A band round the chest, the so-manyth down, under the person: Hang puts it there.</summary>
        private MeshRenderer MakeBand(int index)
        {
            GameObject made = MeshNode.Made("Bonus band " + index);
            made.transform.SetParent(_root, false);
            made.transform.localScale = Vector3.one;
            made.GetComponent<MeshFilter>().sharedMesh = Band();
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterial = _kit.Band;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            return drawn;
        }

        private static ParticleSystem System(Transform under, string named, Material charge, int most, out ParticleSystemRenderer drawn, ParticleSystem.MinMaxCurve size)
        {
            GameObject made = new GameObject(named, typeof(ParticleSystem));
            made.transform.SetParent(under, false);
            ParticleSystem system = made.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = most;
            main.playOnAwake = false;
            main.loop = false;
            main.startSpeed = 0f;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule sized = system.sizeOverLifetime;
            sized.enabled = true;
            sized.size = size;
            drawn = made.GetComponent<ParticleSystemRenderer>();
            Material own = new Material(charge) { name = named };
            own.SetTexture(BaseColorMap, Dot());
            drawn.sharedMaterial = own;
            drawn.renderMode = ParticleSystemRenderMode.Stretch;
            drawn.lengthScale = 1f;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.renderingLayerMask = MatchView.Indoors | MatchView.OpenAir;

            // Played and paused at once: Show steps it, by the frames it is shown on.
            system.Play();
            system.Pause();
            return system;
        }

        /// <summary>A spark shrinks to nothing over its life: it burns out.</summary>
        private static ParticleSystem.MinMaxCurve Shrinking()
        {
            return new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.08f, 1f), new Keyframe(1f, 0f)));
        }

        /// <summary>A speed line swells in and thins out again as it runs back.</summary>
        private static ParticleSystem.MinMaxCurve Swelling()
        {
            return new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f)));
        }

        /// <summary>A soft white dot, opaque at its middle and gone at its edge: every spark and line is one, stretched.</summary>
        public static Texture2D Dot()
        {
            if (_dot != null)
            {
                return _dot;
            }

            _dot = new Texture2D(DotSide, DotSide, TextureFormat.RGBA32, false) { name = "Charge dot", wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[DotSide * DotSide];
            for (int y = 0; y < DotSide; y++)
            {
                for (int x = 0; x < DotSide; x++)
                {
                    float u = ((x + 0.5f) / DotSide * 2f) - 1f;
                    float v = ((y + 0.5f) / DotSide * 2f) - 1f;
                    float r = Mathf.Clamp01((u * u) + (v * v));
                    float a = (1f - r) * (1f - r);
                    pixels[(y * DotSide) + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            _dot.SetPixels32(pixels);
            _dot.Apply(false, true);
            return _dot;
        }

        /// <summary>
        /// A band: a flat ring round the up axis, elliptical — so wide across and front to back
        /// at its outside, so thick inward and so deep —, its middle at the origin.
        /// </summary>
        public static Mesh Band()
        {
            if (_band != null)
            {
                return _band;
            }

            List<Vector3> points = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<int> faces = new List<int>();

            // Four faces round the section: outside, top, inside, bottom; each its own corners, so its edges are sharp.
            for (int side = 0; side < 4; side++)
            {
                int first = points.Count;
                for (int around = 0; around <= BandSegments; around++)
                {
                    float turn = around * 2f * Mathf.PI / BandSegments;
                    float c = Mathf.Cos(turn);
                    float s = Mathf.Sin(turn);
                    Vector3 outer = new Vector3(c * BandAcross, 0f, s * BandFront);
                    Vector3 inner = new Vector3(c * (BandAcross - BandThick), 0f, s * (BandFront - BandThick));
                    Vector3 outward = new Vector3(c / BandAcross, 0f, s / BandFront).normalized;
                    Vector3 up = Vector3.up * (BandDeep * 0.5f);
                    switch (side)
                    {
                        case 0:
                            points.Add(outer - up);
                            points.Add(outer + up);
                            normals.Add(outward);
                            normals.Add(outward);
                            break;
                        case 1:
                            points.Add(outer + up);
                            points.Add(inner + up);
                            normals.Add(Vector3.up);
                            normals.Add(Vector3.up);
                            break;
                        case 2:
                            points.Add(inner + up);
                            points.Add(inner - up);
                            normals.Add(-outward);
                            normals.Add(-outward);
                            break;
                        default:
                            points.Add(inner - up);
                            points.Add(outer - up);
                            normals.Add(Vector3.down);
                            normals.Add(Vector3.down);
                            break;
                    }
                }

                for (int around = 0; around < BandSegments; around++)
                {
                    int a = first + (around * 2);
                    int b = a + 2;

                    // Unity's front face is the one its corners go round clockwise, seen from: out of the section.
                    faces.Add(a);
                    faces.Add(a + 1);
                    faces.Add(b);
                    faces.Add(b);
                    faces.Add(a + 1);
                    faces.Add(b + 1);
                }
            }

            _band = new Mesh { name = "Bonus band" };
            _band.SetVertices(points);
            _band.SetNormals(normals);
            _band.SetTriangles(faces, 0);
            _band.RecalculateBounds();
            return _band;
        }

        private static bool Same(List<ChargeLook.Band> one, List<ChargeLook.Band> other)
        {
            if (one.Count != other.Count)
            {
                return false;
            }

            for (int at = 0; at < one.Count; at++)
            {
                if (!one[at].Equals(other[at]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Destroys something made, at once outside play — in an edit-mode test — and at the frame's end in it.</summary>
        private static void Gone(Object made)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(made);
            }
            else
            {
                Object.DestroyImmediate(made);
            }
        }
    }
}
