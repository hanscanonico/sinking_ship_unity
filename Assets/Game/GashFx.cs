using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// The iceberg's strike as seen (GashPlanner's cues played): sheets of white water burst up
    /// out of the gash and spurting up after it, falling back; spray mist billowing up her side
    /// over it and drifting off downwind; foam lying on the sea along it, thinning out; and the
    /// sea boiling over it where it runs deep. The white water and the mist each one particle
    /// system in the world, its grains emitted one by one from where the cue has them, so a cue
    /// never cuts another short; the foam the sea's own, a patch of it (a WaterDecal) laid where
    /// a cue has it, which rides its waves. HDRP's lit material takes no colour from a particle: how strong each kind shows
    /// is its material's alpha, and a grain fades by its size. The Godot game's GashFx.
    /// </summary>
    public sealed class GashFx : MonoBehaviour
    {
        /// <summary>The most sheets, mists and stretches of foam one strike has (GashPlanner).</summary>
        public const int Strikes = 8;
        public const int Mists = 6;
        public const int Froths = 3;

        /// <summary>Grains of white water a sheet throws, and a spurt; billows of mist a stretch throws.</summary>
        public const int SheetGrains = 160;
        public const int SpurtGrains = 50;
        public const int MistGrains = 28;

        /// <summary>A drop of white water across, at least and at most, in metres, and how deep under the sea and across a sheet it starts.</summary>
        public const float LeastDrop = 0.16f;
        public const float MostDrop = 0.42f;

        /// <summary>
        /// How big a burst's drop is drawn, as a share of the clump LeastDrop and MostDrop
        /// measure: drawn whole, a burst hung in the air as grey balls and, far off, as specks
        /// (#232).
        /// </summary>
        public const float DropDrawn = 0.4f;
        public const float SheetDepth = 0.3f;

        /// <summary>A drop at its top is StruckSlowed of its size, at its end StruckFallen: the Godot game's struck curve, StruckTop of its life up.</summary>
        public const float StruckTop = 0.45f;
        public const float StruckSlowed = 0.55f;
        public const float StruckFallen = 0.3f;

        /// <summary>
        /// A billow of mist across, in metres; how long one lives, in seconds; how far over the
        /// sea and across the gash it starts; how much of its life it climbs before it stops and
        /// drifts; and how hard the wind and its own weight take it then, in m/s².
        /// </summary>
        public const float MistPuff = 1.9f;
        public const float MistLife = 3.6f;
        public const float MistFrom = 0.3f;
        public const float MistAcross = 0.4f;
        public const float MistStops = 0.5f;
        public const float MistDrift = 1.2f;
        public const float MistSink = 0.2f;

        /// <summary>
        /// Foam lies on the sea in a patch of the sea's own foam (a WaterDecal, as her wash is):
        /// along a stretch of the gash, FrothBreadth across at full and FrothReach more at its
        /// ends, pushed FrothDrift a second off her side as it lies; over a boil, its radius
        /// round. How white it is is how thick, thinning as its time runs down.
        /// </summary>
        public const float FrothBreadth = 3.0f;
        public const float FrothReach = 1.0f;
        public const float FrothDrift = 0.25f;

        /// <summary>
        /// Over the foam the sea churns white: soft puffs ChurnLift over the sea, so the waves
        /// never bury them, ChurnRate a second over a patch at its thickest, each ChurnPuff
        /// across, rising ChurnRise a second for ChurnLife seconds.
        /// </summary>
        public const float ChurnLift = 0.35f;
        public const float ChurnRate = 26f;
        public const float ChurnPuff = 0.9f;
        public const float ChurnRise = 0.25f;
        public const float ChurnLife = 1.8f;
        public const float ChurnOpacity = 0.22f;

        /// <summary>The most patches of foam at once: the stretches and the boils of one strike, and decks going under.</summary>
        public const int Patches = Froths + GashPlanner.BoilsAlong + 8;

        /// <summary>Grains of the sea jetting in through a metre of the gash, a beat, at full.</summary>
        public const int JetGrains = 220;

        /// <summary>A jet's drop drawn as a streak: so many seconds of its flight long, JetWidth of a sheet's drop across.</summary>
        public const float JetStreak = 0.06f;
        public const float JetWidth = 0.35f;

        /// <summary>How near the eyes no puff of the wash is thrown, in metres.</summary>
        public const float WashClear = 4f;

        /// <summary>Grains of spray where a waterline meets a deck's edge, and of a splash, at full.</summary>
        public const int SprayGrains = 70;
        public const int SplashGrains = 50;

        /// <summary>
        /// The wash along a waterline: puffs WashPuff across, WashLift over the sea, WashRate a
        /// second for each metre of it at full, living WashLife seconds and drifting up the deck
        /// WashDrift a second.
        /// </summary>
        public const float WashPuff = 1.3f;
        public const float WashLift = 0.25f;
        public const float WashRate = 12f;
        public const float WashLife = 1.8f;
        public const float WashDrift = 0.4f;

        /// <summary>How strong each kind shows: its material's alpha.</summary>
        public const float WaterOpacity = 0.95f;
        public const float MistOpacity = 0.14f;

        /// <summary>
        /// Near the eye, white water is thrown as specks, never a blob in its face: a grain within
        /// Hushed metres is Speck of its size, coming up to all of it over HushEase more (the Godot
        /// game's SinkingFx.shown).
        /// </summary>
        public const float Hushed = 8f;
        public const float HushEase = 2f;
        public const float Speck = 0.3f;

        private const float Gravity = 9.8f;

        private ParticleSystem _water = null!;

        /// <summary>The sea jetting in: drops drawn drawn out along their flight, as a stream is seen.</summary>
        private ParticleSystem _stream = null!;
        private ParticleSystem _mist = null!;
        private ParticleSystem _churn = null!;

        /// <summary>The foam lying: each patch, where and how big, how thick, and its seconds in all and left.</summary>
        private readonly List<Laying> _laying = new List<Laying>();

        /// <summary>The patches of foam not lying, to be laid.</summary>
        private readonly Stack<WaterDecal> _spare = new Stack<WaterDecal>();

        private System.Random _random = new System.Random(1);

        /// <summary>The height of the drawn sea's face under a point of the world, or null for its mean plane.</summary>
        private System.Func<Vector3, float>? _seaAt;

        /// <summary>The wash's puffs owed and not yet thrown, a share of one.</summary>
        private float _washOwed;

        /// <summary>Where the eye is as a cue is played, or null for none.</summary>
        private Vector3? _eye;

        /// <summary>Steam coming up out of a vent, or off the sea where her funnel went under, for a while.</summary>
        private sealed class Plume
        {
            public Vector3 At;
            public float Strength;
            public float Seconds;
            public float Left;
            public float Owed;
            public bool Inside;
        }

        private readonly List<Plume> _plumes = new List<Plume>();

        /// <summary>
        /// The plunge's spray raining before a first-person eye (the Godot game's FxAroundEye.rain):
        /// thin streaks blown out of a box RainAhead before the eye, RainOver over it and RainUpwind
        /// up the wind, RainBox big (across, up, ahead), falling along the wind and RainFall down
        /// it at RainSpeed; RainRate a second at its worst, as many fewer as it is weaker. Kept up
        /// for as long as it is told, each time.
        /// </summary>
        public const float RainAhead = 13f;
        public const float RainOver = 4f;
        public const float RainUpwind = 4f;
        public static readonly Vector3 RainBox = new Vector3(9f, 2f, 4f);
        public const float RainFall = 0.7f;
        public const float RainSpeed = 9f;
        public const float RainRate = 120f;
        public const float RainDrop = 0.06f;
        public const float RainStreak = 0.1f;

        private ParticleSystem _rain = null!;
        private Vector3 _rainEye;
        private Vector3 _rainAhead;
        private float _rainStrength;
        private float _rainLeft;
        private float _rainOwed;

        /// <summary>Steam and soot: white puffs rising off her and black ones belched from her funnel.</summary>
        private ParticleSystem _steam = null!;

        /// <summary>
        /// The grit of a deck giving way blowing past the eye from behind (the Godot game's
        /// FxAroundEye.drift): DriftRate specks a second for DriftSeconds, out of a box DriftBehind
        /// behind the eye and DriftOver over it, DriftBox big (along the way from the collapse,
        /// up, across), flung on along that way at DriftSpeed, settling under gravity and the
        /// wind into view ahead; GritSpeck across, shrinking to nothing nearer the eye than
        /// GritClear, so none is ever a blot before it.
        /// </summary>
        public const float DriftBehind = 1f;
        public const float DriftOver = 1.8f;
        public static readonly Vector3 DriftBox = new Vector3(1f, 0.4f, 3f);
        public const float DriftSeconds = 2.5f;
        public const float DriftRate = 30f;
        public const float DriftLife = 2.6f;
        public static readonly Vector2 DriftSpeed = new Vector2(2.5f, 4.5f);
        public const float DriftFall = 1.2f;
        public const float GritSpeck = 0.2f;
        public const float GritClear = 3f;

        /// <summary>The grit's colour: splintered wood and soot, darker than a landing's dust, so it reads against the sky.</summary>
        public static readonly Color GritColour = new Color(0.32f, 0.26f, 0.2f, 0.9f);

        /// <summary>
        /// Runnels of water streaming down the planks before the eye as she lurches and plunges
        /// (FxAroundEye.runnel): RunnelRate streaks a second, each Runnel across and along, lying
        /// on the planks, from the first RunnelStart of the run, RunnelHalf either side of its
        /// line, down the rest of it within a streak's RunnelLife, for as long as told.
        /// </summary>
        public static readonly Vector2 Runnel = new Vector2(0.18f, 0.9f);
        public const float RunnelRate = 40f;
        public const float RunnelLife = 1.4f;
        public const float RunnelStart = 0.25f;
        public const float RunnelHalf = 0.25f;
        public const float RunnelOpacity = 0.45f;

        /// <summary>A runnel's colour: grey water sheeting over dark planks, in the spray's soft puff lying flat on them, not glowing.</summary>
        public static readonly Color RunnelColour = new Color(0.6f, 0.66f, 0.7f, RunnelOpacity);

        private ParticleSystem _drift = null!;
        private Vector3 _driftEye;
        private Vector3 _driftAway;
        private float _driftLeft;
        private float _driftOwed;
        private ParticleSystem _runnel = null!;
        private Vector3 _runnelStart;
        private Vector3 _runnelDown;
        private Vector3 _runnelUp;
        private float _runnelLength;
        private float _runnelLeft;
        private float _runnelOwed;
        private Transform? _runnelOn;
        private ParticleSystem.Particle[] _specks = new ParticleSystem.Particle[64];

        /// <summary>The water, the streams and the churn thrown inside her (FxCue.Inside): copies with no glow, lit by her lamps alone.</summary>
        private ParticleSystem _waterIn = null!;
        private ParticleSystem _streamIn = null!;
        private ParticleSystem _churnIn = null!;
        private ParticleSystem _mistIn = null!;

        /// <summary>
        /// Spray inside her: the sea's grey-green rather than lit white, the drops InsideOpacity
        /// strong at most and the mist and churn InsideMist, thinning as they go.
        /// </summary>
        public static readonly Color InsideColour = new Color(0.66f, 0.74f, 0.74f);
        public const float InsideOpacity = 0.55f;
        public const float InsideMist = 0.14f;

        /// <summary>Whether the cue playing is thrown inside her.</summary>
        private bool _inside;
        private ParticleSystem _soot = null!;

        /// <summary>Dust kicked up off the deck where a body lands, and splinters off a railing as it breaks.</summary>
        private ParticleSystem _dust = null!;
        private ParticleSystem _splinters = null!;

        /// <summary>
        /// A landing's dust (the Godot game's LandingDust): DustGrains puffs, DustPuff across,
        /// flung out over the deck at up to DustSpread metres a second and DustPerStagger more
        /// for every tick of stagger the drop cost, lasting DustLife; DustColour their colour.
        /// A railing's splinters fly the same, brown.
        /// </summary>
        public const int DustGrains = 14;
        public const float DustPuff = 0.16f;
        public const float DustSpread = 1.2f;
        public const float DustPerStagger = 0.12f;
        public const float DustLife = 0.45f;
        public static readonly Color DustColour = new Color(0.78f, 0.74f, 0.66f, 0.55f);
        public static readonly Color SplinterColour = new Color(0.42f, 0.28f, 0.17f, 0.95f);
        public const float SplinterSize = 0.05f;

        /// <summary>
        /// Steam: SteamRate puffs a second at full, SteamPuff across, rising SteamRise metres a
        /// second, swelling to SteamGrown times their size over SteamLife seconds — a quick white
        /// burst, gone as it spreads, where at 3.2 seconds and never fading a drowned furnace's
        /// steam stood as a cotton puff (#276). A belch: SootPuffs puffs at once, SootPuff
        /// across, thrown up SootRise a second, lasting SootLife, swelling to SootGrown times;
        /// SootColour their coal smoke's grey-brown, not the black ball 0.1 grey made of them.
        /// </summary>
        public const float SteamRate = 22f;
        public const float SteamPuff = 1.3f;
        public const float SteamRise = 3.5f;
        public const float SteamLife = 1.4f;
        public const float SteamGrown = 4.5f;
        public const float SteamOpacity = 0.6f;
        public const int SootPuffs = 18;
        public const float SootPuff = 1.1f;
        public const float SootRise = 3.5f;
        public const float SootLife = 5f;
        public const float SootGrown = 3f;
        public const float SootOpacity = 0.3f;
        public static readonly Color SootColour = new Color(0.3f, 0.27f, 0.23f);

        /// <summary>
        /// How much of its own colour soot gives off whatever the light, as spray glows white: a
        /// puff is a card turned to the eye, so with the sun beyond it only the sky lit it, and
        /// forty of them, at 0.1 grey and none glowing, stood as one black ball (#276).
        /// </summary>
        public const float SootGlow = 0.5f;

        private sealed class Laying
        {
            public WaterDecal Patch = null!;
            public Vector3 Off;
            public float Strength;
            public float Seconds;
            public float Left;
            public float Owed;
        }

        /// <summary>
        /// Its particle systems, made under a parent, each in its own copy of the spray's
        /// material, and its patches of foam, each a copy of her wash; none without it.
        /// </summary>
        public static GashFx Make(Transform parent, Material spray, Material drops, WaterDecal? wash, int seed, System.Func<Vector3, float>? seaAt = null, Material? puffs = null)
        {
            GameObject made = new GameObject("Gash");
            made.transform.SetParent(parent, false);
            GashFx fx = made.AddComponent<GashFx>();
            fx._random = new System.Random(seed);
            fx._seaAt = seaAt;
            fx._water = System(made.transform, "Water", drops, WaterOpacity, 6000, ParticleSystemRenderMode.Billboard);
            AnimationCurve dwindling = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.05f, 1f), new Keyframe(StruckTop, StruckSlowed), new Keyframe(1f, StruckFallen));
            Sized(fx._water, dwindling);
            ParticleSystem.MainModule water = fx._water.main;
            water.gravityModifier = Gravity / Mathf.Max(0.01f, -Physics.gravity.y);

            // Thin streaks along their flight, not round drops: a cloud of round drops hung in the
            // air and never read as the sea jetting in (#227). Kept thin (JetWidth of a drop), so
            // none reads as a white paper dart either.
            fx._stream = System(made.transform, "Stream", drops, WaterOpacity * 0.7f, 8000, ParticleSystemRenderMode.Stretch);
            ParticleSystemRenderer streaked = fx._stream.GetComponent<ParticleSystemRenderer>();
            streaked.velocityScale = JetStreak;
            streaked.lengthScale = 1f;
            ParticleSystem.MainModule stream = fx._stream.main;
            stream.gravityModifier = water.gravityModifier;
            Sized(fx._stream, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.5f)));
            Faded(fx._stream);

            fx._mist = System(made.transform, "Mist", spray, MistOpacity, Mists * MistGrains * 2, ParticleSystemRenderMode.Billboard);
            // Spray mist, not cotton: each wisp swells as it spreads and thins away, never shrinks to a ball.
            AnimationCurve swelling = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(MistStops, 1f), new Keyframe(1f, MistSpread));
            Sized(fx._mist, swelling);
            Misty(fx._mist);
            Thinned(fx._mist, puffs);
            ParticleSystem.ForceOverLifetimeModule drift = fx._mist.forceOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            Vector3 wind = Axes.Point(StructureView.SmokeWind.Normalized()) * MistDrift + (Vector3.down * MistSink);
            drift.x = wind.x;
            drift.y = wind.y;
            drift.z = wind.z;
            ParticleSystem.LimitVelocityOverLifetimeModule stops = fx._mist.limitVelocityOverLifetime;
            stops.enabled = true;
            stops.dampen = 0.25f;
            stops.limit = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 30f), new Keyframe(MistStops, 0.6f), new Keyframe(1f, 0.8f)));

            fx._churn = System(made.transform, "Churn", spray, ChurnOpacity, 3000, ParticleSystemRenderMode.Billboard);
            AnimationCurve churning = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.3f, 1f), new Keyframe(1f, MistSpread));
            Sized(fx._churn, churning);
            Misty(fx._churn);
            Thinned(fx._churn, puffs);

            fx._steam = System(made.transform, "Steam", spray, SteamOpacity, 1500, ParticleSystemRenderMode.Billboard);
            Sized(fx._steam, new AnimationCurve(new Keyframe(0f, 1f / SteamGrown), new Keyframe(0.6f, 0.8f), new Keyframe(1f, 1f)));
            Faded(fx._steam);
            Thinned(fx._steam, puffs);
            Drifting(fx._steam, 0.5f);

            fx._soot = System(made.transform, "Soot", spray, SootOpacity, SootPuffs * 6, ParticleSystemRenderMode.Billboard);
            Sized(fx._soot, new AnimationCurve(new Keyframe(0f, 1f / SootGrown), new Keyframe(0.5f, 0.75f), new Keyframe(1f, 1f)));
            Faded(fx._soot);
            Thinned(fx._soot, puffs);
            Drifting(fx._soot, 0.8f);
            Material sooty = fx._soot.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            sooty.SetColor("_BaseColor", new Color(SootColour.r, SootColour.g, SootColour.b, SootOpacity));
            sooty.SetColor("_EmissiveColor", SootColour * SootGlow);
            sooty.SetColor("_EmissiveColorLDR", SootColour * SootGlow);

            fx._dust = Tinted(made.transform, "Dust", spray, DustColour, 600);
            fx._splinters = Tinted(made.transform, "Splinters", drops, SplinterColour, 300);
            ParticleSystem.MainModule falling = fx._splinters.main;
            falling.gravityModifier = water.gravityModifier;

            for (int index = 0; wash != null && index < Patches; index++)
            {
                WaterDecal patch = Instantiate(wash, made.transform);
                patch.name = "Foam " + index;
                patch.amplitude = 0f;
                patch.gameObject.SetActive(false);
                fx._spare.Push(patch);
            }

            fx._rain = System(made.transform, "Rain", drops, WaterOpacity * 0.5f, 600, ParticleSystemRenderMode.Stretch);
            ParticleSystemRenderer rained = fx._rain.GetComponent<ParticleSystemRenderer>();
            rained.velocityScale = RainStreak;
            rained.lengthScale = 1f;
            fx._drift = Tinted(made.transform, "Drift", spray, GritColour, 128);
            ParticleSystem.ForceOverLifetimeModule blown = fx._drift.forceOverLifetime;
            blown.enabled = true;
            blown.space = ParticleSystemSimulationSpace.World;
            Vector3 gust = Axes.Point(StructureView.SmokeWind.Normalized()) + (Vector3.down * DriftFall);
            blown.x = gust.x;
            blown.y = gust.y;
            blown.z = gust.z;
            ParticleSystem.LimitVelocityOverLifetimeModule damped = fx._drift.limitVelocityOverLifetime;
            damped.dampen = 0.05f;
            damped.limit = 1.5f;
            fx._runnel = Streaming(made.transform, spray);
            fx._waterIn = Unglowing(fx._water, "Water inside", InsideOpacity);
            fx._streamIn = Unglowing(fx._stream, "Stream inside", InsideOpacity);
            fx._churnIn = Unglowing(fx._churn, "Churn inside", InsideMist);
            fx._mistIn = Unglowing(fx._mist, "Mist inside", InsideMist);
            return fx;
        }

        /// <summary>
        /// A copy of a system whose grains have none of the glow spray under the sky keeps: what
        /// light it shows is the room's, in the sea's own grey-green and see-through to so much,
        /// so spray in a dark hold is lit water and never a white cut-out.
        /// </summary>
        private static ParticleSystem Unglowing(ParticleSystem lit, string name, float opacity)
        {
            ParticleSystem copy = Instantiate(lit.gameObject, lit.transform.parent).GetComponent<ParticleSystem>();
            copy.name = name;
            ParticleSystemRenderer drawn = copy.GetComponent<ParticleSystemRenderer>();
            Material own = new Material(drawn.sharedMaterial);
            own.SetColor("_BaseColor", new Color(InsideColour.r, InsideColour.g, InsideColour.b, opacity));
            own.SetColor("_EmissiveColor", Color.black);
            own.SetColor("_EmissiveColorLDR", Color.black);
            drawn.sharedMaterial = own;
            copy.Clear();
            copy.Play();
            copy.Pause();
            return copy;
        }

        /// <summary>Plays a cue on a ship drawn at a transform (ship-local in the sim's axes to the world), seen from an eye where there is one.</summary>
        public void Play(FxCue cue, Transform ship, Vector3? eye = null)
        {
            _eye = eye;
            _inside = cue.Inside;
            Vector3 at = World(cue.Position, cue.OnSea, ship);
            Vector3 to = World(cue.End, cue.OnSea, ship);

            // What happens on the sea happens on its face as drawn, on the wave there.
            if (cue.OnSea)
            {
                at.y = Sea(at);
                to.y = Sea(to);
            }
            Vector3 toward = ship.TransformDirection(Axes.Point(cue.Toward)).normalized;
            switch (cue.What)
            {
                case FxCue.Kind.Strike:
                case FxCue.Kind.Spurt:
                    Burst(at, to, toward, (float)cue.Strength, (float)cue.Rise, cue.What == FxCue.Kind.Strike ? SheetGrains : SpurtGrains, 22f);
                    break;
                case FxCue.Kind.Spray:
                    // A burst at a point, or a sheet along a line: as many more grains as it is long.
                    int sprayed = Mathf.RoundToInt(SprayGrains * Mathf.Lerp(0.5f, 1f, (float)cue.Strength) * (1f + (Vector3.Distance(at, to) / 3f)));
                    Burst(at, to, toward, (float)cue.Strength, (float)cue.Rise, sprayed, 22f);
                    break;
                case FxCue.Kind.Splash:
                    Burst(at, at, Vector3.up, (float)cue.Strength, (float)cue.Rise, Mathf.RoundToInt(SplashGrains * Mathf.Lerp(0.5f, 1f, (float)cue.Strength)), 30f);
                    break;
                case FxCue.Kind.Wash:
                    Wash(at, to, Level(toward), (float)cue.Strength);
                    break;
                case FxCue.Kind.Jet:
                    Jet(at, to, toward, (float)cue.Strength, (float)cue.Rise, (float)cue.Drop, (float)cue.Radius);
                    break;
                case FxCue.Kind.Boil:
                    Seethe(at, to, (float)cue.Strength);
                    break;
                case FxCue.Kind.Mist:
                    Billow(at, to, toward, (float)cue.Strength, (float)cue.Rise);
                    break;
                case FxCue.Kind.Froth:
                    float breadth = FrothBreadth * (float)cue.Strength;
                    Lay((at + to) * 0.5f + (Level(toward) * (breadth * 0.5f)), Level(to - at), new Vector2(breadth, Vector3.Distance(at, to) + FrothReach), Level(toward), cue);
                    break;
                case FxCue.Kind.Steam:
                    _plumes.Add(new Plume { At = at, Strength = (float)cue.Strength, Seconds = (float)cue.Seconds, Left = (float)cue.Seconds, Inside = cue.Inside });
                    break;
                case FxCue.Kind.Dust:
                    Kicked(_dust, at, (float)cue.Strength, DustPuff);
                    break;
                case FxCue.Kind.Splinters:
                    Kicked(_splinters, at, (float)cue.Strength, SplinterSize);
                    break;
                case FxCue.Kind.Belch:
                    Belch(at, (float)cue.Strength);
                    break;
                case FxCue.Kind.Cloud:
                    Cloud(at, (float)cue.Radius);
                    break;
                case FxCue.Kind.Debris:
                    Rained(at, (float)cue.Radius);
                    break;
                case FxCue.Kind.Bubbles:
                    float round = 2f * (float)cue.Radius;
                    Lay(at, Vector3.forward, new Vector2(round, round), Vector3.zero, cue);
                    break;
            }
        }

        /// <summary>
        /// A grain asked of a system: what an EmitParams would set of it — its place, its way,
        /// its size and life, and its turn and seed where it is given them —, what it leaves the
        /// system's modules give it as they would.
        /// </summary>
        private struct Grain
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Size;
            public float Life;
            public float Rotation;
            public bool IsTurned;
            public uint Seed;
            public bool IsSeeded;

            public void Turned(float degrees)
            {
                Rotation = degrees;
                IsTurned = true;
            }

            public void Seeded(uint seed)
            {
                Seed = seed;
                IsSeeded = true;
            }
        }

        /// <summary>The grains a loop asks of a system, and of a second one beside it (a cloud's dust and soot), till they are emitted (Emitted).</summary>
        private readonly List<Grain> _grains = new List<Grain>();
        private readonly List<Grain> _grainsToo = new List<Grain>();
        private ParticleSystem.Particle[] _emitted = new ParticleSystem.Particle[256];

        /// <summary>How many grains have been worked out and asked of the systems together (Emitted): a jet asks no more than its system has room for.</summary>
        public int Asked { get; private set; }

        /// <summary>
        /// The grains asked of a system emitted together, then each given what it was asked with:
        /// one call into the engine a grain made a jet of hundreds of grains a millisecond and more
        /// of a tick, and the gashes of a sinking Titanic jet together (#312). Emitted grains are
        /// the system's last; a system full emits fewer, as it would one at a time.
        /// </summary>
        private void Emitted(ParticleSystem into, List<Grain> grains)
        {
            int asked = grains.Count;
            if (asked == 0)
            {
                return;
            }

            Asked += asked;

            int before = into.particleCount;
            into.Emit(asked);
            int made = Mathf.Min(asked, into.particleCount - before);
            if (made > 0)
            {
                if (_emitted.Length < made)
                {
                    _emitted = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(made)];
                }

                int got = into.GetParticles(_emitted, made, before);
                for (int at = 0; at < got; at++)
                {
                    Grain grain = grains[at];
                    _emitted[at].position = grain.Position;
                    _emitted[at].velocity = grain.Velocity;
                    _emitted[at].startSize = grain.Size;
                    _emitted[at].startLifetime = grain.Life;
                    _emitted[at].remainingLifetime = grain.Life;
                    if (grain.IsTurned)
                    {
                        _emitted[at].rotation = grain.Rotation;
                    }

                    if (grain.IsSeeded)
                    {
                        _emitted[at].randomSeed = grain.Seed;
                    }
                }

                into.SetParticles(_emitted, got, before);
            }

            grains.Clear();
        }

        /// <summary>
        /// Every system stood still again: emitting sets a paused system playing, and one left
        /// playing would run on the wall's clock — through a pause, or a capture's hold — as
        /// well as Advance's.
        /// </summary>
        public void Hold()
        {
            _water.Pause();
            _stream.Pause();
            _rain.Pause();
            _drift.Pause();
            _runnel.Pause();
            _waterIn.Pause();
            _streamIn.Pause();
            _churnIn.Pause();
            _mistIn.Pause();
            _mist.Pause();
            _churn.Pause();
            _steam.Pause();
            _dust.Pause();
            _splinters.Pause();
            _soot.Pause();
        }

        /// <summary>Nothing going and nothing asked for: a replay sought.</summary>
        public void Clear()
        {
            foreach (Laying lay in _laying)
            {
                Lift(lay);
            }

            _laying.Clear();
            _water.Clear();
            _stream.Clear();
            _rain.Clear();
            _drift.Clear();
            _runnel.Clear();
            _waterIn.Clear();
            _streamIn.Clear();
            _churnIn.Clear();
            _mistIn.Clear();
            _mist.Clear();
            _churn.Clear();
            _steam.Clear();
            _dust.Clear();
            _splinters.Clear();
            _soot.Clear();
            _plumes.Clear();
            _rainLeft = 0f;
            _rainOwed = 0f;
            _driftLeft = 0f;
            _driftOwed = 0f;
            _runnelLeft = 0f;
            _runnelOwed = 0f;
        }

        /// <summary>How many grains are up, of every kind: for its tests.</summary>
        public int Grains => _water.particleCount + _stream.particleCount + _mist.particleCount + _churn.particleCount + _steam.particleCount + _soot.particleCount + _dust.particleCount + _splinters.particleCount + _rain.particleCount + _drift.particleCount + _runnel.particleCount + _waterIn.particleCount + _streamIn.particleCount + _churnIn.particleCount + _mistIn.particleCount;

        /// <summary>How many patches of foam lie on the sea: for its tests.</summary>
        public int Lying => _laying.Count;

        /// <summary>
        /// Lets so many seconds of the match go by: its grains fly that long and the foam owed
        /// for it is laid. They go by the match's clock, not the wall's: still while it stands
        /// still — paused, or held for a picture —, faster as a replay runs faster.
        /// </summary>
        public void Advance(float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            _water.Simulate(seconds, true, false, false);
            _stream.Simulate(seconds, true, false, false);
            _waterIn.Simulate(seconds, true, false, false);
            _streamIn.Simulate(seconds, true, false, false);
            _churnIn.Simulate(seconds, true, false, false);
            _mistIn.Simulate(seconds, true, false, false);
            _mist.Simulate(seconds, true, false, false);
            _churn.Simulate(seconds, true, false, false);
            _steam.Simulate(seconds, true, false, false);
            _dust.Simulate(seconds, true, false, false);
            _splinters.Simulate(seconds, true, false, false);
            _soot.Simulate(seconds, true, false, false);
            _rain.Simulate(seconds, true, false, false);
            _drift.Simulate(seconds, true, false, false);
            _runnel.Simulate(seconds, true, false, false);
            Raining(seconds);
            Drifting(seconds);
            Streaming(seconds);
            for (int index = _plumes.Count - 1; index >= 0; index--)
            {
                Plume plume = _plumes[index];
                float spent = Mathf.Min(seconds, plume.Left);
                plume.Left -= seconds;
                plume.Owed += spent * SteamRate * plume.Strength;
                for (; plume.Owed >= 1f; plume.Owed -= 1f)
                {
                    Steamed(plume);
                }

                if (plume.Left <= 0f)
                {
                    _plumes.RemoveAt(index);
                }
            }

            for (int index = _laying.Count - 1; index >= 0; index--)
            {
                Laying lay = _laying[index];
                lay.Left -= seconds;
                if (lay.Left <= 0f)
                {
                    Lift(lay);
                    _laying.RemoveAt(index);
                    continue;
                }

                Thin(lay);
                lay.Patch.transform.position += lay.Off * (FrothDrift * seconds);
                lay.Owed += seconds * ChurnRate * lay.Patch.surfaceFoamDimmer;
                for (; lay.Owed >= 1f; lay.Owed -= 1f)
                {
                    Churn(lay);
                }
            }
        }

        /// <summary>A patch of foam laid on the sea for a cue: its middle, the way along it, how big across and along, and the way it drifts off; none when every patch lies.</summary>
        private void Lay(Vector3 middle, Vector3 along, Vector2 size, Vector3 off, FxCue cue)
        {
            if (_spare.Count == 0 || cue.Seconds <= 0.0)
            {
                return;
            }

            WaterDecal patch = _spare.Pop();
            patch.transform.SetPositionAndRotation(new Vector3(middle.x, 0f, middle.z), Quaternion.LookRotation(along, Vector3.up));
            patch.regionSize = size;
            patch.gameObject.SetActive(true);
            Laying lay = new Laying { Patch = patch, Off = off, Strength = (float)cue.Strength, Seconds = (float)cue.Seconds, Left = (float)cue.Seconds };
            Thin(lay);
            _laying.Add(lay);
        }

        /// <summary>A patch as white as it is thick: its strength, thinning as the root of its time left.</summary>
        private static void Thin(Laying lay)
        {
            float thick = lay.Strength * Mathf.Sqrt(Mathf.Clamp01(lay.Left / lay.Seconds));
            lay.Patch.surfaceFoamDimmer = thick;
            lay.Patch.deepFoamDimmer = thick * 0.8f;
        }

        /// <summary>A puff of churned white somewhere over a patch, rising a little and drifting off with it.</summary>
        private void Churn(Laying lay)
        {
            Transform patch = lay.Patch.transform;
            Vector2 size = lay.Patch.regionSize;
            Vector3 at = patch.position + (patch.right * (((Next() * 2f) - 1f) * size.x * 0.5f)) + (patch.forward * (((Next() * 2f) - 1f) * size.y * 0.5f));
            ParticleSystem.EmitParams grain = new ParticleSystem.EmitParams
            {
                position = new Vector3(at.x, Sea(at) + (ChurnLift * Mathf.Lerp(0.6f, 1.2f, Next())), at.z),
                velocity = (lay.Off * FrothDrift) + (Vector3.up * (ChurnRise * Next())),
                startSize = ChurnPuff * Mathf.Lerp(0.6f, 1f, Next()),
                startLifetime = ChurnLife * Mathf.Lerp(0.7f, 1f, Next()),
                rotation = Next() * 360f,
            };
            _churn.Emit(grain, 1);
        }

        /// <summary>A patch off the sea, to be laid again.</summary>
        private void Lift(Laying lay)
        {
            lay.Patch.gameObject.SetActive(false);
            _spare.Push(lay.Patch);
        }

        /// <summary>
        /// The white water along a line where the sea crosses a deck, for a step: puffs of churned
        /// white on the sea along it, WashRate a second for each metre at full, drifting up the
        /// deck as the sea climbs it.
        /// </summary>
        private void Wash(Vector3 at, Vector3 to, Vector3 uphill, float strength)
        {
            _washOwed += Vector3.Distance(at, to) * WashRate * strength / Ticks.Rate;
            for (; _washOwed >= 1f; _washOwed -= 1f)
            {
                Vector3 on = Vector3.Lerp(at, to, Next());

                // A puff of white water is a thing seen off: none in the eyes' face.
                if (_eye != null && Vector3.Distance(on, _eye.Value) < WashClear)
                {
                    continue;
                }

                ParticleSystem.EmitParams grain = new ParticleSystem.EmitParams
                {
                    position = new Vector3(on.x, Sea(on) + (WashLift * Mathf.Lerp(0.5f, 1.2f, Next())), on.z),
                    velocity = (uphill * (WashDrift * Next())) + (Vector3.up * (ChurnRise * 0.5f * Next())),
                    startSize = WashPuff * Mathf.Lerp(0.6f, 1f, Next()),
                    startLifetime = WashLife * Mathf.Lerp(0.7f, 1f, Next()),
                    rotation = Next() * 360f,
                };
                _churn.Emit(grain, 1);
            }
        }

        /// <summary>
        /// The sea jetting in through a stretch of the gash for a beat: a sheet of drops along it,
        /// so thick, thrown level across the room as far as its speed carries it falling so far,
        /// and a veil of spray over where it lands.
        /// </summary>
        private void Jet(Vector3 at, Vector3 to, Vector3 toward, float strength, float reach, float fall, float thick)
        {
            float drop = Mathf.Max(fall, 0.1f);
            float flight = Mathf.Sqrt(2f * drop / Gravity);
            float speed = reach / flight;
            int grains = Mathf.RoundToInt(JetGrains * Mathf.Lerp(0.4f, 1f, strength) * (1f + Vector3.Distance(at, to)));
            ParticleSystem into = _inside ? _streamIn : _stream;

            // Only as many grains as its system has room for: a long gash asks thousands a beat,
            // and its system, full, took a fifth of them, the rest worked out for nothing, a
            // millisecond of the tick and more each (#312). Drawn from a generator of its own,
            // seeded with one draw of the effects': what they draw after it is the same however
            // many of its grains the system takes, which turns on the frames gone by.
            System.Random own = new System.Random(_random.Next());
            float Own() => (float)own.NextDouble();
            int room = Mathf.Min(grains, into.main.maxParticles - into.particleCount);
            float size = Mathf.Lerp(LeastDrop, MostDrop, strength) * JetWidth;
            float life = Mathf.Clamp(flight * 1.3f, 0.3f, 1.6f);
            for (int index = 0; index < room; index++)
            {
                Vector3 from = Vector3.Lerp(at, to, Own()) + (Vector3.up * (((Own() * 2f) - 1f) * thick * 0.5f));
                Grain grain = new Grain { Position = from };
                grain.Velocity = (Spread(toward, 8f, own) * (speed * Mathf.Lerp(0.6f, 1f, Own()))) + (Vector3.up * (Own() * 0.4f));
                grain.Size = size * Mathf.Lerp(0.25f, 0.45f, Own()) * Shown(from);
                grain.Life = life;
                grain.Turned(Own() * 360f);
                _grains.Add(grain);
            }

            Emitted(into, _grains);

            Vector3 landed = Vector3.Lerp(at, to, 0.5f) + (toward * reach) + (Vector3.down * drop);
            for (int index = 0; index < 2; index++)
            {
                Churned(landed + (Vector3.Cross(toward, Vector3.up).normalized * (((Next() * 2f) - 1f) * Vector3.Distance(at, to) * 0.5f)), Vector3.up * 0.3f, WashPuff * 0.5f);
            }
        }

        /// <summary>The sea boiling up on a room's water along a stretch of the gash, for a beat.</summary>
        private void Seethe(Vector3 at, Vector3 to, float strength)
        {
            int puffs = 1 + Mathf.RoundToInt(3f * strength);
            for (int index = 0; index < puffs; index++)
            {
                Churned(Vector3.Lerp(at, to, Next()) + (Vector3.up * 0.1f), Vector3.up * (0.1f + (0.2f * Next())), WashPuff * 0.5f);
            }
        }

        /// <summary>A cough of soot out of her funnel's top.</summary>
        private void Belch(Vector3 top, float strength)
        {
            int puffs = Mathf.RoundToInt(SootPuffs * Mathf.Lerp(0.5f, 1f, strength));
            for (int index = 0; index < puffs; index++)
            {
                Grain grain = new Grain { Position = top + (new Vector3((Next() * 2f) - 1f, (Next() * 2f) - 1f, (Next() * 2f) - 1f) * 0.4f) };
                grain.Velocity = Spread(Vector3.up, 50f) * (SootRise * Mathf.Lerp(0.5f, 1.2f, Next()));
                grain.Size = SootPuff * SootGrown * Mathf.Lerp(0.6f, 1f, Next());
                grain.Life = SootLife * Mathf.Lerp(0.7f, 1f, Next());
                grain.Turned(Next() * 360f);
                _grains.Add(grain);
            }

            Emitted(_soot, _grains);
        }

        /// <summary>
        /// Dust and soot billowing up where something heavy comes down (FailurePlanner): CloudPuffs
        /// of dust thrown out low across a circle so wide and rising slowly, and as many of soot,
        /// bigger and darker, among them: pale dust alone hardly shows on her decks in the sun.
        /// </summary>
        public const int CloudPuffs = 36;
        public const float CloudRise = 1.2f;

        private void Cloud(Vector3 at, float radius)
        {
            for (int index = 0; index < CloudPuffs; index++)
            {
                Vector2 spot = new Vector2((Next() * 2f) - 1f, (Next() * 2f) - 1f);
                spot = spot.sqrMagnitude > 1f ? spot.normalized : spot;
                Vector3 outward = new Vector3(spot.x, 0f, spot.y);
                Grain grain = new Grain { Position = at + (outward * radius * 0.5f) + (Vector3.up * 0.2f) };
                grain.Velocity = (outward * (radius * 0.6f)) + (Vector3.up * (CloudRise * Mathf.Lerp(0.4f, 1.2f, Next())));
                grain.Size = DustPuff * 10f * Mathf.Lerp(0.7f, 1.4f, Next()) * Shown(grain.Position);
                grain.Life = DustLife * 6f * Mathf.Lerp(0.8f, 1.3f, Next());
                grain.Turned(Next() * 360f);
                _grains.Add(grain);

                // The soot shaken out of the funnel and off her decks: what reads in full sun.
                grain.Velocity = (outward * (radius * 0.35f)) + (Vector3.up * (CloudRise * Mathf.Lerp(0.8f, 1.8f, Next())));
                grain.Size = SootPuff * 1.4f * Mathf.Lerp(0.6f, 1.1f, Next()) * Shown(grain.Position);
                grain.Life = SootLife * 0.7f * Mathf.Lerp(0.7f, 1f, Next());
                _grainsToo.Add(grain);
            }

            Emitted(_dust, _grains);
            Emitted(_soot, _grainsToo);
        }

        /// <summary>Wreckage thrown up where something heavy lands, raining down round it across a circle so wide (FailurePlanner): DebrisPieces splinters flung up and out, falling back.</summary>
        public const int DebrisPieces = 40;

        private void Rained(Vector3 at, float radius)
        {
            for (int index = 0; index < DebrisPieces; index++)
            {
                Vector3 way = Spread(Vector3.up, 60f);
                float flight = Mathf.Lerp(0.8f, 1.4f, Next());
                Grain grain = new Grain { Position = at + (Vector3.up * 0.3f) };
                grain.Velocity = new Vector3(way.x * radius / flight, Mathf.Lerp(3f, 6f, Next()), way.z * radius / flight);
                grain.Size = SplinterSize * Mathf.Lerp(0.8f, 2f, Next()) * Shown(at);
                grain.Life = flight * 1.5f;
                grain.Turned(Next() * 360f);
                _grains.Add(grain);
            }

            Emitted(_splinters, _grains);
        }

        /// <summary>The plunge's spray raining before an eye at a point, looking along a way (world), so strong (0…1), for so many seconds more.</summary>
        public void Rain(Vector3 eye, Vector3 looking, float strength, float seconds)
        {
            _rainEye = eye;
            Vector3 level = new Vector3(looking.x, 0f, looking.z);
            _rainAhead = level.sqrMagnitude > 1e-6f ? level.normalized : Vector3.forward;
            _rainStrength = Mathf.Clamp01(strength);
            _rainLeft = Mathf.Max(_rainLeft, seconds);
        }

        private void Raining(float seconds)
        {
            if (_rainLeft <= 0f)
            {
                return;
            }

            float spent = Mathf.Min(seconds, _rainLeft);
            _rainLeft -= seconds;
            _rainOwed += spent * RainRate * _rainStrength;
            Vector3 wind = Axes.Point(StructureView.SmokeWind.Normalized());
            Vector3 across = Vector3.Cross(Vector3.up, _rainAhead).normalized;
            Vector3 middle = _rainEye + (_rainAhead * RainAhead) + (Vector3.up * RainOver) - (wind * RainUpwind);
            Vector3 falling = (wind + (Vector3.down * RainFall)).normalized * RainSpeed;
            for (; _rainOwed >= 1f; _rainOwed -= 1f)
            {
                Grain grain = new Grain
                {
                    Position = middle
                        + (across * (((Next() * 2f) - 1f) * RainBox.x * 0.5f))
                        + (Vector3.up * (((Next() * 2f) - 1f) * RainBox.y * 0.5f))
                        + (_rainAhead * (((Next() * 2f) - 1f) * RainBox.z * 0.5f)),
                };
                grain.Velocity = falling * Mathf.Lerp(0.85f, 1.15f, Next());
                grain.Size = RainDrop * Shown(grain.Position);
                grain.Life = 1.2f;
                _grains.Add(grain);
            }

            Emitted(_rain, _grains);
        }

        /// <summary>The grit of a deck giving way at a point of the world blowing on past an eye at another, the way from it to the eye, for DriftSeconds.</summary>
        public void Drift(Vector3 from, Vector3 eye)
        {
            _driftEye = eye;
            _driftAway = Level(eye - from);
            _driftLeft = DriftSeconds;
        }

        private void Drifting(float seconds)
        {
            if (_driftLeft > 0f)
            {
                float spent = Mathf.Min(seconds, _driftLeft);
                _driftLeft -= seconds;
                _driftOwed += spent * DriftRate;
                Vector3 across = Vector3.Cross(_driftAway, Vector3.up).normalized;
                Vector3 middle = _driftEye - (_driftAway * DriftBehind) + (Vector3.up * DriftOver);
                for (; _driftOwed >= 1f; _driftOwed -= 1f)
                {
                    Grain grain = new Grain
                    {
                        Position = middle
                            + (_driftAway * (((Next() * 2f) - 1f) * DriftBox.x * 0.5f))
                            + (Vector3.up * (((Next() * 2f) - 1f) * DriftBox.y * 0.5f))
                            + (across * (((Next() * 2f) - 1f) * DriftBox.z * 0.5f)),
                    };
                    grain.Velocity = Spread(_driftAway, 18f) * Mathf.Lerp(DriftSpeed.x, DriftSpeed.y, Next());
                    grain.Size = 0f;
                    grain.Life = DriftLife;
                    grain.Turned(Next() * 360f);
                    grain.Seeded((uint)(Next() * 1e6f));
                    _grains.Add(grain);
                }

                Emitted(_drift, _grains);
            }

            Shrunk(_drift, _driftEye);
        }

        /// <summary>
        /// The grit drawn GritSpeck across, smaller nearer the eye than GritClear and nothing at
        /// half of it: a speck passes the eye, never a blot over it (the Godot game's
        /// billboard's clear).
        /// </summary>
        private void Shrunk(ParticleSystem system, Vector3 eye)
        {
            int count = system.particleCount;
            if (count == 0)
            {
                return;
            }

            if (_specks.Length < count)
            {
                _specks = new ParticleSystem.Particle[count];
            }

            system.GetParticles(_specks, count);
            for (int index = 0; index < count; index++)
            {
                _specks[index].startSize = GritSpeck * SpeckShare(Vector3.Distance(_specks[index].position, eye), _specks[index].randomSeed);
            }

            system.SetParticles(_specks, count);
        }

        /// <summary>The share of GritSpeck a speck so far from the eye is drawn at, by its own seed.</summary>
        public static float SpeckShare(float distance, uint seed)
        {
            float near = Mathf.Clamp01((distance - (GritClear * 0.5f)) / (GritClear * 0.5f));
            float own = Mathf.Lerp(0.6f, 1f, (seed % 1000u) / 1000f);
            return own * near * near * (3f - (2f * near));
        }

        /// <summary>
        /// Water streaming down a deck from a point of the world so many metres along a way down
        /// it (world, unit, in the deck's plane), whose up is the planks', for so many seconds more —
        /// streaming in the space of what the deck hangs under, given one, so they run on the planks
        /// however she moves as they go (the Godot game's left them in the world, where a deck
        /// heaving up in the plunge swallowed them).
        /// </summary>
        public void Runnels(Vector3 start, Vector3 downhill, Vector3 planks, float length, float seconds, Transform? on = null)
        {
            if (on != _runnelOn)
            {
                _runnel.Clear();
                _runnelOn = on;
                ParticleSystem.MainModule main = _runnel.main;
                main.simulationSpace = on != null ? ParticleSystemSimulationSpace.Custom : ParticleSystemSimulationSpace.World;
                main.customSimulationSpace = on;
            }

            _runnelStart = start;
            _runnelUp = planks.normalized;
            _runnelDown = (downhill - (_runnelUp * Vector3.Dot(downhill, _runnelUp))).normalized;
            _runnelLength = length;
            _runnelLeft = Mathf.Max(_runnelLeft, seconds);
        }

        /// <summary>Whether runnels are streaming: for its tests.</summary>
        public bool Streams => _runnelLeft > 0f;

        private void Streaming(float seconds)
        {
            if (_runnelLeft <= 0f)
            {
                return;
            }

            float spent = Mathf.Min(seconds, _runnelLeft);
            _runnelLeft -= seconds;
            _runnelOwed += spent * RunnelRate;
            float spring = _runnelLength * RunnelStart;

            // Down the rest of the run within a streak's life, and no further.
            float speed = (_runnelLength - spring) / RunnelLife;
            Vector3 across = Vector3.Cross(_runnelUp, _runnelDown).normalized;
            for (; _runnelOwed >= 1f; _runnelOwed -= 1f)
            {
                Vector3 at = _runnelStart + (_runnelDown * (spring * Next())) + (across * (((Next() * 2f) - 1f) * RunnelHalf));
                Vector3 way = Spread(_runnelDown, 6f);
                way = (way - (_runnelUp * Vector3.Dot(way, _runnelUp))).normalized * (speed * Mathf.Lerp(0.6f, 1f, Next()));
                Grain grain = new Grain { Position = _runnelOn != null ? _runnelOn.InverseTransformPoint(at) : at };
                grain.Velocity = _runnelOn != null ? _runnelOn.InverseTransformDirection(way) : way;
                grain.Size = Runnel.y * 0.5f * Mathf.Lerp(0.6f, 1f, Next());
                grain.Life = RunnelLife;
                grain.Turned(Next() * 360f);
                _grains.Add(grain);
            }

            Emitted(_runnel, _grains);
        }

        /// <summary>
        /// The runnels' system: wet patches of the spray's picture lying flat on the planks,
        /// Runnel's length across, sliding down the way they run (the drops' clear water does not
        /// show on planks). Never stretched: a stretched grain is drawn as a hard white dart.
        /// </summary>
        private static ParticleSystem Streaming(Transform parent, Material spray)
        {
            ParticleSystem system = System(parent, "Runnels", spray, RunnelOpacity, 256, ParticleSystemRenderMode.HorizontalBillboard);
            ParticleSystemRenderer drawn = system.GetComponent<ParticleSystemRenderer>();
            drawn.sharedMaterial.SetColor("_BaseColor", RunnelColour);
            drawn.sharedMaterial.SetColor("_EmissiveColor", Color.black);
            drawn.sharedMaterial.SetColor("_EmissiveColorLDR", Color.black);
            Faded(system);
            return system;
        }

        /// <summary>
        /// Steam inside her, off a boiler front as its fire goes out, in puffs SteamInside the
        /// size of the open air's and rising as much slower: a puff metres across in a stokehold
        /// cut through its walls and its boiler fronts, a hard-edged white shard where each
        /// crossed one (#227). Scaled down as SteamGrown went up (#276), so a puff inside her
        /// swells no larger than it did: under 1.6 m, under a stokehold's height.
        /// </summary>
        public const float SteamInside = 0.27f;

        /// <summary>A puff of steam off a plume.</summary>
        private void Steamed(Plume plume)
        {
            float full = Mathf.Sqrt(Mathf.Clamp01(plume.Left / Mathf.Max(plume.Seconds, 0.01f)));
            float scale = plume.Inside ? SteamInside : 1f;
            ParticleSystem.EmitParams grain = new ParticleSystem.EmitParams
            {
                position = plume.At + (new Vector3(((Next() * 2f) - 1f) * 0.4f, 0f, ((Next() * 2f) - 1f) * 0.4f) * scale),
                velocity = Spread(Vector3.up, 15f) * (SteamRise * scale * Mathf.Lerp(0.6f, 1.1f, Next()) * Mathf.Lerp(0.5f, 1f, plume.Strength * full)),
                startSize = SteamPuff * SteamGrown * scale * Mathf.Lerp(0.6f, 1f, Next()) * Mathf.Lerp(0.6f, 1f, plume.Strength),
                startLifetime = SteamLife * Mathf.Lerp(0.7f, 1f, Next()),
                rotation = Next() * 360f,
            };
            _steam.Emit(grain, 1);
        }

        /// <summary>A puff of churned white at a point of the world, so big, moving so.</summary>
        private void Churned(Vector3 at, Vector3 velocity, float size)
        {
            ParticleSystem.EmitParams grain = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size * Mathf.Lerp(0.6f, 1f, Next()),
                startLifetime = WashLife * Mathf.Lerp(0.7f, 1f, Next()),
                rotation = Next() * 360f,
            };
            (_inside ? _churnIn : _churn).Emit(grain, 1);
        }

        private void Burst(Vector3 at, Vector3 to, Vector3 toward, float strength, float rise, int grains, float spread)
        {
            float top = Mathf.Max(rise, 0.3f);
            float drop = Mathf.Lerp(LeastDrop, MostDrop, strength);
            float speed = Mathf.Sqrt(2f * Gravity * Mathf.Max(top - (SheetDepth + (drop * 0.5f)), 0.1f));
            float life = Mathf.Clamp(2f * speed / Gravity, 0.6f, 2.4f);
            Vector3 along = to - at;
            for (int index = 0; index < grains; index++)
            {
                Vector3 from = at + (along * Next()) + (Random3() * SheetDepth);
                Vector3 way = Spread(toward, spread);
                Grain grain = new Grain { Position = from };
                grain.Velocity = way * (speed * Mathf.Lerp(0.45f, 1f, Next()));
                grain.Size = drop * DropDrawn * Mathf.Lerp(0.6f, 1f, Next()) * Shown(from);
                grain.Life = life * Mathf.Lerp(0.8f, 1f, Next());
                grain.Turned(Next() * 360f);
                _grains.Add(grain);
            }

            Emitted(_inside ? _waterIn : _water, _grains);
        }

        private void Billow(Vector3 at, Vector3 to, Vector3 toward, float strength, float rise)
        {
            float puff = MistPuff * Mathf.Lerp(0.75f, 1.05f, strength);

            // Its billows' middles slow to a stop a billow short of its top: a climb of so much over MistStops of its life, slowing evenly.
            float climb = Mathf.Max(rise - MistFrom - puff, 0.5f);
            float speed = 2f * climb / (MistStops * MistLife);
            Vector3 along = to - at;
            Vector3 across = Vector3.Cross(along.normalized, Vector3.up);
            for (int index = 0; index < MistGrains; index++)
            {
                Grain grain = new Grain { Position = at + (along * Next()) + (Vector3.up * MistFrom) + (across * ((Next() * 2f) - 1f) * MistAcross) };
                grain.Velocity = Spread(toward, 14f) * (speed * Mathf.Lerp(0.55f, 1f, Next()));
                grain.Size = puff * Mathf.Lerp(0.45f, 1f, Next());
                grain.Life = MistLife * Mathf.Lerp(0.7f, 1f, Next());
                grain.Turned(Next() * 360f);
                _grains.Add(grain);
            }

            Emitted(_inside ? _mistIn : _mist, _grains);
        }

        /// <summary>How much of its size a grain at a point is drawn at: Speck of it near the eye, all of it past Hushed and HushEase.</summary>
        private float Shown(Vector3 at)
        {
            if (_eye == null)
            {
                return 1f;
            }

            return Mathf.Lerp(Speck, 1f, Mathf.Clamp01((Vector3.Distance(at, _eye.Value) - Hushed) / HushEase));
        }

        /// <summary>The drawn sea's face under a point of the world.</summary>
        private float Sea(Vector3 at)
        {
            return _seaAt != null ? _seaAt(at) : 0f;
        }

        /// <summary>A ship-local point in the world; one on the sea, on the sea's plane under it.</summary>
        public static Vector3 World(Vec3 local, bool onSea, Transform ship)
        {
            Vector3 world = ship.TransformPoint(Axes.Point(local));
            if (onSea)
            {
                world.y = 0f;
            }

            return world;
        }

        /// <summary>A way laid level, unit; along her side when it has no level part.</summary>
        private static Vector3 Level(Vector3 way)
        {
            Vector3 level = new Vector3(way.x, 0f, way.z);
            return level.sqrMagnitude > 1e-6f ? level.normalized : Vector3.forward;
        }

        /// <summary>A way within so many degrees of another, unit.</summary>
        private Vector3 Spread(Vector3 way, float degrees)
        {
            return Spread(way, degrees, _random);
        }

        /// <summary>Spread, drawing from a generator given.</summary>
        private static Vector3 Spread(Vector3 way, float degrees, System.Random random)
        {
            float around = (float)random.NextDouble() * 360f;
            float off = (float)random.NextDouble() * degrees;
            Quaternion turn = Quaternion.AngleAxis(around, way) * Quaternion.AngleAxis(off, Vector3.Cross(way, Vector3.right).sqrMagnitude > 1e-4f ? Vector3.Cross(way, Vector3.right) : Vector3.forward);
            return (turn * way).normalized;
        }

        private Vector3 Random3()
        {
            return new Vector3((Next() * 2f) - 1f, (Next() * 2f) - 1f, (Next() * 2f) - 1f);
        }

        private float Next()
        {
            return (float)_random.NextDouble();
        }

        private static ParticleSystem System(Transform parent, string name, Material spray, float opacity, int most, ParticleSystemRenderMode mode)
        {
            GameObject made = new GameObject(name, typeof(ParticleSystem));
            made.transform.SetParent(parent, false);
            ParticleSystem system = made.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.playOnAwake = false;
            main.loop = false;
            main.startSpeed = 0f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystemRenderer drawn = made.GetComponent<ParticleSystemRenderer>();
            Material own = new Material(spray);
            Color colour = own.GetColor("_BaseColor");
            colour.a = opacity;
            own.SetColor("_BaseColor", colour);
            drawn.sharedMaterial = own;
            drawn.renderMode = mode;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.receiveShadows = true;

            // Lit outdoors and in her rooms alike, by the sky and her lamps: the sea comes in.
            drawn.renderingLayerMask = MatchView.Indoors;

            // Played and paused at once: Advance runs it, by the match's clock.
            system.Play();
            system.Pause();
            return system;
        }

        /// <summary>A system of small things in one flat colour, not glowing, thinning away and slowing as they spread.</summary>
        private static ParticleSystem Tinted(Transform parent, string name, Material map, Color colour, int most)
        {
            ParticleSystem system = System(parent, name, map, colour.a, most, ParticleSystemRenderMode.Billboard);
            Material own = system.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            own.SetColor("_BaseColor", colour);
            own.SetColor("_EmissiveColor", Color.black);
            Faded(system);
            ParticleSystem.LimitVelocityOverLifetimeModule slows = system.limitVelocityOverLifetime;
            slows.enabled = true;
            slows.dampen = 0.15f;
            slows.limit = 0.2f;
            return system;
        }

        /// <summary>A burst of dust, or of splinters, flung out low over the deck from a point: as hard as a drop costing so many ticks of stagger.</summary>
        private void Kicked(ParticleSystem into, Vector3 at, float stagger, float size)
        {
            float fastest = DustSpread + (DustPerStagger * stagger);
            for (int index = 0; index < DustGrains; index++)
            {
                Vector3 way = Spread(Vector3.up, 80f);
                way = new Vector3(way.x, way.y * 0.4f, way.z).normalized;
                Grain grain = new Grain { Position = at + (Vector3.up * 0.05f) };
                grain.Velocity = way * Mathf.Lerp(DustSpread * 0.5f, fastest, Next());
                grain.Size = size * Mathf.Lerp(0.6f, 1.2f, Next()) * Shown(at);
                grain.Life = DustLife * Mathf.Lerp(0.8f, 1.4f, Next());
                grain.Turned(Next() * 360f);
                _grains.Add(grain);
            }

            Emitted(into, _grains);
        }

        /// <summary>Thinning away over its life, as smoke and steam do.</summary>
        /// <summary>How much bigger a wisp of mist or churn is at its end than at its fullest: it spreads as it thins.</summary>
        public const float MistSpread = 1.3f;

        /// <summary>How brightly mist glows of the spray's own glow, and its cool grey: lit by what is round it, not white whatever the light.</summary>
        public const float MistGlow = 0.3f;
        public static readonly Color MistColour = new Color(0.86f, 0.9f, 0.92f);

        /// <summary>
        /// Mist rather than cotton: each wisp fades in fast and thins out over the rest of its
        /// life, turning slowly as it goes, in a cool grey that glows MistGlow of the spray's
        /// glow, so a cloud of many faint ones reads as spray hanging in the air.
        /// </summary>
        private static void Misty(ParticleSystem system)
        {
            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            Gradient thinning = new Gradient();
            thinning.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.45f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colour.color = new ParticleSystem.MinMaxGradient(thinning);
            ParticleSystem.RotationOverLifetimeModule turning = system.rotationOverLifetime;
            turning.enabled = true;
            turning.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            Material own = system.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Color tint = own.GetColor("_BaseColor");
            own.SetColor("_BaseColor", new Color(MistColour.r, MistColour.g, MistColour.b, tint.a));
            own.SetColor("_EmissiveColor", own.GetColor("_EmissiveColor") * MistGlow);
            own.SetColor("_EmissiveColorLDR", own.GetColor("_EmissiveColorLDR") * MistGlow);
        }

        /// <summary>
        /// A puff that thins away as it ages, drawn as the frames of the puffs' sheet (the funnel
        /// smoke's trail sheet, StructureView.SmokeFrames), each fainter than the last: HDRP's
        /// lit material takes no colour from a particle, so Faded and Misty fade nothing, and
        /// each puff stood whole to the end of its life, a ball of cotton or of soot (#276).
        /// Without the puffs' material it keeps its own.
        /// </summary>
        private static void Thinned(ParticleSystem system, Material? puffs)
        {
            if (puffs == null)
            {
                return;
            }

            Material own = system.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            own.SetTexture("_BaseColorMap", puffs.GetTexture("_BaseColorMap"));
            ParticleSystem.TextureSheetAnimationModule ages = system.textureSheetAnimation;
            ages.enabled = true;
            ages.mode = ParticleSystemAnimationMode.Grid;
            ages.numTilesX = StructureView.SmokeFrames;
            ages.numTilesY = StructureView.SmokeFrames;
            ages.animation = ParticleSystemAnimationType.WholeSheet;
            ages.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            ages.cycleCount = 1;
        }

        /// <summary>Whether a system thins as it ages through the puffs' sheet (Thinned).</summary>
        public static bool Thins(ParticleSystem system) => system.textureSheetAnimation.enabled;

        private static void Faded(ParticleSystem system)
        {
            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            Gradient fading = new Gradient();
            fading.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = new ParticleSystem.MinMaxGradient(fading);
        }

        /// <summary>Carried downwind, as her funnel's smoke is, at so many metres a second a second.</summary>
        private static void Drifting(ParticleSystem system, float strength)
        {
            ParticleSystem.ForceOverLifetimeModule drift = system.forceOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            Vector3 wind = Axes.Point(StructureView.SmokeWind.Normalized()) * strength;
            drift.x = wind.x;
            drift.y = wind.y;
            drift.z = wind.z;
            ParticleSystem.LimitVelocityOverLifetimeModule slows = system.limitVelocityOverLifetime;
            slows.enabled = true;
            slows.dampen = 0.08f;
            slows.limit = 0.6f;
        }

        private static void Sized(ParticleSystem system, AnimationCurve curve)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }
    }
}
