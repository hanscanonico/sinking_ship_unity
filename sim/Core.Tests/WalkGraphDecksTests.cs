using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The sim's own, of no Godot test: a walk graph's open decks (WalkGraph.LinkDecks) are the
    /// ones its sweep along x made trying every platform against each that starts no further
    /// along x past its end — whatever heights they stand at — though it tries only those at a
    /// height equal to the platform's own (#312). Seeded layouts of platforms on a grid, at
    /// heights a hair apart either side of IsEqualApprox's tolerance, which counts by the first
    /// of the two: one height equal to a second it is not equal to from there.
    /// </summary>
    [Category("Bots")]
    public class WalkGraphDecksTests
    {
        /// <summary>Heights at and either side of the tolerance about 3 and about 6 (1e-5 of each), and a zero of each sign.</summary>
        private static readonly double[] Heights =
        {
            0.0, -0.0, 3.0, 3.0 + 1e-6, 3.0 - 2.99e-5, 3.0 + 2.99e-5, 3.0 + 3.00001e-5, 3.0 + 3.1e-5,
            3.0 + 5.99e-5, 6.0, 6.0 - 5.99e-5, 6.0 + 6.00001e-5, 6.0 + 1.2e-4, 9.5,
        };

        [Test]
        public void TheOpenDecksAreThoseOfEveryPairTheSweepTries()
        {
            SimRng rng = SeedStreams.Derive(312, "decks");
            for (int made = 0; made < 24; made++)
            {
                ShipLayout layout = Scattered(rng, 160);
                WalkGraph graph = new WalkGraph(layout, TestData.Surfaces(layout), TestData.Rules());
                int[] decks = Swept(layout.Platforms);
                for (int platform = 0; platform < layout.Platforms.Count; platform++)
                {
                    Assert.That(
                        graph.DeckOf(platform) - graph.DeckOf(0),
                        Is.EqualTo(decks[platform]),
                        "layout " + made + ", platform " + platform);
                }
            }
        }

        /// <summary>
        /// So many platforms on a half-metre grid, a few metres across, each at one of Heights:
        /// many meeting along an edge, many standing on one another's.
        /// </summary>
        private static ShipLayout Scattered(SimRng rng, int count)
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            List<ShipPlatform> platforms = new List<ShipPlatform>();
            for (int index = 0; index < count; index++)
            {
                ShipPlatform platform = new ShipPlatform();
                platform.Area = new Rect2(
                    rng.RandiRange(0, 30) * 0.5,
                    rng.RandiRange(0, 12) * 0.5,
                    rng.RandiRange(1, 6) * 0.5,
                    rng.RandiRange(1, 4) * 0.5);
                platform.Height = Heights[rng.RandiRange(0, Heights.Length - 1)];
                platforms.Add(platform);
            }

            layout.Platforms = platforms;
            layout.Spawns = new List<Vec3> { Vec3.Zero };
            return layout;
        }

        /// <summary>
        /// Per platform its open deck, numbered from 0 in the order of their first platform:
        /// every platform tried, in the order they start along x, against each that starts no
        /// further along x past its end, as WalkGraph swept them before it kept to their heights.
        /// </summary>
        private static int[] Swept(List<ShipPlatform> platforms)
        {
            int[] parent = new int[platforms.Count];
            List<Vec2> starts = new List<Vec2>();
            for (int index = 0; index < platforms.Count; index++)
            {
                parent[index] = index;
                starts.Add(new Vec2(platforms[index].Area.Position.X, index));
            }

            starts.Sort(Vec2.Compare);
            for (int at = 0; at < starts.Count; at++)
            {
                ShipPlatform first = platforms[(int)starts[at].Y];
                double reach = first.Area.End.X + WalkGraph.Edge + WalkGraph.SweepSlack;
                for (int next = at + 1; next < starts.Count && starts[next].X <= reach; next++)
                {
                    if (Touch(first, platforms[(int)starts[next].Y]))
                    {
                        int a = Root(parent, (int)starts[at].Y);
                        int b = Root(parent, (int)starts[next].Y);
                        parent[SimMath.Max(a, b)] = SimMath.Min(a, b);
                    }
                }
            }

            int[] decks = new int[platforms.Count];
            Dictionary<int, int> deckOfRoot = new Dictionary<int, int>();
            for (int index = 0; index < platforms.Count; index++)
            {
                int root = Root(parent, index);
                if (!deckOfRoot.ContainsKey(root))
                {
                    deckOfRoot[root] = deckOfRoot.Count;
                }

                decks[index] = deckOfRoot[root];
            }

            return decks;
        }

        /// <summary>WalkGraph's own: at one height, the first's tolerance, and meeting along an edge.</summary>
        private static bool Touch(ShipPlatform a, ShipPlatform b)
        {
            if (!SimMath.IsEqualApprox(a.Height, b.Height))
            {
                return false;
            }

            double overlapX = SimMath.Min(a.Area.End.X, b.Area.End.X) - SimMath.Max(a.Area.Position.X, b.Area.Position.X);
            double overlapZ = SimMath.Min(a.Area.End.Y, b.Area.End.Y) - SimMath.Max(a.Area.Position.Y, b.Area.Position.Y);
            return overlapX >= -WalkGraph.Edge && overlapZ >= -WalkGraph.Edge && SimMath.Max(overlapX, overlapZ) > WalkGraph.Edge;
        }

        private static int Root(int[] parent, int index)
        {
            while (parent[index] != index)
            {
                index = parent[index];
            }

            return index;
        }
    }
}
