using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The glass the sinking breaks (BrokenGlass, the Godot game's test_broken_glass): which
    /// openings can break, each breakable pane of the steamer's fittings given its broken look
    /// apart under its opening's name, shown once the pose has it given way and mended by a
    /// pose earlier; and the porthole jets hung off the lining of the room inside her plating
    /// (ShellLining, PourPlan).
    /// </summary>
    public class BrokenGlassTests
    {
        private static ShipLayout Steamer()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return MatchRules.Load(Path.Combine(root, "Data")).Ship!;
        }

        private static ShipOpening Named(ShipLayout layout, string name)
        {
            foreach (ShipOpening opening in layout.Structure!.Openings)
            {
                if (opening.Name == name)
                {
                    return opening;
                }
            }

            Assert.Fail("the steamer has no " + name);
            return null!;
        }

        [Test]
        public void OnlyShutGlassThatCanFailBreaks()
        {
            ShipOpening port = new ShipOpening
            {
                Kind = ShipOpening.OpeningKind.Porthole,
                Starts = ShipOpening.OpeningStart.Shut,
                LeakHead = 4.0,
                CollapseHead = 8.0,
            };
            Assert.That(BrokenGlass.Breaks(port), Is.True);

            ShipOpening open = port.Copy();
            open.Starts = ShipOpening.OpeningStart.Open;
            Assert.That(BrokenGlass.Breaks(open), Is.False, "a port open from the first has no glass to break");

            ShipOpening strong = port.Copy();
            strong.LeakHead = 0.0;
            strong.CollapseHead = 0.0;
            Assert.That(BrokenGlass.Breaks(strong), Is.False, "one that cannot fail never breaks");

            ShipOpening door = port.Copy();
            door.Kind = ShipOpening.OpeningKind.WatertightDoor;
            Assert.That(BrokenGlass.Breaks(door), Is.False, "a door is no pane");
        }

        [Test]
        public void APaneIsShownBrokenOnlyOnceItGivesWay()
        {
            GameObject port = new GameObject("port");
            GameObject window = new GameObject("window");
            try
            {
                port.SetActive(false);
                window.SetActive(false);
                BrokenGlass glass = new BrokenGlass(new Dictionary<string, GameObject> { ["port"] = port, ["window"] = window });
                ShipPose pose = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
                pose.Opened["port"] = 1;
                pose.Opened["panel"] = 2;
                glass.Show(pose);
                Assert.That(port.activeSelf, Is.False, "a pane only leaking is whole");
                Assert.That(glass.Broken, Is.EqualTo(0));

                ShipPose later = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
                later.Opened["port"] = 2;
                later.Opened["panel"] = 2;
                glass.Show(later);
                Assert.That(port.activeSelf, Is.True);
                Assert.That(window.activeSelf, Is.False);
                Assert.That(glass.IsBroken("port"), Is.True);

                glass.Show(pose);
                Assert.That(port.activeSelf, Is.False, "a pose before it gave way, a replay sought back, mends it");

                glass.Staged = true;
                Assert.That(port.activeSelf && window.activeSelf, Is.True, "staged, every pane is broken");
                glass.Show(pose);
                Assert.That(window.activeSelf, Is.True, "a pose shown leaves a staged pane broken");
                glass.Staged = false;
                glass.Show(later);
                Assert.That(port.activeSelf, Is.True);
                Assert.That(window.activeSelf, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(port);
                Object.DestroyImmediate(window);
            }
        }

        [Test]
        public void EachOfTheSteamersBreakablePanesHasItsBrokenLook()
        {
            ShipLayout layout = Steamer();
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            Assert.That(kit!.Has(PortFittings.InnerBroken) && kit.Has(PortFittings.OuterBroken) && kit.Has(PortFittings.WindowBroken), Is.True);
            Fittings fittings = new Fittings(kit, layout);
            GameObject holder = new GameObject("fittings under test");
            try
            {
                ShipFittings.Dress(fittings);
                fittings.Into(holder.transform);
                int breakable = 0;
                foreach (ShipOpening opening in layout.Structure!.Openings)
                {
                    if (!BrokenGlass.Breaks(opening))
                    {
                        continue;
                    }

                    breakable++;
                    Assert.That(fittings.Aparts.TryGetValue(opening.Name, out GameObject? pane), Is.True, opening.Name + " has no broken look");
                    Assert.That(pane!.activeSelf, Is.False, opening.Name + " is broken before the sinking breaks it");
                    Assert.That(pane.GetComponentsInChildren<MeshRenderer>(true).Length, Is.GreaterThan(0));
                }

                Assert.That(breakable, Is.EqualTo(52), "the steamer's 36 ports and 16 windows");
                Assert.That(LitPanes.Others(fittings.Aparts).Count, Is.EqualTo(breakable), "every broken look is an opening's, the lit panes (LitPanes) apart");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void AnEngineRoomPortsJetHangsOffTheRoomsLining()
        {
            ShipLayout layout = Steamer();
            ShipOpening port = Named(layout, "port_engine_room_s2");
            Assert.That(ShellLining.Depth(layout, port, -1.0), Is.EqualTo(1.3).Within(1e-6), "her engine room is lined at 3.7 m out, her ports at 5 m");
            Assert.That(ShellLining.Depth(layout, Named(layout, "port_aft_cabins_s3"), -1.0), Is.LessThan(PourPlan.OffShell), "a cabin is lined against her plating");

            ShipStructure structure = layout.Structure!;
            List<ShipOpening> passages = new List<ShipOpening> { port };
            PourPlan bare = new PourPlan(structure, passages, new List<ShipOpening>());
            PourPlan lined = new PourPlan(structure, passages, new List<ShipOpening>(), layout);
            Assert.That(bare.OffShellOf(0), Is.EqualTo(PourPlan.OffShell));
            Assert.That(lined.OffShellOf(0), Is.EqualTo(1.3 + PourPlan.OffWall).Within(1e-6));

            // Under the sea with the room's water low: the jet stands inside the room, clear of its lining.
            ShipPose pose = new ShipPose(0.0, 0.0, 0.0, new Transform3D(Basis.Identity, new Vec3(0.0, 1.0, 0.0)));
            double[] levels = new double[structure.Cells.Count];
            int room = structure.CellNamed("engine_room");
            for (int cell = 0; cell < levels.Length; cell++)
            {
                levels[cell] = structure.Cells[cell].Low.Y + 1.0;
            }

            levels[room] = -2.0;
            List<PourPlan.Burst> bursts = new List<PourPlan.Burst>();
            lined.Find(pose, pose, levels, Vec3.Up, 1.0, bursts);
            Assert.That(lined.Plan(0, levels, pose, Vec3.Up, 1.0, bursts, out PourPlan.Sheet sheet), Is.True, "the sea pours in");
            Assert.That(sheet.Middle.Z, Is.LessThan(3.7), "hung inside the lining's face");
            Assert.That(sheet.Middle.Z, Is.GreaterThan(3.4));
        }
    }
}
