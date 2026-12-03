using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>How MeshBuilder cuts a face it fits onto her shell (MeshBuilder.Fit), and what it gathered into stretches (ToChunks).</summary>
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

        /// <summary>
        /// The pieces of a cut face that the fit leaves where they are, each sorted alike, are
        /// drawn as one quad: a deck far inside her shell is two triangles, not one piece every
        /// half metre (#298). Pieces painted differently, or bent by the fit, stay apart, and
        /// every piece of the face is still covered once.
        /// </summary>
        [Test]
        public void PiecesOfACutFaceSortedAlikeAreDrawnAsOne()
        {
            MeshBuilder plain = new MeshBuilder(2) { Fit = point => point };
            plain.Quad(0, new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 20f), new Vector3(0f, 0f, 20f), Vector3.up);
            Mesh one = plain.ToMesh("plain");
            Assert.That(one.GetTriangles(0).Length, Is.EqualTo(6), "a face the fit leaves alone is one quad");
            Assert.That(Area(one, 0), Is.EqualTo(200f).Within(1e-3f));
            Object.DestroyImmediate(one);

            // Painted by which half of the face a piece looks at: two quads, each its own paint.
            MeshBuilder halves = new MeshBuilder(2)
            {
                Fit = point => point,
                Indoors = point => true,
                Coat = (point, normal, paint, top) => point.x < 5f ? 0 : 1,
            };
            halves.Quad(0, new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 20f), new Vector3(0f, 0f, 20f), Vector3.up);
            Mesh two = halves.ToMesh("halves");
            Assert.That(two.GetTriangles(0).Length + two.GetTriangles(1).Length, Is.EqualTo(12), "a quad for each paint");
            Assert.That(Area(two, 0), Is.EqualTo(100f).Within(1e-3f));
            Assert.That(Area(two, 1), Is.EqualTo(100f).Within(1e-3f));
            Object.DestroyImmediate(two);

            // Bent along one edge only: the pieces there drawn one by one, the rest as one.
            MeshBuilder edged = new MeshBuilder(1) { Fit = point => point.x > 9.9f ? new Vector3(point.x, point.y + 0.1f, point.z) : point };
            edged.Quad(0, new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 20f), new Vector3(0f, 0f, 20f), Vector3.up);
            Mesh bent = edged.ToMesh("edged");
            int along = Mathf.CeilToInt(20f / MeshBuilder.FitStep);
            Assert.That(bent.GetTriangles(0).Length, Is.EqualTo((along + 1) * 6), "the bent column piece by piece, the rest one quad");
            Object.DestroyImmediate(bent);
        }

        /// <summary>The area of a submesh's triangles.</summary>
        private static float Area(Mesh mesh, int sub)
        {
            Vector3[] points = mesh.vertices;
            int[] corners = mesh.GetTriangles(sub);
            float area = 0f;
            for (int at = 0; at < corners.Length; at += 3)
            {
                area += Vector3.Cross(points[corners[at + 1]] - points[corners[at]], points[corners[at + 2]] - points[corners[at]]).magnitude * 0.5f;
            }

            return area;
        }

        /// <summary>
        /// Cut into stretches, every triangle gathered is in the stretch its middle lies in, once,
        /// with its paint's material, and no stretch has a submesh for a paint it lacks.
        /// </summary>
        [Test]
        public void ChunksHoldEveryTriangleOnceInItsStretch()
        {
            MeshBuilder mesh = new MeshBuilder(3);
            mesh.Quad(0, new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, 1f), new Vector3(0f, 0f, 1f), Vector3.up);
            mesh.Quad(2, new Vector3(0f, 0f, 7f), new Vector3(1f, 0f, 7f), new Vector3(1f, 0f, 8f), new Vector3(0f, 0f, 8f), Vector3.up);
            mesh.Quad(0, new Vector3(0f, 3f, 7f), new Vector3(1f, 3f, 7f), new Vector3(1f, 3f, 8f), new Vector3(0f, 3f, 8f), Vector3.up);
            mesh.Quad(1, new Vector3(0f, 3f, 7.5f), new Vector3(1f, 3f, 7.5f), new Vector3(1f, 4f, 7.5f), new Vector3(0f, 4f, 7.5f), Vector3.back);
            Material[] paints = { new Material(Shader.Find("Hidden/InternalErrorShader")), new Material(Shader.Find("Hidden/InternalErrorShader")), new Material(Shader.Find("Hidden/InternalErrorShader")) };
            List<(Mesh Mesh, Material[] Materials)> chunks = mesh.ToChunks("body", 6f, 2.6f, paints);
            Assert.That(chunks.Count, Is.EqualTo(3), "a stretch for the first quad, one for the second and one for the two over it");
            int triangles = 0;
            foreach ((Mesh chunk, Material[] materials) in chunks)
            {
                Assert.That(materials.Length, Is.EqualTo(chunk.subMeshCount));
                for (int sub = 0; sub < chunk.subMeshCount; sub++)
                {
                    int[] corners = chunk.GetTriangles(sub);
                    Assert.That(corners.Length, Is.GreaterThan(0), "no empty submesh");
                    triangles += corners.Length / 3;
                    for (int at = 0; at < corners.Length; at += 3)
                    {
                        Vector3 middle = (chunk.vertices[corners[at]] + chunk.vertices[corners[at + 1]] + chunk.vertices[corners[at + 2]]) / 3f;
                        Assert.That(chunk.name, Is.EqualTo("body " + Mathf.FloorToInt(middle.z / 6f) + " " + Mathf.FloorToInt(middle.y / 2.6f)));
                    }
                }

                Object.DestroyImmediate(chunk);
            }

            Assert.That(triangles, Is.EqualTo(8), "every triangle once");
            Assert.That(System.Array.IndexOf(chunks[0].Materials, paints[0]), Is.GreaterThanOrEqualTo(0));
            foreach (Material paint in paints)
            {
                Object.DestroyImmediate(paint);
            }
        }
    }
}
