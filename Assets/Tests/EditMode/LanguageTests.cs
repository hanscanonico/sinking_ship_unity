using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The language the game speaks (Language, PoCatalog, UiWords' documents): the .po reader,
    /// the lookups and their fallback to English, the patterns filled in with their
    /// placeholders kept, the choice of language as the Godot game makes it, and every text the
    /// code and the documents ask for found in the French and the Spanish catalogs — the Godot
    /// game's, or this port's own words beside them.
    /// </summary>
    public class LanguageTests
    {
        private static readonly string Root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
        private static readonly string DataRoot = Path.Combine(Root, "Data");
        private static readonly string[] Spoken = { "fr", "es" };

        /// <summary>What a document writes that is no msgid: the game's name, and the fold whose line the code words (MenuText.Fold).</summary>
        private static readonly string[] Unworded = { "Last One Dry", "+ Custom match" };

        private static readonly Regex Placeholder = new Regex(@"%(?:\.\d+f|[sd%])");

        [TearDown]
        public void English()
        {
            Language.Reset();
        }

        [Test]
        public void TheReaderReadsEntriesContextsRunOnStringsAndEscapes()
        {
            PoCatalog catalog = PoCatalog.Parse(
                "# a comment\n"
                + "msgid \"\"\nmsgstr \"\"\n\"Language: fr\\n\"\n\n"
                + "msgid \"Play\"\nmsgstr \"Jouer\"\n\n"
                + "msgctxt \"replay\"\nmsgid \"Play\"\nmsgstr \"Lecture\"\n\n"
                + "msgid \"\"\n\"Two \"\n\"lines\\n%s\"\nmsgstr \"Deux \"\n\"lignes\\n%s\"\n\n"
                + "msgid \"Say \\\"hi\\\"\"\nmsgstr \"Dis « salut » \\\\\"\n\n"
                + "msgid \"Untranslated\"\nmsgstr \"\"\n\n"
                + "msgid \"%d seat\"\nmsgid_plural \"%d seats\"\nmsgstr[0] \"%d joueur\"\nmsgstr[1] \"%d joueurs\"\n");
            Assert.That(catalog.Find("Play"), Is.EqualTo("Jouer"));
            Assert.That(catalog.Find("Play", "replay"), Is.EqualTo("Lecture"), "a msgctxt tells two uses apart");
            Assert.That(catalog.Find("Two lines\n%s"), Is.EqualTo("Deux lignes\n%s"), "a string run over several lines");
            Assert.That(catalog.Find("Say \"hi\""), Is.EqualTo("Dis « salut » \\"));
            Assert.That(catalog.Find("Untranslated"), Is.Null, "an empty msgstr is no translation");
            Assert.That(catalog.Find(""), Is.Null, "the header is no entry");
            Assert.That(catalog.Find("%d seat"), Is.EqualTo("%d joueur"), "a plural keeps its first form");
            Assert.That(catalog.Count, Is.EqualTo(5));
        }

        [Test]
        public void AMissingTextStaysEnglish()
        {
            Assert.That(Language.T("Play"), Is.EqualTo("Play"), "nothing loaded is English");
            Language.Use("fr", DataRoot);
            Assert.That(Language.T("Play"), Is.EqualTo("Jouer"));
            Assert.That(Language.T("No such words anywhere"), Is.EqualTo("No such words anywhere"));
            Assert.That(Language.T("Play", "no such context"), Is.EqualTo("Play"));
            Assert.That(Language.T(""), Is.Empty);
            Language.Use("en", DataRoot);
            Assert.That(Language.T("Play"), Is.EqualTo("Play"));
        }

        [Test]
        public void APatternIsFilledInWithItsPlaceholdersInOrder()
        {
            Assert.That(Language.Format("%s — %s of %d", "Overboard", "4th", 6), Is.EqualTo("Overboard — 4th of 6"));
            Assert.That(Language.Format("Seed %d", 1701L), Is.EqualTo("Seed 1701"));
            Assert.That(Language.Format("%.0f%% of her", 41.6), Is.EqualTo("42% of her"));
            Assert.That(Language.Format("%.0f%% of her", "41"), Is.EqualTo("41% of her"), "a number given written stands");
            Assert.That(Language.Format("100% sure"), Is.EqualTo("100% sure"), "a lone % is a %");
            Language.Use("fr", DataRoot);
            Assert.That(Language.F("Seats left %d / %d", 3, 8), Is.EqualTo("Encore en lice 3 / 8"));
            Assert.That(Language.F("%s shoved %s into the sea", "Bot 1", "Vous"), Is.EqualTo("Bot 1 a poussé Vous à la mer"));
            Assert.That(Language.Format("%.1f", 2.5), Is.EqualTo("2,5"), "the decimal mark is the language's");
        }

        [Test]
        public void TheLanguageIsTheRunsThenTheSavedThenTheSystems()
        {
            Assert.That(Language.Pick("fr_CA"), Is.EqualTo("fr"));
            Assert.That(Language.Pick("es-MX"), Is.EqualTo("es"));
            Assert.That(Language.Pick("de"), Is.EqualTo(Language.Source));
            Assert.That(Language.Pick(""), Is.EqualTo(Language.Source));
            Assert.That(Language.Chosen("es", "fr", "en"), Is.EqualTo("es"));
            Assert.That(Language.Chosen("", "fr", "es"), Is.EqualTo("fr"));
            Assert.That(Language.Chosen("", "", "es"), Is.EqualTo("es"));
            Assert.That(Language.Chosen("", "", "ja"), Is.EqualTo("en"));
            Assert.That(Language.Codes(), Is.EqualTo(new[] { "en", "fr", "es" }));
        }

        [Test]
        public void TheLanguageIsSavedWithTheOtherSettings()
        {
            string path = Path.Combine(Path.GetTempPath(), "language-settings-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                Assert.That(new GameSettings().language, Is.Empty, "the system's until the player picks one");
                GameSettings settings = new GameSettings { language = "es" };
                settings.Save(path);
                Assert.That(GameSettings.Read(path).language, Is.EqualTo("es"));
                new GameSettings { language = "klingon" }.Save(path);
                Assert.That(GameSettings.Read(path).language, Is.Empty, "a language not on offer is none");
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void TheRunsLanguageIsTakenFromTheCommandLine()
        {
            Assert.That(MatchArguments.Parse(new[] { "game.exe", "--language=fr" }).Language, Is.EqualTo("fr"));
            Assert.That(MatchArguments.Parse(new[] { "game.exe" }).Language, Is.Empty);
        }

        [Test]
        public void TheHudSpeaksFrench()
        {
            Language.Use("fr", DataRoot);
            Assert.That(HudText.SeatName(0), Is.EqualTo("Vous"));
            Assert.That(HudText.SeatName(3), Is.EqualTo("Bot 3"));
            Assert.That(HudText.Ordinal(1), Is.EqualTo("1er"));
            Assert.That(HudText.Ordinal(4), Is.EqualTo("4e"));
            Assert.That(HudText.Goal(), Is.EqualTo("Restez à bord tant qu'il flotte."));
            Assert.That(
                HudText.Spectating(PlayerState.Cause.Cold, 5, 8, 3),
                Is.EqualTo("À la mer — 5e sur 8   ·   par les yeux de Bot 3\nQ / E pour changer"));
            Assert.That(HudText.Controls(), Does.StartWith("WASD se déplacer  ·  Espace sauter  ·  F / clic gauche pousser  ·  Maj / clic droit tenir bon"));
            Assert.That(HudText.Climb(), Is.EqualTo("Maintenez W pour grimper"), "forward held, as the Godot game names it");
            Assert.That(DialText.Heel(3.14), Is.EqualTo("Gîte +3,1°\ntribord bas"));
            Assert.That(DialText.Trim(0.01), Is.EqualTo("Assiette +0,0°\nà plat"));
            Assert.That(DialText.Height(-2.25), Is.EqualTo("2,3 m sous la mer").Or.EqualTo("2,2 m sous la mer"));
            Assert.That(DialText.Lurch(-1.0, Language.Key("Shift")), Is.EqualTo("EMBARDÉE SUR BÂBORD — TENEZ BON (Maj)"));
            Assert.That(Language.WithArticle("lifebuoy"), Is.EqualTo("la bouée"));
            Assert.That(MenuText.Shown("flat_deck"), Is.EqualTo("Pont plat"));
            Assert.That(MenuText.Shown("normal"), Is.EqualTo("Normal"));
            Assert.That(MenuText.Fold(true), Is.EqualTo("− Partie personnalisée"));
            Assert.That(Language.Titled("forward hold, main deck"), Is.EqualTo("Cale avant, pont principal"), "a name put together from its parts");
            Assert.That(Language.Titled("grand piano, main deck"), Is.EqualTo("Grand Piano, Main Deck"), "English unless every part is known");
            Assert.That(
                Language.Titled("two-berth first-class stateroom, C deck"), Is.EqualTo("Cabine de première classe à deux couchettes, pont C"), "the Titanic's rooms (#233)");
            Assert.That(ReplaysMenu.Winner(2, true, false), Is.EqualTo("Bot 2 a gagné"));
            Assert.That(ReplayPlate.SeatText(0, true), Is.EqualTo("Par les yeux de Bot 1"));
            Assert.That(ReplayPlate.SpeedText(0.25), Is.EqualTo("0,25×"));
            Assert.That(FeedText.Kicked(new[] { "Vous", "Bot 1", "Bot 2", "Bot 3" }, 3, 1, 0), Is.EqualTo("Bot 3 a donné un coup de pied à Bot 1"));
            Assert.That(Language.T("Finder"), Is.EqualTo("Flair"));
        }

        [Test]
        public void TheHudSpeaksSpanish()
        {
            Language.Use("es", DataRoot);
            Assert.That(HudText.Ordinal(2), Is.EqualTo("2.º"));
            Assert.That(HudText.SeatsLeft(new List<Dictionary<string, object>> { new Dictionary<string, object> { { "out", false } } }), Is.EqualTo("Quedan 1 / 1"));
            Assert.That(HudText.Climb(), Is.EqualTo("Mantén W para trepar"));
            Assert.That(DialText.Lurch(1.0, string.Empty), Is.EqualTo("BANDAZO A ESTRIBOR"));
        }

        [Test]
        public void EnglishIsAsTheCodeWritesIt()
        {
            Assert.That(
                HudText.Controls(),
                Is.EqualTo("WASD move  ·  Space jump  ·  F / left click shove  ·  Shift / right click brace  ·  G grab  ·  Esc pause"));
            Assert.That(HudText.SwitchOnceOut(), Is.EqualTo("Q / E to switch once you are out"));
            Assert.That(
                LocalInputSource.ReplayHints(),
                Is.EqualTo("Space pause  ·  ← → a tick  ·  − + speed  ·  Home End start, end  ·  Q E seat  ·  Esc menu"));
            Assert.That(DialText.Lurch(1.0, "Shift"), Is.EqualTo("LURCH TO STARBOARD — BRACE (Shift)"));
            Assert.That(Language.Titled("forward hold, main deck"), Is.EqualTo("Forward Hold, Main Deck"));
            Assert.That(ReplaysMenu.Winner(0, true, false), Is.EqualTo("You won"));
            Assert.That(ReplaysMenu.Winner(0, true, true), Is.EqualTo("Bot 1 won"));
            Assert.That(ReplaysMenu.Winner(-1, false, false), Is.EqualTo("Left unfinished"));
        }

        [Test]
        public void EveryPlaceholderIsKeptInOrder()
        {
            foreach (string code in Spoken)
            {
                foreach (string path in Language.CatalogPaths(DataRoot, code))
                {
                    Assert.That(File.Exists(path), path);
                    string text = File.ReadAllText(path);
                    PoCatalog catalog = PoCatalog.Parse(text);
                    Assert.That(catalog.Count, Is.GreaterThan(10), path);
                    foreach (KeyValuePair<string, string> key in catalog.Keys())
                    {
                        string said = catalog.Find(key.Value, key.Key)!;
                        Assert.That(Specs(said), Is.EqualTo(Specs(key.Value)), path + ": " + key.Value);
                    }
                }
            }
        }

        [Test]
        public void BothLanguagesSayTheSameTextsAndThePortsOwnAreItsOwn()
        {
            PoCatalog frGodot = PoCatalog.Parse(File.ReadAllText(Language.CatalogPaths(DataRoot, "fr")[0]));
            PoCatalog esGodot = PoCatalog.Parse(File.ReadAllText(Language.CatalogPaths(DataRoot, "es")[0]));
            PoCatalog frOwn = PoCatalog.Parse(File.ReadAllText(Language.CatalogPaths(DataRoot, "fr")[1]));
            PoCatalog esOwn = PoCatalog.Parse(File.ReadAllText(Language.CatalogPaths(DataRoot, "es")[1]));
            Assert.That(Sorted(frGodot), Is.EqualTo(Sorted(esGodot)), "the Godot game's two catalogs");
            Assert.That(Sorted(frOwn), Is.EqualTo(Sorted(esOwn)), "the port's own two catalogs");
            foreach (KeyValuePair<string, string> key in frOwn.Keys())
            {
                Assert.That(frGodot.Find(key.Value, key.Key), Is.Null, "already the Godot game's: " + key.Value);
            }
        }

        [Test]
        public void EveryTextTheCodeAsksForIsInEachCatalog()
        {
            List<KeyValuePair<string, string>> asked = new List<KeyValuePair<string, string>>();
            foreach (string path in Directory.GetFiles(Path.Combine(Root, "Assets", "Game"), "*.cs"))
            {
                Asked(File.ReadAllText(path), asked);
            }

            Assert.That(asked.Count, Is.GreaterThan(80), "the scan finds the code's texts");
            asked.Add(new KeyValuePair<string, string>("", MatchHud.Building));
            foreach (string english in ResultsText.Headings)
            {
                asked.Add(new KeyValuePair<string, string>("", english));
            }

            foreach (string english in SettingsMenu.Windows)
            {
                asked.Add(new KeyValuePair<string, string>("", english));
            }

            foreach (string english in Dusk.Names)
            {
                asked.Add(new KeyValuePair<string, string>("", english));
            }

            foreach (string action in KeyBindings.Actions)
            {
                asked.Add(new KeyValuePair<string, string>("", KeyBindings.Titles[action]));
            }

            foreach (GraphicsQuality.Row row in GraphicsQuality.Rows)
            {
                asked.Add(new KeyValuePair<string, string>("", row.Name));
                asked.Add(new KeyValuePair<string, string>("", row.Summary));
            }

            foreach (string action in KeyBindings.Actions)
            {
                foreach (KeyInput key in KeyBindings.DefaultsOf(action))
                {
                    if (!key.IsMouse && KeyBindings.WordOf(key).Length > 1)
                    {
                        asked.Add(new KeyValuePair<string, string>(Language.KeyContext, KeyBindings.WordOf(key)));
                    }
                }
            }
            // A pad's names for its controls that are words, not letters (InputPrompts): A and LB are as they are.
            foreach (KeyValuePair<string, string> word in InputPrompts.PadWords())
            {
                if (word.Value.Length > 2)
                {
                    asked.Add(word);
                }
            }

            foreach (string low in new[] { "starboard low", "port low", "bow low", "stern low" })
            {
                asked.Add(new KeyValuePair<string, string>("", low));
            }

            AllFound(asked, "the code");
        }

        [Test]
        public void EveryTextTheDocumentsWriteIsInEachCatalog()
        {
            Regex worded = new Regex("(?:text|tooltip|placeholder-text)=\"([^\"]*)\"");
            List<KeyValuePair<string, string>> asked = new List<KeyValuePair<string, string>>();
            foreach (string path in Directory.GetFiles(Path.Combine(Root, "Assets", "UI"), "*.uxml"))
            {
                foreach (Match match in worded.Matches(File.ReadAllText(path)))
                {
                    string text = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
                    if (text.Length != 0 && System.Array.IndexOf(Unworded, text) < 0)
                    {
                        asked.Add(new KeyValuePair<string, string>("", text));
                    }
                }
            }

            Assert.That(asked.Count, Is.GreaterThan(40));
            AllFound(asked, "the documents");
        }

        [Test]
        public void EveryNameOutOfTheDataIsInEachCatalog()
        {
            List<KeyValuePair<string, string>> asked = new List<KeyValuePair<string, string>>();
            void Ask(string text, string context = "") => asked.Add(new KeyValuePair<string, string>(context, text));
            foreach (string ship in new Fleet(DataRoot).Names())
            {
                Ask(ship.Replace('_', ' '));
            }

            foreach (string tier in BotProfile.Tiers(DataRoot))
            {
                Ask(tier);
            }

            Regex title = new Regex("\"title\":\\s*\"([^\"]*)\"");
            foreach (string path in Directory.GetFiles(Path.Combine(DataRoot, "bonuses"), "*.json"))
            {
                Ask(title.Match(File.ReadAllText(path)).Groups[1].Value);
            }

            foreach (string path in Directory.GetFiles(Path.Combine(DataRoot, "props"), "*.json"))
            {
                string kind = Path.GetFileNameWithoutExtension(path).Replace('_', ' ');
                Ask(kind);
                Ask(kind, Language.WithArticleContext);
            }

            // The sinking's phases as the banner says them (SinkSchedule.PhaseAt), and how she ends (MatchTranscript.Founders).
            foreach (string phase in new[] { "Holed", "Flooding", "Listing", "By the head", "By the stern", "Capsizing", "Breaking", "Afloat", "Aground" })
            {
                Ask(phase);
            }

            foreach (KeyValuePair<Core.Sinking.OutcomeClassifier.Outcome, string> founders in MatchTranscript.FoundersBy)
            {
                Ask(founders.Value);
            }

            Ask(MatchTranscript.Founders(new List<Core.Sinking.OutcomeClassifier.Outcome>()));

            // What struck her, as the results tell it (ResultsText.Wounds): every cause of every scenario of the fleet's.
            Ask(MatchTranscript.SureHitTold);
            Fleet causes = new Fleet(DataRoot);
            foreach (string ship in causes.Names())
            {
                foreach (string setting in new[] { "_open_sea", "_coast" })
                {
                    SinkScenario? scenario = causes.Setting(ship + setting);
                    if (scenario?.Hit == null)
                    {
                        continue;
                    }

                    foreach (Core.Sinking.WoundCause cause in scenario.Hit.Causes)
                    {
                        Ask(cause.Told);
                    }
                }
            }

            Ask(ReplayListing.Midway);
            Ask(ReplayListing.Changed);
            Ask(ReplayListing.Unreadable);
            Ask(ReplayListing.SeatsText(1));
            Ask(ReplayListing.SeatsText(2));
            AllFound(asked, "the data");
        }

        /// <summary>
        /// Every room of every ship is named in each language, whole or part by part between its
        /// commas (Language.Named): the HUD names the place a seat stands in, and a door plate the
        /// room beyond it. The Titanic's were English in a French game (#233).
        /// </summary>
        [Test]
        public void EveryRoomOfEveryShipIsNamedInEachLanguage()
        {
            List<string> missing = new List<string>();
            Fleet fleet = new Fleet(DataRoot);
            foreach (string code in Spoken)
            {
                PoCatalog catalog = Language.Load(DataRoot, code);
                foreach (string ship in fleet.Names())
                {
                    foreach (ShipRoom room in fleet.Layout(ship)!.Rooms)
                    {
                        string name = room.Name.Replace('_', ' ');
                        if (catalog.Find(name, "") != null)
                        {
                            continue;
                        }

                        foreach (string part in name.Split(new[] { ", " }, System.StringSplitOptions.None))
                        {
                            if (catalog.Find(part, "") == null && !missing.Contains(code + " " + part))
                            {
                                missing.Add(code + " " + part);
                            }
                        }
                    }
                }
            }

            Assert.That(missing, Is.Empty, "names of rooms a catalog lacks");
        }

        /// <summary>The (context, msgid) of every text a C# source asks Language for by a literal.</summary>
        private static void Asked(string source, List<KeyValuePair<string, string>> asked)
        {
            const string Literal = "\"((?:[^\"\\\\]|\\\\.)*)\"";
            Regex looked = new Regex(@"Language\.(T|F)\(\s*" + Literal + @"(?:\s*,\s*" + Literal + ")?");
            Regex either = new Regex(@"Language\.(?:T|F)\([^""();]*\?\s*" + Literal + @"\s*:\s*" + Literal);
            Regex key = new Regex(@"Language\.Key\(\s*" + Literal + @"\s*\)");
            Regex hint = new Regex(@"Hint\([^;]*?,\s*" + Literal + @"\)");
            foreach (Match match in looked.Matches(source))
            {
                bool context = match.Groups[1].Value == "T" && match.Groups[3].Success;
                asked.Add(new KeyValuePair<string, string>(context ? Unescaped(match.Groups[3].Value) : "", Unescaped(match.Groups[2].Value)));
            }

            foreach (Match match in either.Matches(source))
            {
                asked.Add(new KeyValuePair<string, string>("", Unescaped(match.Groups[1].Value)));
                asked.Add(new KeyValuePair<string, string>("", Unescaped(match.Groups[2].Value)));
            }

            foreach (Match match in key.Matches(source))
            {
                asked.Add(new KeyValuePair<string, string>(Language.KeyContext, Unescaped(match.Groups[1].Value)));
            }

            foreach (Match match in hint.Matches(source))
            {
                asked.Add(new KeyValuePair<string, string>("", Unescaped(match.Groups[1].Value)));
            }
        }

        private static void AllFound(List<KeyValuePair<string, string>> asked, string whose)
        {
            List<string> missing = new List<string>();
            foreach (string code in Spoken)
            {
                PoCatalog catalog = Language.Load(DataRoot, code);
                foreach (KeyValuePair<string, string> text in asked)
                {
                    if (catalog.Find(text.Value, text.Key) == null)
                    {
                        missing.Add(code + (text.Key.Length != 0 ? " [" + text.Key + "] " : " ") + text.Value.Replace("\n", "\\n"));
                    }
                }
            }

            Assert.That(missing, Is.Empty, "texts " + whose + " asks for that a catalog lacks");
        }

        private static string Unescaped(string literal)
        {
            return literal.Replace("\\n", "\n").Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        private static List<string> Specs(string text)
        {
            List<string> specs = new List<string>();
            foreach (Match match in Placeholder.Matches(text))
            {
                specs.Add(match.Value);
            }

            return specs;
        }

        private static List<string> Sorted(PoCatalog catalog)
        {
            List<string> keys = new List<string>();
            foreach (KeyValuePair<string, string> key in catalog.Keys())
            {
                keys.Add(key.Key + "|" + key.Value);
            }

            keys.Sort(System.StringComparer.Ordinal);
            return keys;
        }
    }
}
