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
    /// A liner's dining saloons, public rooms and landings (PublicFittings), held to her data:
    /// the Titanic's rooms each dressed in the manner the Godot game dresses them, and nothing
    /// under a head's height standing further off a wall than a wall fitting, nothing hung from
    /// a deckhead lower than a head, so nothing stands in a body's way.
    /// </summary>
    public class PublicFittingsTests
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
            Assert.That(PublicFittings.Has(kit), Is.True, "the kit has no public rooms' fittings: make scene");
            return kit!;
        }

        private static Bounds Drawn(ModelKit kit, PublicFittings.Placed placed)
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
        private static Dictionary<string, int> Count(List<PublicFittings.Placed> placed, string word)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (PublicFittings.Placed each in placed)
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
            List<PublicFittings.Placed> placed = PublicFittings.Placements(layout, ShipDrawing.Indoors(layout));

            Dictionary<string, int> saloon = Count(placed, "first-class dining saloon");
            Assert.That(Of(saloon, PublicFittings.Shaft), Is.GreaterThan(10), "the first-class saloon's pilasters");
            Assert.That(Of(saloon, PublicFittings.Capital), Is.EqualTo(Of(saloon, PublicFittings.Shaft)), "a capital on each of its pilasters");
            Assert.That(Of(saloon, PublicFittings.Sconce), Is.GreaterThan(4), "its sconces");
            Assert.That(Of(saloon, PublicFittings.Chandelier), Is.GreaterThan(0), "its chandeliers");

            Dictionary<string, int> second = Count(placed, "second-class dining saloon");
            Assert.That(Of(second, PublicFittings.Shaft), Is.GreaterThan(0), "the second-class saloon's pilasters");
            Assert.That(Of(second, PublicFittings.Capital), Is.EqualTo(0), "a plain saloon's pilasters have no capitals");

            Dictionary<string, int> lounge = Count(placed, "first-class lounge");
            Assert.That(Of(lounge, PublicFittings.Mirror), Is.GreaterThan(0), "the lounge's mirrors");
            Assert.That(Of(lounge, PublicFittings.Chandelier), Is.GreaterThan(0), "the lounge's chandeliers");

            Dictionary<string, int> smoking = Count(placed, "first-class smoking room");
            Assert.That(Of(smoking, PublicFittings.Shaft), Is.GreaterThan(0), "the smoking room's pilasters");
            Assert.That(Of(smoking, CabinFittings.Picture), Is.GreaterThan(0), "the smoking room's pictures");

            Dictionary<string, int> reading = Count(placed, "reading and writing room");
            Assert.That(Of(reading, PublicFittings.Bookcase), Is.GreaterThan(0), "the reading room's bookcases");

            Dictionary<string, int> landings = Count(placed, "grand staircase");
            Assert.That(Of(landings, PublicFittings.ClockPanel), Is.GreaterThan(0), "a landing's carved clock panel");
            Assert.That(Of(landings, PublicFittings.Chandelier), Is.GreaterThan(0), "a landing's chandeliers");
            Assert.That(Of(Count(placed, "grand staircase, boat deck"), PublicFittings.Dome), Is.EqualTo(1), "the boat deck landing's dome");

            Assert.That(Of(Count(placed, "third-class general room"), PublicFittings.Notices), Is.GreaterThan(0), "third class's notice board");
        }

        [TestCase("steamer")]
        [TestCase("small_titanic")]
        [TestCase("titanic")]
        public void NothingUnderAHeadsHeightStandsOutOfAWall(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            int parts = 0;
            foreach (PublicFittings.Placed placed in PublicFittings.Placements(layout, ShipDrawing.Indoors(layout)))
            {
                Bounds part = Drawn(kit, placed);
                float head = Axes.Point(0.0, placed.Room.FloorHeight + RoomWalls.Headroom, 0.0).y;
                parts++;
                if (placed.Overhead)
                {
                    Assert.That(part.min.y, Is.GreaterThanOrEqualTo(head - Tolerance), ship + ": " + placed.Part + " hangs under a head's height in " + placed.Room.Name);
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

            if (ship != "steamer")
            {
                Assert.That(parts, Is.GreaterThan(0), ship + " has nothing in its public rooms");
            }
        }

        [Test]
        public void ARoomsNameSaysItsStyle()
        {
            Assert.That(PublicFittings.StyleOf(new ShipRoom { Name = "third-class smoking room" }), Is.EqualTo(PublicFittings.Style.Third));
            Assert.That(PublicFittings.StyleOf(new ShipRoom { Name = "grand staircase, A deck" }), Is.EqualTo(PublicFittings.Style.Landing));
            Assert.That(PublicFittings.StyleOf(new ShipRoom { Name = "first-class entrance, B deck" }), Is.EqualTo(PublicFittings.Style.Entrance));
            Assert.That(PublicFittings.StyleOf(new ShipRoom { Name = "verandah café and palm court" }), Is.EqualTo(PublicFittings.Style.Cafe));
            Assert.That(PublicFittings.StyleOf(new ShipRoom { Name = "second-class library" }), Is.EqualTo(PublicFittings.Style.Reading));
        }
    }
}
