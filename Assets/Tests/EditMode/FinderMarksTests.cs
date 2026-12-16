using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The Finder's marks (FinderMarks), held to the Rust game's finder_marks tests (its ADR
    /// 0112): a copy a find, the nearest first, an arrow over a bonus in view and at the edge
    /// toward one out of it, rows over others in range nearest last, a row lower over a seat on
    /// hands and feet or swimming, and every mark clear of the HUD's boxes. The eye looks down
    /// -z from the origin, a quarter turn high, on a screen of 1000 by 500.
    /// </summary>
    public class FinderMarksTests
    {
        private static readonly Vector2 Screen = new Vector2(1000f, 500f);

        private static FinderMarks.Eye Eye()
        {
            return new FinderMarks.Eye(Matrix4x4.identity, Matrix4x4.Perspective(90f, 2f, 0.05f, 1000f), Screen);
        }

        private static List<BonusKind> Kinds(params int[] finds)
        {
            List<BonusKind> kinds = new List<BonusKind>();
            foreach (int find in finds)
            {
                kinds.Add(new BonusKind { Finds = find });
            }

            return kinds;
        }

        [Test]
        public void EveryFinderHeldPointsToOneMore()
        {
            List<BonusKind> kinds = Kinds(0, 1, 0);
            Assert.That(FinderMarks.Finds(new int[0], kinds), Is.EqualTo(0));
            Assert.That(FinderMarks.Finds(new[] { 0, 2 }, kinds), Is.EqualTo(0), "no Finder, no arrow");
            Assert.That(FinderMarks.Finds(new[] { 1 }, kinds), Is.EqualTo(1));
            Assert.That(FinderMarks.Finds(new[] { 1, 0, 1, 1 }, kinds), Is.EqualTo(3), "a copy each");
            Assert.That(FinderMarks.Finds(new[] { 7, -1, 1 }, kinds), Is.EqualTo(1), "a kind it has not, none");
        }

        [Test]
        public void TheNearestComeFirstAndAsManyAsAsked()
        {
            FinderMarks.Lying[] lying =
            {
                new FinderMarks.Lying(0, new Vector3(10f, 0f, 0f)),
                new FinderMarks.Lying(1, new Vector3(0f, 0f, 3f)),
                new FinderMarks.Lying(2, new Vector3(0f, -6f, 0f)),
                new FinderMarks.Lying(3, new Vector3(-3f, 0f, 0f)),
            };
            Assert.That(KindsOf(FinderMarks.Nearest(Vector3.zero, lying, 1)), Is.EqualTo(new[] { 1 }), "a tie: the first");
            Assert.That(KindsOf(FinderMarks.Nearest(Vector3.zero, lying, 3)), Is.EqualTo(new[] { 1, 3, 2 }));
            Assert.That(KindsOf(FinderMarks.Nearest(Vector3.zero, lying, 9)), Is.EqualTo(new[] { 1, 3, 2, 0 }));
            Assert.That(FinderMarks.Nearest(Vector3.zero, lying, 0), Is.Empty);
            Assert.That(FinderMarks.Nearest(Vector3.zero, new FinderMarks.Lying[0], 3), Is.Empty);
        }

        [Test]
        public void ABonusInViewIsMarkedWhereItIs()
        {
            FinderMarks.Arrow shown = FinderMarks.ArrowTo(Eye(), Vector3.zero, new FinderMarks.Lying(4, new Vector3(0f, 0f, -10f)));
            Assert.That(shown.Toward.HasValue, Is.False);
            Assert.That(Vector2.Distance(shown.At, new Vector2(500f, 250f)), Is.LessThan(0.5f), shown.ToString());
            Assert.That(shown.Distance, Is.EqualTo(10f).Within(1e-5f));
        }

        [Test]
        public void ABonusOutOfViewIsPointedToFromTheEdge()
        {
            FinderMarks.Eye eye = Eye();
            FinderMarks.Arrow right = FinderMarks.ArrowTo(eye, Vector3.zero, new FinderMarks.Lying(0, new Vector3(30f, 0f, -1f)));
            Assert.That(right.Toward!.Value.x, Is.GreaterThan(0.99f), "to the right");
            Assert.That(right.At.x, Is.EqualTo(1000f - FinderMarks.EdgeInset).Within(0.5f));

            FinderMarks.Arrow behindLeft = FinderMarks.ArrowTo(eye, Vector3.zero, new FinderMarks.Lying(0, new Vector3(-2f, 0f, 10f)));
            Assert.That(behindLeft.Toward!.Value.x, Is.LessThan(-0.99f), "behind and to the left: turn left");

            FinderMarks.Arrow below = FinderMarks.ArrowTo(eye, Vector3.zero, new FinderMarks.Lying(0, new Vector3(0f, -20f, -1f)));
            Assert.That(below.Toward!.Value.y, Is.GreaterThan(0.99f), "down the screen");
            Assert.That(below.At.y, Is.EqualTo(500f - FinderMarks.EdgeInset).Within(0.5f));

            FinderMarks.Arrow straightBehind = FinderMarks.ArrowTo(eye, Vector3.zero, new FinderMarks.Lying(0, new Vector3(0f, 0f, 10f)));
            Assert.That(straightBehind.Toward, Is.EqualTo(FinderMarks.Down), "down: turn round");
        }

        [Test]
        public void OthersInViewAndInRangeShowWhatTheyCarryNearestDrawnLast()
        {
            FinderMarks.Carrier Carrier(int seat, float z, params int[] held)
            {
                return new FinderMarks.Carrier(seat, new Vector3(0f, 0f, z), held);
            }

            FinderMarks.Carrier[] carriers =
            {
                Carrier(0, -5f, 1, 1),
                Carrier(1, -4f, 2, 1, 2),
                Carrier(2, -20f, 3),
                Carrier(3, -3f),
                Carrier(4, 5f, 1),
                Carrier(5, -40f, 1),
            };
            List<FinderMarks.Row> shown = FinderMarks.Rows(Eye(), Vector3.zero, 0, carriers, 30f);
            Assert.That(shown.ConvertAll(row => row.Seat), Is.EqualTo(new[] { 2, 1 }), "not its own, none empty-handed, behind or out of range; far first");
            Assert.That(shown[1].Bands, Is.EqualTo(new[] { new ChargeLook.Band(2, 2), new ChargeLook.Band(1, 1) }));
            Assert.That(shown[0].Shrink, Is.LessThan(shown[1].Shrink), "smaller farther off");
            Assert.That(shown[1].At.y, Is.LessThan(250f), "over its head");
        }

        [Test]
        public void ARowFloatsLowerOverAScramblerOrASwimmerThanAHanger()
        {
            PlayerState seat = new PlayerState(1);
            Assert.That(FinderMarks.HeadOver(seat.ToDict(), 1.6f, 0.8f), Is.EqualTo(1.6f), "on its feet");
            seat.Scrambling = true;
            Assert.That(FinderMarks.HeadOver(seat.ToDict(), 1.6f, 0.8f), Is.EqualTo(0.8f), "on hands and feet");
            seat.Scrambling = false;
            seat.Hang = 3;
            Assert.That(FinderMarks.HeadOver(seat.ToDict(), 1.6f, 0.8f), Is.EqualTo(1.6f), "hanging, upright");
            seat.Hang = 0;
            seat.Body = PlayerState.PlayerBody.Swimming;
            Assert.That(FinderMarks.HeadOver(seat.ToDict(), 1.6f, 0.8f), Is.EqualTo(0.8f), "swimming");
        }

        [Test]
        public void AnArrowAtTheEdgeSlidesAlongItClearOfTheHudsBoxes()
        {
            Rect plate = Rect.MinMaxRect(32f, 300f, 300f, 476f);
            Rect clock = Rect.MinMaxRect(440f, 24f, 560f, 60f);
            FinderMarks.Arrow under = ArrowAt(new Vector2(56f, 444f), new Vector2(-0.6f, 0.8f));
            Assert.That(FinderMarks.Footprint(under).Overlaps(plate), Is.True, "the case: on the plate");
            FinderMarks.Marks moved = FinderMarks.ClearOf(Marks(under), new[] { plate, clock }, Screen);
            FinderMarks.Arrow placed = moved.Arrows[0];
            Rect foot = FinderMarks.Footprint(placed);
            Assert.That(foot.Overlaps(plate) || foot.Overlaps(clock), Is.False, placed.ToString());
            Assert.That(placed.Toward, Is.EqualTo(under.Toward), "still the way to turn");
            bool onEdge = Mathf.Abs(placed.At.x - FinderMarks.EdgeInset) < 0.01f || Mathf.Abs(placed.At.y - (Screen.y - FinderMarks.EdgeInset)) < 0.01f;
            Assert.That(onEdge, Is.True, "still on the edge: " + placed.At);
            Assert.That(Vector2.Distance(placed.At, under.At), Is.LessThan(300f), "the nearest place clear: " + placed.At);

            FinderMarks.Arrow top = ArrowAt(new Vector2(500f, 56f), new Vector2(0f, -1f));
            moved = FinderMarks.ClearOf(Marks(top, top), new[] { clock }, Screen);
            Assert.That(moved.Arrows.Count, Is.EqualTo(2));
            Rect a = FinderMarks.Footprint(moved.Arrows[0]);
            Rect b = FinderMarks.Footprint(moved.Arrows[1]);
            Assert.That(a.Overlaps(clock) || b.Overlaps(clock), Is.False);
            Assert.That(a.Overlaps(b), Is.False, "nor over each other");
        }

        [Test]
        public void AnArrowInViewUnderABoxStandsAsideAndPointsAtIt()
        {
            Rect plate = Rect.MinMaxRect(32f, 300f, 300f, 476f);
            FinderMarks.Arrow free = ArrowAt(new Vector2(600f, 300f), null);
            FinderMarks.Marks kept = FinderMarks.ClearOf(Marks(free), new[] { plate }, Screen);
            Assert.That(kept.Arrows, Is.EqualTo(new[] { free }), "clear: as it was");

            Vector2 bonus = new Vector2(150f, 400f);
            FinderMarks.Marks moved = FinderMarks.ClearOf(Marks(ArrowAt(bonus, null)), new[] { plate }, Screen);
            FinderMarks.Arrow placed = moved.Arrows[0];
            Assert.That(FinderMarks.Footprint(placed).Overlaps(plate), Is.False);
            Assert.That(placed.Toward.HasValue, Is.True, "points at it from aside");
            Assert.That(Vector2.Dot(placed.Toward!.Value, (bonus - placed.At).normalized), Is.GreaterThan(0.999f));
        }

        [Test]
        public void ARowOverABoxIsNotDrawn()
        {
            FinderMarks.Row Row(float x)
            {
                return new FinderMarks.Row(1, new Vector2(x, 200f), 1f, new List<ChargeLook.Band> { new ChargeLook.Band(0, 2), new ChargeLook.Band(1, 1) }, 5f);
            }

            Rect feed = Rect.MinMaxRect(700f, 100f, 1000f, 260f);
            FinderMarks.Marks marks = new FinderMarks.Marks();
            marks.Rows.Add(Row(300f));
            marks.Rows.Add(Row(800f));
            FinderMarks.Marks shown = FinderMarks.ClearOf(marks, new[] { feed }, Screen);
            Assert.That(shown.Rows.ConvertAll(row => row.At.x), Is.EqualTo(new[] { 300f }));
            Rect plate = FinderMarks.RowBox(Row(300f));
            float k = FinderMarks.RowRadius / FinderMarks.BadgeRadius;
            float wide = (2f * FinderMarks.RowRadius * 2f) + ((4f + 10f) * k) + (10f * k);
            Assert.That(plate.width, Is.EqualTo(wide + 8f).Within(1e-3f));
        }

        [Test]
        public void NoFinderShowsNothing()
        {
            FinderMarks.Lying[] lying = { new FinderMarks.Lying(0, new Vector3(0f, 0f, -3f)) };
            FinderMarks.Carrier[] carriers = { new FinderMarks.Carrier(1, new Vector3(0f, 0f, -3f), new[] { 0 }) };
            FinderMarks.Marks none = FinderMarks.Of(Eye(), Vector3.zero, 0, 0, lying, carriers, 30f);
            Assert.That(none.Arrows, Is.Empty);
            Assert.That(none.Rows, Is.Empty);
            FinderMarks.Marks two = FinderMarks.Of(Eye(), Vector3.zero, 0, 2, lying, carriers, 30f);
            Assert.That(two.Arrows.Count, Is.EqualTo(1), "no more arrows than bonuses");
            Assert.That(two.Rows.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// A row over a seat near enough for SeatMarks' chevron and name stands over them, not
        /// on them; one past the chevron's range stands where SeatLift puts it.
        /// </summary>
        [Test]
        public void ARowStandsOverTheChevronAndNameOfASeatNearEnoughForThem()
        {
            Assert.That(FinderLayer.OverMark((float)SeatMarks.ChevronRange + 1f), Is.Zero);
            Assert.That(FinderLayer.OverMark(3f), Is.GreaterThan(SeatMarks.RingRadius + 30f), "over the ring and the name");
            Assert.That(FinderLayer.OverMark(14f), Is.LessThan(FinderLayer.OverMark(3f)), "less as both shrink");

            FinderMarks.Carrier[] plain = { new FinderMarks.Carrier(1, new Vector3(0f, 0f, -5f), new[] { 0 }) };
            FinderMarks.Carrier[] raised = { new FinderMarks.Carrier(1, new Vector3(0f, 0f, -5f), new[] { 0 }, 40f) };
            float at = FinderMarks.Rows(Eye(), Vector3.zero, 0, plain, 30f)[0].At.y;
            Assert.That(FinderMarks.Rows(Eye(), Vector3.zero, 0, raised, 30f)[0].At.y, Is.EqualTo(at - 40f).Within(1e-3f));
        }

        [Test]
        public void TheDistanceIsWholeMetres()
        {
            Assert.That(FinderLayer.Far(12.4f), Is.EqualTo("12 m"));
            Assert.That(FinderLayer.Far(0.6f), Is.EqualTo("1 m"));
        }

        private static FinderMarks.Arrow ArrowAt(Vector2 at, Vector2? toward)
        {
            return new FinderMarks.Arrow(0, 10f, at, toward);
        }

        private static FinderMarks.Marks Marks(params FinderMarks.Arrow[] arrows)
        {
            FinderMarks.Marks marks = new FinderMarks.Marks();
            marks.Arrows.AddRange(arrows);
            return marks;
        }

        private static List<int> KindsOf(List<FinderMarks.Lying> found)
        {
            return found.ConvertAll(lying => lying.Kind);
        }
    }
}
