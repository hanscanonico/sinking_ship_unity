using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The game's Data is its own; the reference's (sim/Core.Tests/Reference) is the Godot
    /// game's data/ as make export-data wrote it, frozen, which the tests held to the Godot
    /// game's answers read ([Reference]). The two part only where this game chose to, each
    /// listed here: a file the game dropped, a ship it reworked, a file whose numbers it recast
    /// whole, a field the game's files no longer hold, a field only the game's files hold, and
    /// a field whose value the game set its own. Any other change to one is a change to both,
    /// or the reference's tests no longer hold it.
    /// </summary>
    public class ReferenceDataTests
    {
        /// <summary>Files of the reference's the game no longer has.</summary>
        private static readonly string[] Dropped =
        {
            // The small Titanic, gone from the fleet; the reference keeps her for its goldens.
            "ships/small_titanic.json",
            "sinking/small_titanic_open_sea.json",
            // The survival match: every match is played for survival, so it is the default one.
            "match/survival.json",
        };

        /// <summary>
        /// Ships the game reworked, each its own from end to end: the barque, the freighter, the
        /// steamer and the trawler, whose spaces lead somewhere (the Rust game's ADR 0117), and
        /// the Titanic, her A-deck house roofed to its corners, her plain rooms furnished, her
        /// WCs in cubicles (its ADRs 0134, 0149 to 0151), and her emergency sets lasting the
        /// fleet's half hour, not the minute guessed when no hit ever reached her generators.
        /// The reference keeps them as they were
        /// for its goldens; the game's tests read the game's.
        /// </summary>
        private static readonly string[] Reworked =
        {
            "ships/barque.json",
            "ships/freighter.json",
            "ships/steamer.json",
            "ships/titanic.json",
            "ships/trawler.json",
        };

        /// <summary>
        /// Fields of the reference's files the game's no longer hold, by file: the rest of the
        /// file is the reference's, line for line. The loaders let each be where a file holds
        /// it (DataReader.Gone), so the reference still loads.
        /// </summary>
        private static readonly (string File, string[] Fields)[] Gone =
        {
            // The goal: every match is played for survival.
            ("match/default.json", new[] { "goal" }),
            // What only the battle royale's bots read: their clock, their hunt of the last seats and their search.
            ("bots/easy.json", new[] { "spar_for_s", "hunt_at_seats", "search_forget_s" }),
            ("bots/normal.json", new[] { "spar_for_s", "hunt_at_seats", "search_forget_s" }),
            ("bots/hard.json", new[] { "spar_for_s", "hunt_at_seats", "search_forget_s" }),
            // The sinking's timeline sent a page at a time: each player bakes her sinking (the Rust port's ADR 0118).
            ("net/server.json", new[] { "timeline_lead", "timeline_bytes_per_beat" }),
            // No ceiling on the bonuses aboard, and every one held adds the whole of what one gives (Rust ADR 0104).
            ("rules/bonuses.json", new[] { "most_aboard" }),
            ("bonuses/double_life.json", new[] { "stack_share" }),
            ("bonuses/high_jump.json", new[] { "stack_share" }),
            ("bonuses/steady.json", new[] { "stack_share" }),
            ("bonuses/strong_arms.json", new[] { "stack_share" }),
            ("bonuses/sure_footing.json", new[] { "stack_share" }),
        };

        /// <summary>What the six powers added to every bonus kind's file that the reference's kinds have not.</summary>
        private static readonly string[] Powers =
        {
            "pace_mult", "tackle_share", "tackle_from", "kick_mult", "undertow_reach", "swim_pace_mult", "shove_mult",
            "shove_stagger", "knocks_loose", "finds",
        };

        /// <summary>What the powers added to every bot tier's file that the reference's tiers have not.</summary>
        private static readonly string[] BotsAdded =
        {
            "finder_range_share", "bonus_nearer_m", "bonus_by_it_m",
        };

        /// <summary>
        /// Fields the game's files hold that the reference's do not, by file: each read where a
        /// file holds it, its default kept where not (DataReader.Has), or the value the reference
        /// plays (DataReader.Added), so the reference still loads and plays as it did.
        /// </summary>
        private static readonly (string File, string[] Fields)[] Added =
        {
            // The makings at once of a server that bakes apart from its beat; quick games' ships
            // in turn, a room's time of day, and the heavy ships' rooms at most (the Rust port's
            // protocol 14 and ADR 0129).
            ("net/server.json", new[] { "max_bakes", "quick_ships", "time_of_day", "heavy_ships", "max_heavy_rooms" }),
            // Fine steps for fast bodies (the Rust game's ADR 0110, its numbers in the data by its
            // #117); scrambling up steep faces and catching railings and deck edges (its ADR 0106;
            // its pull-up's numbers moved into the data by its #117), read as the reference plays
            // where a file has none (DataReader.Added), the rules off.
            (
                "rules/brawl.json",
                new[]
                {
                    "fast_radii", "fine_step",
                    "scramble_and_hang", "scramble_pace_low", "scramble_pace_high", "scramble_drain", "hang_slide",
                    "hang_reach", "hang_speed", "hang_drain", "pull_up_press", "pull_up_onto",
                }
            ),
            // The bots tell up the slope from across it as they scramble and hang (ADR 0106).
            ("bots/easy.json", new[] { "climb_across" }),
            ("bots/normal.json", new[] { "climb_across" }),
            ("bots/hard.json", new[] { "climb_across" }),
            // Loose bonuses: on her open decks, knocked out of hands, dropped going out, spilled by
            // her events, afloat alongside her (Rust ADR 0104, 0105); settling once knocked loose
            // (Rust ADR 0113).
            (
                "rules/bonuses.json",
                new[]
                {
                    "deck_spots", "knocked_loose", "knock_flight", "loose_settle", "loser_waits", "knocker_waits",
                    "drop_on_out", "spill_funnel", "spill_parted", "spill_pour", "spill_gave_way", "spill_cargo",
                    "spill_most", "spill_spread", "spill_lift", "parted_from", "spill_along_near", "spill_along_far",
                    "deck_clear", "aground_depth", "fall_lift", "finder_seat_range", "sea_from", "sea_least", "sea_off",
                    "sea_drift", "adrift_at",
                }
            ),
            // Steady keeps one a shove would knock loose (Rust ADR 0139).
            ("bonuses/double_life.json", new[] { "keeps_held" }),
            ("bonuses/high_jump.json", new[] { "keeps_held" }),
            ("bonuses/steady.json", new[] { "keeps_held" }),
            ("bonuses/strong_arms.json", new[] { "keeps_held" }),
            ("bonuses/sure_footing.json", new[] { "keeps_held" }),
            // Bots swim for a bonus afloat (Rust ADR 0105), and give up one they get no nearer (Rust ADR 0113).
            ("bots/easy.json", new[] { "bonus_swim_m", "bonus_give_up_s", "bonus_forsake_s" }),
            ("bots/normal.json", new[] { "bonus_swim_m", "bonus_give_up_s", "bonus_forsake_s" }),
            ("bots/hard.json", new[] { "bonus_swim_m", "bonus_give_up_s", "bonus_forsake_s" }),
            // The six passive powers (Rust ADR 0109) and Undertow's swim (Rust ADR 0142), none in
            // any kind of the reference's.
            ("bonuses/double_life.json", Powers),
            ("bonuses/high_jump.json", Powers),
            ("bonuses/steady.json", Powers),
            ("bonuses/strong_arms.json", Powers),
            ("bonuses/sure_footing.json", Powers),
            // The bots' distances for a bonus in the data (Rust #117); a Finder widens their range
            // (Rust ADR 0111).
            ("bots/easy.json", BotsAdded),
            ("bots/normal.json", BotsAdded),
            ("bots/hard.json", BotsAdded),
            // A match's length follows her sinking, from half to half again (the Rust game's ADR 0146).
            ("rules/sink_pacing.json", new[] { "length_least", "length_most" }),
            // Her parting spends her emergency power, so her emergency sets may last the fleet's
            // half hour and her lights still fail as she breaks.
            ("physics/sea.json", new[] { "parting_spends_emergency" }),
        };

        /// <summary>
        /// Fields both hold whose value is the game's own, by file: the reference keeps the
        /// Godot game's, which its tests are held to.
        /// </summary>
        private static readonly (string File, string[] Fields)[] Own =
        {
            // A steady supply of bonuses: the first 8 s in, then every 15 s give or take 5 (Rust ADR
            // 0104); and the six passive powers' kinds among them, as likely as the rest (Rust ADR 0109).
            ("rules/bonuses.json", new[] { "kinds", "odds", "first", "interval", "jitter" }),
            // What the bots make of the powers' kinds (Rust ADR 0111).
            ("bots/easy.json", new[] { "bonus_worth" }),
            ("bots/normal.json", new[] { "bonus_worth" }),
            ("bots/hard.json", new[] { "bonus_worth" }),
        };

        /// <summary>
        /// Files whose numbers are all the game's own, recast whole: each still holds every
        /// field the reference's does (or lists it gone), and the reference keeps the Godot
        /// game's, which its tests are held to.
        /// </summary>
        private static readonly string[] Recast =
        {
            // Every scenario draws its wounds from realistic causes, one match in three has a
            // swell, a sinking too quick is drawn again, and the Titanic bakes five draws (the
            // Rust game's ADR 0146).
            "sinking/barque_coast.json",
            "sinking/barque_open_sea.json",
            "sinking/ferry_coast.json",
            "sinking/ferry_open_sea.json",
            "sinking/freighter_coast.json",
            "sinking/freighter_open_sea.json",
            "sinking/steamer_coast.json",
            "sinking/steamer_open_sea.json",
            "sinking/titanic_open_sea.json",
            "sinking/trawler_coast.json",
            "sinking/trawler_open_sea.json",
            "sinking/tug_coast.json",
            "sinking/tug_open_sea.json",
        };

        [Test]
        public void TheGamesDataIsTheReferencesButWhereItChoseToPart()
        {
            List<string> held = Files(TestData.ReferenceRoot);
            Assert.That(held.Count, Is.GreaterThan(40), "the reference's files");
            List<string> told = new List<string>();
            foreach (string file in held)
            {
                string game = Path.Combine(TestData.GameRoot, file);
                if (Array.IndexOf(Dropped, file) >= 0)
                {
                    if (System.IO.File.Exists(game))
                    {
                        told.Add(file + ": listed as dropped, yet the game's");
                    }

                    continue;
                }

                if (!System.IO.File.Exists(game))
                {
                    told.Add(file + ": the game has no such file, and it is not listed as dropped");
                    continue;
                }

                if (Array.IndexOf(Reworked, file) >= 0)
                {
                    if (Read(Path.Combine(TestData.ReferenceRoot, file)) == Read(game))
                    {
                        told.Add(file + ": listed as reworked, yet the reference's");
                    }

                    continue;
                }

                string referenceText = Read(Path.Combine(TestData.ReferenceRoot, file));
                string gameText = Read(game);
                if (Array.IndexOf(Recast, file) >= 0)
                {
                    foreach (string field in RootFields(referenceText))
                    {
                        if (!Holds(gameText, field) && Array.IndexOf(FieldsOf(Gone, file), field) < 0)
                        {
                            told.Add(file + ": recast, yet it lacks the reference's " + field);
                        }
                    }

                    continue;
                }

                foreach (string field in FieldsOf(Added, file))
                {
                    if (Holds(referenceText, field) || !Holds(gameText, field))
                    {
                        told.Add(file + ": " + field + " is listed as added, yet the reference's holds it or the game's does not");
                    }
                }

                foreach (string field in FieldsOf(Own, file))
                {
                    if (!Holds(referenceText, field) || !Holds(gameText, field))
                    {
                        told.Add(file + ": " + field + " is listed as the game's own, yet not in both");
                    }
                }

                foreach (string field in FieldsOf(Gone, file))
                {
                    if (Holds(gameText, field))
                    {
                        told.Add(file + ": " + field + " is listed as gone, yet the game's holds it");
                    }
                }

                string reference = Without(Without(referenceText, FieldsOf(Gone, file)), FieldsOf(Own, file));
                if (Commaless(Without(Without(gameText, FieldsOf(Own, file)), FieldsOf(Added, file))) != Commaless(reference))
                {
                    told.Add(file + ": the game's differs from the reference's but for its gone, added and own fields");
                }
            }

            foreach (string file in Recast)
            {
                if (!held.Contains(file))
                {
                    told.Add(file + ": listed as recast, yet no file of the reference's");
                }
            }

            foreach ((string file, string[] _) in Gone)
            {
                if (!held.Contains(file))
                {
                    told.Add(file + ": listed with gone fields, yet no file of the reference's");
                }
            }

            foreach ((string file, string[] _) in Added)
            {
                if (!held.Contains(file))
                {
                    told.Add(file + ": listed with added fields, yet no file of the reference's");
                }
            }

            foreach ((string file, string[] _) in Own)
            {
                if (!held.Contains(file))
                {
                    told.Add(file + ": listed with fields of the game's own, yet no file of the reference's");
                }
            }


            Assert.That(told, Is.Empty, string.Join("\n", told));
        }

        [Test]
        public void ATestReadsTheGamesData()
        {
            Assert.That(TestData.OnReference, Is.False);
            Assert.That(TestData.Root, Is.EqualTo(TestData.GameRoot));
        }

        [Test]
        [Reference]
        public void AReferenceTestReadsTheReferencesOnEveryThreadItStarts()
        {
            Assert.That(TestData.Root, Is.EqualTo(TestData.ReferenceRoot));
            string elsewhere = Task.Run(() => TestData.Root).Result;
            Assert.That(elsewhere, Is.EqualTo(TestData.ReferenceRoot), "a task it starts");
            Assert.That(TestData.Layout("small_titanic").ResourceName, Is.EqualTo("small_titanic"), "a ship only the reference has");
        }

        [Test]
        public void AGameTestLoadsFromTheReferenceOnlyWithinFromReference()
        {
            ShipLayout small = TestData.FromReference(() => TestData.Layout("small_titanic"));
            Assert.That(small.ResourceName, Is.EqualTo("small_titanic"));
            Assert.That(TestData.Root, Is.EqualTo(TestData.GameRoot), "and the game's again after");
            Assert.That(System.IO.File.Exists(Path.Combine(TestData.Root, "ships", "small_titanic.json")), Is.False);
        }

        /// <summary>
        /// Outside the reference every match is played for survival, and a fixture's sinking is
        /// held so that a match of one plays on; within it, the battle royale's end, on the
        /// fixture as it is.
        /// </summary>
        [Test]
        public void AGameTestPlaysSurvivalOnAHeldFixture()
        {
            MatchConfig config = TestData.Config(1);
            Assert.That(config.LastStanding, Is.False);
            Assert.That(config.Scenario.Keyframes[config.Scenario.Keyframes.Count - 1].At, Is.EqualTo(TestData.HeldSeconds));
            MatchSim sim = MatchSim.Create(config);
            Sims.Step(sim, Ticks.Rate);
            Assert.That(sim.IsOver(), Is.False, "a lone seat plays on");
            Assert.That(MatchSim.Create(TestData.ConfigOver(1, TestData.Calm())).Schedule.EndTick(), Is.EqualTo(Ticks.FromSeconds(TestData.HeldSeconds)));
        }

        [Test]
        [Reference]
        public void AReferenceTestPlaysTheReferencesRules()
        {
            MatchConfig config = TestData.Config(1);
            Assert.That(config.LastStanding, Is.True, "the battle royale's end");
            Assert.That(config.Scenario.Keyframes.Count, Is.EqualTo(1), "calm as the Godot game's fixture is");
            Assert.That(TestData.AsReference(MatchConfig.FromRules(TestData.MatchRules(), 1)).LastStanding, Is.True);
        }

        /// <summary>Every field a list names for a file, from each of its entries for it (one a change).</summary>
        private static string[] FieldsOf((string File, string[] Fields)[] listed, string file)
        {
            List<string> found = new List<string>();
            foreach ((string named, string[] fields) in listed)
            {
                if (named == file)
                {
                    found.AddRange(fields);
                }
            }

            return found.ToArray();
        }

        /// <summary>
        /// A file's text with no comma ending a line: the field before one taken out of the end of
        /// an object loses its own, which tells nothing of the two files' numbers.
        /// </summary>
        private static string Commaless(string text)
        {
            string[] lines = text.Split('\n');
            for (int at = 0; at < lines.Length; at++)
            {
                lines[at] = lines[at].TrimEnd(',');
            }

            return string.Join("\n", lines);
        }

        /// <summary>The fields of a file's root object, as the export writes them: one a line, indented once.</summary>
        private static List<string> RootFields(string text)
        {
            List<string> fields = new List<string>();
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith("  \"", StringComparison.Ordinal) && !line.StartsWith("   ", StringComparison.Ordinal))
                {
                    int end = line.IndexOf('"', 3);
                    if (end > 3)
                    {
                        fields.Add(line.Substring(3, end - 3));
                    }
                }
            }

            return fields;
        }

        /// <summary>Whether a file's root object holds a field, as the export writes one: a line, indented once.</summary>
        private static bool Holds(string text, string field)
        {
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith("  \"" + field + "\": ", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A file's text less the lines of some fields of its root object, as the export writes them: one a line, indented once.</summary>
        private static string Without(string text, string[] fields)
        {
            if (fields.Length == 0)
            {
                return text;
            }

            StringBuilder kept = new StringBuilder();
            foreach (string line in text.Split('\n'))
            {
                bool gone = false;
                foreach (string field in fields)
                {
                    gone = gone || line.StartsWith("  \"" + field + "\": ", StringComparison.Ordinal);
                }

                if (!gone)
                {
                    kept.Append(line).Append('\n');
                }
            }

            return kept.ToString(0, kept.Length - 1);
        }

        private static string Read(string path) => System.IO.File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n");

        private static List<string> Files(string root)
        {
            List<string> found = new List<string>();
            foreach (string path in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories))
            {
                found.Add(path.Substring(root.Length).Replace('\\', '/').TrimStart('/'));
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }
    }
}
