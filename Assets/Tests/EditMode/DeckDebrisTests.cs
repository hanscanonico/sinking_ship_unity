using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Bits of wreckage on her decks (DeckDebris; the Godot game's test_sinking_fx): a collapse's
    /// planks land on open decks with footing, some before the eye, lie, shrink and are gone;
    /// loose gear slides down a deck clear of what stands on it; never more than Cap, the one out
    /// longest going again; and nothing left once cleared, as a replay is sought.
    /// </summary>
    public class DeckDebrisTests
    {
        private const float Frame = 1f / 30f;
        private const double Epsilon = 0.001;

        private GameObject? _root;

        [TearDown]
        public void Gone()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }
        }

        private static ShipLayout Steamer()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices { Ship = "steamer" }.WithSeed("1701").Config(rules)!).Config.Ship;
        }

        private DeckDebris Made(ShipLayout layout)
        {
            _root = new GameObject("Debris test");
            return DeckDebris.Make(_root.transform, null, layout);
        }

        private static void Run(DeckDebris debris, double seconds)
        {
            for (int frame = 0; frame < Mathf.RoundToInt((float)(seconds * 30.0)); frame++)
            {
                debris.Advance(Frame);
            }
        }

        /// <summary>The highest deck at or under a height over a ship-plane point; NaN for none.</summary>
        private static double DeckUnder(ShipLayout layout, double x, double z, double height)
        {
            double found = double.NaN;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height <= height + DeckDebris.Sliver && (double.IsNaN(found) || platform.Height > found) && platform.Contains(x, z))
                {
                    found = platform.Height;
                }
            }

            return found;
        }

        private static bool Outdoors(ShipLayout layout, Vec3 point)
        {
            return new CellMap(layout.Structure!).CellAt(point) < 0;
        }

        /// <summary>The bridge giving way rains its planks on the open decks round it, and some on the poop before an eye looking aft, away from it: all of them down on the planks under the open sky, then gone.</summary>
        [Test]
        public void WreckageRainsOnOpenDecksAndBeforeTheEye()
        {
            ShipLayout layout = Steamer();
            DeckDebris debris = Made(layout);
            Vec3 bridge = new Vec3(-2.5, 4.7, 0.0);
            Vec3 eye = new Vec3(-16.0, 1.2 + MatchView.EyeHeight, 0.0);
            Vec2 aft = new Vec2(-1.0, 0.0);
            debris.RainFrom(bridge, CollapsePlanner.DebrisReach, eye, aft);
            Assert.That(debris.Count, Is.GreaterThan(DeckDebris.RainOnEye), "a shower of it");
            int thrown = debris.Count;
            Run(debris, 4.0);
            List<Vec3> lying = debris.Lying();
            Assert.That(lying, Has.Count.EqualTo(thrown), "all of it down");
            int beforeEye = 0;
            foreach (Vec3 piece in lying)
            {
                double deck = DeckUnder(layout, piece.X, piece.Z, piece.Y);
                Assert.That(piece.Y, Is.EqualTo(deck + (DeckDebris.Piece.Y * 0.5)).Within(Epsilon), "on the planks");
                Assert.That(Outdoors(layout, piece + new Vec3(0.0, 0.3, 0.0)), Is.True, "under the open sky");
                Vec2 off = new Vec2(piece.X - eye.X, piece.Z - eye.Z);
                if (off.Dot(aft) > 0.0 && off.Length() < DeckDebris.BeforeEyeMost + 0.5)
                {
                    beforeEye += 1;
                }
            }

            Assert.That(beforeEye, Is.GreaterThan(0), "some before an eye looking away");
            Run(debris, DeckDebris.Rest + DeckDebris.Shrink + 0.1);
            Assert.That(debris.Count, Is.EqualTo(0), "then gone");
        }

        /// <summary>Nothing lands where the deck under it reaches less than Footing round it, nor on a deck that has given way.</summary>
        [Test]
        public void WreckageLandsOnlyWithFootingAndNeverOnAFallenDeck()
        {
            ShipLayout layout = Steamer();
            DeckDebris debris = Made(layout);
            debris.Fallen(new[] { "bridge" });
            debris.RainFrom(new Vec3(-2.5, 6.0, 0.0), 1.4, null, new Vec2(1.0, 0.0));
            Run(debris, 3.0);
            foreach (Vec3 piece in debris.Lying())
            {
                Assert.That(piece.Y, Is.Not.EqualTo(4.7 + (DeckDebris.Piece.Y * 0.5)).Within(Epsilon), "never on the bridge that went");
                foreach (Vec2 corner in new[] { new Vec2(-1.0, -1.0), new Vec2(1.0, -1.0), new Vec2(1.0, 1.0), new Vec2(-1.0, 1.0) })
                {
                    Vec2 at = new Vec2(piece.X, piece.Z) + (corner * DeckDebris.Footing);
                    Assert.That(DeckUnder(layout, at.X, at.Y, piece.Y), Is.EqualTo(piece.Y - (DeckDebris.Piece.Y * 0.5)).Within(Epsilon), "its deck all round it");
                }
            }
        }

        /// <summary>Loose gear sent sliding toward the low side stays on its deck and never goes through a wall.</summary>
        [Test]
        public void LooseGearSlidesDownTheDeckClearOfWhatStandsOnIt()
        {
            ShipLayout layout = Steamer();
            DeckDebris debris = Made(layout);

            // The ship drawn afloat, its main deck its freeboard over the sea.
            _root!.transform.position = Vector3.up * (float)layout.Freeboard;
            ShipPlatform promenade = layout.Platforms[0];
            Vec3 eye = new Vec3(-10.0, MatchView.EyeHeight, -4.0);
            Vec3 run = debris.Slide(promenade.Area, promenade.Height, new Vec2(0.0, -1.0), eye, new Vec2(1.0, 0.0));
            Assert.That(debris.Count, Is.GreaterThan(0), "gear sliding toward the low side");
            Assert.That(run.Z, Is.InRange(DeckDebris.SlideLeast, DeckDebris.SlideReach), "the longest run it found");
            Run(debris, DeckDebris.SlideSeconds + 0.1);
            Assert.That(debris.Lying(), Has.Count.EqualTo(debris.Count), "fetched up and lying");
            foreach (Vec3 piece in debris.Lying())
            {
                Assert.That(promenade.Contains(piece.X, piece.Z), Is.True, "still on its deck");
                Assert.That(Outdoors(layout, piece + new Vec3(0.0, 0.3, 0.0)), Is.True, "never through a wall");
            }
        }

        /// <summary>A piece lies still for Rest, then shrinks away over Shrink and is gone.</summary>
        [Test]
        public void APieceRestsThenShrinksAway()
        {
            ShipLayout layout = Steamer();
            DeckDebris debris = Made(layout);
            _root!.transform.position = Vector3.up * (float)layout.Freeboard;
            ShipPlatform promenade = layout.Platforms[0];
            debris.Slide(promenade.Area, promenade.Height, new Vec2(0.0, -1.0), new Vec3(-10.0, MatchView.EyeHeight, -4.0), new Vec2(1.0, 0.0));
            Assume.That(debris.Count, Is.GreaterThan(0));
            Run(debris, DeckDebris.SlideSeconds + 0.1);
            Run(debris, DeckDebris.Rest * 0.5);
            foreach ((Vec3 _, float scale) in debris.Shown())
            {
                Assert.That(scale, Is.EqualTo(1f).Within(1e-5), "lying whole a while");
            }

            Run(debris, (DeckDebris.Rest * 0.5) + (DeckDebris.Shrink * 0.5));
            foreach ((Vec3 _, float scale) in debris.Shown())
            {
                Assert.That(scale, Is.InRange(0.05f, 0.95f), "then shrinking");
            }

            Run(debris, DeckDebris.Shrink);
            Assert.That(debris.Count, Is.EqualTo(0), "and gone");
            Assert.That(debris.Shown(), Is.Empty);
        }

        /// <summary>However many collapses rain on her, at most Cap pieces are out; once all are, the one out longest goes again.</summary>
        [Test]
        public void NeverMoreThanCapAndTheOldestGoesAgain()
        {
            ShipLayout layout = Steamer();
            DeckDebris debris = Made(layout);

            // Afloat, so her main deck is out of the sea to come down on too.
            _root!.transform.position = Vector3.up * (float)layout.Freeboard;
            Vec3 bridge = new Vec3(-2.5, 4.7, 0.0);
            debris.RainFrom(bridge, CollapsePlanner.DebrisReach, null, new Vec2(1.0, 0.0));
            int first = debris.Count;
            Assume.That(first, Is.GreaterThan(0));
            Run(debris, 2.5);
            int lying = debris.Lying().Count;
            Assume.That(lying, Is.GreaterThan(0), "the first come down");
            for (int collapse = 0; collapse < 8; collapse++)
            {
                debris.RainFrom(bridge, CollapsePlanner.DebrisReach, null, new Vec2(1.0, 0.0));
                Assert.That(debris.Count, Is.LessThanOrEqualTo(DeckDebris.Cap), "never more than its cap");
            }

            Assert.That(debris.Count, Is.EqualTo(DeckDebris.Cap), "every piece out");
            Assert.That(debris.Lying(), Is.Empty, "the first, out longest, thrown again");
        }

        /// <summary>A deck's own wreckage falls to the floor beneath it and is gone there.</summary>
        [Test]
        public void ADecksWreckageFallsToTheFloorBeneathAndIsGone()
        {
            ShipLayout layout = Steamer();
            DeckDebris debris = Made(layout);
            debris.Fall(new Vec3(-2.5, 4.7, 0.0), new Vec3(1.5, 0.0, 1.5), 4.7 - 2.5);
            Assert.That(debris.Falling, Is.GreaterThan(0), "planks falling");
            Run(debris, DeckDebris.ChunkSeconds + 0.1);
            Assert.That(debris.Falling, Is.EqualTo(0), "gone where the deck lies wrecked");
        }

        /// <summary>Cleared — a replay sought —, nothing is left on her decks.</summary>
        [Test]
        public void ClearedNothingIsLeft()
        {
            ShipLayout layout = Steamer();
            DeckDebris debris = Made(layout);
            debris.RainFrom(new Vec3(-2.5, 4.7, 0.0), CollapsePlanner.DebrisReach, null, new Vec2(1.0, 0.0));
            debris.Fall(new Vec3(-2.5, 4.7, 0.0), new Vec3(1.5, 0.0, 1.5), 2.2);
            Run(debris, 0.5);
            debris.Clear();
            Assert.That(debris.Count, Is.EqualTo(0));
            Assert.That(debris.Falling, Is.EqualTo(0));
            foreach (Transform piece in debris.transform)
            {
                Assert.That(piece.gameObject.activeSelf, Is.False, piece.name + " hidden");
            }
        }
    }
}
