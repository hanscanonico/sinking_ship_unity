using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>The capture's shots are taken in the order of their times, whatever their places in its table: the match only goes on, so a shot taken after a later one comes out at the later time (#59, and #81's shots of 2:49 and 3:06 taken before the strike's of 0:17).</summary>
    public class CaptureOrderTests
    {
        [Test]
        public void EveryShotIsTakenNoLaterThanTheNext()
        {
            foreach (double late in new[] { CaptureRun.LateSeconds, 407.0, 30.0 })
            {
                List<(string Name, double Seconds)> sweep = CaptureRun.Sweep(late);
                for (int index = 1; index < sweep.Count; index++)
                {
                    Assert.That(sweep[index].Seconds, Is.GreaterThanOrEqualTo(sweep[index - 1].Seconds), sweep[index - 1].Name + " before " + sweep[index].Name + " at a late time of " + late);
                }
            }
        }

        [Test]
        public void EveryShotHasANameOfItsOwn()
        {
            HashSet<string> numbers = new HashSet<string>();
            foreach ((string name, double _) in CaptureRun.Sweep())
            {
                Assert.That(numbers.Add(name.Substring(0, name.IndexOf('_'))), Is.True, "two shots numbered as " + name);
            }
        }
    }
}
