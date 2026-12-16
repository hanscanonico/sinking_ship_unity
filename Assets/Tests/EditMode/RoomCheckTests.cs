using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her rooms checked for sense, the part of the Rust game's room checker (its ADR 0148,
    /// drawing::room_check::access) its tests hold on the fleet: every room of every ship has a
    /// way in, a doorway, stair or opening of the bots' walk graph from another room, and its
    /// ways in reach a spawn. A room's pieces of one name on one floor open to each other are
    /// one room (RoomWalls.WholeRooms). Its other rules (a door in every cabin's doorway, WCs
    /// apart, a chair at every desk) the fleet does not hold yet, in the Rust game either, and
    /// are not ported.
    /// </summary>
    public class RoomCheckTests
    {
        private static string Root()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }

        [Test]
        public void EveryRoomOfTheFleetHasAWayInThatLeadsOut()
        {
            string data = Path.Combine(Root(), "Data");
            Fleet fleet = new Fleet(data);
            BrawlRules rules = MatchRules.Load(data).Rules!;
            IndexRules grid = IndexRules.LoadDefault(data);
            List<string> shut = new List<string>();
            foreach (string name in fleet.Names())
            {
                ShipLayout layout = fleet.Layout(name)!;
                foreach (string found in Shut(layout, rules, grid))
                {
                    shut.Add(name + ": " + found);
                }
            }

            Assert.That(shut, Is.Empty, string.Join("\n", shut));
        }

        [Test]
        public void ARoomWalledOffFromHerIsFound()
        {
            string data = Path.Combine(Root(), "Data");
            ShipLayout layout = new Fleet(data).Layout("steamer")!;
            layout.Rooms.Add(new ShipRoom { Name = "sealed store", Area = new Rect2(100.0, 0.0, 3.0, 3.0) });
            List<string> shut = Shut(layout, MatchRules.Load(data).Rules!, IndexRules.LoadDefault(data));
            Assert.That(shut, Has.Some.StartsWith("#" + (layout.Rooms.Count - 1) + " sealed store: no way in"));
        }

        /// <summary>Her rooms with no way in, or whose ways in reach no spawn, each a line.</summary>
        private static List<string> Shut(ShipLayout layout, BrawlRules rules, IndexRules grid)
        {
            int[] whole = new int[layout.Rooms.Count];
            foreach (List<int> cells in new RoomWalls(layout).WholeRooms())
            {
                foreach (int cell in cells)
                {
                    whole[cell] = cells[0];
                }
            }

            Surfaces surfaces = new Surfaces(layout, grid);
            WalkGraph graph = new WalkGraph(layout, surfaces, rules);
            int zones = System.Math.Max(graph.ZoneCount(), 0);
            int WholeAt(int zone)
            {
                int room = graph.RoomOf(zone);
                return room >= 0 ? whole[room] : -1;
            }

            List<int>[] next = new List<int>[zones];
            for (int zone = 0; zone < zones; zone++)
            {
                next[zone] = new List<int>();
            }

            bool[] entered = new bool[layout.Rooms.Count];
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                int a = portal.FromZone;
                int b = portal.ToZone;
                if (a < 0 || b < 0 || a >= zones || b >= zones)
                {
                    continue;
                }

                next[a].Add(b);
                next[b].Add(a);
                int wholeA = WholeAt(a);
                int wholeB = WholeAt(b);
                if (wholeA != wholeB)
                {
                    foreach (int room in new[] { wholeA, wholeB })
                    {
                        if (room >= 0)
                        {
                            entered[room] = true;
                        }
                    }
                }
            }

            bool[] reached = new bool[zones];
            Stack<int> queue = new Stack<int>();
            foreach (Vec3 spawn in layout.Spawns)
            {
                int zone = graph.ZoneAt(spawn, surfaces.Under(spawn, rules.StepHeight));
                if (zone >= 0 && zone < zones && !reached[zone])
                {
                    reached[zone] = true;
                    queue.Push(zone);
                }
            }

            while (queue.Count > 0)
            {
                foreach (int other in next[queue.Pop()])
                {
                    if (!reached[other])
                    {
                        reached[other] = true;
                        queue.Push(other);
                    }
                }
            }

            bool[] wholeReached = new bool[layout.Rooms.Count];
            for (int zone = 0; zone < zones; zone++)
            {
                int room = WholeAt(zone);
                if (room >= 0 && reached[zone])
                {
                    wholeReached[room] = true;
                }
            }

            List<string> shut = new List<string>();
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                if (whole[index] != index)
                {
                    continue;
                }

                if (!entered[index])
                {
                    shut.Add("#" + index + " " + layout.Rooms[index].Name + ": no way in");
                }
                else if (!wholeReached[index] && layout.Spawns.Count > 0)
                {
                    shut.Add("#" + index + " " + layout.Rooms[index].Name + ": its ways in reach no spawn");
                }
            }

            return shut;
        }
    }
}
