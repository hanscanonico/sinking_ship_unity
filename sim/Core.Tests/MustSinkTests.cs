using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_must_sink.gd. Every match's hit sinks her
    /// (§5b.1, Q18): the must-sink rule draws, quick-checks, bakes, draws again within its
    /// bounds and falls back on heavier hits and her sure hit — bakes alone, no match played
    /// (§5b.4). Explicit hits bypass it. On the steamer as the sim loads her.
    /// </summary>
    public class MustSinkTests
    {
        /// <summary>The match hits the gate bakes.</summary>
        private const int Seeds = 40;

        /// <summary>
        /// The raw census's seeds the quick check is held to: each hit it throws out is baked
        /// to show she floats on it.
        /// </summary>
        private const int RawSeeds = 60;

        /// <summary>
        /// A seed whose first draw the quick check throws out: with one throw allowed the rule
        /// goes straight to the fallback — a rung it takes, or with no rung the sure hit.
        /// </summary>
        private const long SureSeed = 39;

        /// <summary>
        /// Raw seeds whose first draw the quick check keeps for the list toward its gash she
        /// takes on the way alone: level at the end of the spread, with deck to spare.
        /// </summary>
        private static readonly long[] ListingSeeds = { 193, 218, 277 };

        private ShipStructure _structure = null!;
        private SinkScenario _scenario = null!;
        private SeaPhysics _sea = null!;
        private LevelHull _hull = null!;
        private MustSink.Choice? _fallen;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("steamer");
            _scenario = TestData.ReferenceScenario("steamer_open_sea");
            _sea = TestData.Sea();
            _hull = new LevelHull(_structure.Sections);
        }

        [Test]
        public void EveryMatchHitFoundersWithinTheCap()
        {
            List<string> afloat = new List<string>();
            for (int index = 0; index < Seeds; index++)
            {
                SinkTimeline timeline = TestData.MatchHit(index + 1).Timeline!;
                if (!timeline.IsGone() || timeline.GoneAt > _scenario.BakeCap)
                {
                    afloat.Add("seed " + (index + 1) + ": " + timeline.End);
                }
            }

            Assert.That(afloat, Is.Empty, "every match hit of " + Seeds + " sinks her");
        }

        [Test]
        public void QuickCheckThrowsOutAHitSheFloatsOn()
        {
            HitDamage damage = HitMapper.MapExplicit(Light(), _structure, _scenario.Hit!);
            Assert.That(damage.Openings, Is.Not.Empty, "the light hit holes her");
            Assert.That(Founders(damage), Is.False, "thrown out at once");
            Assert.That(
                TestData.Bake(Light()).End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "and she floats on it");
        }

        [Test]
        public void QuickCheckKeepsAHitSheListsTowardUntilSheFounders()
        {
            // Raw draws whose gash floods her starboard after and engine bilges alone: the rest
            // waits on its leaks while she lies listed toward the gash, her deck short of its
            // spare. At the end of the spread she floats level with deck to spare; the quick check
            // keeps them all the same. Since her stokehold (#74) the bake leaves every such draw of
            // the first 1200 afloat — these three listed toward the gash 8–17° at most, measured —
            // as it does the old wing-of-the-hold draws: the bake, not the quick check, finds she
            // floats.
            foreach (long seedValue in ListingSeeds)
            {
                SimRng stream = SeedStreams.Derive(seedValue, "sink");
                IcebergHit hit = IcebergHit.Draw(_scenario.Hit!, stream);
                HitDamage damage = HitMapper.Map(hit, _structure, _scenario.Hit!, stream);
                Assert.That(Founders(damage), Is.True, "seed " + seedValue + ": kept");
            }
        }

        [Test]
        public void QuickCheckNeverThrowsOutAHitTheBakeSinks()
        {
            int thrown = 0;
            List<string> sunk = new List<string>();
            for (int seedValue = 1; seedValue < RawSeeds + 1; seedValue++)
            {
                SimRng stream = SeedStreams.Derive(seedValue, "sink");
                IcebergHit hit = IcebergHit.Draw(_scenario.Hit!, stream);
                HitDamage damage = HitMapper.Map(hit, _structure, _scenario.Hit!, stream);
                if (Founders(damage))
                {
                    continue;
                }

                thrown += 1;
                SinkStepper stepper = new SinkStepper(_structure, damage, _sea);
                if (SinkTimeline.Bake(stepper, _sea, _scenario.BakeCap).IsGone())
                {
                    sunk.Add("seed " + seedValue);
                }
            }

            Assert.That(thrown, Is.GreaterThan(0), "the quick check throws hits out");
            Assert.That(sunk, Is.Empty, "and never one the bake sinks");

            // A level ship sinks on almost no raw draw, so the census alone would pass a quick
            // check that threw out every hit: hits the bake is known to sink must pass it too.
            // Her sure hit and the fixtures' fast, show and late.
            KeyValuePair<string, IcebergHit>[] sinking =
            {
                new KeyValuePair<string, IcebergHit>("her sure hit", _structure.SureHit!),
                new KeyValuePair<string, IcebergHit>("fast", TestData.Hit("fast")),
                new KeyValuePair<string, IcebergHit>("show", TestData.Hit("show")),
                new KeyValuePair<string, IcebergHit>("late", TestData.Hit("late")),
            };
            foreach (KeyValuePair<string, IcebergHit> named in sinking)
            {
                IcebergHit hit = named.Value;
                Assert.That(TestData.Bake(hit).IsGone(), Is.True, named.Key + ": the bake sinks her");
                HitDamage damage = HitMapper.MapExplicit(hit, _structure, _scenario.Hit!);
                Assert.That(Founders(damage), Is.True, named.Key + ": and the quick check keeps it");
            }
        }

        [Test]
        public void RedrawsStayWithinTheirBound()
        {
            int most = _scenario.Bakes + 2;
            List<string> strays = new List<string>();
            for (int index = 0; index < Seeds; index++)
            {
                MustSink.Choice choice = TestData.MatchHit(index + 1);
                if (choice.Thrown > _scenario.QuickRedraws || choice.Bakes > most)
                {
                    strays.Add("seed " + (index + 1) + ": " + choice.Thrown + " thrown, " + choice.Bakes + " bakes");
                }

                if (choice.Rung > _scenario.Rungs)
                {
                    strays.Add("seed " + (index + 1) + ": rung " + choice.Rung);
                }
            }

            Assert.That(strays, Is.Empty, "at most 8 thrown out and five bakes in all");
        }

        [Test]
        public void FallbackMakesTheLastHitHeavierUntilSheFounders()
        {
            // The match hits that took a rung, and a seed made to take one: a quick check that
            // keeps every hit the bake may sink leaves the fallback few to take.
            List<MustSink.Choice> chosen = MatchHits();
            List<long> seeds = SeedsTo(Seeds);
            chosen.Add(FallenBack());
            seeds.Add(SureSeed);
            int found = 0;
            for (int index = 0; index < chosen.Count; index++)
            {
                MustSink.Choice choice = chosen[index];
                if (choice.Rung == 0)
                {
                    continue;
                }

                found += 1;

                // Its last draw, as drawn, then heavier rung by rung: twice the width each, its
                // reach one cell further, and only the rung it took passes the quick check.
                SimRng stream = SeedStreams.Derive(seeds[index], "sink");
                IcebergHit? drawn = null;
                for (int draw = 0; draw < choice.Draws; draw++)
                {
                    drawn = IcebergHit.Draw(_scenario.Hit!, stream);
                    HitMapper.Map(drawn, _structure, _scenario.Hit!, stream);
                }

                IcebergHit heavier = drawn!;
                for (int rung = 1; rung < choice.Rung + 1; rung++)
                {
                    IcebergHit next = MustSink.Heavier(heavier, _structure, rung);
                    Assert.That(next.Width, Is.EqualTo(heavier.Width * 2.0).Within(1e-12), "twice as wide");
                    Assert.That(next.Length, Is.GreaterThan(heavier.Length), "and longer");
                    heavier = next;
                    heavier.Jammed = choice.Damage!.Jammed;
                    heavier.LeftOpen = choice.Damage.LeftOpen;
                    HitDamage damage = HitMapper.MapExplicit(heavier, _structure, _scenario.Hit!);
                    Assert.That(
                        Founders(damage), Is.EqualTo(rung == choice.Rung), "seed " + seeds[index] + " rung " + rung);
                }

                Assert.That(choice.Hit!.Width, Is.EqualTo(heavier.Width).Within(1e-12), "the rung it took is baked");
                if (found >= 3)
                {
                    break;
                }
            }

            Assert.That(found, Is.GreaterThan(0), "some match leans on the fallback");
        }

        [Test]
        public void SureHitSinksHer()
        {
            IcebergHit sure = _structure.SureHit!;
            Assert.That(sure.Jammed.Count == 0 && sure.LeftOpen.Count == 0, Is.True, "every door and port shut");
            SinkTimeline timeline = TestData.Bake(sure);
            Assert.That(timeline.IsGone(), Is.True, "she founders on her sure hit");
            Assert.That(timeline.GoneAt, Is.LessThanOrEqualTo(_scenario.BakeCap), "within the cap");
        }

        [Test]
        public void ExplicitHitsBypassTheRule()
        {
            SinkScenario given = TestData.ReferenceScenario("steamer_open_sea");
            given.ExplicitHit = Light();
            ShipLayout layout = TestData.Layout("steamer");
            SinkSchedule schedule = new SinkSchedule(
                given, layout.Freeboard, SeedStreams.Derive(1, "sink"), _structure, null, null, TestData.Root);
            Assert.That(schedule.Hit(), Is.SameAs(given.ExplicitHit), "struck as given");
            Assert.That(schedule.Choice()!.Thrown, Is.EqualTo(0), "nothing drawn");
            Assert.That(schedule.Choice()!.Bakes, Is.EqualTo(1), "baked once");
            Assert.That(schedule.Timeline()!.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "and she stays afloat");
            Assert.That(schedule.GoneTick(), Is.EqualTo(-1), "never gone");
        }

        [Test]
        public void AClientCountsAnExplicitHitsBakeAsTheHostDid()
        {
            SinkScenario given = TestData.ReferenceScenario("steamer_open_sea");
            given.ExplicitHit = Light();
            MustSink.Choice host = MustSink.Choose(_structure, given, SeedStreams.Derive(1, "sink"), _sea);
            SimRng stream = SeedStreams.Derive(1, "sink");
            MustSink.Choice client = MustSink.Replay(_structure, given, stream, host.Timeline!)!;
            Assert.That(client.Hit, Is.SameAs(given.ExplicitHit), "struck as given");
            Assert.That(
                new[] { client.Draws, client.Thrown, client.Bakes },
                Is.EqualTo(new[] { host.Draws, host.Thrown, host.Bakes }),
                "baked once, as the host's origin says");
        }

        [Test]
        public void TheChoiceIsPureInShipScenarioAndSeed()
        {
            foreach (long seedValue in new long[] { 3, 1701 })
            {
                List<string> told = new List<string>();
                for (int round = 0; round < 2; round++)
                {
                    // Whatever else drew first, the sinking stream is its own.
                    SimRng other = SeedStreams.Derive(seedValue, "match");
                    other.Randf();
                    SimRng stream = SeedStreams.Derive(seedValue, "sink");
                    MustSink.Choice choice = MustSink.Choose(_structure, _scenario, stream, _sea);
                    told.Add(
                        Text(choice.Hit!.StartX) + " " + Text(choice.Hit.Length) + " " + Text(choice.Hit.Width) + " "
                        + choice.Timeline!.Digest() + " " + choice.Thrown + " " + choice.Bakes + " " + choice.Rung);
                }

                Assert.That(told[0], Is.EqualTo(told[1]), "seed " + seedValue + " chooses alike twice");
            }
        }

        [Test]
        public void AClientDrawsTheHostsHitAgainFromItsOrigin()
        {
            // The match hits as drawn, then a rule left a fallback's rung, then one left no draw
            // but the sure hit: each drawn again from its timeline's origin alone, never baked.
            List<MustSink.Choice> chosen = MatchHits();
            List<long> seeds = SeedsTo(Seeds);
            List<SinkScenario> scenarios = new List<SinkScenario>();
            for (int index = 0; index < Seeds; index++)
            {
                scenarios.Add(_scenario);
            }

            SinkScenario bare = OneThrow();
            bare.Rungs = 0;
            MustSink.Choice sure = MustSink.Choose(_structure, bare, SeedStreams.Derive(SureSeed, "sink"), _sea);
            Assert.That(sure.Sure, Is.True, "seed " + SureSeed + ": the sure hit, with no rung to take");
            chosen.Add(FallenBack());
            chosen.Add(sure);
            seeds.Add(SureSeed);
            seeds.Add(SureSeed);
            scenarios.Add(OneThrow());
            scenarios.Add(bare);
            int rungs = 0;
            for (int index = 0; index < chosen.Count; index++)
            {
                MustSink.Choice host = chosen[index];
                SimRng stream = SeedStreams.Derive(seeds[index], "sink");
                MustSink.Choice? client = MustSink.Replay(_structure, scenarios[index], stream, host.Timeline!);
                Assert.That(client, Is.Not.Null, "seed " + seeds[index] + ": drawn again");
                if (client == null)
                {
                    continue;
                }

                Assert.That(client.Received, Is.True, "received, not baked");
                Assert.That(client.Timeline, Is.SameAs(host.Timeline), "playing the host's timeline");
                Assert.That(Struck(client), Is.EqualTo(Struck(host)), "seed " + seeds[index] + ": the host's hit");
                if (host.Rung > 0)
                {
                    rungs += 1;
                }
            }

            Assert.That(rungs, Is.GreaterThan(0), "a fallback's rung among them");

            // A timeline whose origin names a hit this end does not draw is refused.
            SinkTimeline forged = SinkTimeline.FromBytes(chosen[0].Timeline!.ToBytes())!;
            forged.Origin[(int)MustSink.Origin.Draws] += 1;
            SimRng again = SeedStreams.Derive(seeds[0], "sink");
            Assert.That(MustSink.Replay(_structure, _scenario, again, forged), Is.Null, "another hit: refused");
        }

        [Test]
        public void ACoastMatchHitBringsHerToRestOnTheBottom()
        {
            // In a coast's shallow water (SH32) a match's hit sinks her onto the bottom: gone
            // there, or aground with part of her dry — a wreck the match plays on (Q21).
            SinkScenario scenario = TestData.ReferenceScenario("steamer_coast");
            int aground = 0;
            for (int seedValue = 1; seedValue < 6; seedValue++)
            {
                SimRng stream = SeedStreams.Derive(seedValue, "sink");
                MustSink.Choice choice = MustSink.Choose(_structure, scenario, stream, TestData.Sea());
                SinkTimeline timeline = choice.Timeline!;
                Assert.That(MustSink.Played(timeline.End), Is.True, "seed " + seedValue + ": played");
                bool touched = false;
                foreach (SinkTimeline.Event happened in timeline.Events)
                {
                    touched = touched || happened.Kind == SinkTimeline.EventKind.Grounded;
                }

                Assert.That(touched, Is.True, "seed " + seedValue + ": on the bottom");
                if (timeline.End == SinkTimeline.TimelineEnd.Aground)
                {
                    aground += 1;
                }
            }

            Assert.That(aground, Is.GreaterThan(0), "some of her rest with part of her dry");
        }

        [Test]
        public void AMatchHitSinksHerWithinItsBound()
        {
            // The paced clock fits a sinking into a match within its limits (Q20), so a match
            // draws again a hit she is still afloat on at sinks_within — seeds whose first hits
            // leave her settling an hour and three-quarters and more (29 and 47 since #148's
            // spaces moved her flooding) — and every hit stays the physics'.
            double bound = _scenario.SinksWithin;
            Assert.That(bound, Is.EqualTo(5400.0), "an hour and a half");
            foreach (long seedValue in new long[] { 29, 47 })
            {
                SimRng stream = SeedStreams.Derive(seedValue, "sink");
                MustSink.Choice choice = MustSink.Choose(_structure, _scenario, stream, _sea);
                Assert.That(
                    choice.Timeline!.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), "seed " + seedValue + ": gone");
                Assert.That(choice.Timeline.GoneAt, Is.LessThanOrEqualTo(bound), "seed " + seedValue + ": within the bound");
                Assert.That(choice.Bakes, Is.GreaterThan(1), "seed " + seedValue + ": a slow hit drawn again");
            }
        }

        [Test]
        public void TheBoundHoldsDrawnHitsAlone()
        {
            // An explicit hit is baked as given, to the bake's cap; and where no drawn hit can
            // sink her within the bound, her sure hit is baked to the cap too.
            SinkScenario scenario = TestData.ReferenceScenario("steamer_open_sea");
            scenario.SinksWithin = 60.0;
            SimRng stream = SeedStreams.Derive(1, "sink");
            MustSink.Choice drawn = MustSink.Choose(_structure, scenario, stream, _sea);
            Assert.That(drawn.Sure, Is.True, "no drawn hit sinks her in a minute");
            Assert.That(
                drawn.Timeline!.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), "her sure hit does, given the cap");
            scenario.ExplicitHit = TestData.Hit("fast");
            MustSink.Choice given = MustSink.Given(_structure, scenario, _sea);
            Assert.That(given.Timeline!.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), "the fast hit, as given");
            Assert.That(given.Timeline.GoneAt, Is.GreaterThan(60.0), "past the bound");
        }

        private bool Founders(HitDamage damage)
        {
            double failing = _scenario.QuickFailing;
            return MustSink.Founders(_structure, damage, _hull, _sea, _scenario.SpareDeck, failing);
        }

        [Test]
        public void AHullAfloatUpsideDownAtTheCapIsDrawnAgain()
        {
            // Upside down on air still leaking she is not gone (§5b.1): the bake follows her on
            // to the cap rather than calling her afloat, and a match draws such a hit again.
            WreckHull wreck = WreckHull.Load("sewol");
            SeaPhysics sea = TestData.Sea();
            SinkBake bake = new SinkBake(new SinkStepper(wreck.Structure(), new HitDamage(), sea), sea, 1800.0);
            SinkTimeline timeline = bake.Timeline();
            Assert.That(timeline.Rotations[((timeline.Count() - 1) * 9) + 4], Is.LessThan(0.0), "upside down at the cap");
            Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Capped), "followed to the cap");
            Assert.That(MustSink.Played(timeline.End), Is.False, "drawn again");
            Assert.That(MustSink.Played(SinkTimeline.TimelineEnd.Afloat), Is.False, "as afloat upright is");
            Assert.That(MustSink.Played(SinkTimeline.TimelineEnd.Gone), Is.True, "gone, she is played");
            Assert.That(MustSink.Played(SinkTimeline.TimelineEnd.Aground), Is.True, "and aground on a coast (Q21)");
        }

        /// <summary>The steamer's scenario with one throw allowed.</summary>
        private static SinkScenario OneThrow()
        {
            SinkScenario scenario = TestData.ReferenceScenario("steamer_open_sea");
            scenario.QuickRedraws = 1;
            return scenario;
        }

        /// <summary>
        /// SureSeed's choice with one throw allowed: its first draw thrown out, a rung of the
        /// fallback taken.
        /// </summary>
        private MustSink.Choice FallenBack()
        {
            if (_fallen == null)
            {
                SimRng stream = SeedStreams.Derive(SureSeed, "sink");
                _fallen = MustSink.Choose(_structure, OneThrow(), stream, _sea);
            }

            return _fallen;
        }

        /// <summary>A light hit: a short slit into the hold's starboard side void alone.</summary>
        private static IcebergHit Light()
        {
            return TestData.ExplicitHit(1, 6.0, 9.0, 0.5, 0.01, 0.4);
        }

        private static List<MustSink.Choice> MatchHits()
        {
            List<MustSink.Choice> chosen = new List<MustSink.Choice>();
            for (int index = 0; index < Seeds; index++)
            {
                chosen.Add(TestData.MatchHit(index + 1));
            }

            return chosen;
        }

        private static List<long> SeedsTo(int count)
        {
            List<long> seeds = new List<long>();
            for (int seedValue = 1; seedValue < count + 1; seedValue++)
            {
                seeds.Add(seedValue);
            }

            return seeds;
        }

        /// <summary>
        /// A choice's hit and damage as a client compares them: where, how wide, how hard, and
        /// which doors jam and which ports stand open.
        /// </summary>
        private static string Struck(MustSink.Choice choice)
        {
            IcebergHit hit = choice.Hit!;
            return Text(hit.Moment) + " " + hit.Side + " " + Text(hit.StartX) + " " + Text(hit.Length) + " "
                + Text(hit.Width) + " " + Text(choice.Damage!.Area()) + " [" + string.Join(",", choice.Damage.Jammed)
                + "] [" + string.Join(",", choice.Damage.LeftOpen) + "] " + choice.Rung + " " + choice.Sure;
        }

        private static string Text(double value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }
    }
}
