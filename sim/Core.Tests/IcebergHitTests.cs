using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_iceberg_hit.gd, test for test. The match's iceberg hit
    /// (§5b.1, D4): drawn first off the sinking stream from its scenario's bands, a pure
    /// function of (ship, scenario, seed); its gash one opening per cell of the steamer it
    /// crosses within its bite, where it crosses — to the sea from the cell at her shell, into
    /// that cell from one behind it; and the doors that jam and the portholes left open drawn
    /// at their rates. Each seed's first draw, as a match draws it before the must-sink rule
    /// (MustSinkTests) has its say.
    /// The drawn values are also held to what Godot 4.7.1 drew
    /// (tools/godot_goldens/ship_structure.gd).
    /// </summary>
    [Reference]
    public class IcebergHitTests
    {
        private const long Seed = 1701;
        private const int SpreadSeeds = 200;
        private const int RateSeeds = 1000;

        /// <summary>
        /// How many standard deviations a count of a binomial's successes may stray from its
        /// mean, at most.
        /// </summary>
        private const double Deviations = 4.0;

        /// <summary>
        /// Metres the gash's openings may stand off what they are checked against: the floats
        /// of a Vector3.
        /// </summary>
        private const double Epsilon = 0.001;

        private const string Scenario = "steamer_open_sea";

        private ShipStructure _structure = null!;
        private ShipLayout _layout = null!;
        private SinkScenario _sinking = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("steamer");
            _layout = TestData.Layout("steamer");
            _sinking = TestData.Scenario(Scenario);
        }

        [Test]
        public void HitIsPureInShipScenarioAndSeed()
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (long seedValue in new[] { 1, 2, 3, Seed })
            {
                string first = Told(Schedule(seedValue));
                Assert.That(Told(Schedule(seedValue)), Is.EqualTo(first), "seed " + seedValue + " again");
                seen.Add(first);
            }

            Assert.That(seen.Count, Is.EqualTo(4), "every seed strikes her somewhere of its own");
            foreach (long seedValue in new[] { 2, Seed })
            {
                MatchConfig config = TestData.Config(8, _sinking, seedValue, _layout);
                MatchSim sim = MatchSim.Create(config);
                MatchConfig again = TestData.Config(8, _sinking, seedValue, _layout);
                string played = Told(sim.Schedule);
                Assert.That(Told(MatchSim.Create(again).Schedule), Is.EqualTo(played), "seed " + seedValue + "'s match");

                // Restoring takes the hit as it was; continuing from a snapshot strikes it alike.
                IcebergHit hit = sim.Schedule.Hit()!;
                sim.Restore(sim.Snapshot());
                Assert.That(sim.Schedule.Hit(), Is.SameAs(hit), "seed " + seedValue + ": restoring draws nothing");
                MatchSim continued = MatchSim.FromSnapshot(sim.Snapshot(), config);
                Assert.That(
                    continued.Schedule, Is.SameAs(sim.Schedule), "seed " + seedValue + " continued, unbaked");
            }

            // Without a hit in the scenario, or a ship to strike, nothing is struck.
            ShipLayout layout = _layout;
            SinkScenario unstruck = TestData.FixtureScenario("steamer");
            foreach (SinkSchedule schedule in new[]
            {
                new SinkSchedule(
                    unstruck, layout.Freeboard, SeedStreams.Derive(Seed, "sink"), layout.Structure, null, null, TestData.Root),
                new SinkSchedule(
                    TestData.Scenario("steamer_open_sea"), layout.Freeboard, SeedStreams.Derive(Seed, "sink"), null, null, null,
                    TestData.Root),
            })
            {
                Assert.That(schedule.Hit(), Is.Null);
                Assert.That(schedule.Damage(), Is.Null);
                Assert.That(schedule.HitTick(), Is.EqualTo(-1));
            }
        }

        [Test]
        public void HitStaysInsideItsBands()
        {
            HitBands bands = _sinking.Hit!;
            ShipStructure structure = _structure;
            Rect2 zone = new Rect2(
                structure.HitZoneX.X,
                structure.HitZoneY.X,
                structure.HitZoneX.Y - structure.HitZoneX.X,
                structure.HitZoneY.Y - structure.HitZoneY.X);
            double startsAt = _sinking.StartsAt;

            // Every stray, one line each: 200 seeds would be thousands of asserts.
            List<string> strays = new List<string>();
            for (int seedValue = 1; seedValue < SpreadSeeds + 1; seedValue++)
            {
                Struck schedule = Schedule(seedValue);
                IcebergHit hit = schedule.Hit;
                HitDamage damage = schedule.Damage;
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

                if (schedule.HitTick != Ticks.FromSeconds(startsAt + hit.Moment))
                {
                    strays.Add("seed " + seedValue + ": struck at tick " + schedule.HitTick);
                }

                foreach (Vec3 point in damage.Trace)
                {
                    if (!zone.Grow(Epsilon).HasPoint(new Vec2(point.X, point.Y)))
                    {
                        strays.Add("seed " + seedValue + ": the gash runs out of her hit zone");
                    }

                    if (Math.Sign(point.Z) != hit.Side)
                    {
                        strays.Add("seed " + seedValue + ": the gash runs on her other side");
                    }
                }

                foreach (ShipOpening opening in damage.Openings)
                {
                    double most = hit.Width * (opening.Size.X + Epsilon) * bands.Unevenness.Y;
                    if (!zone.HasPoint(new Vec2(opening.Centre.X, opening.Centre.Y)))
                    {
                        strays.Add("seed " + seedValue + ": " + opening.Name + " out of her hit zone");
                    }

                    if (opening.Area <= 0.0 || opening.Area > most)
                    {
                        strays.Add("seed " + seedValue + ": " + opening.Name + " more than its share");
                    }

                    string into = opening.Joins[1];
                    if (opening.Kind != ShipOpening.OpeningKind.Gash || into == opening.Joins[0])
                    {
                        strays.Add("seed " + seedValue + ": " + opening.Name + " is no gash");
                    }
                    else if (into != ShipOpening.Sea && structure.CellNamed(into) == -1)
                    {
                        strays.Add("seed " + seedValue + ": " + opening.Name + " opens into nothing");
                    }
                }
            }

            Assert.That(strays, Is.Empty);
        }

        [Test]
        public void BothSidesAndBothEndsAreDrawn()
        {
            int starboard = 0;
            int port = 0;
            HashSet<string> opened = new HashSet<string>();
            for (int seedValue = 1; seedValue < SpreadSeeds + 1; seedValue++)
            {
                Struck schedule = Schedule(seedValue);
                if (schedule.Hit.Side == 1)
                {
                    starboard++;
                }
                else
                {
                    port++;
                }

                foreach (string cell in Opened(schedule.Damage))
                {
                    opened.Add(cell);
                }
            }

            // Even odds on 200 seeds: each side well within 70…130.
            Assert.That(starboard, Is.InRange(70, 130), "starboard");
            Assert.That(port, Is.InRange(70, 130), "port");
            foreach (string end in new[] { "aft_peak", "forepeak" })
            {
                Assert.That(opened.Contains(end), Is.True, "a gash reaches " + end);
            }
        }

        [Test]
        public void GashOpensOnlyTheCellsItCrosses()
        {
            ShipStructure structure = _structure;

            // Along the starboard side void of the hold, shallow enough in: the void alone.
            Assert.That(Opened(Mapped(Hit(1, 6.0, 10.0, 0.3, 0.3))), Is.EqualTo(new[] { "hold_wing_s" }));

            // The port side is the port side's.
            Assert.That(Opened(Mapped(Hit(-1, 6.0, 10.0, 0.3, 0.3))), Is.EqualTo(new[] { "hold_wing_p" }));

            // Aft, under the cabins' floor: the bilge's starboard half, never the cabins over it
            // nor the half across the centre girder.
            Assert.That(Opened(Mapped(Hit(1, -10.0, -5.0, 1.0, 1.0))), Is.EqualTo(new[] { "aft_bilge_s" }));
            Assert.That(Opened(Mapped(Hit(-1, -10.0, -5.0, 1.0, 1.0))), Is.EqualTo(new[] { "aft_bilge_p" }));

            // Across the engine room's after bulkhead: the bilge aft of it, and the stokehold
            // forward of it, its floor down on her tank top (#74).
            HitDamage across = Mapped(Hit(1, -6.0, -1.0, 1.0, 1.0));
            Assert.That(Opened(across), Is.EqualTo(new[] { "aft_bilge_s", "engine_room" }));
            Assert.That(across.Weakened, Is.Empty, "both its ends stand clear of a wall");

            // Ending just short of the hold's after bulkhead weakens it, and nothing else.
            HitDamage shortOf = Mapped(Hit(1, -1.0, 3.5, 1.0, 1.0));
            Assert.That(shortOf.Weakened, Is.EqualTo(new[] { "bulkhead_hold" }));
            foreach (HitDamage damage in new[] { across, shortOf })
            {
                double crossed = 0.0;
                foreach (ShipOpening opening in damage.Openings)
                {
                    FloodCell cell = structure.Cells[structure.CellNamed(opening.Joins[0])];
                    string what = opening.Name + " within its cell";
                    Assert.That(
                        opening.Centre.X - (opening.Size.X * 0.5), Is.InRange(cell.Low.X - Epsilon, cell.High.X), what);
                    Assert.That(
                        opening.Centre.X + (opening.Size.X * 0.5), Is.InRange(cell.Low.X, cell.High.X + Epsilon), what);
                    Assert.That(opening.Centre.Y, Is.InRange(cell.Low.Y, cell.High.Y), what);
                    crossed += opening.Size.X;
                }

                Assert.That(crossed, Is.EqualTo(damage.ToX - damage.FromX).Within(Epsilon), "the gash's length");
            }
        }

        [Test]
        public void AGashAlongHerMiddleOpensTheStokeholdToTheSea()
        {
            // Along the engine room's run 1 m under her waterline: through her own shell into the
            // stokehold, a room people walk in, with no wing void between (#74).
            HitDamage middle = Mapped(Hit(1, -2.0, 3.0, 1.0, 0.3));
            Assert.That(Opened(middle), Is.EqualTo(new[] { "engine_room" }));
            Assert.That(middle.Openings[0].Joins[1], Is.EqualTo(ShipOpening.Sea), "straight to the sea");

            // Wholly under her tank top: the double bottom's starboard half alone.
            HitDamage low = Mapped(Hit(1, -2.0, 3.0, 1.6, 1.5));
            Assert.That(Opened(low), Is.EqualTo(new[] { "engine_bilge_s" }));
        }

        [Test]
        public void ShallowBiteOpensTheWingNotTheLowerHold()
        {
            // Low along her hold the wing is a wedge between her shell and the hold's wall, too
            // narrow for a body under its passage (#148): a bite no deeper than it opens the wing
            // alone, and nowhere anyone can be; a deeper one holes the lower hold behind it too.
            HitDamage shallow = Mapped(Hit(1, 6.0, 10.0, 0.3, 0.3));
            Assert.That(Opened(shallow), Is.EqualTo(new[] { "hold_wing_s" }));
            Assert.That(_layout.OpensPlace(shallow.Openings[0]), Is.False, "under the wing's passage");
            HitDamage deep = Mapped(Hit(1, 6.0, 10.0, 0.3, 1.5));
            Assert.That(Opened(deep), Is.EqualTo(new[] { "hold_bilge", "hold_wing_s" }), "through the wing");

            // The lower hold's hole is in the wing's inner wall: it opens into the wing, not the
            // sea.
            Assert.That(deep.Openings[0].Joins[1], Is.EqualTo("hold_wing_s"), "the lower hold holed into the wing");
            Assert.That(deep.Openings[1].Joins[1], Is.EqualTo(ShipOpening.Sea), "the wing holed to the sea");
            Assert.That(_layout.OpensPlace(deep.Openings[0]), Is.True, "the lower hold is a place");
        }

        [Test]
        public void AGashAlongEachOldVoidOpensAPlacePeopleCanBe()
        {
            // Every cell of hers that was a void is a place a body can be (#148): a gash along
            // each, where gashes run, opens a room in it — over its floor — for someone there to
            // see the sea come in. The wing's passage stands under her main deck, high in it.
            KeyValuePair<string, IcebergHit>[] gashes =
            {
                new KeyValuePair<string, IcebergHit>("aft_peak", Hit(1, -17.0, -14.0, 1.6, 0.5)),
                new KeyValuePair<string, IcebergHit>("aft_bilge_p", Hit(-1, -11.0, -6.0, 1.2, 0.5)),
                new KeyValuePair<string, IcebergHit>("aft_bilge_s", Hit(1, -11.0, -6.0, 1.7, 0.5)),
                new KeyValuePair<string, IcebergHit>("engine_bilge_p", Hit(-1, -2.0, 3.0, 1.7, 0.5)),
                new KeyValuePair<string, IcebergHit>("engine_bilge_s", Hit(1, -2.0, 3.0, 1.6, 1.5)),
                new KeyValuePair<string, IcebergHit>("hold_bilge", Hit(-1, 6.0, 12.0, 1.5, 1.5)),
                new KeyValuePair<string, IcebergHit>("hold_wing_p", Hit(-1, 4.5, 6.5, -2.8, 0.3)),
                new KeyValuePair<string, IcebergHit>("hold_wing_s", Hit(1, 4.5, 6.5, -2.8, 0.3)),
                new KeyValuePair<string, IcebergHit>("forepeak", Hit(1, 15.5, 18.5, 0.9, 0.5)),
            };
            foreach (KeyValuePair<string, IcebergHit> gash in gashes)
            {
                HitDamage damage = Mapped(gash.Value);
                ShipOpening? into = null;
                foreach (ShipOpening opening in damage.Openings)
                {
                    if (opening.Joins[0] == gash.Key)
                    {
                        into = opening;
                    }
                }

                Assert.That(into, Is.Not.Null, "the gash opens the " + gash.Key);
                if (into != null)
                {
                    Assert.That(_layout.OpensPlace(into), Is.True, "into a place people can be in the " + gash.Key);
                }
            }
        }

        /// <summary>A cell the gash runs through for less than the bands' least run is not holed.</summary>
        [Test]
        public void ASliverOfARunOpensNothing()
        {
            HitBands bands = _sinking.Hit!;
            Assert.That(bands.LeastRun, Is.GreaterThan(0.0), "the bands keep slivers out");

            // Into the stokehold for 5 cm past the hold's after bulkhead.
            HitDamage sliver = Mapped(Hit(1, 4.0 - 0.05, 10.0, 1.0, 1.0));
            Assert.That(Opened(sliver).Contains("engine_room"), Is.False, "5 cm into a cell holes nothing");
            HitDamage run = Mapped(Hit(1, 4.0 - 0.5, 10.0, 1.0, 1.0));
            Assert.That(Opened(run).Contains("engine_room"), Is.True, "half a metre does");
        }

        [Test]
        public void HitAboveTheWaterlineOpensNothingBelowIt()
        {
            double waterline = _structure.WaterlineY;
            HitDamage above = Mapped(Hit(1, -12.0, 12.0, -0.5, 2.0, -0.3));
            Assert.That(above.Openings, Is.Not.Empty, "it opens what it crosses");
            foreach (ShipOpening opening in above.Openings)
            {
                double lowest = opening.Centre.Y - (opening.Size.Y * 0.5);
                Assert.That(lowest, Is.GreaterThan(waterline), opening.Name + " stands over the sea");
            }
        }

        [Test]
        public void JamAndOpenChancesMatchTheirRates()
        {
            ShipStructure structure = _structure;
            Dictionary<string, int> jammed = new Dictionary<string, int>();
            Dictionary<string, int> leftOpen = new Dictionary<string, int>();
            for (int seedValue = 1; seedValue < RateSeeds + 1; seedValue++)
            {
                HitDamage damage = Schedule(seedValue).Damage;
                foreach (string door in damage.Jammed)
                {
                    jammed[door] = (jammed.TryGetValue(door, out int had) ? had : 0) + 1;
                }

                foreach (string opening in damage.LeftOpen)
                {
                    leftOpen[opening] = (leftOpen.TryGetValue(opening, out int had) ? had : 0) + 1;
                }
            }

            // Each door on its own; the portholes together, as one binomial's mean and variance.
            int doors = 0;
            int ports = 0;
            int portsOpen = 0;
            double mean = 0.0;
            double variance = 0.0;
            foreach (ShipOpening opening in structure.Openings)
            {
                double chance = opening.FlipChance;
                if (opening.ShutsAtHit)
                {
                    doors += 1;
                    int count = jammed.TryGetValue(opening.Name, out int had) ? had : 0;
                    double spread = RateSeeds * chance * (1.0 - chance);
                    AssertBinomial(count, RateSeeds * chance, spread, opening.Name + " jammed");
                }
                else if (opening.Starts == ShipOpening.OpeningStart.Shut && chance > 0.0)
                {
                    ports += 1;
                    portsOpen += leftOpen.TryGetValue(opening.Name, out int had) ? had : 0;
                    mean += RateSeeds * chance;
                    variance += RateSeeds * chance * (1.0 - chance);
                }
                else
                {
                    Assert.That(leftOpen.ContainsKey(opening.Name), Is.False, opening.Name + " has no chance to flip");
                }
            }

            Assert.That(doors, Is.GreaterThan(0), "watertight doors are drawn");
            Assert.That(ports, Is.GreaterThan(0), "portholes are drawn");
            AssertBinomial(portsOpen, mean, variance, "portholes left open");
        }

        private static void AssertBinomial(int count, double mean, double variance, string what)
        {
            double band = Deviations * Math.Sqrt(variance);
            Assert.That(
                (double)count, Is.InRange(mean - band, mean + band),
                what + ": " + count + ", expected " + mean.ToString("F1", CultureInfo.InvariantCulture));
        }

        /// <summary>The first hit her match on a seed draws, and what it does to her.</summary>
        private sealed class Struck
        {
            public readonly IcebergHit Hit;
            public readonly HitDamage Damage;
            public readonly int HitTick;

            public Struck(SinkScenario scenario, ShipStructure structure, long seedValue)
            {
                SimRng stream = SeedStreams.Derive(seedValue, "sink");
                Hit = IcebergHit.Draw(scenario.Hit!, stream);
                Damage = HitMapper.Map(Hit, structure, scenario.Hit!, stream);
                HitTick = Ticks.FromSeconds(scenario.StartsAt + Hit.Moment);
            }
        }

        /// <summary>The steamer's first draw on a seed.</summary>
        private Struck Schedule(long seedValue)
        {
            return new Struck(_sinking, _structure, seedValue);
        }

        /// <summary>
        /// A hit given by hand on the steamer's side from one x to another along her, a depth
        /// under her waterline at both ends — or depthEnd at its forward end — 50 mm wide,
        /// biting inboard.
        /// </summary>
        private static IcebergHit Hit(
            int side, double from, double to, double depth, double bite, double depthEnd = double.NaN)
        {
            IcebergHit hit = new IcebergHit();
            hit.Side = side;
            hit.StartX = from;
            hit.Length = to - from;
            hit.DepthStart = depth;
            hit.DepthEnd = double.IsNaN(depthEnd) ? depth : depthEnd;
            hit.Width = 0.05;
            hit.Bite = bite;
            return hit;
        }

        private HitDamage Mapped(IcebergHit hit)
        {
            return HitMapper.Map(hit, _structure, _sinking.Hit!, SeedStreams.Derive(1, "sink"));
        }

        /// <summary>The cells a damage's gash opens, in her cells' order.</summary>
        private static List<string> Opened(HitDamage damage)
        {
            List<string> cells = new List<string>();
            foreach (ShipOpening opening in damage.Openings)
            {
                cells.Add(opening.Joins[0]);
            }

            return cells;
        }

        /// <summary>Everything the hit and its damage hold — a first draw's — as one line.</summary>
        private static string Told(Struck schedule)
        {
            return Told(schedule.Hit, schedule.Damage, schedule.HitTick);
        }

        private static string Told(IcebergHit hit, HitDamage damage, int hitTick)
        {
            List<string> told = new List<string>
            {
                hitTick.ToString(CultureInfo.InvariantCulture),
                Text(hit.Moment),
                hit.Side.ToString(CultureInfo.InvariantCulture),
                Text(hit.StartX),
                Text(hit.Length),
                Text(hit.DepthStart),
                Text(hit.DepthEnd),
                Text(hit.Width),
                Text(hit.Bite),
                Text(damage.FromX),
                Text(damage.ToX),
            };
            foreach (Vec3 point in damage.Trace)
            {
                told.Add(Text(point.X) + "," + Text(point.Y) + "," + Text(point.Z));
            }

            told.Add("[" + string.Join(",", damage.Weakened) + "]");
            told.Add("[" + string.Join(",", damage.Jammed) + "]");
            told.Add("[" + string.Join(",", damage.LeftOpen) + "]");
            foreach (ShipOpening opening in damage.Openings)
            {
                told.Add(
                    opening.Name + " " + Text(opening.Centre.X) + "," + Text(opening.Centre.Y) + "," + Text(opening.Centre.Z)
                    + " " + Text(opening.Size.X) + "," + Text(opening.Size.Y) + "," + Text(opening.Size.Z) + " "
                    + Text(opening.Area));
            }

            return string.Join(" ", told);
        }

        private static string Text(double value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        [Test]
        public void AHitIsDrawnAsTheGodotGameDrawsIt()
        {
            HitBands bands = _sinking.Hit!;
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

        /// <summary>Everything a match's schedule holds of its hit and its damage, as one line.</summary>
        private static string Told(SinkSchedule schedule)
        {
            return Told(schedule.Hit()!, schedule.Damage()!, schedule.HitTick());
        }

        [Test]
        public void TheTranscriptTellsTheHitFirst()
        {
            SinkSchedule schedule = TestData.Config(8, _sinking, Seed, _layout).Schedule();
            MatchTranscript told = new MatchTranscript();
            told.Add(new List<SimEvent> { SimEvent.SeatOut(Ticks.Rate, 3, 8, PlayerState.Cause.Cold, -1) });
            told.Hit(schedule);
            string[] lines = told.Text().Split('\n');
            string expected = "hit " + MatchTranscript.Clock(schedule.HitTick()) + " · " + schedule.Hit()!.SideName()
                + " · x ";
            Assert.That(lines[0], Does.StartWith(expected), "the hit first, whenever it is told");
            Assert.That(lines[0], Does.EndWith(SimText.Fixed(schedule.Damage()!.Area(), 3) + " m²"));
            MustSink.Choice choice = schedule.Choice()!;
            Assert.That(
                lines[1],
                Does.StartWith("must " + choice.Thrown + " thrown · " + choice.Bakes + " bakes · "),
                "then the rule");
            Assert.That(lines[2], Does.StartWith("00:01.0 seat 3 out"));
            MatchTranscript unstruck = new MatchTranscript();
            unstruck.Hit(
                new SinkSchedule(
                    _sinking, _layout.Freeboard, SeedStreams.Derive(1, "sink"), null, null, null, TestData.Root));
            Assert.That(unstruck.Text(), Is.EqualTo("\n"), "a match without a hit tells none");
        }
    }
}
