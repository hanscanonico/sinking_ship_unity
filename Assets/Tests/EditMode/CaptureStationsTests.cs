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

                foreach ((string name, Vec3 _, bool aboard, List<(Vec3 Feet, FigureMove Move)> people) in CaptureRun.Stations(layout))
                {
                    // A shot from off her carries its people over as they were set (a body
                    // hanging off the steamer's railing), stood on no deck of hers.
                    if (!aboard)
                    {
                        continue;
                    }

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

        /// <summary>
        /// A station in a cabin of the steamer's, over her waterline, stands on every ship in a room
        /// over hers and in no shaft: the Titanic's cabin shots went to her firemen's spiral trunk,
        /// a room of her steerage by its name, under her waterline (#274).
        /// </summary>
        [Test]
        public void ACabinStationStandsOverHerWaterlineInNoShaft()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout steamer = new Fleet(Path.Combine(root, "Data")).Layout("steamer")!;
            RoomKind[] kinds = RoomKinds.Of(steamer);
            HashSet<string> cabins = new HashSet<string>();
            foreach ((string name, Vec3 station, double _, bool aboard, List<(Vec3, FigureMove)> _) in CaptureRun.Looks(steamer))
            {
                int room = steamer.RoomAt(station, 0.4);
                if (aboard && room >= 0 && kinds[room] == RoomKind.Steerage && !steamer.Spawns.Contains(station))
                {
                    cabins.Add(name);
                }
            }

            Assert.That(cabins, Does.Contain("18_a_cabin"));
            foreach (ShipLayout layout in Ships())
            {
                if (layout.ResourceName == "steamer" || layout.Structure == null)
                {
                    continue;
                }

                foreach ((string name, Vec3 eye, double _, bool _, List<(Vec3, FigureMove)> _) in CaptureRun.Looks(layout))
                {
                    if (!cabins.Contains(name))
                    {
                        continue;
                    }

                    int room = layout.RoomAt(eye, 0.4);
                    Assert.That(eye.Y + 1.6, Is.GreaterThan(layout.Structure.WaterlineY), layout.ResourceName + " " + name + " at " + eye + ": under her waterline");
                    Assert.That(room >= 0 && CaptureStations.Shaft(layout.Rooms[room].Name), Is.False, layout.ResourceName + " " + name + " at " + eye + ": in a shaft");
                }
            }
        }

        /// <summary>
        /// A station in a cabin of the steamer's stands on the Titanic in a room of hers with a berth
        /// in it: by size alone her cabin shots stood in a bare locker 2 m square (#274).
        /// </summary>
        [Test]
        public void ACabinStationStandsInARoomWithABerthOnTheTitanic()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout steamer = new Fleet(Path.Combine(root, "Data")).Layout("steamer")!;
            RoomKind[] kinds = RoomKinds.Of(steamer);
            Dictionary<string, (Vec3 Station, double Yaw)> cabins = new Dictionary<string, (Vec3, double)>();
            foreach ((string name, Vec3 station, double yaw, bool aboard, List<(Vec3, FigureMove)> _) in CaptureRun.Looks(steamer))
            {
                int room = steamer.RoomAt(station, 0.4);
                if (aboard && room >= 0 && kinds[room] == RoomKind.Steerage && !steamer.Spawns.Contains(station))
                {
                    cabins[name] = (station, yaw);
                }
            }

            ShipLayout? titanic = null;
            foreach (ShipLayout layout in Ships())
            {
                titanic = layout.ResourceName == "titanic" ? layout : titanic;
            }

            HashSet<ShipRoom> slept = new HashSet<ShipRoom>();
            foreach (CabinFittings.Placed part in CabinFittings.Placements(titanic!, ShipDrawing.Indoors(titanic!)))
            {
                if (part.Part == FurnitureFittings.Berth || part.Part == CabinFittings.Folded)
                {
                    slept.Add(part.Room);
                }
            }

            // Only a station carried from the steamer's: not one the Titanic has of her own.
            CaptureStations mover = new CaptureStations(steamer, titanic!, slept);
            int held = 0;
            foreach ((string name, Vec3 eye, double _, bool _, List<(Vec3, FigureMove)> _) in CaptureRun.Looks(titanic!))
            {
                if (!cabins.TryGetValue(name, out (Vec3 Station, double Yaw) was))
                {
                    continue;
                }

                CaptureStations.Moved moved = mover.Aboard(was.Station);
                if (!moved.Found || (eye - mover.Eye(moved, was.Station, was.Yaw)).Length() > 1e-6)
                {
                    continue;
                }

                int room = titanic!.RoomAt(eye, 0.4);
                Assert.That(room >= 0 && slept.Contains(titanic.Rooms[room]), Is.True, name + " at " + eye + ": in " + (room >= 0 ? titanic.Rooms[room].Name : "no room") + ", no berth in it");
                held++;
            }

            Assert.That(held, Is.GreaterThan(4));
        }

        /// <summary>The Titanic's people shots look along her deck, not into the underside of a stair rising across their look (#274).</summary>
        [Test]
        public void HerPeopleShotsLookUnderNoStair()
        {
            ShipLayout? titanic = null;
            foreach (ShipLayout layout in Ships())
            {
                titanic = layout.ResourceName == "titanic" ? layout : titanic;
            }

            int held = 0;
            foreach ((string name, Vec3 eye, double yaw, bool _, List<(Vec3, FigureMove)> _) in CaptureRun.Looks(titanic!))
            {
                if (!System.Array.Exists(new[] { "50_", "51_", "52_", "53_", "60_", "901_", "902_" }, begins => name.StartsWith(begins, System.StringComparison.Ordinal)))
                {
                    continue;
                }

                held++;
                Vec2 way = new Vec2(SimMath.Cos(yaw * System.Math.PI / 180.0), SimMath.Sin(yaw * System.Math.PI / 180.0));
                for (double ahead = 0.25; ahead <= CaptureStations.LookClear + 1e-9; ahead += 0.25)
                {
                    Vec2 point = new Vec2(eye.X, eye.Z) + (way * ahead);
                    foreach (ShipRamp ramp in titanic!.Ramps)
                    {
                        double over = ramp.Area.HasPoint(point) ? ramp.HeightAt(point.X, point.Y) - eye.Y : double.NaN;
                        Assert.That(over > CaptureStations.StairLow && over < CaptureStations.StairHigh, Is.False, name + " at " + eye + " looks under a stair " + ahead + " m on");
                    }
                }
            }

            Assert.That(held, Is.EqualTo(7));
        }

        /// <summary>An eye whose look on the steamer was clear for CaptureStations.LookClear has it clear on the Titanic: not against a wall or a machine (#274).</summary>
        [Test]
        public void AnEyeWithAClearLookOnTheSteamerHasItOnTheTitanic()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Fleet fleet = new Fleet(Path.Combine(root, "Data"));
            ShipLayout steamer = fleet.Layout("steamer")!;
            ShipLayout? titanic = null;
            foreach (ShipLayout layout in Ships())
            {
                titanic = layout.ResourceName == "titanic" ? layout : titanic;
            }

            CaptureStations mover = new CaptureStations(steamer, titanic!);
            Dictionary<string, (Vec3 Station, double Yaw)> set = new Dictionary<string, (Vec3, double)>();
            foreach ((string name, Vec3 station, double yaw, bool aboard, List<(Vec3, FigureMove)> _) in CaptureRun.Looks(steamer))
            {
                if (aboard && !steamer.Spawns.Contains(station))
                {
                    set[name] = (station, yaw);
                }
            }

            int held = 0;
            List<string> blind = new List<string>();
            foreach ((string name, Vec3 eye, double yaw, bool aboard, List<(Vec3, FigureMove)> _) in CaptureRun.Looks(titanic!))
            {
                if (!aboard || !set.TryGetValue(name, out (Vec3 Station, double Yaw) was) || !mover.LookedClear(was.Station, was.Yaw))
                {
                    continue;
                }

                // Only a station carried from the steamer's: not one the Titanic has of her own, nor one placed by her data.
                CaptureStations.Moved moved = mover.Aboard(was.Station);
                if (!moved.Found || (eye - mover.Eye(moved, was.Station, was.Yaw)).Length() > 1e-6)
                {
                    continue;
                }

                held++;
                if (!CaptureStations.LooksClear(titanic!, eye, moved.Plan, yaw))
                {
                    blind.Add(name + " at " + eye);
                }
            }

            // A cabin's door and its side against her shell, from a third-class cabin of hers too small to stand back in.
            Assert.That(held, Is.GreaterThan(40));
            Assert.That(blind.Count, Is.LessThanOrEqualTo(2), string.Join("; ", blind));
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

        /// <summary>
        /// The Titanic's hold carried onto the steamer stood the eye a hand under the treads of her
        /// ladder-way down from the bosun's store, which filled the picture as chequer plate tiled
        /// five times too coarse (#282): an eye is stood where no stair stands over its feet within
        /// a head's height and a hand.
        /// </summary>
        [Test]
        public void AHoldsEyeCarriedOntoTheSteamerStandsUnderNoStair()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout steamer = new Fleet(Path.Combine(root, "Data")).Layout("steamer")!;
            int seen = 0;
            foreach ((string name, Vec3 station, bool aboard, List<(Vec3, FigureMove)> _) in CaptureRun.Stations(steamer))
            {
                if (!aboard || !(name.StartsWith("144_", System.StringComparison.Ordinal) || name.StartsWith("606_", System.StringComparison.Ordinal)))
                {
                    continue;
                }

                seen++;
                Rect2 body = new Rect2(new Vec2(station.X, station.Z), Vec2.Zero).Grow(0.3);
                foreach (ShipRamp ramp in steamer.Ramps)
                {
                    if (!ramp.Area.Intersects(body))
                    {
                        continue;
                    }

                    double over = ramp.HeightAt(station.X, station.Z) - station.Y;
                    Assert.That(over <= 0.05 || over >= CaptureStations.Headroom, Is.True, name + " at " + station + ": a stair " + over + " m over its feet");
                }
            }

            Assert.That(seen, Is.EqualTo(2));
        }
    }
}
