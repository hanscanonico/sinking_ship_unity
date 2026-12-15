using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Faces, Pieces.Cut and RoomIndex held to what the Godot game's answer (FacesGoldens,
    /// printed by tools/godot_goldens/faces.gd, the game's extension off), on the steamer and
    /// the freighter. Her solids are held as Godot's AABBs hold them (Faces.Solid), so every
    /// frame's layout is Godot's to the last bit — a digest of its blockers — and at seeded
    /// points of each frame the floor under a point, where it lands, its ceiling and its
    /// landing's height are too; what holds a body back there is counted the same, its normal
    /// and depth, which Godot works in 32-bit vectors, held within Near. The frame a match
    /// stands in with her turned square onto each of her axes, and a pose framed there, are
    /// exact: such a turn a 32-bit float holds. Her layout cut in two at 1.25 m is Godot's
    /// to the last bit, each half's parts and the railings of hers they are by a digest; and
    /// the room at seeded points of her is the same, by RoomIndex and by her layout.
    /// </summary>
    [Reference]
    public class FacesGoldenTests
    {
        private const double Near = 2e-7;

        private static IEnumerable<TestCaseData> Ships()
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (string line in FacesGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (seen.Add(words[1]))
                {
                    yield return new TestCaseData(words[1]).SetName("HerFacesAnswerAsGodots(" + words[1] + ")");
                }
            }
        }

        [TestCaseSource(nameof(Ships))]
        public void HerFacesAnswerAsGodots(string ship)
        {
            BrawlRules rules = TestData.Rules();
            SeaPhysics sea = TestData.Sea();
            ShipLayout layout = TestData.Layout(ship);
            Surfaces deck = TestData.Surfaces(layout);
            Faces faces = new Faces(layout, deck, rules.BraceHoldsTo, true);
            RoomIndex rooms = new RoomIndex(layout);
            int asked = 0;
            foreach (string line in FacesGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[1] != ship)
                {
                    continue;
                }

                asked++;
                switch (words[0])
                {
                    case "frame":
                        {
                            int up = Int(words[2]);
                            ShipLayout framed = faces.Layout(up);
                            Assert.That(faces.Surfaces(up).Count(), Is.EqualTo(Int(words[3])), line);
                            Assert.That(framed.Platforms.Count, Is.EqualTo(Int(words[4])), line);
                            Assert.That(framed.Blockers.Count, Is.EqualTo(Int(words[5])), line);
                            List<double> numbers = new List<double>();
                            foreach (ShipBlocker blocker in framed.Blockers)
                            {
                                Add(numbers, blocker.Area);
                                numbers.Add(blocker.Bottom);
                                numbers.Add(blocker.Top);
                            }

                            Assert.That(Sha(numbers), Is.EqualTo(words[6]), line);
                            break;
                        }

                    case "at":
                        At(faces.Surfaces(Int(words[2])), rules, words, line);
                        break;
                    case "lying":
                        {
                            int lying = Int(words[2]);
                            ShipPose pose = new ShipPose(
                                1.5, 0.0, 0.0, new Transform3D(Faces.ToFrame(lying), new Vec3(0.0, 2.5, 0.0)));
                            int up = Faces.UpAfter(pose, (int)Faces.Up.Deck, rules.BraceHoldsTo);
                            Assert.That(up, Is.EqualTo(Int(words[3])), line);
                            ShipPose seen = faces.Framed(pose, up);
                            Vec3 point = new Vec3(3.0, 1.5, -2.25);
                            Vec3 gravity = seen.ShipGravity(9.5);
                            GoldenText.Same(
                                new[] { seen.WorldHeight(point), seen.SlopeDeg(), gravity.X, gravity.Y, gravity.Z },
                                GoldenText.Numbers(words, 4, 5),
                                line);
                            break;
                        }

                    case "cut":
                        Cut(layout, sea, words, line);
                        break;
                    case "room":
                        {
                            Vec3 point = new Vec3(Single(words[2]), Single(words[3]), Single(words[4]));
                            Assert.That(rooms.RoomAt(point, rules.StepHeight), Is.EqualTo(Int(words[5])), line);
                            Assert.That(rooms.RoomAround(point, rules.StepHeight), Is.EqualTo(Int(words[6])), line);
                            Assert.That(layout.RoomAt(point, rules.StepHeight), Is.EqualTo(Int(words[7])), line);
                            break;
                        }

                    default:
                        Assert.Fail("a line of no kind known: " + line);
                        break;
                }
            }

            Assert.That(asked, Is.GreaterThan(900), "every line of hers asked");
        }

        private static void At(Surfaces surfaces, BrawlRules rules, string[] words, string line)
        {
            Vec3 point = new Vec3(Single(words[3]), Single(words[4]), Single(words[5]));
            int landing = surfaces.Landing(point);
            Assert.That(surfaces.Under(point, rules.StepHeight), Is.EqualTo(Int(words[6])), "under: " + line);
            Assert.That(landing, Is.EqualTo(Int(words[7])), "landing: " + line);
            GoldenText.Same(surfaces.Ceiling(point, rules.StepHeight), GoldenText.Number(words[8]), "ceiling: " + line);
            GoldenText.Same(
                landing != Surfaces.None ? surfaces.HeightAt(landing, point) : 0.0,
                GoldenText.Number(words[9]),
                "landing's height: " + line);
            List<Surfaces.Contact> held = surfaces.ObstacleContacts(point, rules.BodyRadius, rules.BodyHeight, rules.StepHeight);
            Assert.That(held.Count, Is.EqualTo(Int(words[10])), "obstacles: " + line);
            for (int at = 0; at < held.Count; at++)
            {
                double[] expected = GoldenText.Numbers(words, 11 + (at * 3), 3);
                GoldenText.Near(
                    new[] { held[at].Normal.X, held[at].Normal.Y, held[at].Depth }, expected, Near, 1.0, "obstacles: " + line);
            }
        }

        private static void Cut(ShipLayout layout, SeaPhysics sea, string[] words, string line)
        {
            double[] given = GoldenText.Numbers(words, 3, 5);

            // Her ends Godot keeps in a 32-bit vector and the sim as it works them out
            // (PieceStructure.SpanOf): the cut is asked with Godot's.
            Vec2 own = PieceStructure.SpanOf(layout.Structure!);
            GoldenText.Near(new[] { own.X, own.Y }, new[] { given[2], given[3] }, Near, 1.0, line);
            GoldenText.Same(sea.Tear, given[4], line);
            Vec2 ends = new Vec2(given[2], given[3]);
            Vec2 span = new Vec2(given[0], given[1]);
            List<int> rails = new List<int>();
            ShipLayout piece = Pieces.Cut(
                layout, PieceStructure.Cut(layout.Structure!, span.X, span.Y), span, ends, sea.Tear, rails);
            Assert.That(
                new[]
                {
                    piece.Platforms.Count, piece.Ramps.Count, piece.Blockers.Count, piece.Railings.Count,
                    piece.Ladders.Count, piece.Rooms.Count, rails.Count,
                },
                Is.EqualTo(new[]
                {
                    Int(words[8]), Int(words[9]), Int(words[10]), Int(words[11]), Int(words[12]), Int(words[13]),
                    Int(words[14]),
                }),
                line);
            List<double> numbers = new List<double>();
            foreach (ShipPlatform platform in piece.Platforms)
            {
                Add(numbers, platform.Area);
                numbers.Add(platform.Height);
            }

            foreach (ShipRamp ramp in piece.Ramps)
            {
                Add(numbers, ramp.Area);
                numbers.Add(ramp.StartHeight);
                numbers.Add(ramp.EndHeight);
            }

            foreach (ShipBlocker blocker in piece.Blockers)
            {
                Add(numbers, blocker.Area);
            }

            foreach (ShipRailing railing in piece.Railings)
            {
                numbers.AddRange(new[] { railing.Platform, railing.From.X, railing.From.Y, railing.To.X, railing.To.Y });
            }

            foreach (ShipLadder ladder in piece.Ladders)
            {
                numbers.AddRange(new[] { ladder.Platform, ladder.From.X, ladder.From.Y, ladder.To.X, ladder.To.Y });
            }

            foreach (ShipRoom room in piece.Rooms)
            {
                Add(numbers, room.Area);
            }

            foreach (int rail in rails)
            {
                numbers.Add(rail);
            }

            Assert.That(Sha(numbers), Is.EqualTo(words[15]), line);
        }

        private static void Add(List<double> numbers, Rect2 area)
        {
            numbers.Add(area.Position.X);
            numbers.Add(area.Position.Y);
            numbers.Add(area.Size.X);
            numbers.Add(area.Size.Y);
        }

        private static int Int(string word) => int.Parse(word, CultureInfo.InvariantCulture);

        private static double Single(string word)
        {
            return BitConverter.Int32BitsToSingle(int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        private static string Sha(List<double> numbers)
        {
            byte[] bytes = new byte[numbers.Count * 8];
            for (int index = 0; index < numbers.Count; index++)
            {
                byte[] one = BitConverter.GetBytes(numbers[index]);
                if (!BitConverter.IsLittleEndian)
                {
                    Array.Reverse(one);
                }

                Buffer.BlockCopy(one, 0, bytes, index * 8, 8);
            }

            using (SHA256 hashing = SHA256.Create())
            {
                StringBuilder text = new StringBuilder();
                foreach (byte one in hashing.ComputeHash(bytes))
                {
                    text.Append(one.ToString("x2", CultureInfo.InvariantCulture));
                }

                return text.ToString();
            }
        }
    }
}
