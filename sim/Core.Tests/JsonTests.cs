using NUnit.Framework;
using SinkingShip.Core.Data;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>The sim's JSON reader, and a loader's refusals: a field missing, one unknown, the wrong class.</summary>
    public class JsonTests
    {
        private const string Spot =
            "{\"class\": \"WeakSpot\", \"name\": \"joint\", \"x\": 1.5, \"share\": 0.5, \"wrecks\": [\"a\", \"b\"]}";

        [Test]
        public void EveryKindOfValueIsRead()
        {
            JsonValue value = Json.Parse(
                " { \"a\" : [1, -2.5, 1e-06, 2E+3, 0], \"b\": \"x\\n\\u00e9\\\"\\\\\", \"c\": true,\r\n"
                + "\t\"d\": false, \"e\": null, \"f\": {}, \"g\": [], \"h\": 9223372036854775807 } ");
            Assert.That(value.Kind, Is.EqualTo(JsonValue.JsonKind.Object));
            Assert.That(value.Names, Is.EqualTo(new[] { "a", "b", "c", "d", "e", "f", "g", "h" }));
            JsonValue numbers = value.Field("a")!;
            Assert.That(numbers.Items.Count, Is.EqualTo(5));
            Assert.That(numbers.Items[0].Number, Is.EqualTo(1.0));
            Assert.That(numbers.Items[1].Number, Is.EqualTo(-2.5));
            Assert.That(numbers.Items[2].Number, Is.EqualTo(0.000001));
            Assert.That(numbers.Items[3].Number, Is.EqualTo(2000.0));
            Assert.That(value.Field("b")!.Text, Is.EqualTo("x\n\u00e9\"\\"));
            Assert.That(value.Field("c")!.Flag, Is.True);
            Assert.That(value.Field("d")!.Flag, Is.False);
            Assert.That(value.Field("e")!.IsNull, Is.True);
            Assert.That(value.Field("f")!.Kind, Is.EqualTo(JsonValue.JsonKind.Object));
            Assert.That(value.Field("g")!.Kind, Is.EqualTo(JsonValue.JsonKind.Array));
            Assert.That(value.Field("h")!.Text, Is.EqualTo("9223372036854775807"));
            Assert.That(value.Field("nowhere"), Is.Null);
        }

        [Test]
        public void ANumberReadsToTheNearestDouble()
        {
            Assert.That(Json.Parse("0.1").Number, Is.EqualTo(0.1));
            Assert.That(Json.Parse("-11.375").Number, Is.EqualTo(-11.375));
            Assert.That(Json.Parse("101325.0").Number, Is.EqualTo(101325.0));
            Assert.That(Json.Parse("2064.970766002494").Number, Is.EqualTo(2064.970766002494));
            Assert.That(Json.Parse("-1.4897361723273647e-05").Number, Is.EqualTo(-1.4897361723273647e-05));
        }

        [Test]
        public void WhatIsNotJsonIsRefused()
        {
            foreach (string text in new[]
            {
                "", "{", "[1,]", "{\"a\" 1}", "{\"a\": 1,}", "01", "1.", "-", "tru", "\"open", "[1] 2", "{'a': 1}",
                "{\"a\": 1, \"a\": 2}", "\"\\x\"", "nan", "1e",
            })
            {
                Assert.That(() => Json.Parse(text), Throws.TypeOf<DataException>(), text);
            }
        }

        [Test]
        public void ALoaderReadsItsClass()
        {
            WeakSpot spot = SinkingLoaders.ReadWeakSpot(Json.Parse(Spot), "test");
            Assert.That(spot.Name, Is.EqualTo("joint"));
            Assert.That(spot.X, Is.EqualTo(1.5));
            Assert.That(spot.Share, Is.EqualTo(0.5));
            Assert.That(spot.Wrecks, Is.EqualTo(new[] { "a", "b" }));
        }

        [Test]
        public void ALoaderRefusesAMissingField()
        {
            string text = Spot.Replace(", \"share\": 0.5", "");
            Assert.That(
                () => SinkingLoaders.ReadWeakSpot(Json.Parse(text), "test"),
                Throws.TypeOf<DataException>().With.Message.EqualTo("test: the field share is missing"));
        }

        [Test]
        public void ALoaderRefusesAnUnknownField()
        {
            string text = Spot.Replace("\"x\": 1.5", "\"x\": 1.5, \"y\": 2.0");
            Assert.That(
                () => SinkingLoaders.ReadWeakSpot(Json.Parse(text), "test"),
                Throws.TypeOf<DataException>().With.Message.EqualTo("test: the field y is not known"));
        }

        [Test]
        public void ALoaderRefusesAnotherClassAndAnotherKind()
        {
            Assert.That(
                () => SinkingLoaders.ReadWeakSpot(Json.Parse(Spot.Replace("WeakSpot", "MassItem")), "test"),
                Throws.TypeOf<DataException>().With.Message.EqualTo("test: a WeakSpot should be here, not MassItem"));
            Assert.That(
                () => SinkingLoaders.ReadWeakSpot(Json.Parse(Spot.Replace("1.5", "\"1.5\"")), "test"),
                Throws.TypeOf<DataException>().With.Message.EqualTo("test: the field x should be a number"));
            Assert.That(
                () => SinkingLoaders.ReadWeakSpot(Json.Parse("[]"), "test"), Throws.TypeOf<DataException>());
        }

        [Test]
        public void AFloatThatIsNoNumberIsReadFromItsName()
        {
            DataReader reader = new DataReader(
                Json.Parse("{\"class\": \"X\", \"a\": \"inf\", \"b\": \"-inf\", \"c\": \"nan\", \"d\": 3, \"e\": 2.5}"),
                "X",
                "test");
            Assert.That(reader.ReadDouble("a"), Is.EqualTo(double.PositiveInfinity));
            Assert.That(reader.ReadDouble("b"), Is.EqualTo(double.NegativeInfinity));
            Assert.That(reader.ReadDouble("c"), Is.NaN);
            Assert.That(reader.ReadInt("d"), Is.EqualTo(3));
            Assert.That(() => reader.ReadInt("e"), Throws.TypeOf<DataException>());
            Assert.That(() => reader.ReadEnum("d", 3), Throws.TypeOf<DataException>());
            reader.End();
        }

        [Test]
        public void AVectorIsReadAsTheFloatsGodotHolds()
        {
            // A script's float is 64-bit in Godot and reads to the double nearest its text; a
            // vector's component, a rectangle's and a number of a packed array of 32-bit floats
            // are 32-bit there, and read to that float: 0.1 to 0.100000001490116…
            DataReader reader = new DataReader(
                Json.Parse(
                    "{\"class\": \"X\", \"scalar\": 0.1, \"two\": [0.1, -7.6], \"three\": [60.905, 0.5, \"inf\"],"
                    + " \"rect\": [0.1, 0.2, 0.3, 0.4], \"twos\": [[0.1, 0.2]], \"threes\": [[0.1, 0.2, 0.3]],"
                    + " \"floats\": [0.25, 0.1]}"),
                "X",
                "test");
            Assert.That(reader.ReadDouble("scalar"), Is.EqualTo(0.1));
            Vec2 two = reader.ReadVec2("two");
            Assert.That(two.X, Is.EqualTo((double)0.1f));
            Assert.That(two.X, Is.Not.EqualTo(0.1));
            Assert.That(two.Y, Is.EqualTo((double)-7.6f));
            Vec3 three = reader.ReadVec3("three");
            Assert.That(three.X, Is.EqualTo((double)60.905f));
            Assert.That(three.Y, Is.EqualTo(0.5));
            Assert.That(three.Z, Is.EqualTo(double.PositiveInfinity));
            Rect2 rect = reader.ReadRect2("rect");
            Assert.That(rect.Position.X, Is.EqualTo((double)0.1f));
            Assert.That(rect.Size.Y, Is.EqualTo((double)0.4f));
            Assert.That(reader.ReadVec2Array("twos")[0].Y, Is.EqualTo((double)0.2f));
            Assert.That(reader.ReadVec3Array("threes")[0].Z, Is.EqualTo((double)0.3f));
            Assert.That(reader.ReadFloat32Array("floats"), Is.EqualTo(new[] { 0.25, (double)0.1f }));
            reader.End();
        }

        [Test]
        public void EveryShipsVectorsAreFloats()
        {
            // What the loaders give the sim of a ship's structure and of a scenario: every
            // component a number a 32-bit float holds.
            foreach (string name in TestData.Structured)
            {
                ShipStructure structure = TestData.Structure(name);
                foreach (FloodCell cell in structure.Cells)
                {
                    for (int axis = 0; axis < 3; axis++)
                    {
                        Assert.That(cell.Low[axis], Is.EqualTo((double)(float)cell.Low[axis]), name + " " + cell.Name);
                        Assert.That(cell.High[axis], Is.EqualTo((double)(float)cell.High[axis]), name + " " + cell.Name);
                    }
                }

                foreach (HullSection section in structure.Sections)
                {
                    foreach (Vec2 point in section.Outline)
                    {
                        Assert.That(point.X, Is.EqualTo((double)(float)point.X), name + ": an outline");
                        Assert.That(point.Y, Is.EqualTo((double)(float)point.Y), name + ": an outline");
                    }
                }
            }

            HitBands bands = TestData.Scenario("steamer_open_sea").Hit!;
            Assert.That(bands.Width.X, Is.EqualTo((double)(float)bands.Width.X), "a band");
        }
    }
}
