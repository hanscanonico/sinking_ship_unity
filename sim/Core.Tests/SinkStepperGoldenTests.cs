using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// SinkStepper, with SinkAir, SinkFailures, SinkOpenings, ShipPower and FunnelStays, held
    /// to the Godot game's stepped floods (SinkStepperGoldens, printed by
    /// tools/godot_goldens/sink_stepper.gd): each run stepped as the bake steps her (Advance)
    /// from the hit the script built by hand and printed.
    /// Every state of a run goes into a running SHA-256 of the bits of all its numbers, held
    /// to the script's every 25 steps; at a keyframe the state itself is held number for
    /// number — all of it but what passed each opening in the step, which the digest holds —
    /// with what the bake will ask of it there: her bending, her failures' gaps, her lamps'
    /// gaps, her pockets' pressures.
    /// The box barge, every corner a number a 32-bit float holds exactly, is given the very
    /// bits Godot worked from, and each real ship is too, as Godot steps her
    /// (TestData.StructureAsGodotSteps): every state is asserted to the last bit, to the end
    /// of the run.
    /// One number is not: a cell's lamps hang at its middle, which Godot works out as a sum of
    /// 32-bit vectors and the sim in doubles, so her lamps' gaps are held within LampShare.
    /// As the sim loads a real ship her data are Godot's bits (DataReader); what is left
    /// between her flood and Godot's is her walls' panels, whose centres and sizes the stepper
    /// works out and Godot keeps in 32-bit vectors (StructureAsGodotSteps rounds them, the
    /// plain ship does not). No tolerance holds that flood to Godot's state for state to the
    /// end: what gives way does so at a threshold, a step sooner or later, and from there the
    /// two take other steps. She is held to Godot's within LoadedShare at every keyframe
    /// until one where another thing has given way in her than in Godot's — the steamer for
    /// her first 150 steps, the Titanic for her first 1,500, the trawler for all 2,400 — and,
    /// where Godot's goes down, to be gone within GoneShare of the second Godot's is.
    /// </summary>
    [Reference]
    public class SinkStepperGoldenTests
    {
        /// <summary>
        /// The share a real ship's state may differ by as the sim loads her, of each number's
        /// size or of its scale on her, while what has given way in her is what has in Godot's.
        /// Measured: the steamer and the trawler are Godot's to the last bit at every keyframe
        /// so held, and the Titanic's worst is 4.9e-5 (a cell's head at step 1,500). With her
        /// vectors read as the doubles nearest their text the worst was 1.8e-5 (the steamer).
        /// </summary>
        private const double LoadedShare = 1e-4;

        /// <summary>
        /// The share of the second Godot's ship is gone that the ship as the sim loads her may
        /// be gone sooner or later by. The worst measured is 9.1e-6 (the Titanic, 0.06 s in
        /// 6,854); the steamer is gone within 0.005 s of Godot's 1,998. It was 3e-4 with her
        /// vectors read as doubles.
        /// </summary>
        private const double GoneShare = 1e-4;

        /// <summary>
        /// The share of her length a lamp's gap may differ by where every other number is
        /// Godot's to the last bit: a 32-bit float's rounding of the middle of a cell.
        /// </summary>
        private const double LampShare = 1e-7;

        [TestCase("barge")]
        [TestCase("barge_level")]
        public void TheBargeFloodsAsGodotsToTheLastBit(string run)
        {
            Flood flood = new Flood(run, Barge(), true);
            flood.Run();
            TestContext.Out.WriteLine(flood.Told());
        }

        [TestCase("steamer")]
        [TestCase("titanic")]
        [TestCase("trawler")]
        public void AShipAsGodotStepsHerFloodsAsGodotsToTheLastBit(string ship)
        {
            Flood flood = new Flood(ship, TestData.StructureAsGodotSteps(ship), true);
            flood.Run();
            TestContext.Out.WriteLine(flood.Told());
        }

        [TestCase("steamer", 9)]
        [TestCase("titanic", 12)]
        [TestCase("trawler", 19)]
        public void AShipAsLoadedFloodsAsGodotsWhileTheSameThingsGiveWay(string ship, int held)
        {
            Flood flood = new Flood(ship, TestData.Structure(ship), false);
            flood.Run();
            TestContext.Out.WriteLine(flood.Told());
            Assert.That(flood.KeyframesHeld, Is.GreaterThanOrEqualTo(held), "the keyframes she is Godot's flood for");
            Assert.That(flood.GoneOff, Is.LessThan(GoneShare), "gone when Godot's is");
        }

        [TestCase("steamer")]
        [TestCase("titanic")]
        [TestCase("trawler")]
        public void HerPanelsAreGodotsToAFloatsPrecision(string ship)
        {
            ShipStructure structure = TestData.Structure(ship);
            List<ShipOpening> panels = SinkFailures.Panels(structure);
            HitDamage damage = Flood.DamageOf(ship);
            int read = 0;
            foreach (string line in SinkStepperGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] != "panel" || words[1] != ship)
                {
                    continue;
                }

                ShipOpening panel = panels[read];
                Assert.That(panel.Name, Is.EqualTo(words[2]), line);
                Assert.That(string.Join(",", panel.Joins), Is.EqualTo(words[3]), line);
                double[] given = GoldenText.Numbers(words, 4, 10);

                // Godot keeps a panel's centre and size as 32-bit floats; the sim as it works them out.
                double[] placed =
                {
                    panel.Centre.X, panel.Centre.Y, panel.Centre.Z, panel.Size.X, panel.Size.Y, panel.Size.Z,
                };
                for (int at = 0; at < 6; at++)
                {
                    Assert.That((double)(float)placed[at], Is.EqualTo(given[at]), line + " [" + at + "]");
                }

                GoldenText.Same(panel.LeakHead, given[6], line + ": leak head");
                GoldenText.Same(panel.CollapseHead, given[7], line + ": collapse head");
                GoldenText.Same(panel.LeakArea, given[8], line + ": leak area");
                GoldenText.Same(SinkFailures.KeptShare(structure, damage, panel), given[9], line + ": kept share");
                read++;
            }

            Assert.That(read, Is.EqualTo(panels.Count), "every panel was read");
            Assert.That(read, Is.GreaterThan(0), "she has panels");
        }

        /// <summary>
        /// The golden script's box barge: 48 m by 12 m by 8 m at 3 m of draught, cut in 2 m
        /// sections: a fore peak under an open well, a hold and an engine room under a tween
        /// deck, a tank aft that traps its air under a store; three watertight walls, two doors
        /// the ship shuts, a hatch and a hinged door that give way, a manhole left open; a
        /// generator, a pump, a funnel and a boat. Every corner a number a 32-bit float holds
        /// exactly.
        /// </summary>
        private static ShipStructure Barge()
        {
            BoxBarge barge = new BoxBarge(48.0, 12.0, 8.0, 3.0, 3.0);
            barge.SectionLength = 2.0;
            barge.Cell("fore_peak", new Vec3(16.0, -3.0, -6.0), new Vec3(24.0, 2.0, 6.0)).LeakArea = 0.0005;
            barge.Cell("hold", new Vec3(4.0, -3.0, -6.0), new Vec3(16.0, 1.0, 6.0), 0.75);
            FloodCell engineRoom = barge.Cell("engine_room", new Vec3(-8.0, -3.0, -6.0), new Vec3(4.0, 1.0, 6.0));
            engineRoom.Rooms = new List<string> { "engine room" };
            barge.Cell("aft_tank", new Vec3(-16.0, -3.0, -6.0), new Vec3(-8.0, -1.0, 6.0)).LeakArea = 0.001;
            barge.Cell("aft_store", new Vec3(-16.0, -1.0, -6.0), new Vec3(-8.0, 1.0, 6.0));
            FloodCell tween = barge.Cell("tween", new Vec3(-8.0, 1.0, -6.0), new Vec3(16.0, 3.0, 6.0));
            tween.Rooms = new List<string> { "tween deck" };
            tween.Sideways = 0.5;
            FloodCell well = barge.Cell("well", new Vec3(16.0, 2.0, -6.0), new Vec3(24.0, 3.0, 6.0));
            well.Kind = FloodCell.CellKind.OpenWell;
            well.ShippingEdges = new[]
            {
                new Vec3(16.0, 3.0, -6.0), new Vec3(24.0, 3.0, -6.0), new Vec3(16.0, 3.0, 6.0), new Vec3(24.0, 2.75, 6.0),
            };
            List<ShipOpening> openings = new List<ShipOpening>
            {
                Opening(
                    "wtd_a", ShipOpening.OpeningKind.WatertightDoor, "hold", "engine_room",
                    new Vec3(4.0, -2.0, -2.0), new Vec3(0.0, 2.0, 1.0)),
                Opening(
                    "wtd_b", ShipOpening.OpeningKind.WatertightDoor, "hold", "engine_room",
                    new Vec3(4.0, -2.0, 2.0), new Vec3(0.0, 2.0, 1.0)),
                Opening(
                    "manhole", ShipOpening.OpeningKind.Hatch, "aft_store", "aft_tank",
                    new Vec3(-12.0, -1.0, 0.0), new Vec3(0.5, 0.0, 0.5)),
                Opening(
                    "engine_stair", ShipOpening.OpeningKind.Stairwell, "engine_room", "tween",
                    new Vec3(-2.0, 1.0, 3.0), new Vec3(1.0, 0.0, 2.0)),
                Opening(
                    "tween_hatch", ShipOpening.OpeningKind.Hatch, "tween", ShipOpening.Sky,
                    new Vec3(0.0, 3.0, 0.0), new Vec3(1.0, 0.0, 1.0)),
                Opening(
                    "hold_hatch", ShipOpening.OpeningKind.Hatch, "tween", "hold",
                    new Vec3(10.0, 1.0, 0.0), new Vec3(2.0, 0.0, 2.0)),
                Opening(
                    "store_door", ShipOpening.OpeningKind.Door, "aft_store", "engine_room",
                    new Vec3(-8.0, 0.0, 1.0), new Vec3(0.0, 2.0, 1.0)),
                Opening(
                    "peak_hatch", ShipOpening.OpeningKind.Hatch, "fore_peak", "well",
                    new Vec3(20.0, 2.0, 0.0), new Vec3(0.5, 0.0, 0.5)),
                Opening(
                    "freeing_port", ShipOpening.OpeningKind.FreeingPort, "well", ShipOpening.Sea,
                    new Vec3(20.0, 2.125, 6.0), new Vec3(2.0, 0.25, 0.0)),
                Opening(
                    "store_port", ShipOpening.OpeningKind.Porthole, "aft_store", ShipOpening.Sea,
                    new Vec3(-12.0, 0.25, 6.0), new Vec3(0.5, 0.5, 0.0)),
            };
            for (int door = 0; door < 2; door++)
            {
                openings[door].ShutsAtHit = true;
                openings[door].ShutTime = 30.0;
                openings[door].LeakHead = 2.0;
                openings[door].CollapseHead = 5.0;
                openings[door].LeakArea = 0.01;
            }

            ShipOpening holdHatch = openings[5];
            holdHatch.Starts = ShipOpening.OpeningStart.Shut;
            holdHatch.LeakHead = 0.5;
            holdHatch.CollapseHead = 1.5;
            holdHatch.LeakArea = 0.02;
            openings[2].Starts = ShipOpening.OpeningStart.Shut;
            ShipOpening storeDoor = openings[6];
            storeDoor.Starts = ShipOpening.OpeningStart.Shut;
            storeDoor.LeakHead = 0.5;
            storeDoor.CollapseHead = 2.5;
            storeDoor.LeakArea = 0.005;
            storeDoor.OpensToward = "aft_store";
            ShipOpening storePort = openings[9];
            storePort.Starts = ShipOpening.OpeningStart.Shut;
            storePort.CollapseHead = 1.0;
            barge.Openings = openings;
            ShipFitting generator = new ShipFitting();
            generator.Kind = ShipFitting.FittingKind.Generator;
            generator.Name = "generator";
            generator.Cell = "engine_room";
            generator.Base = new Vec3(-2.0, -3.0, 2.0);
            generator.DrownsAt = 0.5;
            generator.ListLimitDeg = 25.0;
            generator.TrimLimitDeg = 12.0;
            generator.RecoversDeg = 3.0;
            generator.EmergencyMinutes = 2.0;
            generator.EmergencyCells = new List<string> { "engine_room" };
            ShipFitting pump = new ShipFitting();
            pump.Kind = ShipFitting.FittingKind.Pump;
            pump.Name = "pump";
            pump.Cell = "engine_room";
            pump.Rate = 0.05;
            ShipFitting funnel = new ShipFitting();
            funnel.Kind = ShipFitting.FittingKind.Funnel;
            funnel.Name = "funnel";
            funnel.Base = new Vec3(-2.0, 3.0, 0.0);
            funnel.ListLimitDeg = 20.0;
            funnel.TrimLimitDeg = 4.0;
            barge.Lifeboat(1, 15.0);
            barge.Fittings.Add(generator);
            barge.Fittings.Add(pump);
            barge.Fittings.Add(funnel);
            ShipStructure structure = barge.Structure();
            structure.Walls = new List<ShipWall>
            {
                Wall("collision", 16.0, new[] { "fore_peak", "hold" }, 1.0, 3.0),
                Wall("bulkhead_mid", 4.0, new[] { "hold", "engine_room" }, 2.0, 5.0),
                Wall("bulkhead_aft", -8.0, new[] { "engine_room", "aft_tank", "aft_store" }, 1.5, 4.0),
            };
            structure.Strength = new GirderStrength();
            structure.Strength.Hog = 50e6;
            structure.Strength.Sag = 40e6;
            return structure;
        }

        private static ShipOpening Opening(
            string name, ShipOpening.OpeningKind kind, string first, string second, Vec3 centre, Vec3 size)
        {
            ShipOpening made = new ShipOpening();
            made.Name = name;
            made.Kind = kind;
            made.Joins = new List<string> { first, second };
            made.Centre = centre;
            made.Size = size;
            return made;
        }

        /// <summary>A watertight wall across the barge, from her keel to her tween deck.</summary>
        private static ShipWall Wall(string name, double at, string[] cells, double leakHead, double collapseHead)
        {
            ShipWall wall = new ShipWall();
            wall.Name = name;
            wall.Axis = ShipWall.WallAxis.Across;
            wall.At = at;
            wall.Span = new Vec2(-6.0, 6.0);
            wall.Bottom = -3.0;
            wall.Top = 1.0;
            wall.LeakHead = leakHead;
            wall.CollapseHead = collapseHead;
            wall.LeakArea = 0.02;
            wall.Cells = new List<string>(cells);
            return wall;
        }

        /// <summary>One run of the script stepped here and held to its lines.</summary>
        private sealed class Flood
        {
            /// <summary>How many of the run's keyframes were held, and how many it has.</summary>
            public int KeyframesHeld;
            public int Keyframes;

            /// <summary>As loaded: how far the second she is gone stands from Godot's, as a share of it.</summary>
            public double GoneOff;

            private readonly string _run;
            private readonly ShipStructure _structure;
            private readonly bool _exact;
            private readonly SeaPhysics _sea;
            private readonly HitDamage _damage;
            private int _cells;
            private int _steps;
            private int _marks;
            private double _worst;
            private string _worstWhat = "";
            private string _parted = "";
            private long _milliseconds;
            private double _goneAt = -1.0;

            public Flood(string run, ShipStructure structure, bool exact)
            {
                _run = run;
                _structure = structure;
                _exact = exact;
                _sea = SeaPhysics.LoadDefault(TestData.Root);
                _sea.Attitude = run != "barge_level";
                _damage = DamageOf(run);
            }

            /// <summary>The hit the script built for a run and printed: its gash and damage lines.</summary>
            public static HitDamage DamageOf(string run)
            {
                HitDamage damage = new HitDamage();
                foreach (string line in SinkStepperGoldens.Lines)
                {
                    string[] words = GoldenText.Words(line);
                    if (words[1] != run)
                    {
                        continue;
                    }

                    if (words[0] == "gash")
                    {
                        double[] given = GoldenText.Numbers(words, 3, 7);
                        ShipOpening opening = new ShipOpening();
                        opening.Name = "gash_" + words[2];
                        opening.Kind = ShipOpening.OpeningKind.Gash;
                        opening.Joins = new List<string> { words[2], ShipOpening.Sea };
                        opening.Centre = new Vec3(given[0], given[1], given[2]);
                        opening.Size = new Vec3(given[3], given[4], given[5]);
                        opening.Area = given[6];
                        damage.Openings.Add(opening);
                    }
                    else if (words[0] == "damage")
                    {
                        damage.WeakenedTo = GoldenText.Number(words[2]);
                        damage.WaveHeight = GoldenText.Number(words[3]);
                        damage.SeaDepth = GoldenText.Number(words[4]);
                        damage.Weakened = Names(words[5]);
                        damage.Jammed = Names(words[6]);
                        damage.LeftOpen = Names(words[7]);
                    }
                }

                return damage;
            }

            /// <summary>What the run measured, for the test's output.</summary>
            public string Told()
            {
                string told = _run + (_exact ? " to the last bit: " : " as loaded: ") + _steps + " steps, " + _marks
                    + " digests, " + KeyframesHeld + " of " + Keyframes + " keyframes held, in " + _milliseconds + " ms";
                if (!_exact)
                {
                    told += "; worst share off while held " + _worst + " (" + _worstWhat + ")" + _parted;
                }

                return told;
            }

            /// <summary>Steps the run and holds it to every line of its own.</summary>
            public void Run()
            {
                Stopwatch watch = Stopwatch.StartNew();
                SinkStepper stepper = new SinkStepper(_structure, _damage, _sea);
                FloodState state = stepper.Start();
                byte[] digest = Array.Empty<byte>();
                bool compiled = false;
                bool ended = false;
                bool together = true;
                foreach (string line in SinkStepperGoldens.Lines)
                {
                    string[] words = GoldenText.Words(line);
                    if (words[1] != _run)
                    {
                        continue;
                    }

                    switch (words[0])
                    {
                        case "compiled":
                            Compiled(stepper, words, line);
                            compiled = true;
                            break;
                        case "mark":
                        case "state":
                            int until = int.Parse(words[2]);
                            while (state.Steps < until)
                            {
                                state = stepper.Advance(state);
                                digest = Chained(digest, state);
                                Gone(state);
                            }

                            _steps = state.Steps;
                            if (words[0] == "mark")
                            {
                                if (_exact)
                                {
                                    Assert.That(Hex(digest), Is.EqualTo(words[3]), line + ": every state up to here");
                                    _marks++;
                                }

                                break;
                            }

                            Keyframes++;
                            if (_exact)
                            {
                                State(state, stepper, words, line, 0.0);
                                KeyframesHeld++;
                            }
                            else if (together)
                            {
                                together = SameGivenWay(state, words);
                                if (together)
                                {
                                    State(state, stepper, words, line, LoadedShare);
                                    KeyframesHeld++;
                                }
                                else
                                {
                                    _parted = "; parted from Godot's by step " + until + ", another thing given way";
                                }
                            }

                            break;
                        case "asked":
                            if (_exact || together)
                            {
                                Asked(state, stepper, line, _exact ? 0.0 : LoadedShare);
                            }

                            break;
                        case "summary":
                            Assert.That(state.Steps, Is.EqualTo(int.Parse(words[3])), line + ": steps");
                            if (_exact)
                            {
                                Summary(state, words, line);
                            }
                            else
                            {
                                state = Ended(state, stepper, words);
                            }

                            ended = true;
                            break;
                        default:
                            break;
                    }
                }

                watch.Stop();
                _milliseconds = watch.ElapsedMilliseconds;
                Assert.That(compiled && ended, Is.True, _run + ": its lines were read");
            }

            /// <summary>Notes the second a state is first gone: wholly under by the sea's gone depth.</summary>
            private void Gone(FloodState state)
            {
                if (_goneAt < 0.0 && state.Above < -_sea.GoneDepth)
                {
                    _goneAt = state.Seconds;
                }
            }

            /// <summary>
            /// As loaded, where Godot's run ended gone: stepped on until she is gone here too, and
            /// how far apart the two seconds are, as a share of Godot's.
            /// </summary>
            private FloodState Ended(FloodState state, SinkStepper stepper, string[] words)
            {
                double seconds = GoldenText.Number(words[18]);
                if (GoldenText.Number(words[19]) >= -_sea.GoneDepth)
                {
                    return state;
                }

                int most = state.Steps * 2;
                while (_goneAt < 0.0 && state.Steps < most)
                {
                    state = stepper.Advance(state);
                    Gone(state);
                }

                Assert.That(_goneAt, Is.GreaterThan(0.0), _run + ": gone as Godot's is");
                GoneOff = Math.Abs(_goneAt - seconds) / seconds;
                _parted += "; gone at " + _goneAt + " s, Godot's at " + seconds + " s, " + GoneOff + " of it apart";
                return state;
            }

            private static List<string> Names(string word)
            {
                return word == "-" ? new List<string>() : new List<string>(word.Split(','));
            }

            /// <summary>The running digest with a state taken in, as the script chains it.</summary>
            private static byte[] Chained(byte[] digest, FloodState state)
            {
                double[] numbers = NumbersOf(state);
                byte[] bytes = new byte[digest.Length + (numbers.Length * 8)];
                Array.Copy(digest, bytes, digest.Length);
                for (int index = 0; index < numbers.Length; index++)
                {
                    long bits = BitConverter.DoubleToInt64Bits(numbers[index]);
                    for (int at = 0; at < 8; at++)
                    {
                        bytes[digest.Length + (index * 8) + at] = (byte)(bits >> (at * 8));
                    }
                }

                using (SHA256 hash = SHA256.Create())
                {
                    return hash.ComputeHash(bytes);
                }
            }

            /// <summary>Every number of a state, in the order the script takes them.</summary>
            private static double[] NumbersOf(FloodState state)
            {
                List<double> numbers = new List<double> { state.Seconds, state.Steps };
                numbers.AddRange(state.Water);
                numbers.AddRange(state.Heads);
                numbers.AddRange(state.Air);
                numbers.Add(state.Sea);
                numbers.AddRange(state.Rotation);
                numbers.Add(state.HeaveRate);
                numbers.Add(state.PitchRate);
                numbers.Add(state.RollRate);
                numbers.Add(state.RollStiffness);
                numbers.Add(state.NextStep);
                numbers.Add(state.Above);
                numbers.Add(state.SeaGiven);
                numbers.AddRange(state.Moved);
                numbers.AddRange(state.Opened);
                foreach (byte fallen in state.Fallen)
                {
                    numbers.Add(fallen);
                }

                numbers.Add(state.Power);
                numbers.Add(state.Drowned ? 1.0 : 0.0);
                numbers.Add(state.Battery);
                foreach (byte shorted in state.Shorted)
                {
                    numbers.Add(shorted);
                }

                foreach (byte lit in state.Lit)
                {
                    numbers.Add(lit);
                }

                numbers.Add(state.Bending);
                numbers.Add(state.BendingX);
                return numbers.ToArray();
            }

            private static string Hex(byte[] bytes)
            {
                StringBuilder text = new StringBuilder();
                foreach (byte value in bytes)
                {
                    text.Append(value.ToString("x2"));
                }

                return text.ToString();
            }

            private static string Digits(byte[] values)
            {
                if (values.Length == 0)
                {
                    return "-";
                }

                StringBuilder text = new StringBuilder();
                foreach (byte value in values)
                {
                    text.Append(value);
                }

                return text.ToString();
            }

            /// <summary>The openings a state's failures have opened, as the script writes them.</summary>
            private static string Opened(FloodState state)
            {
                List<string> opened = new List<string>();
                for (int index = 0; index < state.Opened.Length; index++)
                {
                    if (state.Opened[index] != 0.0)
                    {
                        opened.Add(index + "=" + BitConverter.DoubleToInt64Bits(state.Opened[index]).ToString("x16"));
                    }
                }

                return opened.Count == 0 ? "-" : string.Join(",", opened);
            }

            /// <summary>The openings the stepper compiled: how many, and each one's name, kind and sides.</summary>
            private void Compiled(SinkStepper stepper, string[] words, string line)
            {
                _cells = int.Parse(words[2]);
                Assert.That(_structure.Cells.Count, Is.EqualTo(_cells), line + ": cells");
                List<string> names = stepper.OpeningNames();
                Assert.That(names.Count, Is.EqualTo(int.Parse(words[3])), line + ": openings");
                List<string> compiled = new List<string>();
                for (int index = 0; index < names.Count; index++)
                {
                    Vec2i sides = stepper.OpeningSides(index);
                    compiled.Add(names[index] + ":" + (int)stepper.OpeningKind(index) + ":" + sides.X + ":" + sides.Y);
                }

                using (SHA256 hash = SHA256.Create())
                {
                    string digest = Hex(hash.ComputeHash(Encoding.UTF8.GetBytes(string.Join(",", compiled))));
                    Assert.That(digest, Is.EqualTo(words[4]), line + ": every opening's name, kind and sides");
                }

                GoldenText.Same(stepper.LastDoor(), GoldenText.Number(words[5]), line + ": last door");
            }

            /// <summary>Whether the same openings have given way and leak in a state as in a keyframe's.</summary>
            private bool SameGivenWay(FloodState state, string[] words)
            {
                int at = 22 + (_cells * 3);
                return Digits(state.Fallen) == words[at] && state.Power == int.Parse(words[at + 1])
                    && Opened(state) == words[at + 5];
            }

            /// <summary>A state held to its keyframe: to the last bit, or within a share.</summary>
            private void State(FloodState state, SinkStepper stepper, string[] words, string line, double share)
            {
                string what = _run + " at step " + words[2];
                double[] scalars = GoldenText.Numbers(words, 3, 10);
                double scale = _structure.Length();
                double volume = _structure.TotalMass() / _sea.SeaDensity;
                Hold(state.Seconds, scalars[0], share, 1.0, what + ": seconds");
                Hold(state.Sea, scalars[1], share, scale, what + ": sea");
                Hold(state.HeaveRate, scalars[2], share, 1.0, what + ": heave rate");
                Hold(state.PitchRate, scalars[3], share, 1.0, what + ": pitch rate");
                Hold(state.RollRate, scalars[4], share, 1.0, what + ": roll rate");
                Hold(state.RollStiffness, scalars[5], share, volume * scale, what + ": roll stiffness");
                Hold(state.NextStep, scalars[6], share == 0.0 ? 0.0 : 1.0, _sea.StepMax, what + ": next step");
                Hold(state.Above, scalars[7], share, scale, what + ": above");
                Hold(state.SeaGiven, scalars[8], share, volume, what + ": sea given");
                Hold(state.Battery, scalars[9], share, 60.0, what + ": battery");
                Hold(state.Rotation, GoldenText.Numbers(words, 13, 9), share, 1.0, what + ": rotation");
                int at = 22;
                Hold(state.Water, GoldenText.Numbers(words, at, _cells), share, volume, what + ": water");
                Hold(state.Heads, GoldenText.Numbers(words, at + _cells, _cells), share, scale, what + ": heads");
                if (share == 0.0)
                {
                    // A pocket's air hangs on which cells share it: held with the digest, to the bit.
                    Hold(state.Air, GoldenText.Numbers(words, at + (_cells * 2), _cells), share, volume, what + ": air");
                }

                at += _cells * 3;
                Assert.That(Digits(state.Fallen), Is.EqualTo(words[at]), what + ": fallen");
                Assert.That(state.Power, Is.EqualTo(int.Parse(words[at + 1])), what + ": power");
                if (share == 0.0)
                {
                    Assert.That(state.Drowned ? "1" : "0", Is.EqualTo(words[at + 2]), what + ": drowned");
                    Assert.That(Digits(state.Shorted), Is.EqualTo(words[at + 3]), what + ": shorted");
                    Assert.That(Digits(state.Lit), Is.EqualTo(words[at + 4]), what + ": lit");
                }

                Assert.That(Opened(state), Is.EqualTo(words[at + 5]), what + ": opened");
                Hold(state.Total(), GoldenText.Number(words[at + 6]), share, volume, what + ": total");
                if (share == 0.0)
                {
                    GoldenText.Same(stepper.HighestTop(0), GoldenText.Number(words[at + 7]), what + ": highest top");
                    GoldenText.Same(stepper.SillOf(0), GoldenText.Number(words[at + 8]), what + ": sill");
                }
            }

            /// <summary>What the bake will ask of a state, held to the script's: to the last bit only.</summary>
            private void Asked(FloodState state, SinkStepper stepper, string line, double share)
            {
                string[] parts = line.Split(new[] { " | " }, StringSplitOptions.None);
                string[] words = GoldenText.Words(parts[0]);
                string what = _run + " asked at step " + words[2];
                SinkFailures failures = stepper.Failures()!;
                FloodState measured = state.Copy();
                failures.Measure(measured);
                byte[] strained = new byte[failures.Funnels().Fittings().Count];
                for (int funnel = 0; funnel < strained.Length; funnel++)
                {
                    strained[funnel] = failures.Funnels().Strained(state, funnel) ? (byte)1 : (byte)0;
                }

                Vec2 toward = FunnelStays.Toward(state);
                double[] powerGaps = failures.Power().Gaps(state);
                double[] gaps = failures.Gaps(state, stepper);
                double[] lampGaps = failures.Power().LampGaps(state);
                double[] pressures = stepper.Pressures(state);
                if (share != 0.0)
                {
                    // As loaded only the calls are made, in the script's order: they move her air's step.
                    return;
                }

                double[] given = GoldenText.Numbers(words, 3, 4);
                GoldenText.Same(measured.Bending, given[0], what + ": bending");
                GoldenText.Same(measured.BendingX, given[1], what + ": bending at");

                // Godot's Vector2 keeps the way a funnel falls as 32-bit floats.
                Assert.That((double)(float)toward.X, Is.EqualTo(given[2]), what + ": toward x");
                Assert.That((double)(float)toward.Y, Is.EqualTo(given[3]), what + ": toward z");
                Assert.That(stepper.Grounded(state) ? "1" : "0", Is.EqualTo(words[7]), what + ": grounded");
                Assert.That(Digits(strained), Is.EqualTo(words[8]), what + ": strained");
                GoldenText.Same(powerGaps, GoldenText.Numbers(words, 9, 5), what + ": power gaps");
                GoldenText.Same(gaps, Listed(parts[1]), what + ": gaps");

                // A cell's lamps hang at its middle, which Godot works out in 32-bit floats (a
                // vector's sum) and the sim in doubles: a float's last digit apart along her.
                GoldenText.Near(lampGaps, Listed(parts[2]), LampShare, _structure.Length(), what + ": lamp gaps");
                GoldenText.Same(pressures, Listed(parts[3]), what + ": pressures");
            }

            private static double[] Listed(string part)
            {
                if (part == "-")
                {
                    return Array.Empty<double>();
                }

                string[] words = GoldenText.Words(part);
                return GoldenText.Numbers(words, 0, words.Length);
            }

            /// <summary>What the run crossed, as the script counted it.</summary>
            private static void Summary(FloodState state, string[] words, string line)
            {
                int gaveWay = 0;
                int leaking = 0;
                foreach (double opened in state.Opened)
                {
                    gaveWay += opened >= SinkFailures.GaveWay ? 1 : 0;
                    leaking += opened > 0.0 && opened < SinkFailures.GaveWay ? 1 : 0;
                }

                Assert.That(gaveWay, Is.EqualTo(int.Parse(words[5])), line + ": given way");
                Assert.That(leaking, Is.EqualTo(int.Parse(words[7])), line + ": leaking");
                GoldenText.Same(state.Seconds, GoldenText.Number(words[18]), line + ": seconds");
                GoldenText.Same(state.Above, GoldenText.Number(words[19]), line + ": above");
            }

            private void Hold(double actual, double expected, double share, double scale, string what)
            {
                if (share == 0.0)
                {
                    GoldenText.Same(actual, expected, what);
                    return;
                }

                GoldenText.Near(actual, expected, share, scale, what);
                if (!double.IsInfinity(expected) && !double.IsNaN(expected))
                {
                    double off = Math.Abs(actual - expected) / Math.Max(Math.Abs(expected), scale);
                    if (off > _worst)
                    {
                        _worst = off;
                        _worstWhat = what;
                    }
                }
            }

            private void Hold(double[] actual, double[] expected, double share, double scale, string what)
            {
                Assert.That(actual.Length, Is.EqualTo(expected.Length), what);
                for (int index = 0; index < expected.Length; index++)
                {
                    Hold(actual[index], expected[index], share, scale, what + " [" + index + "]");
                }
            }
        }
    }
}
