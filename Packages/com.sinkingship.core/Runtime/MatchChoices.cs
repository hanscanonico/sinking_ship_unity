using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SinkingShip.Core.Data;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// What a player picks before a match (GLOSSARY): ship, seats, bot tier, seed, pace, goal
    /// and bonuses, whether they play it or only watch it, and, from the command line only,
    /// scenario and hit. A choice left unmade means the match data's, and this is the only
    /// place that fills the data's value in. The menu and the command line both start here; it
    /// answers for itself against the match rules — its Problems(), and the Config() it makes —
    /// and resolves the same choices to the same config every time: it never draws a seed
    /// (D13). Each entry point fills a blank seed its own way before asking for a config: the
    /// command line with its default, the menu with the seed its next match drew ahead.
    ///
    /// The Godot game finds the test fixtures a tool may name — the explicit hits, a scenario's
    /// file, the test-only ships — in its own project; the sim has no project, so the folder
    /// they lie in is given (Fixtures), no choice of the match's and in no replay; with none
    /// given no hit is found by name and no test-only ship plays. And a file a choice names
    /// is a path to its JSON, where the Godot game's is a res:// path.
    /// </summary>
    public sealed class MatchChoices
    {
        /// <summary>The goals by name (MatchRules.MatchGoal), as --goal and the menu's Survival name them.</summary>
        public const string LastStanding = "last_standing";
        public const string Survival = "survival";

        /// <summary>The goals' names, in the order of their numbers.</summary>
        public static readonly IReadOnlyList<string> Goals = new[] { LastStanding, Survival };

        /// <summary>
        /// The explicit hits a tool can name (--hit=NAME): the test fixtures', each a ship's
        /// NAME_HIT or any ship's HIT, under the fixtures' folder.
        /// </summary>
        public const string Hits = "sinking/hits";

        /// <summary>
        /// The pace a player's match starts on — the menu's Fast sinking, and `make run`'s —
        /// unless they ask for the fast one: paced, her slow, realistic pace (Q20, amended
        /// 2026-10-26; fast from 2026-10-22 until then). Fast starts paced as well: the tools
        /// play the clock their transcripts are timed on.
        /// </summary>
        public const bool PlayersFast = false;

        /// <summary>A ship of the Fleet, or a test-only one, by name; empty for the match data's.</summary>
        public string Ship = "";

        /// <summary>The seat count; 0 for the match data's.</summary>
        public int Seats = 0;

        /// <summary>A BotProfile under Data/bots/, by file name; empty for the match data's.</summary>
        public string BotTier = "";

        /// <summary>The seed as typed: a whole number of 0 or more, or blank for one still to be drawn.</summary>
        public string SeedText = "";

        /// <summary>Her sinking on the match data's fast_clock (MatchConfig.Quickened).</summary>
        public bool Fast = false;

        /// <summary>What the match is played for, by name (Goals); empty for the match data's.</summary>
        public string Goal = "";

        /// <summary>
        /// Whether bonuses come aboard (#307) as the match data's bonus rules bring them — the
        /// menu's Bonuses, ticked —, or none at all, in either goal: on unless the player or the
        /// command line turns them off, for a player and a tool alike.
        /// </summary>
        public bool Bonuses = true;

        /// <summary>
        /// One of a ship's scenarios by name (steamer_coast), whose ship it names when Ship
        /// does not, or a test fixture's by the path of its file; empty for her open sea. The
        /// command line's only.
        /// </summary>
        public string Scenario = "";

        /// <summary>
        /// An explicit hit to strike her with, past the must-sink rule (§5b.1): its file, or its
        /// name among Hits — hers before any ship's; empty for the must-sink rule's. The
        /// command line's only.
        /// </summary>
        public string Hit = "";

        /// <summary>
        /// Whether the match is only watched (GLOSSARY: Watch): nobody plays it, bots take every
        /// seat, the local seat's with them — the menu's Watch rather than its Play. Never her
        /// sinking's: two matches that differ only in it sink alike.
        /// </summary>
        public bool Watch = false;

        /// <summary>
        /// The folder the test fixtures lie in — its ships the fleet's test-only ones, its
        /// sinking/hits the hits a tool names; empty for none. No choice of the match's.
        /// </summary>
        public string Fixtures = "";

        /// <summary>
        /// The ships and scenarios these choices have asked the fleet for, by name, kept by them
        /// and by every copy of them: the Godot game's loader hands out one ship a file, so two
        /// configs of the same choices play the very same ship (MatchConfig.ShareSinking).
        /// </summary>
        private Dictionary<string, ShipLayout?> _layouts = new Dictionary<string, ShipLayout?>();
        private Dictionary<string, SinkScenario?> _scenarios = new Dictionary<string, SinkScenario?>();

        /// <summary>
        /// Every choice by its name, in the order they are declared: what a copy copies and a
        /// replay keeps (ReplayFile) — where the Godot game lists its script's variables.
        /// </summary>
        public List<KeyValuePair<string, object>> Fields()
        {
            return new List<KeyValuePair<string, object>>
            {
                new KeyValuePair<string, object>("ship", Ship),
                new KeyValuePair<string, object>("seats", Seats),
                new KeyValuePair<string, object>("bot_tier", BotTier),
                new KeyValuePair<string, object>("seed_text", SeedText),
                new KeyValuePair<string, object>("fast", Fast),
                new KeyValuePair<string, object>("goal", Goal),
                new KeyValuePair<string, object>("bonuses", Bonuses),
                new KeyValuePair<string, object>("scenario", Scenario),
                new KeyValuePair<string, object>("hit", Hit),
                new KeyValuePair<string, object>("watch", Watch),
            };
        }

        /// <summary>
        /// Makes the choice called a name a value; false, and nothing made, for a name there is
        /// no choice of or a value of another kind than that choice's.
        /// </summary>
        public bool Set(string field, object value)
        {
            switch (field)
            {
                case "ship" when value is string text:
                    Ship = text;
                    return true;
                case "seats" when value is int whole:
                    Seats = whole;
                    return true;
                case "seats" when value is long wide && wide >= int.MinValue && wide <= int.MaxValue:
                    Seats = (int)wide;
                    return true;
                case "bot_tier" when value is string text:
                    BotTier = text;
                    return true;
                case "seed_text" when value is string text:
                    SeedText = text;
                    return true;
                case "fast" when value is bool flag:
                    Fast = flag;
                    return true;
                case "goal" when value is string text:
                    Goal = text;
                    return true;
                case "bonuses" when value is bool flag:
                    Bonuses = flag;
                    return true;
                case "scenario" when value is string text:
                    Scenario = text;
                    return true;
                case "hit" when value is string text:
                    Hit = text;
                    return true;
                case "watch" when value is bool flag:
                    Watch = flag;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>A copy of these choices with a text for their seed — blank to draw a new one.</summary>
        public MatchChoices WithSeed(string text)
        {
            MatchChoices copy = new MatchChoices();
            foreach (KeyValuePair<string, object> field in Fields())
            {
                copy.Set(field.Key, field.Value);
            }

            copy.Fixtures = Fixtures;
            copy._layouts = _layouts;
            copy._scenarios = _scenarios;
            copy.SeedText = text;
            return copy;
        }

        /// <summary>
        /// Whether these choices and others shape the same sinking under the match rules: the
        /// same ship, scenario, hit and pace — whatever their seeds, seats, tiers, goals and
        /// bonuses: bonuses never touch her sinking (D7).
        /// </summary>
        public bool SinksAlike(MatchChoices other, MatchRules matchRules)
        {
            return ShipName(matchRules) == other.ShipName(matchRules)
                && Scenario == other.Scenario
                && Hit == other.Hit
                && Fast == other.Fast;
        }

        /// <summary>
        /// The ship they play on, by name: the one chosen, else the scenario's, else the match
        /// rules'.
        /// </summary>
        public string ShipName(MatchRules matchRules)
        {
            if (Ship.Length != 0)
            {
                return Ship;
            }

            string ofScenario = FleetOf(matchRules).ShipOf(Scenario);
            return ofScenario.Length != 0 ? ofScenario : Fleet.NameOf(matchRules.Ship!);
        }

        /// <summary>
        /// These choices with every unmade one but the seed made as the match rules make it:
        /// the data's ship (or the scenario's), seats — as near the data's as she takes —, bot
        /// tier and goal — what the menu starts from.
        /// </summary>
        public MatchChoices Filled(MatchRules matchRules)
        {
            MatchChoices full = WithSeed(SeedText);
            full.Ship = ShipName(matchRules);
            if (Seats == 0)
            {
                full.Seats = matchRules.Seats;
                ShipLayout? layout = Layout(matchRules, full.Ship);
                if (layout != null)
                {
                    full.Seats = layout.SeatsNear(matchRules.Seats);
                }
            }

            if (BotTier.Length == 0)
            {
                full.BotTier = matchRules.BotTier;
            }

            if (Goal.Length == 0)
            {
                full.Goal = Goals[(int)matchRules.Goal];
            }

            return full;
        }

        /// <summary>
        /// Every reason these choices make no match under the match rules; empty when they
        /// make one. A blank seed is no problem: it is one still to be drawn.
        /// </summary>
        public List<string> Problems(MatchRules matchRules)
        {
            List<string> found = new List<string>();
            string named = ShipName(matchRules);
            ShipLayout? layout = Layout(matchRules, named);
            if (layout == null)
            {
                found.Add("ship: no ship called " + named + "; the fleet has " + FleetNames(matchRules));
            }
            else if (Seats != 0 && (Seats < layout.MinSeats || Seats > layout.MaxSeats))
            {
                found.Add(
                    "seats: " + named + " takes " + Whole(layout.MinSeats) + " to " + Whole(layout.MaxSeats)
                    + " seats, not " + Whole(Seats));
            }

            if (Scenario.Length != 0
                && (Setting(matchRules) == null || (!IsFile(Scenario) && FleetOf(matchRules).ShipOf(Scenario) != named)))
            {
                found.Add("scenario: " + Scenario + " is no scenario of " + named);
            }

            if (Hit.Length != 0 && HitOf(matchRules, named) == null)
            {
                found.Add("hit: " + Hit + " is not an IcebergHit");
            }

            if (Goal.Length != 0 && !Contains(Goals, Goal))
            {
                found.Add("goal: " + Goal + " is no goal; one of " + string.Join(", ", Goals));
            }

            found.AddRange(SeedProblems());
            return found;
        }

        /// <summary>
        /// Why the seed as typed is no seed — not a whole number of 0 or more —; empty when it
        /// is one or is blank. What the command line's paths that play the seed alone (the
        /// server, the benches) refuse it on.
        /// </summary>
        public List<string> SeedProblems()
        {
            string typed = SeedText.Trim();
            if (typed.Length == 0 || SeedNumber() >= 0)
            {
                return new List<string>();
            }

            return new List<string> { "seed: " + typed + " is not a whole number of 0 or more" };
        }

        /// <summary>The seed as a number; -1 when it is blank, or no seed (SeedProblems).</summary>
        public long SeedNumber()
        {
            string typed = SeedText.Trim();
            if (!long.TryParse(typed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number)
                || number < 0)
            {
                return -1;
            }

            return number;
        }

        /// <summary>
        /// The match these choices make under the match rules: every unmade choice the
        /// data's, and its bonus rules too, unless bonuses are off — then it has none, and no
        /// bonus ever comes —, and no seat played locally when they only watch. baked, when
        /// given, is the sinking they make, made already for another match drawn on choices
        /// that sink alike (SinksAlike): played as it is, so the two share its bake. Asking
        /// for one while they have problems, or before their seed is filled in, is an error,
        /// and null.
        /// </summary>
        public MatchConfig? Config(MatchRules matchRules, SinkScenario? baked = null)
        {
            List<string> found = Problems(matchRules);
            if (SeedText.Trim().Length == 0)
            {
                found.Add("seed: blank, still to be drawn");
            }

            if (found.Count != 0)
            {
                return null;
            }

            MatchChoices full = Filled(matchRules);
            ShipLayout layout = Layout(matchRules, full.Ship)!;
            SinkScenario sinking = matchRules.Sinking!;
            if (!ReferenceEquals(layout, matchRules.Ship))
            {
                sinking = OpenSeaOf(matchRules, full.Ship)!;
            }

            if (Scenario.Length != 0)
            {
                sinking = Setting(matchRules)!;
            }

            if (Hit.Length != 0)
            {
                sinking = sinking.Copy();
                sinking.ExplicitHit = HitOf(matchRules, full.Ship);
            }

            if (Fast)
            {
                sinking = MatchConfig.Quickened(sinking, matchRules.FastClock)!;
            }

            if (baked != null)
            {
                sinking = baked;
            }

            MatchConfig made = new MatchConfig(
                matchRules.DataRoot,
                SeedNumber(),
                full.Seats,
                matchRules.Rules!,
                layout,
                sinking,
                Ticks.FromSeconds(matchRules.Countdown));
            made.Humans = Watch ? 0 : matchRules.Humans;
            made.BotTier = full.BotTier;
            made.Goal = (MatchRules.MatchGoal)IndexOf(Goals, full.Goal);
            made.BonusRules = Bonuses ? matchRules.BonusRules : null;
            return made;
        }

        /// <summary>The fleet of the match rules' Data folder, its test-only ships the fixtures'.</summary>
        private Fleet FleetOf(MatchRules matchRules)
        {
            return new Fleet(matchRules.DataRoot, Fixtures.Length != 0 ? Path.Combine(Fixtures, Fleet.Ships) : null);
        }

        /// <summary>
        /// The ship called a name: the match rules' own when it is hers, else the
        /// Fleet's; null when there is none.
        /// </summary>
        private ShipLayout? Layout(MatchRules matchRules, string named)
        {
            if (named == Fleet.NameOf(matchRules.Ship!))
            {
                return matchRules.Ship;
            }

            if (!_layouts.TryGetValue(named, out ShipLayout? layout))
            {
                layout = FleetOf(matchRules).Layout(named);
                _layouts[named] = layout;
            }

            return layout;
        }

        /// <summary>The open-sea scenario of the ship called a name, the fleet's, asked once.</summary>
        private SinkScenario? OpenSeaOf(MatchRules matchRules, string named)
        {
            string key = named + Fleet.OpenSea;
            if (!_scenarios.TryGetValue(key, out SinkScenario? sinking))
            {
                sinking = FleetOf(matchRules).Scenario(named);
                _scenarios[key] = sinking;
            }

            return sinking;
        }

        /// <summary>
        /// The scenario's sinking: one of the Fleet's by name, or a test fixture's by its file's
        /// path — an authored roll (the fixtures' sinking/rolling_over.json) a capture stages
        /// her on to look at her faces (SH32), never a match's.
        /// </summary>
        private SinkScenario? Setting(MatchRules matchRules)
        {
            if (_scenarios.TryGetValue(Scenario, out SinkScenario? sinking))
            {
                return sinking;
            }

            if (!IsFile(Scenario))
            {
                sinking = FleetOf(matchRules).Setting(Scenario);
            }
            else if (File.Exists(Scenario))
            {
                JsonValue value = Json.Parse(File.ReadAllText(Scenario));
                if (DataReader.ClassOf(value) == "SinkScenario")
                {
                    string root = Fixtures.Length != 0 ? Fixtures : matchRules.DataRoot;
                    sinking = SinkingLoaders.ReadSinkScenario(value, Scenario, new DataFiles(root));
                }
            }

            _scenarios[Scenario] = sinking;
            return sinking;
        }

        /// <summary>
        /// The hit's IcebergHit: the file it gives, or by name one of Hits — the ship's own
        /// called a name, her fleet ship's for a test-only one (titanic_britannic strikes as
        /// titanic), then any ship's.
        /// </summary>
        private IcebergHit? HitOf(MatchRules matchRules, string named)
        {
            string path = Hit;
            if (!Hit.Contains("/"))
            {
                if (Fixtures.Length == 0)
                {
                    return null;
                }

                foreach (string owner in new[] { named, FleetOf(matchRules).ShipOf(named), "" })
                {
                    path = Path.Combine(Fixtures, Hits, (owner.Length == 0 ? Hit : owner + "_" + Hit) + ".json");
                    if (File.Exists(path))
                    {
                        break;
                    }
                }
            }

            if (!File.Exists(path))
            {
                return null;
            }

            JsonValue value = Json.Parse(File.ReadAllText(path));
            if (DataReader.ClassOf(value) != "IcebergHit")
            {
                return null;
            }

            return SinkingLoaders.ReadIcebergHit(value, path);
        }

        /// <summary>Whether a scenario is named by its file's path, not by its name in the fleet.</summary>
        private static bool IsFile(string scenario)
        {
            return scenario.EndsWith(".json", StringComparison.Ordinal);
        }

        private string FleetNames(MatchRules matchRules)
        {
            return string.Join(", ", FleetOf(matchRules).Names());
        }

        private static string Whole(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static bool Contains(IReadOnlyList<string> names, string name)
        {
            return IndexOf(names, name) >= 0;
        }

        private static int IndexOf(IReadOnlyList<string> names, string name)
        {
            for (int index = 0; index < names.Count; index++)
            {
                if (names[index] == name)
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
