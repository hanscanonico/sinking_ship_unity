using System;
using System.Collections.Generic;
using System.Globalization;

namespace SinkingShip.Core.Data
{
    /// <summary>
    /// One exported resource being read into its class (tools/export_godot_data.gd writes
    /// them): a JSON object whose "class" is the class's name in the Godot game and whose
    /// other fields are that class's, by their Godot names. A loader reads every field it
    /// has and then calls End(): a field the object lacks, one of the wrong kind, and one
    /// the loader never read are each a DataException, so a renamed field fails a test and
    /// not a match.
    /// A number is read as Godot holds it. A float of a script (ReadDouble) is 64-bit there
    /// and is the double nearest its text. A component of a vector or of a rectangle, and a
    /// number of a packed array of 32-bit floats (ReadVec2, ReadVec3, ReadRect2,
    /// ReadVec2Array, ReadVec3Array, ReadFloat32Array), is a 32-bit float there, written as
    /// its shortest text: it is read as that float (SimMath.RoundToSingle), 0.1 as
    /// 0.100000001490116…, so the sim plays the numbers the Godot game plays.
    /// </summary>
    public sealed class DataReader
    {
        private const string ClassField = "class";

        private readonly JsonValue _value;
        private readonly string _where;
        private readonly HashSet<string> _read = new HashSet<string>();

        /// <summary>A reader of an object of a class; where says which, for a refusal's message.</summary>
        public DataReader(JsonValue value, string className, string where)
        {
            _value = value;
            _where = where;
            if (value.Kind != JsonValue.JsonKind.Object)
            {
                throw new DataException(where + ": a " + className + " should be here");
            }

            JsonValue? named = value.Field(ClassField);
            if (named == null || named.Kind != JsonValue.JsonKind.String || named.Text != className)
            {
                string found = named == null || named.Kind != JsonValue.JsonKind.String ? "none" : named.Text;
                throw new DataException(where + ": a " + className + " should be here, not " + found);
            }

            _read.Add(ClassField);
        }

        /// <summary>Which object this is: its file and its way in from the file's root.</summary>
        public string Where => _where;

        /// <summary>The class an object says it is, or empty where it says none.</summary>
        public static string ClassOf(JsonValue value)
        {
            JsonValue? named = value.Kind == JsonValue.JsonKind.Object ? value.Field(ClassField) : null;
            return named != null && named.Kind == JsonValue.JsonKind.String ? named.Text : "";
        }

        /// <summary>A field as it was read, for a loader of a class this reader's does not know.</summary>
        public JsonValue Raw(string name)
        {
            JsonValue? value = _value.Field(name);
            if (value == null)
            {
                throw new DataException(_where + ": the field " + name + " is missing");
            }

            _read.Add(name);
            return value;
        }

        /// <summary>
        /// Whether the file holds a field: one the game's own data added, which the reference's
        /// data (the Godot game's) does not hold, read where it is and its default kept where not.
        /// </summary>
        public bool Has(string name)
        {
            return _value.Field(name) != null;
        }

        /// <summary>Leaves a field unread on purpose: one whose class a later loader reads.</summary>
        public void Skip(string name)
        {
            Raw(name);
        }

        /// <summary>
        /// Lets be a field the game's own data no longer holds, where a file still does: the
        /// reference's data (the Godot game's data/ as it was exported, which the tests held to
        /// its answers read) keeps every field the game has dropped since, and still loads.
        /// </summary>
        public void Gone(string name)
        {
            if (_value.Field(name) != null)
            {
                _read.Add(name);
            }
        }

        /// <summary>
        /// A field the game's own data has added, where a file holds it, else the reference's
        /// value: the reference's data (the Godot game's, which the tests held to its answers
        /// read) has none of the fields the game has added since, and plays as it always did
        /// without them. A file of the game's that leaves one out is told by ReferenceDataTests.
        /// </summary>
        public double Added(string name, double reference)
        {
            return _value.Field(name) != null ? ReadDouble(name) : reference;
        }

        /// <summary>An added whole number (Added).</summary>
        public int Added(string name, int reference)
        {
            return _value.Field(name) != null ? ReadInt(name) : reference;
        }

        /// <summary>An added switch (Added).</summary>
        public bool Added(string name, bool reference)
        {
            return _value.Field(name) != null ? ReadBool(name) : reference;
        }

        public double ReadDouble(string name)
        {
            return AsDouble(Raw(name), name);
        }

        public int ReadInt(string name)
        {
            long value = ReadLong(name);
            if (value < int.MinValue || value > int.MaxValue)
            {
                throw Wrong(name, "a whole number that fits 32 bits");
            }

            return (int)value;
        }

        public long ReadLong(string name)
        {
            JsonValue value = Raw(name);
            if (value.Kind != JsonValue.JsonKind.Number
                || !long.TryParse(value.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long whole))
            {
                throw Wrong(name, "a whole number");
            }

            return whole;
        }

        /// <summary>An enum's number, which must be one of its first count values.</summary>
        public int ReadEnum(string name, int count)
        {
            int value = ReadInt(name);
            if (value < 0 || value >= count)
            {
                throw Wrong(name, "one of its enum's " + count.ToString(CultureInfo.InvariantCulture) + " values");
            }

            return value;
        }

        public bool ReadBool(string name)
        {
            JsonValue value = Raw(name);
            if (value.Kind != JsonValue.JsonKind.Bool)
            {
                throw Wrong(name, "true or false");
            }

            return value.Flag;
        }

        public string ReadString(string name)
        {
            JsonValue value = Raw(name);
            if (value.Kind != JsonValue.JsonKind.String)
            {
                throw Wrong(name, "a string");
            }

            return value.Text;
        }

