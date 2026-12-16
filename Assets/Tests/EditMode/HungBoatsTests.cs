using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Lifeboats hung from their davits under her open high deck edges (HungBoats, BoatSwing;
    /// the Godot game's test_lifeboat_davits and Lifeboat): beside a deck's true open edges
    /// only, high enough over the deck beneath, and swinging plumb as she lists, no further in
    /// than her boats' list limit.
    /// </summary>
    public class HungBoatsTests
    {
        private static Fleet Ships()
        {
            return new Fleet(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data"));
        }

        /// <summary>
        /// A boat's canvas cover faces up, out of the boat: its faces had been wound down into
        /// it, so from above — where a hung boat is seen from her boat deck — it was not drawn,
        /// and the sea showed through the hull's open top (#165).
        /// </summary>
        [Test]
        public void ABoatsCoverIsSeenFromAbove()
        {
            ModelKit? kit = UnityEditor.AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            int up = 0;
            int down = 0;
            foreach (ModelKit.Piece piece in kit!.Part(BoatFittings.Boat))
            {
                if (piece.Finish != Finish.Canvas)
                {
                    continue;
                }

                Vector3[] points = piece.Mesh.vertices;
                int[] corners = piece.Mesh.triangles;
                for (int corner = 0; corner + 2 < corners.Length; corner += 3)
                {
                    Vector3 facing = Vector3.Cross(points[corners[corner + 1]] - points[corners[corner]], points[corners[corner + 2]] - points[corners[corner]]);
                    if (facing.y > 0f)
                    {
                        up++;
                    }
                    else
                    {
                        down++;
                    }
                }
            }

            Assert.That(up + down, Is.GreaterThan(0), "the boat has a cover");
            Assert.That(up, Is.GreaterThan(down * 9), "faces of the cover wound to be seen from inside the boat");
        }

        /// <summary>The steamer keeps hers, a run each side over her boat deck's open edges.</summary>
        [Test]
        public void TheSteamerHangsBoatsEachSideOfHerBoatDeck()
        {
            ShipLayout steamer = Ships().Layout("steamer")!;
            List<HungBoats.Run> runs = HungBoats.Runs(steamer);
            int port = 0;
            int starboard = 0;
            foreach (HungBoats.Run run in runs)
            {
                Assert.That(run.Deck, Is.EqualTo(2.5).Within(1e-6), "off her boat deck");
                Assert.That(run.Limit, Is.EqualTo(15.0 * System.Math.PI / 180.0).Within(1e-9), "her boats' list limit");
                port += run.Side < 0 ? run.Boats.Count : 0;
                starboard += run.Side > 0 ? run.Boats.Count : 0;
            }

            Assert.That(port, Is.GreaterThan(0), "to port");
            Assert.That(starboard, Is.GreaterThan(0), "to starboard");
        }

        /// <summary>No boat of any ship hangs over a deck of its own height, nor nearer the deck beneath than its headroom: never planted in the middle of a deck where bodies walk through it.</summary>
        [Test]
        public void NoBoatHangsOverADeck()
        {
            Fleet fleet = Ships();
            foreach (string ship in fleet.Names())
            {
                ShipLayout layout = fleet.Layout(ship)!;
                foreach (HungBoats.Run run in HungBoats.Runs(layout))
                {
                    foreach (double at in run.Boats)
                    {
                        string named = ship + "'s boat at " + at + " off " + run.Deck;
                        foreach (double across in new[] { run.Middle - 0.5, run.Middle, run.Middle + 0.5 })
                        {
                            double beneath = HungBoats.DeckUnder(layout, new Vec2(at, across), run.Deck - 0.01);
                            Assert.That(double.IsNaN(beneath) || run.Deck - beneath >= HungBoats.Headroom, Is.True, named + " hangs over a deck " + (run.Deck - beneath) + " m down");
                        }

                        foreach (ShipPlatform platform in layout.Platforms)
                        {
                            bool over = platform.Contains(at, run.Middle);
                            Assert.That(over && platform.Height >= run.Deck - 0.01, Is.False, named + " hangs over " + platform.Name);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// A boat is stowed only on an open deck: no box of hers with a deck over it is taken
        /// for a boat at a station, though it lies against her side where a station is — the
        /// Titanic's rooms had boats drawn in them and their davits standing out of her plating
        /// in rows, deck under deck. She keeps the boats on her boat deck.
        /// </summary>
        [Test]
        public void ABoatIsStowedOnlyUnderTheSky()
        {
            Fleet fleet = Ships();
            int titanic = 0;
            foreach (string ship in fleet.Names())
            {
                ShipLayout layout = fleet.Layout(ship)!;
                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    if (!BoatFittings.IsBoat(layout, blocker))
                    {
                        continue;
                    }

                    foreach (ShipPlatform platform in layout.Platforms)
                    {
                        Assert.That(
                            platform.Height > blocker.Bottom && platform.Area.Intersects(blocker.Area),
                            Is.False,
                            ship + "'s box at " + blocker.Area + " off " + blocker.Bottom + " is under " + platform.Name + ", not on an open deck");
                    }

                    Vector3 scale = BoatFittings.Scale(blocker.Area, (float)(blocker.Top - blocker.Bottom));
                    Assert.That(
                        Mathf.Min(scale.x, Mathf.Min(scale.y, scale.z)),
                        Is.GreaterThan(0.5f),
                        ship + "'s box at " + blocker.Area + " off " + blocker.Bottom + " makes a boat of " + scale + ", squashed flat");

                    titanic += ship == "titanic" ? 1 : 0;
                }
            }

            Assert.That(titanic, Is.EqualTo(16), "the Titanic's 14 boats and 2 cutters, not A deck's walls");
        }

        /// <summary>Hanging free, a boat points down the world's down in her axes: out over her low side as she lists, in on her high side only as far as her boats' list limit.</summary>
        [Test]
        public void ABoatHangsPlumbNoFurtherInThanItsLimit()
        {
            double limit = 15.0 * System.Math.PI / 180.0;
            double list = 10.0 * System.Math.PI / 180.0;

            // Listing to starboard: the world's down leans to her starboard side.
            Vec3 down = new Vec3(0.0, -System.Math.Cos(list), System.Math.Sin(list));
            Assert.That(HungBoats.Plumb(down, 1, limit), Is.EqualTo(list).Within(1e-9), "her starboard boats swing out");
            Assert.That(HungBoats.Plumb(down, -1, limit), Is.EqualTo(list).Within(1e-9), "her port boats swing in");
            double heeled = 25.0 * System.Math.PI / 180.0;
            Vec3 over = new Vec3(0.0, -System.Math.Cos(heeled), System.Math.Sin(heeled));
            Assert.That(HungBoats.Plumb(over, 1, limit), Is.EqualTo(heeled).Within(1e-9), "out as far as she heels");
            Assert.That(HungBoats.Plumb(over, -1, limit), Is.EqualTo(limit).Within(1e-9), "in no further than they lie against her");
        }

        /// <summary>A lurch sets a boat swinging past plumb, and the swing dies away to hang plumb again.</summary>
        [Test]
        public void ALurchSetsABoatSwingingAndItSettles()
        {
            double swing = 0.0;
            double swinging = 0.0;
            double plumb = 0.2;
            double most = 0.0;
            for (int step = 0; step < 600; step++)
            {
                BoatSwing.Step(ref swing, ref swinging, plumb, 1.0 / 60.0, 1, 0.3);
                most = System.Math.Max(most, swing);
            }

            Assert.That(most, Is.GreaterThan(plumb), "swung past plumb");
            Assert.That(swing, Is.EqualTo(plumb).Within(0.01), "and settled");
            swing = 0.0;
            swinging = 0.0;
            for (int step = 0; step < 600; step++)
            {
                BoatSwing.Step(ref swing, ref swinging, -0.3, 1.0 / 60.0, 1, 0.1);
                Assert.That(swing, Is.GreaterThanOrEqualTo(-0.1 - 1e-12), "never in past where it lies against her");
            }
        }
    }
}
