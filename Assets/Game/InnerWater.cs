using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The water inside her, from the sim and nothing else (D7): each cell's at the world
    /// height the pose has for it (ShipPose.Levels), a flat sheet level with the world
    /// however she lies, cut to the cell's box — where the level stands between its floor
    /// and its ceiling — and to her shell, in one of two paints: shallow where the cell holds
    /// less than Shallow of it at its deepest, and deep — and under a pocket of air, a third that
    /// glows faintly with the sea's light coming up through it (PocketPaint). One sheet a cell, seen from above
    /// only, and while a cell's first water is still running across its floor only as far as
    /// its fronts have run (WaterFronts, FrontMask), never closer than Clear over its floor and
    /// with a lip of white water Lip wide at each front (the Godot game's inner_water); no pour
    /// through an opening,
    /// and a cell full to its ceiling shows nothing of its own.
    /// </summary>
    public sealed class InnerWater
    {
        /// <summary>How long a strip of a cell's sheet is, along her.</summary>
        public const double Step = 0.5;

        /// <summary>How long a strip of a spreading cell's sheet is, along her: how finely its fronts' ends are drawn.</summary>
        public const double Fine = 0.125;

        /// <summary>How far inside her shell a sheet stops.</summary>
        public const double Inset = 0.03;

        /// <summary>A cell with no more water than this over the lowest of its floor is in the shallow paint.</summary>
        public const double Shallow = 0.4;

        /// <summary>How wide the lip of white water at a spreading front is.</summary>
        public const double Lip = 0.3;

        /// <summary>How far over a spreading cell's water its lip lies, so the two never fight.</summary>
        public const double LipLift = 0.004;

        /// <summary>
        /// The least a spreading cell's water stands over the corner of its floor that lies
        /// lowest: its first water is a film the floor's planks would hide.
        /// </summary>
        public const double Clear = 0.008;

        /// <summary>The paints of the sheets: one material each, in this order — shallow, deep, a front's lip, under a pocket.</summary>
        public const int Paints = 4;

        /// <summary>The paint of a front's lip.</summary>
        public const int LipPaint = 2;

        /// <summary>The paint of a cell's water under a pocket of air (SH29): glowing faintly with the sea's light coming up through it.</summary>
        public const int PocketPaint = 3;

        public readonly Mesh Mesh = new Mesh { name = "inner water" };

        private readonly ShipStructure _structure;
        private readonly CellMap _cells;
        /// <summary>What all its cells' water is gathered into, a frame's mesh.</summary>
        private readonly MeshBuilder _all = new MeshBuilder(Paints);

        /// <summary>Per cell, its water as last drawn; and the one a cell is drawn into now.</summary>
        private MeshBuilder[] _each = Array.Empty<MeshBuilder>();
        private bool[] _built = Array.Empty<bool>();
        private MeshBuilder _builder = null!;
        private int _shown;

        /// <summary>
        /// How near the eye — from its box, in metres — a cell's water is drawn again every frame;
        /// one further off is drawn again one frame in Every, in turn with the rest, and kept as it
        /// was drawn between. Her water rises slowly and her turn is all but the same from one
        /// frame to the next: far off, a few frames' lag is not seen, and every cell of a liner
        /// drawn every frame was most of a frame's time.
        /// </summary>
        public const double Near = 30.0;

        public const int Every = 6;

        /// <summary>Each cell's water swinging as she turns (CellSlosh).</summary>
        private readonly CellSlosh _slosh;

        // A spreading cell's fronts (FrontMask.Of), and its spans across her at a strip's ends and middle.
        private readonly List<Vec4> _rects = new List<Vec4>();
        private readonly List<double> _reaches = new List<double>();
        private readonly List<double> _fronts = new List<double>();
        private readonly List<double> _middle = new List<double>();
        private readonly List<double> _whole = new List<double>();
        private readonly List<double> _behind = new List<double>();
        private List<double> _before = new List<double>();
        private List<double> _after = new List<double>();

        /// <summary>Her shell as it is drawn, which her water is held inside of too: none under her counter or past her stem.</summary>
        private readonly HullShape? _shell;

        public InnerWater(ShipStructure structure, HullShape? shell = null)
        {
            _structure = structure;
            _shell = shell;
            _cells = new CellMap(structure);
            _slosh = new CellSlosh(_cells);
            Mesh.MarkDynamic();
        }

        /// <summary>
        /// Draws every cell's water at its level — the world heights a pose has, one per cell —
        /// in the space of a ship standing at a place in the world; a cell the pose has spreading
        /// only as far as its fronts have run, alpha of the way on from the pose before it
        /// (FrontMask). No pose: every cell whole. Drawn at a moment of the match, in seconds,
        /// each cell's water sloshes as she turns (CellSlosh); at none (NaN) it lies level.
        /// </summary>
        public void Show(
            double[] levels, Vector3 shipPosition, Quaternion shipRotation,
            ShipPose? now = null, ShipPose? then = null, double alpha = 1.0, double seconds = double.NaN, Vec3? eye = null)
        {
            if (_each.Length != _cells.Count())
            {
                _each = new MeshBuilder[_cells.Count()];
                _built = new bool[_each.Length];
                for (int cell = 0; cell < _each.Length; cell++)
                {
                    _each[cell] = new MeshBuilder(Paints);
                }
            }

            _shown++;
            _all.Clear();

            // The world's up in her space: a point of hers stands at the height up·p + her origin's.
            Vector3 up = Quaternion.Inverse(shipRotation) * Vector3.up;
            Vec3 upHers = Axes.ToSim(up);
            _slosh.Begin(upHers, (shipRotation * Axes.Point(new Vec3(1.0, 0.0, 0.0))).y, (shipRotation * Axes.Point(new Vec3(0.0, 0.0, 1.0))).y, seconds);
            if (up.y > 0.05f)
            {
                for (int cell = 0; cell < _cells.Count() && cell < levels.Length; cell++)
                {
                    double level = levels[cell] - shipPosition.y;
                    Vector3 sheet = up;

                    // Its slosh is stepped every frame, drawn or not.
                    Vec3 slope = _slosh.Slope(cell, level);
                    _builder = _each[cell];
                    if (eye is Vec3 seen && _built[cell] && (cell + _shown) % Every != 0 && Far(cell, seen))
                    {
                        _all.Append(_builder);
                        continue;
                    }

                    _built[cell] = true;
                    _builder.Clear();
                    if (slope != Vec3.Zero)
                    {
                        // Tilted about the water's middle: (up - slope)·p = level - slope·middle.
                        Core.Aabb box = _cells.BoxOf(cell);
                        Vec3 middle = box.Position + (box.Size * 0.5);
                        sheet = Axes.Point(upHers - slope);
                        level -= slope.Dot(middle);
                    }

                    bool pocket = now != null && cell < now.Pockets.Length && now.Pockets[cell] > 0.0;
                    if (now != null && FrontMask.Of(now, then ?? now, alpha, cell, _rects, _reaches))
                    {
                        Masked(cell, level, sheet, pocket);
                    }
                    else
                    {
                        Sheet(cell, level, sheet, pocket);
                    }

                    _all.Append(_builder);
                }
            }

            _all.Into(Mesh);
        }

        /// <summary>Whether a cell's box lies further than Near from a point of her ship space.</summary>
        private bool Far(int cell, Vec3 eye)
        {
            Core.Aabb box = _cells.BoxOf(cell);
            double x = Math.Max(0.0, Math.Max(box.Position.X - eye.X, eye.X - box.End.X));
            double y = Math.Max(0.0, Math.Max(box.Position.Y - eye.Y, eye.Y - box.End.Y));
            double z = Math.Max(0.0, Math.Max(box.Position.Z - eye.Z, eye.Z - box.End.Z));
            return (x * x) + (y * y) + (z * z) > Near * Near;
        }

        /// <summary>One cell's sheet: strips along her, each from where the water meets one side of the cell to the other.</summary>
        private void Sheet(int cell, double level, Vector3 up, bool pocket)
        {
            Core.Aabb box = _cells.BoxOf(cell);

            // A level under every corner of its floor, or over every corner of its ceiling,
            // meets the cell nowhere: nothing to draw, and nothing to ask of her shell.
            if ((level <= Lowest(box, box.Position.Y + CellMap.Dry, up) || level >= Highest(box, box.End.Y, up)))
            {
                return;
            }

            int strips = Math.Max(1, (int)Math.Ceiling(box.Size.X / Step));
            bool joined = false;
            int paint = pocket ? PocketPaint : Paint(box, level, up);
            Vector3 beforePort = Vector3.zero;
            Vector3 beforeStarboard = Vector3.zero;
            for (int strip = 0; strip <= strips; strip++)
            {
                double bow = box.Position.X + (box.Size.X * strip / strips);
                if (!Across(box, level, up, bow, out double port, out double starboard, out double rest, out double slope))
                {
                    joined = false;
                    continue;
                }

                Vector3 nowPort = Axes.Point(bow, rest + (slope * port), port);
                Vector3 nowStarboard = Axes.Point(bow, rest + (slope * starboard), starboard);
                if (joined)
                {
                    _builder.Quad(paint, beforePort, beforeStarboard, nowStarboard, nowPort, up);
                }

                joined = true;
                beforePort = nowPort;
                beforeStarboard = nowStarboard;
            }
        }

        /// <summary>
        /// A spreading cell's sheet, only where its fronts have run (FrontMask), never closer
        /// than Clear over the lowest of its floor, and over its edge a front's lip.
        /// </summary>
        private void Masked(int cell, double level, Vector3 up, bool pocket)
        {
            Core.Aabb box = _cells.BoxOf(cell);
            level = Math.Max(level, Lowest(box, box.Position.Y + CellMap.Dry, up) + Clear);
            Layer(box, level, up, pocket ? PocketPaint : Paint(box, level, up), 0.0);
            Layer(box, level, up, LipPaint, Lip);
        }

        /// <summary>
        /// One layer of a spreading cell's sheet, the water (lip 0) or its fronts' lip (lip its
        /// width, drawn LipLift over the water): narrow strips along her, each spanning across
        /// her what the layer has at either end, joined to the station before where both have
        /// as many spans, and squared off at the strip's middle where they part or join.
        /// </summary>
        private void Layer(Core.Aabb box, double level, Vector3 up, int paint, double lip)
        {
            int strips = Math.Max(1, (int)Math.Ceiling(box.Size.X / Fine));
            double lift = lip > 0.0 ? LipLift : 0.0;
            int before = Cut(box, level, up, box.Position.X, lip, _before);
            for (int strip = 1; strip <= strips; strip++)
            {
                double from = box.Position.X + (box.Size.X * (strip - 1) / strips);
                double to = box.Position.X + (box.Size.X * strip / strips);
                int after = Cut(box, level, up, to, lip, _after);
                if (before == after)
                {
                    for (int span = 0; span < after; span++)
                    {
                        Strip(paint, level + lift, up, from, _before[2 * span], _before[(2 * span) + 1],
                            to, _after[2 * span], _after[(2 * span) + 1]);
                    }
                }
                else
                {
                    int middle = Cut(box, level, up, (from + to) * 0.5, lip, _middle);
                    for (int span = 0; span < middle; span++)
                    {
                        double low = _middle[2 * span];
                        double high = _middle[(2 * span) + 1];
                        Strip(paint, level + lift, up, from, low, high, to, low, high);
                    }
                }

                before = after;
                List<double> swap = _before;
                _before = _after;
                _after = swap;
            }
        }

        /// <summary>
        /// The spans across her at a station that are wet (Across) and inside one of the cell's
        /// fronts (with a lip, only the last of that width before a front's edge), as pairs
        /// (port, starboard) into spans: how many.
        /// </summary>
        private int Cut(Core.Aabb box, double level, Vector3 up, double bow, double lip, List<double> spans)
        {
            spans.Clear();
            if (!Across(box, level, up, bow, out double port, out double starboard, out _, out _))
            {
                return 0;
            }

            if (lip <= 0.0)
            {
                return Within(bow, port, starboard, 0.0, spans);
            }

            Within(bow, port, starboard, 0.0, _whole);
            Within(bow, port, starboard, lip, _behind);
            return FrontMask.Less(_whole, _behind, spans);
        }

        /// <summary>The fronts' spans at a station, each held back by so much, cut to the wet span between port and starboard.</summary>
        private int Within(double bow, double port, double starboard, double back, List<double> spans)
        {
            spans.Clear();
            FrontMask.Spans(_rects, _reaches, bow, _fronts, back);
            for (int at = 0; at < _fronts.Count; at += 2)
            {
                double low = Math.Max(_fronts[at], port);
                double high = Math.Min(_fronts[at + 1], starboard);
                if (high - low > Inset)
                {
                    spans.Add(low);
                    spans.Add(high);
                }
            }

            return spans.Count / 2;
        }

        /// <summary>A quad of a cell's water on its level, from one station's span across her to another's.</summary>
        private void Strip(
            int paint, double level, Vector3 up,
            double from, double fromPort, double fromStarboard,
            double to, double toPort, double toStarboard)
        {
            _builder.Quad(
                paint,
                OnLevel(level, up, from, fromPort),
                OnLevel(level, up, from, fromStarboard),
                OnLevel(level, up, to, toStarboard),
                OnLevel(level, up, to, toPort),
                up);
        }

        /// <summary>The point of the water's level over ship (bow, starboard).</summary>
        private static Vector3 OnLevel(double level, Vector3 up, double bow, double starboard)
        {
            double rest = (level - (up.z * bow)) / up.y;
            double slope = -up.x / up.y;
            return Axes.Point(bow, rest + (slope * starboard), starboard);
        }

        /// <summary>
        /// Which paint a cell's water is in: shallow while it stands less than Shallow over the
        /// corner of its floor that lies lowest, deep past it.
        /// </summary>
        private static int Paint(Core.Aabb box, double level, Vector3 up)
        {
            return level - Lowest(box, box.Position.Y + CellMap.Dry, up) < Shallow ? 0 : 1;
        }

        /// <summary>How high over her origin, along the world's up, the corner of a cell's floor that lies lowest stands.</summary>
        private static double Lowest(Core.Aabb box, double floor, Vector3 up)
        {
            return Math.Min(
                Math.Min(Height(up, box.Position.X, floor, box.Position.Z), Height(up, box.End.X, floor, box.Position.Z)),
                Math.Min(Height(up, box.Position.X, floor, box.End.Z), Height(up, box.End.X, floor, box.End.Z)));
        }

        /// <summary>How high over her origin, along the world's up, the corner of a cell's ceiling that lies highest stands.</summary>
        private static double Highest(Core.Aabb box, double ceiling, Vector3 up)
        {
            return Math.Max(
                Math.Max(Height(up, box.Position.X, ceiling, box.Position.Z), Height(up, box.End.X, ceiling, box.Position.Z)),
                Math.Max(Height(up, box.Position.X, ceiling, box.End.Z), Height(up, box.End.X, ceiling, box.End.Z)));
        }

        /// <summary>
        /// Where across her a cell's water spans at a station along her: from where it meets one
        /// side of the cell — its floor, its ceiling, her shell — to the other, her local height
        /// of the water over (bow, z) being rest + slope·z; false where it spans nothing.
        /// </summary>
        private bool Across(
            Core.Aabb box, double level, Vector3 up, double bow,
            out double port, out double starboard, out double rest, out double slope)
        {
            double floor = box.Position.Y + CellMap.Dry;
            double ceiling = box.End.Y;
            rest = (level - (up.z * bow)) / up.y;
            slope = -up.x / up.y;
            port = box.Position.Z;
            starboard = box.End.Z;
            if (Math.Abs(slope) < 1e-6)
            {
                if (!(rest > floor && rest < ceiling))
                {
                    return false;
                }
            }
            else
            {
                double atFloor = (floor - rest) / slope;
                double atCeiling = (ceiling - rest) / slope;
                port = Math.Max(port, Math.Min(atFloor, atCeiling));
                starboard = Math.Min(starboard, Math.Max(atFloor, atCeiling));
            }

            double height = rest + (slope * (port + starboard) * 0.5);
            double shellPort = _structure.HalfBreadth(bow, height, -1);
            double shellStarboard = _structure.HalfBreadth(bow, height, 1);
            if (shellPort > 0.0)
            {
                port = Math.Max(port, Inset - shellPort);
            }

            if (shellStarboard > 0.0)
            {
                starboard = Math.Min(starboard, shellStarboard - Inset);
            }

            // Inside her shell as drawn too, which brings her ends in onto a ship's lines (HullShape).
            if (_shell != null)
            {
                double keel = _shell.Keel(bow);
                if (!double.IsNaN(keel) && height < keel)
                {
                    return false;
                }

                double drawnPort = _shell.Breadth(bow, height, -1);
                double drawnStarboard = _shell.Breadth(bow, height, 1);
                if (!double.IsNaN(drawnPort))
                {
                    port = Math.Max(port, Inset - drawnPort);
                }

                if (!double.IsNaN(drawnStarboard))
                {
                    starboard = Math.Min(starboard, drawnStarboard - Inset);
                }
            }

            return starboard - port > Inset;
        }

        /// <summary>How high a point of hers — toward her bow, up, to starboard — stands over her origin along the world's up.</summary>
        private static double Height(Vector3 up, double bow, double height, double starboard)
        {
            return (up.z * bow) + (up.y * height) + (up.x * starboard);
        }
    }
}
