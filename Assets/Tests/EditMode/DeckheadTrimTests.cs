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
    /// What trims a room under its deckhead and along its walls: the beams across it
    /// (DeckheadBeams), the cornice at its deckhead (Cornices), and the rail along its dado —
    /// on her shell too, where her shell is the room's wall (MeshBuilder.DadoRail).
    /// </summary>
    public sealed class DeckheadTrimTests
    {
        private static string DataRoot => Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data");

        private static ShipLayout Ship(string name)
        {
            ShipLayout? layout = new Fleet(DataRoot).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static int Room(ShipLayout layout, string name)
        {
            int found = layout.Rooms.FindIndex(room => room.Name == name);
            Assert.That(found, Is.Not.EqualTo(-1), "no room " + name);
            return found;
        }

        [TestCase("steamer")]
        [TestCase("titanic")]
        public void NoBeamHangsWhereABodyStands(string ship)
        {
            ShipLayout layout = Ship(ship);
            double body = BrawlRules.LoadDefault(DataRoot).BodyHeight;
            List<DeckheadBeams.Beam> beams = DeckheadBeams.Of(layout, new RoomLining(layout), new CellMap(layout.Structure!));
            Assert.That(beams, Is.Not.Empty);
            foreach (DeckheadBeams.Beam beam in beams)
            {
                double underfoot = DeckheadBeams.Underfoot(layout, beam.Area, beam.Bottom);
                Assert.That(beam.Bottom - underfoot, Is.GreaterThanOrEqualTo(body + 0.1), "a beam in " + layout.Rooms[beam.Room].Name + " over a head");
                Assert.That(beam.Top - beam.Bottom, Is.EqualTo(DeckheadBeams.Depth).Within(1e-9));
                Assert.That(layout.Rooms[beam.Room].Area.Grow(1e-6).Encloses(beam.Area), Is.True, "within its room");
            }
        }

        [Test]
        public void EachRoomBeamsItsDeckheadAsItsKindIsMade()
        {
            ShipLayout layout = Ship("titanic");
            RoomLining linings = new RoomLining(layout);
            List<DeckheadBeams.Beam> beams = DeckheadBeams.Of(layout, linings, new CellMap(layout.Structure!));
            Dictionary<RoomKind, HashSet<DeckheadBeams.Make>> made = new Dictionary<RoomKind, HashSet<DeckheadBeams.Make>>();
            HashSet<string> named = new HashSet<string>();
            foreach (DeckheadBeams.Beam beam in beams)
            {
                RoomKind kind = linings.Kinds[beam.Room];
                if (!made.TryGetValue(kind, out HashSet<DeckheadBeams.Make>? makes))
                {
                    made[kind] = makes = new HashSet<DeckheadBeams.Make>();
                }

                makes.Add(beam.Make);
                named.Add(layout.Rooms[beam.Room].Name);
                if (kind == RoomKind.Hold)
                {
                    // A hold's beams stand at its frames.
                    ShipRoom hold = layout.Rooms[beam.Room];
                    double frames = (beam.Area.GetCenter().X - hold.Area.Position.X - (HoldFittings.FrameSpacing * 0.5)) / HoldFittings.FrameSpacing;
                    Assert.That(frames, Is.EqualTo(System.Math.Round(frames)).Within(1e-4), "on a frame of " + hold.Name);
                }
            }

            Assert.That(made[RoomKind.Public], Is.EquivalentTo(new[] { DeckheadBeams.Make.Cased }), "boxed in a fine room");
            Assert.That(made[RoomKind.Dining], Is.EquivalentTo(new[] { DeckheadBeams.Make.Cased }));
            Assert.That(made[RoomKind.Boiler], Is.EquivalentTo(new[] { DeckheadBeams.Make.Steel }));
            Assert.That(made[RoomKind.Berths], Is.EquivalentTo(new[] { DeckheadBeams.Make.Steel }), "bare steel over her crew");
            Assert.That(made[RoomKind.Hold], Is.EquivalentTo(new[] { DeckheadBeams.Make.Timber }));
            Assert.That(made.ContainsKey(RoomKind.Squash), Is.False, "a court's ceiling is plaster");
            Assert.That(named, Does.Contain("first-class smoking room"));
            Assert.That(named, Does.Contain("firemen's quarters"));
        }

        [Test]
        public void ACorniceRunsAlongAFineRoomsWallsAtItsDeckhead()
        {
            ShipLayout layout = Ship("titanic");
            RoomLining linings = new RoomLining(layout);
            CellMap cells = new CellMap(layout.Structure!);
            List<Cornices.Run> runs = Cornices.Of(layout, linings, cells, ShipDrawing.Indoors(layout));
            int smoking = Room(layout, "first-class smoking room");
            int found = 0;
            foreach (Cornices.Run run in runs)
            {
                ShipRoom room = layout.Rooms[run.Room];
                Assert.That(Cornices.Has(linings.Kinds[run.Room]), Is.True, room.Name);
                Assert.That(run.From.Y, Is.EqualTo(run.To.Y), "level");
                Assert.That(run.From.Y - room.FloorHeight, Is.GreaterThan(RoomSides.Headroom), "over a head");
                ShipPlatform? over = DeckheadBeams.Over(layout, new Vec2(run.From.X, run.From.Z) + (run.Inward * 0.05), room.FloorHeight);
                Assert.That(over, Is.Not.Null);
                Assert.That(run.From.Y, Is.EqualTo(over!.Height - ShipDrawing.DeckThickness).Within(1e-6), "at the deckhead's underside");
                found += run.Room == smoking ? 1 : 0;
            }

            Assert.That(found, Is.GreaterThan(0), "round the smoking room");
        }

        /// <summary>A face of a curved skin the dado crosses is cut along it, its pieces coated under it or over it, and carries the rail.</summary>
        [Test]
        public void ACurvedWallIsCutAtItsDadoAndRailed()
        {
            const int Under = 1;
            const int Over = 2;
            const int Rail = 3;
            MeshBuilder mesh = new MeshBuilder(4)
            {
                Indoors = point => true,
                Dado = point => 1f,
                DadoRail = (point, paint) => Rail,
                Coat = (point, normal, paint, top) => paint == Rail ? Rail : top <= 1.005f ? Under : Over,
            };
            Vector3 a = new Vector3(0f, 0f, 0f);
            Vector3 b = new Vector3(2f, 0.2f, 0.1f);
            Vector3 c = new Vector3(1f, 2f, 0.2f);
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            mesh.Curved(0, a, b, c, normal, normal, normal, Vector2.zero, Vector2.right, Vector2.up);
            Mesh made = mesh.ToMesh("cut");
            Vector3[] points = made.vertices;
            foreach (int corner in made.GetTriangles(Under))
            {
                Assert.That(points[corner].y, Is.LessThanOrEqualTo(1.0001f));
            }

            foreach (int corner in made.GetTriangles(Over))
            {
                Assert.That(points[corner].y, Is.GreaterThanOrEqualTo(0.9999f));
            }

            Assert.That(made.GetTriangles(Under), Is.Not.Empty);
            Assert.That(made.GetTriangles(Over), Is.Not.Empty);
            Assert.That(made.GetTriangles(Rail), Is.Not.Empty, "the rail along the cut");
            foreach (int corner in made.GetTriangles(Rail))
            {
                Assert.That(Mathf.Abs(points[corner].y - 1f), Is.LessThan(0.03f), "on the dado's line");
            }
        }

        /// <summary>Her shell, where it is a lined room's wall, carries the dado and its rail as a wall of the room does.</summary>
        [Test]
        public void HerShellIsPanelledToTheDadoWhereItIsARoomsWall()
        {
            ShipLayout layout = Ship("steamer");
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, indoor, new MeshBuilder(1));
            Mesh inside = indoor.ToMesh("drawn");
            Vector3[] points = inside.vertices;
            Vector3[] normals = inside.normals;
            RoomLining linings = new RoomLining(layout);
            int shell = 0;
            int railed = 0;
            int[] dado = inside.GetTriangles((int)ShipPaint.Panelling);
            for (int at = 0; at < dado.Length; at += 3)
            {
                // Her shell's corners each have their own normal, leaning off her axes.
                Vector3 n = normals[dado[at]];
                bool curved = Mathf.Abs(n.x) > 0.05f && Mathf.Abs(n.x) < 0.999f && Mathf.Abs(n.y) < 0.5f;
                if (!curved)
                {
                    continue;
                }

                Vector3 middle = (points[dado[at]] + points[dado[at + 1]] + points[dado[at + 2]]) / 3f;
                int room = linings.RoomAt(Axes.ToSim(middle + (n * MeshBuilder.Probe)));
                if (room == -1)
                {
                    continue;
                }

                float line = (float)(layout.Rooms[room].FloorHeight + RoomLining.DadoHeight);
                float top = Mathf.Max(points[dado[at]].y, Mathf.Max(points[dado[at + 1]].y, points[dado[at + 2]].y));
                Assert.That(top, Is.LessThanOrEqualTo(line + 0.03f), "panelled no higher than its rail");
                shell++;
                railed += top > line + 0.005f ? 1 : 0;
            }

            Assert.That(shell, Is.GreaterThan(0), "her shell panelled to the dado in a cabin against it");
            Assert.That(railed, Is.GreaterThan(0), "and railed along it");
        }

        /// <summary>A straight wall of a room with a dado carries a rail along its cut, and a counter's side the cut crosses does not.</summary>
        [Test]
        public void AWallCarriesItsRailAndACounterNone()
        {
            const int Rail = 3;
            MeshBuilder mesh = new MeshBuilder(4)
            {
                Indoors = point => true,
                Dado = point => 0.95f,
                DadoRail = (point, paint) => Rail,
            };
            mesh.Quad(0, new Vector3(0f, 0f, 0f), new Vector3(3f, 0f, 0f), new Vector3(3f, 2.4f, 0f), new Vector3(0f, 2.4f, 0f), Vector3.back);
            int wall = mesh.ToMesh("wall").GetTriangles(Rail).Length;
            Assert.That(wall, Is.GreaterThan(0), "a wall's rail");

            MeshBuilder counter = new MeshBuilder(4)
            {
                Indoors = point => true,
                Dado = point => 0.95f,
                DadoRail = (point, paint) => Rail,
            };
            counter.Quad(0, new Vector3(0f, 0f, 0f), new Vector3(3f, 0f, 0f), new Vector3(3f, 1.1f, 0f), new Vector3(0f, 1.1f, 0f), Vector3.back);
            Assert.That(counter.ToMesh("counter").GetTriangles(Rail), Is.Empty, "no rail on a counter's side");
        }
    }
}
