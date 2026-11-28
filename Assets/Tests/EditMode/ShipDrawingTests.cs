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
    /// The meshes a ship is drawn with (ShipDrawing), held to her data: nothing of her is
    /// drawn outside the box her layout and her sections span, and the axes are not mirrored
    /// on the way (Axes) — what is to starboard in the sim is on Unity's +x, her bow on +z.
    /// </summary>
    public class ShipDrawingTests
    {
        private static ShipLayout Steamer()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return MatchRules.Load(Path.Combine(root, "Data")).Ship!;
        }

        [Test]
        public void TheSteamerIsDrawnWithinHerData()
        {
            ShipLayout layout = Steamer();
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder excluder = new MeshBuilder(1);
            ShipDrawing.Body(layout, open, indoor, excluder);
            ShipDrawing.Railings(open, layout, 1.0, new HashSet<int>());

            ShipStructure structure = layout.Structure!;
            double aft = structure.Sections[0].X - (structure.Sections[0].Length * 0.5);
            HullSection last = structure.Sections[structure.Sections.Count - 1];
            double fore = last.X + (last.Length * 0.5);
            double beam = 0.0;
            double top = 0.0;
            foreach (HullSection section in structure.Sections)
            {
                foreach (Vec2 point in section.Outline)
                {
                    beam = System.Math.Max(beam, System.Math.Abs(point.X));
                }
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                top = System.Math.Max(top, blocker.Top);
            }

            const float Slack = 0.2f;
            foreach (MeshBuilder builder in new[] { open, indoor, excluder })
            {
                Bounds bounds = builder.ToMesh("drawn").bounds;
                Assert.That(bounds.min.z, Is.GreaterThan(aft - Slack), "aft of her stern");
                Assert.That(bounds.max.z, Is.LessThan(fore + Slack), "ahead of her stem");
                Assert.That(bounds.min.x, Is.GreaterThan(-beam - Slack), "outboard to port");
                Assert.That(bounds.max.x, Is.LessThan(beam + Slack), "outboard to starboard");
                Assert.That(bounds.min.y, Is.GreaterThan(structure.KeelY - (2f * ShipDrawing.LadderDraft)), "under her keel");
                Assert.That(bounds.max.y, Is.LessThan(top + Slack), "over her tallest blocker");
            }

            Assert.That(indoor.IsEmpty(), Is.False, "the faces that look into her cells");
            Assert.That(excluder.IsEmpty(), Is.False, "the sea's excluder");
        }

        [Test]
        public void StarboardIsUnitysRightOfAnEyeLookingAtHerBow()
        {
            Vector3 bow = Axes.Point(new Vec3(1.0, 0.0, 0.0));
            Vector3 starboard = Axes.Point(new Vec3(0.0, 0.0, 1.0));
            Quaternion atBow = Quaternion.LookRotation(bow, Vector3.up);
            Assert.That(Vector3.Dot(atBow * Vector3.right, starboard), Is.EqualTo(1f).Within(1e-6f));

            // A list to starboard — the sim turns her about her bow's axis — takes her
            // starboard side down in Unity too, and a look yaw of a quarter turn looks there.
            Basis listed = new Basis(new Vec3(1.0, 0.0, 0.0), SimMath.DegToRad(10.0));
            Vector3 side = Axes.Rotation(listed) * starboard;
            Vector3 simSide = Axes.Point(listed * new Vec3(0.0, 0.0, 1.0));
            Assert.That(Vector3.Distance(side, simSide), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(Axes.Point(Axes.Ahead(System.Math.PI * 0.5)), starboard), Is.LessThan(1e-6f));
            Assert.That(Axes.ToSim(Axes.Point(new Vec3(1.0, 2.0, 3.0))), Is.EqualTo(new Vec3(1.0, 2.0, 3.0)));
        }
    }
}
