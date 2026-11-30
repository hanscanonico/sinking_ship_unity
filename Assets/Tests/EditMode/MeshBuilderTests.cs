using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>How MeshBuilder cuts a face it fits onto her shell (MeshBuilder.Fit).</summary>
    public class MeshBuilderTests
    {
        /// <summary>
        /// A fitted face is cut into pieces no longer than FitStep, and every corner of every
        /// piece is the fit of its own point of the face: each corner fitted once and shared,
        /// so pieces meet with no crack.
        /// </summary>
        [Test]
        public void AFittedFaceIsCutAndEveryCornerFitted()
        {
            int calls = 0;
            MeshBuilder mesh = new MeshBuilder(1)
            {
                Fit = point =>
                {
                    calls++;
                    return new Vector3(point.x, point.y, point.z + (0.1f * Mathf.Sin(point.x) * Mathf.Cos(point.y)));
                },
            };

            Vector3 a = new Vector3(0f, 0f, 0f);
            Vector3 b = new Vector3(2.2f, 0f, 0f);
            Vector3 c = new Vector3(2.2f, 1.1f, 0f);
            Vector3 d = new Vector3(0f, 1.1f, 0f);
            mesh.Quad(0, a, b, c, d, Vector3.back);
            int across = Mathf.CeilToInt(2.2f / MeshBuilder.FitStep);
            int along = Mathf.CeilToInt(1.1f / MeshBuilder.FitStep);
            Assert.That(calls, Is.EqualTo((across + 1) * (along + 1)), "each corner of the cut fitted once");

            Mesh made = mesh.ToMesh("cut");
            Assert.That(made.GetTriangles(0).Length, Is.EqualTo(across * along * 6), "a piece a cell of the cut");
            HashSet<Vector3> corners = new HashSet<Vector3>();
            for (int row = 0; row <= along; row++)
            {
                for (int column = 0; column <= across; column++)
                {
                    float left = (float)column / across;
                    Vector3 point = Vector3.Lerp(Vector3.Lerp(a, b, left), Vector3.Lerp(d, c, left), (float)row / along);
                    corners.Add(new Vector3(point.x, point.y, point.z + (0.1f * Mathf.Sin(point.x) * Mathf.Cos(point.y))));
                }
            }

            foreach (Vector3 vertex in made.vertices)
            {
                Assert.That(corners.Contains(vertex), Is.True, "a corner is a fitted point of the face: " + vertex.ToString("F5"));
            }
        }
    }
}
