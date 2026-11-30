using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SinkingShip.Game
{
    /// <summary>
    /// The language the game speaks (the Godot game's Language): English, as the code writes
    /// it, or French or Spanish from the catalogs under Data/locale — the Godot game's own
    /// fr.po and es.po, and beside each the words only this port has (fr.unity.po). The
    /// English text is the key: whatever the code composes asks T for its pattern and fills
    /// it in after (F), a document's own words are looked up by UiWords, and a msgid no
    /// catalog has stays English. Nothing is loaded until Use, so a test that never calls it
    /// reads English whatever the machine speaks. Presentation only: no rule, transcript or
    /// log is translated, and nothing of the sim's.
    /// </summary>
    public static class Language
    {
        /// <summary>The language the code is written in: the one with no catalog.</summary>
        public const string Source = "en";

        /// <summary>The context a noun is asked for under when a sentence needs its article with it: "the lifebuoy" is "la bouée".</summary>
        public const string WithArticleContext = "the";

        /// <summary>The context a key's name is asked for under ("Space" is "Espace").</summary>
        public const string KeyContext = "key";

        /// <summary>The languages on offer, by code, each under its own name, in the order the settings list them.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, string>> Names = new[]
        {
            new KeyValuePair<string, string>("en", "English"),
            new KeyValuePair<string, string>("fr", "Français"),
            new KeyValuePair<string, string>("es", "Español"),
        };

        private static PoCatalog? _catalog;

        /// <summary>The code of the language in use; Source until Use picks another.</summary>
        public static string Current { get; private set; } = Source;

        /// <summary>Told once the language has changed: whatever is on screen words itself again.</summary>
        public static event Action? Changed;

        /// <summary>The codes on offer, in the settings' order.</summary>
        public static List<string> Codes()
        {
            List<string> codes = new List<string>();
            foreach (KeyValuePair<string, string> named in Names)
            {
                codes.Add(named.Key);
            }

            return codes;
        }

        /// <summary>Whether a code is one of the languages on offer.</summary>
        public static bool Offered(string code) => Codes().Contains(code);

        /// <summary>The language on offer a code names — as a system or a player gives it, fr_CA or es-MX — else Source.</summary>
        public static string Pick(string wanted)
        {
            string code = wanted.Replace('-', '_').Split('_')[0].Trim().ToLowerInvariant();
            return Offered(code) ? code : Source;
        }

        /// <summary>The language a run speaks: the command line's when it named one, else the player's saved choice, else the system's.</summary>
        public static string Chosen(string run, string saved, string system)
        {
            if (run.Length != 0)
            {
                return Pick(run);
            }

            return Pick(saved.Length != 0 ? saved : system);
        }

        /// <summary>Where a language's catalogs lie under a Data folder: the Godot game's, then this port's own.</summary>
        public static string[] CatalogPaths(string dataRoot, string code)
        {
            string folder = Path.Combine(dataRoot, "locale");
            return new[] { Path.Combine(folder, code + ".po"), Path.Combine(folder, code + ".unity.po") };
        }

        /// <summary>A language's catalog, read from a Data folder: the Godot game's with this port's words over it; empty for Source.</summary>
        public static PoCatalog Load(string dataRoot, string code)
        {
            PoCatalog catalog = new PoCatalog();
            if (code == Source)
            {
                return catalog;
            }

            foreach (string path in CatalogPaths(dataRoot, code))
            {
                if (File.Exists(path))
                {
                    catalog.Merge(PoCatalog.Parse(File.ReadAllText(path, Encoding.UTF8)));
                }
            }

            return catalog;
        }

        /// <summary>Speaks a language from here on, as Pick reads its code, read from a Data folder; Changed is told.</summary>
        public static void Use(string code, string dataRoot)
        {
            string picked = Pick(code);
            Use(picked, Load(dataRoot, picked));
        }

        /// <summary>Speaks a language from a catalog given (a test's); Changed is told.</summary>
        public static void Use(string code, PoCatalog catalog)
        {
            Current = Pick(code);
            _catalog = Current == Source ? null : catalog;
            Started = true;
            Changed?.Invoke();
        }

        /// <summary>Whether a language has been taken up this run: the first scene's load chooses it, and the menu after.</summary>
        public static bool Started { get; private set; }

        /// <summary>The run's language, once: what the first load chooses (Chosen); a later load keeps whatever the settings have made it since.</summary>
        public static void Start(string code, string dataRoot)
        {
            if (!Started)
            {
                Use(code, dataRoot);
            }
        }

        /// <summary>English again, as before any Use, with nothing told: for a test to leave the language as it found it.</summary>
        public static void Reset()
        {
            Current = Source;
            _catalog = null;
            Started = false;
        }

        /// <summary>A text in the language in use, under a context where the catalogs tell two uses of it apart; itself where no catalog has it.</summary>
        public static string T(string text, string context = "")
        {
            if (text.Length == 0 || _catalog == null)
            {
                return text;
            }

            return _catalog.Find(text, context) ?? text;
        }

        /// <summary>A pattern in the language in use, filled in (Format).</summary>
        public static string F(string pattern, params object[] args) => Format(T(pattern), args);

        /// <summary>
        /// A pattern of Godot's filled in, its arguments in order: %s any (a number written as
        /// the language writes it), %d a whole number, %.Nf a number to N places (a string
        /// given for one stands as it is), %% a percent sign.
        /// </summary>
        public static string Format(string pattern, params object[] args)
        {
            StringBuilder text = new StringBuilder(pattern.Length + 16);
            int next = 0;
            for (int at = 0; at < pattern.Length; at++)
            {
                char glyph = pattern[at];
                if (glyph != '%' || at + 1 >= pattern.Length)
                {
                    text.Append(glyph);
                    continue;
                }

                char kind = pattern[at + 1];
                if (kind == '%')
                {
                    text.Append('%');
                    at++;
                    continue;
                }

                int places = -1;
                int end = at + 1;
                if (kind == '.')
                {
                    int digits = end + 1;
                    while (digits < pattern.Length && char.IsDigit(pattern[digits]))
                    {
                        digits++;
                    }

                    if (digits >= pattern.Length || pattern[digits] != 'f' || digits == end + 1)
                    {
                        text.Append(glyph);
                        continue;
                    }

                    places = int.Parse(pattern.Substring(end + 1, digits - end - 1), CultureInfo.InvariantCulture);
                    end = digits;
                    kind = 'f';
                }
                else if (kind != 's' && kind != 'd')
                {
                    text.Append(glyph);
                    continue;
                }

                object arg = next < args.Length ? args[next] : string.Empty;
                next++;
                text.Append(Written(arg, kind, places));
                at = end;
            }

            return text.ToString();
        }

        private static string Written(object arg, char kind, int places)
        {
            switch (arg)
            {
                case string said:
                    return said;
                case int whole:
                    return whole.ToString(CultureInfo.InvariantCulture);
                case long wide:
                    return wide.ToString(CultureInfo.InvariantCulture);
                case double number when kind == 'f':
                    return Marked(number.ToString("F" + Math.Max(places, 0), CultureInfo.InvariantCulture));
                case double number when kind == 'd':
                    return ((long)number).ToString(CultureInfo.InvariantCulture);
                case IFormattable formattable:
                    return formattable.ToString(null, CultureInfo.InvariantCulture);
                default:
                    return arg.ToString() ?? string.Empty;
            }
        }

        /// <summary>A key's name as the language says it: "Space", "Espace", "Espacio"; a letter as it is.</summary>
        public static string Key(string name) => T(name, KeyContext);

        /// <summary>A noun with its article, for a sentence that takes one ("grab the %s"): the catalog's own, else the noun, English supplying "the".</summary>
        public static string WithArticle(string noun) => T(noun, WithArticleContext);

        /// <summary>A number to so many places, with its sign when signed, as the language writes it: 2.5 in English, 2,5 in French and Spanish.</summary>
        public static string Decimal(double value, int places = 1, bool signed = false)
        {
            string written = value.ToString("F" + places, CultureInfo.InvariantCulture);
            if (signed && value >= 0.0 && !written.StartsWith("-"))
            {
                written = "+" + written;
            }

            return Marked(written);
        }

        /// <summary>A number written with a point, with the language's decimal mark instead.</summary>
        public static string Marked(string number)
        {
            return Current == Source ? number : number.Replace('.', ',');
        }

        /// <summary>A place as a ranking says it: 1st, 2nd, 3rd; 1er, 2e; 1.º, 2.º.</summary>
        public static string Ordinal(int place)
        {
            switch (Current)
            {
                case "fr":
                    return place == 1 ? "1er" : place.ToString(CultureInfo.InvariantCulture) + "e";
                case "es":
                    return place.ToString(CultureInfo.InvariantCulture) + ".º";
            }

            int tens = place % 100;
            string suffix = tens >= 11 && tens <= 13
                ? "th"
                : (place % 10) switch
                {
                    1 => "st",
                    2 => "nd",
                    3 => "rd",
                    _ => "th",
                };
            return place.ToString(CultureInfo.InvariantCulture) + suffix;
        }

        /// <summary>
        /// A name out of the data — a ship, a room, a deck, a tier — as a heading: in English
        /// each word's first letter up, as the data's own words read; in another language its
        /// translation, the first letter a capital. Underscores are spaces.
        /// </summary>
        public static string Titled(string words)
        {
            string spaced = words.Replace('_', ' ');
            string said = Named(spaced);
            if (said == spaced || said.Length == 0)
            {
                return ResultsText.Titled(spaced);
            }

            return char.ToUpper(said[0], CultureInfo.InvariantCulture) + said.Substring(1);
        }

        /// <summary>
        /// A name out of the data in the words of the language in use, its letters as they
        /// stand: the catalog's whole, else put together from its parts between commas
        /// ("grand staircase, B deck"), and English unless every part is known.
        /// </summary>
        public static string Named(string words)
        {
            string whole = T(words);
            if (whole != words || !words.Contains(", "))
            {
                return whole;
            }

            string[] parts = words.Split(new[] { ", " }, StringSplitOptions.None);
            for (int at = 0; at < parts.Length; at++)
            {
                string said = T(parts[at]);
                if (said == parts[at])
                {
                    return words;
                }

                parts[at] = said;
            }

            return string.Join(", ", parts);
        }

        /// <summary>A text with its first letter a capital, as a line of its own starts.</summary>
        public static string Capital(string text)
        {
            return text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.InvariantCulture) + text.Substring(1);
        }

        /// <summary>A text with its first letter small, as a word inside a line: "Left click" in "F / left click shove".</summary>
        public static string Small(string text)
        {
            return text.Length == 0 ? text : char.ToLower(text[0], CultureInfo.InvariantCulture) + text.Substring(1);
        }

        /// <summary>The culture a language writes dates in: its own, or the invariant one for English or where the runtime has none.</summary>
        public static CultureInfo Culture()
        {
            if (Current == Source)
            {
                return CultureInfo.InvariantCulture;
            }

            try
            {
                return CultureInfo.GetCultureInfo(Current);
            }
            catch (CultureNotFoundException)
            {
                return CultureInfo.InvariantCulture;
            }
        }
    }
}
