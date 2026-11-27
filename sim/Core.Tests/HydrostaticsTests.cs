using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_hydrostatics.gd, test for test. §5b.4
    /// layer 1: Hydrostatics against closed forms and counted points — a box cut by the sea
    /// at any attitude, a box barge afloat, a section upside down — and a cell's water at any
    /// attitude (TiltedBox).
    /// </summary>
    public class HydrostaticsTests
    {
        private const long Seed = 24;

        /// <summary>Random attitudes the box is cut at, and the points thrown at it per attitude.</summary>
        private const int Attitudes = 6;
        private const int Samples = 60000;

        /// <summary>How many standard errors a counted volume or centre may stand from the cut's.</summary>
        private const double Errors = 4.0;
        private const double Exact = 1e-9;

        [Test]
        public void BoxCutMatchesMonteCarloAtRandomAttitudes()
        {
            SimRng rng = new SimRng(Seed);
            Vec3 low = new Vec3(2.0, -1.0, -0.5);
            Vec3 high = new Vec3(6.0, 1.5, 3.0);
            double boxVolume = (high.X - low.X) * (high.Y - low.Y) * (high.Z - low.Z);
            for (int attitude = 0; attitude < Attitudes; attitude++)
            {
                double upX = 0.0;
                double upY = 0.0;
                double upZ = 0.0;
                while (Math.Sqrt((upX * upX) + (upY * upY) + (upZ * upZ)) < 0.2)
                {
                    upX = rng.RandfRange(-1, 1);
                    upY = rng.RandfRange(-1, 1);
                    upZ = rng.RandfRange(-1, 1);
                }

                Hydrostatics.Sea sea = new Hydrostatics.Sea(upX, upY, upZ, 0.0);
                double lowest = double.PositiveInfinity;
                double highest = double.NegativeInfinity;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vec3 at = new Vec3(
                        (corner & 1) != 0 ? high.X : low.X,
                        (corner & 2) != 0 ? high.Y : low.Y,
                        (corner & 4) != 0 ? high.Z : low.Z);
                    double height = -sea.Depth(at.X, at.Y, at.Z);
                    lowest = Math.Min(lowest, height);
                    highest = Math.Max(highest, height);
                }

                sea.Height = lowest + ((highest - lowest) * rng.RandfRange(0.2, 0.8));
                Hydrostatics.Cut cut = Hydrostatics.CutBox(low.X, high.X, low.Y, high.Y, low.Z, high.Z, sea);
                int under = 0;
                double[] sums = { 0.0, 0.0, 0.0 };
                double[] squares = { 0.0, 0.0, 0.0 };
                for (int sample = 0; sample < Samples; sample++)
                {
                    double[] point =
                    {
                        rng.RandfRange(low.X, high.X), rng.RandfRange(low.Y, high.Y), rng.RandfRange(low.Z, high.Z),
                    };
                    if (sea.Depth(point[0], point[1], point[2]) > 0.0)
                    {
                        under += 1;
                        for (int axis = 0; axis < 3; axis++)
                        {
                            sums[axis] += point[axis];
                            squares[axis] += point[axis] * point[axis];
                        }
                    }
                }

                double share = (double)under / Samples;
                double shareError = Math.Sqrt(share * (1.0 - share) / Samples);
                string what = "attitude " + attitude;
                Assert.That(cut.Volume / boxVolume, Is.EqualTo(share).Within(Errors * shareError), what + ": volume");
                double[] centre = { cut.X, cut.Y, cut.Z };
                for (int axis = 0; axis < 3; axis++)
                {
                    double mean = sums[axis] / under;
                    double error = Math.Sqrt(Math.Max((squares[axis] / under) - (mean * mean), 0.0) / under);
                    Assert.That(centre[axis], Is.EqualTo(mean).Within(Errors * error), what + ": centre");
                }

                // The waterplane is how fast the volume grows as the sea rises, and lies on it.
                double step = 1e-5;
                Hydrostatics.Cut above = Hydrostatics.CutBox(
                    low.X, high.X, low.Y, high.Y, low.Z, high.Z, sea.AtHeight(sea.Height + step));
                Hydrostatics.Cut below = Hydrostatics.CutBox(
                    low.X, high.X, low.Y, high.Y, low.Z, high.Z, sea.AtHeight(sea.Height - step));
                double growth = (above.Volume - below.Volume) / (2.0 * step);
                Assert.That(cut.Waterplane, Is.EqualTo(growth).Within(1e-4 * growth), what + ": waterplane");
                Assert.That(sea.Depth(cut.PlaneX, cut.PlaneY, cut.PlaneZ), Is.EqualTo(0.0).Within(1e-9), what);
            }
        }

        [Test]
        public void BoxCutIsExactUpright()
        {
            Hydrostatics.Cut cut = Hydrostatics.CutBox(0.0, 4.0, -2.0, 1.0, -1.0, 2.0, Hydrostatics.Level(0.25));
            Assert.That(cut.Volume, Is.EqualTo(4.0 * 2.25 * 3.0).Within(Exact));
            Assert.That(cut.X, Is.EqualTo(2.0).Within(Exact));
            Assert.That(cut.Y, Is.EqualTo(-0.875).Within(Exact));
            Assert.That(cut.Z, Is.EqualTo(0.5).Within(Exact));
            Assert.That(cut.Waterplane, Is.EqualTo(12.0).Within(Exact));
            Assert.That(cut.PlaneX, Is.EqualTo(2.0).Within(Exact));
            Assert.That(cut.PlaneY, Is.EqualTo(0.25).Within(Exact));
            Assert.That(cut.PlaneZ, Is.EqualTo(0.5).Within(Exact));
            Hydrostatics.Cut drowned = Hydrostatics.CutBox(0.0, 4.0, -2.0, 1.0, -1.0, 2.0, Hydrostatics.Level(5.0));
            Assert.That(drowned.Volume, Is.EqualTo(36.0).Within(Exact), "wholly under");
            Assert.That(drowned.Waterplane, Is.EqualTo(0.0), "no waterplane wholly under");
            Hydrostatics.Cut dry = Hydrostatics.CutBox(0.0, 4.0, -2.0, 1.0, -1.0, 2.0, Hydrostatics.Level(-3.0));
            Assert.That(dry.Volume, Is.EqualTo(0.0), "nothing under wholly above");
        }

        [Test]
        public void BoxBargeFloatsAtItsDraught()
        {
            List<HullSection> sections = Barge(10, 20.0, 3.0, -2.0, 1.0);
            double draught = 1.2;
            double volume = 20.0 * 6.0 * draught;
            Hydrostatics.Sea level = Hydrostatics.FloatAt(sections, Hydrostatics.Level(0.0), volume);
            Assert.That(level.Height, Is.EqualTo(-2.0 + draught).Within(Exact), "afloat at her draught");
            double[] weight = { 0.0, -1.0, 0.0 };
            Hydrostatics.Sea rest = Hydrostatics.Rest(sections, volume, weight);
            Assert.That(rest.Trim(), Is.EqualTo(0.0).Within(Exact), "no trim");
            Assert.That(rest.List(), Is.EqualTo(0.0).Within(Exact), "no list");
            Assert.That(rest.Height, Is.EqualTo(-2.0 + draught).Within(Exact), "at rest at her draught");

            // A box's GM: KB = draught / 2, BM = beam² / (12 draught); listed a little, the
            // wall-sided lever adds BM / 2 · tan² of the list.
            double gm = (draught * 0.5) + (36.0 / (12.0 * draught)) - (-1.0 + 2.0);
            double heel = Hydrostatics.Heel;
            double expected = gm + (36.0 / (12.0 * draught) * 0.5 * heel * heel);
            double measured = Hydrostatics.MetacentricHeight(sections, volume, weight, rest);
            Assert.That(measured, Is.EqualTo(expected).Within(1e-6), "GM of a box barge");

            // Weight off the centreline: she lists toward it until her lift stands under it.
            weight[2] = 0.1;
            Hydrostatics.Sea listed = Hydrostatics.Rest(sections, volume, weight);
            Assert.That(listed.List(), Is.GreaterThan(0.0), "weight to starboard lists her to starboard");
            Hydrostatics.Cut cut = Hydrostatics.CutHull(sections, listed);
            double[] lever = Hydrostatics.Lever(cut, weight, listed);
            Assert.That(lever[1], Is.EqualTo(0.0).Within(1e-8), "her lift under her weight");
            Assert.That(cut.Volume, Is.EqualTo(volume).Within(1e-6), "displacing her weight");
        }

        [Test]
        public void SectionCutWorksUpsideDown()
        {
            Vec2[] house =
            {
                new Vec2(-2.0, -2.0), new Vec2(2.0, -2.0), new Vec2(2.0, 0.0), new Vec2(1.0, 0.0), new Vec2(1.0, 1.0),
                new Vec2(-1.0, 1.0), new Vec2(-1.0, 0.0), new Vec2(-2.0, 0.0),
            };
            HullSection section = Section(3.0, 2.0, house);

            // Upside down, the world's up her down: the sea takes what stands above y = 0.5
            // on her — the top of the deckhouse, which now hangs lowest.
            Hydrostatics.Sea inverted = new Hydrostatics.Sea(0.0, -1.0, 0.0, -0.5);
            Hydrostatics.Cut cut = Hydrostatics.CutSection(section, inverted);
            Assert.That(cut.Volume, Is.EqualTo(1.0 * 2.0).Within(Exact), "the house's top half under");
            Assert.That(cut.X, Is.EqualTo(3.0).Within(Exact));
            Assert.That(cut.Y, Is.EqualTo(0.75).Within(Exact));
            Assert.That(cut.Z, Is.EqualTo(0.0).Within(Exact));
            Assert.That(cut.Waterplane, Is.EqualTo(2.0 * 2.0).Within(Exact), "the house's breadth, her length");
            Assert.That(cut.PlaneY, Is.EqualTo(0.5).Within(Exact));

            // Deeper, the sea takes the hull's deck and the house: two shapes, one cut.
            Hydrostatics.Cut deeper = Hydrostatics.CutSection(section, inverted.AtHeight(0.5));
            Assert.That(deeper.Volume, Is.EqualTo(((4.0 * 0.5) + (2.0 * 1.0)) * 2.0).Within(Exact), "deck and house under");

            // Half her area on the deck's band at y -0.25, half in the house at 0.5.
            Assert.That(deeper.Y, Is.EqualTo(0.125).Within(Exact));
            Assert.That(deeper.Waterplane, Is.EqualTo(4.0 * 2.0).Within(Exact));

            // On her side, starboard up: the sea takes her port side to the centreline.
            Hydrostatics.Cut onSide = Hydrostatics.CutSection(section, new Hydrostatics.Sea(0.0, 0.0, 1.0, 0.0));
            Assert.That(onSide.Volume, Is.EqualTo(((2.0 * 2.0) + 1.0) * 2.0).Within(Exact), "her port half");
            Assert.That(onSide.Z, Is.LessThan(0.0), "to port");
        }

        [Test]
        public void TiltedBoxWaterMatchesTheCutAtRandomAttitudes()
        {
            // A cell's water (TiltedBox) at random attitudes, and near level where its spreads
            // grow narrow: the volume under a surface and its centre as the box cut by that
            // surface has them, and the height for that volume back where it was.
            SimRng rng = new SimRng(Seed);
            Vec3 low = new Vec3(4.0, -2.5, -3.75);
            Vec3 high = new Vec3(15.0, 0.0, 3.75);
            double capacity = 11.0 * 2.5 * 7.5;
            TiltedBox box = new TiltedBox(low, high, capacity, 1.0);
            double[] spreads = { 1.0, 0.2, 1e-4, 1e-7 };
            for (int attitude = 0; attitude < 300; attitude++)
            {
                double spread = spreads[attitude % 4];
                double upX = rng.RandfRange(-spread, spread);
                double upY = 1.0;
                double upZ = rng.RandfRange(-spread, spread);
                if (attitude % 4 == 0)
                {
                    upX = rng.RandfRange(-1, 1);
                    upY = rng.RandfRange(-1, 1);
                    upZ = rng.RandfRange(-1, 1);
                }

                double length = Math.Sqrt((upX * upX) + (upY * upY) + (upZ * upZ));
                double ux = upX / length;
                double uy = upY / length;
                double uz = upZ / length;
                box.Turn(ux, uy, uz);
                double height = rng.RandfRange(box.Bottom(), box.Top());
                Hydrostatics.Cut cut = Hydrostatics.CutBox(
                    low.X, high.X, low.Y, high.Y, low.Z, high.Z, new Hydrostatics.Sea(ux, uy, uz, height));
                double water = box.Volume(height);
                Assert.That(water, Is.EqualTo(cut.Volume).Within(capacity * 1e-9), "volume, attitude " + attitude);
                Assert.That(box.Height(water), Is.EqualTo(height).Within(1e-7), "height back, attitude " + attitude);
                if (cut.Volume > capacity * 1e-3)
                {
                    double[] centre = box.Centre(height);
                    double offX = centre[0] - cut.X;
                    double offY = centre[1] - cut.Y;
                    double offZ = centre[2] - cut.Z;
                    Assert.That(
                        Math.Sqrt((offX * offX) + (offY * offY) + (offZ * offZ)),
                        Is.LessThan(1e-6),
                        "centre, attitude " + attitude);
                }
            }
        }

        /// <summary>A section of a length at x with an outline, (z, y) pairs.</summary>
        private static HullSection Section(double x, double length, Vec2[] outline)
        {
            HullSection section = new HullSection();
            section.X = x;
            section.Length = length;
            section.Outline = (Vec2[])outline.Clone();
            return section;
        }

        /// <summary>
        /// A box barge: count sections of a rectangle halfBeam either side of the centreline
        /// from keel to deck, length long in all, centred on x = 0.
        /// </summary>
        private static List<HullSection> Barge(int count, double length, double halfBeam, double keel, double deck)
        {
            List<HullSection> sections = new List<HullSection>();
            Vec2[] rectangle =
            {
                new Vec2(-halfBeam, keel), new Vec2(halfBeam, keel), new Vec2(halfBeam, deck), new Vec2(-halfBeam, deck),
            };
            for (int index = 0; index < count; index++)
            {
                double x = (-length * 0.5) + (length * (index + 0.5) / count);
                sections.Add(Section(x, length / count, rectangle));
            }

            return sections;
        }

        [Test]
        public void TiltedBoxHeightFollowsItsTurns()
        {
            // The same water asked of one box at one attitude after another, and turned back: at
            // each the height a box only ever turned there gives it, to the last bit.
            Vec3 low = new Vec3(4.0, -2.5, -3.75);
            Vec3 high = new Vec3(15.0, 0.0, 3.75);
            double capacity = 11.0 * 2.5 * 7.5;
            TiltedBox box = new TiltedBox(low, high, capacity, 1.0);
            double water = capacity * 0.3;
            double[][] ups =
            {
                new[] { 0.0, 1.0, 0.0 },
                new[] { 0.28, 0.95, 0.14 },
                new[] { -0.6, 0.7, 0.39 },
                new[] { 0.28, 0.95, 0.14 },
                new[] { 0.0, 1.0, 0.0 },
            };
            for (int at = 0; at < ups.Length; at++)
            {
                double[] up = ups[at];
                double length = Math.Sqrt((up[0] * up[0]) + (up[1] * up[1]) + (up[2] * up[2]));
                box.Turn(up[0] / length, up[1] / length, up[2] / length);
                TiltedBox fresh = new TiltedBox(low, high, capacity, 1.0);
                fresh.Turn(up[0] / length, up[1] / length, up[2] / length);
                Assert.That(box.Height(water), Is.EqualTo(fresh.Height(water)), "attitude " + at);
            }
        }

        [Test]
        public void TiltedBoxSidewaysShareScalesItsWaterShiftAcross()
        {
            // The same water in the same box at the same heel: with a sideways share of 0.25 its
            // centre lies a quarter as far across from the box's middle as with the whole shift,
            // and along her and up it lies where the whole box puts it.
            Vec3 low = new Vec3(-40.0, -3.0, -14.0);
            Vec3 high = new Vec3(40.0, 0.0, 14.0);
            double capacity = 80.0 * 3.0 * 28.0 * 0.95;
            double heel = 12.0 * Math.PI / 180.0;
            TiltedBox whole = new TiltedBox(low, high, capacity, 1.0);
            TiltedBox quarter = new TiltedBox(low, high, capacity, 1.0, 0.25);
            double water = capacity * 0.3;
            foreach (TiltedBox box in new[] { whole, quarter })
            {
                box.Turn(0.0, Math.Cos(heel), Math.Sin(heel));
            }

            double[] full = whole.Centre(whole.Height(water));
            double[] cut = quarter.Centre(quarter.Height(water));
            Assert.That(Math.Abs(full[2]), Is.GreaterThan(1.0), "the whole shift moves her water across");
            Assert.That(cut[2], Is.EqualTo(full[2] * 0.25).Within(1e-9), "a quarter as far across");
            Assert.That(cut[0], Is.EqualTo(full[0]), "along her as the whole box");
            Assert.That(cut[1], Is.EqualTo(full[1]), "up as the whole box");
        }

        [Test]
        public void ACellShiftsItsWaterWhollyUnlessTold()
        {
            // A cell's sideways share is 1 unless its data says otherwise, and a box given it is
            // the box given none, to the last bit.
            Assert.That(new FloodCell().Sideways, Is.EqualTo(1.0), "a cell's water shifts wholly by default");
            Vec3 low = new Vec3(4.0, -2.5, -3.75);
            Vec3 high = new Vec3(15.0, 0.0, 3.75);
            double capacity = 11.0 * 2.5 * 7.5;
            TiltedBox plain = new TiltedBox(low, high, capacity, 1.0);
            TiltedBox whole = new TiltedBox(low, high, capacity, 1.0, 1.0);
            foreach (TiltedBox box in new[] { plain, whole })
            {
                box.Turn(0.28, 0.95, 0.14);
            }

            double water = capacity * 0.4;
            Assert.That(whole.Centre(whole.Height(water)), Is.EqualTo(plain.Centre(plain.Height(water))));
        }
    }
}
