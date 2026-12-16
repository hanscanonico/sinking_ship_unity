using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// A match's wounds (the Rust game's ADR 0146, its tests/bake/wounds.rs): drawn from their
    /// scenario's realistic causes, mapped as one damage, drawn again alike by a client; a
    /// sinking too quick drawn again; a swell only with its chance; her match as long as her
    /// sinking's root within its bounds; and every scenario's causes sound.
    /// </summary>
    public class WoundsTests
    {
        private static readonly string[] Ships = { "barque", "ferry", "freighter", "steamer", "titanic", "trawler", "tug" };

        private static HitBands Bands() => TestData.Scenario("steamer_open_sea").Hit!;

        /// <summary>The steamer's bands with only one of her causes, so many wounds of it a match.</summary>
        private static HitBands Only(string name, double wounds)
        {
            HitBands bands = Bands();
            WoundCause cause = bands.Cause(name)!;
            cause.Weight = 1.0;
            cause.With = new List<string> { name };
            bands.Causes = new List<WoundCause> { cause };
            bands.Wounds = new Vec2(wounds, wounds);
            return bands;
        }

        private static IcebergHit Gash(int side, double from, double to)
        {
            IcebergHit hit = TestData.ExplicitHit(side, from, to, 1.0, 0.05, 1.0);
            hit.Cause = "test";
            return hit;
        }

        private static List<string> Holes(HitDamage damage)
        {
            List<string> holes = new List<string>();
            foreach (ShipOpening hole in damage.Openings)
            {
                holes.Add(hole.Name + " " + System.BitConverter.DoubleToInt64Bits(hole.Area));
            }

            return holes;
        }

        [Test]
        public void BandsWithoutCausesDrawAsOneHitDid()
        {
            ShipStructure structure = TestData.Structure("steamer");
            HitBands lone = Bands();
            lone.Causes.Clear();
            for (long seed = 1; seed < 20; seed++)
            {
                SimRng stream = SeedStreams.Derive(seed, "sink");
                MustSink.Drawn(lone, structure, stream, out IcebergHit hit, out List<IcebergHit> wounds, out HitDamage damage);
                SimRng before = SeedStreams.Derive(seed, "sink");
                IcebergHit was = IcebergHit.Draw(lone, before);
                HitDamage wasDamage = HitMapper.Map(was, structure, lone, before);
                Assert.That(wounds, Is.Empty, "seed " + seed + ": a lone hit has no wounds");
                Assert.That(hit.StartX, Is.EqualTo(was.StartX), "seed " + seed + ": the same hit");
                Assert.That(damage.Area(), Is.EqualTo(wasDamage.Area()), "seed " + seed + ": the same damage");
                Assert.That(stream.Randi(), Is.EqualTo(before.Randi()), "seed " + seed + ": the stream left alike");
            }
        }

        [Test]
        public void WoundsArePureInTheSeedAndWithinTheirCount()
        {
            HitBands bands = Bands();
            bool several = false;
            for (long seed = 1; seed < 60; seed++)
            {
                List<IcebergHit> first = IcebergHit.DrawWounds(bands, SeedStreams.Derive(seed, "sink"));
                List<IcebergHit> again = IcebergHit.DrawWounds(bands, SeedStreams.Derive(seed, "sink"));
                Assert.That(Told(again), Is.EqualTo(Told(first)), "seed " + seed + ": drawn alike twice");
                Assert.That(first, Is.Not.Empty);
                Assert.That(first[0].Breach, Is.True, "seed " + seed + ": the first wound holes her");
                int causes = 0;
                foreach (IcebergHit hit in first)
                {
                    Assert.That(hit.Moment, Is.EqualTo(first[0].Moment), "seed " + seed + ": struck at one moment");
                    Assert.That(hit.Told, Is.Not.Empty, "seed " + seed + ": told");
                    causes += hit.Side == first[0].Side || !hit.Breach ? 1 : 0;
                }

                several = several || causes > 1;
                Assert.That(first.Count, Is.LessThanOrEqualTo(2 * (int)bands.Wounds.Y), "seed " + seed + ": within the count");
            }

            Assert.That(several, Is.True, "some match has several wounds");
        }

        private static List<string> Told(List<IcebergHit> hits)
        {
            List<string> told = new List<string>();
            foreach (IcebergHit hit in hits)
            {
                told.Add(hit.Cause + " " + System.BitConverter.DoubleToInt64Bits(hit.StartX) + " " + System.BitConverter.DoubleToInt64Bits(hit.Width));
            }

            return told;
        }

        [Test]
        public void AMirroredCauseHolesBothHerSidesAlike()
        {
            List<IcebergHit> hits = IcebergHit.DrawWounds(Only("bow_crush", 1.0), SeedStreams.Derive(5, "sink"));
            Assert.That(hits.Count, Is.EqualTo(2), "one wound, two sides");
            Assert.That(hits[0].Side, Is.EqualTo(-hits[1].Side), "port and starboard");
            Assert.That(hits[0].StartX, Is.EqualTo(hits[1].StartX), "the same crush");
        }

        [Test]
        public void EachWoundsHolesKeepNamesOfTheirOwn()
        {
            ShipStructure structure = TestData.Structure("steamer");
            List<IcebergHit> hits = new List<IcebergHit> { Gash(1, 0.0, 6.0), Gash(1, 2.0, 8.0), Gash(-1, 0.0, 6.0) };
            HitDamage damage = HitMapper.MapWounds(hits, structure, Bands(), null);
            HashSet<string> names = new HashSet<string>();
            bool second = false;
            bool first = false;
            foreach (ShipOpening hole in damage.Openings)
            {
                Assert.That(names.Add(hole.Name), Is.True, "no two holes share a name: " + hole.Name);
                second = second || hole.Name.StartsWith("gash1_", System.StringComparison.Ordinal);
                first = first || hole.Name.StartsWith("gash_", System.StringComparison.Ordinal);
            }

            Assert.That(second, Is.True, "the second wound's");
            Assert.That(first, Is.True, "the first wound's as before");
        }

        [Test]
        public void AFireWeakensTheWallNearestItAndHolesNothing()
        {
            ShipStructure structure = TestData.Structure("steamer");
            IcebergHit fire = Gash(1, 1.0, 2.0);
            fire.Breach = false;
            List<IcebergHit> hits = new List<IcebergHit> { Gash(1, -15.0, -14.0), fire };
            HitDamage damage = HitMapper.MapWounds(hits, structure, Bands(), null);
            HitDamage alone = HitMapper.MapWounds(new List<IcebergHit> { hits[0] }, structure, Bands(), null);
            Assert.That(damage.Openings.Count, Is.EqualTo(alone.Openings.Count), "no hole of its own");
            ShipWall? nearest = null;
            foreach (ShipWall wall in structure.Walls)
            {
                if (wall.Axis == ShipWall.WallAxis.Across && (nearest == null || System.Math.Abs(wall.At - 1.0) < System.Math.Abs(nearest.At - 1.0)))
                {
                    nearest = wall;
                }
            }

            Assert.That(damage.Weakened, Does.Contain(nearest!.Name), nearest.Name + " weakened");
            Assert.That(alone.Weakened, Does.Not.Contain(nearest.Name), "by the fire alone");
        }

        [Test]
        public void CompartmentsCountTheSpansBetweenHerWallsHoled()
        {
            ShipStructure structure = TestData.Structure("steamer");
            HitDamage damage = HitMapper.MapWounds(new List<IcebergHit> { Gash(1, -18.0, 15.0) }, structure, Bands(), null);
            HitDamage one = HitMapper.MapWounds(new List<IcebergHit> { Gash(1, 6.0, 7.0) }, structure, Bands(), null);
            Assert.That(damage.Compartments(structure.Walls), Is.GreaterThan(1), "a long gash holes several");
            Assert.That(one.Compartments(structure.Walls), Is.EqualTo(1), "a short one, one");
        }

        [Test]
        public void AClientDrawsTheHostsWoundsAgain()
        {
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            SeaPhysics sea = TestData.Sea();
            int several = 0;
            for (long seed = 1; seed < 8; seed++)
            {
                MustSink.Choice host = MustSink.Choose(structure, scenario, SeedStreams.Derive(seed, "sink"), sea);
                MustSink.Choice? client = MustSink.Replay(structure, scenario, SeedStreams.Derive(seed, "sink"), host.Timeline!);
                Assert.That(client, Is.Not.Null, "seed " + seed + ": drawn again");
                Assert.That(client!.Wounds.Count, Is.EqualTo(host.Wounds.Count), "seed " + seed + ": as many wounds");
                Assert.That(Holes(client.Damage!), Is.EqualTo(Holes(host.Damage!)), "seed " + seed + ": the host's holes");
                Assert.That(client.Damage!.Weakened, Is.EqualTo(host.Damage!.Weakened), "seed " + seed + ": the host's walls");
                several += host.Wounds.Count > 1 ? 1 : 0;
            }

            Assert.That(several, Is.GreaterThan(0), "some with several wounds");
        }

        /// <summary>A client whose stream draws other wounds is refused the host's timeline: each later wound's start and width are in its origin.</summary>
        [Test]
        public void AClientDrawingOtherWoundsIsRefused()
        {
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            SeaPhysics sea = TestData.Sea();
            for (long seed = 1; seed < 20; seed++)
            {
                MustSink.Choice host = MustSink.Choose(structure, scenario, SeedStreams.Derive(seed, "sink"), sea);
                if (host.Wounds.Count < 2 || host.Sure || host.Rung > 0)
                {
                    continue;
                }

                long[] origin = (long[])host.Timeline!.Origin.Clone();
                SinkTimeline timeline = host.Timeline;
                timeline.Origin[timeline.Origin.Length - 1] ^= 1;
                Assert.That(MustSink.Replay(structure, scenario, SeedStreams.Derive(seed, "sink"), timeline), Is.Null, "seed " + seed);
                timeline.Origin = origin;
                return;
            }

            Assert.Fail("no seed drew several wounds");
        }

        [Test]
        public void ASinkingTooFastIsDrawnAgain()
        {
            ShipStructure structure = TestData.Structure("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            scenario.SinksAfter = 1500.0;
            SeaPhysics sea = TestData.Sea();
            for (long seed = 1; seed < 6; seed++)
            {
                MustSink.Choice choice = MustSink.Choose(structure, scenario, SeedStreams.Derive(seed, "sink"), sea);
                SinkTimeline timeline = choice.Timeline!;
                Assert.That(
                    choice.Sure || timeline.End != SinkTimeline.TimelineEnd.Gone || timeline.GoneAt >= 1500.0,
                    Is.True,
                    "seed " + seed + ": gone at " + timeline.GoneAt + " s");
            }
        }

        [Test]
        public void ASwellComesOnlyWithItsChance()
        {
            SinkScenario scenario = new SinkScenario();
            scenario.WaveHeight = new Vec2(0.5, 2.0);
            SimRng always = SeedStreams.Derive(3, "sink");
            SimRng before = SeedStreams.Derive(3, "sink");
            Assert.That(scenario.DrawWaveHeight(always), Is.EqualTo(before.RandfRange(0.5, 2.0)), "a chance of 1 draws as before");
            scenario.SwellChance = 0.0;
            for (long seed = 1; seed < 20; seed++)
            {
                Assert.That(scenario.DrawWaveHeight(SeedStreams.Derive(seed, "sink")), Is.EqualTo(0.0), "calm");
            }

            scenario.SwellChance = 0.5;
            int swells = 0;
            for (long seed = 1; seed < 200; seed++)
            {
                swells += scenario.DrawWaveHeight(SeedStreams.Derive(seed, "sink")) > 0.0 ? 1 : 0;
            }

            Assert.That(swells, Is.InRange(60, 140), "about half of 199");
        }

        [Test]
        public void HerMatchLastsAsHerSinkingsRootWithinItsBounds()
        {
            SinkPacing pacing = new SinkPacing();
            pacing.Length = 900.0;
            pacing.LengthLeast = 0.5;
            pacing.LengthMost = 1.5;
            Assert.That(pacing.LengthOf(Gone(3600.0), 0.0), Is.EqualTo(900.0), "no typical: every one alike");
            Assert.That(pacing.LengthOf(Gone(2700.0), 2700.0), Is.EqualTo(900.0), "typical: the length");
            Assert.That(pacing.LengthOf(Gone(675.0), 2700.0), Is.EqualTo(450.0), "a quarter: half");
            Assert.That(pacing.LengthOf(Gone(60.0), 2700.0), Is.EqualTo(450.0), "held at the least");
            Assert.That(pacing.LengthOf(Gone(60000.0), 2700.0), Is.EqualTo(1350.0), "held at the most");
            Assert.That(pacing.LengthOf(new[] { -1.0, -1.0 }, 2700.0), Is.EqualTo(900.0), "never gone: the length");
        }

        private static double[] Gone(double seconds) => new[] { seconds * 0.5, seconds };

        /// <summary>The shared pacing bounds a match's length, which the reference's never did.</summary>
        [Test]
        public void TheGamesPacingBoundsHerLength()
        {
            SinkPacing pacing = SinkPacing.LoadDefault(TestData.Root);
            Assert.That(pacing.LengthLeast, Is.EqualTo(0.5));
            Assert.That(pacing.LengthMost, Is.EqualTo(1.5));
            SinkPacing reference = SinkPacing.LoadDefault(TestData.ReferenceRoot);
            Assert.That(reference.LengthLeast, Is.EqualTo(1.0), "the reference's, read without the fields");
            Assert.That(reference.LengthMost, Is.EqualTo(1.0));
        }

        [Test]
        public void EveryScenariosCausesAreSound()
        {
            int causes = 0;
            foreach (string ship in Ships)
            {
                foreach (string setting in new[] { "_open_sea", "_coast" })
                {
                    if (!System.IO.File.Exists(System.IO.Path.Combine(TestData.Root, "sinking", ship + setting + ".json")))
                    {
                        continue;
                    }

                    SinkScenario scenario = TestData.Scenario(ship + setting);
                    HitBands bands = scenario.Hit!;
                    Assert.That(bands.Causes, Is.Not.Empty, ship + setting + ": wounds drawn from causes");
                    Assert.That(scenario.Problems(), Is.Empty, ship + setting);
                    foreach (WoundCause cause in bands.Causes)
                    {
                        Assert.That(cause.Told, Is.Not.Empty, ship + setting + ": " + cause.Name + " told");
                        causes += 1;
                    }
                }
            }

            Assert.That(causes, Is.GreaterThan(20), "the fleet's causes");
        }

        [Test]
        public void TheReferencesScenariosDrawOneHit()
        {
            foreach (string ship in Ships)
            {
                SinkScenario scenario = TestData.ReferenceScenario(ship + "_open_sea");
                Assert.That(scenario.Hit!.Causes, Is.Empty, ship);
                Assert.That(scenario.SwellChance, Is.EqualTo(1.0), ship + ": no chance drawn");
                Assert.That(scenario.SinksAfter, Is.EqualTo(0.0), ship);
                Assert.That(scenario.SinksTypically, Is.EqualTo(0.0), ship);
            }
        }

        [Test]
        public void ABadCauseIsTold()
        {
            HitBands bands = Bands();
            bands.Causes[0].With.Add("no_such_cause");
            bands.Causes[1].Breach = false;
            bands.Causes[1].Weight = 1.0;
            bands.Wounds = new Vec2(0.0, 2.0);
            List<string> problems = bands.Problems();
            Assert.That(problems, Has.Some.Contains("no cause no_such_cause"));
            Assert.That(problems, Has.Some.Contains("0 when it holes nothing"));
            Assert.That(problems, Has.Some.Contains("wounds must run up from 1"));
        }
    }
}
