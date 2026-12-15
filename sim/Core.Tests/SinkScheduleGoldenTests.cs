using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// SinkSchedule, and what reads its poses — ShipPose, WaterFronts, Currents, AirVents and
    /// the water questions of Surfaces — held to what the Godot game's answer over a baked
    /// timeline (SinkScheduleGoldens, printed by tools/godot_goldens/sink_schedule.gd, the
    /// game's extension off). The schedule is handed the bake the bake's own goldens hold to
    /// Godot's last bit (SinkBakeGoldenTests: the rule's hit, its damage as Godot holds it,
    /// baked on the ship as Godot steps her), so until her hull parts every tick the
    /// schedule works out — the hit, her end, her going, each event's, each fall's — and
    /// everything it only reads off the timeline — her lights, her doors, her flows — is
    /// asserted the same, and what it announces on every tick is held by a digest.
    /// A pose is not Godot's bits: Godot keeps her transform, a Basis and a Vector3, in
    /// 32-bit floats, and the sim in 64. Her leans, her transform, her cells' water and what
    /// is read off them at a point are held within the shares below, measured on these runs.
    /// What is chosen off a pose at a point — its cell, whether it is wet, the way out of the
    /// sea — is asserted the same too, and holds at these seeded points; a point lying within
    /// a float's last digit of a face would choose otherwise.
    /// Once a hinge forms in her hull and it parts, her pieces are cut where the sim worked them out and Godot's on
    /// 32-bit vectors (PieceStructure), and the bakes differ from there (SinkBakeGoldenTests):
    /// from that tick on only her pieces, their spans, which stand and how many cells each
    /// has are asserted — her water stands metres from Godot's by her end, as her bakes do; and where her cells' first water runs (WaterFronts), made
    /// from the whole timeline, is held only on the runs whose hull stays whole.
    /// </summary>
    [Reference]
    public class SinkScheduleGoldenTests
    {
        /// <summary>How near a number of a pose is held to Godot's, by what it is: a share of its size, of 1 at least.</summary>
        private static readonly Dictionary<string, double> Within = new Dictionary<string, double>
        {
            { "leans", 1e-6 },
            { "turn", 5e-7 },
            { "origin", 1e-6 },
            { "levels", 5e-6 },
            { "pockets", 1e-9 },
            { "slope", 2e-6 },
            { "water", 1e-5 },
            { "current", 2e-6 },
            { "climb", 1e-6 },
            { "reaches", 1e-9 },
            { "front", 1e-6 },
            { "pours", 1e-9 },
            { "clock", 1e-9 },
        };

        /// <summary>How near two openings' tops stand, in metres, for either to be the way a cell's air goes out.</summary>
        private const double Tied = 1e-5;

        private static IEnumerable<TestCaseData> Runs()
        {
            foreach (string line in SinkScheduleGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] == "run")
                {
                    TestCaseData run = new TestCaseData(words[1]).SetName("TheScheduleAnswersAsGodots(" + words[1] + ")");
                    yield return words[1].Contains("titanic") ? run.SetCategory("Slow") : run;
                }
            }
        }

        [TestCaseSource(nameof(Runs))]
        public void TheScheduleAnswersAsGodots(string run)
        {
            string[] named = run.Split(':');
            string scenarioName = named[0];
            long seed = long.Parse(named[1], CultureInfo.InvariantCulture);
            string ship = scenarioName.EndsWith("_coast", StringComparison.Ordinal)
                ? scenarioName.Substring(0, scenarioName.Length - "_coast".Length)
                : scenarioName.Substring(0, scenarioName.Length - "_open_sea".Length);
            SeaPhysics sea = TestData.Sea();
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout(ship);
            ShipStructure structure = layout.Structure!;
            SinkScenario scenario = TestData.Scenario(scenarioName);
            SinkSchedule schedule = new SinkSchedule(
                scenario, layout.Freeboard, null, structure, sea, GodotsChoice(ship, structure, scenario, seed, sea), TestData.Root);
            schedule.PlaceFalls(layout, rules.RailingHeight, TestData.Grid());
            SinkTimeline timeline = schedule.Timeline()!;
            Surfaces surfaces = TestData.Surfaces(layout);
            List<ShipOpening> more = new List<ShipOpening>(schedule.Damage()!.Openings);
            more.AddRange(schedule.Failing());
            Currents currents = new Currents(rules, structure, more, sea.Gravity);
            AirVents vents = new AirVents(structure, schedule.Passages(), schedule.Failing());
            int parts = timeline.Parents.Length > 1 ? schedule.PhysicsTick(FirstParting(timeline)) : int.MaxValue;
            Tally tally = new Tally();
            int placed = 0;
            int poses = 0;
            int same = 0;
            int chosen = 0;
            int tied = 0;
            ShipPose? pose = null;
            foreach (string line in SinkScheduleGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words.Length < 2 || words[1] != run)
                {
                    continue;
                }

                int tick = words.Length > 2 && words[0] != "piece" && words[0] != "placed" && words[0] != "events"
                    && words[0] != "front" && words[0] != "run" ? Int(words[2]) : 0;
                bool whole = tick < parts;
                switch (words[0])
                {
                    case "run":
                        if (parts == int.MaxValue)
                        {
                            Assert.That(
                                new[] { schedule.HitTick(), schedule.EndTick(), schedule.GoneTick(), schedule.PlungeTick() },
                                Is.EqualTo(new[] { Int(words[2]), Int(words[3]), Int(words[4]), Int(words[5]) }),
                                line);
                            Assert.That(timeline.Count(), Is.EqualTo(Int(words[7])), line);
                        }

                        Assert.That(schedule.HitTick(), Is.EqualTo(Int(words[2])), line);
                        Assert.That(schedule.PieceCount(), Is.EqualTo(Int(words[6])), line);
                        Assert.That(timeline.IsWhole(), Is.EqualTo(words[8] == "1"), line);
                        break;
                    case "piece":
                        {
                            int piece = Int(words[2]);
                            Vec2 span = schedule.SpanOf(piece);
                            tally.Hold("front", span.X, GoldenText.Number(words[3]), line);
                            tally.Hold("front", span.Y, GoldenText.Number(words[4]), line);
                            Assert.That(schedule.ParentOf(piece), Is.EqualTo(Int(words[5])), line);
                            Assert.That(schedule.PieceGoneTick(piece) == -1, Is.EqualTo(Int(words[6]) == -1), line);
                            Assert.That(schedule.StructureOf(piece).Cells.Count, Is.EqualTo(Int(words[7])), line);
                            break;
                        }

                    case "placed":
                        {
                            SinkSchedule.Scheduled scheduled = schedule.ScheduledEvents()[placed];
                            placed++;
                            Assert.That((int)scheduled.Event.Kind, Is.EqualTo(Int(words[2])), line);
                            Assert.That(Word(scheduled.Event.Platform), Is.EqualTo(words[3]), line);
                            Assert.That(scheduled.Event.Railing, Is.EqualTo(Int(words[4])), line);
                            if (scheduled.At < parts)
                            {
                                Assert.That(scheduled.At, Is.EqualTo(Int(words[5])), line);
                                Assert.That(scheduled.WarnedAt, Is.EqualTo(Int(words[6])), line);
                            }

                            break;
                        }

                    case "events":
                        if (parts == int.MaxValue)
                        {
                            List<string> told = new List<string>();
                            for (int at = 0; at < schedule.EndTick() + 90; at++)
                            {
                                foreach (SimEvent simEvent in schedule.EventsAt(at))
                                {
                                    told.Add(
                                        at + " " + (int)simEvent.Kind + " " + simEvent.Cell + " " + Bits(simEvent.HeelDeg));
                                }
                            }

                            Assert.That(told.Count, Is.EqualTo(Int(words[2])), line);
                            Assert.That(Sha(Encoding.UTF8.GetBytes(string.Join("|", told))), Is.EqualTo(words[3]), line);
                        }

                        break;
                    case "front":
                        // Where a cell's first water runs is made from the whole timeline: a hull
                        // that parts has other fronts than Godot's from the start.
                        if (parts == int.MaxValue)
                        {
                            WaterFronts fronts = schedule.WaterFronts()!;
                            int cell = Int(words[2]);
                            Assert.That(fronts.SpreadingCells(), Does.Contain(cell), line);
                            Vec2i of = fronts.OfCell(cell);
                            Assert.That(new[] { of.X, of.Y }, Is.EqualTo(new[] { Int(words[3]), Int(words[4]) }), line);
                            Vec2 span = fronts.SpanOf(cell);
                            Vec4 rect = fronts.RectOf(of.X);
                            double[] expected = GoldenText.Numbers(words, 5, 6);
                            tally.Hold("front", new[] { span.X, span.Y, rect.X, rect.Y, rect.Z, rect.W }, expected, line);
                        }

                        break;
                    case "pose":
                        pose = schedule.PoseAt(tick);
                        poses++;
                        HoldPose(tally, schedule, pose, tick, whole, words, line);
                        break;
                    case "levels":
                        if (whole)
                        {
                            tally.Hold("levels", pose!.Levels, Numbers(words, 3), line);
                        }
                        else
                        {
                            Assert.That(pose!.Levels.Length, Is.EqualTo(Numbers(words, 3).Length), line);
                        }

                        break;
                    case "pockets":
                        if (whole)
                        {
                            tally.Hold("pockets", pose!.Pockets, Numbers(words, 3), line);
                        }

                        break;
                    case "lit":
                        if (whole)
                        {
                            StringBuilder lit = new StringBuilder();
                            foreach (byte light in pose!.Lit)
                            {
                                lit.Append(light);
                            }

                            Assert.That(lit.Length == 0 ? "-" : lit.ToString(), Is.EqualTo(words[3]), line);
                        }

                        break;
                    case "doors":
                        if (whole)
                        {
                            HoldDoors(pose!, words, line);
                        }

                        break;
                    case "flows":
                        Assert.That(pose!.Flows.Length, Is.EqualTo(Int(words[3])), line);
                        if (whole)
                        {
                            Assert.That(Sha(Bytes(pose.Flows)), Is.EqualTo(words[4]), line);
                        }

                        break;
                    case "reached":
                        if (parts == int.MaxValue)
                        {
                            StringBuilder spreading = new StringBuilder();
                            foreach (byte share in pose!.Spreading)
                            {
                                spreading.Append(share);
                            }

                            Assert.That(spreading.Length == 0 ? "-" : spreading.ToString(), Is.EqualTo(words[3]), line);
                            Assert.That(Ints(pose.SpreadCells), Is.EqualTo(words[4]), line);
                            tally.Hold("reaches", pose.Reaches, Numbers(words, 5), line);
                        }

                        break;
                    case "piecepose":
                        {
                            ShipPose own = pose!.Pieces[Int(words[3])];
                            double[] expected = GoldenText.Numbers(words, 4, 15);
                            if (whole)
                            {
                                HoldPlace(tally, own, expected, line);
                            }

                            Assert.That(own.Levels.Length, Is.EqualTo(Int(words[19])), line);
                            break;
                        }

                    case "water":
                        if (whole)
                        {
                            chosen += HoldWater(tally, pose!, surfaces, currents, rules, words, line, ref same);
                        }

                        break;
                    case "decks":
                        surfaces.Honour(pose!);
                        if (whole)
                        {
                            Assert.That(surfaces.HighestPlatform(pose!), Is.EqualTo(Int(words[3])), line);
                            Assert.That(surfaces.Sunk(pose!, 0.5), Is.EqualTo(words[4] == "1"), line);
                            Assert.That(Faces.UpAfter(pose!, (int)Faces.Up.Deck, rules.BraceHoldsTo), Is.EqualTo(Int(words[5])), line);
                            StringBuilder flooded = new StringBuilder();
                            for (int surface = 0; surface < Math.Min(surfaces.Count(), 60); surface++)
                            {
                                flooded.Append(surfaces.Flooded(surface, pose!) ? '1' : '0');
                            }

                            Assert.That(flooded.ToString(), Is.EqualTo(words[6]), line);
                        }

                        break;
                    case "pours":
                        if (whole)
                        {
                            List<Currents.Pour> pours = currents.Pours(pose!);
                            Assert.That(pours.Count, Is.EqualTo(Int(words[3])), line);
                            for (int at = 0; at < pours.Count; at++)
                            {
                                Assert.That(pours[at].Opening.Name, Is.EqualTo(words[4 + (at * 4)]), line);
                                tally.Hold("pours", pours[at].Flow, GoldenText.Number(words[5 + (at * 4)]), line);
                                tally.Hold("pours", pours[at].Speed, GoldenText.Number(words[6 + (at * 4)]), line);
                                Assert.That(pours[at].Lower, Is.EqualTo(Int(words[7 + (at * 4)])), line);
                            }
                        }

                        break;
                    case "vents":
                        if (whole)
                        {
                            string[] ways = words[3].Split(',');
                            for (int cell = 0; cell < structure.Cells.Count; cell++)
                            {
                                tied += HoldWayOut(vents, cell, pose!, Int(ways[cell]), line);
                            }
                        }

                        break;
                    default:
                        Assert.Fail("a line of no kind known: " + line);
                        break;
                }
            }

            Assert.That(poses, Is.EqualTo(14), "every pose of the run asked");
            Assert.That(placed, Is.EqualTo(schedule.ScheduledEvents().Count), "every placed event held");
            TestContext.Out.WriteLine(run + ": " + chosen + " points asked while whole, " + tied
                + " ways out of a cell another opening as high; the worst off by a share of " + tally);
            foreach (KeyValuePair<string, double> worst in tally.Worst)
            {
                Assert.That(worst.Value, Is.LessThan(Within[worst.Key]), run + ": " + worst.Key + " (" + tally.Where[worst.Key] + ")");
            }
        }

        /// <summary>
        /// The rule's choice as Godot's schedule holds it: its hit, its damage as Godot holds
        /// it and that damage baked on the ship as Godot steps her (SinkBakeGoldenTests).
        /// </summary>
        private static MustSink.Choice GodotsChoice(
            string ship, ShipStructure structure, SinkScenario scenario, long seed, SeaPhysics sea)
        {
            MustSink.Choice choice = MustSink.Choose(structure, scenario, SeedStreams.Derive(seed, "sink"), sea);
            HitDamage damage = TestData.DamageAsGodotHolds(choice.Damage!);
            double cap = scenario.BakeCap;
            if (!choice.Sure && scenario.ExplicitHit == null && scenario.SinksWithin > 0.0)
            {
                cap = Math.Min(scenario.SinksWithin, scenario.BakeCap);
            }

            SinkStepper stepper = new SinkStepper(TestData.StructureAsGodotSteps(ship), damage, sea);
            SinkBake bake = new SinkBake(stepper, sea, cap, HullBreak.Of(structure, damage, sea));
            bake.Run(SinkBake.EveryStep);
            MustSink.Choice held = new MustSink.Choice();
            held.Hit = choice.Hit;
            held.Damage = damage;
            held.Timeline = bake.Timeline();
            return held;
        }

        /// <summary>
        /// The second a hinge first forms in her hull, or she first parts: from where her bake
        /// is no longer Godot's (SinkBakeGoldenTests' "broke").
        /// </summary>
        private static double FirstParting(SinkTimeline timeline)
        {
            double first = double.PositiveInfinity;
            for (int piece = 1; piece < timeline.Born.Length; piece++)
            {
                first = Math.Min(first, timeline.Born[piece]);
            }

            foreach (SinkTimeline.Event told in timeline.Events)
            {
                if (told.Kind == SinkTimeline.EventKind.Hinging)
                {
                    first = Math.Min(first, told.Seconds);
                }
            }

            return first;
        }

        private static void HoldPose(
            Tally tally, SinkSchedule schedule, ShipPose pose, int tick, bool whole, string[] words, string line)
        {
            double[] expected = GoldenText.Numbers(words, 3, 20);
            if (!whole)
            {
                Assert.That(string.Join(",", pose.Standing), Is.EqualTo(words[24]), line);
                return;
            }

            HoldPlace(tally, pose, expected, line);
            GoldenText.Same(pose.LurchWarning, expected[15], line);
            GoldenText.Same(pose.Lurch, expected[16], line);
            tally.Hold("slope", pose.SlopeDeg(), expected[17], line);
            tally.Hold("water", pose.HighestWater(), expected[18], line);

            // Her paced clock is made from how far she has flooded over the whole timeline: a
            // hull that parts later paces her a last digit apart from the start.
            if (schedule.PieceCount() == 1)
            {
                GoldenText.Same(schedule.PhysicsAt(tick), expected[19], line);
            }
            else
            {
                tally.Hold("clock", schedule.PhysicsAt(tick), expected[19], line);
            }

            Assert.That(Word(schedule.PhaseAt(tick)), Is.EqualTo(words[23]), line);
            Assert.That(string.Join(",", pose.Standing), Is.EqualTo(words[24]), line);
            Assert.That(pose.Falls.Count, Is.EqualTo(Int(words[25])), line);
            Assert.That(pose.Felled.Count, Is.EqualTo(Int(words[26])), line);
            Assert.That(Names(pose.Collapsed), Is.EqualTo(words[27]), line);
            Assert.That(Names(pose.Collapsing), Is.EqualTo(words[28]), line);
            Assert.That(Ints(pose.BrokenRailings), Is.EqualTo(words[29]), line);
        }

        /// <summary>A pose's sink and leans and its transform against fifteen numbers of a line.</summary>
        private static void HoldPlace(Tally tally, ShipPose pose, double[] expected, string line)
        {
            Basis turn = pose.Transform.Basis;
            Vec3 origin = pose.Transform.Origin;
            tally.Hold("origin", pose.Sink, expected[0], line);
            tally.Hold("leans", pose.TrimDeg, expected[1], line);
            tally.Hold("leans", pose.HeelDeg, expected[2], line);
            tally.Hold(
                "turn",
                new[] { turn.X.X, turn.X.Y, turn.X.Z, turn.Y.X, turn.Y.Y, turn.Y.Z, turn.Z.X, turn.Z.Y, turn.Z.Z },
                new ArraySegment<double>(expected, 3, 9).ToArray(),
                line);
            tally.Hold("origin", new[] { origin.X, origin.Y, origin.Z }, new[] { expected[12], expected[13], expected[14] }, line);
        }

        private static void HoldDoors(ShipPose pose, string[] words, string line)
        {
            int doors = 0;
            if (words[3] != "-")
            {
                foreach (string door in words[3].Split(','))
                {
                    string[] parts = door.Split('=');
                    Assert.That(pose.DoorsShut.ContainsKey(parts[0]), Is.True, line);
                    GoldenText.Same(pose.DoorsShut[parts[0]], GoldenText.Number(parts[1]), parts[0] + ": " + line);
                    doors++;
                }
            }

            Assert.That(pose.DoorsShut.Count, Is.EqualTo(doors), line);
            int opened = 0;
            if (words[4] != "-")
            {
                foreach (string given in words[4].Split(','))
                {
                    string[] parts = given.Split('=');
                    Assert.That(pose.Opened.ContainsKey(parts[0]), Is.True, line);
                    Assert.That(pose.Opened[parts[0]], Is.EqualTo(Int(parts[1])), parts[0] + ": " + line);
                    opened++;
                }
            }

            Assert.That(pose.Opened.Count, Is.EqualTo(opened), line);
        }

        /// <summary>The water at a point of a line under a pose: 1, and what was chosen the same counted.</summary>
        private static int HoldWater(
            Tally tally,
            ShipPose pose,
            Surfaces surfaces,
            Currents currents,
            BrawlRules rules,
            string[] words,
            string line,
            ref int same)
        {
            Vec3 point = new Vec3(Single(words[3]), Single(words[4]), Single(words[5]));
            double[] expected = GoldenText.Numbers(words, 6, 7);
            Vec2 current = currents.At(pose, point);
            tally.Hold(
                "water",
                new[]
                {
                    pose.WorldHeight(point), pose.WaterLevel(point), pose.WaterHeight(point), pose.AboveWater(point),
                    pose.AboveWaterHeld(point),
                },
                new ArraySegment<double>(expected, 0, 5).ToArray(),
                line);
            tally.Hold("current", new[] { current.X, current.Y }, new[] { expected[5], expected[6] }, line);
            Assert.That(pose.InPocket(point), Is.EqualTo(words[13] == "1"), "in a pocket: " + line);
            Assert.That(pose.CellAt(point), Is.EqualTo(Int(words[14])), "its cell: " + line);
            Assert.That(pose.LitAt(point), Is.EqualTo(Int(words[15])), "its light: " + line);
            Assert.That(surfaces.Wet(point, pose), Is.EqualTo(words[16] == "1"), "wet: " + line);
            Surfaces.Climb? climb = surfaces.NearestClimb(point, pose, rules, 8.0, rules.ClimbReach);
            if (words[17] == "-")
            {
                Assert.That(climb, Is.Null, "no way out: " + line);
            }
            else
            {
                Assert.That(climb, Is.Not.Null, "a way out: " + line);
                Assert.That(climb!.Surface, Is.EqualTo(Int(words[17])), "the way out: " + line);
                tally.Hold(
                    "climb",
                    new[] { climb.Stand.X, climb.Stand.Y, climb.Stand.Z, climb.Aim.X, climb.Aim.Y, climb.Aim.Z },
                    GoldenText.Numbers(words, 18, 6),
                    line);
            }

            same++;
            return 1;
        }

        /// <summary>
        /// The way a cell's air goes out against Godot's: the same opening, or one whose top
        /// stands as high to within Tied — the first of those as high goes, and which are as
        /// high is the last digit of a 32-bit transform there. 1 where it is another.
        /// </summary>
        private static int HoldWayOut(AirVents vents, int cell, ShipPose pose, int expected, string line)
        {
            int way = vents.WayOut(cell, pose);
            if (way == expected)
            {
                return 0;
            }

            Assert.That(way != -1 && expected != -1, Is.True, "cell " + cell + ": " + line);
            List<Aabb> spans = (List<Aabb>)typeof(AirVents)
                .GetField("_spans", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(vents)!;
            Assert.That(
                AirVents.TopOf(pose.Transform, spans[way]),
                Is.EqualTo(AirVents.TopOf(pose.Transform, spans[expected])).Within(Tied),
                "cell " + cell + ": " + line);
            return 1;
        }

        private static double[] Numbers(string[] words, int from)
        {
            return words[from] == "-" ? Array.Empty<double>() : GoldenText.Numbers(words, from, words.Length - from);
        }

        private static string Word(string named) => named.Length == 0 ? "-" : named.Replace(' ', '_');

        private static string Names(List<string> names)
        {
            List<string> words = new List<string>();
            foreach (string named in names)
            {
                words.Add(Word(named));
            }

            return words.Count == 0 ? "-" : string.Join(",", words);
        }

        private static string Ints(List<int> values) => values.Count == 0 ? "-" : string.Join(",", values);

        private static int Int(string word) => int.Parse(word, CultureInfo.InvariantCulture);

        private static double Single(string word)
        {
            return BitConverter.Int32BitsToSingle(int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        private static string Bits(double value)
        {
            return BitConverter.DoubleToInt64Bits(value).ToString("x16", CultureInfo.InvariantCulture);
        }

        private static byte[] Bytes(double[] numbers)
        {
            byte[] bytes = new byte[numbers.Length * 8];
            for (int index = 0; index < numbers.Length; index++)
            {
                byte[] one = BitConverter.GetBytes(numbers[index]);
                if (!BitConverter.IsLittleEndian)
                {
                    Array.Reverse(one);
                }

                Buffer.BlockCopy(one, 0, bytes, index * 8, 8);
            }

            return bytes;
        }

        private static string Sha(byte[] bytes)
        {
            using (SHA256 hashing = SHA256.Create())
            {
                StringBuilder text = new StringBuilder();
                foreach (byte one in hashing.ComputeHash(bytes))
                {
                    text.Append(one.ToString("x2", CultureInfo.InvariantCulture));
                }

                return text.ToString();
            }
        }

        /// <summary>The worst a number of each kind stood from Godot's, as a share of its size, of 1 at least.</summary>
        private sealed class Tally
        {
            public readonly Dictionary<string, double> Worst = new Dictionary<string, double>();
            public readonly Dictionary<string, string> Where = new Dictionary<string, string>();

            public void Hold(string kind, double actual, double expected, string line)
            {
                if (double.IsNaN(expected) || double.IsInfinity(expected) || double.IsNaN(actual) || double.IsInfinity(actual))
                {
                    GoldenText.Same(actual, expected, kind + ": " + line);
                    return;
                }

                double off = Math.Abs(actual - expected) / Math.Max(Math.Abs(expected), 1.0);
                if (!Worst.TryGetValue(kind, out double worst) || off > worst)
                {
                    Worst[kind] = off;
                    Where[kind] = line.Length > 160 ? line.Substring(0, 160) : line;
                }
            }

            public void Hold(string kind, double[] actual, double[] expected, string line)
            {
                Assert.That(actual.Length, Is.EqualTo(expected.Length), kind + ": " + line);
                for (int index = 0; index < expected.Length; index++)
                {
                    Hold(kind, actual[index], expected[index], line);
                }
            }

            public override string ToString()
            {
                List<string> told = new List<string>();
                foreach (KeyValuePair<string, double> worst in Worst)
                {
                    told.Add(worst.Key + " " + worst.Value.ToString("E1", CultureInfo.InvariantCulture));
                }

                told.Sort(string.CompareOrdinal);
                return string.Join(", ", told);
            }
        }
    }
}
