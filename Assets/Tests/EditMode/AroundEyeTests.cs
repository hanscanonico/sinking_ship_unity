using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Tests
{
    /// <summary>
    /// What the sinking shows round a first-person eye wherever it looks (GashFx's Drift and
    /// Runnels; the Godot game's FxAroundEye): the grit of a deck giving way blowing past from
    /// behind, specks that never blot the eye, and water streaming down the planks before it.
    /// </summary>
    public class AroundEyeTests
    {
        private GameObject _ship = null!;
        private GashFx _fx = null!;

        [SetUp]
        public void Make()
        {
            _ship = new GameObject("ship");
            Material spray = new Material(Shader.Find("HDRP/Lit"));
            WaterDecal wash = new GameObject("wash").AddComponent<WaterDecal>();
            wash.transform.SetParent(_ship.transform);
            _fx = GashFx.Make(_ship.transform, spray, spray, wash, 7);
        }

        [TearDown]
        public void Unmake()
        {
            Object.DestroyImmediate(_ship);
        }

        private ParticleSystem.Particle[] Grains(string name)
        {
            ParticleSystem system = _fx.transform.Find(name).GetComponent<ParticleSystem>();
            ParticleSystem.Particle[] grains = new ParticleSystem.Particle[system.particleCount];
            system.GetParticles(grains);
            return grains;
        }

        /// <summary>A splash's thrown water is drawn as drops, never as balls hung in the air: a burst drew its clumps whole, grey balls near and specks far off (#232).</summary>
        [Test]
        public void ASplashThrowsDropsNotBalls()
        {
            _fx.Play(new FxCue(FxCue.Kind.Splash, 1, new Vec3(0, 0, 0)) { Strength = 1.0, Rise = 2.0 }, _ship.transform, new Vector3(0f, 40f, 0f));
            ParticleSystem.Particle[] grains = Grains("Water");
            Assert.That(grains, Is.Not.Empty);
            foreach (ParticleSystem.Particle grain in grains)
            {
                Assert.That(grain.startSize, Is.LessThanOrEqualTo((GashFx.MostDrop * GashFx.DropDrawn) + 1e-4f));
            }
        }

        /// <summary>The plunge's spray rains on an eye out on her decks, never on a station off her: it was long streaks across the sky far from her (#232).</summary>
        [Test]
        public void SprayRainsOnlyOnAnEyeOverHerDecks()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout("trawler")!;
            ShipPlatform deck = layout.Platforms[0];
            Vector2 middle = new Vector2((float)deck.Area.GetCenter().X, (float)deck.Area.GetCenter().Y);
            Assert.That(MatchView.OnDeck(layout, new Vec3(middle.x, deck.Height + 1.6, middle.y)), Is.True, "a body's eyes on her deck");
            Assert.That(MatchView.OnDeck(layout, new Vec3(middle.x, deck.Height + 30.0, middle.y)), Is.False, "a station high over her");
            Assert.That(MatchView.OnDeck(layout, new Vec3(middle.x + 200.0, deck.Height + 1.6, middle.y)), Is.False, "a station off her");
            Assert.That(MatchView.OnDeck(null, Vec3.Zero), Is.False);
        }

        /// <summary>A collapse behind the eye blows its grit on past it, the way from the collapse, and none of it is drawn bigger than a speck near the eye.</summary>
        [Test]
        public void GritBlowsPastTheEyeFromBehind()
        {
            Vector3 eye = new Vector3(0f, 1.6f, 0f);
            _fx.Drift(new Vector3(0f, 1f, -8f), eye);
            _fx.Advance(1f);
            ParticleSystem.Particle[] grains = Grains("Drift");
            Assert.That(grains.Length, Is.GreaterThan(5), "blowing");
            foreach (ParticleSystem.Particle grain in grains)
            {
                Assert.That(grain.velocity.z, Is.GreaterThan(0f), "on past the eye, away from the collapse");
                float distance = Vector3.Distance(grain.position, eye);
                Assert.That(grain.startSize, Is.LessThanOrEqualTo(GashFx.GritSpeck + 1e-6f), "a speck");
                if (distance < GashFx.GritClear * 0.5f)
                {
                    Assert.That(grain.startSize, Is.EqualTo(0f), "nothing in the eye's face");
                }
            }

            _fx.Advance(GashFx.DriftSeconds);
            _fx.Advance(GashFx.DriftLife + 0.1f);
            Assert.That(Grains("Drift"), Is.Empty, "and it falls quiet");
        }

        /// <summary>A speck is drawn smaller as it nears the eye, nothing within half of GritClear, all of itself past it.</summary>
        [Test]
        public void ASpeckShrinksNearTheEye()
        {
            Assert.That(GashFx.SpeckShare(1f, 999u), Is.EqualTo(0f));
            Assert.That(GashFx.SpeckShare(GashFx.GritClear * 0.75f, 999u), Is.InRange(0.1f, 0.9f));
            Assert.That(GashFx.SpeckShare(GashFx.GritClear + 1f, 999u), Is.EqualTo(1f).Within(0.001f));
            Assert.That(GashFx.SpeckShare(GashFx.GritClear + 1f, 0u), Is.EqualTo(0.6f).Within(0.001f));
        }

        /// <summary>Runnels run on the planks of a heeled deck and stream down it, for as long as told and no longer.</summary>
        [Test]
        public void RunnelsStreamDownThePlanks()
        {
            Quaternion heel = Quaternion.AngleAxis(12f, Vector3.forward);
            Vector3 up = heel * Vector3.up;
            Vector3 downhill = heel * Vector3.right;
            Vector3 start = new Vector3(1f, 2f, 3f);
            _fx.Runnels(start, downhill, up, 3f, 1f);
            Assert.That(_fx.Streams, Is.True);
            _fx.Advance(0.8f);
            ParticleSystem.Particle[] grains = Grains("Runnels");
            Assert.That(grains.Length, Is.GreaterThan(5), "streaming");
            foreach (ParticleSystem.Particle grain in grains)
            {
                Assert.That(Mathf.Abs(Vector3.Dot(grain.position - start, up)), Is.LessThan(0.01f), "on the planks");
                Assert.That(Mathf.Abs(Vector3.Dot(grain.velocity, up)), Is.LessThan(0.01f), "along them");
                Assert.That(Vector3.Dot(grain.velocity, downhill), Is.GreaterThan(0f), "down them");
                Assert.That(Vector3.Dot(grain.position - start, downhill), Is.LessThan(3.05f), "no further than the run");
            }

            _fx.Advance(1f);
            _fx.Advance(GashFx.RunnelLife + 0.1f);
            Assert.That(_fx.Streams, Is.False);
            Assert.That(Grains("Runnels"), Is.Empty, "and it runs dry");
            _fx.Runnels(start, downhill, up, 3f, 1f);
            _fx.Advance(0.5f);
            _fx.Clear();
            Assert.That(_fx.Grains, Is.EqualTo(0), "cleared as a replay is sought");
        }

        /// <summary>Runnels told the deck's node stream in its space: however she heaves as they run, they stay on her planks.</summary>
        [Test]
        public void RunnelsKeepToTheirDeckAsSheMoves()
        {
            Transform deck = new GameObject("deck").transform;
            deck.SetParent(_ship.transform, false);
            deck.SetPositionAndRotation(new Vector3(0f, 3f, 0f), Quaternion.AngleAxis(20f, Vector3.forward));
            _fx.Runnels(deck.TransformPoint(new Vector3(0f, 0.02f, 0f)), deck.forward, deck.up, 3f, 1f, deck);
            _fx.Advance(0.5f);
            ParticleSystem.MainModule main = _fx.transform.Find("Runnels").GetComponent<ParticleSystem>().main;
            Assert.That(main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.Custom), "in her space");
            Assert.That(main.customSimulationSpace, Is.SameAs(deck), "the deck's");
            ParticleSystem.Particle[] grains = Grains("Runnels");
            Assert.That(grains.Length, Is.GreaterThan(5), "streaming");
            foreach (ParticleSystem.Particle grain in grains)
            {
                Assert.That(grain.position.y, Is.EqualTo(0.02f).Within(0.01f), "on her planks");
                Assert.That(grain.velocity.z, Is.GreaterThan(0f), "down them");
            }
        }
    }
}
