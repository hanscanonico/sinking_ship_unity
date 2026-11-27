using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// HitMapper, MustSink, SinkBake with BakePiece and HullBreak, and SinkTimeline, held to
    /// what the Godot game chooses and bakes (SinkBakeGoldens, printed by
    /// tools/godot_goldens/sink_bake.gd): every ship and scenario under Data/sinking at seed
    /// 1701, and the steamer's at 7 and 4242.
    /// On a ship as Godot holds her (TestData.StructureAsGodotHolds) the must-sink rule is run
    /// as a match runs it: how the hit was come by, the hit, the walls it weakens, the doors
    /// that jam and each gash's area are Godot's to the last bit, and each gash's centre and
    /// size and its trace are once cast to the 32-bit floats Godot keeps them as. That damage,
    /// its gashes so cast, is then baked on the ship as Godot steps her
    /// (TestData.StructureAsGodotSteps) to the bound the rule bakes it to: every step's second
    /// and her water at it go into a running SHA-256 held to Godot's every 200 steps, and how
    /// it ends, her events, every number the timeline keeps and the timeline read between its
    /// states are Godot's to the last bit — until her hull parts, where she breaks: the pieces
    /// are cut by PieceStructure, whose cuts Godot rounds to 32-bit vectors and the sim does
    /// not, so from her parting on she is held to her outcome (PartedShare) and to the same
    /// things telling the sinking apart (Told).
    /// Two numbers of an unbroken bake are not Godot's bits: the way a funnel falls, which
    /// Godot keeps in a 32-bit vector before the timeline rounds it to a millionth
    /// (AlongWithin), and the second a cell's lamps short, read off a cell's middle that
    /// Godot sums in 32-bit vectors (ShortWithin).
    /// As the sim loads a ship — the double nearest each component's text — the rule must
    /// still choose Godot's hit, to the last bit of its origin, and bake it to the same end;
    /// how far the bake then stands from Godot's is measured and told, and held to GoneShare
    /// of the second she goes and to LoadedLevel at the samples before anything else gives way
    /// in her than in Godot's (but on the small Titanic, two of whose gashes lie elsewhere as
    /// loaded: LoadedGash, SameGash).
    /// </summary>
    public class SinkBakeGoldenTests
    {
        /// <summary>
        /// The way a funnel falls may differ by this, each component: a 32-bit float's rounding
        /// of a unit vector, then the timeline's millionth.
        /// </summary>
        private const double AlongWithin = 2e-6;

        /// <summary>
        /// The seconds a cell's lamps may short sooner or later by: the second is read off
        /// how far her water stands from them, and they hang at the cell's middle, which Godot
        /// works out as a sum of 32-bit vectors and the sim in doubles (ShipPower.LampGaps).
        /// </summary>
        private const double ShortWithin = 1e-4;

        /// <summary>
        /// The share of the second Godot's ship is gone that a ship that parted may be gone
        /// sooner or later by, baked from the same bits up to her parting.
        /// </summary>
        private const double PartedShare = 0.05;

        /// <summary>
        /// The share of the second Godot's ship is gone that the ship as the sim loads her may
        /// be gone sooner or later by.
        /// </summary>
        private const double GoneShare = 0.05;

        /// <summary>
        /// How far, in metres, the sea and a cell's head may stand from Godot's at a sample of
        /// the timeline on a ship as the sim loads her, before anything has given way in her
        /// that had not in Godot's.
        /// </summary>
        private const double LoadedLevel = 0.05;

        /// <summary>
        /// How far, in metres, a gash's centre or size may stand from Godot's on a ship as the
        /// sim loads her, and the share its area may be off by: a gash is clipped
        /// to its cell, and how far out it lies is her half breadth at its middle, read off the
        /// hull section that middle falls in. On every ship but one they stand within 5e-6 m;
        /// two of the small Titanic's gashes have their middles on the joint of two sections
        /// (x = 60.905 and 69.28), where Godot's 32-bit cell corners put them a float's last
        /// digit into the next section and its half breadth, 0.42 m and 0.12 m further out.
        /// </summary>
        private const double LoadedGash = 0.5;

        private const double LoadedArea = 0.05;

        /// <summary>
        /// A ship as the sim loads her is held to LoadedLevel at her samples only where her
        /// gashes lie within this of Godot's, in metres: with a gash lying elsewhere (the small
        /// Titanic's) it is another flooding, held to its end and its second alone, and what its
        /// samples stand off by is told and not held.
        /// </summary>
        private const double SameGash = 1e-4;

        /// <summary>The words of a told line: told, its run, kind, name and piece, and six numbers.</summary>
        private const int ToldWords = 11;

        private static readonly int[] ToldKinds =
        {
            (int)SinkTimeline.EventKind.Gone,
            (int)SinkTimeline.EventKind.Plunging,
            (int)SinkTimeline.EventKind.Lurched,
            (int)SinkTimeline.EventKind.BoatsUseless,
            (int)SinkTimeline.EventKind.GaveWay,
            (int)SinkTimeline.EventKind.FunnelFalling,
            (int)SinkTimeline.EventKind.PowerLost,
            (int)SinkTimeline.EventKind.LightsOut,
            (int)SinkTimeline.EventKind.HullStressed,
            (int)SinkTimeline.EventKind.Grounded,
            (int)SinkTimeline.EventKind.Hinging,
            (int)SinkTimeline.EventKind.Parted,
        };

        /// <summary>Every run the script printed: its scenario's file name and its seed.</summary>
        public static IEnumerable<TestCaseData> Runs()
        {
            foreach (string line in SinkBakeGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] == "choice")
                {
                    // The Titanics bake for seconds each: in the Slow category.
                    TestCaseData run = new TestCaseData(words[1]);
                    yield return words[1].Contains("titanic") ? run.SetCategory("Slow") : run;
                }
            }
        }

        [TestCaseSource(nameof(Runs))]
        public void TheRuleChoosesGodotsHitAndBakesItToTheLastBit(string run)
        {
            Golden golden = new Golden(run);
            SeaPhysics sea = TestData.Sea();
            SinkScenario scenario = TestData.ScenarioAsGodotHolds(golden.Scenario);
            ShipStructure structure = TestData.StructureAsGodotHolds(golden.Ship);
            Stopwatch watch = Stopwatch.StartNew();
            MustSink.Choice choice = MustSink.Choose(
                structure, scenario, SeedStreams.Derive(golden.Seed, "sink"), sea);
            long chose = watch.ElapsedMilliseconds;
            golden.HoldsChoice(choice, true);

            // Baked again as the rule baked it, on the bits Godot steps.
            HitDamage damage = TestData.DamageAsGodotHolds(choice.Damage!);
            watch.Restart();
            SinkStepper stepper = new SinkStepper(TestData.StructureAsGodotSteps(golden.Ship), damage, sea);
            SinkBake bake = new SinkBake(stepper, sea, golden.Cap, HullBreak.Of(structure, damage, sea));
            bake.Run(SinkBake.EveryStep);
            SinkTimeline timeline = bake.Timeline();
            long baked = watch.ElapsedMilliseconds;
            int exact = golden.HoldsMarks(bake);
            if (golden.Broke == -1)
            {
                golden.HoldsOutcome(bake, timeline);
                golden.HoldsEvents(timeline);
                golden.HoldsTimeline(timeline);
            }
            else
            {
                golden.HoldsParting(bake, timeline);
            }

            TestContext.Out.WriteLine(
                run + ": chosen in " + chose + " ms, baked again in " + baked + " ms; " + exact + " of "
                + bake.Steps() + " steps to the last bit" + (golden.Broke == -1 ? "" : ", parted at step " + golden.Broke)
                + "; gone at " + Told(timeline.GoneAt) + " (Godot's " + Told(golden.GoneAt) + ")");
        }

        [TestCaseSource(nameof(Runs))]
        public void AShipAsLoadedTakesGodotsHitToTheSameEnd(string run)
        {
            Golden golden = new Golden(run);
            SeaPhysics sea = TestData.Sea();
            SinkScenario scenario = TestData.Scenario(golden.Scenario);
            ShipStructure structure = TestData.Structure(golden.Ship);
            MustSink.Choice choice = MustSink.Choose(
                structure, scenario, SeedStreams.Derive(golden.Seed, "sink"), sea);
            golden.HoldsChoice(choice, false);
            Assert.That(golden.GashOff, Is.LessThan(LoadedGash), run + ": where her gashes lie");
            Assert.That(golden.AreaOff, Is.LessThan(LoadedArea), run + ": her gashes' areas");
            SinkTimeline timeline = choice.Timeline!;
            Assert.That((int)timeline.End, Is.EqualTo(golden.End), run + ": how she ends");
            string parted = golden.TellsApart(timeline, out int sameTold);
            double goneOff = 0.0;
            if (golden.GoneAt >= 0.0)
            {
                Assert.That(timeline.GoneAt, Is.GreaterThanOrEqualTo(0.0), run + ": she goes, as Godot's does");
                goneOff = Math.Abs(timeline.GoneAt - golden.GoneAt) / golden.GoneAt;
                Assert.That(goneOff, Is.LessThan(GoneShare), run + ": gone when Godot's is");
            }
            else
            {
                Assert.That(timeline.GoneAt, Is.EqualTo(-1.0), run + ": she never goes, as Godot's does not");
            }

            double worst = golden.SamplesOff(timeline, sameTold, out int held, out int samples);
            if (golden.GashOff < SameGash)
            {
                Assert.That(worst, Is.LessThan(LoadedLevel), run + ": her samples before anything else gives way");
            }
            TestContext.Out.WriteLine(
                run + ": gone at " + Told(timeline.GoneAt) + " (Godot's " + Told(golden.GoneAt) + ", off by a share of "
                + goneOff.ToString("E1", CultureInfo.InvariantCulture) + "); " + timeline.Steps + " steps (Godot's "
                + golden.Steps + "); " + held + " of " + samples + " samples held, the worst off by "
                + worst.ToString("E1", CultureInfo.InvariantCulture) + " m; her gashes within "
                + golden.GashOff.ToString("E1", CultureInfo.InvariantCulture) + " m, their areas within a share of "
                + golden.AreaOff.ToString("E1", CultureInfo.InvariantCulture) + "; " + parted);
        }

        private static string Told(double seconds)
        {
            return seconds.ToString("F3", CultureInfo.InvariantCulture) + " s";
        }

        /// <summary>One run's goldens, and what holds a choice, a bake and a timeline to them.</summary>
        private sealed class Golden
        {
            public readonly string Run;
            public readonly string Scenario;
            public readonly string Ship;
            public readonly long Seed;
            public readonly int End;
            public readonly int Steps;
            public readonly int Broke;
            public readonly double Cap;
            public readonly double GoneAt;

            /// <summary>
            /// On a ship as the sim loads her: the furthest a gash's centre or size stands from
            /// Godot's, in metres, and the greatest share a gash's area is off by.
            /// </summary>
            public double GashOff;
            public double AreaOff;
            private readonly Dictionary<string, List<string[]>> _lines = new Dictionary<string, List<string[]>>();

            public Golden(string run)
            {
                Run = run;
                string[] named = run.Split(':');
                Scenario = named[0];
                Seed = long.Parse(named[1], CultureInfo.InvariantCulture);
                Ship = Scenario.EndsWith("_coast", StringComparison.Ordinal)
                    ? Scenario.Substring(0, Scenario.Length - "_coast".Length)
                    : Scenario.Substring(0, Scenario.Length - "_open_sea".Length);
                foreach (string line in SinkBakeGoldens.Lines)
                {
                    string[] words = GoldenText.Words(line);
                    if (words[1] != run)
                    {
                        continue;
                    }

                    if (words[0] == "told" && words.Length > ToldWords)
                    {
                        // A name of several words ("piece 1"): one word again, the rest as they stand.
                        int extra = words.Length - ToldWords;
                        string[] joined = new string[ToldWords];
                        Array.Copy(words, 0, joined, 0, 3);
                        joined[3] = string.Join(" ", words, 3, extra + 1);
                        Array.Copy(words, 4 + extra, joined, 4, ToldWords - 4);
                        words = joined;
                    }

                    if (!_lines.TryGetValue(words[0], out List<string[]>? found))
                    {
                        found = new List<string[]>();
                        _lines.Add(words[0], found);
                    }

                    found.Add(words);
                }

                string[] outcome = One("outcome");
                End = Whole(outcome[2]);
                Steps = Whole(outcome[3]);
                Broke = Whole(outcome[8]);
                Cap = GoldenText.Number(outcome[9]);
                GoneAt = GoldenText.Number(outcome[10]);
            }

            /// <summary>
            /// How the hit was come by, the hit and what it did, held to Godot's: to the last
            /// bit, a gash's centre and size and the trace once cast to 32-bit floats; or, on a
            /// ship as the sim loads her (not exact), the choice and the hit to the last bit and
            /// what it did by name, each gash's area within a float's precision.
            /// </summary>
            public void HoldsChoice(MustSink.Choice choice, bool exact)
            {
                string[] chosen = One("choice");
                Assert.That(choice.Draws, Is.EqualTo(Whole(chosen[2])), Run + ": hits drawn");
                Assert.That(choice.Thrown, Is.EqualTo(Whole(chosen[3])), Run + ": hits thrown out");
                Assert.That(choice.Bakes, Is.EqualTo(Whole(chosen[4])), Run + ": bakes");
                Assert.That(choice.Rung, Is.EqualTo(Whole(chosen[5])), Run + ": the fallback's rung");
                Assert.That(choice.Sure ? 1 : 0, Is.EqualTo(Whole(chosen[6])), Run + ": her sure hit");
                long[] origin = choice.Timeline!.Origin;
                Assert.That(origin.Length, Is.EqualTo(chosen.Length - 7), Run + ": the origin's length");
                for (int index = 0; index < origin.Length; index++)
                {
                    long given = long.Parse(chosen[7 + index], CultureInfo.InvariantCulture);
                    if (!exact && index == (int)MustSink.Origin.Width)
                    {
                        // Her width is worked from its band in doubles: the band as the sim loads it.
                        GoldenText.Near(
                            BitConverter.Int64BitsToDouble(origin[index]), BitConverter.Int64BitsToDouble(given), 1e-6, 0.0,
                            Run + ": origin [" + index + "]");
                        continue;
                    }

                    Assert.That(origin[index], Is.EqualTo(given), Run + ": origin [" + index + "]");
                }

                IcebergHit hit = choice.Hit!;
                string[] struck = One("hit");
                Assert.That(hit.Side, Is.EqualTo(Whole(struck[2])), Run + ": her side");
                double[] drawn = { hit.Moment, hit.StartX, hit.Length, hit.DepthStart, hit.DepthEnd, hit.Width, hit.Bite };
                HitDamage damage = choice.Damage!;
                string[] done = One("damage");
                double[] did = { damage.FromX, damage.ToX, damage.WeakenedTo, damage.WaveHeight, damage.SeaDepth };
                if (exact)
                {
                    GoldenText.Same(drawn, GoldenText.Numbers(struck, 3, 7), Run + ": the hit");
                    GoldenText.Same(did, GoldenText.Numbers(done, 2, 5), Run + ": the damage");
                }
                else
                {
                    GoldenText.Near(drawn, GoldenText.Numbers(struck, 3, 7), 1e-6, 1e-3, Run + ": the hit");
                    GoldenText.Near(did, GoldenText.Numbers(done, 2, 5), 1e-6, 1e-3, Run + ": the damage");
                }

                Assert.That(Names(damage.Weakened), Is.EqualTo(done[7]), Run + ": the walls weakened");
                Assert.That(Names(damage.Jammed), Is.EqualTo(done[8]), Run + ": the doors jammed");
                Assert.That(Names(damage.LeftOpen), Is.EqualTo(done[9]), Run + ": the openings left open");
                List<string[]> gashes = Many("gash");
                Assert.That(damage.Openings.Count, Is.EqualTo(gashes.Count), Run + ": the cells gashed");
                for (int index = 0; index < gashes.Count; index++)
                {
                    ShipOpening gash = damage.Openings[index];
                    string[] given = gashes[index];
                    string what = Run + ": " + given[2];
                    Assert.That(gash.Name, Is.EqualTo(given[2]), what);
                    Assert.That(string.Join(",", gash.Joins), Is.EqualTo(given[3]), what);
                    Assert.That((int)gash.Kind, Is.EqualTo((int)ShipOpening.OpeningKind.Gash), what);
                    double[] placed = GoldenText.Numbers(given, 4, 7);
                    double[] own =
                    {
                        gash.Centre.X, gash.Centre.Y, gash.Centre.Z, gash.Size.X, gash.Size.Y, gash.Size.Z,
                    };
                    for (int at = 0; at < 6; at++)
                    {
                        if (exact)
                        {
                            // Godot keeps a gash's centre and size as 32-bit floats; the sim as it works them out.
                            GoldenText.Same((float)own[at], placed[at], what + " [" + at + "]");
                        }
                        else
                        {
                            GashOff = Math.Max(GashOff, Math.Abs(own[at] - placed[at]));
                        }
                    }

                    if (exact)
                    {
                        GoldenText.Same(gash.Area, placed[6], what + ": its area");
                    }
                    else
                    {
                        AreaOff = Math.Max(AreaOff, Math.Abs(gash.Area - placed[6]) / placed[6]);
                    }
                }

                string[] traced = One("trace");
                if (exact)
                {
                    Assert.That(damage.Trace.Length, Is.EqualTo(Whole(traced[2])), Run + ": the trace's points");
                    double[] trace = new double[damage.Trace.Length * 3];
                    for (int index = 0; index < damage.Trace.Length; index++)
                    {
                        trace[index * 3] = (float)damage.Trace[index].X;
                        trace[(index * 3) + 1] = (float)damage.Trace[index].Y;
                        trace[(index * 3) + 2] = (float)damage.Trace[index].Z;
                    }

                    Assert.That(Sha(trace), Is.EqualTo(traced[3]), Run + ": the trace");
                }
            }

            /// <summary>
            /// Every step's second and her water at it, in the running digest Godot's bake
            /// printed, up to her parting where she parts. Gives the steps held.
            /// </summary>
            public int HoldsMarks(SinkBake bake)
            {
                List<double> times = bake.Times();
                Dictionary<int, string> marks = new Dictionary<int, string>();
                foreach (string[] mark in Many("mark"))
                {
                    marks[Whole(mark[2])] = mark[3];
                }

                byte[] digest = Array.Empty<byte>();
                int held = 0;
                using (SHA256 hashing = SHA256.Create())
                {
                    for (int state = 0; state < times.Count; state++)
                    {
                        if (Broke != -1 && state > Broke)
                        {
                            break;
                        }

                        byte[] numbers = Bytes(new[] { times[state], bake.WaterHeld[state] });
                        byte[] taken = new byte[digest.Length + numbers.Length];
                        Buffer.BlockCopy(digest, 0, taken, 0, digest.Length);
                        Buffer.BlockCopy(numbers, 0, taken, digest.Length, numbers.Length);
                        digest = hashing.ComputeHash(taken);
                        if (marks.TryGetValue(state, out string? expected))
                        {
                            Assert.That(Hex(digest), Is.EqualTo(expected), Run + ": the bake at step " + state);
                            held = state;
                        }
                    }
                }

                if (Broke == -1)
                {
                    Assert.That(times.Count - 1, Is.EqualTo(Steps), Run + ": the steps her bake takes");
                    Assert.That(held, Is.EqualTo(Steps), Run + ": held to her last step");
                }

                return held;
            }

            /// <summary>How an unbroken bake ends, number for number.</summary>
            public void HoldsOutcome(SinkBake bake, SinkTimeline timeline)
            {
                string[] outcome = One("outcome");
                Assert.That((int)timeline.End, Is.EqualTo(End), Run + ": how she ends");
                Assert.That(timeline.Steps, Is.EqualTo(Steps), Run + ": steps");
                Assert.That(timeline.States, Is.EqualTo(Whole(outcome[4])), Run + ": states");
                Assert.That(timeline.Total(), Is.EqualTo(Whole(outcome[5])), Run + ": states kept");
                Assert.That(timeline.Cells, Is.EqualTo(Whole(outcome[6])), Run + ": cells");
                Assert.That(timeline.Passages.Count, Is.EqualTo(Whole(outcome[7])), Run + ": passages");
                GoldenText.Same(
                    new[]
                    {
                        timeline.GoneAt, timeline.Rest, timeline.Length(), timeline.Bending, timeline.BendingX,
                        bake.Seconds(),
                    },
                    GoldenText.Numbers(outcome, 10, 6),
                    Run + ": the outcome");
                string[] sunk = One("sunk");
                GoldenText.Same(
                    timeline.Sunk, sunk[2] == "-" ? Array.Empty<double>() : GoldenText.Numbers(sunk, 2, sunk.Length - 2),
                    Run + ": sunk");
                Assert.That(timeline.Parents, Is.EqualTo(new[] { -1 }), Run + ": one piece");
                Assert.That(timeline.Leaves, Is.EqualTo(new[] { 0 }), Run + ": one leaf");
                Assert.That(timeline.LeafCells, Is.EqualTo(new[] { timeline.Cells }), Run + ": its cells");
            }

            /// <summary>
            /// An unbroken bake's events: how many of each kind, every one in the digest of
            /// their words, and the way each funnel falls within AlongWithin.
            /// </summary>
            public void HoldsEvents(SinkTimeline timeline)
            {
                string[] events = One("events");
                Assert.That(timeline.Events.Count, Is.EqualTo(Whole(events[2])), Run + ": events");
                int[] kinds = new int[SinkTimeline.KindCount];
                List<string> said = new List<string>();
                List<SinkTimeline.Event> told = new List<SinkTimeline.Event>();
                List<SinkTimeline.Event> shorts = new List<SinkTimeline.Event>();
                foreach (SinkTimeline.Event happened in timeline.Events)
                {
                    kinds[(int)happened.Kind] += 1;
                    if (happened.Kind == SinkTimeline.EventKind.Shorted)
                    {
                        said.Add(
                            ((int)happened.Kind).ToString(CultureInfo.InvariantCulture) + " " + happened.Name + " "
                            + happened.Piece.ToString(CultureInfo.InvariantCulture));
                        shorts.Add(happened);
                        continue;
                    }

                    said.Add(
                        ((int)happened.Kind).ToString(CultureInfo.InvariantCulture) + " " + happened.Name + " "
                        + Bits(happened.Seconds) + " " + Bits(happened.HeelDeg) + " " + Bits(happened.Lasts) + " "
                        + Bits(happened.Warned) + " " + happened.Piece.ToString(CultureInfo.InvariantCulture));
                    if (Array.IndexOf(ToldKinds, (int)happened.Kind) != -1)
                    {
                        told.Add(happened);
                    }
                }

                Assert.That(string.Join(",", kinds), Is.EqualTo(events[3]), Run + ": events of each kind");
                using (SHA256 hashing = SHA256.Create())
                {
                    string digest = Hex(hashing.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", said))));
                    Assert.That(digest, Is.EqualTo(events[4]), Run + ": every event");
                }

                List<string[]> shorted = _lines.TryGetValue("short", out List<string[]>? cut) ? cut : new List<string[]>();
                Assert.That(shorts.Count, Is.EqualTo(shorted.Count), Run + ": the cells whose lamps short");
                for (int index = 0; index < shorted.Count; index++)
                {
                    Assert.That(shorts[index].Name, Is.EqualTo(shorted[index][2]), Run + ": a short");
                    Assert.That(
                        shorts[index].Seconds,
                        Is.EqualTo(GoldenText.Number(shorted[index][3])).Within(ShortWithin),
                        Run + ": the second " + shorted[index][2] + "'s lamps short");
                }

                List<string[]> given = _lines.TryGetValue("told", out List<string[]>? lines) ? lines : new List<string[]>();
                Assert.That(told.Count, Is.EqualTo(given.Count), Run + ": the events that tell her sinking apart");
                for (int index = 0; index < given.Count; index++)
                {
                    double[] numbers = GoldenText.Numbers(given[index], 5, 6);
                    Assert.That(told[index].Along.X, Is.EqualTo(numbers[4]).Within(AlongWithin), Run + ": a fall's way");
                    Assert.That(told[index].Along.Y, Is.EqualTo(numbers[5]).Within(AlongWithin), Run + ": a fall's way");
                }
            }

            /// <summary>
            /// Every number an unbroken bake's timeline keeps, in one digest, and the timeline
            /// read between its states at the seconds Godot's was.
            /// </summary>
            public void HoldsTimeline(SinkTimeline timeline)
            {
                string[] kept = One("timeline");
                Assert.That(timeline.Count(), Is.EqualTo(Whole(kept[2])), Run + ": states kept");
                List<double> numbers = new List<double>();
                numbers.AddRange(timeline.Times);
                numbers.AddRange(timeline.Seas);
                numbers.AddRange(timeline.Rotations);
                numbers.AddRange(timeline.Heads);
                numbers.AddRange(timeline.Pockets);
                foreach (byte lit in timeline.Lits)
                {
                    numbers.Add(lit);
                }

                numbers.AddRange(timeline.Flows);
                Assert.That(Sha(numbers.ToArray()), Is.EqualTo(kept[3]), Run + ": every number the timeline keeps");
                foreach (string[] sample in Many("sample"))
                {
                    double seconds = GoldenText.Number(sample[2]);
                    Sampled read = new Sampled(timeline, seconds);
                    Sampled given = new Sampled(sample);
                    GoldenText.Same(read.Poses, given.Poses, Run + ": her pose at " + Told(seconds));
                    GoldenText.Same(read.Heads, given.Heads, Run + ": her heads at " + Told(seconds));
                }

                // And what travels reads back as it was baked.
                SinkTimeline? back = SinkTimeline.FromBytes(timeline.ToBytes());
                Assert.That(back, Is.Not.Null, Run + ": her bytes are a timeline");
                Assert.That(back!.Digest(), Is.EqualTo(timeline.Digest()), Run + ": the same digest");
                Assert.That(back.Heads, Is.EqualTo(timeline.Heads), Run + ": the same heads");
            }

            /// <summary>
            /// A bake that parts: it parts where Godot's does, at the same step and second, and
            /// comes to the same end within PartedShare of the second.
            /// </summary>
            public void HoldsParting(SinkBake bake, SinkTimeline timeline)
            {
                string[] pieces = One("pieces");
                int bar = Array.IndexOf(pieces, "|");
                double[] spans = GoldenText.Numbers(pieces, 2, bar - 2);
                Assert.That(timeline.Parents.Length, Is.GreaterThan(1), Run + ": she parts, as Godot's does");
                GoldenText.Same(timeline.Spans[0], spans[0], Run + ": where her first piece starts");
                GoldenText.Same(timeline.Spans[1], spans[1], Run + ": where she first parts");
                int secondBar = Array.IndexOf(pieces, "|", bar + 1);
                int thirdBar = Array.IndexOf(pieces, "|", secondBar + 1);
                double[] born = GoldenText.Numbers(pieces, secondBar + 1, thirdBar - secondBar - 1);
                GoldenText.Same(timeline.Born[1], born[1], Run + ": the second she first parts");
                Assert.That((int)timeline.End, Is.EqualTo(End), Run + ": how she ends");
                if (GoneAt >= 0.0)
                {
                    Assert.That(timeline.GoneAt, Is.GreaterThanOrEqualTo(0.0), Run + ": she goes");
                    Assert.That(
                        Math.Abs(timeline.GoneAt - GoneAt) / GoneAt, Is.LessThan(PartedShare), Run + ": gone when Godot's is");
                }
            }

            /// <summary>
            /// What tells her sinking from Godot's, in words: the first event of those that tell
            /// a sinking apart where the two part — another thing, or the same a second off — and
            /// how many came the same before it.
            /// </summary>
            public string TellsApart(SinkTimeline timeline, out int same)
            {
                List<string[]> given = _lines.TryGetValue("told", out List<string[]>? lines) ? lines : new List<string[]>();
                List<SinkTimeline.Event> told = new List<SinkTimeline.Event>();
                foreach (SinkTimeline.Event happened in timeline.Events)
                {
                    if (Array.IndexOf(ToldKinds, (int)happened.Kind) != -1)
                    {
                        told.Add(happened);
                    }
                }

                same = 0;
                double worst = 0.0;
                while (same < given.Count && same < told.Count)
                {
                    string[] words = given[same];
                    SinkTimeline.Event happened = told[same];
                    string named = happened.Name.Length == 0 ? "-" : happened.Name;
                    if (Whole(words[2]) != (int)happened.Kind || words[3] != named)
                    {
                        break;
                    }

                    worst = Math.Max(worst, Math.Abs(happened.Seconds - GoldenText.Number(words[5])));
                    same += 1;
                }

                string off = "the worst " + worst.ToString("F3", CultureInfo.InvariantCulture) + " s off";
                if (same == given.Count && same == told.Count)
                {
                    return "all " + same + " telling events are Godot's, in its order, " + off;
                }

                string hers = same < told.Count
                    ? (SinkTimeline.EventKind)(int)told[same].Kind + " " + told[same].Name + " at " + Told(told[same].Seconds)
                    : "nothing more";
                string godots = same < given.Count
                    ? (SinkTimeline.EventKind)Whole(given[same][2]) + " " + given[same][3] + " at "
                        + Told(GoldenText.Number(given[same][5]))
                    : "nothing more";
                return same + " of Godot's " + given.Count + " telling events came the same (" + off + "), then hers is "
                    + hers + " where Godot's is " + godots + "; she has " + told.Count;
            }

            /// <summary>
            /// How far her timeline stands from Godot's samples, in metres of sea and of a
            /// cell's head, over the samples before the second the telling events part (all of
            /// them where none does); how many those are, and how many there are.
            /// </summary>
            public double SamplesOff(SinkTimeline timeline, int sameTold, out int held, out int samples)
            {
                List<string[]> given = _lines.TryGetValue("told", out List<string[]>? lines) ? lines : new List<string[]>();
                double until = sameTold < given.Count ? GoldenText.Number(given[sameTold][5]) : double.PositiveInfinity;
                double worst = 0.0;
                held = 0;
                samples = 0;
                foreach (string[] sample in Many("sample"))
                {
                    samples += 1;
                    double seconds = GoldenText.Number(sample[2]);
                    Sampled theirs = new Sampled(sample);
                    if (seconds >= until || timeline.Leaves.Length != theirs.Leaves)
                    {
                        continue;
                    }

                    Sampled read = new Sampled(timeline, seconds);
                    if (read.Heads.Length != theirs.Heads.Length)
                    {
                        continue;
                    }

                    held += 1;
                    for (int leaf = 0; leaf < theirs.Leaves; leaf++)
                    {
                        worst = Math.Max(worst, Math.Abs(read.Poses[leaf * 5] - theirs.Poses[leaf * 5]));
                    }

                    for (int cell = 0; cell < theirs.Heads.Length; cell++)
                    {
                        worst = Math.Max(worst, Math.Abs(read.Heads[cell] - theirs.Heads[cell]));
                    }
                }

                return worst;
            }

            private string[] One(string kind)
            {
                List<string[]> found = Many(kind);
                Assert.That(found.Count, Is.EqualTo(1), Run + ": one " + kind + " line");
                return found[0];
            }

            private List<string[]> Many(string kind)
            {
                Assert.That(_lines.ContainsKey(kind), Is.True, Run + ": a " + kind + " line");
                return _lines[kind];
            }

            private static int Whole(string word)
            {
                return int.Parse(word, CultureInfo.InvariantCulture);
            }

            private static string Names(List<string> names)
            {
                return names.Count == 0 ? "-" : string.Join(",", names);
            }
        }

        /// <summary>
        /// A timeline read at a second, straight between the kept states either side: per
        /// leaf the sea up it and its blended quaternion, then every cell's head. As the
        /// script reads Godot's, in the same order of operations.
        /// </summary>
        private sealed class Sampled
        {
            public readonly int Leaves;
            public readonly double[] Poses;
            public readonly double[] Heads;

            public Sampled(SinkTimeline timeline, double seconds)
            {
                int frame = timeline.FrameAt(seconds);
                int next = Math.Min(frame + 1, timeline.Count() - 1);
                double span = timeline.Times[next] - timeline.Times[frame];
                double weight = span > 0.0 ? SimMath.Clamp((seconds - timeline.Times[frame]) / span, 0.0, 1.0) : 0.0;
                Leaves = timeline.Leaves.Length;
                Poses = new double[Leaves * 5];
                for (int leaf = 0; leaf < Leaves; leaf++)
                {
                    double a = timeline.SeaOf(frame, leaf);
                    Poses[leaf * 5] = a + ((timeline.SeaOf(next, leaf) - a) * weight);
                    double[] q = timeline.Blended(frame, next, weight, leaf);
                    Array.Copy(q, 0, Poses, (leaf * 5) + 1, 4);
                }

                Heads = new double[timeline.Cells];
                for (int cell = 0; cell < timeline.Cells; cell++)
                {
                    double a = timeline.Heads[(frame * timeline.Cells) + cell];
                    Heads[cell] = a + ((timeline.Heads[(next * timeline.Cells) + cell] - a) * weight);
                }
            }

            /// <summary>A sample line: its second, how many leaves, then her poses and her heads between bars.</summary>
            public Sampled(string[] words)
            {
                Leaves = int.Parse(words[3], CultureInfo.InvariantCulture);
                int bar = Array.IndexOf(words, "|", 5);
                Poses = GoldenText.Numbers(words, 5, bar - 5);
                Heads = GoldenText.Numbers(words, bar + 1, words.Length - bar - 1);
            }
        }

        private static string Bits(double value)
        {
            return BitConverter.DoubleToInt64Bits(value).ToString("x16", CultureInfo.InvariantCulture);
        }

        private static byte[] Bytes(double[] numbers)
        {
            byte[] bytes = new byte[numbers.Length * 8];
            Buffer.BlockCopy(numbers, 0, bytes, 0, bytes.Length);
            return bytes;
        }

        private static string Sha(double[] numbers)
        {
            using (SHA256 hashing = SHA256.Create())
            {
                return Hex(hashing.ComputeHash(Bytes(numbers)));
            }
        }

        private static string Hex(byte[] bytes)
        {
            StringBuilder text = new StringBuilder(bytes.Length * 2);
            foreach (byte value in bytes)
            {
                text.Append(value.ToString("x2", CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }
    }
}
