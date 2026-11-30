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
    /// Her baths, her squash court, her rooms of service and her wheelhouse (ServiceFittings),
    /// held to her data: the Titanic's each dressed as the Godot game dresses it, every
    /// wheelhouse its wheel, and nothing under a head's height standing further off a wall than
    /// a wall fitting but the pool in its box, nothing hung lower than a head.
    /// </summary>
    public class ServiceFittingsTests
    {
        private const float Tolerance = 0.02f;

        /// <summary>How far in from a room's edge a fitting may reach under a head's height: a wall's half and a wall fitting.</summary>
        private const float WallFitting = 0.21f;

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
            Assert.That(ServiceFittings.Has(kit), Is.True, "the kit has no service rooms' fittings: make scene");
            return kit!;
        }

        private static Bounds Drawn(ModelKit kit, ServiceFittings.Placed placed)
        {
            Bounds? drawn = null;
            foreach (ModelKit.Piece mesh in kit.Part(placed.Part))
            {
                foreach (Vector3 point in mesh.Points)
                {
                    Vector3 at = placed.Place.MultiplyPoint3x4(point);
                    if (drawn == null)
                    {
                        drawn = new Bounds(at, Vector3.zero);
                    }
                    else
                    {
                        Bounds grown = drawn.Value;
                        grown.Encapsulate(at);
                        drawn = grown;
                    }
                }
            }

            Assert.That(drawn, Is.Not.Null, "no part " + placed.Part);
            return drawn!.Value;
        }

        /// <summary>How many of each part the rooms whose names hold a word have.</summary>
        private static Dictionary<string, int> Count(List<ServiceFittings.Placed> placed, string word)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (ServiceFittings.Placed each in placed)
            {
                if (each.Room.Name.ToLowerInvariant().Contains(word))
                {
                    counts[each.Part] = (counts.TryGetValue(each.Part, out int count) ? count : 0) + 1;
                }
            }

            return counts;
        }

        private static int Of(Dictionary<string, int> counts, string part)
        {
            return counts.TryGetValue(part, out int count) ? count : 0;
        }

        [Test]
        public void TheTitanicsRoomsAreDressedInTheirManners()
        {
            ShipLayout layout = Ship("titanic");
            List<ServiceFittings.Placed> placed = ServiceFittings.Placements(layout, ShipDrawing.Indoors(layout));
            Dictionary<string, int> swimming = Count(placed, "swimming bath");
            Assert.That(Of(swimming, ServiceFittings.PoolWater), Is.EqualTo(1), "the swimming bath's pool");
            Assert.That(Of(swimming, ServiceFittings.PoolSide), Is.EqualTo(4), "its four sides");
            Assert.That(Of(swimming, ServiceFittings.PoolLadder), Is.EqualTo(1), "its steps");
            Assert.That(Of(swimming, ServiceFittings.Course), Is.GreaterThan(0), "its course of tile");
            Dictionary<string, int> turkish = Count(placed, "turkish bath");
            Assert.That(Of(turkish, ServiceFittings.Dado), Is.GreaterThan(0), "the Turkish bath's dado");
            Assert.That(Of(turkish, ServiceFittings.Niche), Is.GreaterThan(0), "its niches");
            Assert.That(Of(Count(placed, "squash court"), ServiceFittings.Line), Is.GreaterThan(6), "the squash court's lines");
            Dictionary<string, int> galley = Count(placed, "galley");
            Assert.That(Of(galley, ServiceFittings.PanRack), Is.GreaterThan(0), "a galley's racks of pans");
            Assert.That(Of(Count(placed, "gymnasium"), ServiceFittings.WallBars), Is.GreaterThan(0), "the gymnasium's wall bars");
            Dictionary<string, int> helm = Count(placed, "wheelhouse");
            Assert.That(Of(helm, ServiceFittings.Wheel), Is.EqualTo(1), "the wheelhouse's wheel");
            Assert.That(Of(helm, ServiceFittings.ChartCase), Is.EqualTo(1), "its chart case");

            HashSet<ShipBlocker> pools = new HashSet<ShipBlocker>();
            ServiceFittings.Drawn(layout, pools);
            Assert.That(pools.Count, Is.EqualTo(1), "her one pool is drawn as its models");
        }

        [Test]
        public void EveryWheelhouseHasItsWheel()
        {
            foreach (string ship in new[] { "steamer", "trawler", "ferry", "tug" })
            {
                ShipLayout layout = Ship(ship);
                List<ServiceFittings.Placed> placed = ServiceFittings.Placements(layout, ShipDrawing.Indoors(layout));
                Assert.That(Of(Count(placed, "wheelhouse"), ServiceFittings.Wheel), Is.EqualTo(1), ship + "'s wheel");
            }
        }

        [TestCase("steamer")]
        [TestCase("small_titanic")]
        [TestCase("titanic")]
        public void NothingUnderAHeadsHeightStandsOutOfAWall(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            int parts = 0;
            foreach (ServiceFittings.Placed placed in ServiceFittings.Placements(layout, ShipDrawing.Indoors(layout)))
            {
                Bounds part = Drawn(kit, placed);
                float head = Axes.Point(0.0, placed.Room.FloorHeight + RoomWalls.Headroom, 0.0).y;
                parts++;
                if (placed.Overhead)
                {
                    Assert.That(part.min.y, Is.GreaterThanOrEqualTo(head - Tolerance), ship + ": " + placed.Part + " hangs under a head's height in " + placed.Room.Name);
                    continue;
                }

                if (placed.Blocker != null)
                {
                    // The pool's: inside its box.
                    Rect2 box = placed.Blocker.Area.Grow(Tolerance);
                    Vec3 low = Axes.ToSim(part.min);
                    Vec3 high = Axes.ToSim(part.max);
                    Assert.That(box.HasPoint(new Vec2(low.X, low.Z)) && box.HasPoint(new Vec2(high.X, high.Z)), Is.True, ship + ": " + placed.Part + " outside its pool");
                    Assert.That(Mathf.Max(part.max.y, part.min.y), Is.LessThanOrEqualTo(Axes.Point(0.0, placed.Blocker.Top, 0.0).y + 0.25f), ship + ": " + placed.Part + " over its pool");
                    continue;
                }

                Rect2 area = placed.Room.Area;
                Bounds room = new Bounds(Axes.Point(area.Position.X, placed.Room.FloorHeight, area.Position.Y), Vector3.zero);
                room.Encapsulate(Axes.Point(area.End.X, placed.Room.FloorHeight + 20.0, area.End.Y));
                room.Expand(new Vector3(-2f * WallFitting, 0f, -2f * WallFitting));
                bool inner = part.min.x > room.min.x || part.max.x < room.max.x || part.min.z > room.min.z || part.max.z < room.max.z;
                float deep = Mathf.Min(part.size.x, part.size.z);
                Assert.That(deep, Is.LessThanOrEqualTo(WallFitting - 0.05f), ship + ": " + placed.Part + " stands " + deep + " out in " + placed.Room.Name);
                Assert.That(inner, Is.True, ship + ": " + placed.Part + " stands out in " + placed.Room.Name + " " + part);
                Assert.That(part.min.y, Is.GreaterThanOrEqualTo(Axes.Point(0.0, placed.Room.FloorHeight, 0.0).y - Tolerance), ship + ": " + placed.Part + " under its floor");
            }

            Assert.That(parts, Is.GreaterThan(0), ship + " has nothing in its rooms of service");
        }
    }
}