        public Vec2 ReadVec2(string name)
        {
            double[] parts = Numbers(Raw(name), name, 2);
            return new Vec2(parts[0], parts[1]);
        }

        public Vec3 ReadVec3(string name)
        {
            double[] parts = Numbers(Raw(name), name, 3);
            return new Vec3(parts[0], parts[1], parts[2]);
        }

        /// <summary>A rectangle: x, y, width, height.</summary>
        public Rect2 ReadRect2(string name)
        {
            double[] parts = Numbers(Raw(name), name, 4);
            return new Rect2(parts[0], parts[1], parts[2], parts[3]);
        }

        /// <summary>A packed array of 32-bit floats, each as the float Godot holds.</summary>
        public double[] ReadFloat32Array(string name)
        {
            List<JsonValue> items = Items(name);
            double[] read = new double[items.Count];
            for (int index = 0; index < items.Count; index++)
            {
                read[index] = SimMath.RoundToSingle(AsDouble(items[index], name));
            }

            return read;
        }

        /// <summary>A packed array of 64-bit floats, each as written.</summary>
        public double[] ReadDoubleArray(string name)
        {
            List<JsonValue> items = Items(name);
            double[] read = new double[items.Count];
            for (int index = 0; index < items.Count; index++)
            {
                read[index] = AsDouble(items[index], name);
            }

            return read;
        }

        /// <summary>A colour: red, green, blue and alpha, each the 32-bit float Godot's colours hold.</summary>
        public Vec4 ReadColor(string name)
        {
            double[] parts = Numbers(Raw(name), name, 4);
            return new Vec4(parts[0], parts[1], parts[2], parts[3]);
        }

        public List<string> ReadStrings(string name)
        {
            List<string> read = new List<string>();
            foreach (JsonValue item in Items(name))
            {
                if (item.Kind != JsonValue.JsonKind.String)
                {
                    throw Wrong(name, "an array of strings");
                }

                read.Add(item.Text);
            }

            return read;
        }

        public Vec2[] ReadVec2Array(string name)
        {
            List<JsonValue> items = Items(name);
            Vec2[] read = new Vec2[items.Count];
            for (int index = 0; index < items.Count; index++)
            {
                double[] parts = Numbers(items[index], name, 2);
                read[index] = new Vec2(parts[0], parts[1]);
            }

            return read;
        }

        public Vec3[] ReadVec3Array(string name)
        {
            List<JsonValue> items = Items(name);
            Vec3[] read = new Vec3[items.Count];
            for (int index = 0; index < items.Count; index++)
            {
                double[] parts = Numbers(items[index], name, 3);
                read[index] = new Vec3(parts[0], parts[1], parts[2]);
            }

            return read;
        }

        /// <summary>A field holding one resource, or null where it holds none.</summary>
        public JsonValue? ReadObject(string name)
        {
            JsonValue value = Raw(name);
            if (value.Kind == JsonValue.JsonKind.Null)
            {
                return null;
            }

            if (value.Kind != JsonValue.JsonKind.Object)
            {
                throw Wrong(name, "a resource or null");
            }

            return value;
        }

        /// <summary>
        /// A field holding an array of resources, each read by its class's loader. A null
        /// among them stays a null in the list, for the class's Problems() to tell.
        /// </summary>
        public List<T> ReadObjects<T>(string name, Func<JsonValue, string, T> read)
            where T : class
        {
            List<JsonValue> items = Items(name);
            List<T> found = new List<T>(items.Count);
            for (int index = 0; index < items.Count; index++)
            {
                JsonValue item = items[index];
                found.Add(item.Kind == JsonValue.JsonKind.Null ? null! : read(item, At(name, index)));
            }

            return found;
        }

        /// <summary>A field holding an array, its items as they were read.</summary>
        public List<JsonValue> Items(string name)
        {
            JsonValue value = Raw(name);
            if (value.Kind != JsonValue.JsonKind.Array)
            {
                throw Wrong(name, "an array");
            }

            return value.Items;
        }

        /// <summary>Where the item at an index of an array field is, for its own reader.</summary>
        public string At(string name, int index)
        {
            return _where + "." + name + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
        }

        /// <summary>Where a field's resource is, for its own reader.</summary>
        public string At(string name)
        {
            return _where + "." + name;
        }

        /// <summary>Refuses the object if it has a field no one read.</summary>
        public void End()
        {
            foreach (string name in _value.Names)
            {
                if (!_read.Contains(name))
                {
                    throw new DataException(_where + ": the field " + name + " is not known");
                }
            }
        }

        /// <summary>The components of a vector, each the 32-bit float Godot's vectors hold.</summary>
        private double[] Numbers(JsonValue value, string name, int count)
        {
            if (value.Kind != JsonValue.JsonKind.Array || value.Items.Count != count)
            {
                throw Wrong(name, count.ToString(CultureInfo.InvariantCulture) + " numbers");
            }

            double[] parts = new double[count];
            for (int index = 0; index < count; index++)
            {
                parts[index] = SimMath.RoundToSingle(AsDouble(value.Items[index], name));
            }

            return parts;
        }

        /// <summary>A number, or one of the strings the export writes for a float that is none.</summary>
        private double AsDouble(JsonValue value, string name)
        {
            if (value.Kind == JsonValue.JsonKind.Number)
            {
                return value.Number;
            }

            if (value.Kind == JsonValue.JsonKind.String)
            {
                switch (value.Text)
                {
                    case "inf":
                        return double.PositiveInfinity;
                    case "-inf":
                        return double.NegativeInfinity;
                    case "nan":
                        return double.NaN;
                }
            }

            throw Wrong(name, "a number");
        }

        private DataException Wrong(string name, string wanted)
        {
            return new DataException(_where + ": the field " + name + " should be " + wanted);
        }
    }
}
