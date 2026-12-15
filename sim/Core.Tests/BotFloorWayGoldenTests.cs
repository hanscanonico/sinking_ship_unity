using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The bots' ways round over the floor held to the Godot game's (BotFloorWayGoldens,
    /// printed by tools/godot_goldens/floor_way.gd, the game's extension off): on three ships,
    /// two hundred and fifty seeded walks each, from a point on a platform to a point within
    /// five metres of it — the floor under the first, the way the search finds over its
    /// squares, over the finer ones and as far as it gets, square for square, and the point a
    /// bot with no leg is walked to from there. Of two ways as long the search takes the one
    /// its costs put first, and Godot sums those from 32-bit distances: with them left in
    /// doubles the ways were as long and not the same squares, and a bot turned a tick sooner
    /// or later than Godot's from the fourth second of a match on (BotFloorWay.Find).
    /// </summary>
    [Reference]
    [Category("Bots")]
    public class BotFloorWayGoldenTests
    {
        private const long Seed = 21;
        private const int Ways = 250;
        private const double Reach = 5.0;
        private const int Tries = 8;

        /// <summary>How near the point walked to, which Godot keeps in a 32-bit vector, is held, in metres.</summary>
        private const double Near = 5e-6;

        private static IEnumerable<TestCaseData> Ships()
        {
            List<string> seen = new List<string>();
            foreach (string line in BotFloorWayGoldens.Lines)
            {
                string ship = GoldenText.Words(line)[1];
                if (!seen.Contains(ship))
                {
                    seen.Add(ship);
                    yield return new TestCaseData(ship).SetName("FloorWaysAreGodots(" + ship + ")");
                }
            }
        }

        [TestCaseSource(nameof(Ships))]
        public void FloorWaysAreGodots(string ship)
        {
            List<string> told = Told(ship);
            List<string> golden = new List<string>();
            foreach (string line in BotFloorWayGoldens.Lines)
            {
                if (GoldenText.Words(line)[1] == ship)
                {
                    golden.Add(line);
                }
            }

            Assert.That(told.Count, Is.EqualTo(golden.Count), ship + ": as many lines");
            for (int index = 0; index < golden.Count; index++)
            {
                string[] mine = GoldenText.Words(told[index]);
                string[] theirs = GoldenText.Words(golden[index]);
                Assert.That(mine.Length, Is.EqualTo(theirs.Length), golden[index]);
                int exact = SimMath.Min(theirs.Length, 16);
                for (int word = 0; word < exact; word++)
                {
                    Assert.That(mine[word], Is.EqualTo(theirs[word]), "word " + word + " of " + golden[index]);
                }

                for (int word = exact; word < theirs.Length; word++)
                {
                    Assert.That(
                        Single(mine[word]), Is.EqualTo(Single(theirs[word])).Within(Near), "word " + word + " of " + golden[index]);
                }
            }
        }

        /// <summary>What tools/godot_goldens/floor_way.gd prints of a ship, as this sim answers it.</summary>
        public static List<string> Told(string ship)
        {
            List<string> lines = new List<string>();
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout(ship);
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = new WalkGraph(layout, surfaces, rules);
            SimRng rng = new SimRng(Seed);
            for (int at = 0; at < Ways; at++)
            {
                Vec3 from = Spot(layout, rng);
                Vec3 to = from;
                for (int tried = 0; tried < Tries; tried++)
                {
                    double x = from.X + (rng.RandiRange(-(int)(Reach * 32.0), (int)(Reach * 32.0)) / 32.0);
                    double z = from.Z + (rng.RandiRange(-(int)(Reach * 32.0), (int)(Reach * 32.0)) / 32.0);
                    to = new Vec3(x, from.Y, z).Held();
                    if (surfaces.Under(to, rules.StepHeight) != Surfaces.None)
                    {
                        break;
                    }
                }

                int surface = surfaces.Under(from, rules.StepHeight);
                StringBuilder words = new StringBuilder("way " + ship + " " + at + " " + Point(from) + " " + Point(to) + " " + surface);
                if (surface != Surfaces.None)
                {
                    BotFloorWay way = new BotFloorWay(graph, rules, 1);
                    List<int> keep = new List<int> { surface };
                    foreach ((bool fine, double shortBy) in new[] { (false, 0.0), (true, 0.0), (false, BotFloorWay.Look) })
                    {
                        List<Vec3> found = way.Find(from, to, keep, fine, shortBy);
                        List<string> told = new List<string>();
                        foreach (Vec3 point in found)
                        {
                            told.Add(Float(point.X) + " " + Float(point.Z));
                        }

                        words.Append(' ').Append(found.Count).Append(' ').Append(Sha(string.Join("\n", told)).Substring(0, 12));
                    }

                    words.Append(' ').Append(Point(new BotFloorWay(graph, rules, 1).Toward(from, surface, null, to)));
                }

                lines.Add(words.ToString());
            }

            return lines;
        }

        /// <summary>A point on one of a layout's platforms, at its height, on a grid of 1/32 m, as a Vector3 holds it.</summary>
        private static Vec3 Spot(ShipLayout layout, SimRng rng)
        {
            ShipPlatform platform = layout.Platforms[rng.RandiRange(0, layout.Platforms.Count - 1)];
            double x = platform.Area.Position.X + (rng.RandiRange(0, (int)(platform.Area.Size.X * 32.0)) / 32.0);
            double z = platform.Area.Position.Y + (rng.RandiRange(0, (int)(platform.Area.Size.Y * 32.0)) / 32.0);
            return new Vec3(x, platform.Height, z).Held();
        }

        private static double Single(string word)
        {
            return BitConverter.Int32BitsToSingle(int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        private static string Point(Vec3 point)
        {
            return Float(point.X) + " " + Float(point.Y) + " " + Float(point.Z);
        }

        /// <summary>The 32 bits of a number as a vector of Godot's holds it.</summary>
        private static string Float(double value)
        {
            return BitConverter.SingleToInt32Bits((float)value).ToString("x8", CultureInfo.InvariantCulture);
        }

        private static string Sha(string text)
        {
            using SHA256 sha = SHA256.Create();
            StringBuilder hex = new StringBuilder();
            foreach (byte one in sha.ComputeHash(Encoding.UTF8.GetBytes(text)))
            {
                hex.Append(one.ToString("x2", CultureInfo.InvariantCulture));
            }

            return hex.ToString();
        }
    }
}
