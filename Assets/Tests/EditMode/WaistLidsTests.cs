using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A ship under sail's bulwarked waist keeps the sea out while its bulwark stands over the
    /// sea and lets it in once the sea comes over it (WaistLids, #222); a steamer has none.
    /// </summary>
    public class WaistLidsTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data")).Layout(name)!;
        }

        [Test]
        public void HerWaistIsLiddedWhileHerBulwarkStandsOverTheSea()
        {
            GameObject holder = new GameObject("barque");
            try
            {
                HullShape shell = HullShape.Of(Ship("barque"));
                WaistLids lids = new WaistLids(shell, holder.transform, new Material(Shader.Find("Hidden/InternalErrorShader")), 1);
                Assert.That(lids.Count, Is.GreaterThan(4), "a lid each half over her waist");

                // Afloat as built, her waist's bulwark (her main deck's sheer at 0, the sea's face
                // under her waterline) stands over the sea: every lid shown.
                holder.transform.position = new Vector3(0f, 1.5f, 0f);
                lids.Show(holder.transform);
                MeshRenderer[] drawn = holder.GetComponentsInChildren<MeshRenderer>(true);
                Assert.That(System.Array.TrueForAll(drawn, lid => lid.enabled), Is.True);

                // Sunk till her bulwark is under the sea: none.
                holder.transform.position = new Vector3(0f, -2f, 0f);
                lids.Show(holder.transform);
                Assert.That(System.Array.TrueForAll(drawn, lid => !lid.enabled), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [TestCase("steamer")]
        [TestCase("trawler")]
        public void ASteamerHasNone(string name)
        {
            GameObject holder = new GameObject(name);
            try
            {
                WaistLids lids = new WaistLids(HullShape.Of(Ship(name)), holder.transform, new Material(Shader.Find("Hidden/InternalErrorShader")), 1);
                Assert.That(lids.Count, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
