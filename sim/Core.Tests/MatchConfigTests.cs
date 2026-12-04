using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_match_config.gd. MatchConfig: a match from
    /// the rules alone (FromRules) — the fixed-config tools' and the tests' — its problems,
    /// its data hash and its pace. Player choices reach it through MatchChoices
    /// (test_match_choices).
    ///
    /// The Godot game hands out one resource a file, so two matches of the default data play
    /// the very same ship; here a file loaded twice is two ships, so the tests that ask
    /// whether two configs share a ship make both from one MatchRules, loaded once (Rules),
    /// and where a Godot test asks whether a config's ship is a file's resource it is asked
    /// here whether it goes by that name and holds the same numbers (MatchConfig.Describe).
    ///
    /// Left out:
    /// test_the_data_walk_describes_as_it_did_before_640 holds the Godot walk to the text it
    /// wrote before it kept each script's field names, which is that walk's own history — the
    /// sim's walk has one way and its text is its own.
    /// </summary>
    public class MatchConfigTests
    {
        private MatchRules? _rules;

        /// <summary>The default match's data, loaded once, as the Godot game's load keeps it.</summary>
        private MatchRules Rules()
        {
            return _rules ??= TestData.MatchRules();
        }

        [Test]
        public void SeatCountBounds()
        {
            // The bounds are the ship's data: a match outside them cannot start.
            MatchRules narrow = TestData.MatchRules();
            narrow.Ship!.MinSeats = 6;
            narrow.Ship.MaxSeats = 6;
            narrow.Seats = 7;
            Assert.That(
                narrow.Problems(), Is.EqualTo(new List<string> { "match: seats must be within the ship's min_seats…max_seats" }));
            MatchConfig config = MatchConfig.FromRules(narrow, 1);
            Assert.That(
                config.Problems(),
                Is.EqualTo(new List<string> { "ship: 7 seats, where she takes 6 to 6" }),
                "a match outside its ship's bounds cannot start");
            narrow.Ship.MaxSeats = 3;
            Assert.That(
                MatchConfig.FromRules(narrow, 1).Problems().Contains("ship: min_seats must be at least 1 and at most max_seats"),
                Is.True,
                "inverted bounds are refused");
        }

        [Test]
        public void EveryShipHasASpawnForEverySeat()
        {
            // SH30 starts SH21's bounds: each ship states the seats she takes.
            Fleet fleet = TestData.Fleet();
            foreach (string shipName in fleet.Names())
            {
                ShipLayout ship = fleet.Layout(shipName)!;
                Assert.That(ship.MinSeats, Is.GreaterThanOrEqualTo(1), shipName + " takes a seat");
                Assert.That(ship.Spawns.Count, Is.GreaterThanOrEqualTo(ship.MaxSeats), shipName + " has a spawn for every seat");
            }
        }

        [Test]
        public void AShipIsNamedAndStruckInHerOwnSea()
        {
            MatchRules matchRules = Rules();
            Fleet fleet = TestData.Fleet();
            Assert.That(
                fleet.Names(),
                Is.EqualTo(
                    new List<string>
                    {
                        "barque", "ferry", "freighter", "small_titanic", "steamer", "titanic", "trawler", "tug",
                    }),
                "the fleet is Data/ships/");
            Assert.That(Fleet.NameOf(matchRules.Ship!), Is.EqualTo("steamer"), "the steamer stays the default");
            MatchConfig trawler = MatchConfig.FromRules(matchRules, 1701, 0, "trawler");
            Assert.That(Fleet.NameOf(trawler.Ship), Is.EqualTo("trawler"));
            Assert.That(MatchConfig.Describe(trawler.Ship), Is.EqualTo(MatchConfig.Describe(TestData.Layout("trawler"))));
            Assert.That(
                MatchConfig.Describe(trawler.Scenario),
                Is.EqualTo(MatchConfig.Describe(TestData.Scenario("trawler_open_sea"))));
            Assert.That(trawler.Seats, Is.EqualTo(matchRules.Seats), "the rest is the match data's");
            Assert.That(trawler.Problems(), Is.Empty);
            MatchConfig steamer = MatchConfig.FromRules(matchRules, 1701, 0, "steamer");
            MatchConfig standard = MatchConfig.FromRules(matchRules, 1701);
            Assert.That(steamer.Ship, Is.SameAs(standard.Ship), "naming the default is the default");
            Assert.That(steamer.DataHash(), Is.EqualTo(standard.DataHash()), "naming the default is the default");
            Assert.That(trawler.DataHash(), Is.Not.EqualTo(standard.DataHash()));
        }

        [Test]
        public void TheWeakHullPlaysByNameAndIsNeverInTheFleet()
        {
            // SH33: the steamer's test-only weak hull plays as `--ship=steamer_weak`, struck in her
            // own open sea — and the menu, which offers the fleet, never lists her.
            Fleet fleet = TestData.Fleet();
            Assert.That(fleet.Names().Contains("steamer_weak"), Is.False, "the fleet never lists her");
            MatchConfig weak = MatchConfig.FromRules(Rules(), 1701, 0, "steamer_weak", fleet);
            Assert.That(
                MatchConfig.Describe(weak.Ship), Is.EqualTo(MatchConfig.Describe(TestData.FixtureLayout("steamer_weak"))));
            Assert.That(
                MatchConfig.Describe(weak.Scenario),
                Is.EqualTo(MatchConfig.Describe(TestData.Scenario("steamer_open_sea"))),
                "the steamer's sea");
            Assert.That(weak.Problems(), Is.Empty);
            Assert.That(Fleet.NameOf(weak.Ship), Is.EqualTo("steamer_weak"));
            GirderStrength strength = weak.Ship.Structure!.Strength!;
            ShipLayout steamer = TestData.Layout("steamer");
            Assert.That(strength.Hog, Is.LessThan(steamer.Structure!.Strength!.Hog), "her strength divided down");
            Assert.That(strength.Weak.Count, Is.GreaterThan(0), "with the weak spots she breaks at");
            Assert.That(steamer.Structure.Strength.Weak.Count, Is.EqualTo(0), "the steamer has none");
            Assert.That(fleet.Layout("trawler_weak"), Is.Null, "no weak hull of a ship that has none");
        }

        [Test]
        public void ASinkingWithAnIcebergHitNeedsAShipWithAStructure()
        {
            SinkScenario struck = TestData.Scenario("steamer_open_sea");
            MatchConfig steamer = new MatchConfig(TestData.Root, 1, 4, TestData.Rules(), TestData.Layout("steamer"), struck);
            Assert.That(steamer.Problems(), Is.Empty, "her own hit strikes her");
            MatchConfig flat = new MatchConfig(TestData.Root, 1, 2, TestData.Rules(), TestData.Layout("flat_deck"), struck);
            Assert.That(flat.Ship.Structure, Is.Null, "the flat deck has no structure");
            Assert.That(
                flat.Problems(),
                Is.EqualTo(new List<string> { "match: the sinking's iceberg hit needs a ship with a structure" }),
                "a hit with nothing to strike is refused, not struck silently nowhere");
        }

        [Test]
        public void APhysicalSinkingNeedsASeaUnderHer()
        {
            // The physics stands her seabed sea_depth under her waterline (Seabed): left at 0,
            // she would bake aground from her first state.
            SinkScenario struck = TestData.Scenario("steamer_open_sea").Copy();
            Assert.That(struck.Problems(), Is.Empty, "her own sinking has a sea");
            struck.SeaDepth = 0.0;
            Assert.That(struck.Problems(), Is.EqualTo(new List<string> { "sinking: the physics needs a sea deeper than 0" }));
            SinkScenario authored = TestData.Calm();
            Assert.That(authored.SeaDepth, Is.EqualTo(0.0), "an authored sinking has no seabed");
            Assert.That(authored.Problems(), Is.Empty, "and needs none");
        }

        /// <summary>The default match on a seed, on the data's fast clock.</summary>
        private MatchConfig Fast(long seedValue)
        {
            MatchConfig config = MatchConfig.FromRules(Rules(), seedValue);
            config.Scenario = MatchConfig.Quickened(config.Scenario, Rules().FastClock)!;
            return config;
        }

        /// <summary>
        /// The steamer's match on a seed, fast when asked, struck by the fast fixture hit —
        /// past the must-sink rule, one cheap bake — on the clock it was given.
        /// </summary>
        private MatchConfig HitFast(long seedValue, bool fast)
        {
            MatchConfig config = MatchConfig.FromRules(Rules(), seedValue);
            SinkScenario struck = config.Scenario.Copy();
            struck.ExplicitHit = TestData.Hit("fast");
            config.Scenario = fast ? MatchConfig.Quickened(struck, Rules().FastClock)! : struck;
            return config;
        }

        [Test]
        public void FastModeSinksHerSoonerOnTheSameSeed()
        {
            SinkSchedule normal = HitFast(1701, false).Schedule();
            SinkSchedule fast = HitFast(1701, true).Schedule();
            Assert.That(fast.HitTick(), Is.EqualTo(normal.HitTick()), "struck at the same moment");
            int normalEnd = normal.EndTick() - normal.HitTick();
            int fastEnd = fast.EndTick() - fast.HitTick();
            Assert.That(normalEnd, Is.GreaterThan(0));
            Assert.That(fastEnd, Is.LessThan(normalEnd), "her sinking ends sooner");
            Assert.That((double)fastEnd, Is.EqualTo(normalEnd / 2.0).Within(1.0), "on twice the clock, in half the time");
            Assert.That(normal.GoneTick(), Is.Not.EqualTo(-1), "the fast hit sinks her");
            Assert.That(
                (double)(fast.GoneTick() - fast.HitTick()),
                Is.EqualTo((normal.GoneTick() - normal.HitTick()) / 2.0).Within(1.0),
                "and she is gone in half the time");
        }

        [Test]
        public void FastModeChangesTheDataHash()
        {
            MatchConfig normal = MatchConfig.FromRules(Rules(), 1701);
            MatchConfig fast = Fast(1701);
            Assert.That(fast.Scenario.Clock, Is.EqualTo(Rules().FastClock), "on the data's fast clock");
            Assert.That(fast.DataHash(), Is.Not.EqualTo(normal.DataHash()), "a replay refuses the other pace");
            Assert.That(fast.ShareSinking(normal), Is.False, "nor shares a normal match's sinking");
        }

        [Test]
        public void ACopyOfHerScenarioSharesHerSinkingAndAnotherPaceDoesNot()
        {
            MatchConfig played = HitFast(1701, true);
            played.BakeSome(1);
            MatchConfig again = HitFast(1701, true);
            Assert.That(again.Scenario, Is.Not.SameAs(played.Scenario), "each made of the choices is a copy");
            Assert.That(again.ShareSinking(played), Is.True, "the same numbers, the same sinking (D7)");
            Assert.That(again.BakeSteps(), Is.EqualTo(1), "taken as far as it was baked");
            Assert.That(HitFast(1701, false).ShareSinking(played), Is.False, "never at another pace");
        }

        [Test]
        public void AConfigThatTookASinkingBakesTheVerySameOne()
        {
            MatchConfig played = HitFast(1701, true);
            MatchConfig again = HitFast(1701, true);
            Assert.That(again.SameSinking(played), Is.False, "neither has begun its bakes");
            played.BakeSome(1);
            Assert.That(played.SameSinking(played), Is.True, "its own");
            Assert.That(again.SameSinking(played), Is.False, "nor another's before it takes it");
            again.ShareSinking(played);
            Assert.That(again.SameSinking(played), Is.True, "taken: the very bake");
            Assert.That(played.SameSinking(again), Is.True, "either way round");
            MatchConfig other = HitFast(1702, true);
            other.BakeSome(1);
            Assert.That(other.SameSinking(played), Is.False, "another seed's is another");
        }

        [Test]
        public void FastModeLeavesTheLoadedScenarioUntouched()
        {
            SinkScenario loaded = Rules().Sinking!;
            MatchConfig fast = Fast(1701);
            Assert.That(fast.Scenario, Is.Not.SameAs(loaded), "a copy");
            Assert.That(loaded.Clock, Is.EqualTo(1.0), "the shared data keeps its clock");
            Assert.That(fast.Scenario.Hit, Is.SameAs(loaded.Hit), "and the copy its bands");
            Assert.That(MatchConfig.Quickened(loaded, 1.0), Is.SameAs(loaded), "her own clock is no copy");
        }

        [Test]
        public void TheFastClockMustQuickenHer()
        {
            MatchRules slow = Rules().Copy();
            slow.FastClock = 1.0;
            Assert.That(slow.Problems(), Is.EqualTo(new List<string> { "match: fast_clock must be over 1" }));
        }

        /// <summary>A SinkSchedule of a tool's own, as a timer subclasses it (FrameMeter).</summary>
        private sealed class OwnSchedule : SinkSchedule
        {
            public OwnSchedule(
                SinkScenario scenario,
                double freeboard,
                SimRng? sinkStream,
                ShipStructure? structure,
                SeaPhysics? sea,
                MustSink.Choice? chosen,
                string? dataRoot)
                : base(scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot)
            {
            }
        }

        private static SinkSchedule Own(
            SinkScenario scenario,
            double freeboard,
            SimRng? sinkStream,
            ShipStructure? structure,
            SeaPhysics? sea,
            MustSink.Choice? chosen,
            string? dataRoot)
        {
            return new OwnSchedule(scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot);
        }

        [Test]
        public void AScheduleBuiltAsAToolsOwnIsTheMatchsSinking()
        {
            SinkSchedule plain = HitFast(1701, false).Schedule();
            MatchConfig config = HitFast(1701, false);
            SinkSchedule? own = config.ScheduleAs(Own);
            Assert.That(own is OwnSchedule, Is.True, "built as the class asked for");
            Assert.That(config.Schedule(), Is.SameAs(own), "and the match's schedule from then on");
            Assert.That(own!.HitTick(), Is.EqualTo(plain.HitTick()));
            Assert.That(own.EndTick(), Is.EqualTo(plain.EndTick()));
            Assert.That(own.GoneTick(), Is.EqualTo(plain.GoneTick()));
            Assert.That(
                own.ScheduledEvents().Count, Is.EqualTo(plain.ScheduledEvents().Count), "its events and falls placed");
            for (int index = 0; index < plain.ScheduledEvents().Count; index++)
            {
                Assert.That(own.ScheduledEvents()[index].At, Is.EqualTo(plain.ScheduledEvents()[index].At));
                Assert.That(own.ScheduledEvents()[index].Event.Kind, Is.EqualTo(plain.ScheduledEvents()[index].Event.Kind));
            }

            foreach (int tick in new[] { 0, plain.HitTick(), plain.EndTick() >> 1, plain.EndTick() })
            {
                Assert.That(own.PoseAt(tick).Transform, Is.EqualTo(plain.PoseAt(tick).Transform), "tick " + tick);
            }
        }

        [Test]
        public void AScheduleAlreadyBuiltIsNeverReplaced()
        {
            MatchConfig config = HitFast(1701, false);
            SinkSchedule built = config.Schedule();
            Assert.That(config.ScheduleAs(Own), Is.Null, "nothing built over it");
            Assert.That(config.Schedule(), Is.SameAs(built));
        }

        /// <summary>
        /// A prop kind's numbers (#273) are the match's data: a replay recorded with a ring that
        /// kept the cold at bay longer refuses to play against one that keeps it less.
        /// </summary>
        [Test]
        public void APropKindsNumbersAreInTheDataHash()
        {
            ShipLayout layout = TestData.Crated(new List<ShipProp> { TestData.Lifebuoy(Vec3.Zero) });
            MatchConfig config = TestData.Config(1, null, 1701, layout);
            string before = config.DataHash();
            PropKind kind = layout.Props[0].PropKind()!;
            double rate = kind.SeaColdRate;
            kind.SeaColdRate = rate * 0.5;
            string after = config.DataHash();
            kind.SeaColdRate = rate;
            Assert.That(after, Is.Not.EqualTo(before), "another ring, another match");
            Assert.That(config.DataHash(), Is.EqualTo(before), "and its own again");
        }

        /// <summary>
        /// The sim's own (#312): her data's hash kept ahead (KeepDataHash), as a warmer keeps it,
        /// is the one a runner's log is made with while the config holds the same data, and her
        /// ship is not walked again for it; held to other data, the log takes that data's.
        /// </summary>
        [Test]
        public void ARunnersLogTakesTheDataHashKeptAhead()
        {
            MatchConfig config = TestData.Config(1, null, 1701, TestData.BelowDecks());
            BonusRules rules = TestData.BonusRulesOf();
            config.BonusRules = rules;
            string kept = config.DataHash();
            config.KeepDataHash();
            Assert.That(new InputLog(config).DataHash, Is.EqualTo(kept), "as worked out");

            // A number changed in place, which nothing does to a match's loaded data, is told
            // only by walking her data again: the log is made without.
            rules.Interval += 1.0;
            Assert.That(config.DataHash(), Is.Not.EqualTo(kept), "walked again");
            Assert.That(config.KeptDataHash(), Is.EqualTo(kept), "kept");
            Assert.That(new InputLog(config).DataHash, Is.EqualTo(kept), "the log's");

            config.BonusRules = TestData.BonusRulesOf(interval: 30.0);
            string other = config.DataHash();
            Assert.That(other, Is.Not.EqualTo(kept));
            Assert.That(new InputLog(config).DataHash, Is.EqualTo(other), "other data, its own hash");
        }

        [Test]
        [Category("Bots")]
        public void AFastMatchIsDeterministic()
        {
            List<string> digests = new List<string>();
            for (int run = 0; run < 2; run++)
            {
                MatchRunner runner = TestData.BotsOnly(HitFast(1701, true));
                runner.Run(Ticks.FromSeconds(40.0));
                digests.Add(runner.Digest.Hex());
            }

            Assert.That(digests[0], Is.Not.EqualTo(string.Empty));
            Assert.That(digests[1], Is.EqualTo(digests[0]), "the same seed, inputs and pace, the same digest");
        }
    }
}
