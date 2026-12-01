using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// The sea kept out of a ship under sail's bulwarked waist (HullShape.Sail): her data has
    /// her waist's deck open at her sheer, and the bulwark over it is only drawn, so nothing of
    /// hers kept the HDRP sea from standing inside it as a glassy sheet as soon as the sea rose
    /// over that deck (#222). Over each stretch of her waist, either half of her across, a lid
    /// at her bulwark's top in the sea's excluder, shown only while that half's bulwark top
    /// stands clear of the sea: once the sea comes over it, her waist is the sea's and it is
    /// drawn there. Drawn only, from her drawn shell and her pose; nothing of the match reads it.
    /// </summary>
    public sealed class WaistLids
    {
        /// <summary>How far under her bulwark's top a lid lies, so its rail and capping stand over it.</summary>
        public const double Under = 0.05;

        /// <summary>How clear of the sea's mean face, in metres, a half's lowest corner must stand for its lid to show: its waves' reach.</summary>
        public const float Clear = 0.3f;

        private readonly List<MeshRenderer> _lids = new List<MeshRenderer>();
        private readonly List<Vector3[]> _corners = new List<Vector3[]>();

        public int Count => _lids.Count;

        public WaistLids(HullShape shell, Transform holder, Material excluder, uint layers)
        {
            for (int station = 0; station + 1 < shell.Stations.Count; station++)
            {
                double aft = shell.Stations[station];
                double fore = shell.Stations[station + 1];
                if (shell.Bulwark(aft) <= 0.0 || shell.Bulwark(fore) <= 0.0)
                {
                    continue;
                }

                for (int way = -1; way <= 1; way += 2)
                {
                    double aftTop = Top(shell, station);
                    double foreTop = Top(shell, station + 1);
                    double aftReach = shell.Breadth(aft, aftTop - Under, way);
                    double foreReach = shell.Breadth(fore, foreTop - Under, way);
                    if (double.IsNaN(aftReach) || double.IsNaN(foreReach))
                    {
                        continue;
                    }

                    Vector3[] corners =
                    {
                        Axes.Point(new Vec3(aft, aftTop - Under, 0.0)),
                        Axes.Point(new Vec3(aft, aftTop - Under, way * aftReach)),
                        Axes.Point(new Vec3(fore, foreTop - Under, way * foreReach)),
                        Axes.Point(new Vec3(fore, foreTop - Under, 0.0)),
                    };

                    // Both faces: it is seen from over her and from under the sea's face.
                    Mesh mesh = new Mesh { name = "waist lid" };
                    mesh.vertices = corners;
                    mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
                    mesh.RecalculateBounds();
                    GameObject made = new GameObject("Waist lid", typeof(MeshFilter), typeof(MeshRenderer));
                    made.transform.SetParent(holder, false);
                    made.GetComponent<MeshFilter>().sharedMesh = mesh;
                    MeshRenderer drawn = made.GetComponent<MeshRenderer>();
                    drawn.sharedMaterial = excluder;
                    drawn.renderingLayerMask = layers;
                    drawn.shadowCastingMode = ShadowCastingMode.Off;
                    _lids.Add(drawn);
                    _corners.Add(corners);
                }
            }
        }

        /// <summary>Shows each lid whose lowest corner, where her node now stands, is clear of the sea.</summary>
        public void Show(Transform holder)
        {
            for (int lid = 0; lid < _lids.Count; lid++)
            {
                float lowest = float.PositiveInfinity;
                foreach (Vector3 corner in _corners[lid])
                {
                    lowest = Mathf.Min(lowest, holder.TransformPoint(corner).y);
                }

                bool shown = Kept(lowest);
                if (_lids[lid].enabled != shown)
                {
                    _lids[lid].enabled = shown;
                }
            }
        }

        /// <summary>Whether a half of her waist whose bulwark top's lowest corner stands so high over the sea's mean face keeps the sea out.</summary>
        public static bool Kept(float lowest)
        {
            return lowest > Clear;
        }

        private static double Top(HullShape shell, int station)
        {
            Vec2[] line = shell.Lines[0][station];
            return line[line.Length - 1].Y;
        }
    }
}
