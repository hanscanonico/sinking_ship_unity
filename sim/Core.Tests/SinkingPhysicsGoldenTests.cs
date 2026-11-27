using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// ShipMotion, Seabed, Attitude, LevelHull, HullGirder, ShippedWater and OpeningFlow
    /// held to what the Godot game's answer (SinkingPhysicsGoldens, printed by
    /// tools/godot_goldens/sinking_physics.gd).
    /// Attitude, OpeningFlow and everything asked of the box barge are given the very bits
    /// Godot worked from — every corner of the barge is a number a 32-bit float holds
    /// exactly — and only +, −, ×, ÷ and square roots run, in the same order: each answer
    /// is asserted to the last bit.
    /// The steamer, the Titanic and the trawler are asked twice. As Godot holds them — every
    /// component of a vector rounded to the 32-bit float its vectors keep
    /// (TestData.StructureAsGodotHolds) — they too answer to the last bit. As the sim
    /// loads them — the double nearest each component's text, a float's last digit away
    /// (6e-8 of it at most) — their answers are held to a share of their size or of the
    /// quantity's scale on her: ShipShare, StepShare for the implicit step, and RunawayShare
    /// for a step longer than her lost stability lets her take steadily.
    /// </summary>
    public class SinkingPhysicsGoldenTests
    {
        /// <summary>
        /// The share a real ship's answers may differ by as the sim loads her, of the answer's
        /// size or of its scale on her (a volume against her own, a length against her length,
        /// a rate against 1): a few times a 32-bit float's rounding, 6e-8. The worst measured
        /// is 1.5e-7 (the Titanic's bending); the test writes each ship's.
        /// </summary>
        private const double ShipShare = 1e-6;

        /// <summary>
        /// The share a real ship's implicit step and turn to rest may differ by: the worst
        /// measured is 3e-7 (the trawler's roll to rest).
        /// </summary>
        private const double StepShare = 1e-6;

        /// <summary>
        /// The share a real ship's implicit step may differ by where she has lost her
        /// stability and the step is longer than her steady one (SteadyStep): step² × her
        /// negative roll stiffness all but cancels her inertia, the step's system is nearly
        /// singular, and a float's rounding comes out some hundred times larger. Five of the
        /// lines are such steps; the worst is the steamer rolling over at 1.4 radians a second
        /// across a 2 s step, her rotation 1.5e-5 off and her rates 1.7e-5 of themselves; the
        /// Titanic's and the trawler's are within 2.6e-6.
        /// </summary>
        private const double RunawayShare = 5e-5;

        private static readonly Vec2[] House =
        {
            new Vec2(-5.0, -3.0),
            new Vec2(5.0, -3.0),
            new Vec2(5.0, 3.0),
            new Vec2(2.0, 3.0),
            new Vec2(2.0, 5.5),
            new Vec2(-2.0, 5.5),
            new Vec2(-2.0, 3.0),
            new Vec2(-5.0, 3.0),
        };

        [Test]
        public void AttitudeAnswersAsGodotsToTheLastBit()
        {
            int turns = 0;
            foreach (string line in SinkingPhysicsGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] == "turn")
                {
                    double[] given = GoldenText.Numbers(words, 2, 17);
                    double[] pitched = Attitude.Pitched(Attitude.Level(), given[0]);
                    double[] rolled = Attitude.Rolled(pitched, given[1]);
                    double[] rotation = Attitude.Squared(rolled);
                    GoldenText.Same(rotation, Slice(given, 2, 9), line + ": rotation");
                    GoldenText.Same(Attitude.Up(rotation), Slice(given, 11, 3), line + ": up");
                    GoldenText.Same(Attitude.Squareness(rolled), given[14], line + ": squareness");
                    GoldenText.Same(Attitude.Ahead(rotation, 1.5, -2.0, 0.25), given[15], line + ": ahead");
                    GoldenText.Same(Attitude.Abeam(rotation, 1.5, -2.0, 0.25), given[16], line + ": abeam");
                    Assert.That(Attitude.Squareness(rotation), Is.LessThan(1e-14), line + ": square");
                    turns++;
                }
                else if (words[0] == "sine")
                {
                    GoldenText.Same(
                        Attitude.SineOfDegrees(GoldenText.Number(words[1])), GoldenText.Number(words[2]), line);
                    turns++;
                }
            }

            Assert.That(turns, Is.EqualTo(15), "the lines were read");
        }

        [Test]
        public void OpeningFlowAnswersAsGodotsToTheLastBit()
        {
            OpeningFlow law = new OpeningFlow(SeaPhysics.LoadDefault(TestData.Root));
            int flows = 0;
            foreach (string line in SinkingPhysicsGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] != "flow")
                {
                    continue;
                }

                double[] given = GoldenText.Numbers(words, 2, words.Length - 2);
                double expected = given[given.Length - 1];
                switch (words[1])
                {
                    case "root":
                        GoldenText.Same(OpeningFlow.Root(given[0]), expected, line);
                        break;
                    case "orifice":
                        GoldenText.Same(law.Orifice(given[0], given[1], given[2], given[3]), expected, line);
                        break;
                    case "weir":
                        GoldenText.Same(law.Weir(given[0], given[1], given[2], given[3]), expected, line);
                        break;
                    case "wall":
                        GoldenText.Same(law.WallFlow(given[0], given[1], given[2], given[3], given[4]), expected, line);
                        break;
                    default:
                        Assert.Fail("an unknown line: " + line);
                        break;
                }

                flows++;
            }

            Assert.That(flows, Is.EqualTo(38), "the lines were read");
        }

        [Test]
        public void TheBargeAnswersAsGodotsToTheLastBit()
        {
            Asked asked = new Asked("barge", Barge(), true);
            Assert.That(asked.Run(), Is.EqualTo(118), "the lines were read");
        }

        [TestCase("steamer", 43)]
        [TestCase("titanic", 43)]
        [TestCase("trawler", 85)]
        public void AShipAsGodotHoldsHerAnswersToTheLastBit(string ship, int lines)
        {
            Asked asked = new Asked(ship, TestData.StructureAsGodotHolds(ship), true);
            Assert.That(asked.Run(), Is.EqualTo(lines), "the lines were read");
        }

        [TestCase("steamer", 43)]
        [TestCase("titanic", 43)]
        [TestCase("trawler", 85)]
        public void AShipAnswersAsGodotsToAFloatsPrecision(string ship, int lines)
        {
            Asked asked = new Asked(ship, TestData.Structure(ship), false);
            Assert.That(asked.Run(), Is.EqualTo(lines), "the lines were read");
            TestContext.Out.WriteLine(ship + ": worst share off " + asked.Worst + " (" + asked.WorstWhat + ")");
            TestContext.Out.WriteLine(ship + ": worst step share off " + asked.WorstStep + " (" + asked.WorstStepWhat + ")");
            TestContext.Out.WriteLine(ship + ": worst runaway step share off " + asked.WorstRunaway + " in " + asked.Runaways);
        }

        /// <summary>
        /// The golden script's box barge: 40 m by 10 m by 6 m at 3 m of draught, cut in 2 m
        /// sections, the four amidships with a deckhouse; three cells below and an open well
        /// on her deck; every corner a number a 32-bit float holds exactly.
        /// </summary>
        private static ShipStructure Barge()
        {
            BoxBarge barge = new BoxBarge(40.0, 10.0, 6.0, 3.0, 3.75);
            barge.SectionLength = 2.0;
            barge.CentreX = 0.5;
            barge.Cell("aft", new Vec3(-20.0, -3.0, -5.0), new Vec3(-8.0, 0.0, 5.0));
            FloodCell mid = barge.Cell("mid", new Vec3(-8.0, -3.0, -5.0), new Vec3(8.0, -0.5, 5.0), 0.75);
            mid.Sideways = 0.25;
            FloodCell fore = barge.Cell("fore", new Vec3(8.0, -3.0, -5.0), new Vec3(20.0, 1.5, 5.0), 0.5);
            fore.Shape = 0.5;
            FloodCell well = barge.Cell("well", new Vec3(-8.0, 2.0, -5.0), new Vec3(4.0, 3.0, 5.0));
            well.Kind = FloodCell.CellKind.OpenWell;
            well.ShippingEdges = new[]
            {
                new Vec3(-8.0, 2.75, -5.0),
                new Vec3(4.0, 2.75, -5.0),
                new Vec3(-8.0, 2.75, 5.0),
                new Vec3(4.0, 2.5, 5.0),
            };
            ShipStructure structure = barge.Structure();
            for (int index = 8; index < 12; index++)
            {
                structure.Sections[index].Outline = (Vec2[])House.Clone();
            }

            structure.Strength = new GirderStrength();
            structure.Strength.Hog = 50e6;
            structure.Strength.Sag = 40e6;
            return structure;
        }

        private static double[] Slice(double[] values, int from, int count)
        {
            double[] found = new double[count];
            Array.Copy(values, from, found, 0, count);
            return found;
        }

        /// <summary>One hull asked everything the script asked of it, line by line.</summary>
        private sealed class Asked
        {
            public double Worst;
            public string WorstWhat = "";
            public double WorstStep;
            public string WorstStepWhat = "";
            public double WorstRunaway;
            public int Runaways;

            private readonly string _ship;
            private readonly ShipStructure _structure;
            private readonly bool _exact;
            private readonly SeaPhysics _sea;
            private readonly List<double[]> _rotations = new List<double[]>();
            private LevelHull? _hull;
            private ShipMotion? _motion;
            private ShipMotion? _aground;
            private HullGirder? _girder;
            private ShippedWater? _shipped;

            /// <summary>Her scales: a length, a volume, an area.</summary>
            private double _long;
            private double _own;
            private double _plan;

            public Asked(string ship, ShipStructure structure, bool exact)
            {
                _ship = ship;
                _structure = structure;
                _exact = exact;
                _sea = SeaPhysics.LoadDefault(TestData.Root);
            }

            /// <summary>Holds her to every line of hers; how many there were.</summary>
            public int Run()
            {
                int read = 0;
                foreach (string line in SinkingPhysicsGoldens.Lines)
                {
                    string[] words = GoldenText.Words(line);
                    if (words[0] == "turn")
                    {
                        _rotations.Add(GoldenText.Numbers(words, 4, 9));
                        continue;
                    }

                    if (words[0] == "sine" || words[0] == "flow" || words[1] != _ship)
                    {
                        continue;
                    }

                    read++;
                    switch (words[0])
                    {
                        case "ship":
                            Ship(line, GoldenText.Numbers(words, 2, 6));
                            break;
                        case "level":
                            Level(line, GoldenText.Numbers(words, 2, 4));
                            break;
                        case "settled":
                            Settled(line, GoldenText.Numbers(words, 2, 5));
                            break;
                        case "centre":
                            Hold(_motion!.Centre(), GoldenText.Numbers(words, 2, 3), _long, line);
                            break;
                        case "lift":
                            Lift(line, _rotations[int.Parse(words[2])], GoldenText.Numbers(words, 3, 16));
                            break;
                        case "rest":
                            Rest(line, _rotations[int.Parse(words[2])], GoldenText.Numbers(words, 3, 4));
                            break;
                        case "girder":
                            Girder(line, _rotations[int.Parse(words[2])], GoldenText.Numbers(words, 3, 11));
                            break;
                        case "move":
                            Move(
                                line,
                                _rotations[int.Parse(words[2])],
                                words[3] == "1",
                                GoldenText.Numbers(words, 4, 22),
                                words[26] == "1",
                                GoldenText.Number(words[27]));
                            break;
                        case "into":
                            Into(
                                line,
                                int.Parse(words[2]),
                                _rotations[int.Parse(words[3])],
                                GoldenText.Numbers(words, 4, 3),
                                words[7] == "1",
                                GoldenText.Numbers(words, 8, 2));
                            break;
                        case "shipped":
                            Shipped(
                                line,
                                int.Parse(words[2]),
                                _rotations[int.Parse(words[3])],
                                words[4] == "1",
                                GoldenText.Numbers(words, 5, 6));
                            break;
                        default:
                            Assert.Fail("an unknown line: " + line);
                            break;
                    }
                }

                return read;
            }

            private void Ship(string line, double[] given)
            {
                _hull = new LevelHull(_structure.Sections);
                double own = _structure.TotalMass() / _sea.SeaDensity;
                double rest = _hull.HeightOf(own);
                double depth = _structure.WaterlineY - _structure.KeelY + 1.0;
                _long = _structure.Length();
                _own = own;
                _plan = own / (_structure.WaterlineY - _structure.KeelY);

                // Her masses, her waterline and her keel are 64-bit floats in Godot too.
                GoldenText.Same(own, given[0], line + ": own");
                GoldenText.Same(depth, given[2], line + ": depth");
                Hold(rest, given[1], _long, line + ": rest");
                Hold(_hull.Bottom(), given[3], _long, line + ": bottom");
                Hold(_hull.Top(), given[4], _long, line + ": top");
                Hold(_hull.Whole(), given[5], _own, line + ": whole");
                _motion = new ShipMotion(_structure, _sea, rest);
                _aground = new ShipMotion(_structure, _sea, rest, depth);
                _girder = new HullGirder(_structure, _sea, _motion);
                _shipped = new ShippedWater(_structure, 1.0, _sea);
            }

            private void Level(string line, double[] given)
            {
                Hold(_hull!.Volume(given[0]), given[1], _own, line + ": volume");
                Hold(_hull.Waterplane(given[0]), given[2], _plan, line + ": waterplane");

                // The height of her own volume there, as the script asked it: Godot's whole hull
                // is a hair more or less than hers here, and past it no height holds it.
                Hold(_hull.HeightOf(_hull.Volume(given[0])), given[3], _long, line + ": height");
            }

            private void Settled(string line, double[] given)
            {
                Hold(_hull!.Settled(given[0], given[1], given[2], given[3], _sea), given[4], _long, line);
            }

            private void Lift(string line, double[] rotation, double[] given)
            {
                double sea = given[0];
                double[] shares = new double[_structure.Sections.Count];
                double[] lift = _motion!.LiftUnder(rotation, sea, shares);
                Assert.That(lift.Length, Is.EqualTo(ShipMotion.LiftCount), line);
                double[] scales =
                {
                    _own, _long, _long, _long, _long, _plan, _plan * _long, _plan * _long, _plan * _long * _long,
                    _plan * _long * _long, _plan * _long * _long,
                };
                for (int place = 0; place < ShipMotion.LiftCount; place++)
                {
                    Hold(lift[place], given[1 + place], scales[place], line + ": lift " + (ShipMotion.Lift)place);
                }

                double sum = 0.0;
                foreach (double share in shares)
                {
                    sum += share;
                }

                Hold(_motion.Highest(rotation, sea), given[12], _long, line + ": highest");
                Hold(sum, given[13], _own, line + ": shares");
                Hold(shares[_structure.Sections.Count / 2], given[14], _own, line + ": a share");
                Hold(_motion.SeaAt(rotation, 0.25), given[15], _long, line + ": sea at");

                // Asked again, the memo's answer; bare, the same.
                GoldenText.Same(_motion.LiftUnder(rotation, sea), lift, line + ": asked again");
            }

            private void Rest(string line, double[] rotation, double[] given)
            {
                double[] turn = _motion!.RestTurn(rotation, _motion.LiftUnder(rotation, given[0]));
                HoldStep(turn[0], given[1], _long, line + ": rise");
                HoldStep(turn[1], given[2], 1.0, line + ": pitch");
                HoldStep(turn[2], given[3], 1.0, line + ": roll");
            }

            private void Girder(string line, double[] rotation, double[] given)
            {
                FloodState state = new FloodState();
                state.Rotation = rotation;
                state.Sea = given[0];
                state.Water = Water(Boxes(), given, 1);
                _girder!.Measure(state);
                Hold(state.Bending, given[4], 1.0, line + ": bending");
                Hold(state.BendingX, given[5], _long, line + ": bending x");
                Hold(_girder.ShareAt(given[6], given[7]), given[8], 1.0, line + ": share at");
                Hold(_girder.ShareAt(given[9], 1.0), given[10], 1.0, line + ": share aft of her");
            }

            private void Move(
                string line, double[] rotation, bool grounding, double[] given, bool grounded, double steady)
            {
                ShipMotion moved = grounding ? _aground! : _motion!;
                List<TiltedBox> boxes = Boxes();
                FloodState state = new FloodState();
                state.Rotation = rotation;
                state.Sea = given[0];
                state.Water = Water(boxes, given, 5);
                state.HeaveRate = given[2];
                state.PitchRate = given[3];
                state.RollRate = given[4];
                FloodState next = state.Copy();
                moved.Move(state, next, boxes, given[1]);
                bool runaway = moved.SteadyStep(next) < given[1];
                Runaways += runaway && !_exact ? 1 : 0;
                for (int place = 0; place < 9; place++)
                {
                    HoldStep(next.Rotation[place], given[8 + place], 1.0, line + ": rotation " + place, runaway);
                }

                HoldStep(next.Sea, given[17], _long, line + ": sea", runaway);
                HoldStep(next.HeaveRate, given[18], 1.0, line + ": heave rate", runaway);
                HoldStep(next.PitchRate, given[19], 1.0, line + ": pitch rate", runaway);
                HoldStep(next.RollRate, given[20], 1.0, line + ": roll rate", runaway);
                HoldStep(next.RollStiffness, given[21], _own * _long * _sea.Gravity, line + ": roll stiffness", runaway);
                Assert.That(moved.Grounded(rotation, given[0]), Is.EqualTo(grounded), line + ": grounded");
                HoldStep(moved.SteadyStep(next), steady, 1.0, line + ": steady step", runaway);

                // Her boxes are left turned to where she is now.
                double[] up = Attitude.Up(next.Rotation);
                TiltedBox turned = TiltedBox.Of(_structure.Cells[0], _sea);
                turned.Turn(up[0], up[1], up[2]);
                GoldenText.Same(boxes[0].Bottom(), turned.Bottom(), line + ": boxes turned");
            }

            private void Into(string line, int cell, double[] rotation, double[] given, bool ships, double[] highest)
            {
                _shipped!.Begin(rotation, given[0]);
                Hold(_shipped.Into(cell, given[1]), given[2], 1.0, line + ": into");
                Assert.That(_shipped.Ships(cell, given[1]), Is.EqualTo(ships), line + ": ships");
                Hold(_shipped.Highest(cell), highest[0], _long, line + ": highest");
                GoldenText.Same(_shipped.Highest(0), highest[1], line + ": no well");
                GoldenText.Same(_shipped.Into(0, given[1]), 0.0, line + ": no well");
            }

            private void Shipped(string line, int cell, double[] rotation, bool held, double[] given)
            {
                double[] up = Attitude.Up(rotation);
                List<TiltedBox> boxes = Boxes();
                foreach (TiltedBox box in boxes)
                {
                    box.Turn(up[0], up[1], up[2]);
                }

                FloodState state = new FloodState();
                state.Rotation = rotation;
                state.Sea = given[0];
                state.Water = new double[boxes.Count];
                state.Water[cell] = boxes[cell].Capacity() * 0.25;
                double[] heads = new double[boxes.Count];
                heads[cell] = given[2];
                byte[] holds = new byte[boxes.Count];
                holds[cell] = (byte)(held ? 1 : 0);
                _shipped!.Begin(rotation, given[0]);
                _shipped.Ship(state, heads, holds, boxes, given[1]);
                double capacity = boxes[cell].Capacity();
                Hold(state.Water[cell], given[3], capacity, line + ": water");
                Hold(state.SeaGiven, given[4], capacity, line + ": sea given");
                Hold(heads[cell], given[5], _long, line + ": head");
            }

            /// <summary>Her cells' boxes, turned level.</summary>
            private List<TiltedBox> Boxes()
            {
                List<TiltedBox> boxes = new List<TiltedBox>();
                foreach (FloodCell cell in _structure.Cells)
                {
                    boxes.Add(TiltedBox.Of(cell, _sea));
                }

                return boxes;
            }

            /// <summary>Each cell's water: its capacity times the fill of its place, three by three.</summary>
            private static double[] Water(List<TiltedBox> boxes, double[] given, int fills)
            {
                double[] water = new double[boxes.Count];
                for (int cell = 0; cell < boxes.Count; cell++)
                {
                    water[cell] = boxes[cell].Capacity() * given[fills + (cell % 3)];
                }

                return water;
            }

            private void Hold(double[] actual, double[] expected, double scale, string what)
            {
                Assert.That(actual.Length, Is.EqualTo(expected.Length), what);
                for (int index = 0; index < expected.Length; index++)
                {
                    Hold(actual[index], expected[index], scale, what + " [" + index + "]");
                }
            }

            /// <summary>The same bits where she is as Godot holds her; else within ShipShare of its size or its scale.</summary>
            private void Hold(double actual, double expected, double scale, string what)
            {
                if (_exact)
                {
                    GoldenText.Same(actual, expected, what);
                    return;
                }

                GoldenText.Near(actual, expected, ShipShare, scale, what);
                double off = Off(actual, expected, scale);
                if (off > Worst)
                {
                    Worst = off;
                    WorstWhat = what;
                }
            }

            /// <summary>
            /// The same bits on the barge; on a ship, within StepShare of its size or its scale,
            /// or RunawayShare where the step ran away with her.
            /// </summary>
            private void HoldStep(double actual, double expected, double scale, string what, bool runaway = false)
            {
                if (_exact)
                {
                    GoldenText.Same(actual, expected, what);
                    return;
                }

                GoldenText.Near(actual, expected, runaway ? RunawayShare : StepShare, scale, what);
                double off = Off(actual, expected, scale);
                if (runaway)
                {
                    WorstRunaway = Math.Max(WorstRunaway, off);
                }
                else if (off > WorstStep)
                {
                    WorstStep = off;
                    WorstStepWhat = what;
                }
            }

            private static double Off(double actual, double expected, double scale)
            {
                if (double.IsNaN(expected) || double.IsInfinity(expected))
                {
                    return 0.0;
                }

                return Math.Abs(actual - expected) / Math.Max(Math.Abs(expected), scale);
            }
        }
    }
}
