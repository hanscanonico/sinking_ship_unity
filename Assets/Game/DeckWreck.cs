using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A deck the schedule collapses, drawn to break as it lands (the Godot game's DeckWreck).
    /// Whole, it is a rim Rim wide round its edge — what stands on the walls under it — and,
    /// inside, three shards split on jagged lines. Once it starts to fall the rim is gone and
    /// the walls' tops show torn plank ends; as it lands the shards come apart: the after one
    /// lies flat on the floor, tipped up to starboard, the two forward ones lie tipped up onto
    /// it, with loose planks among them. Wherever it lands it lies within a plank of the floor
    /// beneath, inside the room under it and clear of its walls, so a body walking there
    /// treads on wreckage rather than through a deck (the rules have only the floor there now).
    /// Her decks are drawn without beams under them (ShipDrawing.Platform), so the Godot
    /// game's beams and the beam lying broken across the wreck are not; its fresh wood is a
    /// worn plank's paint (ShipPaint.Tread). In her ship space, in the sim's axes until Axes
    /// turns each point: StructureView hangs each piece and poses it.
    /// </summary>
    public sealed class DeckWreck
    {
        /// <summary>The rim over the walls; how far the shards keep in along x from the after wall and from the forward one, and how far apart they draw along z.</summary>
        public const double Rim = 0.2;
        public static readonly Vec2 Slide = new Vec2(0.01, 0.15);
        public const double Gap = 0.07;

        /// <summary>The jagged breaks: a tooth every Tooth along them, standing out up to Jag.</summary>
        public const double Tooth = 0.22;
        public const double Jagged = 0.07;

        /// <summary>How far each shard tips up across the ship (after, forward port, forward starboard), and how far the forward ones clear the after one as they ride up onto it.</summary>
        public static readonly Vec3 Tips = new Vec3(0.03, 0.015, 0.015);
        public const double RideClear = 0.01;

        /// <summary>Splinters off a break: one every Splinter apart or so, up to SplinterReach out; a torn end on a wall's top droops up to Droop.</summary>
        public const double Splinter = 0.22;
        public const double SplinterReach = 0.18;
        public const double Droop = 0.25;

        /// <summary>How far into the fall (0…1) the shards begin to come apart.</summary>
        public const double BreakAt = 0.5;

        /// <summary>How deep a deck is drawn: its planks and the plating under them.</summary>
        public const double Plank = ShipDrawing.DeckThickness;

        private readonly ShipPlatform _platform;
        private readonly Rect2 _inner;
        private readonly List<List<Vec2>> _outlines = new List<List<Vec2>>();
        private readonly List<List<List<Vec2>>> _breaks = new List<List<List<Vec2>>>();
        private readonly List<Transform3D> _rests = new List<Transform3D>();
        private readonly List<Vec2> _middles = new List<Vec2>();

        public DeckWreck(ShipPlatform platform)
        {
            _platform = platform;
            Rect2 area = platform.Area;
            double left = area.Position.X + Rim;
            double right = area.End.X - Rim;
            double top = area.Position.Y + Rim + Gap;
            double bottom = area.End.Y - Rim - Gap;
            _inner = new Rect2(left, top, right - left, bottom - top);
            Breaks = right - left > 0.0 && bottom - top > 0.0;
            if (!Breaks)
            {
                return;
            }

            List<Vec2> across = Across(_inner);
            int junction = across.Count / 2;
            List<Vec2> along = Along(_inner, across[junction]);
            List<Vec2> after = new List<Vec2> { new Vec2(left, top) };
            after.AddRange(across);
            after.Add(new Vec2(left, bottom));
            List<Vec2> port = new List<Vec2> { across[0], new Vec2(right, top) };
            for (int index = along.Count - 1; index >= 0; index--)
            {
                port.Add(along[index]);
            }

            for (int index = junction - 1; index > 0; index--)
            {
                port.Add(across[index]);
            }

            List<Vec2> starboard = new List<Vec2>(along) { new Vec2(right, bottom) };
            for (int index = across.Count - 1; index > junction; index--)
            {
                starboard.Add(across[index]);
            }

            double reach = double.NegativeInfinity;
            foreach (Vec2 point in across)
            {
                reach = Math.Max(reach, point.X);
            }

            _outlines.Add(after);
            _outlines.Add(port);
            _outlines.Add(starboard);
            for (int index = 0; index < _outlines.Count; index++)
            {
                _rests.Add(Rest(index, _outlines[index], reach + Slide.X));
                _breaks.Add(index == 0 ? new List<List<Vec2>> { across } : new List<List<Vec2>> { across, along });
            }
        }

        /// <summary>Whether it is big enough to break up; too small, it falls whole.</summary>
        public bool Breaks { get; }

        /// <summary>Its shards' outlines in her ship plane: after, forward port, forward starboard.</summary>
        public IReadOnlyList<List<Vec2>> Outlines => _outlines;

        /// <summary>Where each shard comes to rest, in the falling deck's frame (StructureView.Wrecked).</summary>
        public IReadOnlyList<Transform3D> Rests => _rests;

        /// <summary>How far apart (0…1) the shards have come by a share of the way down.</summary>
        public static double Apart(double fallen)
        {
            double share = SimMath.Clamp((fallen - BreakAt) / (1.0 - BreakAt), 0.0, 1.0);
            return share * share * (3.0 - (2.0 * share));
        }

        /// <summary>The rim, as four strips round the shards: planks over the plating, as a deck is drawn.</summary>
        public void DrawRim(MeshBuilder mesh)
        {
            Rect2 area = _platform.Area;
            if (!Breaks)
            {
                ShipDrawing.Platform(mesh, _platform);
                return;
            }

            Rect2[] strips =
            {
                new Rect2(area.Position.X, area.Position.Y, area.Size.X, _inner.Position.Y - area.Position.Y),
                new Rect2(area.Position.X, _inner.End.Y, area.Size.X, area.End.Y - _inner.End.Y),
                new Rect2(area.Position.X, _inner.Position.Y, _inner.Position.X - area.Position.X, _inner.Size.Y),
                new Rect2(_inner.End.X, _inner.Position.Y, area.End.X - _inner.End.X, _inner.Size.Y),
            };
            foreach (Rect2 strip in strips)
            {
                mesh.Box(
                    (int)ShipPaint.Ceiling,
                    (int)ShipPaint.Deck,
                    Axes.Point(strip.Position.X, _platform.Height - Plank, strip.Position.Y),
                    Axes.Point(strip.End.X, _platform.Height, strip.End.Y));
            }
        }

        /// <summary>
        /// One shard: planks on top, the plating under, its edges plating but those on its
        /// breaks — fresh wood —, and the splinters standing out of those, which lie inside the
        /// shard beside it till they come apart.
        /// </summary>
        public void DrawShard(MeshBuilder mesh, int index)
        {
            List<Vec2> outline = _outlines[index];
            double top = _platform.Height;
            double under = top - Plank;
            foreach ((int a, int b, int c) in Triangulate(outline))
            {
                mesh.Triangle((int)ShipPaint.Deck, Corner(outline[a], top), Corner(outline[b], top), Corner(outline[c], top), Vector3.up);
                mesh.Triangle((int)ShipPaint.Ceiling, Corner(outline[a], under), Corner(outline[b], under), Corner(outline[c], under), Vector3.down);
            }

            Vec2 middle = Middle(outline);
            for (int edge = 0; edge < outline.Count; edge++)
            {
                Vec2 a = outline[edge];
                Vec2 b = outline[(edge + 1) % outline.Count];
                Vec2 normal = new Vec2(b.Y - a.Y, a.X - b.X);
                if (normal.Dot(a - middle) < 0.0)
                {
                    normal = normal * -1.0;
                }

                int paint = OnBreaks(a, b, _breaks[index]) ? (int)ShipPaint.Tread : (int)ShipPaint.Ceiling;
                mesh.Quad(paint, Corner(a, under), Corner(b, under), Corner(b, top), Corner(a, top), Axes.Point(new Vec3(normal.X, 0.0, normal.Y)));
            }

            Splinters(mesh, index);
        }

        /// <summary>Loose planks lying on the shards as they come to rest.</summary>
        public void DrawLoose(MeshBuilder mesh)
        {
            double top = _platform.Height;
            double[] turns = { 0.5, -0.9, 1.9 };
            Vec2[] offsets = { new Vec2(0.25, 0.45), new Vec2(0.1, -0.1), new Vec2(0.1, 0.15) };
            for (int index = 0; index < _rests.Count; index++)
            {
                Vec2 at = _middles[index] + offsets[index];
                Transform3D place = new Transform3D(new Basis(Vec3.Up, turns[index]), new Vec3(at.X, top + 0.02, at.Y));
                Vec3 size = new Vec3(0.14, 0.04, 0.7 + (0.15 * index));
                Turned(mesh, _rests[index] * place, size, index == 1 ? (int)ShipPaint.Tread : (int)ShipPaint.Deck);
            }
        }

        /// <summary>
        /// Torn plank ends round the walls' tops the deck tore away from, jutting in over the
        /// room, uneven — all under the deck's height, which the rules no longer have.
        /// </summary>
        public void DrawTorn(MeshBuilder mesh)
        {
            Rect2 area = _platform.Area;
            Rect2 edge = area.Grow(-Rim);
            Rect2 anywhere = area.Grow(Rim);
            double under = _platform.Height - Plank;
            int count = 0;
            for (int side = 0; side < 4; side++)
            {
                double length = side % 2 == 0 ? edge.Size.X : edge.Size.Y;
                for (double at = 0.06; at < length - 0.06; at += 0.28 + (0.3 * Math.Abs(Jag(count + 5))))
                {
                    count++;
                    double reach = 0.03 + (0.25 * Math.Abs(Jag(count + 31)));
                    Vec2 point = new Vec2(edge.Position.X + at, edge.Position.Y);
                    Vec2 inward = new Vec2(0.0, 1.0);
                    switch (side)
                    {
                        case 1:
                            point = new Vec2(edge.End.X, edge.Position.Y + at);
                            inward = new Vec2(-1.0, 0.0);
                            break;
                        case 2:
                            point = new Vec2(edge.Position.X + at, edge.End.Y);
                            inward = new Vec2(0.0, -1.0);
                            break;
                        case 3:
                            point = new Vec2(edge.Position.X, edge.Position.Y + at);
                            inward = new Vec2(1.0, 0.0);
                            break;
                    }

                    Vec3 into = new Vec3(inward.X, 0.0, inward.Y);
                    Vec3 root = new Vec3(point.X, under + 0.015, point.Y) - (into * (Rim * 0.6));
                    int paint = count % 3 != 0 ? (int)ShipPaint.Deck : (int)ShipPaint.Tread;
                    Jut(mesh, root, into, reach + (Rim * 0.6), count, paint, Droop, anywhere, 0.12);
                }
            }
        }

        /// <summary>Splinters standing out of a shard's edges along its breaks: thin fresh plank ends, uneven, in the planking's depth, none reaching out of where the shards lie.</summary>
        private void Splinters(MeshBuilder mesh, int index)
        {
            List<Vec2> outline = _outlines[index];
            Rect2 within = new Rect2(
                _inner.Position.X + 0.01,
                _inner.Position.Y + Gap,
                _inner.Size.X - 0.07,
                _inner.Size.Y - (2.0 * Gap));
            Vec2 middle = Middle(outline);
            int count = 0;
            for (int edge = 0; edge < outline.Count; edge++)
            {
                Vec2 a = outline[edge];
                Vec2 b = outline[(edge + 1) % outline.Count];
                if (!OnBreaks(a, b, _breaks[index]))
                {
                    continue;
                }

                double length = a.DistanceTo(b);
                Vec2 along = (b - a) / length;
                Vec2 out_ = along.Orthogonal();
                if (out_.Dot(a - middle) < 0.0)
                {
                    out_ = out_ * -1.0;
                }

                for (double at = Splinter * 0.5 * Math.Abs(Jag(edge)); at < length; at += Splinter * (0.6 + (0.8 * Math.Abs(Jag(count + 13)))))
                {
                    count++;
                    double reach = SplinterReach * (0.3 + (0.7 * Math.Abs(Jag(count))));
                    Vec2 point = a + (along * at);
                    Vec3 root = new Vec3(point.X, _platform.Height - (Plank * 0.5), point.Y);

                    // Drooping no lower than the planks' underside.
                    double droop = Math.Asin(Math.Min((Plank - 0.03) * 0.5 / reach, 1.0));
                    Jut(mesh, root, new Vec3(out_.X, 0.0, out_.Y), reach, count, (int)ShipPaint.Tread, droop, within, 0.03);
                }
            }
        }

        /// <summary>
        /// A torn plank end from the middle of its root jutting so far along a way, so wide,
        /// turned and drooping by up to so much by its count: under its root, never over it —
        /// and none whose tip would stand out of an area of her ship plane.
        /// </summary>
        private static void Jut(MeshBuilder mesh, Vec3 root, Vec3 outward, double reach, int count, int paint, double droop, Rect2 within, double width)
        {
            Vec3 along = new Basis(Vec3.Up, 0.3 * Jag(count + 17)) * outward;
            along = new Basis(along.Cross(Vec3.Up).Normalized(), -droop * Math.Abs(Jag(count + 23))) * along;
            Vec3 tip = root + (along * reach);
            if (!within.HasPoint(new Vec2(tip.X, tip.Z)))
            {
                return;
            }

            Vec3 side = along.Cross(Vec3.Up).Normalized();
            Vec3 up = side.Cross(along).Normalized();
            Transform3D place = new Transform3D(new Basis(side, up, along).Transposed(), root + (along * (reach * 0.5)));
            Turned(mesh, place, new Vec3(width * (0.7 + (0.6 * Math.Abs(Jag(count + 2)))), 0.03, reach), paint);
        }

        /// <summary>A box of a size along its own axes, placed in her ship space.</summary>
        private static void Turned(MeshBuilder mesh, Transform3D place, Vec3 size, int paint)
        {
            mesh.Block(
                paint,
                Axes.Point(place.Origin),
                Axes.Point(place.Basis.X * (size.X * 0.5)),
                Axes.Point(place.Basis.Y * (size.Y * 0.5)),
                Axes.Point(place.Basis.Z * (size.Z * 0.5)));
        }

        /// <summary>The break across the ship, from the inner area's port edge to its starboard through its middle: jagged, a point every Tooth.</summary>
        private static List<Vec2> Across(Rect2 inner)
        {
            List<Vec2> line = new List<Vec2>();
            double middle = inner.Position.X + (inner.Size.X * 0.5);
            int count = Math.Max(2, (int)Math.Ceiling(inner.Size.Y / Tooth));
            if (count % 2 == 1)
            {
                count++;
            }

            for (int index = 0; index <= count; index++)
            {
                double jag = index == 0 || index == count ? 0.0 : Jag(index) * Jagged;
                line.Add(new Vec2(middle + jag, inner.Position.Y + (inner.Size.Y * index / count)));
            }

            return line;
        }

        /// <summary>The break along the ship forward of the one across, from a point on it to the inner area's forward edge.</summary>
        private static List<Vec2> Along(Rect2 inner, Vec2 from)
        {
            List<Vec2> line = new List<Vec2>();
            double end = inner.Position.X + inner.Size.X;
            int count = Math.Max(2, (int)Math.Ceiling((end - from.X) / Tooth));
            for (int index = 0; index <= count; index++)
            {
                double jag = index == 0 || index == count ? 0.0 : Jag(index + 7) * Jagged;
                line.Add(new Vec2(from.X + ((end - from.X) * index / count), from.Y + jag));
            }

            return line;
        }

        /// <summary>A fixed jag (-1…1) for a tooth: alternating, uneven.</summary>
        public static double Jag(int index)
        {
            double sign = index % 2 == 0 ? 1.0 : -1.0;
            double noise = Math.Sin(index * 12.9898) * 43758.5453;
            return sign * (0.45 + (0.55 * (noise - Math.Floor(noise))));
        }

        /// <summary>
        /// Where a shard (after, forward port, forward starboard) comes to rest in the falling
        /// deck's frame: the after one in from the after wall flat on the floor, tipped up to
        /// starboard; each forward one in from the forward wall and out from the other, tipped
        /// up toward its outer side and its after edge ridden up over the after one, whose
        /// forward edge stands at a reach.
        /// </summary>
        private Transform3D Rest(int index, List<Vec2> outline, double reach)
        {
            Vec2 low = outline[0];
            Vec2 high = outline[0];
            foreach (Vec2 point in outline)
            {
                low = new Vec2(Math.Min(low.X, point.X), Math.Min(low.Y, point.Y));
                high = new Vec2(Math.Max(high.X, point.X), Math.Max(high.Y, point.Y));
            }

            Vec2 size = high - low;
            Vec2 centre = (low + high) * 0.5;
            _middles.Add(centre);
            Vec3 landed = Vec3.Down * (StructureView.WreckLift - Plank);
            double bottom = _platform.Height - Plank;
            if (index == 0)
            {
                Vec3 hinge = new Vec3(low.X, bottom, low.Y);

                // About x a positive turn takes +z down: this one tips its starboard side up.
                Transform3D tip = new Transform3D(new Basis(Vec3.Right, -Tips.X / size.Y), Vec3.Zero);
                return Moved(landed + new Vec3(Slide.X, 0.0, 0.0)) * About(hinge, tip);
            }

            double outward = index == 1 ? -1.0 : 1.0;
            double inner = index == 1 ? high.Y : low.Y;
            Vec3 pivot = new Vec3(centre.X, bottom, inner);
            double raise = index == 1 ? Tips.Y : Tips.Z;
            Transform3D roll = new Transform3D(new Basis(Vec3.Right, -outward * raise / size.Y), Vec3.Zero);
            Transform3D moved = Moved(new Vec3(-Slide.Y, 0.0, outward * (Gap - 0.01))) * About(pivot, roll);
            Vec3 forward = new Vec3(high.X - Slide.Y, bottom, centre.Y);
            double clear = _platform.Height + Tips.X + RideClear - bottom;
            double ride = Math.Atan(clear / Math.Max(forward.X - reach, 0.1));
            Transform3D lifted = new Transform3D(new Basis(Vec3.Back, -ride), Vec3.Zero);
            return Moved(landed) * About(forward, lifted) * moved;
        }

        private static Transform3D Moved(Vec3 by)
        {
            return new Transform3D(Basis.Identity, by);
        }

        /// <summary>A turn about a pivot.</summary>
        private static Transform3D About(Vec3 pivot, Transform3D turn)
        {
            return Moved(pivot) * turn * Moved(pivot * -1.0);
        }

        private static Vector3 Corner(Vec2 point, double height)
        {
            return Axes.Point(point.X, height, point.Y);
        }

        private static Vec2 Middle(List<Vec2> outline)
        {
            Vec2 sum = Vec2.Zero;
            foreach (Vec2 point in outline)
            {
                sum += point;
            }

            return sum / outline.Count;
        }

        /// <summary>Whether an edge lies on one of the breaks: both its ends are points of one.</summary>
        private static bool OnBreaks(Vec2 a, Vec2 b, List<List<Vec2>> breaks)
        {
            foreach (List<Vec2> line in breaks)
            {
                if (line.Contains(a) && line.Contains(b))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A simple polygon cut into triangles by its ears, as indices into it.</summary>
        public static List<(int, int, int)> Triangulate(List<Vec2> outline)
        {
            List<(int, int, int)> triangles = new List<(int, int, int)>();
            List<int> left = new List<int>();
            double area = 0.0;
            for (int index = 0; index < outline.Count; index++)
            {
                left.Add(index);
                area += outline[index].Cross(outline[(index + 1) % outline.Count]);
            }

            double turn = area >= 0.0 ? 1.0 : -1.0;
            int guard = outline.Count * outline.Count;
            while (left.Count > 3 && guard-- > 0)
            {
                bool cut = false;
                for (int at = 0; at < left.Count; at++)
                {
                    int a = left[(at + left.Count - 1) % left.Count];
                    int b = left[at];
                    int c = left[(at + 1) % left.Count];
                    if ((outline[b] - outline[a]).Cross(outline[c] - outline[b]) * turn <= 1e-12)
                    {
                        continue;
                    }

                    bool holds = false;
                    foreach (int other in left)
                    {
                        if (other != a && other != b && other != c && Inside(outline[other], outline[a], outline[b], outline[c]))
                        {
                            holds = true;
                            break;
                        }
                    }

                    if (holds)
                    {
                        continue;
                    }

                    triangles.Add((a, b, c));
                    left.RemoveAt(at);
                    cut = true;
                    break;
                }

                if (!cut)
                {
                    // Only points in line with their neighbours are left to cut: drop one.
                    left.RemoveAt(0);
                }
            }

            if (left.Count == 3)
            {
                triangles.Add((left[0], left[1], left[2]));
            }

            return triangles;
        }

        private static bool Inside(Vec2 point, Vec2 a, Vec2 b, Vec2 c)
        {
            double ab = (b - a).Cross(point - a);
            double bc = (c - b).Cross(point - b);
            double ca = (a - c).Cross(point - c);
            return (ab >= 0.0 && bc >= 0.0 && ca >= 0.0) || (ab <= 0.0 && bc <= 0.0 && ca <= 0.0);
        }
    }
}
