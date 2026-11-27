using System.Globalization;
using System.Text;

namespace SinkingShip.Core.Data
{
    /// <summary>
    /// The sim's JSON reader: the whole of the grammar, no more, with nothing from the
    /// engine or a package. A text that is not JSON, or an object naming a field twice, is a
    /// DataException saying where.
    /// </summary>
    public static class Json
    {
        public static JsonValue Parse(string text)
        {
            int at = 0;
            JsonValue value = ReadValue(text, ref at, 0);
            SkipSpace(text, ref at);
            if (at != text.Length)
            {
                throw Bad(text, at, "something after the value");
            }

            return value;
        }

        private const int DeepestNesting = 64;

        private static JsonValue ReadValue(string text, ref int at, int depth)
        {
            if (depth > DeepestNesting)
            {
                throw Bad(text, at, "nested too deep");
            }

            SkipSpace(text, ref at);
            if (at >= text.Length)
            {
                throw Bad(text, at, "the text ends where a value should be");
            }

            char first = text[at];
            if (first == '{')
            {
                return ReadObject(text, ref at, depth);
            }

            if (first == '[')
            {
                return ReadArray(text, ref at, depth);
            }

            if (first == '"')
            {
                return new JsonValue(ReadString(text, ref at));
            }

            if (first == '-' || (first >= '0' && first <= '9'))
            {
                return ReadNumber(text, ref at);
            }

            if (Takes(text, ref at, "true"))
            {
                return new JsonValue(true);
            }

            if (Takes(text, ref at, "false"))
            {
                return new JsonValue(false);
            }

            if (Takes(text, ref at, "null"))
            {
                return new JsonValue(JsonValue.JsonKind.Null);
            }

            throw Bad(text, at, "no value starts with '" + first + "'");
        }

        private static JsonValue ReadObject(string text, ref int at, int depth)
        {
            JsonValue value = new JsonValue(JsonValue.JsonKind.Object);
            at++;
            SkipSpace(text, ref at);
            if (at < text.Length && text[at] == '}')
            {
                at++;
                return value;
            }

            while (true)
            {
                SkipSpace(text, ref at);
                if (at >= text.Length || text[at] != '"')
                {
                    throw Bad(text, at, "a field's name should be here");
                }

                int nameAt = at;
                string name = ReadString(text, ref at);
                SkipSpace(text, ref at);
                if (at >= text.Length || text[at] != ':')
                {
                    throw Bad(text, at, "a ':' should follow the name " + name);
                }

                at++;
                if (value.Fields.ContainsKey(name))
                {
                    throw Bad(text, nameAt, "the field " + name + " is given twice");
                }

                value.Names.Add(name);
                value.Fields.Add(name, ReadValue(text, ref at, depth + 1));
                SkipSpace(text, ref at);
                if (at < text.Length && text[at] == ',')
                {
                    at++;
                    continue;
                }

                if (at < text.Length && text[at] == '}')
                {
                    at++;
                    return value;
                }

                throw Bad(text, at, "a ',' or a '}' should be here");
            }
        }

        private static JsonValue ReadArray(string text, ref int at, int depth)
        {
            JsonValue value = new JsonValue(JsonValue.JsonKind.Array);
            at++;
            SkipSpace(text, ref at);
            if (at < text.Length && text[at] == ']')
            {
                at++;
                return value;
            }

            while (true)
            {
                value.Items.Add(ReadValue(text, ref at, depth + 1));
                SkipSpace(text, ref at);
                if (at < text.Length && text[at] == ',')
                {
                    at++;
                    continue;
                }

                if (at < text.Length && text[at] == ']')
                {
                    at++;
                    return value;
                }

                throw Bad(text, at, "a ',' or a ']' should be here");
            }
        }

