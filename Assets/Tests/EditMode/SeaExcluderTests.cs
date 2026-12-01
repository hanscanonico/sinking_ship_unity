using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A body keeps the sea off itself only where the sea can come over it (MatchView.KeepsSeaOff):
    /// the excluder cuts the sea out of everything behind it on the screen, so a body on the
    /// trawler's working deck, in a cell open to the sky and high over the sea, cut holes of its
    /// capsule's shape in the sea beyond her (#175).
    /// </summary>
    public class SeaExcluderTests
    {
        private static MatchSim Sim(string ship)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchChoices choices = new MatchChoices().WithSeed("1701");
            choices.Ship = ship;
            return MatchSim.Create(choices.Config(rules)!);
        }

        [Test]
        public void ABodyHighOverTheSeaOnHerOpenDeckLeavesTheSeaBeyondHer()
        {
            MatchSim sim = Sim("trawler");
            CellMap cells = new CellMap(sim.Config.Ship.Structure!);
            ShipPose pose = sim.Schedule.PoseAt(0);
            double tall = sim.Config.Rules.BodyHeight;
            int inACell = 0;
            foreach (Dictionary<string, object> seat in (List<Dictionary<string, object>>)sim.Snapshot()["seats"])
            {
                Vec3 feet = (Vec3)seat["pos"];
                inACell += cells.CellAt(feet + new Vec3(0.0, tall * 0.5, 0.0)) != CellMap.None ? 1 : 0;
                Assert.That(MatchView.KeepsSeaOff(cells, pose, feet, tall), Is.False, "a seat starting at " + feet);
            }

            Assert.That(inACell, Is.GreaterThan(0), "seats start in her working deck's cell");
        }

        [Test]
        public void ABodyDownInHerUnderTheSeaKeepsItOff()
        {
            MatchSim sim = Sim("trawler");
            CellMap cells = new CellMap(sim.Config.Ship.Structure!);
            ShipPose pose = sim.Schedule.PoseAt(0);
            Vec3 engineRoom = new Vec3(-9.0, -2.2, 0.0);
            Assert.That(pose.WorldHeight(engineRoom), Is.LessThan(0.0), "her engine room is under her waterline");
            Assert.That(MatchView.KeepsSeaOff(cells, pose, engineRoom, sim.Config.Rules.BodyHeight), Is.True);
            Assert.That(MatchView.KeepsSeaOff(cells, pose, new Vec3(-9.0, -2.2, 30.0), sim.Config.Rules.BodyHeight), Is.False, "in no cell of hers");
        }
    }
}
