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
    /// Her passages and corridors (CorridorFittings), held to her data: a handrail along their
    /// long walls at a hand's height, flat on the wall; nothing under a head's height standing
    /// further off a wall than a wall fitting; a sign over each doorway out of one, on its
    /// head, naming the room beyond, its letters on its plate and baked for every one.
    /// </summary>
    public class CorridorFittingsTests
    {
        private const float Tolerance = 0.02f;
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
            Assert.That(CorridorFittings.Has(kit), Is.True, "the kit has no corridors' fittings: make scene");
            Assert.That(kit!.Letters, Is.Not.Null, "the kit has no letters: make scene");
            return kit;
        }

        private static Bounds Drawn(ModelKit kit, CorridorFittings.Placed placed)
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

        [TestCase("steamer")]
        [TestCase("small_titanic")]
        [TestCase("titanic")]
        public void NothingUnderAHeadsHeightStandsOutOfAWall(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            int rails = 0;
            foreach (CorridorFittings.Placed placed in CorridorFittings.Placements(new RoomWalls(layout)))
            {
                Bounds part = Drawn(kit, placed);
                if (placed.Overhead)
                {
                    Assert.That(part.min.y, Is.GreaterThanOrEqualTo(Axes.Point(0.0, placed.Room.FloorHeight + RoomWalls.Headroom, 0.0).y - Tolerance));
                    continue;
                }

                rails += placed.Part == CorridorFittings.Rail ? 1 : 0;
                Rect2 area = placed.Room.Area;
                Bounds room = new Bounds(Axes.Point(area.Position.X, placed.Room.FloorHeight, area.Position.Y), Vector3.zero);
                room.Encapsulate(Axes.Point(area.End.X, placed.Room.FloorHeight + 20.0, area.End.Y));
                room.Expand(new Vector3(-2f * WallFitting, 0f, -2f * WallFitting));
                bool inner = part.min.x > room.min.x && part.max.x < room.max.x && part.min.z > room.min.z && part.max.z < room.max.z;
                Assert.That(inner, Is.False, ship + ": " + placed.Part + " stands out in " + placed.Room.Name + " " + part);
                Assert.That(Mathf.Min(part.size.x, part.size.z), Is.LessThan(WallFitting - 0.05f), ship + ": " + placed.Part + " deep in " + placed.Room.Name);
            }

            Assert.That(rails, Is.GreaterThan(0), ship + " has no handrails");
        }

        /// <summary>
        /// The fire buckets over a passage's door hang their shelf at a head's height, as a public
        /// room's do (PublicFittings.BucketsFoot), and stand under the deckhead: set 0.8 m higher,
        /// the Titanic's E deck passage's stood up through the D deck reception room's carpet
        /// over it, a rack in the middle of the lounge (#282).
        /// </summary>
        [TestCase("small_titanic")]
        [TestCase("titanic")]
        public void APassagesFireBucketsHangUnderItsDeckhead(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            RoomWalls walls = new RoomWalls(layout);
            int buckets = 0;
            foreach (CorridorFittings.Placed placed in CorridorFittings.Placements(walls))
            {
                if (placed.Part != MachineryFittings.Buckets)
                {
                    continue;
                }

                buckets++;
                Bounds part = Drawn(kit, placed);
                Vector3 at = placed.Place.GetColumn(3);
                double ceiling = walls.Ceiling(placed.Room, at.z, at.x) - ShipDrawing.DeckThickness;
                Assert.That(part.max.y, Is.LessThanOrEqualTo((float)ceiling + Tolerance), ship + ": the buckets in " + placed.Room.Name + " reach " + part.max.y + " over its deckhead at " + ceiling);
                Assert.That(part.min.y, Is.LessThan((float)(placed.Room.FloorHeight + RoomWalls.Headroom) + Tolerance), ship + ": the buckets in " + placed.Room.Name + " hang over a head's height");
            }

            Assert.That(buckets, Is.GreaterThan(0), ship + " has no fire buckets in a passage");
        }

        [Test]
        public void ARailRunsAHandsHeightOverTheFloorAndUpItsStair()
        {
            ShipLayout layout = Ship("titanic");
            RoomWalls walls = new RoomWalls(layout);
            int climbing = 0;
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                if (walls.Kinds[index] != RoomKind.Passage)
                {
                    continue;
                }

                foreach (RoomWalls.Wall wall in walls.Of(layout.Rooms[index]))
                {
                    if (wall.Length < 0.5)
                    {
                        continue;
                    }

                    List<double> stops = CorridorFittings.Stops(walls, wall);
                    Assert.That(stops[0], Is.EqualTo(wall.From + CorridorFittings.RailEnds).Within(1e-9));
                    foreach (double along in stops)
                    {
                        double height = CorridorFittings.Height(walls, wall, along).Y - wall.Floor;
                        Assert.That(height, Is.GreaterThanOrEqualTo(CorridorFittings.RailHeight - 1e-9));
                        climbing += height > CorridorFittings.RailHeight + 0.3 ? 1 : 0;
                    }
                }
            }

            Assert.That(climbing, Is.GreaterThan(0), "no rail climbs a stair");
        }

        [Test]
        public void ASignNamesTheRoomBeyondItsDoorwayOnItsHead()
        {
            ModelKit kit = Kit();
            SignFont font = kit.Letters!;
            Assert.That(font.Glyph('A', out _, out _, out float advance), Is.True);
            Assert.That(advance, Is.GreaterThan(0.3f));
            foreach (char letter in "éèàçñÉáíóú")
            {
                Assert.That(font.Glyph(letter, out _, out _, out _), Is.True, "no " + letter);
            }

            ShipLayout layout = Ship("titanic");
            RoomWalls walls = new RoomWalls(layout);
            List<CorridorFittings.Sign> signs = CorridorFittings.Signs(walls, font, words => words);
            Assert.That(signs.Count, Is.GreaterThan(500));
            HashSet<string> names = new HashSet<string>();
            foreach (ShipRoom room in layout.Rooms)
            {
                names.Add(room.Name);
            }

            foreach (CorridorFittings.Sign sign in signs)
            {
                Assert.That(sign.Centre.Y - sign.Room.FloorHeight, Is.GreaterThan(RoomWalls.Headroom));
                Assert.That(sign.Em, Is.GreaterThanOrEqualTo(CorridorFittings.LeastEm - 1e-9));

                // Over its doorway's frame and no wider than it, so the frame cuts none of its letters (#233).
                Assert.That(sign.Wide, Is.LessThanOrEqualTo(sign.Opening + (2.0 * CorridorFittings.FrameSide) + 1e-9), sign.Words);
                Assert.That(
                    sign.Centre.Y - (CorridorFittings.PlateHigh * 0.5), Is.GreaterThanOrEqualTo(sign.Head + CorridorFittings.FrameHead - 1e-9), sign.Words);
                bool named = names.Contains(sign.Words);
                foreach (string name in names)
                {
                    named = named || name.StartsWith(sign.Words + ", ") || name.StartsWith(sign.Words + " ");
                }

                Assert.That(named, Is.True, "a sign names no room: " + sign.Words);
            }
        }
    }
}
