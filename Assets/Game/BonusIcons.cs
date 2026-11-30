using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// How a bonus's kind is shown at a glance (the Godot game's BonusIcons): a dark disc
    /// ringed in its kind's colour, and on it the glyph its kind names (BonusKind.Icon) in
    /// that colour — a heart for Double life, chevrons for High jump, an anchor for Steady, a
    /// flexed arm for Strong arms, a footprint for Sure footing. The glyphs are the Godot
    /// game's SVGs (its assets/ui/bonus), their path data kept here and drawn on its 64-unit
    /// square with a BadgePen: UI Toolkit's Painter2D on the HUD, a picture (BadgeRaster) for
    /// the badge over a bonus aboard (LooseView).
    /// </summary>
    public static class BonusIcons
    {
        /// <summary>The disc behind the glyph, its ring's width, and the glyph's share of its width.</summary>
        public static readonly Color Disc = new Color(0.06f, 0.09f, 0.13f, 0.85f);
        public const float Ring = 2f;
        public const float GlyphShare = 0.66f;

        private const float Side = 64f;

        /// <summary>A badge of a kind's icon and colour, centred at a point, so wide, on the HUD.</summary>
        public static void Draw(Painter2D paint, string icon, Vector2 centre, float radius, Color mark)
        {
            Draw(new Painter(paint), icon, centre, radius, mark);
        }

        /// <summary>A badge of a kind's icon and colour, centred at a point, so wide, its ring as wide as given.</summary>
        public static void Draw(BadgePen pen, string icon, Vector2 centre, float radius, Color mark, float ring = Ring)
        {
            pen.BeginPath();
            pen.Arc(centre, radius, 0f, 360f);
            pen.Fill(Disc);
            pen.BeginPath();
            pen.Arc(centre, radius - (ring * 0.5f), 0f, 360f);
            pen.Stroke(mark, ring);
            float scale = radius * 2f * GlyphShare / Side;
            Vector2 origin = centre - (Vector2.one * (Side * 0.5f * scale));
            Glyph(pen, icon, origin, scale, mark);
        }

        /// <summary>The glyph of an icon on the 64-unit square, scaled and placed, in a colour; nothing for an icon there is none of.</summary>
        public static void Glyph(BadgePen pen, string icon, Vector2 origin, float scale, Color colour)
        {
            switch (icon)
            {
                case "anchor":
                    Stroke(pen, colour, scale, 6f, () => Circle(pen, origin, scale, 32f, 10f, 5f));
                    Stroke(pen, colour, scale, 6f, () => Path(pen, origin, scale, "M32 15V56M19 24H45M11 37C13 49 22 56 32 56C42 56 51 49 53 37"));
                    Fill(pen, colour, () => Path(pen, origin, scale, "M4 41L11 30L18 40ZM46 40L53 30L60 41Z"));
                    break;
                case "arm":
                    Fill(pen, colour, () => Path(pen, origin, scale, "M5 58V47C5 38 12 32 20 30C28 28 35 31 39 36L39 28H56L56 46C56 53 51 58 44 58Z"));
                    Fill(pen, colour, () => Path(pen, origin, scale, "M33 23C29 22 28 15 31 11C34 6 42 4 49 5C56 6 59 12 58 18C58 22 56 24 53 24Z"));
                    break;
                case "foot":
                    Fill(pen, colour, () => Path(pen, origin, scale, "M33 23C43 23 47 31 46 40C45 50 41 60 31 60C23 60 21 53 22 46C23 39 20 34 21 29C22 25 27 23 33 23Z"));
                    Fill(pen, colour, () => Ellipse(pen, origin, scale, 23f, 13f, 6f, 7f));
                    Fill(pen, colour, () => Circle(pen, origin, scale, 33f, 9f, 4.5f));
                    Fill(pen, colour, () => Circle(pen, origin, scale, 41f, 11f, 4f));
                    Fill(pen, colour, () => Circle(pen, origin, scale, 47f, 16f, 3.5f));
                    Fill(pen, colour, () => Circle(pen, origin, scale, 51f, 23f, 3f));
                    break;
                case "heart":
                    Fill(pen, colour, () => Path(pen, origin, scale, "M32 57C27 52 5 38 5 21C5 12 12 6 20 6C26 6 30 9 32 14C34 9 38 6 44 6C52 6 59 12 59 21C59 38 37 52 32 57Z"));
                    break;
                case "jump":
                    Stroke(pen, colour, scale, 8f, () => Path(pen, origin, scale, "M13 27L32 9L51 27M13 44L32 26L51 44"));

                    // The bar under the chevrons, a 44 by 7 rectangle rounded at its ends: a round-capped line.
                    Stroke(pen, colour, scale, 7f, () => Path(pen, origin, scale, "M13.5 54.5H50.5"));
                    break;
            }
        }

        private static void Fill(BadgePen pen, Color colour, System.Action trace)
        {
            pen.BeginPath();
            trace();
            pen.Fill(colour);
        }

        private static void Stroke(BadgePen pen, Color colour, float scale, float width, System.Action trace)
        {
            pen.BeginPath();
            trace();
            pen.Stroke(colour, width * scale);
        }

        private static void Circle(BadgePen pen, Vector2 origin, float scale, float x, float y, float radius)
        {
            Vector2 centre = origin + (new Vector2(x, y) * scale);
            pen.MoveTo(centre + new Vector2(radius * scale, 0f));
            pen.Arc(centre, radius * scale, 0f, 360f);
            pen.ClosePath();
        }

        /// <summary>An ellipse as four cubic arcs.</summary>
        private static void Ellipse(BadgePen pen, Vector2 origin, float scale, float x, float y, float across, float down)
        {
            const float K = 0.5523f;
            Vector2 c = origin + (new Vector2(x, y) * scale);
            float a = across * scale;
            float b = down * scale;
            pen.MoveTo(c + new Vector2(a, 0f));
            pen.BezierCurveTo(c + new Vector2(a, b * K), c + new Vector2(a * K, b), c + new Vector2(0f, b));
            pen.BezierCurveTo(c + new Vector2(-a * K, b), c + new Vector2(-a, b * K), c + new Vector2(-a, 0f));
            pen.BezierCurveTo(c + new Vector2(-a, -b * K), c + new Vector2(-a * K, -b), c + new Vector2(0f, -b));
            pen.BezierCurveTo(c + new Vector2(a * K, -b), c + new Vector2(a, -b * K), c + new Vector2(a, 0f));
            pen.ClosePath();
        }

        /// <summary>An SVG path of absolute M, L, H, V, C and Z, on the 64-unit square.</summary>
        public static void Path(BadgePen pen, Vector2 origin, float scale, string data)
        {
            List<string> tokens = Tokens(data);
            Vector2 at = Vector2.zero;
            char command = 'M';
            int index = 0;
            float Next() => float.Parse(tokens[index++], CultureInfo.InvariantCulture);
            Vector2 Point() => new Vector2(Next(), Next());
            Vector2 Placed(Vector2 point) => origin + (point * scale);
            while (index < tokens.Count)
            {
                if (char.IsLetter(tokens[index][0]))
                {
                    command = tokens[index++][0];
                    if (command == 'Z')
                    {
                        pen.ClosePath();
                        continue;
                    }
                }

                switch (command)
                {
                    case 'M':
                        at = Point();
                        pen.MoveTo(Placed(at));
                        command = 'L';
                        break;
                    case 'L':
                        at = Point();
                        pen.LineTo(Placed(at));
                        break;
                    case 'H':
                        at = new Vector2(Next(), at.y);
                        pen.LineTo(Placed(at));
                        break;
                    case 'V':
                        at = new Vector2(at.x, Next());
                        pen.LineTo(Placed(at));
                        break;
                    case 'C':
                        Vector2 first = Point();
                        Vector2 second = Point();
                        at = Point();
                        pen.BezierCurveTo(Placed(first), Placed(second), Placed(at));
                        break;
                    default:
                        index++;
                        break;
                }
            }
        }

        /// <summary>A path's commands and numbers, each on its own.</summary>
        public static List<string> Tokens(string data)
        {
            List<string> tokens = new List<string>();
            System.Text.StringBuilder number = new System.Text.StringBuilder();
            foreach (char letter in data)
            {
                bool part = char.IsDigit(letter) || letter == '.' || (letter == '-' && number.Length == 0);
                if (part)
                {
                    number.Append(letter);
                    continue;
                }

                if (number.Length != 0)
                {
                    tokens.Add(number.ToString());
                    number.Clear();
                }

                if (letter == '-')
                {
                    number.Append(letter);
                }
                else if (char.IsLetter(letter))
                {
                    tokens.Add(letter.ToString());
                }
            }

            if (number.Length != 0)
            {
                tokens.Add(number.ToString());
            }

            return tokens;
        }

        /// <summary>The HUD's pen: UI Toolkit's Painter2D, its ends and corners round.</summary>
        private sealed class Painter : BadgePen
        {
            private readonly Painter2D _paint;

            public Painter(Painter2D paint)
            {
                _paint = paint;
                _paint.lineCap = LineCap.Round;
                _paint.lineJoin = LineJoin.Round;
            }

            public override void BeginPath()
            {
                _paint.BeginPath();
            }

            public override void MoveTo(Vector2 point)
            {
                _paint.MoveTo(point);
            }

            public override void LineTo(Vector2 point)
            {
                _paint.LineTo(point);
            }

            public override void BezierCurveTo(Vector2 first, Vector2 second, Vector2 end)
            {
                _paint.BezierCurveTo(first, second, end);
            }

            public override void Arc(Vector2 centre, float radius, float fromDeg, float toDeg)
            {
                _paint.Arc(centre, radius, Angle.Degrees(fromDeg), Angle.Degrees(toDeg));
            }

            public override void ClosePath()
            {
                _paint.ClosePath();
            }

            public override void Fill(Color colour)
            {
                _paint.fillColor = colour;
                _paint.Fill();
            }

            public override void Stroke(Color colour, float width)
            {
                _paint.strokeColor = colour;
                _paint.lineWidth = width;
                _paint.Stroke();
            }
        }
    }
}
