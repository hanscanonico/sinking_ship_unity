using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The badge over a bonus aboard (BadgeRaster, BonusIcons), held to the HUD's: a line and a
    /// fill land where they are drawn and nowhere else, softened over a pixel; and every kind's
    /// badge is its disc, ringed in its kind's colour, its glyph in that colour on the disc, and
    /// clear past the disc.
    /// </summary>
    public class BadgeTests
    {
        [Test]
        public void AFillCoversItsShapeAndNothingElse()
        {
            BadgeRaster raster = new BadgeRaster(16);
            raster.BeginPath();
            raster.MoveTo(new Vector2(4f, 4f));
            raster.LineTo(new Vector2(12f, 4f));
            raster.LineTo(new Vector2(12f, 12f));
            raster.LineTo(new Vector2(4f, 12f));
            raster.ClosePath();
            raster.Fill(Color.red);
            Assert.That(raster.At(8, 8), Is.EqualTo(Color.red));
            Assert.That(raster.At(4, 4).a, Is.EqualTo(1f).Within(1e-4f), "the square's first pixel, whole");
            Assert.That(raster.At(3, 8).a, Is.EqualTo(0f));
            Assert.That(raster.At(12, 8).a, Is.EqualTo(0f));

            // Half a pixel in: half covered.
            raster.BeginPath();
            raster.MoveTo(new Vector2(0f, 0f));
            raster.LineTo(new Vector2(2.5f, 0f));
            raster.LineTo(new Vector2(2.5f, 1f));
            raster.LineTo(new Vector2(0f, 1f));
            raster.ClosePath();
            raster.Fill(Color.blue);
            Assert.That(raster.At(2, 0).a, Is.EqualTo(0.5f).Within(1e-4f));
        }

        [Test]
        public void AStrokeIsAsWideAsItIsDrawnAndRoundAtItsEnds()
        {
            BadgeRaster raster = new BadgeRaster(32);
            raster.BeginPath();
            raster.MoveTo(new Vector2(8f, 16f));
            raster.LineTo(new Vector2(24f, 16f));
            raster.Stroke(Color.white, 5f);
            Assert.That(raster.At(16, 15).a, Is.EqualTo(1f));
            Assert.That(raster.At(16, 17).a, Is.EqualTo(1f));
            Assert.That(raster.At(16, 13).a, Is.EqualTo(0.5f).Within(1e-4f), "softened over its edge");
            Assert.That(raster.At(16, 11).a, Is.EqualTo(0f));
            Assert.That(raster.At(6, 15).a, Is.GreaterThan(0.5f), "its end is round, reaching past it");
            Assert.That(raster.At(5, 13).a, Is.EqualTo(0f), "and not square");
            Assert.That(BadgeRaster.Distance(new Vector2(0f, 3f), new Vector2(-1f, 0f), new Vector2(1f, 0f)), Is.EqualTo(3f));
        }

        [Test]
        public void EveryKindsBadgeIsItsDiscRingAndGlyph()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            const int side = 128;
            foreach (BonusKind kind in rules.BonusRules!.Kinds)
            {
                Color mark = new Color((float)kind.Mark.X, (float)kind.Mark.Y, (float)kind.Mark.Z);
                Texture2D badge = BadgeRaster.Badge(kind.Icon, mark, side);
                try
                {
                    Assert.That(badge.width, Is.EqualTo(side));
                    Color corner = badge.GetPixel(2, 2);
                    Assert.That(corner.a, Is.EqualTo(0f), kind.Icon + ": clear past the disc");
                    Color ring = badge.GetPixel(side / 2, 1);
                    Assert.That(Near(ring, mark), Is.True, kind.Icon + ": ringed in its colour, " + ring + " for " + mark);
                    int glyph = 0;
                    int disc = 0;
                    for (int y = side / 4; y < side * 3 / 4; y++)
                    {
                        for (int x = side / 4; x < side * 3 / 4; x++)
                        {
                            Color pixel = badge.GetPixel(x, y);
                            glyph += Near(pixel, mark) ? 1 : 0;
                            disc += Near(pixel, BonusIcons.Disc) ? 1 : 0;
                        }
                    }

                    int middle = side * side / 4;
                    Assert.That(glyph, Is.GreaterThan(middle / 10), kind.Icon + ": its glyph in its colour");
                    Assert.That(disc, Is.GreaterThan(middle / 10), kind.Icon + ": on its dark disc");
                }
                finally
                {
                    Object.DestroyImmediate(badge);
                }
            }
        }

        private static bool Near(Color one, Color other)
        {
            return Mathf.Abs(one.r - other.r) < 0.02f && Mathf.Abs(one.g - other.g) < 0.02f && Mathf.Abs(one.b - other.b) < 0.02f;
        }
    }
}
