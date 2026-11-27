using System.Collections.Generic;

namespace SinkingShip.Core.Data
{
    /// <summary>
    /// One value of a JSON text as Json.Parse read it. An object keeps its fields in the
    /// order they were written.
    /// </summary>
    public sealed class JsonValue
    {
        public enum JsonKind
        {
            Null,
            Bool,
            Number,
            String,
            Array,
            Object,
        }

        public readonly JsonKind Kind;

        /// <summary>A Bool's value.</summary>
        public readonly bool Flag;

        /// <summary>A Number's value, and its text as written: a whole number too big for a double is read from it.</summary>
        public readonly double Number;

        /// <summary>A String's value, or a Number's text.</summary>
        public readonly string Text = "";

        /// <summary>An Array's items; empty for any other kind.</summary>
        public readonly List<JsonValue> Items = new List<JsonValue>();

        /// <summary>An Object's field names in order, and its fields by name; empty for any other kind.</summary>
        public readonly List<string> Names = new List<string>();
        public readonly Dictionary<string, JsonValue> Fields = new Dictionary<string, JsonValue>();

        public JsonValue(JsonKind kind)
        {
            Kind = kind;
        }

        public JsonValue(bool flag)
        {
            Kind = JsonKind.Bool;
            Flag = flag;
        }

        public JsonValue(double number, string text)
        {
            Kind = JsonKind.Number;
            Number = number;
            Text = text;
        }

        public JsonValue(string text)
        {
            Kind = JsonKind.String;
            Text = text;
        }

        public bool IsNull => Kind == JsonKind.Null;

        /// <summary>An Object's field of a name, or null where it has none.</summary>
        public JsonValue? Field(string name)
        {
            return Fields.TryGetValue(name, out JsonValue? value) ? value : null;
        }
    }
}
