using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her body's stretches and her fittings are made in batches, their numbers written on
    /// workers straight into the engine's mesh data (MeshBatch, #312): every mesh is the one the
    /// simple calls made of the same numbers, a mesh at a time, to the bit — its stream of
    /// corners and its indices byte for byte, its attributes and their formats, its indices'
    /// format, each submesh's range and bounds, its own bounds, its name and its materials.
    /// </summary>
    public class MeshBatchTests
    {
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static ShipLayout Ship(string name)
        {
            ShipLayout? layout = new Fleet(Path.Combine(Root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        /// <summary>The boxes her models draw, which her body leaves out, as MatchView has them with every model of the kit.</summary>
        private static HashSet<ShipBlocker> Furnished(ShipLayout layout)
        {
            HashSet<ShipBlocker> found = FurnitureFittings.Furnished(layout);
            CabinFittings.Drawn(layout, found);
            ServiceFittings.Drawn(layout, found);
            GearFittings.Drawn(layout, found);
            DeckFittings.Drawn(layout, found);
            Machinery.Drawn(layout, found);
            LowerFittings.Drawn(layout, found);
            return found;
        }

        private static ModelKit Kit()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            return kit!;
        }

        /// <summary>A material of its own to each of her paints, so each submesh's is told apart.</summary>
        private static Material[] Paints()
        {
            Material[] paints = new Material[ShipDrawing.Paints];
            for (int paint = 0; paint < paints.Length; paint++)
            {
                paints[paint] = new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "paint " + paint };
            }

            return paints;
        }

        private static string Bits(Vector3 value)
        {
            return BitConverter.SingleToInt32Bits(value.x).ToString("x8", CultureInfo.InvariantCulture) + " "
                + BitConverter.SingleToInt32Bits(value.y).ToString("x8", CultureInfo.InvariantCulture) + " "
                + BitConverter.SingleToInt32Bits(value.z).ToString("x8", CultureInfo.InvariantCulture);
        }

        private static string Told(Bounds bounds)
        {
            return "centre " + Bits(bounds.center) + ", extents " + Bits(bounds.extents) + " (" + bounds + ")";
        }

        private static string Told(SubMeshDescriptor said)
        {
            return "indices " + said.indexStart + "+" + said.indexCount + " " + said.topology + ", base " + said.baseVertex
                + ", corners " + said.firstVertex + "+" + said.vertexCount + ", " + Told(said.bounds);
        }

        private static string Layout(Mesh mesh)
        {
            StringBuilder told = new StringBuilder();
            foreach (VertexAttributeDescriptor attribute in mesh.GetVertexAttributes())
            {
                told.Append(attribute.attribute + " " + attribute.format + "x" + attribute.dimension + " in stream " + attribute.stream + "; ");
            }

            told.Append(mesh.vertexBufferCount + " streams:");
            for (int stream = 0; stream < mesh.vertexBufferCount; stream++)
            {
                told.Append(" " + mesh.GetVertexBufferStride(stream));
            }

            return told.ToString();
        }

        /// <summary>Where two runs of bytes first part, -1 where they are the same.</summary>
        private static int Parted(byte[] one, byte[] other)
        {
            for (int at = 0; at < Math.Min(one.Length, other.Length); at++)
            {
                if (one[at] != other[at])
                {
                    return at;
                }
            }

            return one.Length == other.Length ? -1 : Math.Min(one.Length, other.Length);
        }

        /// <summary>A mesh made as the one the simple calls made, to the bit.</summary>
        private static void AssertSame(Mesh expected, Mesh made, string what)
        {
            Assert.That(made.name, Is.EqualTo(expected.name), what + ": its name");
            Assert.That(Layout(made), Is.EqualTo(Layout(expected)), what + ": its corners' attributes");
            Assert.That(made.vertexCount, Is.EqualTo(expected.vertexCount), what + ": its corners");
            Assert.That(made.indexFormat, Is.EqualTo(expected.indexFormat), what + ": its indices' format");
            Assert.That(made.subMeshCount, Is.EqualTo(expected.subMeshCount), what + ": its submeshes");
            for (int sub = 0; sub < expected.subMeshCount; sub++)
            {
                Assert.That(Told(made.GetSubMesh(sub)), Is.EqualTo(Told(expected.GetSubMesh(sub))), what + ": submesh " + sub);
            }

            Assert.That(Told(made.bounds), Is.EqualTo(Told(expected.bounds)), what + ": its bounds");
            using (Mesh.MeshDataArray both = Mesh.AcquireReadOnlyMeshData(new List<Mesh> { expected, made }))
            {
                Assert.That(Parted(both[1].GetVertexData<byte>().ToArray(), both[0].GetVertexData<byte>().ToArray()), Is.EqualTo(-1), what + ": its corners, byte for byte");
                Assert.That(Parted(both[1].GetIndexData<byte>().ToArray(), both[0].GetIndexData<byte>().ToArray()), Is.EqualTo(-1), what + ": its indices, byte for byte");
            }
        }

        /// <summary>
        /// What MeshBuilder.ToChunks made of what a builder gathered, a mesh at a time with the
        /// simple calls, before its meshes were made in a batch (#312): the builder's numbers read
        /// back off the one mesh it makes of all it gathered (MeshBuilder.ToMesh).
        /// </summary>
        private static List<(Mesh Mesh, Material[] Materials)> SimplyChunked(MeshBuilder built, string name, float along, float deck, Material[] paints)
        {
            Mesh whole = built.ToMesh("whole");
            Numbers gathered = new Numbers(whole);
            Object.DestroyImmediate(whole);
            List<Vector3> allPoints = gathered.Points;
            List<Vector3> allNormals = gathered.Normals;
            List<Vector4> allTangents = gathered.Tangents;
            List<Vector2> allPlaces = gathered.Places;
            List<List<int>> allTriangles = gathered.Subs;
            SortedDictionary<(int Along, int Up), List<int>[]> buckets = new SortedDictionary<(int Along, int Up), List<int>[]>();
            for (int paint = 0; paint < allTriangles.Count; paint++)
            {
                List<int> triangles = allTriangles[paint];
                for (int at = 0; at + 2 < triangles.Count; at += 3)
                {
                    Vector3 middle = (allPoints[triangles[at]] + allPoints[triangles[at + 1]] + allPoints[triangles[at + 2]]) / 3f;
                    (int, int) key = (Mathf.FloorToInt(middle.z / along), Mathf.FloorToInt(middle.y / deck));
                    if (!buckets.TryGetValue(key, out List<int>[]? bucket))
                    {
                        bucket = new List<int>[allTriangles.Count];
                        buckets[key] = bucket;
                    }

                    (bucket[paint] ??= new List<int>()).Add(at);
                }
            }

            List<(Mesh Mesh, Material[] Materials)> made = new List<(Mesh Mesh, Material[] Materials)>();
            int[] remap = new int[allPoints.Count];
            int[] stamp = new int[allPoints.Count];
            int stamped = 0;
            List<Vector3> points = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> places = new List<Vector2>();
            List<Vector4> tangents = new List<Vector4>();
            List<int> corners = new List<int>();
            foreach (KeyValuePair<(int Along, int Up), List<int>[]> bucket in buckets)
            {
                stamped++;
                points.Clear();
                normals.Clear();
                places.Clear();
                tangents.Clear();
                List<int> used = new List<int>();
                List<int[]> subs = new List<int[]>();
                for (int paint = 0; paint < bucket.Value.Length; paint++)
                {
                    List<int>? starts = bucket.Value[paint];
                    if (starts == null)
                    {
                        continue;
                    }

                    corners.Clear();
                    List<int> triangles = allTriangles[paint];
                    foreach (int start in starts)
                    {
                        for (int corner = 0; corner < 3; corner++)
                        {
                            int index = triangles[start + corner];
                            if (stamp[index] != stamped)
                            {
                                stamp[index] = stamped;
                                remap[index] = points.Count;
                                points.Add(allPoints[index]);
                                normals.Add(allNormals[index]);
                                places.Add(allPlaces[index]);
                                tangents.Add(allTangents[index]);
                            }

                            corners.Add(remap[index]);
                        }
                    }

                    used.Add(paint);
                    subs.Add(corners.ToArray());
                }

                Mesh mesh = new Mesh { name = name + " " + bucket.Key.Along + " " + bucket.Key.Up };
                mesh.indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, places);
                mesh.SetTangents(tangents);
                mesh.subMeshCount = used.Count;
                Material[] materials = new Material[used.Count];
                for (int sub = 0; sub < used.Count; sub++)
                {
                    mesh.SetTriangles(subs[sub], sub, false);
                    materials[sub] = paints[Mathf.Min(used[sub], paints.Length - 1)];
                }

                mesh.RecalculateBounds();
                made.Add((mesh, materials));
            }

            return made;
        }

        /// <summary>A slice of a few meshes: a batch of them made in many slices, as her pieces' are.</summary>
        private const long Thin = 1L << 16;

        /// <summary>A batch stepped till made, as a match steps it a frame at a time, and ended.</summary>
        private static void Stepped(MeshBatch meshes)
        {
            meshes.Begin();
            while (!meshes.Step())
            {
            }

            meshes.End();
        }

        /// <summary>
        /// A builder's stretches made in a batch, against those the simple calls made: worked out
        /// ahead and made at once, and worked out here and made a slice at a time.
        /// </summary>
        private static int AssertChunkedAsSimply(MeshBuilder built, string name, Material[] paints)
        {
            List<(Mesh Mesh, Material[] Materials)> expected = SimplyChunked(built, name, Fittings.Along, Fittings.Deck, paints);
            try
            {
                foreach (string how in new[] { "worked out ahead", "worked out as made, a slice at a time" })
                {
                    List<(Mesh Mesh, Material[] Materials)> made;
                    if (how == "worked out ahead")
                    {
                        built.ChunkAhead(Fittings.Along, Fittings.Deck);
                        made = built.ToChunks(name, Fittings.Along, Fittings.Deck, paints);
                    }
                    else
                    {
                        MeshBatch sliced = new MeshBatch(false, Thin);
                        made = built.ToChunks(name, Fittings.Along, Fittings.Deck, paints, sliced);
                        Stepped(sliced);
                    }

                    try
                    {
                        Assert.That(made.Count, Is.EqualTo(expected.Count), name + ", " + how + ": its stretches");
                        for (int at = 0; at < made.Count; at++)
                        {
                            AssertSame(expected[at].Mesh, made[at].Mesh, expected[at].Mesh.name + ", " + how);
                            Assert.That(made[at].Materials, Is.EqualTo(expected[at].Materials), expected[at].Mesh.name + ", " + how + ": its materials");
                        }
                    }
                    finally
                    {
                        made.ForEach(each => Object.DestroyImmediate(each.Mesh));
                    }
                }

                return expected.Count;
            }
            finally
            {
                expected.ForEach(each => Object.DestroyImmediate(each.Mesh));
            }
        }

        /// <summary>
        /// Her body's stretches (MeshBuilder.ToChunks), worked out ahead as MatchView works them
        /// out on workers (MeshBuilder.ChunkAhead) and made in a batch, are the meshes the simple
        /// calls made of them; and worked out as they are made, the same again.
        /// </summary>
        [TestCase("small_titanic")]
        [TestCase("steamer")]
        public void HerBodysStretchesAreWhatTheSimpleCallsMade(string name)
        {
            ShipLayout layout = Ship(name);
            Bodywork body = Bodywork.Of(layout, DrawnApart.Of(layout, null), false, true, true, Furnished(layout));
            Material[] paints = Paints();
            try
            {
                int stretches = AssertChunkedAsSimply(body.Open, "body", paints)
                    + AssertChunkedAsSimply(body.Indoor, "body indoors", paints)
                    + AssertChunkedAsSimply(body.Unsea, "sea excluder", paints);
                Assert.That(stretches, Is.GreaterThan(50), name + " drawn in stretches");
            }
            finally
            {
                Array.ForEach(paints, paint => Object.DestroyImmediate(paint));
            }
        }

        /// <summary>A stretch of more corners than 16-bit indices are kept for is made with 32-bit ones, as the simple calls made it.</summary>
        [Test]
        public void AStretchOfManyCornersHasWideIndices()
        {
            MeshBuilder built = new MeshBuilder(2);
            for (int at = 0; at < 17000; at++)
            {
                float x = (at % 130) * 0.01f;
                float z = (at / 130) * 0.01f;
                built.Quad(at % 2, new Vector3(x, 1f, z), new Vector3(x + 0.01f, 1f, z), new Vector3(x + 0.01f, 1f, z + 0.01f), new Vector3(x, 1f, z + 0.01f), Vector3.up);
            }

            Material[] paints = Paints();
            try
            {
                List<(Mesh Mesh, Material[] Materials)> made = built.ToChunks("wide", Fittings.Along, Fittings.Deck, paints);
                Assert.That(made.Count, Is.EqualTo(1), "one stretch");
                Assert.That(made[0].Mesh.vertexCount, Is.GreaterThan(MeshBatch.Narrow));
                Assert.That(made[0].Mesh.indexFormat, Is.EqualTo(IndexFormat.UInt32));
                Object.DestroyImmediate(made[0].Mesh);
                Assert.That(AssertChunkedAsSimply(built, "wide", paints), Is.EqualTo(1));
            }
            finally
            {
                Array.ForEach(paints, paint => Object.DestroyImmediate(paint));
            }
        }

        /// <summary>A mesh's numbers read back: its corners' four channels and each submesh's indices.</summary>
        private sealed class Numbers
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector4> Tangents = new List<Vector4>();
            public readonly List<Vector2> Places = new List<Vector2>();
            public readonly List<List<int>> Subs = new List<List<int>>();

            public Numbers(Mesh mesh)
            {
                mesh.GetVertices(Points);
                mesh.GetNormals(Normals);
                mesh.GetTangents(Tangents);
                mesh.GetUVs(0, Places);
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    List<int> corners = new List<int>();
                    mesh.GetIndices(corners, sub);
                    Subs.Add(corners);
                }
            }
        }

        /// <summary>The mesh the simple calls made of a mesh's numbers, as Fittings made each before its meshes were made in a batch (#312).</summary>
        private static Mesh Simply(string name, Numbers numbers)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.indexFormat = numbers.Points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(numbers.Points);
            mesh.SetNormals(numbers.Normals);
            mesh.SetTangents(numbers.Tangents);
            mesh.SetUVs(0, numbers.Places);
            mesh.subMeshCount = numbers.Subs.Count;
            for (int sub = 0; sub < numbers.Subs.Count; sub++)
            {
                mesh.SetTriangles(numbers.Subs[sub], sub);
            }

            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The key a mesh's numbers are shared by (MeshShare.Key, as Fittings works it out of what it gathered), its submeshes' finishes told by their materials.</summary>
        private static MeshShare.Key KeyOf(Numbers numbers, Material[] materials, ModelKit kit)
        {
            MeshShare.Hasher hash = MeshShare.Hasher.Start();
            for (int at = 0; at < numbers.Points.Count; at++)
            {
                hash.Add(numbers.Points[at].x);
                hash.Add(numbers.Points[at].y);
                hash.Add(numbers.Points[at].z);
                hash.Add(numbers.Normals[at].x);
                hash.Add(numbers.Normals[at].y);
                hash.Add(numbers.Normals[at].z);
                hash.Add(numbers.Tangents[at].x);
                hash.Add(numbers.Tangents[at].y);
                hash.Add(numbers.Tangents[at].z);
                hash.Add(numbers.Tangents[at].w);
                hash.Add(numbers.Places[at].x);
                hash.Add(numbers.Places[at].y);
            }

            int indices = 0;
            for (int finish = 0; finish < ModelKit.Finishes; finish++)
            {
                int sub = Array.IndexOf(materials, kit.Materials[finish]);
                List<int> corners = sub >= 0 ? numbers.Subs[sub] : new List<int>();
                hash.Add(finish);
                hash.Add(corners.Count);
                foreach (int corner in corners)
                {
                    hash.Add(corner);
                }

                indices += corners.Count;
            }

            return hash.Done(numbers.Points.Count, indices);
        }

        /// <summary>
        /// Her fittings' meshes, made in a batch a slice at a time as in a match (Fittings.Begin,
        /// MeshBatch.Step) and hung (Fittings.Hang), are the meshes the simple calls made of what
        /// she gathered: each holds what was gathered, to the bit — its numbers hash to the key
        /// the share holds it by (MeshShare), worked out of what was gathered —, laid out as the
        /// simple calls laid out the same numbers: the steamer's, and the barque's rig.
        /// </summary>
        [TestCase("steamer")]
        [TestCase("barque")]
        public void HerFittingsMeshesAreWhatTheSimpleCallsMade(string name)
        {
            ModelKit kit = Kit();
            Assert.That(new HashSet<Material>(kit.Materials).Count, Is.EqualTo(kit.Materials.Length), "a material to each finish, telling a submesh's finish");
            ShipLayout layout = Ship(name);
            BrawlRules rules = MatchRules.Load(Path.Combine(Root, "Data")).Rules!;
            MeshShare share = new MeshShare();
            Fittings fittings = new Fittings(kit, layout, share);
            ShipFittings.Dress(fittings);
            RigFittings.Dress(fittings, rules);
            fittings.KeyAhead();
            GameObject holder = new GameObject("Holder");
            HashSet<Mesh> made = new HashSet<Mesh>();
            try
            {
                MeshBatch meshes = new MeshBatch(false, Thin);
                fittings.Begin(meshes);
                Stepped(meshes);
                fittings.Hang(holder.transform);
                foreach (MeshRenderer drawn in holder.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Mesh mesh = drawn.GetComponent<MeshFilter>().sharedMesh;
                    if (drawn.name.EndsWith(" sea excluder", StringComparison.Ordinal) || !made.Add(mesh))
                    {
                        continue;
                    }

                    Numbers numbers = new Numbers(mesh);
                    Assert.That(share.TryGet(KeyOf(numbers, drawn.sharedMaterials, kit), out Mesh shared, out _) && shared == mesh, Is.True, mesh.name + ": what was gathered");
                    Mesh expected = Simply(mesh.name, numbers);
                    try
                    {
                        AssertSame(expected, mesh, mesh.name);
                    }
                    finally
                    {
                        Object.DestroyImmediate(expected);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(holder);
                foreach (Mesh mesh in made)
                {
                    Object.DestroyImmediate(mesh);
                }
            }

            Assert.That(made.Count, Is.GreaterThan(50), name + "'s fittings drawn");
        }

        /// <summary>
        /// Her fittings dressed side by side, each family on a worker of its own and appended in
        /// turn (ShipFittings.OnAWorker), after what was set down first, as her lamps are hung
        /// first (MatchView), are drawn with meshes made of their families' runs laid one after
        /// another (MeshBatch.Run), not copied into one list: each the very mesh — its corners and
        /// indices byte for byte, its submeshes, bounds and materials — of those she was dressed
        /// with in turn, made a slice at a time: the steamer's and the small Titanic's.
        /// </summary>
        [TestCase("steamer")]
        [TestCase("small_titanic")]
        public void HerFittingsDressedSideBySideAreDrawnAsThoseDressedInTurn(string name)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(name);
            BrawlRules rules = MatchRules.Load(Path.Combine(Root, "Data")).Rules!;
            void Lamps(Fittings into)
            {
                for (int at = 0; at < 5; at++)
                {
                    into.Add(LampFittings.Caged, Matrix4x4.TRS(new Vector3(0f, 3f, at * 4f), Quaternion.identity, Vector3.one), at % 2 == 0);
                }
            }

            Fittings inTurn = new Fittings(kit, layout);
            Lamps(inTurn);
            ShipFittings.Dress(inTurn);
            RigFittings.Dress(inTurn, rules);
            kit.Load();
            Fittings sideBySide = new Fittings(kit, layout);
            Lamps(sideBySide);
            sideBySide.Append(ShipFittings.OnAWorker(kit, layout, rules).GetAwaiter().GetResult().Dressed);
            GameObject one = new GameObject("In turn");
            GameObject two = new GameObject("Side by side");
            HashSet<Mesh> made = new HashSet<Mesh>();
            try
            {
                MeshBatch turned = new MeshBatch(false, Thin);
                inTurn.Begin(turned);
                Stepped(turned);
                inTurn.Hang(one.transform);
                MeshBatch beside = new MeshBatch(false, Thin);
                sideBySide.Begin(beside);
                Stepped(beside);
                sideBySide.Hang(two.transform);
                MeshRenderer[] expected = one.GetComponentsInChildren<MeshRenderer>(true);
                MeshRenderer[] drawn = two.GetComponentsInChildren<MeshRenderer>(true);
                Assert.That(drawn.Length, Is.EqualTo(expected.Length).And.GreaterThan(50), name + "'s fittings drawn");
                for (int at = 0; at < drawn.Length; at++)
                {
                    Mesh mesh = drawn[at].GetComponent<MeshFilter>().sharedMesh;
                    Mesh same = expected[at].GetComponent<MeshFilter>().sharedMesh;
                    made.Add(mesh);
                    made.Add(same);
                    Assert.That(drawn[at].name, Is.EqualTo(expected[at].name), "hung in the same order");
                    Assert.That(drawn[at].sharedMaterials, Is.EqualTo(expected[at].sharedMaterials), drawn[at].name + ": its materials");
                    AssertSame(same, mesh, drawn[at].name);
                }
            }
            finally
            {
                Object.DestroyImmediate(one);
                Object.DestroyImmediate(two);
                foreach (Mesh mesh in made)
                {
                    Object.DestroyImmediate(mesh);
                }
            }
        }

        /// <summary>
        /// A piece's fittings begun while another's batch is still being made, a slice at a time,
        /// and drawn with that batch's meshes (MeshShare), wait on it, and ending theirs ends it:
        /// every renderer of theirs is hung with a mesh whole, and the other's, ended after, are
        /// the same.
        /// </summary>
        [Test]
        public void MeshesSharedWhileTheirBatchIsMadeAreHungWhole()
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship("steamer");
            MeshShare share = new MeshShare();
            Fittings first = new Fittings(kit, layout, share);
            ShipFittings.Dress(first);
            Fittings second = new Fittings(kit, layout, share);
            ShipFittings.Dress(second);
            GameObject one = new GameObject("First");
            GameObject two = new GameObject("Second");
            HashSet<Mesh> made = new HashSet<Mesh>();
            try
            {
                MeshBatch firstMeshes = new MeshBatch(false, Thin);
                first.Begin(firstMeshes);
                firstMeshes.Begin();
                firstMeshes.Step();
                MeshBatch secondMeshes = new MeshBatch();
                second.Begin(secondMeshes);
                Assert.That(firstMeshes.Count, Is.GreaterThan(50), "the first's made");
                Assert.That(firstMeshes.Made, Is.False, "the first's still being made");
                Assert.That(secondMeshes.Count, Is.Zero, "the second's all shared");
                secondMeshes.Begin();
                Assert.That(secondMeshes.Step(), Is.False, "the second's waiting on the first's");
                secondMeshes.End();
                Assert.That(firstMeshes.Made, Is.True, "the first's ended with the second's");
                second.Hang(two.transform);
                foreach (MeshFilter drawn in two.GetComponentsInChildren<MeshFilter>(true))
                {
                    Assert.That(MeshBatch.Making(drawn.sharedMesh), Is.Null, drawn.name + ": its batch ended");
                    Assert.That(drawn.sharedMesh.vertexCount, Is.GreaterThan(0), drawn.name + ": hung whole");
                    Assert.That(drawn.sharedMesh.bounds.size, Is.Not.EqualTo(Vector3.zero), drawn.name + ": its bounds");
                    made.Add(drawn.sharedMesh);
                }

                firstMeshes.End();
                first.Hang(one.transform);
                HashSet<Mesh> firsts = new HashSet<Mesh>();
                foreach (MeshFilter drawn in one.GetComponentsInChildren<MeshFilter>(true))
                {
                    firsts.Add(drawn.sharedMesh);
                }

                Assert.That(firsts.SetEquals(made), Is.True, "the same meshes");
            }
            finally
            {
                Object.DestroyImmediate(one);
                Object.DestroyImmediate(two);
                foreach (Mesh mesh in made)
                {
                    Object.DestroyImmediate(mesh);
                }
            }
        }

        /// <summary>
        /// A batch made for a match puts each mesh on the card as its slice is made, its copy in
        /// memory let go (Mesh.UploadMeshData), with the bounds, submeshes and counts of the
        /// same mesh made and kept.
        /// </summary>
        [Test]
        public void MeshesMadeForAMatchAreOnTheCard()
        {
            MeshBuilder built = new MeshBuilder(2);
            for (int at = 0; at < 400; at++)
            {
                float x = (at % 20) * 0.1f;
                float z = (at / 20) * 1.5f;
                built.Quad(at % 2, new Vector3(x, 1f, z), new Vector3(x + 0.1f, 1f, z), new Vector3(x + 0.1f, 1.1f, z + 0.1f), new Vector3(x, 1.1f, z + 0.1f), Vector3.up);
            }

            Material[] paints = Paints();
            List<(Mesh Mesh, Material[] Materials)> kept = new List<(Mesh Mesh, Material[] Materials)>();
            List<(Mesh Mesh, Material[] Materials)> onCard = new List<(Mesh Mesh, Material[] Materials)>();
            try
            {
                kept = built.ToChunks("chunk", Fittings.Along, Fittings.Deck, paints);
                MeshBatch meshes = new MeshBatch(true, 1L << 10);
                onCard = built.ToChunks("chunk", Fittings.Along, Fittings.Deck, paints, meshes);
                Stepped(meshes);
                Assert.That(onCard.Count, Is.EqualTo(kept.Count).And.GreaterThan(2), "her stretches, a slice each");
                for (int at = 0; at < kept.Count; at++)
                {
                    Mesh mesh = onCard[at].Mesh;
                    Mesh same = kept[at].Mesh;
                    Assert.That(same.isReadable, Is.True, same.name + " kept");
                    Assert.That(mesh.isReadable, Is.False, mesh.name + " on the card");
                    Assert.That(mesh.vertexCount, Is.EqualTo(same.vertexCount), mesh.name + ": its corners");
                    Assert.That(mesh.indexFormat, Is.EqualTo(same.indexFormat), mesh.name + ": its indices' format");
                    Assert.That(mesh.subMeshCount, Is.EqualTo(same.subMeshCount), mesh.name + ": its submeshes");
                    for (int sub = 0; sub < same.subMeshCount; sub++)
                    {
                        Assert.That(Told(mesh.GetSubMesh(sub)), Is.EqualTo(Told(same.GetSubMesh(sub))), mesh.name + ": submesh " + sub);
                    }

                    Assert.That(Told(mesh.bounds), Is.EqualTo(Told(same.bounds)), mesh.name + ": its bounds");
                }
            }
            finally
            {
                kept.ForEach(each => Object.DestroyImmediate(each.Mesh));
                onCard.ForEach(each => Object.DestroyImmediate(each.Mesh));
                Array.ForEach(paints, paint => Object.DestroyImmediate(paint));
            }
        }
    }
}
