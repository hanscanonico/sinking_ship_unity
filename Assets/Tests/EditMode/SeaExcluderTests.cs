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

        /// <summary>
        /// The copy of a face of hers in the sea's excluder lies on the face, corner for corner:
        /// lifted off it along each face's normal, the copies of a door's jamb and its wall, and
        /// of a dado rail's facets, parted at the outside corner they meet at, and the sea showed
        /// through the crack in cyan slivers (#226). It passes the depth test there by its
        /// shader's offset toward the eye, which every excluder of hers is drawn in.
        /// </summary>
        [Test]
        public void ACopyInTheExcluderLiesOnTheFaceItCopies()
        {
            MeshBuilder indoor = new MeshBuilder(1);
            MeshBuilder excluder = new MeshBuilder(1);
            MeshBuilder open = new MeshBuilder(1) { Indoors = _ => true, Indoor = indoor, Excluder = excluder };
            open.Box(0, new Vector3(0f, 0f, 0f), new Vector3(0.2f, 2f, 1f));
            Mesh faces = indoor.ToMesh("faces");
            Mesh copies = excluder.ToMesh("copies");
            Assert.That(copies.vertexCount, Is.EqualTo(faces.vertexCount));
            HashSet<Vector3> corners = new HashSet<Vector3>(faces.vertices);
            foreach (Vector3 corner in copies.vertices)
            {
                Assert.That(corners.Contains(corner), Is.True, "a copy's corner at " + corner.ToString("F4") + " on none of the box's");
            }

            Shader? shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Game/Shaders/SeaExcluder.shader");
            Assert.That(shader, Is.Not.Null, "the sea's excluder's shader");
            Material? material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/SeaExcluder.mat");
            Assert.That(material, Is.Not.Null, "no SeaExcluder.mat: make scene");
            Assert.That(material!.shader, Is.EqualTo(shader));
            StringAssert.Contains("Offset -1, -1", File.ReadAllText("Assets/Game/Shaders/SeaExcluder.shader"));
        }
    }
}
