using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// The iceberg she strikes, drawn where IcebergPlanner has it at the drawn tick: on the sea,
    /// level, whatever she does — in the frame she lay in as it struck —, and the growlers it
    /// has shed afloat round it, rocking. Nothing for a match without a hit, or without the
    /// models (tools/models/icebergs.py) in the kit. Presentation only: no collider, nothing it
    /// does reaches the sim. The Godot game's Iceberg.
    /// </summary>
    public sealed class Iceberg
    {
        /// <summary>The berg's node, or null for none.</summary>
        public Transform? Node => _node;

        private readonly IcebergPlanner _planner;
        private readonly Transform _node;
        private readonly List<Transform> _growlers = new List<Transform>();

        /// <summary>From the sea's frame to the world's, in the sim's axes: her x and z as she lay when it struck, level, the sea at y = 0.</summary>
        private readonly Transform3D _seaToWorld;

        private Iceberg(IcebergPlanner planner, Transform3D seaToWorld, Transform parent, ModelKit kit)
        {
            _planner = planner;
            _seaToWorld = seaToWorld;
            Material ice = kit.Of(Finish.Ice);
            _node = Draw(parent, "Iceberg", Faces(planner.Shape, planner.Normals, 1.0), ice);
            IReadOnlyList<IcebergPlanner.Growler> growlers = planner.Floating;
            Dictionary<string, IcebergPlanner.Model> models = new Dictionary<string, IcebergPlanner.Model>();
            for (int index = 0; index < growlers.Count; index++)
            {
                IcebergPlanner.Growler growler = growlers[index];
                if (!models.TryGetValue(growler.Model, out IcebergPlanner.Model? model))
                {
                    model = ModelOf(kit, growler.Model);
                    models[growler.Model] = model;
                }

                _growlers.Add(Draw(_node, "Growler " + index, Faces(model.Corners, model.Normals, growler.Size), ice));
            }
        }

        /// <summary>The berg of a schedule's hit on her layout in the match of a seed, under a parent in the world; null when nothing strikes her or the kit has no ice.</summary>
        public static Iceberg? Make(SinkSchedule schedule, ShipLayout layout, long matchSeed, ModelKit? kit, Transform parent)
        {
            if (kit == null || !kit.Has(IcebergPlanner.Bergs[0]) || layout.Structure == null)
            {
                return null;
            }

            IcebergPlanner? planner = IcebergPlanner.ForMatch(schedule, layout, matchSeed, name => ModelOf(kit, name));
            if (planner == null)
            {
                return null;
            }

            Transform3D struck = schedule.PoseAt(schedule.HitTick()).Transform;
            Vec3 bow = new Vec3(struck.Basis.X.X, 0.0, struck.Basis.X.Z).Normalized();
            Vec3 atSea = struck * new Vec3(0.0, layout.Structure.WaterlineY, 0.0);
            Vec3 across = bow.Cross(Vec3.Up);

            // Its columns are her bow, up and her starboard side; the constructor takes rows.
            Basis level = new Basis(new Vec3(bow.X, 0.0, across.X), new Vec3(bow.Y, 1.0, across.Y), new Vec3(bow.Z, 0.0, across.Z));
            return new Iceberg(planner, new Transform3D(level, new Vec3(atSea.X, 0.0, atSea.Z)), parent, kit);
        }

        /// <summary>Stands it where it is at a tick — a fraction between two for a frame drawn between them.</summary>
        public void Show(double tick)
        {
            Transform3D pose = _seaToWorld * _planner.PoseAt(tick);
            _node.SetPositionAndRotation(Axes.Point(pose.Origin), Axes.Rotation(pose.Basis));
            for (int index = 0; index < _growlers.Count; index++)
            {
                _planner.GrowlerAt(index, tick, out Vec3 at, out Basis turn);
                _growlers[index].SetLocalPositionAndRotation(Axes.Point(at), Axes.Rotation(turn));
            }
        }

        /// <summary>
        /// A model of the kit in the berg's own frame, as the sim names its axes: the sea at y = 0
        /// and its spur along +z. The kit's meshes are Blender's (x, z, y) (tools/export_model.py),
        /// and the spur was modelled toward Blender's -Y.
        /// </summary>
        public static IcebergPlanner.Model ModelOf(ModelKit kit, string name)
        {
            List<Vec3> corners = new List<Vec3>();
            List<Vec3> normals = new List<Vec3>();
            foreach (ModelKit.Piece piece in kit.Part(name))
            {
                foreach (int corner in piece.Corners)
                {
                    Vector3 point = piece.Points[corner];
                    Vector3 normal = piece.Normals[corner];
                    corners.Add(new Vec3(point.x, point.y, -point.z));
                    normals.Add(new Vec3(normal.x, normal.y, -normal.z));
                }
            }

            return new IcebergPlanner.Model(corners.ToArray(), normals.ToArray());
        }

        /// <summary>
        /// A mesh of faces, three corners each in the sim's axes, scaled by a size: laid out on
        /// the ice a metre to a unit along the two axes each face lies nearest.
        /// </summary>
        private static Mesh Faces(IReadOnlyList<Vec3> corners, IReadOnlyList<Vec3> normals, double size)
        {
            int count = corners.Count;
            Vector3[] points = new Vector3[count];
            Vector3[] facing = new Vector3[count];
            Vector2[] places = new Vector2[count];
            int[] order = new int[count];
            for (int face = 0; face + 2 < count; face += 3)
            {
                Vec3 a = corners[face] * size;
                Vec3 b = corners[face + 1] * size;
                Vec3 c = corners[face + 2] * size;
                Vec3 across = (b - a).Cross(c - a);
                int axis = System.Math.Abs(across.X) >= System.Math.Abs(across.Y) && System.Math.Abs(across.X) >= System.Math.Abs(across.Z)
                    ? 0
                    : (System.Math.Abs(across.Y) >= System.Math.Abs(across.Z) ? 1 : 2);
                for (int corner = 0; corner < 3; corner++)
                {
                    int index = face + corner;
                    Vec3 point = corners[index] * size;
                    points[index] = Axes.Point(point);
                    facing[index] = Axes.Point(normals[index]).normalized;
                    places[index] = axis == 0 ? new Vector2((float)point.Z, (float)point.Y)
                        : (axis == 1 ? new Vector2((float)point.X, (float)point.Z) : new Vector2((float)point.X, (float)point.Y));
                    order[index] = index;
                }
            }

            Mesh mesh = new Mesh { name = "ice", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = points;
            mesh.normals = facing;
            mesh.uv = places;
            mesh.triangles = order;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform Draw(Transform parent, string named, Mesh mesh, Material material)
        {
            GameObject made = new GameObject(named, typeof(MeshFilter), typeof(MeshRenderer));
            made.transform.SetParent(parent, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterial = material;
            drawn.renderingLayerMask = MatchView.OpenAir;
            return made.transform;
        }
    }
}
