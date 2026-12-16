using System.Collections.Generic;
using System.Globalization;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The Finder's marks on the HUD (the Rust game's ADR 0112), frame by frame from the eye
    /// the view is in — the seat's own, or the seat followed when watching; none flying free —:
    /// for a seat holding a Finder, an arrow to each of the bonuses nearest it, through decks
    /// and walls, and over every other seat near enough a row of badges of what it carries;
    /// none of it over a box of the HUD (FinderMarks.ClearOf). Where they go is FinderMarks';
    /// this draws them, badges by BonusIcons, distances as labels, as SeatMarks draws its own.
    /// </summary>
    public sealed class FinderLayer
    {
        /// <summary>The plate under a row, as the HUD's readouts'.</summary>
        public static readonly Color Plate = new Color(0.06f, 0.09f, 0.13f, 0.55f);

        private static readonly Color Ink = new Color(0.06f, 0.09f, 0.13f, 0.9f);

        private readonly VisualElement _layer;
        private readonly List<Label> _labels = new List<Label>();
        private readonly List<FinderMarks.Lying> _lying = new List<FinderMarks.Lying>();
        private readonly List<FinderMarks.Carrier> _carriers = new List<FinderMarks.Carrier>();
        private FinderMarks.Marks _shown = new FinderMarks.Marks();
        private IReadOnlyList<BonusKind> _kinds = new List<BonusKind>();

        public FinderLayer(VisualElement layer)
        {
            _layer = layer;
            _layer.generateVisualContent += Draw;
        }

        /// <summary>The marks drawn this frame: the tests' and the captures' look.</summary>
        public FinderMarks.Marks Shown => _shown;

        /// <summary>
        /// The marks of this frame, from the eyes the view is in, through a camera: the bonuses
        /// as LooseView draws them, every seat's feet as MatchView drew them, and the HUD's boxes
        /// on the layer to keep clear of.
        /// </summary>
        public void Show(MatchLoop loop, MatchView view, MatchSim sim, Camera? camera, IReadOnlyList<(int Kind, Vector3 At)> bonuses, IReadOnlyList<Rect> keep)
        {
            Dictionary<string, object> snapshot = loop.Current;
            BonusRules? rules = sim.Config.BonusRules;
            int eyes = view.EyeSeatShown;
            List<Dictionary<string, object>>? seats = snapshot.TryGetValue("seats", out object? listed) ? (List<Dictionary<string, object>>)listed : null;
            _carriers.Clear();
            int finds = 0;
            if (rules != null && seats != null && eyes >= 0 && eyes < seats.Count && !(bool)seats[eyes]["out"])
            {
                finds = FinderMarks.Finds((List<int>)seats[eyes]["bonuses"], rules.Kinds);
                float crawl = (float)sim.Config.Rules.CrawlHeight;
                Vector3 from = camera != null ? camera.transform.position : Vector3.zero;
                foreach (Dictionary<string, object> entry in seats)
                {
                    int seat = (int)entry["seat"];
                    if (finds > 0 && !(bool)entry["out"])
                    {
                        Vector3 feet = view.FeetDrawn(seat);
                        Vector3 head = feet + (Vector3.up * FinderMarks.HeadOver(entry, FinderMarks.HeadStanding, crawl));
                        _carriers.Add(new FinderMarks.Carrier(seat, head, (List<int>)entry["bonuses"], OverMark(Vector3.Distance(head, from))));
                    }
                }
            }

            Lay(camera, rules, eyes, finds, bonuses, keep);
        }

        /// <summary>
        /// The pixels a row over a seat so far from the eye stands higher, to clear the chevron,
        /// ring and name SeatMarks draws over a seat within its ChevronRange (at the same height
        /// over its head, give or take a hand); none past it.
        /// </summary>
        public static float OverMark(float distance)
        {
            if (distance > SeatMarks.ChevronRange)
            {
                return 0f;
            }

            float shrink = Mathf.Lerp(1f, SeatMarks.FarScale, (float)(distance / SeatMarks.ChevronRange));
            return (SeatMarks.RingRadius + 34f) * shrink;
        }

        /// <summary>
        /// The marks of a picture's people (MatchView.Staged), seen through a camera by eyes of
        /// no seat's that hold so many finds: each person a seat of its index, its head over its
        /// feet as it is posed.
        /// </summary>
        public void ShowStaged(
            MatchView view, MatchSim sim, Camera? camera, int finds, IReadOnlyList<SeatFigures.Staged> people, IReadOnlyList<(int Kind, Vector3 At)> bonuses, IReadOnlyList<Rect> keep)
        {
            _carriers.Clear();
            float crawl = (float)sim.Config.Rules.CrawlHeight;
            for (int seat = 0; seat < people.Count && view.Ship != null; seat++)
            {
                SeatFigures.Staged one = people[seat];
                bool low = one.Move == FigureMove.Crawl || one.Move == FigureMove.Swim || one.Move == FigureMove.Tread;
                Vector3 feet = view.Ship.TransformPoint(Axes.Point(one.Feet));
                _carriers.Add(new FinderMarks.Carrier(seat, feet + (Vector3.up * (low ? crawl : FinderMarks.HeadStanding)), one.Bonuses));
            }

            Lay(camera, sim.Config.BonusRules, -1, finds, bonuses, keep);
        }

        /// <summary>The marks laid for eyes holding so many finds, clear of the HUD's boxes; none without a Finder, a camera or the rules' kinds.</summary>
        private void Lay(Camera? camera, BonusRules? rules, int eyes, int finds, IReadOnlyList<(int Kind, Vector3 At)> bonuses, IReadOnlyList<Rect> keep)
        {
            _shown = new FinderMarks.Marks();
            if (camera != null && rules != null && finds > 0 && _layer.panel != null)
            {
                _kinds = rules.Kinds;
                _lying.Clear();
                foreach ((int kind, Vector3 at) in bonuses)
                {
                    _lying.Add(new FinderMarks.Lying(kind, at));
                }

                Vector2 size = _layer.contentRect.size;
                FinderMarks.Eye eye = new FinderMarks.Eye(camera.worldToCameraMatrix, camera.projectionMatrix, size);
                FinderMarks.Marks marks = FinderMarks.Of(
                    eye, camera.transform.position, eyes, finds, _lying, _carriers, (float)rules.FinderSeatRange);
                _shown = FinderMarks.ClearOf(marks, keep, size);
            }

            Distances(_shown.Arrows);
            _layer.MarkDirtyRepaint();
        }

        /// <summary>A label of how far each arrow's bonus is, beside its badge in view and inside it at the edge; the rest hidden.</summary>
        private void Distances(List<FinderMarks.Arrow> arrows)
        {
            for (int index = 0; index < _labels.Count || index < arrows.Count; index++)
            {
                if (index >= _labels.Count)
                {
                    Label made = new Label { pickingMode = PickingMode.Ignore };
                    made.AddToClassList("finder-far");
                    _layer.Add(made);
                    _labels.Add(made);
                }

                Label far = _labels[index];
                bool used = index < arrows.Count;
                far.EnableInClassList("hidden", !used);
                if (!used)
                {
                    continue;
                }

                FinderMarks.Arrow arrow = arrows[index];
                Vector2 box = FinderMarks.Label;
                Vector2 middle;
                if (arrow.Toward.HasValue)
                {
                    Vector2 toward = arrow.Toward.Value;
                    float half = ((Mathf.Abs(toward.x) * box.x) + (Mathf.Abs(toward.y) * box.y)) * 0.5f;
                    middle = arrow.At - (toward * (FinderMarks.ArrowRadius + 6f + half));
                    far.EnableInClassList("finder-far-beside", false);
                }
                else
                {
                    Vector2 badge = arrow.At - new Vector2(0f, FinderMarks.ArrowLift);
                    middle = badge + new Vector2(FinderMarks.ArrowRadius + 6f + (box.x * 0.5f), 0f);
                    far.EnableInClassList("finder-far-beside", true);
                }

                far.text = Far(arrow.Distance);
                far.style.left = middle.x - (box.x * 0.5f);
                far.style.top = middle.y - (box.y * 0.5f);
            }
        }

        /// <summary>How far a bonus is, in whole metres: a number and a unit every language writes alike.</summary>
        public static string Far(float metres)
        {
            return Mathf.Round(metres).ToString("0", CultureInfo.InvariantCulture) + " m";
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D paint = context.painter2D;
            foreach (FinderMarks.Row row in _shown.Rows)
            {
                float radius = FinderMarks.RowRadius * row.Shrink;
                Rect plate = FinderMarks.RowBox(row);
                Rounded(paint, plate, radius);
                paint.fillColor = Plate;
                paint.Fill();
                DrawRow(paint, row.Bands, new Vector2(plate.xMin + 4f, row.At.y - radius), radius);
            }

            foreach (FinderMarks.Arrow arrow in _shown.Arrows)
            {
                if (arrow.Kind < 0 || arrow.Kind >= _kinds.Count)
                {
                    continue;
                }

                BonusKind kind = _kinds[arrow.Kind];
                Color mark = Mark(kind);
                Vector2 centre;
                Vector2[] head;
                if (arrow.Toward.HasValue)
                {
                    // At the edge: its badge, a chevron beyond it the way to turn.
                    Vector2 toward = arrow.Toward.Value;
                    centre = arrow.At;
                    Vector2 across = new Vector2(-toward.y, toward.x) * 8f;
                    Vector2 tip = centre + (toward * (FinderMarks.ArrowRadius + 14f));
                    Vector2 root = centre + (toward * (FinderMarks.ArrowRadius + 5f));
                    head = new[] { root + across, tip, root - across };
                }
                else
                {
                    // Over the bonus: its badge, a chevron down at it.
                    centre = arrow.At - new Vector2(0f, FinderMarks.ArrowLift);
                    Vector2 tip = arrow.At - new Vector2(0f, 6f);
                    head = new[] { tip + new Vector2(-7f, -8f), tip, tip + new Vector2(7f, -8f) };
                }

                Chevron(paint, head, 5f, Ink);
                Chevron(paint, head, 3f, mark);
                BonusIcons.Draw(paint, kind.Icon, centre, FinderMarks.ArrowRadius, mark);
            }
        }

        /// <summary>A row of badges from its left end's middle, each its kind's icon in its mark with a tally stroke a copy past one (MostTallies at most), at a radius.</summary>
        private void DrawRow(Painter2D paint, List<ChargeLook.Band> bands, Vector2 leftMiddle, float radius)
        {
            float scale = radius / FinderMarks.BadgeRadius;
            float x = leftMiddle.x + radius;
            float y = leftMiddle.y;
            foreach (ChargeLook.Band band in bands)
            {
                if (band.Kind < 0 || band.Kind >= _kinds.Count)
                {
                    continue;
                }

                BonusKind kind = _kinds[band.Kind];
                Color mark = Mark(kind);
                BonusIcons.Draw(paint, kind.Icon, new Vector2(x, y), radius, mark);
                x += radius;
                if (band.Copies > 1)
                {
                    int shown = Mathf.Min(band.Copies, FinderMarks.MostTallies);
                    paint.strokeColor = mark;
                    paint.lineWidth = 2f * scale;
                    for (int tally = 0; tally < shown; tally++)
                    {
                        float tx = x + ((4f + (tally * 5f)) * scale);
                        paint.BeginPath();
                        paint.MoveTo(new Vector2(tx, y - (7f * scale)));
                        paint.LineTo(new Vector2(tx, y + (7f * scale)));
                        paint.Stroke();
                    }

                    x += (4f + (shown * 5f)) * scale;
                }

                x += (10f * scale) + radius;
            }
        }

        private static Color Mark(BonusKind kind)
        {
            return new Color((float)kind.Mark.X, (float)kind.Mark.Y, (float)kind.Mark.Z, (float)kind.Mark.W);
        }

        private static void Chevron(Painter2D paint, Vector2[] head, float width, Color colour)
        {
            paint.strokeColor = colour;
            paint.lineWidth = width;
            paint.lineJoin = LineJoin.Round;
            paint.lineCap = LineCap.Round;
            paint.BeginPath();
            paint.MoveTo(head[0]);
            paint.LineTo(head[1]);
            paint.LineTo(head[2]);
            paint.Stroke();
        }

        /// <summary>A rectangle's path with its corners rounded so wide, at most half its height.</summary>
        private static void Rounded(Painter2D paint, Rect box, float corner)
        {
            float r = Mathf.Min(corner, box.height * 0.5f, box.width * 0.5f);
            paint.BeginPath();
            paint.MoveTo(new Vector2(box.xMin + r, box.yMin));
            paint.LineTo(new Vector2(box.xMax - r, box.yMin));
            paint.ArcTo(new Vector2(box.xMax, box.yMin), new Vector2(box.xMax, box.yMin + r), r);
            paint.LineTo(new Vector2(box.xMax, box.yMax - r));
            paint.ArcTo(new Vector2(box.xMax, box.yMax), new Vector2(box.xMax - r, box.yMax), r);
            paint.LineTo(new Vector2(box.xMin + r, box.yMax));
            paint.ArcTo(new Vector2(box.xMin, box.yMax), new Vector2(box.xMin, box.yMax - r), r);
            paint.LineTo(new Vector2(box.xMin, box.yMin + r));
            paint.ArcTo(new Vector2(box.xMin, box.yMin), new Vector2(box.xMin + r, box.yMin), r);
            paint.ClosePath();
        }
    }
}
