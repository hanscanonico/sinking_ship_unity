using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// TiltedBox held to what the Godot game's answers (TiltedBoxGoldens, printed by
    /// tools/godot_goldens/tilted_box.gd). The three boxes whose corners a 32-bit float
    /// holds exactly are given the very bits Godot worked from, and only +, −, ×, ÷ and
    /// square roots run: every answer is asserted to the last bit. A ship's cell is asked
    /// as the sim loads it, which is as Godot holds it — its corners the 32-bit floats
    /// Godot's vectors keep (DataReader) — and answers to the last bit too; read as the
    /// doubles nearest their text, the worst of these lines stood 2.5e-7 of itself off.
    /// </summary>
    [Reference]
    public class TiltedBoxGoldenTests
    {
        [Test]
        public void ExactBoxesAnswerAsGodotsToTheLastBit()
        {
            Dictionary<string, TiltedBox> boxes = new Dictionary<string, TiltedBox>();
            int asked = 0;
            foreach (string line in TiltedBoxGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                string what = line;
                switch (words[0])
                {
                    case "box":
                        {
                            double[] given = GoldenText.Numbers(words, 2, 11);
                            TiltedBox made = new TiltedBox(
                                new Vec3(given[0], given[1], given[2]),
                                new Vec3(given[3], given[4], given[5]),
                                given[6],
                                given[7],
                                given[8]);
                            boxes[words[1]] = made;
                            GoldenText.Same(made.Capacity(), given[6], what);
                            GoldenText.Same(made.FullArea(), given[7], what);
                            GoldenText.Same(made.Sideways(), given[8], what);
                            GoldenText.Same(made.Bottom(), given[9], what);
                            GoldenText.Same(made.Top(), given[10], what);
                            break;
                        }

                    case "turn":
                        {
                            double[] given = GoldenText.Numbers(words, 2, 5);
                            TiltedBox box = boxes[words[1]];
                            box.Turn(given[0], given[1], given[2]);
                            GoldenText.Same(box.Bottom(), given[3], what);
                            GoldenText.Same(box.Top(), given[4], what);
                            break;
                        }

                    case "at":
                        {
                            double[] given = GoldenText.Numbers(words, 2, 6);
                            TiltedBox box = boxes[words[1]];
                            double water = box.Volume(given[0]);
                            GoldenText.Same(water, given[1], what + ": volume");
                            GoldenText.Same(box.Centre(given[0]), new[] { given[2], given[3], given[4] }, what + ": centre");
                            GoldenText.Same(box.Height(water), given[5], what + ": height");
                            asked++;
                            break;
                        }

                    case "height":
                        {
                            double[] given = GoldenText.Numbers(words, 2, 8);
                            TiltedBox box = boxes[words[1]];
                            for (int index = 0; index < 4; index++)
                            {
                                GoldenText.Same(box.Height(given[index]), given[4 + index], what + " [" + index + "]");
                            }

                            break;
                        }

                    case "common":
                        {
                            TiltedBox a = boxes[words[1]];
                            TiltedBox b = boxes[words[2]];
                            double[] breaks = { a.Bottom(), a.Top(), b.Bottom(), b.Top() };
                            double level = TiltedBox.CommonLevel(a, b, breaks, GoldenText.Number(words[3]));
                            GoldenText.Same(level, GoldenText.Number(words[4]), what);
                            asked++;
                            break;
                        }

                    case "cell":
                        break;
                    default:
                        Assert.Fail("an unknown line: " + line);
                        break;
                }
            }

            Assert.That(asked, Is.EqualTo(282), "the lines were read");
        }

        [Test]
        public void HerCellsAsLoadedAnswerToTheLastBit()
        {
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            Dictionary<string, ShipStructure> ships = new Dictionary<string, ShipStructure>();
            int asked = 0;
            foreach (string line in TiltedBoxGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] != "cell")
                {
                    continue;
                }

                if (!ships.TryGetValue(words[1], out ShipStructure? structure))
                {
                    structure = TestData.Structure(words[1]);
                    ships.Add(words[1], structure);
                }

                double[] given = GoldenText.Numbers(words, 3, 13);
                TiltedBox box = TiltedBox.Of(structure.Cells[int.Parse(words[2])], sea);
                box.Turn(given[0], given[1], given[2]);
                GoldenText.Same(box.Capacity(), given[3], line + ": capacity");
                GoldenText.Same(box.FullArea(), given[4], line + ": full area");
                GoldenText.Same(box.Bottom(), given[5], line + ": bottom");
                GoldenText.Same(box.Top(), given[6], line + ": top");
                GoldenText.Same(box.Volume(given[7]), given[8], line + ": volume");
                GoldenText.Same(box.Height(given[8]), given[9], line + ": height");
                GoldenText.Same(box.Centre(given[7]), new[] { given[10], given[11], given[12] }, line + ": centre");
                asked++;
            }

            Assert.That(asked, Is.EqualTo(54), "the lines were read");
        }
    }
}
