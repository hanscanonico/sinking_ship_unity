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
    /// Her rudder and screw on a stern frame (SternGear): deadwood and a sole piece hold them to her keel.
    /// </summary>
    public class SternFrameTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data")).Layout(name)!;
        }

        /// <summary>
        /// Her rudder and her screw hang on a stern frame, not on nothing (#166): along her
        /// centreline, from the rudder's fore edge forward to where her run comes down to the
        /// rudder's foot, her bottom's paint runs unbroken low under her — her sole piece under
        /// the screw, her deadwood up into her bottom —, so lifted out of the sea they are hers.
        /// </summary>
        [TestCase("steamer")]
        [TestCase("trawler")]
        [TestCase("tug")]
        [TestCase("barque")]
        public void HerRudderHangsOnAFrameDownToHerKeel(string name)
        {
            ShipLayout layout = Ship(name);
            HullShape shape = new HullShape(layout.Structure!);
            SternGear gear = SternGear.Of(layout, shape)!;
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, new MeshBuilder(ShipDrawing.Paints), new MeshBuilder(1));
            Mesh drawn = open.ToMesh("drawn");
            Vector3[] points = drawn.vertices;
            int[] bottom = drawn.GetTriangles((int)ShipPaint.HullBottom);

            // Where her drawn bottom first comes down to the rudder's foot, on her centreline.
            double keel = double.NaN;
            for (int station = 1; station < shape.Stations.Count && double.IsNaN(keel); station++)
            {
                double near = shape.Lines[0][station - 1][0].Y;
                double far = shape.Lines[0][station][0].Y;
                if (far <= gear.RudderFoot && near > gear.RudderFoot)
                {
                    keel = shape.Stations[station - 1]
                        + ((shape.Stations[station] - shape.Stations[station - 1]) * (near - gear.RudderFoot) / (near - far));
                }
            }

            double from = gear.RudderHead[gear.RudderHead.Count - 1].X;
            Assert.That(keel, Is.GreaterThan(from), name + ": her keel comes down forward of her rudder");
            for (double x = from + 0.05; x < keel - 0.05; x += 0.1)
            {
                bool held = false;
                for (int corner = 0; corner + 2 < bottom.Length && !held; corner += 3)
                {
                    Vector3 a = points[bottom[corner]];
                    Vector3 b = points[bottom[corner + 1]];
                    Vector3 c = points[bottom[corner + 2]];
                    float least = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
                    float most = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                    float low = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                    float wide = Mathf.Max(Mathf.Abs(a.x), Mathf.Max(Mathf.Abs(b.x), Mathf.Abs(c.x)));
                    held = least <= x && most >= x && wide < 0.3f && low < gear.RudderFoot + 0.3;
                }

                Assert.That(held, Is.True, name + ": nothing of her stern frame at x " + x.ToString("0.00"));
            }
        }
    }
}
