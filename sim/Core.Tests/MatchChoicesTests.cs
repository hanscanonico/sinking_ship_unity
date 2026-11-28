using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Match;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_match_choices.gd, test for test. Match
    /// choices (GLOSSARY): what a player picks before a match, from the menu or the command
    /// line, answering for itself against the match rules — its problems, and the config it
    /// makes. Every choice left unmade is the match data's; the command line fills in seed
    /// 1701 when none is given, the menu leaves it blank for its next match to draw.
    ///
    /// Where the Godot test holds a config's ship, scenario or hit to the very resource its
    /// loader hands out, this one holds it to the same file read anew, number for number
    /// (MatchConfig.Describe): the sim's loaders keep no cache. A file a choice names is a path
    /// to its JSON, and the command line is told where the test fixtures lie
    /// (MatchChoices.Fixtures), as `make match` tells it. The sim logs no errors, so the two
    /// lines that held the Godot game's pushed error are left to the null they come with.
    /// </summary>
    public class MatchChoicesTests
    {
        private static string Hits(string name)
        {
            return TestData.FixtureRoot.Replace('\\', '/') + "/sinking/hits/" + name + ".json";
        }

        private static string SteamerSea()
        {
            return TestData.Root.Replace('\\', '/') + "/sinking/steamer_open_sea.json";
        }

        /// <summary>The command line's choices: flags as `make match` passes them.</summary>
        private static MatchChoices Cli(params string[] flags)
        {
            MatchArgs args = MatchArgs.Parse(flags);
            args.Choices.Fixtures = TestData.FixtureRoot;
            return RunMatch.Choices(args);
        }

        /// <summary>The menu's choices, as its Play hands them on: every picker set.</summary>
        private static MatchChoices Menu(
            string ship, int seats, string seedText, bool fast = false, bool survival = false, string tier = "normal")
        {
            MatchChoices choices = new MatchChoices();
            choices.Ship = ship;
            choices.Seats = seats;
            choices.BotTier = tier;
            choices.SeedText = seedText;
            choices.Fast = fast;
            choices.Goal = survival ? "survival" : "last_standing";
            return choices;
        }

        /// <summary>Choices with Bonuses unticked: the plain brawl.</summary>
        private static MatchChoices Plain(MatchChoices choices)
        {
            choices.Bonuses = false;
            return choices;
        }

        /// <summary>A config's field by its Godot path: a field, or a field of its scenario (scenario.clock).</summary>
        private static object? Read(MatchConfig config, string path)
        {
            switch (path)
            {
                case "match_seed":
                    return config.MatchSeed;
                case "seats":
                    return config.Seats;
                case "bot_tier":
                    return config.BotTier;
                case "humans":
                    return config.Humans;
                case "ship":
                    return config.Ship;
                case "scenario":
                    return config.Scenario;
                case "goal":
                    return config.Goal;
                case "countdown_ticks":
                    return config.CountdownTicks;
                case "bonus_rules":
                    return config.BonusRules;
                case "scenario.explicit_hit":
                    return config.Scenario.ExplicitHit;
                case "scenario.clock":
                    return config.Scenario.Clock;
                default:
                    throw new ArgumentException(path);
            }
        }

        /// <summary>Whether two values are the same: equal numbers and names, or data that describes the same.</summary>
        private static bool Alike(object? got, object? want)
        {
            if (got == null || want == null)
            {
                return got == null && want == null;
            }

            if (got is IConvertible)
            {
                return got.Equals(want);
            }

            return ReferenceEquals(got, want) || MatchConfig.Describe(got) == MatchConfig.Describe(want);
        }

        private sealed class Case
        {
            public readonly string What;
            public readonly MatchChoices Choices;
            public readonly MatchRules Rules;
            public readonly Dictionary<string, object?> Expected;

            public Case(string what, MatchChoices choices, MatchRules rules, Dictionary<string, object?> expected)
            {
                What = what;
                Choices = choices;
                Rules = rules;
                Expected = expected;
            }
        }

        [Test]
        public void ChoicesMakeConfigs()
        {
            MatchRules standard = TestData.MatchRules();
            MatchRules survival = TestData.MatchRules("survival");
            Fleet fleet = TestData.Fleet();
            ShipLayout steamer = TestData.Layout("steamer");
            ShipLayout trawler = TestData.Layout("trawler");
            SinkScenario steamerSea = TestData.Scenario("steamer_open_sea");
            BonusRules bonusRules = standard.BonusRules!;
            List<Case> cases = new List<Case>
            {
                new Case(
                    "the command line, nothing named: the data's, on seed 1701",
                    Cli(),
                    standard,
                    new Dictionary<string, object?>
                    {
                        { "match_seed", 1701L },
                        { "seats", 8 },
                        { "bot_tier", "normal" },
                        { "humans", 1 },
                        { "ship", steamer },
                        { "scenario", steamerSea },
                        { "goal", MatchRules.MatchGoal.LastStanding },
                        { "countdown_ticks", Ticks.FromSeconds(3.0) },
                        { "bonus_rules", bonusRules },
                    }),
                new Case(
                    "the command line's seed, seats and ship",
                    Cli("--seed=7", "--seats=4", "--ship=trawler"),
                    standard,
                    new Dictionary<string, object?>
                    {
                        { "match_seed", 7L },
                        { "seats", 4 },
                        { "ship", trawler },
                        { "scenario", TestData.Scenario("trawler_open_sea") },
                    }),
                new Case(
                    "a scenario names her ship",
                    Cli("--scenario=steamer_coast"),
                    standard,
                    new Dictionary<string, object?>
                    {
                        { "ship", steamer }, { "scenario", TestData.Scenario("steamer_coast") },
                    }),
                new Case(
                    "a test-only hull plays by name in her ship's sea",
                    Cli("--ship=steamer_weak"),
                    standard,
                    new Dictionary<string, object?>
                    {
                        { "ship", fleet.Layout("steamer_weak") }, { "scenario", steamerSea },
                    }),
                new Case(
                    "a hit by path",
                    Cli("--hit=" + Hits("fast")),
                    standard,
                    new Dictionary<string, object?>
                    {
                        { "scenario.explicit_hit", TestData.Hit("fast") }, { "scenario.clock", 1.0 },
                    }),
                new Case(
                    "a hit by name is hers first",
                    Cli("--ship=titanic", "--hit=fast"),
                    standard,
                    new Dictionary<string, object?> { { "scenario.explicit_hit", TestData.Hit("titanic_fast") } }),
                new Case(
                    "a test-only hull's own hit",
                    Cli("--ship=titanic_britannic", "--hit=mine"),
                    standard,
                    new Dictionary<string, object?>
                    {
                        { "scenario.explicit_hit", TestData.Hit("titanic_britannic_mine") },
                    }),
                new Case(
                    "else her ship's",
                    Cli("--ship=titanic_olympic_1913", "--hit=night"),
                    standard,
                    new Dictionary<string, object?> { { "scenario.explicit_hit", TestData.Hit("titanic_night") } }),
                new Case(
                    "else any ship's",
                    Cli("--hit=fast"),
                    standard,
                    new Dictionary<string, object?> { { "scenario.explicit_hit", TestData.Hit("fast") } }),
                new Case(
                    "the command line's fast pace, with a hit",
                    Cli("--fast", "--hit=fast"),
                    standard,
                    new Dictionary<string, object?>
                    {
                        { "scenario.clock", 2.0 }, { "scenario.explicit_hit", TestData.Hit("fast") },
                    }),
                new Case(
                    "the command line's goal",
                    Cli("--goal=survival"),
                    standard,
                    new Dictionary<string, object?> { { "goal", MatchRules.MatchGoal.Survival } }),
                new Case(
                    "no goal named plays the data's",
                    Cli(),
                    survival,
                    new Dictionary<string, object?> { { "goal", MatchRules.MatchGoal.Survival } }),
                new Case(
                    "a goal named over the data's",
                    Cli("--goal=last_standing"),
                    survival,
                    new Dictionary<string, object?> { { "goal", MatchRules.MatchGoal.LastStanding } }),
                new Case(
                    "the command line's bonuses off, in survival too",
                    Cli("--bonuses=0", "--goal=survival"),
                    standard,
                    new Dictionary<string, object?>
                    {
                        { "bonus_rules", null }, { "goal", MatchRules.MatchGoal.Survival },
                    }),
                new Case(
                    "the command line's bonuses named on: the data's",
                    Cli("--bonuses"),
                    standard,
                    new Dictionary<string, object?> { { "bonus_rules", bonusRules } }),
                new Case(
                    "the menu's seed, seats and tier",
                    Menu("steamer", 5, " 1701 ", false, false, "hard"),
                    standard,
                    new Dictionary<string, object?>
                    {
                        { "match_seed", 1701L },
                        { "seats", 5 },
                        { "bot_tier", "hard" },
                        { "humans", 1 },
                        { "ship", steamer },
                        { "scenario", steamerSea },
                        { "goal", MatchRules.MatchGoal.LastStanding },
                    }),
                new Case(
                    "the menu's lone seat: you alone, no bots",
                    Menu("steamer", 1, "1"),
                    standard,
                    new Dictionary<string, object?> { { "seats", 1 }, { "humans", 1 } }),
                new Case(
                    "the menu's Fast sinking on any ship",
                    Menu("trawler", 6, "1", true),
                    standard,
                    new Dictionary<string, object?> { { "scenario.clock", 2.0 }, { "ship", trawler } }),
                new Case(
                    "the menu's Survival",
                    Menu("steamer", 8, "1", false, true),
                    standard,
                    new Dictionary<string, object?> { { "goal", MatchRules.MatchGoal.Survival } }),
                new Case(
                    "the menu's Survival unticked over the data's",
                    Menu("steamer", 8, "1"),
                    survival,
                    new Dictionary<string, object?> { { "goal", MatchRules.MatchGoal.LastStanding } }),
                new Case(
                    "the menu's Bonuses ticked: the data's bonus rules",
                    Menu("trawler", 6, "1"),
                    standard,
                    new Dictionary<string, object?> { { "bonus_rules", bonusRules } }),
                new Case(
                    "the menu's Bonuses unticked: none",
                    Plain(Menu("steamer", 8, "1")),
                    standard,
                    new Dictionary<string, object?> { { "bonus_rules", null } }),
                new Case(
                    "the menu's Bonuses unticked in a fast survival",
                    Plain(Menu("steamer", 8, "1", true, true)),
                    survival,
                    new Dictionary<string, object?>
                    {
                        { "bonus_rules", null }, { "goal", MatchRules.MatchGoal.Survival }, { "scenario.clock", 2.0 },
                    }),
            };
            foreach (string shipName in fleet.Names())
            {
                ShipLayout layout = fleet.Layout(shipName)!;
                foreach (int seats in new[] { layout.MinSeats, layout.MaxSeats })
                {
                    cases.Add(
                        new Case(
                            "the menu's " + shipName + ", " + seats + " seats",
                            Menu(shipName, seats, ""),
                            standard,
                            new Dictionary<string, object?> { { "seats", seats }, { "ship", layout } }));
                }
            }

            foreach (Case tried in cases)
            {
                MatchChoices choices = tried.Choices;
                Assert.That(choices.Problems(tried.Rules), Is.Empty, tried.What + ": no problem");
                MatchChoices drawn = choices.SeedText.Length != 0 ? choices : choices.WithSeed("1");
                MatchConfig config = drawn.Config(tried.Rules)!;
                Assert.That(config.Problems(), Is.Empty, tried.What + ": the match can start");
                foreach (KeyValuePair<string, object?> field in tried.Expected)
                {
                    object? got = Read(config, field.Key);
                    Assert.That(
                        Alike(got, field.Value), Is.True, tried.What + ": " + field.Key + " (" + got + ")");
                }
            }
        }

        [Test]
        public void ChoicesNameTheirProblems()
        {
            MatchRules standard = TestData.MatchRules();
            MatchRules narrow = TestData.MatchRules();
            narrow.Ship!.MinSeats = 6;
            narrow.Ship.MaxSeats = 6;
            Fleet fleet = TestData.Fleet();

            // [what, choices, rules, every problem, each by what it says]
            List<(string What, MatchChoices Choices, MatchRules Rules, string[] Said)> cases =
                new List<(string, MatchChoices, MatchRules, string[])>
                {
                    ("a ship the fleet has not", Cli("--ship=ark"), standard, new[] { "no ship called ark" }),
                    ("the menu's too", Menu("ark", 6, ""), standard, new[] { "no ship called ark" }),
                    (
                        "a scenario not hers",
                        Cli("--ship=trawler", "--scenario=steamer_coast"),
                        standard,
                        new[] { "steamer_coast is no scenario of trawler" }),
                    (
                        "a hit that is not there",
                        Cli("--hit=" + Hits("none")),
                        standard,
                        new[] { "none.json is not an IcebergHit" }),
                    ("a hit no fixture is called", Cli("--hit=iceberg"), standard, new[] { "iceberg is not" }),
                    (
                        "a resource that is no hit",
                        Cli("--hit=" + SteamerSea()),
                        standard,
                        new[] { "steamer_open_sea.json is not an IcebergHit" }),
                    ("a goal there is not", Cli("--goal=tag"), standard, new[] { "tag is no goal" }),
                    (
                        "a seed that is no number",
                        Cli("--seed=abc"),
                        standard,
                        new[] { "abc is not a whole number" }),
                    ("a negative seed", Cli("--seed=-3"), standard, new[] { "-3 is not a whole number" }),
                    (
                        "the menu's seed alike",
                        Menu("steamer", 5, "sixty"),
                        standard,
                        new[] { "sixty is not a whole number" }),
                    (
                        "too many seats for her",
                        Cli("--seats=9"),
                        standard,
                        new[] { "steamer takes 1 to 8 seats, not 9" }),
                    (
                        "the bounds are the ship's data",
                        Cli("--seats=5"),
                        narrow,
                        new[] { "takes 6 to 6 seats, not 5" }),
                    (
                        "every problem at once",
                        Cli("--ship=ark", "--seed=x", "--goal=tag"),
                        standard,
                        new[] { "no ship called ark", "tag is no goal", "x is not a whole number" }),
                };
            foreach (string shipName in fleet.Names())
            {
                ShipLayout layout = fleet.Layout(shipName)!;
                cases.Add(
                    (
                        "the menu's " + shipName + ", one seat over",
                        Menu(shipName, layout.MaxSeats + 1, ""),
                        standard,
                        new[] { shipName + " takes" }));
            }

            foreach ((string what, MatchChoices choices, MatchRules rules, string[] said) in cases)
            {
                List<string> problems = choices.Problems(rules);
                Assert.That(problems.Count, Is.EqualTo(said.Length), what + ": " + string.Join("; ", problems));
                for (int index = 0; index < SimMath.Min(problems.Count, said.Length); index++)
                {
                    Assert.That(problems[index], Does.Contain(said[index]));
                }
            }
        }

        [Test]
        public void ABlankSeedIsNoProblemButMakesNoConfig()
        {
            MatchRules standard = TestData.MatchRules();
            MatchChoices blank = Menu("steamer", 8, "  ");
            Assert.That(blank.Problems(standard), Is.Empty, "a blank seed is one to draw");
            Assert.That(blank.Config(standard), Is.Null, "it never draws one itself");
            Assert.That(Cli("--seed=abc").Config(standard), Is.Null, "nor makes a config past a problem");
        }

        [Test]
        public void TheSameChoicesMakeTheSameMatch()
        {
            MatchRules standard = TestData.MatchRules();
            MatchChoices choices = Cli("--ship=trawler", "--fast", "--hit=light", "--seed=12");
            MatchConfig first = choices.Config(standard)!;
            MatchConfig again = choices.Config(standard)!;
            Assert.That(again.MatchSeed, Is.EqualTo(first.MatchSeed));
            Assert.That(again.DataHash(), Is.EqualTo(first.DataHash()));
            Assert.That(
                MatchConfig.FromRules(TestData.MatchRules(), 1701).DataHash(),
                Is.EqualTo(Cli().Config(standard)!.DataHash()),
                "the command line's default is the rules' own match");
        }

        /// <summary>
        /// The data hash covers the bonus rules and their kinds whenever bonuses are on (#314),
        /// so both ends of a match, and a replay and its log, agree on them; off, the match
        /// plays none of them and hashes as one did before bonuses came, whatever they are.
        /// </summary>
        [Test]
        public void TheDataHashCoversTheBonusesWhenTheyAreOn()
        {
            MatchRules standard = TestData.MatchRules();
            Dictionary<string, Action<BonusRules>> changes = new Dictionary<string, Action<BonusRules>>
            {
                { "their numbers", rules => rules.Interval += 1.0 },
                { "a kind's", rules => rules.Kinds[0].Radius += 0.1 },
            };
            MatchChoices on = Cli();
            MatchChoices off = Cli("--bonuses=0");
            foreach (KeyValuePair<string, Action<BonusRules>> change in changes)
            {
                MatchRules changed = standard.Copy();
                changed.BonusRules = TestData.BonusRulesCopy(standard.BonusRules!);
                change.Value(changed.BonusRules);
                string hashed = on.Config(changed)!.DataHash();
                Assert.That(hashed, Is.Not.EqualTo(on.Config(standard)!.DataHash()), "on: " + change.Key);
                hashed = off.Config(changed)!.DataHash();
                Assert.That(hashed, Is.EqualTo(off.Config(standard)!.DataHash()), "off: " + change.Key);
            }

            MatchConfig before = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            before.BonusRules = null;
            Assert.That(
                off.Config(standard)!.DataHash(), Is.EqualTo(before.DataHash()), "off: as before bonuses came");
        }

        /// <summary>
        /// Bonuses are a choice, on by default (#314): off, a match has none at all, in either
        /// goal — its config carries no bonus rules, so none of those its rules would bring
        /// ever comes aboard; on, they come as its rules bring them, here three holds' worth.
        /// </summary>
        [Test]
        public void WithBonusesOffNoBonusEverComesInEitherGoal()
        {
            MatchRules below = TestData.MatchRules().Copy();
            below.Ship = TestData.BelowDecks(3);
            below.Sinking = Sims.CalmUntil(600.0);
            below.Seats = 1;
            below.Countdown = 0.0;
            below.BonusRules = TestData.BonusRulesOf(1.0, 2.0, 0.0, 3);
            foreach (string goal in MatchChoices.Goals)
            {
                foreach (bool bonuses in new[] { true, false })
                {
                    MatchChoices chosen = new MatchChoices();
                    chosen.SeedText = "1";
                    chosen.Goal = goal;
                    chosen.Bonuses = bonuses;
                    MatchSim sim = MatchSim.Create(chosen.Config(below)!);
                    List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(10.0));
                    List<SimEvent> came = Sims.Of(events, SimEvent.EventKind.BonusCame);
                    string what = goal + ", bonuses " + (bonuses ? "on" : "off");
                    Assert.That(came.Count, Is.EqualTo(bonuses ? 3 : 0), what);
                    Assert.That(sim.State.Bonuses.Count, Is.EqualTo(bonuses ? 3 : 0), what + ": aboard");
                }
            }
        }

        /// <summary>
        /// Only watching is a choice like any other (GLOSSARY: Watch): its match has nobody
        /// playing it, bots on every seat, and is otherwise the match playing it would be — the
        /// same sinking, so the one baked ahead for the menu serves either.
        /// </summary>
        [Test]
        public void WatchingPlaysNobodyOnTheSameMatch()
        {
            MatchRules standard = TestData.MatchRules();
            MatchChoices played = Cli("--seed=12");
            MatchChoices watched = played.WithSeed("12");
            watched.Watch = true;
            Assert.That(played.Watch, Is.False, "a player plays unless they only watch");
            Assert.That(watched.WithSeed("").Watch, Is.True, "a rematch watches again");
            Assert.That(watched.Config(standard)!.Humans, Is.EqualTo(0), "nobody plays it");
            Assert.That(played.Config(standard)!.Humans, Is.EqualTo(standard.Humans));
            Assert.That(watched.SinksAlike(played, standard), Is.True, "she sinks alike");
            Assert.That(watched.Config(standard)!.DataHash(), Is.EqualTo(played.Config(standard)!.DataHash()));
        }

        [Test]
        public void TheMenuStartsFromTheData()
        {
            MatchRules survival = TestData.MatchRules("survival");
            MatchChoices full = MatchArgs.Parse(Array.Empty<string>()).Choices.Filled(survival);
            Assert.That(full.Ship, Is.EqualTo("steamer"));
            Assert.That(full.Seats, Is.EqualTo(survival.Seats));
            Assert.That(full.BotTier, Is.EqualTo(survival.BotTier));
            Assert.That(full.Goal, Is.EqualTo("survival"), "the menu's Survival starts ticked");
            Assert.That(full.SeedText, Is.EqualTo(""), "and its seed blank, to be drawn");
        }

        [Test]
        public void AShipThatTakesFewerSeatsStartsFromHerMost()
        {
            MatchRules standard = TestData.MatchRules();
            MatchRules small = TestData.MatchRules();
            small.Ship!.MaxSeats = standard.Seats - 2;
            MatchChoices full = MatchArgs.Parse(Array.Empty<string>()).Choices.Filled(small);
            Assert.That(full.Seats, Is.EqualTo(small.Ship.MaxSeats), "the data's seats, as near as she takes");
            MatchConfig? config = Cli("--seed=3").Config(small);
            Assert.That(config, Is.Not.Null, "an unmade seat count is no problem on her");
            Assert.That(config!.Seats, Is.EqualTo(small.Ship.MaxSeats));
            small.Ship.MinSeats = standard.Seats + 2;
            small.Ship.MaxSeats = standard.Seats + 4;
            Assert.That(
                MatchArgs.Parse(Array.Empty<string>()).Choices.Filled(small).Seats,
                Is.EqualTo(small.Ship.MinSeats),
                "and on one that takes more, her fewest");
        }
    }
}
