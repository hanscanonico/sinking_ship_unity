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
    /// game's SVGs (its assets/ui/bonus), their path data kept here and drawn with Painter2D
    /// on its 64-unit square.
    /// </summary>
    public static class BonusIcons
    {
        /// <summary>The disc behind the glyph, its ring's width, and the glyph's share of its width.</summary>
        public static readonly Color Disc = new Color(0.06f, 0.09f, 0.13f, 0.85f);
        public const float Ring = 2f;
        public const float GlyphShare = 0.66f;

        private const float Side = 64f;

        /// <summary>A badge of a kind's icon and colour, centred at a point, so wide.</summary>
        public static void Draw(Painter2D paint, string icon, Vector2 centre, float radius, Color mark)
        {
            paint.fillColor = Disc;
            paint.BeginPath();
            paint.Arc(centre, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            paint.Fill();
            paint.strokeColor = mark;
            paint.lineWidth = Ring;
            paint.BeginPath();
            paint.Arc(centre, radius - (Ring * 0.5f), Angle.Degrees(0f), Angle.Degrees(360f));
            paint.Stroke();
            float scale = radius * 2f * GlyphShare / Side;
            Vector2 origin = centre - (Vector2.one * (Side * 0.5f * scale));
            Glyph(paint, icon, origin, scale, mark);
        }

        /// <summary>The glyph of an icon on the 64-unit square, scaled and placed, in a colour; nothing for an icon there is none of.</summary>
        public static void Glyph(Painter2D paint, string icon, Vector2 origin, float scale, Color colour)
        {
            paint.fillColor = colour;
            paint.strokeColor = colour;
            paint.lineCap = LineCap.Round;
            paint.lineJoin = LineJoin.Round;
            switch (icon)
            {
                case "anchor":
                    Stroke(paint, origin, scale, 6f, () => Circle(paint, origin, scale, 32f, 10f, 5f));
                    Stroke(paint, origin, scale, 6f, () => Path(paint, origin, scale, "M32 15V56M19 24H45M11 37C13 49 22 56 32 56C42 56 51 49 53 37"));
                    Fill(paint, () => Path(paint, origin, scale, "M4 41L11 30L18 40ZM46 40L53 30L60 41Z"));
                    break;
                case "arm":
                    Fill(paint, () => Path(paint, origin, scale, "M5 58V47C5 38 12 32 20 30C28 28 35 31 39 36L39 28H56L56 46C56 53 51 58 44 58Z"));
                    Fill(paint, () => Path(paint, origin, scale, "M33 23C29 22 28 15 31 11C34 6 42 4 49 5C56 6 59 12 58 18C58 22 56 24 53 24Z"));
                    break;
                case "foot":
                    Fill(paint, () => Path(paint, origin, scale, "M33 23C43 23 47 31 46 40C45 50 41 60 31 60C23 60 21 53 22 46C23 39 20 34 21 29C22 25 27 23 33 23Z"));
                    Fill(paint, () => Ellipse(paint, origin, scale, 23f, 13f, 6f, 7f));
                    Fill(paint, () => Circle(paint, origin, scale, 33f, 9f, 4.5f));
                    Fill(paint, () => Circle(paint, origin, scale, 41f, 11f, 4f));
                    Fill(paint, () => Circle(paint, origin, scale, 47f, 16f, 3.5f));
                    Fill(paint, () => Circle(paint, origin, scale, 51f, 23f, 3f));
                    break;
                case "heart":
                    Fill(paint, () => Path(paint, origin, scale, "M32 57C27 52 5 38 5 21C5 12 12 6 20 6C26 6 30 9 32 14C34 9 38 6 44 6C52 6 59 12 59 21C59 38 37 52 32 57Z"));
                    break;
                case "jump":
                    Stroke(paint, origin, scale, 8f, () => Path(paint, origin, scale, "M13 27L32 9L51 27M13 44L32 26L51 44"));

                    // The bar under the chevrons, a 44 by 7 rectangle rounded at its ends: a round-capped line.
                    Stroke(paint, origin, scale, 7f, () => Path(paint, origin, scale, "M13.5 54.5H50.5"));
                    break;
            }
        }

        private static void Fill(Painter2D paint, System.Action trace)
        {
            paint.BeginPath();
            trace();
            paint.Fill();
        }

        private static void Stroke(Painter2D paint, Vector2 origin, float scale, float width, System.Action trace)
        {
            paint.lineWidth = width * scale;
            paint.BeginPath();
            trace();
            paint.Stroke();
        }

        private static void Circle(Painter2D paint, Vector2 origin, float scale, float x, float y, float radius)
        {
            Vector2 centre = origin + (new Vector2(x, y) * scale);
            paint.MoveTo(centre + new Vector2(radius * scale, 0f));
            paint.Arc(centre, radius * scale, Angle.Degrees(0f), Angle.Degrees(360f));
            paint.ClosePath();
        }

        /// <summary>An ellipse as four cubic arcs.</summary>
        private static void Ellipse(Painter2D paint, Vector2 origin, float scale, float x, float y, float across, float down)
        {
            const float K = 0.5523f;
            Vector2 c = origin + (new Vector2(x, y) * scale);
            float a = across * scale;
            float b = down * scale;
            paint.MoveTo(c + new Vector2(a, 0f));
            paint.BezierCurveTo(c + new Vector2(a, b * K), c + new Vector2(a * K, b), c + new Vector2(0f, b));
            paint.BezierCurveTo(c + new Vector2(-a * K, b), c + new Vector2(-a, b * K), c + new Vector2(-a, 0f));
            paint.BezierCurveTo(c + new Vector2(-a, -b * K), c + new Vector2(-a * K, -b), c + new Vector2(0f, -b));
            paint.BezierCurveTo(c + new Vector2(a * K, -b), c + new Vector2(a, -b * K), c + new Vector2(a, 0f));
            paint.ClosePath();
        }

        /// <summary>An SVG path of absolute M, L, H, V, C and Z, on the 64-unit square.</summary>
        public static void Path(Painter2D paint, Vector2 origin, float scale, string data)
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
                        paint.ClosePath();
                        continue;
                    }
                }

                switch (command)
                {
                    case 'M':
                        at = Point();
                        paint.MoveTo(Placed(at));
                        command = 'L';
                        break;
                    case 'L':
                        at = Point();
                        paint.LineTo(Placed(at));
                        break;
                    case 'H':
                        at = new Vector2(Next(), at.y);
                        paint.LineTo(Placed(at));
                        break;
                    case 'V':
                        at = new Vector2(at.x, Next());
                        paint.LineTo(Placed(at));
                        break;
                    case 'C':
                        Vector2 first = Point();
                        Vector2 second = Point();
                        at = Point();
                        paint.BezierCurveTo(Placed(first), Placed(second), Placed(at));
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
    }
}
