using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The far culling leaves what stands in her rooms undrawn past FarCull.Metres of the eye,
    /// and says where each group it draws anew stands in the world: her lamps that reach it
    /// kept their shadows without it, and only those draw theirs again (ShipLamps.Recache, #312).
    /// </summary>
    public class FarCullTests
    {
        [Test]
        public void AGroupDrawnAnewIsSaidWithItsBoxInTheWorld()
        {
            GameObject holder = new GameObject("piece");
            try
            {
                Transform fittings = new GameObject("Fittings").transform;
                fittings.SetParent(holder.transform, false);
                Renderer near = Drawn(fittings, "near indoors", Vector3.zero);
                Renderer far = Drawn(fittings, "far indoors", new Vector3(0f, 0f, 200f));
                FarCull cull = new FarCull(holder.transform, new HashSet<Renderer>());
                Assert.That(cull.Count, Is.EqualTo(2), "a group to each stretch indoors");

                // Her piece carried and turned since, as she sinks: its groups go with it.
                holder.transform.SetPositionAndRotation(new Vector3(5f, -3f, 12f), Quaternion.Euler(4f, 30f, 2f));
                List<Bounds> shown = new List<Bounds>();
                Assert.That(cull.Show(near.bounds.center, shown), Is.True, "the far group left undrawn");
                Assert.That(far.forceRenderingOff, Is.True);
                Assert.That(near.forceRenderingOff, Is.False);
                Assert.That(shown, Is.Empty, "none drawn anew: one left undrawn anew is out of every shadowed lamp's reach");

                Assert.That(cull.Show(far.bounds.center, shown), Is.True, "the eye gone to the far one");
                Assert.That(near.forceRenderingOff, Is.True);
                Assert.That(far.forceRenderingOff, Is.False);
                Assert.That(shown.Count, Is.EqualTo(1), "the far group drawn anew, and only it");
                Assert.That(shown[0].Contains(far.bounds.min) && shown[0].Contains(far.bounds.max), Is.True, "the box round it, where it stands now");
                Assert.That(shown[0].Contains(near.bounds.center), Is.False);

                shown.Clear();
                Assert.That(cull.Show(far.bounds.center, shown), Is.False, "as it was");
                Assert.That(shown, Is.Empty);

                cull.On = false;
                Assert.That(cull.Show(far.bounds.center, shown), Is.True, "culling off draws every group");
                Assert.That(shown.Count, Is.EqualTo(1), "the near one drawn anew");
                Assert.That(shown[0].Contains(near.bounds.center), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        /// <summary>A node drawing a box two metres across, at a point of its parent.</summary>
        private static Renderer Drawn(Transform parent, string name, Vector3 at)
        {
            GameObject made = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            made.transform.SetParent(parent, false);
            made.transform.localPosition = at;
            Mesh mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1f, -1f, -1f), new Vector3(1f, 1f, 1f), new Vector3(1f, -1f, 1f) },
                triangles = new[] { 0, 1, 2 },
            };
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            return made.GetComponent<MeshRenderer>();
        }
    }
}
