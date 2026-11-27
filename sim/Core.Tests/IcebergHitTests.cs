using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The match's iceberg hit (§5b.1, D4): drawn first off the sinking stream from its
    /// scenario's bands. From the Godot tests/unit/core/test_iceberg_hit.gd, the part that
    /// is the draw alone: test_hit_stays_inside_its_bands and
    /// test_both_sides_and_both_ends_are_drawn, each without what it asks of the gash on
    /// the ship. Those halves and every other test there map the hit onto the steamer and
    /// are not ported yet: some need only HitMapper and SinkScenario, ported since, the rest
    /// SinkSchedule and MatchSim.
    /// The drawn values are also held to what Godot 4.7.1 drew
    /// (tools/godot_goldens/ship_structure.gd).
    /// </summary>
    public class IcebergHitTests
    {
        private const int SpreadSeeds = 200;

        /// <summary>The floats of a Vector2: how far under a band's least a drawn value may stand.</summary>
        private const double Epsilon = 0.001;

        private const string Scenario = "steamer_open_sea";

        [Test]
        public void HitStaysInsideItsBands()
        {
            HitBands bands = TestData.Bands(Scenario);

            // Every stray, one line each: 200 seeds would be thousands of asserts.
            List<string> strays = new List<string>();
            for (int seedValue = 1; seedValue < SpreadSeeds + 1; seedValue++)
            {
                IcebergHit hit = IcebergHit.Draw(bands, SeedStreams.Derive(seedValue, "sink"));
                string[] what = { "moment", "start", "length", "depth at its start", "depth at its end", "width", "bite" };
                double[] values =
                {
                    hit.Moment, hit.StartX, hit.Length, hit.DepthStart, hit.DepthEnd, hit.Width, hit.Bite,
                };
                Vec2[] drawnFrom =
                {
                    bands.Moment, bands.StartX, bands.Length, bands.Depth, bands.Depth, bands.Width, bands.Bite,
                };
                for (int index = 0; index < what.Length; index++)
                {
                    double value = values[index];
                    Vec2 band = drawnFrom[index];
                    if (value < band.X * (1.0 - Epsilon) || value > band.Y)
                    {
                        strays.Add("seed " + seedValue + ": " + what[index] + " " + value + " outside " + band);
                    }
                }

                if (hit.Side != 1 && hit.Side != -1)
                {
                    strays.Add("seed " + seedValue + ": side " + hit.Side);
                }
            }

            Assert.That(strays, Is.Empty);
        }

        [Test]
        public void BothSidesAreDrawn()
        {
            HitBands bands = TestData.Bands(Scenario);
            int starboard = 0;
            int port = 0;
            for (int seedValue = 1; seedValue < SpreadSeeds + 1; seedValue++)
            {
                IcebergHit hit = IcebergHit.Draw(bands, SeedStreams.Derive(seedValue, "sink"));
                if (hit.Side == 1)
                {
                    starboard++;
                }
                else
                {
                    port++;
                }
            }

            // Even odds on 200 seeds: each side well within 70…130.
            Assert.That(starboard, Is.InRange(70, 130), "starboard");
            Assert.That(port, Is.InRange(70, 130), "port");
        }

        [Test]
        public void AHitIsDrawnAsTheGodotGameDrawsIt()
        {
            HitBands bands = TestData.Bands(Scenario);
            int hits = 0;
            int scales = 0;
            foreach (string line in ShipStructureGoldens.Lines)
            {
                string[] told = line.Split(' ');
                if (told[0] == "hit")
                {
                    hits++;
                    long seedValue = long.Parse(told[1], CultureInfo.InvariantCulture);
                    IcebergHit hit = IcebergHit.Draw(bands, SeedStreams.Derive(seedValue, "sink"));
                    Assert.That(hit.Side, Is.EqualTo(int.Parse(told[3], CultureInfo.InvariantCulture)), line);

                    // The bands are 32-bit in Godot and here (DataReader), and so is what its
                    // randf_range gives back: Godot's draws, to the last bit.
                    double[] drawn =
                    {
                        hit.Moment, hit.StartX, hit.Length, hit.DepthStart, hit.DepthEnd, hit.Width, hit.Bite,
                    };
                    int[] at = { 2, 4, 5, 6, 7, 8, 9 };
                    for (int index = 0; index < drawn.Length; index++)
                    {
                        double expected = Number(told[at[index]]);

                        // Her width is worked out in doubles and written at full precision; the
                        // others are 32-bit floats, written as their short text.
                        Assert.That(
                            drawn[index], Is.EqualTo(index == 5 ? expected : SimMath.RoundToSingle(expected)),
                            line + " value " + index);
                    }

                    Assert.That(hit.EndX(), Is.EqualTo(hit.StartX + hit.Length));
                    Assert.That(hit.DepthAt(hit.StartX), Is.EqualTo(hit.DepthStart));
                    Assert.That(hit.DepthAt(hit.EndX()), Is.EqualTo(hit.DepthEnd).Within(1e-12));
                    Assert.That(hit.SideName(), Is.EqualTo(hit.Side == 1 ? "starboard" : "port"));
                }
                else if (told[0] == "log_even")
                {
                    scales++;
                    long bits = long.Parse(told[1], CultureInfo.InvariantCulture);
                    double expected = Number(told[2]);
                    Assert.That(
                        IcebergHit.LogEven(new Vec2((float)0.005, (float)0.1), bits),
                        Is.EqualTo(expected).Within(expected * 1e-7),
                        line + ": the band's ends are 32-bit floats, which the script wrote as their short text");
                }
            }

            Assert.That(hits, Is.EqualTo(4));
            Assert.That(scales, Is.EqualTo(5));
        }

        private static double Number(string text) =>
            double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
