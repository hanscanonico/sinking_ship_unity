using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core.Net;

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
    /// The wire is WireCodec's, its numbers varints where Godot compresses them (WireCodec).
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

        /// <summary>
        /// Fields with no variable of their own: the format version, a seat's derived out and
        /// its last input, spread over four variables.
        /// </summary>
        private static readonly string[] Composite = { "v", "out", "last_input" };

        /// <summary>
        /// Whether a record has a variable a table's row names: the row's snake_case name is
        /// the Godot variable's, the record's here the same in PascalCase.
        /// </summary>
        private static bool HasVariable(object record, string name)
        {
            StringBuilder pascal = new StringBuilder();
            foreach (string word in name.Split('_'))
            {
                pascal.Append(char.ToUpperInvariant(word[0])).Append(word.Substring(1));
            }

            System.Type type = record.GetType();
            return type.GetField(pascal.ToString()) != null || type.GetProperty(pascal.ToString()) != null;
        }

        [Test]
        public void ToDictCarriesTheTable()
        {
            MatchSim sim = Sims.Sim(3, null, TestData.Layout("steamer"));
            Sims.Step(sim, 3);
            Sims.BringAboard(sim, 4);
            MatchState state = sim.State;
            state.Events = new List<SimEvent> { SimEvent.PropHit(2, 1, 0) };
            (string, IReadOnlyList<SnapshotField.Row>, Dictionary<string, object>, object)[] made =
            {
                ("MatchState", MatchState.Fields, state.ToDict(MatchSim.SnapshotVersion), state),
                ("PlayerState", PlayerState.Fields, state.Seats[0].ToDict(), state.Seats[0]),
                ("PropState", PropState.Fields, state.Props[0].ToDict(), state.Props[0]),
                ("BonusState", BonusState.Fields, state.Bonuses[0].ToDict(), state.Bonuses[0]),
                ("SimEvent", SimEvent.Fields, state.Events[0].ToDict(), state.Events[0]),
            };
            foreach ((string name, IReadOnlyList<SnapshotField.Row> fields, Dictionary<string, object> dict,
                object record) in made)
            {
                foreach (SnapshotField.Row row in fields)
                {
                    Assert.That(
                        System.Array.IndexOf(Composite, row.Name) >= 0 || HasVariable(record, row.Name),
                        Is.True,
                        name + "." + row.Name + " is a variable of the record");
                }

                Assert.That(new List<string>(dict.Keys), Is.EqualTo(Keys(fields)), name + ": to_dict() is FIELDS");
            }
        }

        [Test]
        public void AQuantumOnAnyDigestedFieldChangesTheDigest()
        {
            Dictionary<string, object> snapshot = Filled(MatchState.Fields);
            string digest = SnapshotDigest.Quantized(snapshot);
            List<(string, System.Action<Dictionary<string, object>>, bool)> nudges = Nudges(
                MatchState.Fields, snapshot, "snapshot", whole => whole, true);
            Assert.That(nudges.Count, Is.GreaterThan(60), "every field of every record");
            foreach ((string where, System.Action<Dictionary<string, object>> change, bool counted) in nudges)
            {
                Dictionary<string, object> changed = Snapshots.Deep(snapshot);
                change(changed);
                if (counted)
                {
                    Assert.That(SnapshotDigest.Quantized(changed), Is.Not.EqualTo(digest), where + " is digested");
                }
                else
                {
                    Assert.That(SnapshotDigest.Quantized(changed), Is.EqualTo(digest), where + " is left out");
                }
            }
        }

        /// <summary>
        /// Each field of a record under some fields, as (path, a change of it by one quantum
        /// applied to a copy of the snapshot, whether it is digested). Reach takes the snapshot
        /// copy to the record.
        /// </summary>
        private static List<(string, System.Action<Dictionary<string, object>>, bool)> Nudges(
            IReadOnlyList<SnapshotField.Row> fields,
            Dictionary<string, object> record,
            string path,
            System.Func<Dictionary<string, object>, Dictionary<string, object>> reach,
            bool digested)
        {
            List<(string, System.Action<Dictionary<string, object>>, bool)> nudges =
                new List<(string, System.Action<Dictionary<string, object>>, bool)>();
            foreach (SnapshotField.Row row in fields)
            {
                string key = SnapshotField.KeyOf(row);
                string where = path + "." + key;
                bool counted = digested && SnapshotField.Digested(row);
                if (row.Kind == SnapshotField.Kind.Records)
                {
                    int count = ((List<Dictionary<string, object>>)record[key]).Count;
                    for (int index = 0; index < count; index++)
                    {
                        int at = index;
                        System.Func<Dictionary<string, object>, Dictionary<string, object>> inner =
                            whole => ((List<Dictionary<string, object>>)reach(whole)[key])[at];
                        nudges.AddRange(
                            Nudges(
                                row.Fields!,
                                ((List<Dictionary<string, object>>)record[key])[index],
                                where + "[" + index + "]",
                                inner,
                                counted));
                    }

                    continue;
                }

                double quantum = SnapshotField.Quantum(row.Kind);
                SnapshotField.Kind kind = row.Kind;
                System.Action<Dictionary<string, object>> change = whole =>
                {
                    Dictionary<string, object> at = reach(whole);
                    at[key] = Nudged(at[key], kind, quantum);
                };
                nudges.Add((where, change, counted));
            }

            return nudges;
        }

        /// <summary>
        /// A value, a field of a kind, moved by one quantum (or by one, for a field kept
        /// exactly).
        /// </summary>
        private static object Nudged(object value, SnapshotField.Kind kind, double quantum)
        {
            switch (kind)
            {
                case SnapshotField.Kind.Length:
                case SnapshotField.Kind.Angle:
                case SnapshotField.Kind.Degrees:
                case SnapshotField.Kind.Amount:
                    return (double)value + quantum;
                case SnapshotField.Kind.Bool:
                    return !(bool)value;
                case SnapshotField.Kind.Int:
                    return value is long wide ? (object)unchecked(wide + 1) : unchecked((int)value + 1);
                case SnapshotField.Kind.Name:
                    return (string)value + "_";
                case SnapshotField.Kind.Lengths:
                case SnapshotField.Kind.Speeds:
                    return (Vec3)value + new Vec3(quantum, 0.0, 0.0);
                case SnapshotField.Kind.Amounts:
                    double[] amounts = (double[])((double[])value).Clone();
                    amounts[0] += quantum;
                    return amounts;
                case SnapshotField.Kind.Ints:
                    List<int> whole = new List<int>((List<int>)value);
                    whole[0] += 1;
                    return whole;
                default:
                    return value;
            }
        }

        /// <summary>What a Vector3's single precision may add to a quantum's rounding, at 50 m.</summary>
        private const double VectorRounding = 4e-6;

        [Test]
        public void TheWireCarriesEveryFieldWithinItsQuantum()
        {
            Dictionary<string, object> snapshot = Filled(MatchState.Fields);
            WireCodec codec = new WireCodec(string.Concat(System.Linq.Enumerable.Repeat("71", 32)));
            SnapshotPacket? packet = codec.DecodeSnapshot(codec.EncodeSnapshot(snapshot, 1, 2, 3));
            Assert.That(packet, Is.Not.Null, "the snapshot decodes");
            WireWithinQuantum(MatchState.Fields, snapshot, packet!.Snapshot, "snapshot");
        }

        private static void WireWithinQuantum(
            IReadOnlyList<SnapshotField.Row> fields, Dictionary<string, object> sent, Dictionary<string, object> back, string path)
        {
            Assert.That(new List<string>(back.Keys), Is.EqualTo(new List<string>(sent.Keys)), path + " carries its table's keys");
            foreach (SnapshotField.Row row in fields)
            {
                string key = SnapshotField.KeyOf(row);
                string where = path + "." + key;
                double quantum = SnapshotField.Quantum(row.Kind);
                if (row.Kind == SnapshotField.Kind.Records)
                {
                    List<Dictionary<string, object>> sentRecords = (List<Dictionary<string, object>>)sent[key];
                    List<Dictionary<string, object>> backRecords = (List<Dictionary<string, object>>)back[key];
                    Assert.That(backRecords.Count, Is.EqualTo(sentRecords.Count), where);
                    for (int index = 0; index < System.Math.Min(backRecords.Count, sentRecords.Count); index++)
                    {
                        WireWithinQuantum(row.Fields!, sentRecords[index], backRecords[index], where + "[" + index + "]");
                    }
                }
                else if (quantum == 0.0)
                {
                    Assert.That(Told(back[key]), Is.EqualTo(Told(sent[key])), where);
                }
                else
                {
                    double off = WireCodecTests.Farthest(sent[key], back[key]);
                    Assert.That(off <= (quantum * 0.5) + VectorRounding, Is.True, where + " off by " + off);
                }
            }
        }
    }
}
