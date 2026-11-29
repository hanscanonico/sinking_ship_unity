using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace SinkingShip.Game
{
    /// <summary>
    /// The credits as read (the Godot game's CreditsMenu): the asset register,
    /// Assets/Art/SOURCES.md, as plain lines — a heading for each heading, a paragraph for
    /// each run of lines, a bullet for each item, and a line for each row of a table, its
    /// cells joined, its header and rule left out —, each link written as its words and its
    /// address, and code and emphasis marks taken off. Pure, so the edit-mode tests hold it.
    /// </summary>
    public static class CreditsText
    {
        public enum Kind
        {
            Heading,
            Paragraph,
            Item,
            Row,
        }

        private static readonly Regex Link = new Regex(@"\[([^\]]*)\]\(([^)]*)\)");

        /// <summary>The lines of a register written in Markdown.</summary>
        public static List<KeyValuePair<Kind, string>> From(string markdown)
        {
            List<KeyValuePair<Kind, string>> lines = new List<KeyValuePair<Kind, string>>();
            StringBuilder paragraph = new StringBuilder();
            Kind running = Kind.Paragraph;
            bool header = false;

            void Close()
            {
                if (paragraph.Length != 0)
                {
                    lines.Add(new KeyValuePair<Kind, string>(running, Plain(paragraph.ToString())));
                    paragraph.Clear();
                }

                running = Kind.Paragraph;
            }

            foreach (string raw in markdown.Replace("\r", string.Empty).Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0)
                {
                    Close();
                    header = false;
                }
                else if (line.StartsWith("#"))
                {
                    Close();
                    lines.Add(new KeyValuePair<Kind, string>(Kind.Heading, Plain(line.TrimStart('#').Trim())));
                }
                else if (line.StartsWith("|"))
                {
                    Close();
                    string[] cells = line.Trim('|').Split('|');
                    if (!header)
                    {
                        // A table's first row is its header, and its second its rule.
                        header = true;
                        continue;
                    }

                    if (cells.Length != 0 && cells[0].Trim().StartsWith("---"))
                    {
                        continue;
                    }

                    List<string> kept = new List<string>();
                    foreach (string cell in cells)
                    {
                        if (cell.Trim().Length != 0)
                        {
                            kept.Add(Plain(cell.Trim()));
                        }
                    }

                    lines.Add(new KeyValuePair<Kind, string>(Kind.Row, string.Join(" · ", kept)));
                }
                else if (line.StartsWith("- "))
                {
                    Close();
                    running = Kind.Item;
                    paragraph.Append(line.Substring(2));
                }
                else
                {
                    if (paragraph.Length != 0)
                    {
                        paragraph.Append(' ');
                    }

                    paragraph.Append(line);
                }
            }

            Close();
            return lines;
        }

        /// <summary>A run of Markdown as plain words: links as their words and address, no code or emphasis marks.</summary>
        public static string Plain(string text)
        {
            string linked = Link.Replace(text, match => match.Groups[1].Value == match.Groups[2].Value
                ? match.Groups[2].Value
                : match.Groups[1].Value + " (" + match.Groups[2].Value + ")");
            return linked.Replace("`", string.Empty).Replace("**", string.Empty);
        }
    }
}
