using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The typed statement of one match (D13) — the only way a match starts: its seed, its
    /// seat count, the rules, ship and sinking scenario it plays, who fills the seats, and a
    /// hash of that data so a replay refuses to run against changed numbers. Every path that
    /// starts from a player's choices builds one through MatchChoices.config; the fixed-config
    /// tools, the benches, online rooms and the tests build theirs from the rules alone
    /// (FromRules).
    ///
    /// The Godot game's data is its project's, read wherever a class asks for it; the sim
    /// keeps no static state, so a match's config is where the Data folder it plays from is
    /// kept (DataRoot), and what every part of the match reads from it once — the sea's
    /// physics (Sea), the spatial index's cells (Grid), her props' kinds (Kinds) — is handed
    /// down from here.
    /// </summary>
    public sealed class MatchConfig
    {
        /// <summary>A DataHash and the fields it was worked out from (DataFields).</summary>
        private sealed class Hashed
        {
            public readonly object?[] Fields;
            public readonly string Hash;

            public Hashed(object?[] fields, string hash)
            {
                Fields = fields;
                Hash = hash;
            }
        }

        public long MatchSeed;
        public int Seats;
        public BrawlRules Rules;
        public ShipLayout Ship;
        public SinkScenario Scenario;
        public int CountdownTicks;

        /// <summary>
        /// Seats 0…humans-1 are played locally; the rest are bots of bot_tier. An online
        /// client's counts every seat: the server plays the bots (RoomClient).
        /// </summary>
        public int Humans;

        /// <summary>A BotProfile under Data/bots/, by file name.</summary>
        public string BotTier = "";

        /// <summary>
        /// The battle royale's end, the reference's rule, which the game never plays: one seat
        /// left, or none, as seats go out ends the match (MatchVerdict.Place). Every match of
        /// the game is played for survival — over once nobody is left, or one is and her
        /// sinking is over — where the Godot game played the battle royale unless its data
        /// chose survival. Only the tests held to the Godot game's answers turn it on
        /// (sim/Core.Tests: TestData.AsReference); no data, choice or replay names it.
        /// </summary>
        public bool LastStanding;

        /// <summary>
        /// How bonuses come aboard (#307): the match data's bonus rules, or null for a match
        /// without bonuses.
        /// </summary>
        public BonusRules? BonusRules;

        /// <summary>The Data folder the match reads its sea, its grid and its pacing from.</summary>
        public readonly string DataRoot;

        /// <summary>
        /// Its sinking, baked once from the ship, the scenario and the seed (Schedule()): match
        /// data every MatchSim of this match shares, so a sim resumed from a snapshot never
        /// bakes it again (D5). The must-sink rule's bake may run a slice at a time first
        /// (BakeSome, R20), or come baked from the host (ReceiveSinking, D11).
        /// </summary>
        private SinkSchedule? _schedule;

        /// <summary>Her shapes as every reader of the match builds them (Shapes()).</summary>
        private ShapeStock? _shapes;
        private MustSink.Choosing? _choosing;
        private MustSink.Choice? _received;
        private SeaPhysics? _sea;
        private IndexRules? _grid;
        private PropKinds? _kinds;

        /// <summary>Its DataHash worked out ahead (KeepDataHash), or null.</summary>
        private Hashed? _hashed;

        public MatchConfig(
            string dataRoot,
            long seedValue,
            int seatCount,
            BrawlRules brawlRules,
            ShipLayout layout,
            SinkScenario sinking,
            int countdown = 0)
        {
            DataRoot = dataRoot;
            MatchSeed = seedValue;
            Seats = seatCount;
            Rules = brawlRules;
            Ship = layout;
            Scenario = sinking;
            CountdownTicks = countdown;
        }

        /// <summary>
        /// A match from data alone, for a tool or a test. seatCount overrides the data's seat
        /// count when positive; shipName names the ship of the fleet it is played on, struck in
        /// her open-sea scenario, when it is not the data's — blank for the data's own. The
        /// fleet is the rules' Data folder's when none is given (a test's has its test-only
        /// ships).
        /// </summary>
        public static MatchConfig FromRules(
            MatchRules matchRules, long seedValue, int seatCount = 0, string shipName = "", Fleet? fleet = null)
        {
            ShipLayout layout = matchRules.Ship!;
            SinkScenario sinking = matchRules.Sinking!;
            if (shipName.Length != 0 && shipName != Fleet.NameOf(layout))
            {
                Fleet ships = fleet ?? new Fleet(matchRules.DataRoot);
                layout = ships.Layout(shipName)!;
                sinking = ships.Scenario(shipName)!;
            }

            MatchConfig config = new MatchConfig(
                matchRules.DataRoot,
                seedValue,
                seatCount > 0 ? seatCount : matchRules.Seats,
                matchRules.Rules!,
                layout,
                sinking,
                Ticks.FromSeconds(matchRules.Countdown));
            config.Humans = matchRules.Humans;
            config.BotTier = matchRules.BotTier;
            config.BonusRules = matchRules.BonusRules;
            return config;
        }

        /// <summary>
        /// A scenario played on a clock — that many times quicker than her paced clock (Q20),
        /// its limits too: the same sinking, baked the same, sooner in match time. A copy, so
        /// the loaded data is left as it is and a fast match never shares a normal one's
        /// sinking (ShareSinking); the scenario itself when it already plays on that clock.
        /// </summary>
        public static SinkScenario? Quickened(SinkScenario? scenario, double clock)
        {
            if (scenario == null || SimMath.IsEqualApprox(scenario.Clock, clock))
            {
                return scenario;
            }

            SinkScenario quick = scenario.Copy();
            quick.Clock = clock;
            return quick;
        }

        /// <summary>The sea's physics, the Data folder's, read once.</summary>
        public SeaPhysics Sea()
        {
            if (_sea == null)
            {
                _sea = SeaPhysics.LoadDefault(DataRoot);
            }

            return _sea;
        }

        /// <summary>The spatial index's cells, the Data folder's, read once.</summary>
        public IndexRules Grid()
        {
            if (_grid == null)
            {
                _grid = IndexRules.LoadDefault(DataRoot);
            }

            return _grid;
        }

        /// <summary>
        /// Where the kinds of her props are read: her props' own, as she was loaded, or the
        /// Data folder's for a ship made by hand with none.
        /// </summary>
        public PropKinds Kinds()
        {
            foreach (ShipProp prop in Ship.Props)
            {
                if (prop.Kinds != null)
                {
                    return prop.Kinds;
                }
            }

            if (_kinds == null)
            {
                _kinds = new PropKinds(DataRoot);
            }

            return _kinds;
        }

        /// <summary>The match's sinking (SinkSchedule.ForMatch), built on first asking.</summary>
        public SinkSchedule Schedule()
        {
            if (_schedule == null)
            {
                _schedule = SinkSchedule.ForMatch(this);
            }

            return _schedule;
        }

        /// <summary>The shapes of her every reader of the match builds alike (ShapeStock), kept once.</summary>
        public ShapeStock Shapes()
        {
            if (_shapes == null)
            {
                _shapes = new ShapeStock();
            }

            return _shapes;
        }

        /// <summary>
        /// The match's sinking built as a kind, a SinkSchedule of a tool's own
        /// (SinkSchedule.ForMatch), before anything has asked for it; null, and the one built
        /// left as it is, once something has.
        /// </summary>
        public SinkSchedule? ScheduleAs(SinkSchedule.Maker kind)
        {
            if (_schedule != null)
            {
                return null;
            }

            _schedule = SinkSchedule.ForMatch(this, kind);
            return _schedule;
        }

        /// <summary>
        /// How its hit was chosen and baked: received from the host, or the must-sink rule run
        /// to its end — straight through, or on from where BakeSome left it; null for a match
        /// the physics does not sink.
        /// </summary>
        public MustSink.Choice? Sinking()
        {
            if (_received != null)
            {
                return _received;
            }

            BakeSome(1L << 62);
            return _choosing != null ? _choosing.Choice() : null;
        }

        /// <summary>
        /// Runs the must-sink rule's bakes on by up to so many steps, one after another, so a
        /// scene can spread them across frames; whether they are over — at once for a match
        /// with nothing to bake.
        /// </summary>
        public bool BakeSome(long steps)
        {
            MustSink.Choosing? choosing = Choosing();
            return choosing == null || choosing.Work(steps);
        }

        /// <summary>
        /// The must-sink rule her sinking is chosen by, begun at the first ask, for a host to
        /// run its bakes where it will (MustSink.Choosing.Next); null for a match with nothing
        /// to bake: her sinking received, no structure, or a scenario that is not physical.
        /// </summary>
        public MustSink.Choosing? Choosing()
        {
            if (_received != null || Ship.Structure == null || !Scenario.IsPhysical())
            {
                return null;
            }

            if (_choosing == null)
            {
                SimRng sinkStream = SeedStreams.Derive(MatchSeed, "sink");
                SeaPhysics sea = Sea();
                _choosing = new MustSink.Choosing(Ship.Structure, Scenario, sinkStream, sea);
            }

            return _choosing;
        }

        /// <summary>The steps its bakes have taken so far, for a scene's progress.</summary>
        public long BakeSteps()
        {
            return _choosing != null ? _choosing.Steps() : 0;
        }

        /// <summary>
        /// Takes another's sinking, baked or under way, when it is this match's too — the same
        /// ship, scenario and seed make the same sinking (D7) — and none is under way here;
        /// whether it took it. A scenario is the same when its numbers are: one made again of
        /// the same choices — quickened, or struck by a --hit — is a copy, and still hers.
        /// </summary>
        public bool ShareSinking(MatchConfig? other)
        {
            if (other == null || _choosing != null || _received != null || _schedule != null)
            {
                return false;
            }

            if (!ReferenceEquals(other.Ship, Ship) || other.MatchSeed != MatchSeed)
            {
                return false;
            }

            if (!ReferenceEquals(other.Scenario, Scenario) && Describe(other.Scenario) != Describe(Scenario))
            {
                return false;
            }

            _choosing = other._choosing;
            _received = other._received;
            return _choosing != null || _received != null;
        }

        /// <summary>
        /// Whether another bakes the very sinking this does, under way or made: one took it
        /// from the other (ShareSinking), or it is this one; never before its bakes begin.
        /// </summary>
        public bool SameSinking(MatchConfig? other)
        {
            return other != null && _choosing != null && ReferenceEquals(_choosing, other._choosing);
        }

        /// <summary>
        /// Plays a timeline, the host's, with the hit it was baked from drawn again here
        /// (MustSink.Replay) — never baked here (D11); false, and nothing taken, when this end
        /// cannot draw that hit.
        /// </summary>
        public bool ReceiveSinking(SinkTimeline timeline)
        {
            SimRng sinkStream = SeedStreams.Derive(MatchSeed, "sink");
            MustSink.Choice? chosen = MustSink.Replay(Ship.Structure!, Scenario, sinkStream, timeline);
            if (chosen == null)
            {
                return false;
            }

            _received = chosen;
            return true;
        }

        /// <summary>Every reason this match cannot start; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Seats < 1)
            {
                found.Add("match: at least one seat");
            }

            if (CountdownTicks < 0)
            {
                found.Add("match: countdown must not be negative");
            }

            found.AddRange(Rules.Problems());
            found.AddRange(Ship.Problems(Seats));
            foreach (ShipProp prop in Ship.Props)
            {
                PropKind? kind = prop.PropKind();
                if (kind != null && kind.Solid && Rules.CrateDraft >= prop.Height)
                {
                    found.Add("match: crate_draft must be below every crate's height");
                    break;
                }
            }

            foreach (PropKind? kind in PropKindsOf())
            {
                if (kind != null)
                {
                    found.AddRange(kind.Problems());
                }
            }

            if (BonusRules != null)
            {
                found.AddRange(BonusRules.Problems(Rules));
            }

            found.AddRange(Scenario.Problems());
            if (Scenario.Hit != null && Ship.Structure == null)
            {
                found.Add("match: the sinking's iceberg hit needs a ship with a structure");
            }

            return found;
        }

        /// <summary>
        /// The goal's number as DataHash says it: survival's, from when the Godot game had two
        /// (the battle royale's, 0, the hash never said).
        /// </summary>
        private const int SurvivalGoal = 1;

        /// <summary>
        /// The rule a match ends by, as DataHash says it after the goal: won the tick one seat
        /// is left in (Rust ADR 0107), written as the Rust game writes it, so the two hash the
        /// same data alike. A log recorded before it, when a lone seat played on to her end for
        /// its win, is refused as made with other data rather than played to another result.
        /// </summary>
        private const string WonAtOneLeft = ",won at one left";

        /// <summary>
        /// A hash of every number the match loaded: the rules, ship and scenario, the
        /// countdown, the kinds of her props (#273), the bonus rules and their kinds (#307),
        /// the goal every match is played for, survival's, as the hash has always said it
        /// (SurvivalGoal), and the rule it ends by (WonAtOneLeft) — so a replay recorded before
        /// a match was won at one seat left, or under the battle royale, whose hash left both
        /// out (the reference's, LastStanding, still does), is refused as made of other data,
        /// not played to another result; a match without bonuses hashes as before they came.
        /// The sim's own hash, not the Godot game's: no log or replay crosses between the two.
        /// </summary>
        public string DataHash()
        {
            List<object?> described = new List<object?> { Rules, Ship, Scenario, CountdownTicks, PropKindsOf() };
            if (BonusRules != null)
            {
                described.Add(BonusRules);
            }

            if (!LastStanding)
            {
                described.Add(SurvivalGoal);
            }

            string describedText = Describe(described);
            if (!LastStanding)
            {
                describedText = describedText.Insert(describedText.Length - 1, WonAtOneLeft);
            }

            using (SHA256 hashing = SHA256.Create())
            {
                byte[] hashed = hashing.ComputeHash(Encoding.UTF8.GetBytes(describedText));
                StringBuilder text = new StringBuilder(hashed.Length * 2);
                foreach (byte value in hashed)
                {
                    text.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                }

                return text.ToString();
            }
        }

        /// <summary>
        /// Works out DataHash ahead and keeps it, with the fields it is a function of
        /// (DataFields), for the runner the match is made with later (KeptDataHash): the walk
        /// over her whole ship, a fifth of a second on a liner under the player's Mono, done
        /// where her shapes are warmed (ShapeWarmer) rather than while her drawing's workers
        /// hold the cores. Kept already for the data it holds, it is kept as it is.
        /// </summary>
        public void KeepDataHash()
        {
            Hashed? kept = _hashed;
            if (kept != null && Holds(kept.Fields))
            {
                return;
            }

            object?[] fields = DataFields();
            _hashed = new Hashed(fields, DataHash());
        }

        /// <summary>
        /// DataHash: the one kept ahead (KeepDataHash) while this config holds the very data it
        /// was worked out from (Holds), else worked out now. The same text either way, as
        /// nothing changes a match's loaded data in place (InputLog.Matches, #645).
        /// </summary>
        public string KeptDataHash()
        {
            Hashed? kept = _hashed;
            return kept != null && Holds(kept.Fields) ? kept.Hash : DataHash();
        }

        /// <summary>
        /// What DataHash is a function of, kept as they are now: the rules, ship, scenario and
        /// bonus rules as the instances themselves, the countdown and the end (her prop kinds
        /// follow from her ship). Held with a hash, it lets Holds() skip the walk (#645).
        /// </summary>
        public object?[] DataFields()
        {
            return new object?[] { Rules, Ship, Scenario, CountdownTicks, BonusRules, LastStanding };
        }

        /// <summary>
        /// Whether this config holds the very data some fields (DataFields) kept, told without
        /// walking her ship: the same rules, ship and bonus rules — the instances —, the same
        /// countdown and end, and a scenario that is the same or describes the same (fast and
        /// a chosen hit make a fresh copy each time). Where it answers true, DataHash answers
        /// as it did for the config the fields came from — unless one of those was changed in
        /// place since, which nothing does to a match's loaded data.
        /// </summary>
        public bool Holds(object?[] fields)
        {
            return fields.Length == 6
                && ReferenceEquals(Rules, fields[0])
                && ReferenceEquals(Ship, fields[1])
                && fields[3] is int countdown
                && CountdownTicks == countdown
                && ReferenceEquals(BonusRules, fields[4])
                && fields[5] is bool lastStanding
                && LastStanding == lastStanding
                && (ReferenceEquals(Scenario, fields[2]) || Describe(Scenario) == Describe(fields[2]));
        }

        /// <summary>
        /// Every kind of prop her layout carries, once each, in the order of their names — by
        /// their characters' numbers, the same on every machine.
        /// </summary>
        private List<PropKind?> PropKindsOf()
        {
            List<string> names = new List<string>();
            foreach (ShipProp prop in Ship.Props)
            {
                if (!names.Contains(prop.Kind))
                {
                    names.Add(prop.Kind);
                }
            }

            names.Sort(StringComparer.Ordinal);
            List<PropKind?> kinds = new List<PropKind?>();
            PropKinds from = Kinds();
            foreach (string kindName in names)
            {
                kinds.Add(from.Named(kindName));
            }

            return kinds;
        }

        /// <summary>
        /// A value's saved numbers, as text: what DataHash hashes and what tells two scenarios
        /// of the same numbers as one. The Godot game walks each resource's stored script
        /// variables and writes each as its engine does; here a class of the sim's is its
        /// public fields — but those marked Unsaved, which no file holds, and Unhashed, which no
        /// match plays — in the order of
        /// their names, a list its items, a number its bits (the same text on every runtime),
        /// and anything the walk does not know refuses it rather than leave a number out.
        /// </summary>
        public static string Describe(object? value)
        {
            StringBuilder text = new StringBuilder();
            Describe(value, text, new Dictionary<Type, FieldInfo[]>());
            return text.ToString();
        }

        /// <summary>
        /// Describe's walk, into text; savedOf holds each class's saved fields as the walk first
        /// lists them, kept per walk, never shared, so walks on two threads touch nothing in
        /// common.
        /// </summary>
        private static void Describe(object? value, StringBuilder text, Dictionary<Type, FieldInfo[]> savedOf)
        {
            switch (value)
            {
                case null:
                    text.Append("null");
                    return;
                case bool flag:
                    text.Append(flag ? "true" : "false");
                    return;
                case int whole:
                    text.Append(whole.ToString(CultureInfo.InvariantCulture));
                    return;
                case long wide:
                    text.Append(wide.ToString(CultureInfo.InvariantCulture));
                    return;
                case byte small:
                    text.Append(small.ToString(CultureInfo.InvariantCulture));
                    return;
                case double number:
                    text.Append(BitConverter.DoubleToInt64Bits(number).ToString("x16", CultureInfo.InvariantCulture));
                    return;
                case string words:
                    text.Append('"').Append(words).Append('"');
                    return;
                case Enum choice:
                    text.Append(Convert.ToInt64(choice, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                    return;
                case IList items:
                    text.Append('[');
                    for (int index = 0; index < items.Count; index++)
                    {
                        if (index > 0)
                        {
                            text.Append(',');
                        }

                        Describe(items[index], text, savedOf);
                    }

                    text.Append(']');
                    return;
            }

            Type type = value.GetType();
            if (type.Namespace == null || !type.Namespace.StartsWith("SinkingShip.Core", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("match data: nothing describes a " + type.FullName);
            }

            if (!savedOf.TryGetValue(type, out FieldInfo[]? saved))
            {
                List<FieldInfo> listed = new List<FieldInfo>();
                foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (!field.IsDefined(typeof(UnsavedAttribute), false)
                        && !field.IsDefined(typeof(UnhashedAttribute), false))
                    {
                        listed.Add(field);
                    }
                }

                listed.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                saved = listed.ToArray();
                savedOf.Add(type, saved);
            }

            text.Append('{');
            for (int at = 0; at < saved.Length; at++)
            {
                if (at > 0)
                {
                    text.Append(',');
                }

                text.Append(saved[at].Name).Append('=');
                Describe(saved[at].GetValue(value), text, savedOf);
            }

            text.Append('}');
        }
    }
}
