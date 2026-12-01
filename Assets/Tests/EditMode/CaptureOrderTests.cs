using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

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

        /// <summary>
        /// The same on every ship of the data, with the shots her data places among the table's:
        /// two shots numbered alike write one picture and are picked together by --shots= (160 and
        /// 161 were, and her deck furniture's, gear's and rooms' shots took the table's 120s, 140s
        /// and 150s); a sweep in its order of times on each.
        /// </summary>
        [Test]
        public void EveryShotOfEveryShipHasANumberOfItsOwn()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            string[] ships = Directory.GetFiles(Path.Combine(root, "Data", "ships"), "*.json");
            List<string> checkedShips = new List<string>();
            foreach (string file in ships)
            {
                string ship = Path.GetFileNameWithoutExtension(file);
                MatchConfig? config = new MatchChoices { Ship = ship }.WithSeed("1").Config(rules);
                if (config == null)
                {
                    // Not a ship a match is played on, so none CaptureRun shoots.
                    continue;
                }

                checkedShips.Add(ship);
                ShipLayout layout = config.Ship;
                List<(string Name, double Seconds)> sweep = CaptureRun.Sweep(CaptureRun.LateSeconds, layout);
                if (ship == "titanic")
                {
                    Assert.That(sweep.Count, Is.GreaterThan(CaptureRun.Sweep().Count), "her data places shots");
                }

                Assert.That(CaptureRun.Clash(sweep), Is.Null, ship + ": two shots numbered alike");
                foreach ((string name, double seconds) in sweep)
                {
                    // The timed stretch plays the match up to the late time: a shot set inside it would be taken at its end (#221).
                    Assert.That(
                        seconds <= CaptureRun.LateSeconds - CaptureRun.PlayedSeconds || seconds >= CaptureRun.LateSeconds, Is.True,
                        ship + ": " + name + " at " + seconds + " s, inside the timed stretch");
                }

                for (int index = 1; index < sweep.Count; index++)
                {
                    Assert.That(sweep[index].Seconds, Is.GreaterThanOrEqualTo(sweep[index - 1].Seconds), ship + ": " + sweep[index - 1].Name + " before " + sweep[index].Name);
                }
            }

            Assert.That(checkedShips, Does.Contain("titanic").And.Contain("steamer").And.Contain("freighter"), string.Join(", ", checkedShips));
        }
    }
}
