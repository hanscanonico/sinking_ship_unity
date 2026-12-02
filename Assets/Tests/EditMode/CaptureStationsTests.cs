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
                // The steamer's are as they were set, by hand.
                if (layout.ResourceName == "steamer")
                {
                    continue;
                }

                foreach ((string name, Vec3 _, bool _, List<(Vec3 Feet, FigureMove Move)> people) in CaptureRun.Stations(layout))
                {
                    foreach ((Vec3 feet, FigureMove move) in people)
                    {
                        if (move == FigureMove.Swim || move == FigureMove.Tread || move == FigureMove.Fall)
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

        /// <summary>
        /// Each person the steamer's eye sees at a station is seen on every other ship: before the
        /// eye and within CaptureStations.InView of its look. Carried onto the Titanic, her shots
        /// of people on deck went eighteen metres down into a stokehold, the people stood where
        /// they were from the station and the eye stood clear of a boiler apart from them; shot
        /// 1054 looked down an empty aisle (#247). The tug's stair and the trawler's cabin are too
        /// small to stand everyone before the eye, and are not held to it.
        /// </summary>
        [Test]
        public void EveryPersonTheSteamersEyeSeesIsSeenOnEveryShip()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout steamer = new Fleet(Path.Combine(root, "Data")).Layout("steamer")!;
            Dictionary<string, List<bool>> seen = new Dictionary<string, List<bool>>();
            foreach ((string name, Vec3 station, double yaw, bool aboard, List<(Vec3 Feet, FigureMove Move)> people) in CaptureRun.Looks(steamer))
            {
                seen[name] = people.ConvertAll(one => aboard && CaptureStations.Seen(one.Feet - station, yaw));
            }

            Assert.That(seen["1054_men_crawling_climbing_and_shoving"], Has.All.True);
            foreach (ShipLayout layout in Ships())
            {
                if (layout.ResourceName == "steamer" || layout.ResourceName == "tug" || layout.ResourceName == "trawler")
                {
                    continue;
                }

                foreach ((string name, Vec3 eye, double yaw, bool _, List<(Vec3 Feet, FigureMove Move)> people) in CaptureRun.Looks(layout))
                {
                    for (int at = 0; at < people.Count; at++)
                    {
                        if (seen.TryGetValue(name, out List<bool>? was) && was[at])
                        {
                            Vec3 feet = people[at].Feet;
                            Assert.That(CaptureStations.Seen(feet - eye, yaw), Is.True, layout.ResourceName + " " + name + ": a person at " + feet + " is out of the sight of the eye at " + eye);
                        }
                    }
                }
            }
        }

        /// <summary>A station on the steamer's open deck goes to an open deck of the Titanic's, no deck over it: not down into a stokehold, which no room of her data holds.</summary>
        [Test]
        public void AStationOnTheSteamersOpenDeckIsUnderTheTitanicsSky()
        {
            ShipLayout? titanic = null;
            foreach (ShipLayout layout in Ships())
            {
                if (layout.ResourceName == "titanic")
                {
                    titanic = layout;
                }
            }

            Assert.That(titanic, Is.Not.Null);
            int held = 0;
            foreach ((string name, Vec3 eye, double _, bool _, List<(Vec3, FigureMove)> _) in CaptureRun.Looks(titanic!))
            {
                if (name.StartsWith("1054_", System.StringComparison.Ordinal) || name.StartsWith("53_", System.StringComparison.Ordinal))
                {
                    Vec2 plan = new Vec2(eye.X, eye.Z);
                    Assert.That(titanic!.Platforms.Exists(deck => deck.Height > eye.Y + 0.01 && deck.Area.HasPoint(plan)), Is.False, name + " at " + eye + " stands under a deck of hers");
                    held++;
                }
            }

            Assert.That(held, Is.EqualTo(2));
        }

        [Test]
        public void AStationInsideTheSteamerIsInsideEveryShip()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout steamer = new Fleet(Path.Combine(root, "Data")).Layout("steamer")!;
            Dictionary<string, Vec3> set = new Dictionary<string, Vec3>();
            foreach ((string name, Vec3 station, bool aboard, List<(Vec3, FigureMove)> _) in CaptureRun.Stations(steamer))
            {
                // A shot from a seat's spawn is from the ship's own spawn on every ship.
                if (aboard && steamer.Rooms.Exists(room => room.Area.HasPoint(new Vec2(station.X, station.Z)) && System.Math.Abs(room.FloorHeight - station.Y) < 0.05) && !steamer.Spawns.Contains(station))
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
