using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Surfaces held to what the Godot game's answers (SurfacesGoldens, printed by
    /// tools/godot_goldens/surfaces.gd, the game's extension off): a thousand seeded points
    /// over each of three ships, each with a second a short walk off. Every point is the
    /// very 32-bit floats Godot's Vector3 held. What is counted or chosen — the floor under
    /// a point, where it lands, whether a walk is blocked, railed, drops or is seen along,
    /// how many things hold a body back and which railing each is — is asserted the same;
    /// a height or a ceiling, which Godot works in 64-bit scalars from the same data, to the
    /// last bit. A contact's normal and depth and a clear stretch's ends Godot works in
    /// 32-bit vectors where the sim keeps 64 bits: those are held to Near.
    /// </summary>
    [Reference]
    public class SurfacesGoldenTests
    {
        /// <summary>
        /// How near a number Godot worked in 32-bit vectors is held: this share of its size,
        /// and of a metre at the least.
        /// </summary>
        private const double Near = 2e-7;

        private static IEnumerable<TestCaseData> Ships()
        {
            foreach (string line in SurfacesGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] == "ship")
                {
                    yield return new TestCaseData(words[1]).SetName("SurfacesAnswerAsGodots(" + words[1] + ")");
                }
            }
        }

        [TestCaseSource(nameof(Ships))]
        public void SurfacesAnswerAsGodots(string ship)
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout(ship);
            Surfaces surfaces = TestData.Surfaces(layout);
            ShipPose pose = new ShipPose(
                0.0, 0.0, 0.0, new Transform3D(Basis.Identity, new Vec3(0.0, SimMath.RoundToSingle(layout.Freeboard), 0.0)));
            int asked = 0;
            foreach (string line in SurfacesGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] == "rules")
                {
                    GoldenText.Same(
                        new[] { rules.BodyRadius, rules.BodyHeight, rules.StepHeight, rules.RailingHeight, rules.CrawlHeight },
                        GoldenText.Numbers(words, 1, 5),
                        line);
                    continue;
                }

                if (words[1] != ship)
                {
                    continue;
                }

                switch (words[0])
                {
                    case "ship":
                        Assert.That(surfaces.Count(), Is.EqualTo(Int(words[2])), line);
                        Assert.That(surfaces.PlatformCount(), Is.EqualTo(Int(words[3])), line);
                        break;
                    case "surface":
                        {
                            int surface = Int(words[2]);
                            Assert.That(surfaces.IsRamp(surface), Is.EqualTo(words[3] == "1"), line);
                            Assert.That(surfaces.Footing(surface), Is.EqualTo(Int(words[4])), line);
                            if (surfaces.IsRamp(surface))
                            {
                                Assert.That(string.Join(",", surfaces.Joins(surface)), Is.EqualTo(words[5]), line);
                            }

                            break;
                        }

                    case "point":
                        Point(surfaces, pose, rules, words, line);
                        asked++;
                        break;
                }
            }

            Assert.That(asked, Is.EqualTo(1000), "every point of hers asked");
        }

        private static void Point(Surfaces surfaces, ShipPose pose, BrawlRules rules, string[] words, string line)
        {
            int at = Int(words[2]);
            Vec3 point = new Vec3(Single(words[3]), Single(words[4]), Single(words[5]));
            Vec3 to = new Vec3(Single(words[6]), Single(words[7]), Single(words[8]));
            double radius = rules.BodyRadius;
            double tall = rules.BodyHeight;
            double step = rules.StepHeight;
            int under = surfaces.Under(point, step);
            int landing = surfaces.Landing(point);
            Assert.That(under, Is.EqualTo(Int(words[9])), "under: " + line);
            Assert.That(landing, Is.EqualTo(Int(words[10])), "landing: " + line);
            GoldenText.Same(surfaces.Ceiling(point, step), GoldenText.Number(words[11]), "ceiling: " + line);
            GoldenText.Same(
                under != Surfaces.None ? surfaces.HeightAt(under, point) : 0.0, GoldenText.Number(words[12]), "height: " + line);
            GoldenText.Same(
                landing != Surfaces.None ? surfaces.HeightAt(landing, point) : 0.0,
                GoldenText.Number(words[13]),
                "landing's height: " + line);
            Assert.That(surfaces.Blocked(point, to, tall, step), Is.EqualTo(words[14] == "1"), "blocked: " + line);
            Assert.That(surfaces.Drops(point, to, step), Is.EqualTo(words[15] == "1"), "drops: " + line);
            Assert.That(surfaces.Railed(point, to, under, rules), Is.EqualTo(words[16] == "1"), "railed: " + line);
            Assert.That(surfaces.LineOfSight(point, to, pose), Is.EqualTo(words[17] == "1"), "seen: " + line);
            int next = 18;
            Vec2 came = new Vec2(to.X, to.Z);
            List<Surfaces.Contact> held = at % 4 == 1
                ? surfaces.ObstacleContacts(point, radius, tall, step, Surfaces.None, rules.CrawlHeight, radius)
                : surfaces.ObstacleContacts(
                    point, radius, tall, step, Surfaces.None, double.PositiveInfinity, -1.0, at % 4 == 2);
            next = Contacts(held, words, next, "obstacles: " + line);
            List<Surfaces.Contact> rails = new List<Surfaces.Contact>();
            if (under != Surfaces.None)
            {
                rails = at % 2 == 0
                    ? surfaces.RailContacts(point, radius, under, step, rules.RailingHeight)
                    : surfaces.RailContacts(point, radius, under, step, rules.RailingHeight, came);
            }

            next = Contacts(rails, words, next, "railings: " + line);
            next = Contacts(
                surfaces.AirborneRailContacts(point, came, radius, tall, rules.RailingHeight), words, next, "in the air: " + line);
            List<Vec2> stretches = surfaces.ClearStretches(point, to, tall, step);
            Assert.That(stretches.Count, Is.EqualTo(Int(words[next])), "clear stretches: " + line);
            next++;
            foreach (Vec2 stretch in stretches)
            {
                GoldenText.Near(stretch.X, GoldenText.Number(words[next]), Near, 1.0, "clear stretches: " + line);
                GoldenText.Near(stretch.Y, GoldenText.Number(words[next + 1]), Near, 1.0, "clear stretches: " + line);
                next += 2;
            }

            Assert.That(next, Is.EqualTo(words.Length), line);
        }

        /// <summary>Some contacts against a line's from a word on: the word after them.</summary>
        private static int Contacts(List<Surfaces.Contact> contacts, string[] words, int from, string what)
        {
            Assert.That(contacts.Count, Is.EqualTo(Int(words[from])), what);
            int next = from + 1;
            foreach (Surfaces.Contact contact in contacts)
            {
                GoldenText.Near(contact.Normal.X, GoldenText.Number(words[next]), Near, 1.0, what);
                GoldenText.Near(contact.Normal.Y, GoldenText.Number(words[next + 1]), Near, 1.0, what);
                GoldenText.Near(contact.Depth, GoldenText.Number(words[next + 2]), Near, 1.0, what);
                Assert.That(contact.Railing, Is.EqualTo(Int(words[next + 3])), what);
                Assert.That(contact.Prop, Is.EqualTo(Int(words[next + 4])), what);
                next += 5;
            }

            return next;
        }

        private static int Int(string word) => int.Parse(word, CultureInfo.InvariantCulture);

        /// <summary>A number printed as the 32 bits a Godot vector holds it as.</summary>
        private static double Single(string word)
        {
            Assert.That(word.Length, Is.EqualTo(8), word);
            return BitConverter.Int32BitsToSingle(int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }
    }
}
