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
    /// The walls of the rooms people sleep in (CabinFittings, RoomWalls), held to her data: the
    /// steamer's cabins and deckhouse cabins dressed as the Godot game dresses them, the
    /// Titanic's staterooms with their upper berths in their boxes, and nothing under a head's
    /// height standing further off a wall than a wall fitting, so nothing stands in a body's way.
    /// </summary>
    public class CabinFittingsTests
    {
        private const float Tolerance = 0.02f;

        /// <summary>How far in from a room's edge a fitting may reach under a head's height: a wall's half and a wall fitting (FurnishingCheck.TOLERANCE).</summary>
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
            Assert.That(CabinFittings.Has(kit), Is.True, "the kit has no cabins' fittings: make scene");
            return kit!;
        }

        private static Bounds Drawn(ModelKit kit, CabinFittings.Placed placed)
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

        private static Dictionary<string, int> Count(List<CabinFittings.Placed> placed, string room)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (CabinFittings.Placed each in placed)
            {
                if (each.Room.Name == room)
                {
                    counts[each.Part] = (counts.TryGetValue(each.Part, out int count) ? count : 0) + 1;
                }
            }

            return counts;
        }

        [Test]
        public void TheSteamersCabinsAreDressedAsTheGodotGameDressesThem()
        {
            ShipLayout layout = Ship("steamer");
            RoomWalls walls = new RoomWalls(layout);
            RoomKind[] kinds = walls.Kinds;
            List<CabinFittings.Placed> placed = CabinFittings.Placements(layout, ShipDrawing.Indoors(layout));
            int washed = 0;
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                string name = layout.Rooms[index].Name;
                if (name.StartsWith("deckhouse cabin"))
                {
                    Assert.That(kinds[index], Is.EqualTo(RoomKind.Cuddy), name);
                    Dictionary<string, int> counts = Count(placed, name);
                    Assert.That(counts.ContainsKey(CabinFittings.Folded), Is.True, name + " has no folded berth");
                    washed += counts.ContainsKey(CabinFittings.Washstand) ? 1 : 0;
                }
                else if (name.EndsWith(" cabin"))
                {
                    Assert.That(kinds[index], Is.EqualTo(RoomKind.Steerage), name);
                    Dictionary<string, int> counts = Count(placed, name);
                    Assert.That(counts.TryGetValue(FurnitureFittings.Berth, out int berths) ? berths : 0, Is.EqualTo(1), name + ": its slung berth");
                    Assert.That(counts.TryGetValue(CabinFittings.Chain, out int chains) ? chains : 0, Is.EqualTo(2), name + ": its berth's chains");
                    Assert.That(counts.ContainsKey(CabinFittings.Washstand), Is.True, name + " has no washstand");
                    Assert.That(counts.ContainsKey(CabinFittings.Locker), Is.True, name + " has no locker");
                }
            }

            // The two inner deckhouse cabins have the room for a washstand across from their berths; the two outer ones' windows leave none.
            Assert.That(washed, Is.EqualTo(2));
        }

        [TestCase("steamer")]
        [TestCase("freighter")]
        [TestCase("ferry")]
        [TestCase("titanic")]
        public void NothingUnderAHeadsHeightStandsOutOfAWall(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            int parts = 0;
            foreach (CabinFittings.Placed placed in CabinFittings.Placements(layout, ShipDrawing.Indoors(layout)))
            {
                Bounds part = Drawn(kit, placed);
                // Slung under a low deckhead a berth hangs lower than a head's height, never under LowestSlung (the Rust game's ADR 0149).
                float head = Axes.Point(0.0, placed.Room.FloorHeight + CabinFittings.LowestSlung, 0.0).y;
                if (placed.Overhead)
                {
                    Assert.That(part.min.y, Is.GreaterThanOrEqualTo(head - Tolerance), ship + ": " + placed.Part + " hangs under a body's height in " + placed.Room.Name);
                    continue;
                }

                parts++;
                if (placed.Blocker != null)
                {
                    // An upper berth, or its post under its box's outer corner: over the box's plan.
                    Rect2 box = placed.Blocker.Area.Grow(Tolerance);
                    Vec3 middle = Axes.ToSim(part.center);
                    Assert.That(box.HasPoint(new Vec2(middle.X, middle.Z)), Is.True, ship + ": " + placed.Part + " outside its berth's box in " + placed.Room.Name);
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

            Assert.That(parts, Is.GreaterThan(0), ship + " has nothing on its cabins' walls");
        }

        [Test]
        public void HerUpperBerthsStandInTheirBoxes()
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship("titanic");
            HashSet<ShipBlocker> uppers = new HashSet<ShipBlocker>();
            CabinFittings.Drawn(layout, uppers);
            Assert.That(uppers.Count, Is.GreaterThan(600));
            int berths = 0;
            int washstands = 0;
            int folded = 0;
            foreach (CabinFittings.Placed placed in CabinFittings.Placements(layout, ShipDrawing.Indoors(layout)))
            {
                washstands += placed.Part == CabinFittings.Washstand ? 1 : 0;
                folded += placed.Part == CabinFittings.Folded ? 1 : 0;
                if (placed.Part != FurnitureFittings.Berth || placed.Blocker == null)
                {
                    continue;
                }

                berths++;
                Assert.That(uppers.Contains(placed.Blocker), Is.True);
                Bounds part = Drawn(kit, placed);
                Bounds box = new Bounds(Axes.Point(placed.Blocker.Area.Position.X, placed.Blocker.Bottom, placed.Blocker.Area.Position.Y), Vector3.zero);
                box.Encapsulate(Axes.Point(placed.Blocker.Area.End.X, placed.Blocker.Top, placed.Blocker.Area.End.Y));
                Assert.That(Vector3.Distance(part.min, box.min), Is.LessThan(0.03f));
                Assert.That(Vector3.Distance(part.max, box.max), Is.LessThan(0.03f));
            }

            Assert.That(berths, Is.EqualTo(uppers.Count));
            Assert.That(washstands, Is.GreaterThan(500));
            Assert.That(folded, Is.GreaterThan(0));
        }

        [Test]
        public void ABerthsNameCountsItsBerths()
        {
            Assert.That(CabinFittings.BerthsNamed(new ShipRoom { Name = "three-berth first-class stateroom, c deck" }), Is.EqualTo(3));
            Assert.That(CabinFittings.BerthsNamed(new ShipRoom { Name = "single-berth first-class stateroom" }), Is.EqualTo(1));
            Assert.That(CabinFittings.BerthsNamed(new ShipRoom { Name = "first-class stateroom" }), Is.EqualTo(0));
            Assert.That(CabinFittings.IsStateroom(new ShipRoom { Name = "four-berth third-class room, f deck" }), Is.True);
        }

        /// <summary>
        /// The Titanic's cabins berthed (the Rust game's ADR 0149): a cabin with no berth on its
        /// floor, over it or folded, in any piece of it, is given berths slung over heads, cut short
        /// to fit its walls where need be but never under ShortBerth, and never lower than
        /// LowestSlung over its floor; most of her sleeping rooms have a berth.
        /// </summary>
        [Test]
        public void HerCabinsWithNoFloorForABerthHaveBerthsSlung()
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship("titanic");
            RoomWalls walls = new RoomWalls(layout);
            RoomKind[] kinds = walls.Kinds;
            int slung = 0;
            int cut = 0;
            HashSet<ShipRoom> berthed = new HashSet<ShipRoom>();
            foreach (CabinFittings.Placed placed in CabinFittings.Placements(layout, ShipDrawing.Indoors(layout)))
            {
                if (placed.Part == FurnitureFittings.Berth || placed.Part == CabinFittings.Folded)
                {
                    berthed.Add(placed.Room);
                }

                if (placed.Part != FurnitureFittings.Berth || !placed.Overhead)
                {
                    continue;
                }

                slung++;
                Bounds part = Drawn(kit, placed);
                float length = Mathf.Max(part.size.x, part.size.z);
                cut += length < CabinFittings.BerthLength - Tolerance ? 1 : 0;
                Assert.That(length, Is.GreaterThanOrEqualTo((float)CabinFittings.ShortBerth - Tolerance), placed.Room.Name + ": a berth cut too short");
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                foreach (ShipRoom room in layout.Rooms)
                {
                    if ((blocker.Name == FurnitureFittings.Berth || CabinFittings.IsBerth(blocker)) && System.Math.Abs(room.FloorHeight - blocker.Bottom) < 0.01
                        && room.Area.HasPoint(blocker.Area.GetCenter()))
                    {
                        berthed.Add(room);
                    }
                }
            }

            int cabins = 0;
            int bare = 0;
            foreach (List<int> whole in walls.WholeRooms())
            {
                if (kinds[whole[0]] != RoomKind.Cabin)
                {
                    continue;
                }

                cabins++;
                bare += whole.Exists(cell => berthed.Contains(layout.Rooms[cell])) ? 0 : 1;
            }

            Debug.Log("titanic: " + slung + " berths slung, " + cut + " cut short; " + bare + " of " + cabins + " cabins with no berth");
            Assert.That(slung, Is.GreaterThan(0));
            Assert.That(cut, Is.GreaterThan(0), "some cut short to fit");
            Assert.That(bare, Is.LessThan(cabins / 4), "most of her cabins have a berth");
        }
    }
}
