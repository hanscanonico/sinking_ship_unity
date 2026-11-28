using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_snapshot_fields.gd. Every snapshot record
    /// declares its persisted fields once, in Fields (SnapshotField): its ToDict() carries
    /// exactly those keys in that order, FromDict() takes every one back, and the wire carries
    /// every one within its kind's quantum (D5, D11). A bonus aboard and a seat's bonus (#310)
    /// among them.
    ///
    /// A snapshot's whole numbers are C# ints here, but the match's seed and its rng's state,
    /// which are 64-bit: each is rolled over the whole of its own range.
    ///
    /// Left out: test_to_dict_carries_the_table waits for MatchSim (#11), whose match it
    /// reads the records of — that ToDict() gives the table's keys in the table's order is
    /// asked here of the filled records (FromDictTakesBackToDict);
    /// test_the_wire_carries_every_field_within_its_quantum waits for WireCodec (#12); and
    /// test_a_quantum_on_any_digested_field_changes_the_digest for SnapshotDigest (#11).
    /// </summary>
    public class SnapshotFieldsTests
    {
        private const long Seed = 71;

        private SimRng _rng = new SimRng();

        [SetUp]
        public void BeforeEach()
        {
            _rng = new SimRng();
            _rng.Seed = Seed;
        }

        /// <summary>A record of some fields with every field set to a roll of its kind.</summary>
        private Dictionary<string, object> Filled(IReadOnlyList<SnapshotField.Row> fields)
        {
            Dictionary<string, object> record = new Dictionary<string, object>();
            foreach (SnapshotField.Row row in fields)
            {
                record[SnapshotField.KeyOf(row)] = Roll(row);
            }

            if (record.ContainsKey("out"))
            {
                record["out"] = (int)record["state"] == (int)PlayerState.PlayerBody.Out;
            }

            return record;
        }

        private object Roll(SnapshotField.Row row)
        {
            string key = SnapshotField.KeyOf(row);
            switch (row.Kind)
            {
                case SnapshotField.Kind.Int:
                    if (key == "state")
                    {
                        return _rng.RandiRange(2, 3);
                    }

                    if (key == "seed" || key == "rng")
                    {
                        return ((long)_rng.Randi() << 32) | _rng.Randi();
                    }

                    return unchecked((int)_rng.Randi());
                case SnapshotField.Kind.Bool:
                    return true;
                case SnapshotField.Kind.Lengths:
                case SnapshotField.Kind.Speeds:
                    return new Vec3(Float(), Float(), Float());
                case SnapshotField.Kind.Amounts:
                    return new[] { Float(), Float(), Float() };
                case SnapshotField.Kind.Name:
                    return "deck_" + _rng.RandiRange(0, 99);
                case SnapshotField.Kind.Ints:
                    return new List<int> { _rng.RandiRange(-9, 9), _rng.RandiRange(0, 99), _rng.RandiRange(0, 7), 3 };
                case SnapshotField.Kind.Records:
                    return new List<Dictionary<string, object>> { Filled(row.Fields!), Filled(row.Fields!) };
                default:
                    return Float();
            }
        }

        private double Float()
        {
            return _rng.RandfRange(-50.0, 50.0);
        }

        /// <summary>A snapshot value told whole: a record's keys in their order, every number to the bit.</summary>
        private static string Told(object? value)
        {
            StringBuilder text = new StringBuilder();
            Tell(text, value);
            return text.ToString();
        }

        private static void Tell(StringBuilder text, object? value)
        {
            switch (value)
            {
                case Dictionary<string, object> record:
                    text.Append('{');
                    foreach (KeyValuePair<string, object> entry in record)
                    {
                        text.Append(entry.Key).Append(':');
                        Tell(text, entry.Value);
                        text.Append(',');
                    }

                    text.Append('}');
                    break;
                case List<Dictionary<string, object>> records:
                    text.Append('[');
                    foreach (Dictionary<string, object> record in records)
                    {
                        Tell(text, record);
                        text.Append(',');
                    }

                    text.Append(']');
                    break;
                case List<int> whole:
                    text.Append("ints[").Append(string.Join(",", whole)).Append(']');
                    break;
                case double[] amounts:
                    text.Append("amounts[");
                    foreach (double amount in amounts)
                    {
                        text.Append(TestData.Text(amount)).Append(',');
                    }

                    text.Append(']');
                    break;
                case Vec3 vector:
                    text.Append(TestData.Text(vector));
                    break;
                case double number:
                    text.Append(TestData.Text(number));
                    break;
                case int number:
                    text.Append("int ").Append(number.ToString(CultureInfo.InvariantCulture));
                    break;
                case long number:
                    text.Append("long ").Append(number.ToString(CultureInfo.InvariantCulture));
                    break;
                case bool flag:
                    text.Append(flag ? "true" : "false");
                    break;
                case string name:
                    text.Append('"').Append(name).Append('"');
                    break;
                default:
                    Assert.Fail("a snapshot holds no " + (value == null ? "null" : value.GetType().Name));
                    break;
            }
        }

        private static List<string> Keys(IReadOnlyList<SnapshotField.Row> fields)
        {
            List<string> keys = new List<string>();
            foreach (SnapshotField.Row row in fields)
            {
                keys.Add(SnapshotField.KeyOf(row));
            }

            return keys;
        }

        [Test]
        public void EveryKindHasItsQuantum()
        {
            Assert.That(SnapshotField.Quantum(SnapshotField.Kind.Length), Is.EqualTo(0.001), "1 mm");
            Assert.That(SnapshotField.Quantum(SnapshotField.Kind.Lengths), Is.EqualTo(0.001), "1 mm a side");
            Assert.That(SnapshotField.Quantum(SnapshotField.Kind.Speeds), Is.EqualTo(0.01), "1 cm/s");
            Assert.That(
                SnapshotField.Quantum(SnapshotField.Kind.Angle), Is.EqualTo(SimMath.DegToRad(0.01)).Within(1e-12), "0.01°");
            Assert.That(SnapshotField.Quantum(SnapshotField.Kind.Degrees), Is.EqualTo(0.01), "0.01°");
            Assert.That(SnapshotField.Quantum(SnapshotField.Kind.Amount), Is.EqualTo(0.001));
            Assert.That(SnapshotField.Quantum(SnapshotField.Kind.Amounts), Is.EqualTo(0.001));
            foreach (SnapshotField.Kind kind in new[]
                {
                    SnapshotField.Kind.Int, SnapshotField.Kind.Bool, SnapshotField.Kind.Name, SnapshotField.Kind.Ints,
                    SnapshotField.Kind.Records,
                })
            {
                Assert.That(SnapshotField.Quantum(kind), Is.EqualTo(0.0), kind + " exactly");
            }
        }

        [Test]
        public void FromDictTakesBackToDict()
        {
            Dictionary<string, object> seat = Filled(PlayerState.Fields);
            Dictionary<string, object> prop = Filled(PropState.Fields);
            Dictionary<string, object> bonus = Filled(BonusState.Fields);
            Dictionary<string, object> simEvent = Filled(SimEvent.Fields);
            Dictionary<string, object> snapshot = Filled(MatchState.Fields);
            snapshot["events"] = new List<Dictionary<string, object>>();
            (string, IReadOnlyList<SnapshotField.Row>, Dictionary<string, object>, Dictionary<string, object>)[] records =
            {
                ("MatchState", MatchState.Fields, snapshot, MatchState.FromDict(snapshot).ToDict((int)snapshot["v"])),
                ("PlayerState", PlayerState.Fields, seat, PlayerState.FromDict(seat).ToDict()),
                ("PropState", PropState.Fields, prop, PropState.FromDict(prop).ToDict()),
                ("BonusState", BonusState.Fields, bonus, BonusState.FromDict(bonus).ToDict()),
                ("SimEvent", SimEvent.Fields, simEvent, SimEvent.FromDict(simEvent).ToDict()),
            };
            foreach ((string name, IReadOnlyList<SnapshotField.Row> fields, Dictionary<string, object> sent,
                Dictionary<string, object> back) in records)
            {
                Assert.That(Told(back), Is.EqualTo(Told(sent)), name + " round-trips");
                Assert.That(new List<string>(back.Keys), Is.EqualTo(Keys(fields)), name + ": to_dict() is FIELDS");
            }
        }

        [Test]
        public void AStateTakenBackLeavesTheLastTicksEvents()
        {
            Dictionary<string, object> snapshot = Filled(MatchState.Fields);
            Assert.That(MatchState.FromDict(snapshot).Events.Count, Is.EqualTo(0), "a report of a tick, not state");
        }

        [Test]
        public void OnlyTheVersionTheEventsAndOutStayOutOfTheDigest()
        {
            List<string> leftOut = new List<string>();
            (string, IReadOnlyList<SnapshotField.Row>)[] records =
            {
                ("MatchState", MatchState.Fields),
                ("PlayerState", PlayerState.Fields),
                ("PropState", PropState.Fields),
                ("BonusState", BonusState.Fields),
                ("SimEvent", SimEvent.Fields),
            };
            foreach ((string name, IReadOnlyList<SnapshotField.Row> fields) in records)
            {
                foreach (SnapshotField.Row row in fields)
                {
                    if (!SnapshotField.Digested(row))
                    {
                        leftOut.Add(name + "." + SnapshotField.KeyOf(row));
                        Assert.That(row.Why, Is.Not.Empty, name + "." + SnapshotField.KeyOf(row) + " says why it is left out");
                    }
                }
            }

            Assert.That(leftOut, Is.EqualTo(new List<string> { "MatchState.v", "MatchState.events", "PlayerState.out" }));
        }
    }
}
