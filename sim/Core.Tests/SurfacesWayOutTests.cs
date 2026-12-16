using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The order a swimmer's search for a way out asks its two questions of each edge
    /// (Surfaces.FirstWayOut, the Rust game's ADR 0080): the way out first, the wall across the
    /// swim to it only for an edge that is one.
    /// </summary>
    public class SurfacesWayOutTests
    {
        /// <summary>
        /// A swimmer over her sunken decks asks hundreds of edges that are no way out: a wall is
        /// looked for only before one that is, and the first with none before it is the answer.
        /// </summary>
        [Test]
        public void AWallIsLookedForOnlyBeforeAWayOut()
        {
            string?[] ways = { null, null, "walled", null, "open", "past" };
            List<int> asked = new List<int>();
            List<int> looked = new List<int>();
            string? found = Surfaces.FirstWayOut(
                Enumerable.Range(0, ways.Length),
                edge =>
                {
                    asked.Add(edge);
                    return ways[edge];
                },
                edge =>
                {
                    looked.Add(edge);
                    return ways[edge] == "walled";
                });
            Assert.That(found, Is.EqualTo("open"));
            Assert.That(asked, Is.EqualTo(new[] { 0, 1, 2, 3, 4 }), "each edge in order, none past the answer");
            Assert.That(looked, Is.EqualTo(new[] { 2, 4 }), "no wall looked for before an edge that is no way out");
        }

        /// <summary>With no way out at any edge, no wall is looked for at all.</summary>
        [Test]
        public void NoWallIsLookedForWhereNothingIsAWayOut()
        {
            int looked = 0;
            string? found = Surfaces.FirstWayOut<string>(
                Enumerable.Range(0, 300),
                _ => null,
                _ =>
                {
                    looked += 1;
                    return false;
                });
            Assert.That(found, Is.Null);
            Assert.That(looked, Is.Zero);
        }
    }
}
