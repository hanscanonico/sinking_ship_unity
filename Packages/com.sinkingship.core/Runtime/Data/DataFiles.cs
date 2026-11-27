using System;
using System.Collections.Generic;
using System.IO;

namespace SinkingShip.Core.Data
{
    /// <summary>
    /// The Data folder as the loaders read it: each file's JSON by its path under the
    /// folder, parsed once. What resolves a resource written as a file of its own,
    /// {"external": "rules/brawl.json"} (tools/export_godot_data.gd writes one so wherever a
    /// resource refers to another with a file of its own).
    /// </summary>
    public sealed class DataFiles
    {
        private const string ExternalField = "external";

        private readonly string _root;
        private readonly Dictionary<string, JsonValue> _parsed = new Dictionary<string, JsonValue>();

        /// <summary>The files of the Data folder at a path.</summary>
        public DataFiles(string root)
        {
            _root = root;
        }

        /// <summary>
        /// The path under the Data folder an object refers to, or null where it is a
        /// resource written inline.
        /// </summary>
        public static string? ExternalPath(JsonValue value)
        {
            if (value.Kind != JsonValue.JsonKind.Object || value.Names.Count != 1)
            {
                return null;
            }

            JsonValue? path = value.Field(ExternalField);
            return path != null && path.Kind == JsonValue.JsonKind.String ? path.Text : null;
        }

        /// <summary>
        /// A resource read by its class's loader: the object itself where it is inline, the
        /// file it names where it is {"external": path}. A reference with no files to read it
        /// from is a DataException.
        /// </summary>
        public static T Read<T>(JsonValue value, string where, DataFiles? files, Func<JsonValue, string, T> read)
        {
            string? path = ExternalPath(value);
            if (path == null)
            {
                return read(value, where);
            }

            if (files == null)
            {
                throw new DataException(where + ": refers to " + path + ", and no Data folder was given to read it from");
            }

            return read(files.File(path), path);
        }

        /// <summary>A file's JSON, by its path under the folder.</summary>
        public JsonValue File(string relative)
        {
            if (!_parsed.TryGetValue(relative, out JsonValue? value))
            {
                string file = Path.Combine(_root, relative);
                if (!System.IO.File.Exists(file))
                {
                    throw new DataException(relative + ": no such file under " + _root);
                }

                value = Json.Parse(System.IO.File.ReadAllText(file));
                _parsed.Add(relative, value);
            }

            return value;
        }
    }
}
