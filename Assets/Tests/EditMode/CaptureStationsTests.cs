using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The capture's stations are carried onto every ship from the one each was set on
    /// (CaptureStations): its people stand on a floor of hers clear of what stands there, and
    /// its eye inside her where it was inside the steamer. They were the steamer's on every ship,
    /// so the freighter's people stood waist-deep in a hatch and the tug's cabin shots looked at
    /// the sea from under it (#230).
    /// </summary>
    public class CaptureStationsTests
    {
        private static IEnumerable<ShipLayout> Ships()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            foreach (string file in Directory.GetFiles(Path.Combine(root, "Data", "ships"), "*.json"))
            {
                MatchConfig? config = new MatchChoices { Ship = Path.GetFileNameWithoutExtension(file) }.WithSeed("1").Config(rules);
                if (config != null)
                {
                    yield return config.Ship;
                }
            }
        }

        [Test]
        public void EveryPersonStoodForAPictureStandsOnHerFloorClearOfWhatStandsThere()
        {
            foreach (ShipLayout layout in Ships())
            {
                foreach ((string name, Vec3 _, bool _, List<(Vec3 Feet, FigureMove Move)> people) in CaptureRun.Stations(layout))
                {
                    foreach ((Vec3 feet, FigureMove move) in people)
                    {
                        if (move == FigureMove.Swim || move == FigureMove.Tread || move == FigureMove.Fall || feet.Y > 0.3 && layout.ResourceName == "steamer")
                        {
                            continue;
                        }

                        Vec2 plan = new Vec2(feet.X, feet.Z);
                        bool floored = layout.Platforms.Exists(deck => deck.Area.HasPoint(plan) && System.Math.Abs(deck.Height - feet.Y) < 0.05);
                        Assert.That(floored, Is.True, layout.ResourceName + " " + name + ": a person at " + feet + " stands on no deck of hers");
                        Rect2 body = new Rect2(plan, Vec2.Zero).Grow(0.3);
                        ShipBlocker? inside = layout.Blockers.Find(blocker => blocker.Bottom < feet.Y + 1.5 && blocker.Top > feet.Y + 0.1 && blocker.Area.Intersects(body));
                        Assert.That(inside, Is.Null, layout.ResourceName + " " + name + ": a person at " + feet + " stands in a blocker of hers");
                    }
                }
            }
        }

        [Test]
        public void AStationInsideTheSteamerIsInsideEveryShip()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout steamer = new Fleet(Path.Combine(root, "Data")).Layout("steamer")!;
            Dictionary<string, Vec3> set = new Dictionary<string, Vec3>();
            foreach ((string name, Vec3 station, bool aboard, List<(Vec3, FigureMove)> _) in CaptureRun.Stations(steamer))
            {
                if (aboard && steamer.RoomAt(station, 0.4) >= 0)
                {
                    set[name] = station;
                }
            }

            Assert.That(set.ContainsKey("18_a_cabin"), Is.True);
            foreach (ShipLayout layout in Ships())
            {
                if (layout.ResourceName == "steamer")
                {
                    continue;
                }

                foreach ((string name, Vec3 station, bool aboard, List<(Vec3, FigureMove)> _) in CaptureRun.Stations(layout))
                {
                    if (set.ContainsKey(name) && aboard)
                    {
                        Assert.That(layout.RoomAt(station, 0.4), Is.GreaterThanOrEqualTo(0), layout.ResourceName + " " + name + " at " + station + ": in no room of hers");
                    }
                }
            }
        }
    }
}
