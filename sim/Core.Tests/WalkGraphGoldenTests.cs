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
    /// The walk graph held to the Godot game's (WalkGraphGoldens, printed by
    /// tools/godot_goldens/walk_graph.gd, the game's extension off): for every ship of
    /// Data/ships, how many zones and portals her decks' graph has and a digest of what is
    /// counted or chosen in it — each zone's room, each platform's deck, each portal's zones
    /// and ramp; her portals themselves; and three hundred seeded walks, from a point on one
    /// platform to the zone of another, with her level and dry and with her main deck a metre
    /// under. What is counted or chosen is asserted the same: the zones of both points,
    /// whether a way is found, how many portals long and which, the highest zone reached. A
    /// portal's ends and the point a walk is steered to, which Godot keeps in 32-bit vectors,
    /// and a way's cost, which Godot sums from 32-bit distances, are held to Near.
    /// </summary>
    [Reference]
    [Category("Long")]
    public class WalkGraphGoldenTests
    {
        /// <summary>
        /// How near a number Godot worked in 32-bit vectors is held: this share of its size,
        /// and of a metre at the least.
        /// </summary>
        private const double Near = 5e-6;

        private const long Seed = 12;
        private const int Routes = 300;
        private const int PortalsWhole = 500;

        private static IEnumerable<TestCaseData> Ships()
        {
            foreach (string line in WalkGraphGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] == "ship")
                {
                    yield return new TestCaseData(words[1]).SetName("WalkGraphIsGodots(" + words[1] + ")");
                }
            }
        }

        [TestCaseSource(nameof(Ships))]
        public void WalkGraphIsGodots(string ship)
        {
            List<string> told = Told(ship);
            List<string> golden = new List<string>();
            foreach (string line in WalkGraphGoldens.Lines)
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
                switch (theirs[0])
                {
                    case "ship":
                        Assert.That(told[index], Is.EqualTo(golden[index]));
                        break;
                    case "portal":
                        Same(mine, theirs, 0, 6, golden[index]);
                        NearFloats(mine, theirs, 6, 8, golden[index]);
                        GoldenText.Near(GoldenText.Number(mine[14]), GoldenText.Number(theirs[14]), Near, 1.0, golden[index]);
                        break;
                    default:
                        Same(mine, theirs, 0, 13, golden[index]);
                        for (int pose = 0; pose < 2; pose++)
                        {
                            int from = 13 + (pose * 8);
                            Same(mine, theirs, from, from + 2, golden[index]);
                            double cost = GoldenText.Number(theirs[from + 2]);
                            if (double.IsPositiveInfinity(cost))
                            {
                                Assert.That(mine[from + 2], Is.EqualTo(theirs[from + 2]), golden[index]);
                            }
                            else
                            {
                                GoldenText.Near(GoldenText.Number(mine[from + 2]), cost, Near, 1.0, golden[index]);
                            }

                            Same(mine, theirs, from + 3, from + 4, golden[index]);
                            NearFloats(mine, theirs, from + 4, from + 7, golden[index]);
                            Same(mine, theirs, from + 7, from + 8, golden[index]);
                        }

                        break;
                }
            }
        }

        /// <summary>What tools/godot_goldens/walk_graph.gd prints of a ship, as this sim answers it.</summary>
        public static List<string> Told(string ship)
        {
            List<string> lines = new List<string>();
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout(ship);
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = new WalkGraph(layout, surfaces, rules);
            List<WalkGraph.Portal> portals = graph.Portals();
            int rooms = 0;
            List<string> counted = new List<string>();
            for (int zone = 0; zone < graph.ZoneCount(); zone++)
            {
                counted.Add("z " + graph.RoomOf(zone));
                rooms += graph.RoomOf(zone) != WalkGraph.None ? 1 : 0;
            }

            for (int platform = 0; platform < layout.Platforms.Count; platform++)
            {
                counted.Add("d " + graph.DeckOf(platform));
            }

            foreach (WalkGraph.Portal portal in portals)
            {
                counted.Add("p " + portal.FromZone + " " + portal.ToZone + " " + portal.Ramp);
            }

            lines.Add(
                "ship " + ship + " " + graph.ZoneCount() + " " + rooms + " " + portals.Count + " "
                + Sha(string.Join("\n", counted)));
            int every = SimMath.Max(1, SimMath.CeilToInt((double)portals.Count / PortalsWhole));
            for (int index = 0; index < portals.Count; index += every)
            {
                WalkGraph.Portal portal = portals[index];
                lines.Add(
                    "portal " + ship + " " + index + " " + portal.FromZone + " " + portal.ToZone + " " + portal.Ramp
                    + " " + Point(portal.Entry) + " " + Point(portal.Exit) + " " + Float(portal.Along.X) + " "
                    + Float(portal.Along.Y) + " " + Bits(portal.HalfWidth));
            }

            ShipPose level = new ShipPose(
                0.0, 0.0, 0.0, new Transform3D(Basis.Identity, new Vec3(0.0, SimMath.RoundToSingle(layout.Freeboard), 0.0)));
            ShipPose awash = new ShipPose(
                layout.Freeboard + 1.0, 0.0, 0.0, new Transform3D(Basis.Identity, new Vec3(0.0, -1.0, 0.0)));
            SimRng rng = new SimRng(Seed);
            for (int at = 0; at < Routes; at++)
            {
                Vec3 from = Spot(layout, rng);
                Vec3 to = Spot(layout, rng);
                int fromSurface = surfaces.Under(from, rules.StepHeight);
                int toSurface = surfaces.Under(to, rules.StepHeight);
                int start = graph.ZoneAt(from, fromSurface);
                int goal = graph.ZoneAt(to, toSurface);
                StringBuilder words = new StringBuilder("route " + ship + " " + at + " " + Point(from) + " " + Point(to)
                    + " " + fromSurface + " " + toSurface + " " + start + " " + goal);
                foreach (ShipPose pose in new[] { level, awash })
                {
                    WalkSearch found = graph.Search(from, fromSurface, pose);
                    List<WalkGraph.Portal> legs = graph.RouteIn(found, goal);
                    List<string> through = new List<string>();
                    foreach (WalkGraph.Portal leg in legs)
                    {
                        through.Add(portals.IndexOf(leg).ToString(CultureInfo.InvariantCulture));
                    }

                    Vec3 toward = legs.Count == 0 ? Vec3.Zero : graph.Toward(legs[0], from, fromSurface);
                    words.Append(' ').Append(goal != WalkGraph.None && found.Reaches(goal) ? "1" : "0");
                    words.Append(' ').Append(legs.Count);
                    words.Append(' ').Append(Bits(goal != WalkGraph.None ? found.CostTo(goal) : double.PositiveInfinity));
                    words.Append(' ').Append(Sha(string.Join(",", through)).Substring(0, 12));
                    words.Append(' ').Append(Point(toward));
                    words.Append(' ').Append(graph.HighestIn(found, pose));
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

        private static void Same(string[] mine, string[] theirs, int from, int to, string line)
        {
            for (int word = from; word < to; word++)
            {
                Assert.That(mine[word], Is.EqualTo(theirs[word]), "word " + word + " of " + line);
            }
        }

        private static void NearFloats(string[] mine, string[] theirs, int from, int to, string line)
        {
            for (int word = from; word < to; word++)
            {
                GoldenText.Near(Single(mine[word]), Single(theirs[word]), Near, 1.0, "word " + word + " of " + line);
            }
        }

        private static double Single(string word)
        {
            return BitConverter.Int32BitsToSingle(int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        private static string Point(Vec3 point)
        {
            return Float(point.X) + " " + Float(point.Y) + " " + Float(point.Z);
        }

        private static string Float(double value)
        {
            return BitConverter.SingleToInt32Bits((float)value).ToString("x8", CultureInfo.InvariantCulture);
        }

        private static string Bits(double value)
        {
            return BitConverter.DoubleToInt64Bits(value).ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string Sha(string text)
        {
            using SHA256 sha = SHA256.Create();
            StringBuilder hex = new StringBuilder();
            foreach (byte part in sha.ComputeHash(Encoding.UTF8.GetBytes(text)))
            {
                hex.Append(part.ToString("x2", CultureInfo.InvariantCulture));
            }

            return hex.ToString();
        }
    }
}
