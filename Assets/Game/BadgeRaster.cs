using System.Collections.Generic;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A badge drawn into a picture (BonusIcons into a Texture2D): its paths flattened to
    /// lines, a fill laid by the nonzero rule at four by four samples a pixel, a stroke as every
    /// pixel within half its width of a line of it — so its ends and corners are round —, its
    /// edge softened over a pixel; each laid over what is under it. The picture's top row is
    /// the square's top, as on the HUD.
    /// </summary>
    public sealed class BadgeRaster : BadgePen
    {
        /// <summary>Samples a side of a pixel a fill is laid at, and the lines a cubic curve or a whole circle is flattened to.</summary>
        public const int Samples = 4;
        public const int CurveLines = 16;
        public const int CircleLines = 64;

        private readonly int _side;
        private readonly Color[] _pixels;
        private readonly List<List<Vector2>> _paths = new List<List<Vector2>>();
        private List<Vector2>? _path;

        /// <summary>A clear square picture so many pixels a side: the square drawn on is as many units.</summary>
        public BadgeRaster(int side)
        {
            _side = side;
            _pixels = new Color[side * side];
        }

        /// <summary>The picture as it is drawn: premultiplied by nothing, row by row from the top.</summary>
        public Color At(int x, int y)
        {
            return _pixels[(y * _side) + x];
        }

        /// <summary>
        /// The badge of a kind's icon and colour, filling a square picture so many pixels a side:
        /// the disc, its ring and the glyph, as the HUD draws it, the ring as thick for its size.
        /// </summary>
        public static Texture2D Badge(string icon, Color mark, int side)
        {
            BadgeRaster raster = new BadgeRaster(side);
            float radius = (side * 0.5f) - 1f;
            BonusIcons.Draw(raster, icon, new Vector2(side * 0.5f, side * 0.5f), radius, mark, BonusIcons.Ring * side / 64f);
            return raster.Texture(icon);
        }

        /// <summary>The picture as a texture, its bottom row first as Unity has them, with its mips; kept readable, as small as it is.</summary>
        public Texture2D Texture(string named)
        {
            Texture2D texture = new Texture2D(_side, _side, TextureFormat.RGBA32, true)
            {
                name = "Badge " + named,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
            };
            Color32[] rows = new Color32[_pixels.Length];
            for (int y = 0; y < _side; y++)
            {
                for (int x = 0; x < _side; x++)
                {
                    rows[((_side - 1 - y) * _side) + x] = _pixels[(y * _side) + x];
                }
            }

            texture.SetPixels32(rows);
            texture.Apply(true, false);
            return texture;
        }

        public override void BeginPath()
        {
            _paths.Clear();
            _path = null;
        }

        public override void MoveTo(Vector2 point)
        {
            _path = new List<Vector2> { point };
            _paths.Add(_path);
        }

        public override void LineTo(Vector2 point)
        {
            if (_path == null)
            {
                MoveTo(point);
                return;
            }

            _path.Add(point);
        }

        public override void BezierCurveTo(Vector2 first, Vector2 second, Vector2 end)
        {
            Vector2 start = _path != null ? _path[_path.Count - 1] : first;
            for (int step = 1; step <= CurveLines; step++)
            {
                float t = step / (float)CurveLines;
                float u = 1f - t;
                LineTo((u * u * u * start) + (3f * u * u * t * first) + (3f * u * t * t * second) + (t * t * t * end));
            }
        }

        public override void Arc(Vector2 centre, float radius, float fromDeg, float toDeg)
        {
            float sweep = toDeg - fromDeg;
            int lines = Mathf.Max(4, Mathf.CeilToInt(CircleLines * Mathf.Abs(sweep) / 360f));
            for (int step = 0; step <= lines; step++)
            {
                float turn = (fromDeg + (sweep * step / lines)) * Mathf.Deg2Rad;
                Vector2 point = centre + (new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * radius);
                if (step == 0 && (_path == null || (_path[_path.Count - 1] - point).sqrMagnitude > 1e-8f))
                {
                    // An arc begun away from the pen starts a path of its own there, as a circle's does.
                    if (_path == null)
                    {
                        MoveTo(point);
                    }
                    else
                    {
                        LineTo(point);
                    }

                    continue;
                }

                LineTo(point);
            }
        }

        public override void ClosePath()
        {
            if (_path != null && _path.Count > 1)
            {
                _path.Add(_path[0]);
            }
        }

        public override void Fill(Color colour)
        {
            // Each row of samples: where the path's edges cross it, each up or down, and spans in between by the nonzero rule.
            int rows = _side * Samples;
            float[] cover = new float[_pixels.Length];
            List<(float X, int Winding)> crossings = new List<(float, int)>();
            float share = 1f / (Samples * Samples);
            for (int row = 0; row < rows; row++)
            {
                float y = (row + 0.5f) / Samples;
                crossings.Clear();
                foreach (List<Vector2> path in _paths)
                {
                    int count = path.Count;
                    for (int at = 0; at < count; at++)
                    {
                        Vector2 a = path[at];
                        Vector2 b = path[(at + 1) % count];
                        if ((a.y <= y && b.y > y) || (b.y <= y && a.y > y))
                        {
                            float x = a.x + ((y - a.y) / (b.y - a.y) * (b.x - a.x));
                            crossings.Add((x, b.y > a.y ? 1 : -1));
                        }
                    }
                }

                if (crossings.Count == 0)
                {
                    continue;
                }

                crossings.Sort((one, other) => one.X.CompareTo(other.X));
                int winding = 0;
                int pixelRow = row / Samples;
                for (int at = 0; at < crossings.Count - 1; at++)
                {
                    winding += crossings[at].Winding;
                    if (winding == 0)
                    {
                        continue;
                    }

                    // Samples of this row from this crossing to the next are inside.
                    int first = Mathf.Max(0, Mathf.CeilToInt((crossings[at].X * Samples) - 0.5f));
                    int last = Mathf.Min((_side * Samples) - 1, Mathf.CeilToInt((crossings[at + 1].X * Samples) - 0.5f) - 1);
                    for (int sample = first; sample <= last; sample++)
                    {
                        cover[(pixelRow * _side) + (sample / Samples)] += share;
                    }
                }
            }

            Lay(cover, colour);
        }

        public override void Stroke(Color colour, float width)
        {
            float[] cover = new float[_pixels.Length];
            float half = width * 0.5f;
            foreach (List<Vector2> path in _paths)
            {
                for (int at = 0; at < path.Count; at++)
                {
                    Vector2 a = path[at];
                    Vector2 b = at + 1 < path.Count ? path[at + 1] : a;
                    int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - half - 1f));
                    int right = Mathf.Min(_side - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + half + 1f));
                    int top = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - half - 1f));
                    int bottom = Mathf.Min(_side - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + half + 1f));
                    for (int y = top; y <= bottom; y++)
                    {
                        for (int x = left; x <= right; x++)
                        {
                            float distance = Distance(new Vector2(x + 0.5f, y + 0.5f), a, b);
                            float covered = Mathf.Clamp01(half - distance + 0.5f);
                            int index = (y * _side) + x;
                            cover[index] = Mathf.Max(cover[index], covered);
                        }
                    }
                }
            }

            Lay(cover, colour);
        }

        /// <summary>How far a point is from a line between two others.</summary>
        public static float Distance(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 along = b - a;
            float length = along.sqrMagnitude;
            float t = length > 1e-12f ? Mathf.Clamp01(Vector2.Dot(point - a, along) / length) : 0f;
            return (point - (a + (along * t))).magnitude;
        }

        /// <summary>A colour laid over the picture as much as each pixel is covered.</summary>
        private void Lay(float[] cover, Color colour)
        {
            for (int at = 0; at < _pixels.Length; at++)
            {
                float alpha = Mathf.Clamp01(cover[at]) * colour.a;
                if (alpha <= 0f)
                {
                    continue;
                }

                Color under = _pixels[at];
                float kept = under.a * (1f - alpha);
                float made = alpha + kept;
                Color rgb = ((colour * alpha) + (under * kept)) / made;
                _pixels[at] = new Color(rgb.r, rgb.g, rgb.b, made);
            }
        }
    }
}