        private static string ReadString(string text, ref int at)
        {
            StringBuilder read = new StringBuilder();
            at++;
            while (true)
            {
                if (at >= text.Length)
                {
                    throw Bad(text, at, "the text ends inside a string");
                }

                char next = text[at++];
                if (next == '"')
                {
                    return read.ToString();
                }

                if (next < ' ')
                {
                    throw Bad(text, at - 1, "a control character inside a string");
                }

                if (next != '\\')
                {
                    read.Append(next);
                    continue;
                }

                if (at >= text.Length)
                {
                    throw Bad(text, at, "the text ends inside a string");
                }

                char escaped = text[at++];
                switch (escaped)
                {
                    case '"':
                    case '\\':
                    case '/':
                        read.Append(escaped);
                        break;
                    case 'b':
                        read.Append('\b');
                        break;
                    case 'f':
                        read.Append('\f');
                        break;
                    case 'n':
                        read.Append('\n');
                        break;
                    case 'r':
                        read.Append('\r');
                        break;
                    case 't':
                        read.Append('\t');
                        break;
                    case 'u':
                        read.Append(ReadHex(text, ref at));
                        break;
                    default:
                        throw Bad(text, at - 1, "no escape is written \\" + escaped);
                }
            }
        }

        private static char ReadHex(string text, ref int at)
        {
            if (at + 4 > text.Length)
            {
                throw Bad(text, at, "the text ends inside a \\u escape");
            }

            int code = 0;
            for (int digit = 0; digit < 4; digit++)
            {
                char next = text[at++];
                int value;
                if (next >= '0' && next <= '9')
                {
                    value = next - '0';
                }
                else if (next >= 'a' && next <= 'f')
                {
                    value = next - 'a' + 10;
                }
                else if (next >= 'A' && next <= 'F')
                {
                    value = next - 'A' + 10;
                }
                else
                {
                    throw Bad(text, at - 1, "a \\u escape takes four hex digits");
                }

                code = (code * 16) + value;
            }

            return (char)code;
        }

        private static JsonValue ReadNumber(string text, ref int at)
        {
            int from = at;
            if (text[at] == '-')
            {
                at++;
            }

            int whole = SkipDigits(text, ref at);
            if (whole == 0 || (whole > 1 && text[at - whole] == '0'))
            {
                throw Bad(text, from, "not a number");
            }

            if (at < text.Length && text[at] == '.')
            {
                at++;
                if (SkipDigits(text, ref at) == 0)
                {
                    throw Bad(text, from, "not a number");
                }
            }

            if (at < text.Length && (text[at] == 'e' || text[at] == 'E'))
            {
                at++;
                if (at < text.Length && (text[at] == '+' || text[at] == '-'))
                {
                    at++;
                }

                if (SkipDigits(text, ref at) == 0)
                {
                    throw Bad(text, from, "not a number");
                }
            }

            string written = text.Substring(from, at - from);
            double number = double.Parse(written, NumberStyles.Float, CultureInfo.InvariantCulture);
            return new JsonValue(number, written);
        }

        private static int SkipDigits(string text, ref int at)
        {
            int from = at;
            while (at < text.Length && text[at] >= '0' && text[at] <= '9')
            {
                at++;
            }

            return at - from;
        }

        private static bool Takes(string text, ref int at, string word)
        {
            if (string.CompareOrdinal(text, at, word, 0, word.Length) != 0)
            {
                return false;
            }

            at += word.Length;
            return true;
        }

        private static void SkipSpace(string text, ref int at)
        {
            while (at < text.Length)
            {
                char next = text[at];
                if (next != ' ' && next != '\n' && next != '\r' && next != '\t')
                {
                    return;
                }

                at++;
            }
        }

        private static DataException Bad(string text, int at, string what)
        {
            int line = 1;
            int column = 1;
            for (int index = 0; index < at && index < text.Length; index++)
            {
                if (text[index] == '\n')
                {
                    line++;
                    column = 1;
                }
                else
                {
                    column++;
                }
            }

            return new DataException(
                "json: line " + line.ToString(CultureInfo.InvariantCulture) + ", column "
                + column.ToString(CultureInfo.InvariantCulture) + ": " + what);
        }
    }
}
