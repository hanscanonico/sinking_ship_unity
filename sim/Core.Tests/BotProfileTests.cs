using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Data;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_profile.gd: the bot tiers under Data/bots
    /// (§7's knobs): each loads and validates, they list easiest first, and every knob that
    /// makes a bot better moves the same way.
    /// </summary>
    [Category("Brains")]
    public class BotProfileTests
    {
        private static BotProfile Tier(string tier)
        {
            return BotProfile.ForTier(TestData.Root, tier)!;
        }

        /// <summary>The field a knob's name in the Godot game is here: aim_error_deg is AimErrorDeg.</summary>
        private static FieldInfo? KnobField(string knob)
        {
            string name = "";
            foreach (string part in knob.Split('_'))
            {
                name += char.ToUpperInvariant(part[0]) + part.Substring(1);
            }

            return typeof(BotProfile).GetField(name, BindingFlags.Instance | BindingFlags.Public);
        }

        /// <summary>A knob by its name, whichever it is, as the Godot game's get().</summary>
        private static double Knob(BotProfile profile, string knob)
        {
            return Convert.ToDouble(KnobField(knob)!.GetValue(profile));
        }

        [Test]
        public void TiersLoadAndValidate()
        {
            List<string> tiers = BotProfile.Tiers(TestData.Root);
            Assert.That(tiers, Is.EqualTo(new List<string> { "easy", "normal", "hard" }), "in difficulty order");
            List<BotProfile> profiles = new List<BotProfile>();
            foreach (string tier in tiers)
            {
                BotProfile? profile = BotProfile.ForTier(TestData.Root, tier);
                Assert.That(profile, Is.Not.Null, tier);
                if (profile == null)
                {
                    return;
                }

                Assert.That(profile.Problems(), Is.Empty, tier + " validates");
                profiles.Add(profile);
            }

            BotProfile easy = profiles[0];
            BotProfile normal = profiles[1];
            BotProfile hard = profiles[2];

            // §7's table.
            Assert.That(new[] { easy.ReactionTicks, normal.ReactionTicks, hard.ReactionTicks }, Is.EqualTo(new[] { 12, 7, 4 }));
            Assert.That(new[] { easy.ThinkPeriod, normal.ThinkPeriod, hard.ThinkPeriod }, Is.EqualTo(new[] { 6, 4, 2 }));

            // Below decks for a bonus (#315), easy goes only with a large margin over the water and
            // a short range, normal with a moderate one, and hard deeper, later and farther, keener.
            List<string> bolder = new List<string> { "brace_read", "charge_read", "lineup_weight", "king_of_hill_bias" };
            bolder.AddRange(new[] { "bonus_range_m", "bonus_weight" });
            foreach (string knob in new[] { "aim_error_deg", "edge_margin_m", "mistake_rate", "bonus_margin_m" })
            {
                Assert.That(Knob(easy, knob), Is.GreaterThan(Knob(normal, knob)), knob + ": easy over normal");
                Assert.That(Knob(normal, knob), Is.GreaterThan(Knob(hard, knob)), knob + ": normal over hard");
            }

            foreach (string knob in bolder)
            {
                Assert.That(Knob(easy, knob), Is.LessThan(Knob(normal, knob)), knob + ": easy under normal");
                Assert.That(Knob(normal, knob), Is.LessThan(Knob(hard, knob)), knob + ": normal under hard");
            }

            Assert.That(hard.MistakeRate, Is.EqualTo(0.0), "hard never lapses");
            Assert.That(
                new[] { easy.DodgesCargo, normal.DodgesCargo, hard.DodgesCargo },
                Is.EqualTo(new[] { false, true, true }),
                "normal and hard step out of a sliding crate's path; easy does not");

            // Every tier perceives as a person does: the same eyes, ears and memory.
            foreach (BotProfile profile in profiles)
            {
                Assert.That(
                    new[] { profile.EyeHeightM, profile.HearingM, profile.MemorySeconds },
                    Is.EqualTo(new[] { 1.6, 6.0, 3.0 }));
            }

            // A broken profile says what is wrong with it, and an unknown tier is none.
            BotProfile broken = normal.Copy();
            broken.ThinkPeriod = 0;
            broken.BraceRead = 1.5;
            broken.HearingM = -1.0;
            Assert.That(
                broken.Problems(),
                Is.EqualTo(new List<string>
                {
                    "bot: think_period must be at least 1",
                    "bot: brace_read must be within 0…1",
                    "bot: hearing_m must not be negative",
                }));
            Assert.That(BotProfile.ForTier(TestData.Root, "heroic"), Is.Null);
        }

        /// <summary>
        /// Every name Problems() checks the range of is a knob's: a misspelt one would read as
        /// 0 through get() and pass every range.
        /// </summary>
        [Test]
        public void EveryCheckedNameIsAKnob()
        {
            List<string> fields = new List<string>(BotProfile.Shares);
            fields.AddRange(BotProfile.NonNegative);
            BotProfile normal = Tier("normal");
            foreach (string field in fields)
            {
                Assert.That(KnobField(field), Is.Not.Null, field + " is a knob");
                Assert.That(normal.Get(field), Is.EqualTo(Knob(normal, field)), field + " is read by its name");
            }
        }

        /// <summary>Each knob out of its range is named, alone.</summary>
        [Test]
        public void EachKnobOutOfRangeIsNamed()
        {
            BotProfile normal = Tier("normal");
            foreach (string field in BotProfile.Shares)
            {
                foreach (double wrong in new[] { -0.1, 1.1 })
                {
                    BotProfile broken = normal.Copy();
                    broken.Set(field, wrong);
                    Assert.That(
                        broken.Problems(),
                        Is.EqualTo(new List<string> { "bot: " + field + " must be within 0…1" }),
                        field + " at " + wrong);
                }
            }

            foreach (string field in BotProfile.NonNegative)
            {
                BotProfile broken = normal.Copy();
                broken.Set(field, -0.1);
                Assert.That(
                    broken.Problems(),
                    Is.EqualTo(new List<string> { "bot: " + field + " must not be negative" }),
                    field + " at -0.1");
            }

            BotProfile lonely = normal.Copy();
            lonely.CrowdSeats = 0;
            Assert.That(lonely.Problems(), Is.EqualTo(new List<string> { "bot: crowd_seats must be at least 1" }));
            BotProfile eager = normal.Copy();
            eager.HuntAtSeats = -1;
            Assert.That(eager.Problems(), Is.EqualTo(new List<string> { "bot: hunt_at_seats must not be negative" }));
            BotProfile nowhere = normal.Copy();
            nowhere.BonusRangeM = 0.0;
            Assert.That(nowhere.Problems(), Is.EqualTo(new List<string> { "bot: bonus_range_m must be positive" }));
            BotProfile hullLess = normal.Copy();
            hullLess.BonusRangeHullM = 0.0;
            Assert.That(
                hullLess.Problems(), Is.EqualTo(new List<string> { "bot: bonus_range_hull_m must be positive" }));
        }

        /// <summary>
        /// A tier's bonus range is its own on the steamer and on any shorter hull, to the bit, and
        /// grows with her length on a longer one (#340): on the Titanic, about six times as far.
        /// </summary>
        [Test]
        public void TheBonusRangeGrowsWithHerHull()
        {
            ShipLayout titanic = TestData.Layout("titanic");
            double titanicLength = titanic.Structure!.Length();
            Assert.That(titanicLength, Is.EqualTo(269.06).Within(0.01), "the Titanic's length overall");
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(tier);
                foreach (string ship in new[] { "steamer", "trawler", "tug" })
                {
                    double length = TestData.Layout(ship).Structure!.Length();
                    Assert.That(profile.BonusRange(length), Is.EqualTo(profile.BonusRangeM), tier + " on " + ship);
                }

                Assert.That(profile.BonusRange(0.0), Is.EqualTo(profile.BonusRangeM), tier + " with no hull");
                double far = profile.BonusRangeM * titanicLength / profile.BonusRangeHullM;
                Assert.That(profile.BonusRange(titanicLength), Is.EqualTo(far).Within(1e-6), tier + " on her");
            }
        }

        /// <summary>
        /// A bot climbs out of a floor within climb_margin_m of the sea: a bonus margin under it
        /// would send a bot into a room its climb takes it straight back out of.
        /// </summary>
        [Test]
        public void ABonusMarginIsNoLessThanTheClimbMargin()
        {
            BotProfile normal = Tier("normal");
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(tier);
                Assert.That(profile.BonusMarginM, Is.GreaterThanOrEqualTo(profile.ClimbMarginM), tier);
            }

            BotProfile reckless = normal.Copy();
            reckless.BonusMarginM = normal.ClimbMarginM - 0.01;
            Assert.That(
                reckless.Problems(),
                Is.EqualTo(new List<string> { "bot: bonus_margin_m must be at least climb_margin_m" }));
            BotProfile level = normal.Copy();
            level.BonusMarginM = normal.ClimbMarginM;
            Assert.That(level.Problems(), Is.Empty, "as deep as its climb lets it");
        }

        /// <summary>
        /// A bot never goes for a bonus of a kind its tier leaves out of bonus_worth, so every tier
        /// values every kind there is (Data/bonuses), and none at less than nothing.
        /// </summary>
        [Test]
        public void EveryTierValuesEveryKindOfBonus()
        {
            List<BonusKind> kinds = new List<BonusKind>();
            List<string> files = new List<string>(Directory.GetFiles(Path.Combine(TestData.Root, "bonuses"), "*.json"));
            files.Sort(string.CompareOrdinal);
            foreach (string file in files)
            {
                string relative = "bonuses/" + Path.GetFileName(file);
                BonusKind kind = RulesLoaders.ReadBonusKind(TestData.File(relative), relative);
                kind.ResourcePath = relative;
                kinds.Add(kind);
            }

            Assert.That(kinds, Is.Not.Empty, "there are kinds of bonus");
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(tier);
                foreach (BonusKind kind in kinds)
                {
                    Assert.That(profile.WorthOf(kind), Is.GreaterThan(0.0), tier + ": " + kind.Title);
                }
            }

            BotProfile spiteful = Tier("normal").Copy();
            spiteful.BonusWorth = new List<KeyValuePair<BonusKind, double>>
            {
                new KeyValuePair<BonusKind, double>(kinds[0], -1.0),
            };
            Assert.That(
                spiteful.Problems(),
                Is.EqualTo(new List<string> { "bot: bonus_worth must be of kinds there are, none negative" }));
        }

        /// <summary>
        /// The refuge reads what the bot has seen over a window of its own, and marks a zone
        /// down by the water it saw rise there (BotRefuge): neither is ever nothing.
        /// </summary>
        [Test]
        public void TheRefugeReadsAWindowOfWhatWasSeen()
        {
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(tier);
                Assert.That(profile.RefugeWindowS, Is.GreaterThan(0.0), tier + ": a window to compare across");
                Assert.That(profile.RefugeRiseS, Is.GreaterThan(0.0), tier + ": a rise seen counts");
            }
        }

        /// <summary>
        /// A bot spars only while the ship is level: its whole spar margin with every deck dry,
        /// less as they go under, none once spar_until of them are — and none at all for a
        /// spar_until of nothing.
        /// </summary>
        [Test]
        public void TheSparMarginFadesAsTheShipGoesUnder()
        {
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(tier);
                double full = profile.SparMarginM;
                double until = profile.SparUntil;
                Assert.That(until, Is.GreaterThan(0.0), tier + ": it spars until some of the ship is under");
                Assert.That(profile.SparMargin(0.0, 0.0), Is.EqualTo(full), tier + ": dry, the whole margin");
                Assert.That(profile.SparMargin(until * 0.5, 0.0), Is.EqualTo(full * 0.5).Within(1e-9), tier);
                Assert.That(profile.SparMargin(until, 0.0), Is.EqualTo(0.0), tier + ": from spar_until, none");
                Assert.That(profile.SparMargin(1.0, 0.0), Is.EqualTo(0.0), tier);
            }

            BotProfile never = Tier("normal").Copy();
            never.SparUntil = 0.0;
            Assert.That(never.SparMargin(0.0, 0.0), Is.EqualTo(0.0), "spar_until 0: it never spars");
        }

        /// <summary>
        /// A bot spars only while the match is young too: its whole margin as it goes live,
        /// half of it halfway through spar_for_s, none from spar_for_s on with nothing flooded
        /// — and the nearer of the two fades counts.
        /// </summary>
        [Test]
        public void TheSparMarginFadesAsTheMatchGoesOn()
        {
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(tier);
                double full = profile.SparMarginM;
                double sparFor = profile.SparForS;
                Assert.That(sparFor, Is.GreaterThan(0.0), tier + ": it spars for a while from going live");
                Assert.That(profile.SparMargin(0.0, sparFor * 0.5), Is.EqualTo(full * 0.5).Within(1e-9), tier);
                Assert.That(profile.SparMargin(0.0, sparFor), Is.EqualTo(0.0), tier + ": from spar_for_s, none");
                Assert.That(profile.SparMargin(0.0, sparFor * 4.0), Is.EqualTo(0.0), tier);
                double under = profile.SparUntil * 0.25;
                Assert.That(
                    profile.SparMargin(under, sparFor * 0.5), Is.EqualTo(full * 0.5).Within(1e-9), tier + ": the nearer");
                Assert.That(
                    profile.SparMargin(profile.SparUntil * 0.75, sparFor * 0.5),
                    Is.EqualTo(full * 0.25).Within(1e-9),
                    tier);
                Assert.That(profile.HuntAtSeats, Is.GreaterThanOrEqualTo(2), tier + ": the last two hunt each other");
            }
        }

        [Test]
        public void BotsThinkLessOftenOnlyPastTheSmallTitanicsZones()
        {
            // A think on the traced Titanic costs many times one on a small ship (#410): past
            // big_ship_zones a tier thinks every big_ship_think_period, twice its own; the
            // steamer's and the Small Titanic's bots think as ever.
            BrawlRules rules = TestData.Rules();
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(tier);
                Assert.That(profile.BigShipThinkPeriod, Is.EqualTo(profile.ThinkPeriod * 2), tier);
                Assert.That(
                    ReferenceEquals(profile.ForShip(profile.BigShipZones), profile), Is.True, tier + " at the line");
                BotProfile big = profile.ForShip(profile.BigShipZones + 1);
                Assert.That(big.ThinkPeriod, Is.EqualTo(profile.BigShipThinkPeriod), tier + " past it");
                Assert.That(profile.ThinkPeriod, Is.Not.EqualTo(big.ThinkPeriod), tier + "'s own left as it was");
                foreach (string ship in new[] { "steamer", "small_titanic" })
                {
                    ShipLayout layout = TestData.Layout(ship);
                    int zones = new WalkGraph(layout, TestData.Surfaces(layout), rules).ZoneCount();
                    Assert.That(
                        ReferenceEquals(profile.ForShip(zones), profile),
                        Is.True,
                        tier + " on " + ship + "'s " + zones + " zones");
                }
            }
        }
    }
}
