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
    /// Her holds, lower spaces and a ferry's vehicle deck (HoldFittings, LowerFittings,
    /// VehicleFittings), held to her data: what dresses a box stands inside it, on its foot and
    /// up to its top; what dresses a side stands on it no deeper than a wall fitting under a
    /// head's height; a lane's paint lies on the deck clear of its stairs; and each ship has
    /// what it should.
    /// </summary>
    public class HoldsTests
    {
        private const float Tolerance = 0.02f;

        /// <summary>How far off its wall a fitting may stand under a head's height (FurnishingCheck.TOLERANCE).</summary>
        private const float WallFitting = 0.12f;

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
            Assert.That(HoldFittings.Has(kit) && LowerFittings.Has(kit) && VehicleFittings.Has(kit), Is.True, "the kit has no holds: make scene");
            return kit!;
        }

        private static Bounds Drawn(ModelKit kit, string part, Matrix4x4 place)
        {
            Bounds? drawn = null;
            foreach (ModelKit.Piece mesh in kit.Part(part))
            {
                foreach (Vector3 point in mesh.Points)
                {
                    Vector3 at = place.MultiplyPoint3x4(point);
                    Bounds grown = drawn ?? new Bounds(at, Vector3.zero);
                    grown.Encapsulate(at);
                    drawn = grown;
                }
            }

            Assert.That(drawn, Is.Not.Null, "no part " + part);
            return drawn!.Value;
        }

        [TestCase("steamer", 1, 1, 2)]
        [TestCase("trawler", 0, 1, 0)]
        public void ALowerSpacesBoxIsDrawnInsideIt(string ship, int shafts, int steering, int bins)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            Dictionary<RoomKind, int> counts = new Dictionary<RoomKind, int>();
            foreach ((ShipRoom _, RoomKind kind, ShipBlocker _) in LowerFittings.Boxes(layout))
            {
                counts[kind] = (counts.TryGetValue(kind, out int count) ? count : 0) + 1;
            }

            Assert.That(counts.TryGetValue(RoomKind.Shaft, out int s) ? s : 0, Is.EqualTo(shafts));
            Assert.That(counts.TryGetValue(RoomKind.Steering, out int t) ? t : 0, Is.EqualTo(steering));
            Assert.That(counts.TryGetValue(RoomKind.Locker, out int l) ? l : 0, Is.EqualTo(bins));
            Dictionary<ShipBlocker, Bounds> all = new Dictionary<ShipBlocker, Bounds>();
            foreach (LowerFittings.Placed placed in LowerFittings.Placements(layout))
            {
                Bounds part = Drawn(kit, placed.Part, placed.Place);
                Bounds box = new Bounds(Axes.Point(placed.Blocker.Area.Position.X, placed.Blocker.Bottom, placed.Blocker.Area.Position.Y), Vector3.zero);
                box.Encapsulate(Axes.Point(placed.Blocker.Area.End.X, placed.Blocker.Top, placed.Blocker.Area.End.Y));
                box.Expand(Tolerance * 2f);
                Assert.That(box.Contains(part.min) && box.Contains(part.max), Is.True, ship + ": " + placed.Part + " " + part + " outside " + box);
                if (all.TryGetValue(placed.Blocker, out Bounds grown))
                {
                    grown.Encapsulate(part);
                    all[placed.Blocker] = grown;
                }
                else
                {
                    all[placed.Blocker] = part;
                }
            }

            foreach (KeyValuePair<ShipBlocker, Bounds> each in all)
            {
                Assert.That(each.Value.min.y, Is.EqualTo((float)each.Key.Bottom).Within(Tolerance), ship + ": not on its box's foot");
                Assert.That(each.Value.max.y, Is.EqualTo((float)each.Key.Top).Within(Tolerance * 3f), ship + ": not up to its box's top");
            }
        }

        [TestCase("steamer")]
        [TestCase("titanic")]
        public void AHoldsSidesAreFramedFlatOnThemUnderAHeadsHeight(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            int frames = 0;
            foreach (HoldFittings.Placed placed in HoldFittings.Placements(layout))
            {
                frames += placed.Part == HoldFittings.Frame ? 1 : 0;

                // Under a body's shoulders, every point within a wall fitting of its wall (the part's way out of it is its -Y, the mesh's -z).
                float shoulders = (float)(placed.Room.FloorHeight + RoomSides.Headroom - 0.15);
                foreach (ModelKit.Piece mesh in kit.Part(placed.Part))
                {
                    foreach (Vector3 point in mesh.Points)
                    {
                        if (placed.Place.MultiplyPoint3x4(point).y < shoulders)
                        {
                            Assert.That(-point.z, Is.LessThanOrEqualTo(WallFitting + Tolerance), ship + ": " + placed.Part + " stands out of its wall in " + placed.Room.Name);
                        }
                    }
                }
            }

            Assert.That(frames, Is.GreaterThan(0), ship + " has no hold framed");
        }

        [Test]
        public void TheFerrysCarDeckIsLanedAndPostedClearOfItsStairs()
        {
            Kit();
            ShipLayout layout = Ship("ferry");
            ShipRoom deck = layout.Rooms.Find(room => room.Name == "car deck");
            List<Rect2> stairs = VehicleFittings.StairsOf(layout, deck);
            int lines = 0;
            int notices = 0;
            foreach (VehicleFittings.Placed placed in VehicleFittings.Placements(layout))
            {
                if (placed.Part == VehicleFittings.Line)
                {
                    lines++;
                    Vector3 at = placed.Place.GetColumn(3);
                    Assert.That(at.y, Is.EqualTo((float)deck.FloorHeight).Within(0.001f));
                    Vec3 sim = Axes.ToSim(at);
                    foreach (Rect2 stair in stairs)
                    {
                        Assert.That(stair.HasPoint(new Vec2(sim.X, sim.Z)), Is.False, "a lane's paint runs over a stair");
                    }
                }

                notices += placed.Part == VehicleFittings.NoSmoking || placed.Part == VehicleFittings.AtSea ? 1 : 0;
            }

            Assert.That(lines, Is.GreaterThan(5));
            Assert.That(notices, Is.GreaterThanOrEqualTo(3));
        }
    }
}
