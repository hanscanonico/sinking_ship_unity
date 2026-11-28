using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Data;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_bonus_rules.gd, test for test. Bonus kinds
    /// and bonus rules (#307, #310, #316, #317) are data — Data/bonuses/NAME.json, and
    /// Data/rules/bonuses.json, which the match data points at — checked with the match
    /// (MatchConfig.Problems) as the kinds of her props are: a kind's title and size, and
    /// what it gives beside the brawl rules; the rules' kinds and their odds, their times and
    /// the most aboard at once.
    ///
    /// The Godot game hands out one resource a file, and its tests ask whether a match's
    /// bonus rules are that resource; a file read twice is two objects here, so they are
    /// asked whether they hold the same numbers (MatchConfig.Describe).
    /// </summary>
    public class BonusRulesTests
    {
        /// <summary>How far apart, in RGB, any two kinds' marks stand: far enough to read apart in a fight.</summary>
        private const double MarksApart = 0.3;

        private static BonusRules Loaded()
        {
            return RulesLoaders.ReadBonusRules(
                TestData.File("rules/bonuses.json"), "rules/bonuses.json", new DataFiles(TestData.Root));
        }

        private static MatchConfig Default()
        {
            return MatchConfig.FromRules(TestData.MatchRules(), 1701);
        }

        [Test]
        public void TheMatchDataPlaysFiveKindsOnTheDefaultBonusRules()
        {
            BonusRules rules = Loaded();
            foreach (string name in new[] { "default", "survival" })
            {
                MatchRules matchRules = TestData.MatchRules(name);
                MatchConfig config = MatchConfig.FromRules(matchRules, 1701);
                Assert.That(
                    MatchConfig.Describe(config.BonusRules),
                    Is.EqualTo(MatchConfig.Describe(rules)),
                    name + " points at the bonus rules");
                Assert.That(config.Problems(), Is.Empty, name);
            }

            MatchChoices chosen = SinkingShip.Match.MatchArgs.Parse(System.Array.Empty<string>()).Choices.WithSeed("7");
            Assert.That(
                MatchConfig.Describe(chosen.Config(TestData.MatchRules())!.BonusRules),
                Is.EqualTo(MatchConfig.Describe(rules)),
                "the command line's match too");
            List<string> titles = new List<string>();
            foreach (BonusKind kind in rules.Kinds)
            {
                titles.Add(kind.Title);
            }

            Assert.That(
                titles,
                Is.EqualTo(new List<string> { "Double life", "High jump", "Steady", "Strong arms", "Sure footing" }));
            Assert.That(rules.Odds, Is.EqualTo(new[] { 1.0, 1.0, 1.0, 1.0, 1.0 }), "every one as likely");
            Assert.That(new[] { rules.First, rules.Interval, rules.Jitter }, Is.EqualTo(new[] { 20.0, 45.0, 15.0 }));
            Assert.That(rules.MostAboard, Is.EqualTo(2));
            Assert.That(MatchConfig.Describe(rules.Kinds[0]), Is.EqualTo(MatchConfig.Describe(TestData.DoubleLife())));
            foreach (BonusKind kind in rules.Kinds)
            {
                Assert.That(kind.Radius, Is.GreaterThan(0.0), kind.Title + ": a size its model stays inside");
                Assert.That(kind.Height, Is.GreaterThan(0.0), kind.Title);
            }
        }

        [Test]
        public void EachKindGivesItsOwnEdgeAndLeavesTheRestAsItIs()
        {
            BonusRules rules = Loaded();
            Dictionary<string, object[]> gives = new Dictionary<string, object[]>();
            foreach (BonusKind kind in rules.Kinds)
            {
                gives[kind.Title] = new object[]
                {
                    kind.SpareMeter, kind.JumpHeight, kind.GripAngleDeg, kind.StandLimitDeg, kind.KnockbackShare,
                    kind.ClimbReach, kind.LadderSpeedMult,
                };
            }

            Assert.That(gives["Double life"], Is.EqualTo(new object[] { true, 0.0, 0.0, 0.0, 1.0, 0.0, 1.0 }));
            Assert.That(gives["High jump"], Is.EqualTo(new object[] { false, 1.5, 0.0, 0.0, 1.0, 0.0, 1.0 }));
            Assert.That(gives["Steady"], Is.EqualTo(new object[] { false, 0.0, 0.0, 0.0, 0.75, 0.0, 1.0 }));
            Assert.That(gives["Strong arms"], Is.EqualTo(new object[] { false, 0.0, 0.0, 0.0, 1.0, 1.2, 1.5 }));
            Assert.That(gives["Sure footing"], Is.EqualTo(new object[] { false, 0.0, 22.0, 44.0, 1.0, 0.0, 1.0 }));
            foreach (BonusKind kind in rules.Kinds)
            {
                Assert.That(kind.StackShare, Is.EqualTo(kind.SpareMeter ? 1.0 : 0.5), kind.Title);
            }
        }

        [Test]
        public void AKindIsCheckedAsAnyNumberOfItASeatTakes()
        {
            MatchConfig config = Default();
            Assert.That(config.Rules.JumpHeight, Is.EqualTo(0.9), "the brawl rules' jump");
            BonusKind high = TestData.PlainKind();
            high.JumpHeight = 1.8;
            config.BonusRules = TestData.BonusRulesOf(1.0, 45.0, 0.0, 2, new List<BonusKind> { high });
            foreach ((double share, bool plays) in new[] { (0.0, true), (0.5, true), (2.0 / 3.0, false), (1.0, false) })
            {
                high.StackShare = share;
                string what = "a 1.8 m jump, each further one " + TestData.Hundredths(share) + " of the last";
                Assert.That(config.Problems().Count == 0, Is.EqualTo(plays), what);
            }

            BonusKind one = TestData.PlainKind();
            one.JumpHeight = 1.5;
            BonusKind other = one.Copy();
            other.Title = "Other";
            foreach ((List<BonusKind> playing, bool plays) in new[]
                {
                    (new List<BonusKind> { one }, true), (new List<BonusKind> { one, other }, false),
                })
            {
                config.BonusRules = TestData.BonusRulesOf(1.0, 45.0, 0.0, 2, playing);
                List<string> problems = config.Problems();
                Assert.That(problems.Count == 0, Is.EqualTo(plays), playing.Count + " kinds of 1.5 m, any number");
            }

            BonusKind plain = TestData.PlainKind();
            foreach ((double share, bool plays) in new[] { (1.0, true), (1.1, false), (-0.1, false) })
            {
                plain.StackShare = share;
                string what = "a kind that sets no rule, at a stack share of " + share;
                Assert.That(plain.Problems().Count == 0, Is.EqualTo(plays), what);
            }
        }

        [Test]
        public void EveryKindIsMarkedInAColourOfItsOwn()
        {
            List<BonusKind> kinds = Loaded().Kinds;
            for (int one = 0; one < kinds.Count; one++)
            {
                for (int other = one + 1; other < kinds.Count; other++)
                {
                    Vec4 a = kinds[one].Mark;
                    Vec4 b = kinds[other].Mark;
                    double apart = new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z).Length();
                    Assert.That(apart, Is.GreaterThan(MarksApart), kinds[one].Title + " and " + kinds[other].Title);
                }
            }
        }

        [Test]
        public void AMatchIsCheckedForItsBonusRulesAndKinds()
        {
            List<KeyValuePair<string, Action<BonusRules>>> breaks = new List<KeyValuePair<string, Action<BonusRules>>>();
            void Break(string what, Action<BonusRules> how)
            {
                breaks.Add(new KeyValuePair<string, Action<BonusRules>>(what, how));
            }

            Break("no title", rules => rules.Kinds[0].Title = " ");
            Break("no size", rules => rules.Kinds[0].Radius = 0.0);
            Break("no height", rules => rules.Kinds[0].Height = -0.1);
            Break("a kind missing", rules => rules.Kinds[0] = null!);
            Break("no kinds", rules => rules.Kinds.Clear());
            Break("odds for none", rules => rules.Odds = new[] { 1.0, 1.0 });
            Break("odds of nothing", rules => rules.Odds[0] = 0.0);
            Break("negative odds", rules => rules.Odds[0] = -1.0);
            Break("before the start", rules => rules.First = -1.0);
            Break("no interval", rules => rules.Interval = 0.0);
            Break("jitter past it", rules => rules.Jitter = rules.Interval);
            Break("negative jitter", rules => rules.Jitter = -1.0);
            Break("none aboard", rules => rules.MostAboard = 0);
            Break("a share past whole", rules => rules.Kinds[0].KnockbackShare = 1.5);
            Break("a negative share", rules => rules.Kinds[0].KnockbackShare = -0.1);
            Break("a negative jump", rules => rules.Kinds[0].JumpHeight = -1.0);
            Break("a negative reach", rules => rules.Kinds[0].ClimbReach = -0.5);
            Break("no ladder pace", rules => rules.Kinds[0].LadderSpeedMult = 0.0);
            Break("a reach under theirs", rules => rules.Kinds[0].ClimbReach = 0.5);
            foreach (KeyValuePair<string, Action<BonusRules>> entry in breaks)
            {
                MatchConfig config = Default();
                BonusRules rules = config.BonusRules!.Copy();
                rules.Kinds = new List<BonusKind> { TestData.DoubleLife().Copy() };
                rules.Odds = new[] { 1.0 };
                config.BonusRules = rules;
                Assert.That(config.Problems(), Is.Empty, entry.Key + ": whole before it");
                entry.Value(rules);
                Assert.That(config.Problems(), Is.Not.Empty, entry.Key);
            }

            MatchConfig off = Default();
            off.BonusRules = null;
            Assert.That(off.Problems(), Is.Empty, "a match without bonuses has none to check");
        }

        [Test]
        public void NoSpeedAKindGivesReachesTheFastestTheRulesMoveAnything()
        {
            MatchConfig config = Default();
            Assert.That(config.Rules.FastestSpeed(), Is.EqualTo(config.Rules.ChargedKnockback), "a full charge's");
            foreach ((double jump, double ladder, bool plays) in new[]
                {
                    (2.5, 1.0, true), (3.0, 1.0, false), (0.0, 7.0, true), (0.0, 8.0, false),
                })
            {
                BonusKind kind = TestData.PlainKind();
                kind.JumpHeight = jump;
                kind.LadderSpeedMult = ladder;
                kind.StackShare = 0.0;
                config.BonusRules = TestData.BonusRulesOf(1.0, 45.0, 0.0, 2, new List<BonusKind> { kind });
                string what = "a " + jump + " m jump, ladders at " + ladder + " times the pace";
                Assert.That(config.Problems().Count == 0, Is.EqualTo(plays), what);
            }
        }

        [Test]
        public void AKindsSlopesRiseFromItsGripAngleToUnderTheBracesHold()
        {
            MatchConfig config = Default();
            BrawlRules rules = config.Rules;
            double hold = rules.BraceHoldsTo;

            // Where the deck's pull comes to slide_friction: no grip angle may stand under it.
            double pull = SimMath.RadToDeg(SimMath.Asin(rules.SlideFriction / rules.Gravity));

            // A grip angle, a stand limit, and whether a kind giving them plays.
            (double, double, bool)[] cases =
            {
                (22.0, 45.0, true),
                (30.0, 30.0, true),
                (rules.StandLimitDeg + 1.0, 0.0, false),
                (0.0, rules.GripAngleDeg - 1.0, false),
                (20.0, hold - 0.5, true),
                (20.0, hold, false),
                (pull + 0.5, 0.0, true),
                (pull - 0.5, 0.0, false),
                (-1.0, 0.0, false),
                (0.0, -1.0, false),
            };
            foreach ((double grip, double stand, bool plays) in cases)
            {
                BonusKind kind = TestData.PlainKind();
                kind.GripAngleDeg = grip;
                kind.StandLimitDeg = stand;
                kind.StackShare = 0.0;
                config.BonusRules = TestData.BonusRulesOf(1.0, 45.0, 0.0, 2, new List<BonusKind> { kind });
                string what = "a " + grip + "° grip angle, a " + stand + "° stand limit";
                Assert.That(config.Problems().Count == 0, Is.EqualTo(plays), what);
            }
        }

        [Test]
        public void AKindAnswersOnlyForTheSlopesItSets()
        {
            MatchConfig config = Default();
            BrawlRules flat = config.Rules.Copy();
            flat.GripAngleDeg = flat.StandLimitDeg + 1.0;
            Assert.That(flat.Problems(), Is.Not.Empty, "out of order: the brawl rules' problem");
            Assert.That(TestData.PlainKind().Problems(flat), Is.Empty, "not the kind's");
            BrawlRules steep = config.Rules.Copy();
            steep.StandLimitDeg = steep.BraceHoldsTo;
            Assert.That(steep.Problems(), Is.Empty, "the brawl rules may stand to their hold");
            config.Rules = steep;
            double hold = steep.BraceHoldsTo;

            // A grip angle, a stand limit, and whether a kind giving them plays.
            foreach ((double grip, double stand, bool plays) in new[]
                {
                    (0.0, 0.0, true), (22.0, 0.0, true), (0.0, hold - 0.5, true), (0.0, hold, false),
                })
            {
                BonusKind kind = TestData.PlainKind();
                kind.GripAngleDeg = grip;
                kind.StandLimitDeg = stand;
                kind.StackShare = 0.0;
                config.BonusRules = TestData.BonusRulesOf(1.0, 45.0, 0.0, 2, new List<BonusKind> { kind });
                string what = "a " + grip + "° grip angle, a " + stand + "° stand limit";
                Assert.That(config.Problems().Count == 0, Is.EqualTo(plays), what);
            }
        }

        [Test]
        public void TheBonusRulesAndTheirKindsAreInTheDataHash()
        {
            MatchConfig config = TestData.Config(1, null, 1701, TestData.BelowDecks());
            string without = config.DataHash();
            BonusRules rules = TestData.BonusRulesOf();
            config.BonusRules = rules;
            string with = config.DataHash();
            Assert.That(with, Is.Not.EqualTo(without), "bonuses or none");
            rules.Interval += 1.0;
            Assert.That(config.DataHash(), Is.Not.EqualTo(with), "the rules' numbers");
            rules.Interval -= 1.0;
            Assert.That(config.DataHash(), Is.EqualTo(with), "and its own again");
            BonusKind kind = TestData.DoubleLife();
            double radius = kind.Radius;
            kind.Radius += 0.1;
            string bigger = config.DataHash();
            kind.Radius = radius;
            Assert.That(bigger, Is.Not.EqualTo(with), "a kind's numbers");
            config.BonusRules = null;
            Assert.That(config.DataHash(), Is.EqualTo(without), "none: as before bonuses came");
        }
    }
}
