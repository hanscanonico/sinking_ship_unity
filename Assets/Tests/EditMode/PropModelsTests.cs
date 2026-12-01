using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her props drawn as their models (PropModels), held to her data: every crate and piece of
    /// furniture of every ship has its model, each drawn in its own box — its footprint and its
    /// height, the box the match moves —, facing the way her data says, and turned as it drifts.
    /// </summary>
    public class PropModelsTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout? layout = new Fleet(Path.Combine(root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static ModelKit Kit()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            foreach (string part in new[] { PropModels.Crate, PropModels.Table, PropModels.Chair })
            {
                Assert.That(kit!.Has(part), Is.True, "the kit has no " + part + ": make scene");
            }

            return kit!;
        }

        private static Bounds Drawn(ModelKit kit, string part, Matrix4x4 place)
        {
            Bounds? drawn = null;
            foreach (ModelKit.Piece mesh in kit.Part(part))
            {
                foreach (Vector3 point in mesh.Points)
                {
                    Vector3 at = place.MultiplyPoint3x4(point);
                    if (drawn == null)
                    {
                        drawn = new Bounds(at, Vector3.zero);
                    }
                    else
                    {
                        Bounds grown = drawn.Value;
                        grown.Encapsulate(at);
                        drawn = grown;
                    }
                }
            }

            return drawn!.Value;
        }

        [TestCase("steamer")]
        [TestCase("trawler")]
        [TestCase("ferry")]
        [TestCase("titanic")]
        public void EveryPropStandsInItsBox(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            int modelled = 0;
            for (int index = 0; index < layout.Props.Count; index++)
            {
                ShipProp prop = layout.Props[index];
                if (prop.Kind == ShipDrawing.Lifebuoy)
                {
                    continue;
                }

                Assert.That(PropModels.Modelled(kit, prop), Is.True, ship + ": no model for a " + prop.Kind);
                modelled++;
                Bounds part = Drawn(kit, PropModels.PartOf(prop.Kind)!, PropModels.Place(kit, prop, prop.Pos, index));
                Vector3 foot = Axes.Point(prop.Pos);
                double half = prop.Radius * ShipDrawing.CrateSide;

                // Turned a quarter or not at all, its plan is the box's; a little off square only by its cloth or its rope.
                Assert.That(part.min.y, Is.EqualTo(foot.y).Within(0.01f), ship + ": a " + prop.Kind + " off its floor");
                Assert.That(part.max.y, Is.EqualTo(foot.y + (float)prop.Height).Within(0.01f), ship + ": a " + prop.Kind + "'s height");
                Assert.That(part.size.x, Is.EqualTo((float)(half * 2.0)).Within(0.02f), ship + ": a " + prop.Kind + "'s width");
                Assert.That(part.size.z, Is.EqualTo((float)(half * 2.0)).Within(0.02f), ship + ": a " + prop.Kind + "'s depth");
                Assert.That(part.center.x, Is.EqualTo(foot.x).Within(0.02f), ship + ": a " + prop.Kind + " off its place");
                Assert.That(part.center.z, Is.EqualTo(foot.z).Within(0.02f), ship + ": a " + prop.Kind + " off its place");
            }

            Assert.That(modelled, Is.GreaterThan(0), ship + " has no props");
        }

        [Test]
        public void AChairFacesItsTableAndTurnsAsItDrifts()
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship("titanic");
            for (int index = 0; index < layout.Props.Count; index++)
            {
                ShipProp chair = layout.Props[index];
                if (chair.Kind != "dining_chair")
                {
                    continue;
                }

                // Its front, the model's -Y in Blender and -z in its mesh, is the way her data faces it.
                Matrix4x4 place = PropModels.Place(kit, chair, chair.Pos, index);
                Vec3 front = Axes.ToSim(-(Vector3)place.GetColumn(2)).Normalized();
                double yaw = chair.FacingDeg * System.Math.PI / 180.0;
                Assert.That(front.X, Is.EqualTo(System.Math.Cos(yaw)).Within(1e-4));
                Assert.That(front.Z, Is.EqualTo(System.Math.Sin(yaw)).Within(1e-4));

                // A metre from where it stood it has turned DriftTurn, one way or the other by its index.
                double turned = PropModels.Yaw(chair, chair.Pos + new Vec3(1.0, 0.0, 0.0), index) - yaw;
                Assert.That(System.Math.Abs(turned), Is.EqualTo(PropModels.DriftTurn).Within(1e-9));
                return;
            }

            Assert.Fail("the Titanic has no dining chair");
        }
    }
}
