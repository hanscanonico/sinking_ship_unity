using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Pieces.Cut, exact (Pieces.Drawn): a piece's parts that lie wholly within its stretch are
    /// hers to the bit, so its fittings there are drawn with her meshes; the cut the match
    /// stands on, as the Godot game works it, keeps its own numbers (FacesGoldenTests).
    /// </summary>
    public class PiecesCutTests
    {
        [TestCase("steamer")]
        [TestCase("freighter")]
        public void AnExactCutKeepsEveryPartWithinItsStretchAsHers(string ship)
        {
            ShipLayout layout = TestData.Layout(ship);
            double tear = TestData.Sea().Tear;
            Vec2 ends = PieceStructure.SpanOf(layout.Structure!);
            foreach (Vec2 span in new[] { new Vec2(ends.X, 1.25), new Vec2(1.25, ends.Y) })
            {
                double low = span.X > ends.X ? span.X + tear : double.NegativeInfinity;
                double high = span.Y < ends.Y ? span.Y - tear : double.PositiveInfinity;
                ShipStructure structure = PieceStructure.Cut(layout.Structure!, span.X, span.Y);
                ShipLayout exact = Pieces.Cut(layout, structure, span, ends, tear, new List<int>(), true);
                ShipLayout matched = Pieces.Cut(layout, structure, span, ends, tear, new List<int>());

                Assert.That(exact.Blockers.ConvertAll(blocker => blocker.Area), Is.SupersetOf(Within(layout.Blockers, low, high)), ship + " blockers");
                Assert.That(Areas(exact.Rooms), Is.SupersetOf(Within(layout.Rooms, low, high)), ship + " rooms");
                Assert.That(Areas(exact.Platforms), Is.SupersetOf(Within(layout.Platforms, low, high)), ship + " platforms");

                // The same parts as the match's cut, in the same order: only numbers differ.
                Assert.That(exact.Blockers.Count, Is.EqualTo(matched.Blockers.Count), ship);
                Assert.That(exact.Rooms.Count, Is.EqualTo(matched.Rooms.Count), ship);
                Assert.That(exact.Platforms.Count, Is.EqualTo(matched.Platforms.Count), ship);
                Assert.That(exact.Railings.Count, Is.EqualTo(matched.Railings.Count), ship);
            }
        }

        private static List<Rect2> Within(List<ShipBlocker> blockers, double low, double high)
        {
            List<Rect2> areas = new List<Rect2>();
            foreach (ShipBlocker blocker in blockers)
            {
                if (blocker.Shape != ShipBlocker.BlockerShape.Cylinder && blocker.Area.Position.X >= low && blocker.Area.End.X <= high)
                {
                    areas.Add(blocker.Area);
                }
            }

            return areas;
        }

        private static List<Rect2> Within(List<ShipRoom> rooms, double low, double high)
        {
            List<Rect2> areas = new List<Rect2>();
            foreach (ShipRoom room in rooms)
            {
                if (room.Area.Position.X >= low && room.Area.End.X <= high)
                {
                    areas.Add(room.Area);
                }
            }

            return areas;
        }

        private static List<Rect2> Within(List<ShipPlatform> platforms, double low, double high)
        {
            List<Rect2> areas = new List<Rect2>();
            foreach (ShipPlatform platform in platforms)
            {
                if (platform.Area.Position.X >= low && platform.Area.End.X <= high)
                {
                    areas.Add(platform.Area);
                }
            }

            return areas;
        }

        private static List<Rect2> Areas(List<ShipRoom> rooms)
        {
            return rooms.ConvertAll(room => room.Area);
        }

        private static List<Rect2> Areas(List<ShipPlatform> platforms)
        {
            return platforms.ConvertAll(platform => platform.Area);
        }
    }
}
