using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core.Data;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The loaders of the sinking's resources (SinkScenario with its keyframes, events and
    /// pacing, SinkPacing) on the exported Data, a resource written as a file of its own
    /// ({"external": path}, DataFiles), and the two small value classes ported with them
    /// (SnapshotField, BonusState). These are the sim's own tests: the Godot game's resources
    /// load themselves, and its test_snapshot_fields.gd is SnapshotFieldsTests.
    /// </summary>
    public class SinkDataTests
    {
        [Test]
        public void EveryScenarioLoadsSound()
        {
            int scenarios = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(TestData.Root, "sinking"), "*.json"))
            {
                SinkScenario scenario = TestData.Scenario(Path.GetFileNameWithoutExtension(file));
                Assert.That(scenario.Problems(), Is.Empty, file);
                Assert.That(scenario.IsPhysical(), Is.True, file + ": sunk by the physics");
                Assert.That(scenario.Hit, Is.Not.Null, file + ": bands to draw her hit from");
                Assert.That(scenario.BakeCap, Is.GreaterThan(0.0), file);
                Assert.That(scenario.Paced(TestData.Root).Length, Is.EqualTo(900.0), file + ": the shared pacing");
                scenarios++;
            }

            Assert.That(scenarios, Is.EqualTo(13));
        }

        [Test]
        public void AScenarioReadsItsPartsInlineAndFromTheirOwnFiles()
        {
            string text = File.ReadAllText(Path.Combine(TestData.Root, "sinking", "steamer_open_sea.json"));
            string keyframe = "{\"class\": \"SinkKeyframe\", \"at\": 12.5, \"sink\": 0.25, \"trim_deg\": 3.0, "
                + "\"heel_deg\": -4.0, \"phase\": \"listing\"}";
            string happening = "{\"class\": \"SinkEvent\", \"kind\": 1, \"at\": 40.0, \"warning\": 2.0, "
                + "\"heel_deg\": 6.0, \"duration\": 1.5, \"platform\": \"boat_deck\", \"railing\": 3}";
            string changed = Replaced(text, "\"keyframes\": []", "\"keyframes\": [" + keyframe + "]");
            changed = Replaced(changed, "\"events\": []", "\"events\": [" + happening + "]");
            changed = Replaced(changed, "\"pacing\": null", "\"pacing\": {\"external\": \"rules/sink_pacing.json\"}");
            JsonValue value = Json.Parse(changed);
            SinkScenario scenario = SinkingLoaders.ReadSinkScenario(value, "changed", new DataFiles(TestData.Root));
            Assert.That(scenario.Keyframes.Count, Is.EqualTo(1));
            SinkKeyframe read = scenario.Keyframes[0];
            Assert.That(new[] { read.At, read.Sink, read.TrimDeg, read.HeelDeg }, Is.EqualTo(new[] { 12.5, 0.25, 3.0, -4.0 }));
            Assert.That(read.Phase, Is.EqualTo("listing"));
            Assert.That(scenario.Events.Count, Is.EqualTo(1));
            SinkEvent told = scenario.Events[0];
            Assert.That((int)told.Kind, Is.EqualTo(1));
            Assert.That(
                new[] { told.At, told.Warning, told.HeelDeg, told.Duration }, Is.EqualTo(new[] { 40.0, 2.0, 6.0, 1.5 }));
            Assert.That(told.Platform, Is.EqualTo("boat_deck"));
            Assert.That(told.Railing, Is.EqualTo(3));
            Assert.That(scenario.Pacing, Is.Not.Null, "its own pacing, read from the file it names");
            Assert.That(scenario.Pacing!.Length, Is.EqualTo(900.0));
            Assert.That(scenario.Paced(TestData.Root), Is.SameAs(scenario.Pacing), "its own pacing before the shared one");

            // A file of its own with no folder to read it from is refused, as is one not there.
            Assert.That(
                () => SinkingLoaders.ReadSinkScenario(value, "changed"),
                Throws.TypeOf<DataException>().With.Message.Contains("rules/sink_pacing.json"));
            JsonValue missing = Json.Parse(Replaced(changed, "rules/sink_pacing.json", "rules/no_such.json"));
            Assert.That(
                () => SinkingLoaders.ReadSinkScenario(missing, "changed", new DataFiles(TestData.Root)),
                Throws.TypeOf<DataException>().With.Message.Contains("rules/no_such.json"));

            // And a field no longer in the data is refused, as every loader refuses one.
            JsonValue stale = Json.Parse(Replaced(text, "\"bake_cap\"", "\"baked_cap\""));
            Assert.That(() => SinkingLoaders.ReadSinkScenario(stale, "stale"), Throws.TypeOf<DataException>());
        }

        [Test]
        public void AnExternalPathIsOneFieldNamingAFile()
        {
            Assert.That(DataFiles.ExternalPath(Json.Parse("{\"external\": \"rules/brawl.json\"}")), Is.EqualTo("rules/brawl.json"));
            Assert.That(DataFiles.ExternalPath(Json.Parse("{\"external\": \"a.json\", \"more\": 1}")), Is.Null);
            Assert.That(DataFiles.ExternalPath(Json.Parse("{\"class\": \"SinkPacing\"}")), Is.Null);
            Assert.That(DataFiles.ExternalPath(Json.Parse("{\"external\": 3}")), Is.Null);
        }

        [Test]
        public void SnapshotFieldsQuantizeAndReadBack()
        {
            Assert.That(SnapshotField.Quanta(SnapshotField.Kind.Length, 1.2344), Is.EqualTo(new long[] { 1234 }));
            Assert.That(SnapshotField.FromQuanta(SnapshotField.Kind.Length, new long[] { 1234 }), Is.EqualTo(1.234).Within(1e-12));
            long[] vector = SnapshotField.Quanta(SnapshotField.Kind.Lengths, new Vec3(1.0, -2.5, 0.0004));
            Assert.That(vector, Is.EqualTo(new long[] { 1000, -2500, 0 }));
            Vec3 back = SnapshotField.VectorFromQuanta(SnapshotField.Kind.Lengths, vector);
            Assert.That(new[] { back.X, back.Y, back.Z }, Is.EqualTo(new[] { 1.0, -2.5, 0.0 }).Within(1e-12));
            long[] amounts = SnapshotField.Quanta(SnapshotField.Kind.Amounts, new[] { 0.5, 2.0 });
            Assert.That(amounts, Is.EqualTo(new long[] { 500, 2000 }));
            Assert.That(
                SnapshotField.AmountsFromQuanta(SnapshotField.Kind.Amounts, amounts),
                Is.EqualTo(new[] { 0.5, 2.0 }).Within(1e-12));
            Assert.That(SnapshotField.Quantized(SnapshotField.Kind.Length), Is.True);
            Assert.That(SnapshotField.Quantized(SnapshotField.Kind.Int), Is.False);
        }

        [Test]
        public void ABonusStateReadsBackFromItsDict()
        {
            BonusState state = new BonusState(4, 2, 7);
            Dictionary<string, object> entry = state.ToDict();
            List<string> keys = new List<string>(entry.Keys);
            List<string> rows = new List<string>();
            foreach (SnapshotField.Row row in BonusState.Fields)
            {
                rows.Add(row.Name);
            }

            Assert.That(keys, Is.EqualTo(rows), "a row per key, in its order");
            BonusState back = BonusState.FromDict(entry);
            Assert.That(new[] { back.Planned, back.Kind, back.Spot }, Is.EqualTo(new[] { 4, 2, 7 }));
            BonusState loose = BonusState.Loose(1, 9, 2, new Vec3(1.0, 2.0, 3.0), true);
            loose.Loosed = 40;
            loose.Loser = 3;
            loose.Knocker = 5;
            BonusState again = BonusState.FromDict(loose.ToDict());
            Assert.That(
                new[] { again.Kind, again.Id, again.Piece, again.Spot, again.Loosed, again.Loser, again.Knocker },
                Is.EqualTo(new[] { 1, 9, 2, -1, 40, 3, 5 }),
                "a loose one, knocked loose (Rust ADR 0105, 0113)");
            Assert.That(again.Pos, Is.EqualTo(new Vec3(1.0, 2.0, 3.0)));
            Assert.That(again.Afloat, Is.True);
            Assert.That(new BonusState().Planned, Is.EqualTo(-1), "put aboard by hand unless told");
        }

        private static string Replaced(string text, string old, string with)
        {
            Assert.That(text, Does.Contain(old));
            return text.Replace(old, with);
        }
    }
}
