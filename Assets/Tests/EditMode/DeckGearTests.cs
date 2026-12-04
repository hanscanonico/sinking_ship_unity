using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her deck gear (GearFittings) and what stands on her open decks (DeckFurniture,
    /// DeckFittings), held to her data: every part is drawn inside the blocker it dresses, on
    /// its foot and up to near its top — a bench's back over its seat under a step —, a
    /// crane's house faces its jib and its jib's heel is at the house, a bench turns its back
    /// to what stands behind it, and each ship's open decks hold what they should.
    /// </summary>
    public class DeckGearTests
    {
        private const float Tolerance = 0.02f;

        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout? layout = new Fleet(Path.Combine(root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static ModelKit Kit()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            Assert.That(GearFittings.Has(kit), Is.True, "the kit has no deck gear: make scene");
            Assert.That(DeckFittings.Has(kit), Is.True, "the kit has no deck furniture: make scene");
            return kit!;
        }

        private static Bounds BoxOf(ShipBlocker blocker)
        {
            Vector3 low;
            Vector3 high;
            if (blocker.Shape == ShipBlocker.BlockerShape.Box)
            {
                low = Axes.Point(blocker.Area.Position.X, blocker.Bottom, blocker.Area.Position.Y);
                high = Axes.Point(blocker.Area.End.X, blocker.Top, blocker.Area.End.Y);
            }
            else
            {
                low = Axes.Point(blocker.Centre.X - blocker.Radius, blocker.Bottom, blocker.Centre.Y - blocker.Radius);
                high = Axes.Point(blocker.Centre.X + blocker.Radius, blocker.Top, blocker.Centre.Y + blocker.Radius);
            }

            Bounds box = new Bounds(low, Vector3.zero);
            box.Encapsulate(high);
            return box;
        }

        private static void Grow(Dictionary<ShipBlocker, Bounds> drawn, ModelKit kit, ShipBlocker blocker, string part, Matrix4x4 place)
        {
            IReadOnlyList<ModelKit.Piece> meshes = kit.Part(part);
            Assert.That(meshes, Is.Not.Empty, "no part " + part);
            foreach (ModelKit.Piece mesh in meshes)
            {
                foreach (Vector3 point in mesh.Points)
                {
                    Vector3 at = place.MultiplyPoint3x4(point);
                    if (drawn.TryGetValue(blocker, out Bounds bounds))
                    {
                        bounds.Encapsulate(at);
                        drawn[blocker] = bounds;
                    }
                    else
                    {
                        drawn[blocker] = new Bounds(at, Vector3.zero);
                    }
                }
            }
        }

        private static void HeldTo(ShipBlocker blocker, Bounds drawn, float over, string named)
        {
            Bounds box = BoxOf(blocker);
            Assert.That(drawn.min.y, Is.EqualTo(box.min.y).Within(Tolerance), named + ": its foot");
            Assert.That(drawn.max.y, Is.LessThanOrEqualTo(box.max.y + over + Tolerance), named + ": over its top");
            Assert.That(drawn.max.y, Is.GreaterThanOrEqualTo(box.min.y + ((box.size.y + over) * 0.85f)), named + ": short of its top");
            foreach (int axis in new[] { 0, 2 })
            {
                Assert.That(drawn.min[axis], Is.GreaterThanOrEqualTo(box.min[axis] - Tolerance), named + ": past a side");
                Assert.That(drawn.max[axis], Is.LessThanOrEqualTo(box.max[axis] + Tolerance), named + ": past a side");
                Assert.That(drawn.size[axis], Is.GreaterThanOrEqualTo(box.size[axis] * 0.75f), named + ": short of its sides");
            }
        }

        [Test]
        public void EveryPartOfTheTitanicsGearFillsItsBlocker()
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship("titanic");
            Dictionary<ShipBlocker, Bounds> drawn = new Dictionary<ShipBlocker, Bounds>();
            foreach (GearFittings.Placed placed in GearFittings.Placements(layout))
            {
                Grow(drawn, kit, placed.Blocker, placed.Part, placed.Place);
            }

            int named = 0;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (GearFittings.IsGear(blocker))
                {
                    named++;
                    Assert.That(drawn.ContainsKey(blocker), Is.True, blocker.Name + " at " + blocker.Centre + " is not drawn");
                    HeldTo(blocker, drawn[blocker], 0f, blocker.Name + " at " + (blocker.Shape == ShipBlocker.BlockerShape.Box ? blocker.Area.GetCenter() : blocker.Centre));
                }
            }

            // Eight capstans and their barrels, eight cranes of four parts each, eight winches, the windlass and the steam
            // winch of four parts each, two cable holders and their wildcats, the docking wheel.
            Assert.That(named, Is.EqualTo(69));
            Assert.That(drawn.Count, Is.EqualTo(named));
        }

        [Test]
        public void ACranesHouseFacesItsJibAndTheJibsHeelIsAtTheHouse()
        {
            ShipLayout layout = Ship("titanic");
            List<GearFittings.Placed> placed = GearFittings.Placements(layout);
            int houses = 0;
            foreach (GearFittings.Placed house in placed)
            {
                if (house.Part != GearFittings.CraneHouse)
                {
                    continue;
                }

                houses++;
                Vector3 middle = house.Place.MultiplyPoint3x4(Vector3.zero);

                // The model's front is its -Y, which is Unity's -Z in the mesh the game reads.
                Vector3 front = house.Place.MultiplyVector(new Vector3(0f, 0f, 1f)) * -1f;
                GearFittings.Placed? jib = null;
                float best = float.MaxValue;
                foreach (GearFittings.Placed candidate in placed)
                {
                    float far = Vector3.Distance(candidate.Place.MultiplyPoint3x4(Vector3.zero), middle);
                    if (candidate.Part == GearFittings.CraneJib && far < best)
                    {
                        best = far;
                        jib = candidate;
                    }
                }

                Assert.That(jib, Is.Not.Null);
                Vector3 jibMiddle = jib!.Place.MultiplyPoint3x4(Vector3.zero);
                Assert.That(Vector3.Dot(front, jibMiddle - middle), Is.GreaterThan(0f), "a house faced away from its jib at " + middle);
                Vector3 heel = jib.Place.MultiplyPoint3x4(new Vector3(-3.5f, 0f, 0f));
                Vector3 head = jib.Place.MultiplyPoint3x4(new Vector3(3.5f, 0f, 0f));
                Assert.That(Vector3.Distance(heel, middle), Is.LessThan(Vector3.Distance(head, middle)), "a jib's heel away from its house at " + middle);
            }

            Assert.That(houses, Is.EqualTo(8));
        }

        [TestCase("steamer", 1, 0, 0, 0, 0)]
        [TestCase("trawler", 1, 1, 0, 0, 0)]
        [TestCase("freighter", 20, 0, 0, 0, 0)]
        [TestCase("tug", 0, 1, 0, 0, 1)]
        [TestCase("ferry", 0, 1, 4, 0, 0)]
        public void HerOpenDecksHoldWhatTheyShould(string ship, int hatches, int skylights, int lockers, int benches, int posts)
        {
            Dictionary<DeckFurniture.Piece, int> counts = new Dictionary<DeckFurniture.Piece, int>
            {
                [DeckFurniture.Piece.Hatch] = 0,
                [DeckFurniture.Piece.Skylight] = 0,
                [DeckFurniture.Piece.Locker] = 0,
                [DeckFurniture.Piece.Bench] = 0,
                [DeckFurniture.Piece.Post] = 0,
            };
            string told = string.Empty;
            foreach (DeckFurniture.Found found in DeckFurniture.Of(Ship(ship)))
            {
                counts[found.Piece]++;
                told += found.Piece + " at " + found.Blocker.Area.GetCenter() + " " + found.Blocker.Bottom + "; ";
            }

            Debug.Log(ship + ": " + told);
            Assert.That(counts[DeckFurniture.Piece.Hatch], Is.EqualTo(hatches), told);
            Assert.That(counts[DeckFurniture.Piece.Skylight], Is.EqualTo(skylights), told);
            Assert.That(counts[DeckFurniture.Piece.Locker], Is.EqualTo(lockers), told);
            Assert.That(counts[DeckFurniture.Piece.Bench], Is.EqualTo(benches), told);
            Assert.That(counts[DeckFurniture.Piece.Post], Is.EqualTo(posts), told);
        }

        /// <summary>
        /// The Titanic's raised roofs over her lounge and her smoking room stand a deck's
        /// thickness over their casings' tops, their undersides on them: each casing is her
        /// body's, a house's white side along her boat deck: no skylight of varnished wood and
        /// glass 26 m long and the height of a man's chest, and no deck gear in her dark steel.
        /// </summary>
        [Test]
        public void ACasingADeckRestsOnIsAHousesSide()
        {
            ShipLayout layout = Ship("titanic");
            List<ShipBlocker> casings = layout.Blockers.FindAll(blocker => blocker.Shape == ShipBlocker.BlockerShape.Box && blocker.Name.Length == 0
                && layout.Platforms.Exists(deck => System.Math.Abs(deck.Height - layout.DeckThickness - blocker.Top) < 1e-4 && deck.Area.Grow(-0.01).Intersects(blocker.Area)));
            Assert.That(casings.Count, Is.EqualTo(3), "her raised roofs' casings");
            foreach (ShipBlocker casing in casings)
            {
                Assert.That(ShipDrawing.Gear(layout, casing, (float)casing.Bottom, (float)casing.Top), Is.False, "a casing painted as gear at " + casing.Area.GetCenter());
            }

            foreach (DeckFurniture.Found found in DeckFurniture.Of(layout))
            {
                Assert.That(casings, Has.No.Member(found.Blocker), "a casing taken for a " + found.Piece + " at " + found.Blocker.Area.GetCenter());
            }
        }

        [TestCase("steamer")]
        [TestCase("trawler")]
        [TestCase("freighter")]
        [TestCase("tug")]
        [TestCase("ferry")]
        [TestCase("titanic")]
        public void EveryPieceOnHerOpenDecksFillsItsBox(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            Dictionary<ShipBlocker, Bounds> drawn = new Dictionary<ShipBlocker, Bounds>();
            foreach (DeckFittings.Placed placed in DeckFittings.Placements(layout))
            {
                Grow(drawn, kit, placed.Blocker, placed.Part, placed.Place);
            }

            List<DeckFurniture.Found> found = DeckFurniture.Of(layout);
            Dictionary<DeckFurniture.Piece, int> counts = new Dictionary<DeckFurniture.Piece, int>();
            foreach (DeckFurniture.Found piece in found)
            {
                counts[piece.Piece] = counts.TryGetValue(piece.Piece, out int count) ? count + 1 : 1;
            }

            Debug.Log(ship + "'s open decks: " + string.Join(", ", counts));
            Assert.That(drawn.Count, Is.EqualTo(found.Count), "a piece with nothing drawn");
            foreach (DeckFurniture.Found piece in found)
            {
                float over = piece.Piece == DeckFurniture.Piece.Bench ? 0.3f : 0f;
                HeldTo(piece.Blocker, drawn[piece.Blocker], over, ship + ": " + piece.Piece + " at " + piece.Blocker.Area.GetCenter());
            }
        }

        [Test]
        public void ABenchTurnsItsBackToWhatStandsBehindIt()
        {
            ShipLayout layout = new ShipLayout { Structure = new SinkingShip.Core.Sinking.ShipStructure() };
            ShipBlocker bench = new ShipBlocker { Shape = ShipBlocker.BlockerShape.Box, Area = new Rect2(0.0, 2.0, 1.8, 0.5), Bottom = 0.0, Top = 0.45 };
            ShipBlocker house = new ShipBlocker { Shape = ShipBlocker.BlockerShape.Box, Area = new Rect2(-2.0, 2.52, 6.0, 3.0), Bottom = 0.0, Top = 2.5 };
            layout.Blockers.AddRange(new[] { bench, house });
            Assert.That(DeckFurniture.PieceOf(layout, bench), Is.EqualTo(DeckFurniture.Piece.Bench));
            Assert.That(DeckFurniture.BackOf(layout, bench), Is.EqualTo(new Vec2(0.0, 1.0)));

            // Standing clear, it turns its back to her centre line.
            layout.Blockers.Remove(house);
            Assert.That(DeckFurniture.BackOf(layout, bench), Is.EqualTo(new Vec2(0.0, -1.0)));
        }
    }
}
