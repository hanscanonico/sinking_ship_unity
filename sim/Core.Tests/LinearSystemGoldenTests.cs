using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// LinearSystem held to what the Godot game's answers (LinearSystemGoldens, printed by
    /// tools/godot_goldens/linear_system.gd). The systems are given the very bits Godot
    /// solved, and only +, −, ×, ÷ run in a fixed order, so every answer is asserted to the
    /// last bit — a number that is not one against any that is not one.
    /// </summary>
    public class LinearSystemGoldenTests
    {
        [Test]
        public void SystemsSolveAsGodotsToTheLastBit()
        {
            int solved = 0;
            foreach (string line in LinearSystemGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                Assert.That(words[0], Is.EqualTo("solved"), line);
                int count = int.Parse(words[1]);
                double[] matrix = GoldenText.Numbers(words, 2, count * count);
                double[] values = GoldenText.Numbers(words, 2 + (count * count), count);
                double[] expected = GoldenText.Numbers(words, 2 + (count * count) + count, count);
                double largest = GoldenText.Number(words[2 + (count * count) + (2 * count)]);
                double[] found = LinearSystem.Solved(matrix, values, count);
                GoldenText.Same(found, expected, "system " + solved + " of " + count);
                GoldenText.Same(LinearSystem.Largest(found), largest, "system " + solved + ": largest");
                solved++;
            }

            Assert.That(solved, Is.EqualTo(13), "the lines were read");
        }
    }
}
