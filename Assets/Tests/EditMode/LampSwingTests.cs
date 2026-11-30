using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>Her rooms' hanging lamps swinging as she turns (LampSwing; the Godot game's test of ShipLamp's swing).</summary>
    public class LampSwingTests
    {
        private static Vector3 Heeled(float degrees)
        {
            return Quaternion.AngleAxis(degrees, Vector3.forward) * Vector3.down;
        }

        [Test]
        public void AStillShipLeavesItsLampsStill()
        {
            LampSwing swing = new LampSwing();
            Assert.That(swing.Step(Vector3.down, 0.02f), Is.True, "hung, the first time");
            Assert.That(swing.Hang, Is.EqualTo(Vector3.down));
            for (int frame = 0; frame < 100; frame++)
            {
                Assert.That(swing.Step(Vector3.down, 0.02f), Is.False, "nothing to turn");
            }

            Assert.That(swing.Resting, Is.True);
            Assert.That(swing.Turn(), Is.EqualTo(Quaternion.identity));
        }

        /// <summary>A lurch of ten degrees sets it rocking past plumb and back, dying away till it hangs plumb and still again.</summary>
        [Test]
        public void ALurchSetsItRockingTillItHangsPlumbAgain()
        {
            LampSwing swing = new LampSwing();
            swing.Step(Vector3.down, 0.02f);
            Vector3 down = Heeled(10f);
            float most = 0f;
            float seconds = 0f;
            while (!swing.Resting || seconds == 0f)
            {
                swing.Step(down, 0.02f);
                seconds += 0.02f;
                most = Mathf.Max(most, Vector3.Angle(Vector3.down, swing.Hang));
                Assert.That(seconds, Is.LessThan(15f), "it comes to rest");
            }

            Assert.That(most, Is.GreaterThan(12f), "swinging past plumb");
            Assert.That(seconds, Is.GreaterThan(2f), "rocking a while");
            Assert.That(Vector3.Angle(down, swing.Hang), Is.LessThan(0.01f), "plumb at last");
            Assert.That(swing.Step(down, 0.02f), Is.False, "and still");
        }

        /// <summary>A slow frame swings it as the frames that make it up would, never flinging it off.</summary>
        [Test]
        public void ASlowFrameIsSteppedInShortSteps()
        {
            LampSwing fast = new LampSwing();
            LampSwing slow = new LampSwing();
            fast.Step(Vector3.down, 0f);
            slow.Step(Vector3.down, 0f);
            Vector3 down = Heeled(10f);
            for (int frame = 0; frame < 30; frame++)
            {
                fast.Step(down, LampSwing.LongestStep);
            }

            slow.Step(down, LampSwing.LongestStep * 30f);
            Assert.That(Vector3.Angle(fast.Hang, slow.Hang), Is.LessThan(0.01f));
        }

        /// <summary>However far she lists, a globe is drawn no further off her deckhead's square than its gallery lets it.</summary>
        [Test]
        public void ADeepListTiltsItNoFurtherThanItsGallery()
        {
            LampSwing swing = new LampSwing();
            swing.Step(Heeled(35f), 0f);
            float tilt = Quaternion.Angle(Quaternion.identity, swing.Turn());
            Assert.That(tilt, Is.EqualTo(LampSwing.MostTilt).Within(0.01f));
            LampSwing little = new LampSwing();
            little.Step(Heeled(5f), 0f);
            Assert.That(Quaternion.Angle(Quaternion.identity, little.Turn()), Is.EqualTo(5f).Within(0.01f), "a little list as it hangs");
        }

        /// <summary>
        /// The steamer's globes, hung from her kit, swing as one as she lurches: those near the
        /// eye are turned with the pendulum, her caged lamps never; those far off once the eye
        /// comes near.
        /// </summary>
        [Test]
        public void HerGlobesSwingAsSheLurches()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assume.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = MatchRules.Load(Path.Combine(root, "Data")).Ship!;
            GameObject ship = new GameObject("Lamp swing test");
            try
            {
                ShipLamps lamps = new ShipLamps(layout, ship.transform, kit!.Of(Finish.Opal), kit.Excluder, new Fittings(kit, layout));
                Assert.That(lamps.Hanging, Is.GreaterThan(0), "her cabins' globes hang");
                Transform[] hangers = System.Array.FindAll(ship.GetComponentsInChildren<Transform>(), each => each.name == "Hang");
                Assert.That(hangers, Has.Length.EqualTo(lamps.Hanging), "each from a node of its own");
                Vec3 eye = Axes.ToSim(ship.transform.InverseTransformPoint(hangers[0].position));
                lamps.Swing(ship.transform, 0.02f, eye);
                Assert.That(lamps.Tilt, Is.EqualTo(0f).Within(1e-3f), "still while she stands upright");

                // She lurches ten degrees to starboard.
                ship.transform.rotation = Quaternion.AngleAxis(10f, Vector3.forward);
                float most = 0f;
                for (int frame = 0; frame < 50; frame++)
                {
                    lamps.Swing(ship.transform, 0.02f, eye);
                    most = Mathf.Max(most, lamps.Tilt);
                }

                Assert.That(most, Is.GreaterThan(10f), "swinging past plumb");
                Assert.That(Quaternion.Angle(hangers[0].localRotation, Quaternion.identity), Is.GreaterThan(1f), "the globe by the eye turned");
                Transform? far = System.Array.Find(hangers, each => (Axes.ToSim(ship.transform.InverseTransformPoint(each.position)) - eye).Length() > ShipLamps.Reach + 1f);
                if (far != null)
                {
                    Assert.That(far.localRotation, Is.EqualTo(Quaternion.identity), "one out of reach left as it was");
                }
            }
            finally
            {
                Object.DestroyImmediate(ship);
            }
        }
    }
}
