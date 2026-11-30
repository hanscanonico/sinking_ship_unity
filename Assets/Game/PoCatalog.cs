using System.Collections.Generic;
using System.Text;

namespace SinkingShip.Game
{
    /// <summary>
    /// A gettext catalog as read from a .po file (Language): each msgstr by its msgid and its
    /// msgctxt, the English text being the key. It reads what the Godot game's catalogs
    /// hold — comments, a header, msgctxt, strings run over several quoted lines, the
    /// escapes \n, \t, \" and \\ — and keeps only entries with a translation: an empty
    /// msgstr, the header among them, is no entry, so the English stands. A plural entry
    /// keeps its first form (msgstr[0]) under its singular. Pure, so the edit-mode tests
    /// hold it.
    /// </summary>
    public sealed class PoCatalog
    {
        private readonly Dictionary<string, string> _entries = new Dictionary<string, string>();

        /// <summary>How many entries have a translation.</summary>
        public int Count => _entries.Count;

        /// <summary>The (context, msgid) of every entry with a translation.</summary>
        public IEnumerable<KeyValuePair<string, string>> Keys()
        {
            foreach (string key in _entries.Keys)
            {
                int cut = key.IndexOf(Separator);
                yield return new KeyValuePair<string, string>(key.Substring(0, cut), key.Substring(cut + 1));
            }
        }

        /// <summary>The key of a msgid under a context ("" for none): gettext's own, context and id apart by an EOT.</summary>
        private const char Separator = '\u0004';

        private static string Key(string context, string id) => context + Separator + id;

        /// <summary>The translation of a msgid under a context, or null where the catalog has none.</summary>
        public string? Find(string id, string context = "")
        {
            return _entries.TryGetValue(Key(context, id), out string said) ? said : null;
        }

        /// <summary>Adds every entry of another catalog, over any of this one's under the same key.</summary>
        public void Merge(PoCatalog other)
        {
            foreach (KeyValuePair<string, string> entry in other._entries)
            {
                _entries[entry.Key] = entry.Value;
            }
        }

        /// <summary>The catalog a .po file's text holds.</summary>
        public static PoCatalog Parse(string text)
        {
            PoCatalog catalog = new PoCatalog();
            string context = "";
            string id = "";
            string said = "";
            bool hasId = false;

            // Which string a quoted continuation line runs on: 'c' the context, 'i' the id, 's' the translation, 'p' another form, ' ' none.
            char running = ' ';

            void Close()
            {
                if (hasId && id.Length != 0 && said.Length != 0)
                {
                    catalog._entries[Key(context, id)] = said;
                }

                context = "";
                id = "";
                said = "";
                hasId = false;
                running = ' ';
            }

            foreach (string raw in text.Replace("\r", string.Empty).Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#"))
                {
                    continue;
                }

                if (line.StartsWith("\""))
                {
                    string more = Unquoted(line);
                    switch (running)
                    {
                        case 'c':
                            context += more;
                            break;
                        case 'i':
                            id += more;
                            break;
                        case 's':
                            said += more;
                            break;
                    }

                    continue;
                }

                int space = line.IndexOf(' ');
                string word = space < 0 ? line : line.Substring(0, space);
                string value = space < 0 ? string.Empty : Unquoted(line.Substring(space + 1).Trim());
                switch (word)
                {
                    case "msgctxt":
                        Close();
                        context = value;
                        running = 'c';
                        break;
                    case "msgid":
                        // A msgid after its msgctxt belongs to it; any other opens an entry of its own.
                        if (running != 'c')
                        {
                            Close();
                        }

                        id = value;
                        hasId = true;
                        running = 'i';
                        break;
                    case "msgid_plural":
                        running = 'p';
                        break;
                    case "msgstr":
                    case "msgstr[0]":
                        said = value;
                        running = 's';
                        break;
                    default:
                        // msgstr[1] and on: the other plural forms, which no lookup asks for.
                        running = 'p';
                        break;
                }
            }

            Close();
            return catalog;
        }

        /// <summary>A quoted string of a .po line, its escapes read.</summary>
        private static string Unquoted(string quoted)
        {
            if (quoted.Length < 2 || quoted[0] != '"' || quoted[quoted.Length - 1] != '"')
            {
                return string.Empty;
            }

            StringBuilder text = new StringBuilder(quoted.Length);
            for (int at = 1; at < quoted.Length - 1; at++)
            {
                char glyph = quoted[at];
                if (glyph != '\\' || at + 1 >= quoted.Length - 1)
                {
                    text.Append(glyph);
                    continue;
                }

                char escaped = quoted[++at];
                text.Append(escaped switch
                {
                    'n' => '\n',
                    't' => '\t',
                    'r' => '\r',
                    _ => escaped,
                });
            }

            return text.ToString();
        }
    }
}
