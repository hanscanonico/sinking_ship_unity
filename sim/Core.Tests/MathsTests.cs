using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The maths kit against Godot 4.7.1's own built-ins (tools/godot_goldens/maths.gd
    /// printed the expected values). Godot's vectors hold 32-bit floats, so what passed
    /// through one is held to a float's precision.
    /// </summary>
    public class MathsTests
    {
        private const double Float = 2e-6;

        [Test]
        public void RectGrowsAndHoldsPointsAsGodotDoes()
        {
            Rect2 rect = new Rect2(-11.6, -4.0, 6.6, 8.0);
            Assert.That(rect.End.X, Is.EqualTo(-5.0000005).Within(Float));
            Assert.That(rect.End.Y, Is.EqualTo(4.0).Within(Float));
            Rect2 grown = rect.Grow(0.001);
            Assert.That(grown.Position.X, Is.EqualTo(-11.601001).Within(Float));
            Assert.That(grown.Position.Y, Is.EqualTo(-4.001).Within(Float));
            Assert.That(grown.Size.X, Is.EqualTo(6.6019998).Within(Float));
            Assert.That(grown.Size.Y, Is.EqualTo(8.002).Within(Float));

            // Its least sides in, its greatest out.
            Assert.That(rect.HasPoint(new Vec2(-11.6, -4.0)), Is.True);
            Assert.That(rect.HasPoint(new Vec2(-5.0, 4.0)), Is.False);
            Assert.That(rect.HasPoint(new Vec2(-5.0, 0.0)), Is.False);
            Assert.That(rect.HasPoint(new Vec2(-8.0, 3.999)), Is.True);
            Assert.That(rect.HasPoint(new Vec2(-11.7, 0.0)), Is.False);
        }

        [Test]
        public void BoxesMergeAsGodotDoes()
        {
            Aabb box = new Aabb(new Vec3(1.0, 2.0, 3.0), new Vec3(2.0, 2.0, 2.0))
                .Merge(new Aabb(new Vec3(-1.0, 3.0, 4.0), new Vec3(1.0, 5.0, 0.5)));
            Assert.That(box.Position, Is.EqualTo(new Vec3(-1.0, 2.0, 3.0)));
            Assert.That(box.Size, Is.EqualTo(new Vec3(4.0, 6.0, 2.0)));
            Assert.That(box.End, Is.EqualTo(new Vec3(3.0, 8.0, 5.0)));
        }

        [Test]
        public void ABasisTurnsAsGodotDoes()
        {
            Vec3 point = new Vec3(1.5, -2.0, 0.25);

            Basis quarter = new Basis(Vec3.Forward, SimMath.Pi * 0.5);
            Near(quarter.Row0, new Vec3(-4.371139e-08, 1.0, 0.0));
            Near(quarter.Row1, new Vec3(-1.0, -4.371139e-08, 0.0));
            Near(quarter.Row2, new Vec3(0.0, 0.0, 1.0));
            Near(quarter * point, new Vec3(-2.0, -1.4999999, 0.25));
            Near(quarter.Transposed() * point, new Vec3(1.9999999, 1.5000001, 0.25));
            Assert.That(quarter == Basis.Identity, Is.False);

            Basis about = new Basis(Vec3.Right, 0.3);
            Near(about.Row0, new Vec3(1.0, 0.0, 0.0));
            Near(about.Row1, new Vec3(0.0, 0.9553365, -0.29552022));
            Near(about.Row2, new Vec3(0.0, 0.29552022, 0.9553365));
            Near(about * point, new Vec3(1.5, -1.9845531, -0.3522063));
            Near(about.Transposed() * point, new Vec3(1.5, -1.836793, 0.8298746));

            Basis skew = new Basis(new Vec3(0.6, 0.0, 0.8), -1.2);
            Near(skew.Row0, new Vec3(0.59190893, 0.7456313, 0.3060683));
            Near(skew.Row1, new Vec3(-0.7456313, 0.3623577, 0.5592235));
            Near(skew.Row2, new Vec3(0.3060683, -0.5592235, 0.7704488));
            Near(skew * point, new Vec3(-0.52688205, -1.7033564, 1.7701616));
            Near(skew.Transposed() * point, new Vec3(2.4556432, 0.25392568, -0.4667323));

            Assert.That(Basis.Identity * point, Is.EqualTo(point));
            Assert.That(Basis.Identity.Transposed() == Basis.Identity, Is.True);
        }

        [Test]
        public void ScalarsAnswerAsGodotDoes()
        {
            Assert.That(SimMath.IsEqualApprox(1.0, 1.000001), Is.True);
            Assert.That(SimMath.IsEqualApprox(1.0, 1.0001), Is.False);
            Assert.That(SimMath.IsEqualApprox(1000.0, 1000.009), Is.True);
            Assert.That(SimMath.IsEqualApprox(1000.0, 1000.011), Is.False);
            Assert.That(SimMath.IsEqualApprox(0.0, 0.000009), Is.True);
            Assert.That(SimMath.IsEqualApprox(0.0, 0.000011), Is.False);
            Assert.That(SimMath.IsEqualApprox(-4.0, -4.00003), Is.True);

            Assert.That(SimMath.CeilToInt(2.0), Is.EqualTo(2));
            Assert.That(SimMath.CeilToInt(2.1), Is.EqualTo(3));
            Assert.That(SimMath.CeilToInt(-2.1), Is.EqualTo(-2));
            Assert.That(SimMath.FloorToInt(2.9), Is.EqualTo(2));
            Assert.That(SimMath.FloorToInt(-2.1), Is.EqualTo(-3));
            Assert.That(SimMath.FloorToInt(-2.0), Is.EqualTo(-2));

            Assert.That(SimMath.Lerp(2.0, 5.0, 0.25), Is.EqualTo(2.75));
            Assert.That(SimMath.Clamp(1.5, 0.0, 1.0), Is.EqualTo(1.0));
            Assert.That(SimMath.Clamp(-1.5, 0.0, 1.0), Is.EqualTo(0.0));
            Assert.That(SimMath.Clamp(0.5, 0.0, 1.0), Is.EqualTo(0.5));
        }

        [Test]
        public void VectorsAnswerAsGodotDoes()
        {
            Vec3 a = new Vec3(1.0, 5.0, -2.0);
            Vec3 b = new Vec3(2.0, 3.0, -2.5);
            Assert.That(a.Min(b), Is.EqualTo(new Vec3(1.0, 3.0, -2.5)));
            Assert.That(a.Max(b), Is.EqualTo(new Vec3(2.0, 5.0, -2.0)));
            Assert.That(a * b, Is.EqualTo(new Vec3(2.0, 15.0, 5.0)));
            Assert.That(a[1], Is.EqualTo(5.0));
            Assert.That(a.WithY(7.0), Is.EqualTo(new Vec3(1.0, 7.0, -2.0)));
            Assert.That(a.WithZ(7.0), Is.EqualTo(new Vec3(1.0, 5.0, 7.0)));
        }

        [Test]
        public void NumbersAreWrittenWithTheirPoint()
        {
            Assert.That(SimText.Num(2.0), Is.EqualTo("2.0"));
            Assert.That(SimText.Num(-11.375), Is.EqualTo("-11.375"));
            Assert.That(SimText.Num(double.NaN), Is.EqualTo("nan"));
            Assert.That(SimText.Num(double.NegativeInfinity), Is.EqualTo("-inf"));
        }

        private static void Near(Vec3 found, Vec3 expected)
        {
            List<double> off = new List<double>
            {
                found.X - expected.X, found.Y - expected.Y, found.Z - expected.Z,
            };
            foreach (double each in off)
            {
                Assert.That(each, Is.EqualTo(0.0).Within(Float), found + " for " + expected);
            }
        }
    }
}
