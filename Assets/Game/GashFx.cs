using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The iceberg's strike as seen (GashPlanner's cues played): sheets of white water burst up
    /// out of the gash and spurting up after it, falling back; spray mist billowing up her side
    /// over it and drifting off downwind; foam lying on the sea along it, thinning out; and the
    /// sea boiling over it where it runs deep. Each kind one particle system in the world, its
    /// grains emitted one by one from where the cue has them, so a cue never cuts another
    /// short. HDRP's lit material takes no colour from a particle: how strong each kind shows
    /// is its material's alpha, and a grain fades by its size. The Godot game's GashFx.
    /// </summary>
    public sealed class GashFx : MonoBehaviour
    {
        /// <summary>The most sheets, mists and stretches of foam one strike has (GashPlanner).</summary>
        public const int Strikes = 8;
        public const int Mists = 6;
        public const int Froths = 3;

        /// <summary>Grains of white water a sheet throws, and a spurt; billows of mist a stretch throws.</summary>
        public const int SheetGrains = 90;
        public const int SpurtGrains = 30;
        public const int MistGrains = 10;

        /// <summary>A drop of white water across, at least and at most, in metres, and how deep under the sea and across a sheet it starts.</summary>
        public const float LeastDrop = 0.3f;
        public const float MostDrop = 0.75f;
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
        public const float MistPuff = 2.2f;
        public const float MistLife = 3.6f;
        public const float MistFrom = 0.3f;
        public const float MistAcross = 0.4f;
        public const float MistStops = 0.5f;
        public const float MistDrift = 1.2f;
        public const float MistSink = 0.2f;

        /// <summary>A patch of foam across, in metres, how long one lies, in seconds, how many a second a stretch lays at full, how far off her it spreads at most, and how fast it drifts off.</summary>
        public const float FrothPatch = 1.3f;
        public const float FrothLife = 2.8f;
        public const float FrothRate = 26f;
        public const float FrothBreadth = 1.2f;
        public const float FrothDrift = 0.5f;

        /// <summary>The foam a boil throws up a second at full, each patch across, in metres.</summary>
        public const float BoilRate = 14f;
        public const float BoilPatch = 1.0f;

        /// <summary>How strong each kind shows: its material's alpha.</summary>
        public const float WaterOpacity = 0.95f;
        public const float MistOpacity = 0.55f;
        public const float FoamOpacity = 0.6f;

        /// <summary>Foam lies this far over the sea, in metres.</summary>
        public const float FoamLift = 0.04f;

        private const float Gravity = 9.8f;

        private ParticleSystem _water = null!;
        private ParticleSystem _mist = null!;
        private ParticleSystem _foam = null!;

        /// <summary>The foam being laid: a stretch's ends on the sea and the way it drifts off, in the world, how thick, and its seconds in all and left.</summary>
        private readonly List<Laying> _laying = new List<Laying>();

        private System.Random _random = new System.Random(1);

        private sealed class Laying
        {
            public Vector3 From;
            public Vector3 To;
            public Vector3 Off;
            public float Radius;
            public float Strength;
            public float Seconds;
            public float Left;
            public float Owed;
            public bool Boil;
        }

        /// <summary>Its particle systems, made under a parent, each in its own copy of the spray's material.</summary>
        public static GashFx Make(Transform parent, Material spray, int seed)
        {
            GameObject made = new GameObject("Gash");
            made.transform.SetParent(parent, false);
            GashFx fx = made.AddComponent<GashFx>();
            fx._random = new System.Random(seed);
            fx._water = System(made.transform, "Water", spray, WaterOpacity, Strikes * SheetGrains + (4 * SpurtGrains), ParticleSystemRenderMode.Billboard);
            AnimationCurve dwindling = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.05f, 1f), new Keyframe(StruckTop, StruckSlowed), new Keyframe(1f, StruckFallen));
            Sized(fx._water, dwindling);
            ParticleSystem.MainModule water = fx._water.main;
            water.gravityModifier = Gravity / Mathf.Max(0.01f, -Physics.gravity.y);

            fx._mist = System(made.transform, "Mist", spray, MistOpacity, Mists * MistGrains * 2, ParticleSystemRenderMode.Billboard);
            AnimationCurve swelling = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.08f, 0.5f), new Keyframe(MistStops, 1f), new Keyframe(0.8f, 0.85f), new Keyframe(1f, 0f));
            Sized(fx._mist, swelling);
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

            fx._foam = System(made.transform, "Foam", spray, FoamOpacity, 600, ParticleSystemRenderMode.HorizontalBillboard);
            AnimationCurve spreading = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.1f, 0.7f), new Keyframe(0.6f, 1f), new Keyframe(1f, 0f));
            Sized(fx._foam, spreading);
            ParticleSystem.LimitVelocityOverLifetimeModule slows = fx._foam.limitVelocityOverLifetime;
            slows.enabled = true;
            slows.dampen = 0.1f;
            slows.limit = 0.2f;
            return fx;
        }

        /// <summary>Plays a cue on a ship drawn at a transform (ship-local in the sim's axes to the world).</summary>
        public void Play(FxCue cue, Transform ship)
        {
            Vector3 at = World(cue.Position, cue.OnSea, ship);
            Vector3 to = World(cue.End, cue.OnSea, ship);
            Vector3 toward = ship.TransformDirection(Axes.Point(cue.Toward)).normalized;
            switch (cue.What)
            {
                case FxCue.Kind.Strike:
                case FxCue.Kind.Spurt:
                    Burst(at, to, toward, (float)cue.Strength, (float)cue.Rise, cue.What == FxCue.Kind.Strike ? SheetGrains : SpurtGrains);
                    break;
                case FxCue.Kind.Mist:
                    Billow(at, to, toward, (float)cue.Strength, (float)cue.Rise);
                    break;
                case FxCue.Kind.Froth:
                    _laying.Add(new Laying { From = at, To = to, Off = Level(toward), Strength = (float)cue.Strength, Seconds = Mathf.Max((float)cue.Seconds, 0.1f), Left = (float)cue.Seconds });
                    break;
                case FxCue.Kind.Bubbles:
                    _laying.Add(new Laying { From = at, To = at, Radius = (float)cue.Radius, Strength = (float)cue.Strength, Seconds = Mathf.Max((float)cue.Seconds, 0.1f), Left = (float)cue.Seconds, Boil = true });
                    break;
            }
        }

        /// <summary>Nothing going and nothing asked for: a replay sought.</summary>
        public void Clear()
        {
            _laying.Clear();
            _water.Clear();
            _mist.Clear();
            _foam.Clear();
        }

        /// <summary>How many grains are up, of every kind: for its tests.</summary>
        public int Grains => _water.particleCount + _mist.particleCount + _foam.particleCount;

        /// <summary>Lays the foam owed for so many seconds; a paused match lays none.</summary>
        public void Advance(float seconds)
        {
            for (int index = _laying.Count - 1; index >= 0; index--)
            {
                Laying lay = _laying[index];
                lay.Left -= seconds;
                if (lay.Left <= 0f)
                {
                    _laying.RemoveAt(index);
                    continue;
                }

                float thick = lay.Strength * Mathf.Sqrt(Mathf.Clamp01(lay.Left / lay.Seconds));
                lay.Owed += seconds * thick * (lay.Boil ? BoilRate : FrothRate);
                while (lay.Owed >= 1f)
                {
                    lay.Owed -= 1f;
                    if (lay.Boil)
                    {
                        Boil(lay);
                    }
                    else
                    {
                        Fleck(lay);
                    }
                }
            }
        }

        private void Burst(Vector3 at, Vector3 to, Vector3 toward, float strength, float rise, int grains)
        {
            float top = Mathf.Max(rise, 0.3f);
            float drop = Mathf.Lerp(LeastDrop, MostDrop, strength);
            float speed = Mathf.Sqrt(2f * Gravity * Mathf.Max(top - (SheetDepth + (drop * 0.5f)), 0.1f));
            float life = Mathf.Clamp(2f * speed / Gravity, 0.6f, 2.4f);
            Vector3 along = to - at;
            ParticleSystem.EmitParams grain = new ParticleSystem.EmitParams();
            for (int index = 0; index < grains; index++)
            {
                Vector3 from = at + (along * Next()) + (Random3() * SheetDepth);
                Vector3 way = Spread(toward, 22f);
                grain.position = from;
                grain.velocity = way * (speed * Mathf.Lerp(0.45f, 1f, Next()));
                grain.startSize = drop * Mathf.Lerp(0.6f, 1f, Next());
                grain.startLifetime = life * Mathf.Lerp(0.8f, 1f, Next());
                grain.rotation = Next() * 360f;
                _water.Emit(grain, 1);
            }
        }

        private void Billow(Vector3 at, Vector3 to, Vector3 toward, float strength, float rise)
        {
            float puff = MistPuff * Mathf.Lerp(0.75f, 1.05f, strength);

            // Its billows' middles slow to a stop a billow short of its top: a climb of so much over MistStops of its life, slowing evenly.
            float climb = Mathf.Max(rise - MistFrom - puff, 0.5f);
            float speed = 2f * climb / (MistStops * MistLife);
            Vector3 along = to - at;
            Vector3 across = Vector3.Cross(along.normalized, Vector3.up);
            ParticleSystem.EmitParams grain = new ParticleSystem.EmitParams();
            for (int index = 0; index < MistGrains; index++)
            {
                grain.position = at + (along * Next()) + (Vector3.up * MistFrom) + (across * ((Next() * 2f) - 1f) * MistAcross);
                grain.velocity = Spread(toward, 14f) * (speed * Mathf.Lerp(0.55f, 1f, Next()));
                grain.startSize = puff * Mathf.Lerp(0.6f, 1f, Next());
                grain.startLifetime = MistLife * Mathf.Lerp(0.8f, 1f, Next());
                grain.rotation = Next() * 360f;
                _mist.Emit(grain, 1);
            }
        }

        /// <summary>A patch of foam on a stretch of the gash's line, spreading off her as far as the stretch is thick.</summary>
        private void Fleck(Laying lay)
        {
            Vector3 along = lay.To - lay.From;
            float breadth = FrothBreadth * lay.Strength;
            Vector3 at = lay.From + (along * Next()) + (lay.Off * (breadth * Next())) + (Vector3.up * FoamLift);
            ParticleSystem.EmitParams grain = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = (lay.Off * Mathf.Lerp(0.1f, FrothDrift, Next())) + (Level(along.normalized) * ((Next() - 0.5f) * 0.3f)),
                startSize = FrothPatch * Mathf.Lerp(0.6f, 1f, Next()),
                startLifetime = FrothLife * Mathf.Lerp(0.8f, 1f, Next()),
                rotation = Next() * 360f,
            };
            _foam.Emit(grain, 1);
        }

        /// <summary>A patch of the boil's foam somewhere over it, spreading out from its middle.</summary>
        private void Boil(Laying lay)
        {
            float angle = Next() * Mathf.PI * 2f;
            float reach = lay.Radius * Mathf.Sqrt(Next());
            Vector3 out_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            ParticleSystem.EmitParams grain = new ParticleSystem.EmitParams
            {
                position = lay.From + (out_ * reach) + (Vector3.up * FoamLift),
                velocity = out_ * Mathf.Lerp(0.1f, 0.4f, Next()),
                startSize = BoilPatch * Mathf.Lerp(0.5f, 1.2f, Next()),
                startLifetime = FrothLife * Mathf.Lerp(0.6f, 1f, Next()),
                rotation = Next() * 360f,
            };
            _foam.Emit(grain, 1);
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
            Quaternion turn = Quaternion.AngleAxis(Next() * 360f, way) * Quaternion.AngleAxis(Next() * degrees, Vector3.Cross(way, Vector3.right).sqrMagnitude > 1e-4f ? Vector3.Cross(way, Vector3.right) : Vector3.forward);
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
            drawn.renderingLayerMask = MatchView.OpenAir;
            system.Play();
            return system;
        }

        private static void Sized(ParticleSystem system, AnimationCurve curve)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }
    }
}
