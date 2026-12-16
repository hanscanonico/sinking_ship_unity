using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The Finder's marks through her walls (the Rust game's ADR 0112): points of the world in,
    /// the HUD's pixels out (y down), so they are tested without a screen. The seat whose eyes
    /// the view is in, holding Finds in all (one a Finder), is pointed to that many of the
    /// bonuses nearest its eye, straight-line: one in view by its kind's badge over it with a
    /// chevron down at it and how far, one out of view by the badge EdgeInset in from the
    /// screen's edge on the line from the middle toward it, a chevron beyond it the way to turn
    /// — behind the eye, the side it lies on; straight behind, down. Over every other seat
    /// within the rules' finder_seat_range that holds a bonus and whose head is in view, a row
    /// of its kinds' badges, a tally stroke a copy past one (MostTallies at most), smaller
    /// farther off, the nearest drawn last. None of it covers a box of the HUD (ClearOf).
    /// FinderLayer draws them.
    /// </summary>
    public static class FinderMarks
    {
        /// <summary>Metres over a seat's head its row floats; how big a row is at the range's end.</summary>
        public const float SeatLift = 0.6f;
        public const float FarScale = 0.6f;

        /// <summary>Pixels in from the edge an arrow out of view stands, and an arrow in view may come.</summary>
        public const float EdgeInset = 56f;
        public const float InView = 24f;

        /// <summary>
        /// Pixels as they are drawn: an arrow's badge's radius and how far over its bonus it
        /// stands, the box its distance takes, a row's badges' radius, the HUD's own badges'
        /// (which a row's gaps and tallies are scaled from), and the tallies a row draws at most.
        /// </summary>
        public const float ArrowRadius = 12f;
        public const float ArrowLift = ArrowRadius + 22f;
        public static readonly Vector2 Label = new Vector2(52f, 20f);
        public const float RowRadius = 10f;
        public const float BadgeRadius = 13f;
        public const int MostTallies = 5;

        /// <summary>How high a seat's head is over its feet: standing or hanging, and on hands and feet or swimming.</summary>
        public const float HeadStanding = 1.6f;

        /// <summary>Pixels between the places an arrow is tried at when it would cover a box of the HUD.</summary>
        private const float Nudge = 8f;

        /// <summary>Down the HUD, whose y runs down: the way an arrow to a bonus straight behind points.</summary>
        public static readonly Vector2 Down = new Vector2(0f, 1f);

        /// <summary>What a view's camera makes of the world: its view and projection matrices (the camera's, OpenGL's way round), and the HUD's size in pixels.</summary>
        public readonly struct Eye
        {
            public readonly Matrix4x4 View;
            public readonly Matrix4x4 Projection;
            public readonly Vector2 Size;

            public Eye(Matrix4x4 view, Matrix4x4 projection, Vector2 size)
            {
                View = view;
                Projection = projection;
                Size = size;
            }

            /// <summary>Where a point of the world falls on the HUD, in pixels from its top left; null behind the eye.</summary>
            public Vector2? Project(Vector3 point)
            {
                Vector4 clip = Projection * (View * new Vector4(point.x, point.y, point.z, 1f));
                if (clip.w <= 1e-4f)
                {
                    return null;
                }

                return new Vector2(((clip.x / clip.w) + 1f) * 0.5f * Size.x, (1f - (clip.y / clip.w)) * 0.5f * Size.y);
            }
        }

        /// <summary>A bonus where it is drawn: its kind and the middle of it in the world.</summary>
        public readonly struct Lying
        {
            public readonly int Kind;
            public readonly Vector3 At;

            public Lying(int kind, Vector3 at)
            {
                Kind = kind;
                At = at;
            }
        }

        /// <summary>
        /// Another seat: its head in the world, the kinds it holds, and the pixels its row stands
        /// higher than SeatLift puts it — over the chevron and name SeatMarks draws there.
        /// </summary>
        public readonly struct Carrier
        {
            public readonly int Seat;
            public readonly Vector3 Head;
            public readonly IReadOnlyList<int> Held;
            public readonly float Raise;

            public Carrier(int seat, Vector3 head, IReadOnlyList<int> held, float raise = 0f)
            {
                Seat = seat;
                Head = head;
                Held = held;
                Raise = raise;
            }
        }

        /// <summary>An arrow to a bonus: its kind, how far in metres, where on the HUD, and the way to turn for one out of view (a unit way, y down); null in view.</summary>
        public readonly struct Arrow : IEquatable<Arrow>
        {
            public readonly int Kind;
            public readonly float Distance;
            public readonly Vector2 At;
            public readonly Vector2? Toward;

            public Arrow(int kind, float distance, Vector2 at, Vector2? toward)
            {
                Kind = kind;
                Distance = distance;
                At = at;
                Toward = toward;
            }

            public Arrow Moved(Vector2 at, Vector2? toward)
            {
                return new Arrow(Kind, Distance, at, toward);
            }

            public bool Equals(Arrow other)
            {
                return Kind == other.Kind && Distance.Equals(other.Distance) && At == other.At && Toward == other.Toward;
            }

            public override bool Equals(object? other)
            {
                return other is Arrow arrow && Equals(arrow);
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(Kind, Distance, At, Toward);
            }

            public override string ToString()
            {
                return "arrow " + Kind + " at " + At + (Toward.HasValue ? " toward " + Toward.Value : " in view");
            }
        }

        /// <summary>A row over a seat: the middle of its foot on the HUD, the share of its size it is drawn at, its bands, and how far it is in metres.</summary>
        public readonly struct Row
        {
            public readonly int Seat;
            public readonly Vector2 At;
            public readonly float Shrink;
            public readonly List<ChargeLook.Band> Bands;
            public readonly float Distance;

            public Row(int seat, Vector2 at, float shrink, List<ChargeLook.Band> bands, float distance)
            {
                Seat = seat;
                At = at;
                Shrink = shrink;
                Bands = bands;
                Distance = distance;
            }
        }

        /// <summary>The marks of a frame: arrows first, then rows, each list in the order it is drawn.</summary>
        public sealed class Marks
        {
            public readonly List<Arrow> Arrows = new List<Arrow>();
            public readonly List<Row> Rows = new List<Row>();
        }

        /// <summary>How many arrows a seat holding these kinds is shown: the finds of every copy it holds; none for a kind the rules have not.</summary>
        public static int Finds(IEnumerable<int> held, IReadOnlyList<BonusKind> kinds)
        {
            int finds = 0;
            foreach (int kind in held)
            {
                if (kind >= 0 && kind < kinds.Count)
                {
                    finds += Math.Max(0, kinds[kind].Finds);
                }
            }

            return finds;
        }

        /// <summary>How high over its feet a seat's head is: crawl's on hands and feet (a scramble, the Rust game's ADR 0106) or swimming; a hanger climbs upright, so stands.</summary>
        public static float HeadOver(Dictionary<string, object> entry, float standing, float crawl)
        {
            bool swimming = (PlayerState.PlayerBody)(int)entry["state"] == PlayerState.PlayerBody.Swimming;
            bool scrambling = (bool)entry["scrambling"] && (int)entry["hang"] == 0;
            return swimming || scrambling ? crawl : standing;
        }

        /// <summary>The so many bonuses nearest a point, nearest first; of two as near, the first listed.</summary>
        public static List<Lying> Nearest(Vector3 from, IReadOnlyList<Lying> lying, int count)
        {
            List<(float Distance, int At)> by = new List<(float, int)>();
            for (int at = 0; at < lying.Count; at++)
            {
                by.Add((Vector3.Distance(lying[at].At, from), at));
            }

            by.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.At.CompareTo(b.At));
            List<Lying> nearest = new List<Lying>();
            for (int at = 0; at < by.Count && at < count; at++)
            {
                nearest.Add(lying[by[at].At]);
            }

            return nearest;
        }

        /// <summary>The arrow to a bonus: over it in view; out of view, at the edge on the line from the screen's middle toward it.</summary>
        public static Arrow ArrowTo(Eye eye, Vector3 from, Lying bonus)
        {
            float distance = Vector3.Distance(bonus.At, from);
            Vector2 size = eye.Size;
            Vector2? seen = eye.Project(bonus.At);
            if (seen.HasValue)
            {
                Vector2 at = seen.Value;
                if (at.x >= InView && at.y >= InView && at.x <= size.x - InView && at.y <= size.y - InView)
                {
                    return new Arrow(bonus.Kind, distance, at, null);
                }
            }

            // From the camera's axes, so a bonus behind still points to its side; straight behind, down.
            Vector3 there = eye.View.MultiplyPoint3x4(bonus.At);
            Vector2 way = new Vector2(there.x * eye.Projection.m00 * size.x, -there.y * eye.Projection.m11 * size.y);
            Vector2 toward = way.sqrMagnitude > 1e-12f ? way.normalized : Down;
            Vector2 half = Vector2.Max((size * 0.5f) - (Vector2.one * EdgeInset), Vector2.zero);
            bool across = Mathf.Abs(toward.x) > 1e-6f;
            bool upDown = Mathf.Abs(toward.y) > 1e-6f;
            float reach = across && upDown
                ? Mathf.Min(half.x / Mathf.Abs(toward.x), half.y / Mathf.Abs(toward.y))
                : across ? half.x / Mathf.Abs(toward.x) : half.y / Mathf.Max(Mathf.Abs(toward.y), 1e-6f);
            return new Arrow(bonus.Kind, distance, (size * 0.5f) + (toward * reach), toward);
        }

        /// <summary>
        /// A row over each other seat holding a bonus within range (the rules' finder_seat_range,
        /// metres) whose head is in view, farthest first so the nearest draws over.
        /// </summary>
        public static List<Row> Rows(Eye eye, Vector3 from, int eyes, IReadOnlyList<Carrier> carriers, float range)
        {
            List<Row> rows = new List<Row>();
            foreach (Carrier carrier in carriers)
            {
                if (carrier.Seat == eyes || carrier.Held.Count == 0)
                {
                    continue;
                }

                float distance = Vector3.Distance(carrier.Head, from);
                if (distance > range)
                {
                    continue;
                }

                Vector2? seen = eye.Project(carrier.Head + (Vector3.up * SeatLift));
                if (!seen.HasValue)
                {
                    continue;
                }

                Vector2 at = seen.Value - new Vector2(0f, carrier.Raise);
                if (at.x < -40f || at.x > eye.Size.x + 40f || at.y < 0f || at.y > eye.Size.y)
                {
                    continue;
                }

                float shrink = 1f - ((1f - FarScale) * (range > 0f ? distance / range : 0f));
                rows.Add(new Row(carrier.Seat, at, shrink, ChargeLook.Bands(carrier.Held), distance));
            }

            rows.Sort((a, b) => a.Distance != b.Distance ? b.Distance.CompareTo(a.Distance) : a.Seat.CompareTo(b.Seat));
            return rows;
        }

        /// <summary>Every mark of a frame for a seat with so many finds: nothing without one.</summary>
        public static Marks Of(
            Eye eye, Vector3 from, int eyes, int finds, IReadOnlyList<Lying> lying, IReadOnlyList<Carrier> carriers, float range)
        {
            Marks marks = new Marks();
            if (finds <= 0)
            {
                return marks;
            }

            foreach (Lying bonus in Nearest(from, lying, finds))
            {
                marks.Arrows.Add(ArrowTo(eye, from, bonus));
            }

            marks.Rows.AddRange(Rows(eye, from, eyes, carriers, range));
            return marks;
        }

        /// <summary>The box an arrow takes as FinderLayer draws it: its badge, its chevron and its distance.</summary>
        public static Rect Footprint(Arrow arrow)
        {
            if (!arrow.Toward.HasValue)
            {
                Vector2 badge = arrow.At - new Vector2(0f, ArrowLift);
                return Rect.MinMaxRect(
                    badge.x - ArrowRadius - 2f,
                    badge.y - ArrowRadius - 2f,
                    badge.x + ArrowRadius + 6f + Label.x,
                    arrow.At.y + 2f);
            }

            Vector2 toward = arrow.Toward.Value;
            float reach = ArrowRadius + 14f;
            float half = ((Mathf.Abs(toward.x) * Label.x) + (Mathf.Abs(toward.y) * Label.y)) * 0.5f;
            Vector2 label = arrow.At - (toward * (ArrowRadius + 6f + half));
            return Joined(Centred(arrow.At, Vector2.one * reach), Centred(label, Label * 0.5f));
        }

        /// <summary>The box a row's plate covers as FinderLayer draws it: a badge a kind, its tallies, the gaps between.</summary>
        public static Rect RowBox(Row row)
        {
            float radius = RowRadius * row.Shrink;
            float wide = RowWidth(row.Bands, radius);
            return Rect.MinMaxRect(
                row.At.x - (wide * 0.5f) - 4f,
                row.At.y - (radius * 2f) - 3f,
                row.At.x + (wide * 0.5f) + 4f,
                row.At.y + 3f);
        }

        /// <summary>How wide a row of badges of so wide a radius is: a disc a kind, its tallies past one copy, and a gap between each two.</summary>
        public static float RowWidth(IReadOnlyList<ChargeLook.Band> bands, float radius)
        {
            float scale = radius / BadgeRadius;
            float wide = 0f;
            foreach (ChargeLook.Band band in bands)
            {
                float tally = band.Copies > 1 ? (4f + (Math.Min(band.Copies, MostTallies) * 5f)) * scale : 0f;
                wide += (radius * 2f) + tally + (10f * scale);
            }

            return bands.Count == 0 ? 0f : wide - (10f * scale);
        }

        /// <summary>
        /// The marks clear of the HUD's boxes, on a screen so big: an arrow at the edge over a box
        /// slides along the edge's frame to the nearest place clear, still pointing the way to
        /// turn; one in view stands aside to the nearest place clear and points at its bonus from
        /// there; arrows keep clear of each other alike; one with nowhere clear is not drawn, nor
        /// is a row over a box.
        /// </summary>
        public static Marks ClearOf(Marks marks, IReadOnlyList<Rect> keep, Vector2 screen)
        {
            Marks clear = new Marks();
            List<Rect> taken = new List<Rect>(keep);
            foreach (Arrow arrow in marks.Arrows)
            {
                Arrow? placed = null;
                if (Clear(arrow, taken, screen))
                {
                    placed = arrow;
                }
                else
                {
                    foreach (Arrow tried in arrow.Toward.HasValue ? AlongEdge(arrow, screen) : Aside(arrow, screen))
                    {
                        if (Clear(tried, taken, screen))
                        {
                            placed = tried;
                            break;
                        }
                    }
                }

                if (placed.HasValue)
                {
                    taken.Add(Footprint(placed.Value));
                    clear.Arrows.Add(placed.Value);
                }
            }

            foreach (Row row in marks.Rows)
            {
                Rect box = RowBox(row);
                if (!keep.Exists(kept => kept.Overlaps(box)))
                {
                    clear.Rows.Add(row);
                }
            }

            return clear;
        }

        private static bool Exists(this IReadOnlyList<Rect> boxes, Predicate<Rect> match)
        {
            foreach (Rect box in boxes)
            {
                if (match(box))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Clear(Arrow arrow, List<Rect> taken, Vector2 screen)
        {
            Rect foot = Footprint(arrow);
            return foot.xMin >= 0f && foot.yMin >= 0f && foot.xMax <= screen.x && foot.yMax <= screen.y
                && !taken.Exists(box => box.Overlaps(foot));
        }

        /// <summary>Places along the edge's frame, nearest the arrow's own first, either way round in turn, pointing as it did.</summary>
        private static IEnumerable<Arrow> AlongEdge(Arrow arrow, Vector2 screen)
        {
            Vector2 low = Vector2.one * EdgeInset;
            Vector2 high = Vector2.Max(screen - low, low);
            Vector2 size = high - low;
            float round = 2f * (size.x + size.y);
            if (round <= 0f)
            {
                yield break;
            }

            // Where on the frame's round a point stands, clockwise from its top left, and back.
            Vector2 at = Vector2.Max(Vector2.Min(arrow.At, high), low) - low;
            float start = at.y <= 0f ? at.x
                : at.x >= size.x ? size.x + at.y
                : at.y >= size.y ? size.x + size.y + (size.x - at.x)
                : (2f * size.x) + size.y + (size.y - at.y);
            int steps = (int)(round * 0.5f / Nudge);
            for (int step = 1; step <= steps; step++)
            {
                foreach (float off in new[] { step * Nudge, -step * Nudge })
                {
                    yield return arrow.Moved(low + OnFrame(start + off, size, round), arrow.Toward);
                }
            }
        }

        private static Vector2 OnFrame(float along, Vector2 size, float round)
        {
            float t = along % round;
            if (t < 0f)
            {
                t += round;
            }

            if (t < size.x)
            {
                return new Vector2(t, 0f);
            }

            if (t < size.x + size.y)
            {
                return new Vector2(size.x, t - size.x);
            }

            if (t < (2f * size.x) + size.y)
            {
                return new Vector2(size.x - (t - size.x - size.y), size.y);
            }

            return new Vector2(0f, size.y - (t - (2f * size.x) - size.y));
        }

        /// <summary>Places round an arrow in view, nearest first, each pointing back at its bonus.</summary>
        private static IEnumerable<Arrow> Aside(Arrow arrow, Vector2 screen)
        {
            // Up the HUD first, then down, left, right and the four diagonals.
            Vector2[] ways =
            {
                -Down, Down, Vector2.left, Vector2.right,
                new Vector2(-1f, -1f).normalized, new Vector2(1f, -1f).normalized,
                new Vector2(-1f, 1f).normalized, new Vector2(1f, 1f).normalized,
            };

            int steps = (int)(Mathf.Max(screen.x, screen.y) / Nudge);
            for (int step = 1; step <= steps; step++)
            {
                foreach (Vector2 way in ways)
                {
                    Vector2 at = arrow.At + (way * (step * Nudge));
                    Vector2 back = arrow.At - at;
                    yield return arrow.Moved(at, back.sqrMagnitude > 1e-12f ? back.normalized : Down);
                }
            }
        }

        private static Rect Centred(Vector2 middle, Vector2 half)
        {
            return Rect.MinMaxRect(middle.x - half.x, middle.y - half.y, middle.x + half.x, middle.y + half.y);
        }

        private static Rect Joined(Rect one, Rect other)
        {
            return Rect.MinMaxRect(
                Mathf.Min(one.xMin, other.xMin), Mathf.Min(one.yMin, other.yMin), Mathf.Max(one.xMax, other.xMax), Mathf.Max(one.yMax, other.yMax));
        }
    }
}
