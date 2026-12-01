using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her loose props drawn as the models of tools/models/props.py — a crate of cargo, a
    /// saloon's dining table and its chairs —, each where two snapshots' entries have it, as
    /// the Godot game's PropArt and PropPlacing draw them: standing on its underside, its
    /// box's size, facing as her data says (ShipProp.FacingDeg) and turning DriftTurn for
    /// every metre it has been pushed or carried from where it stood, one way or the other by
    /// its index, so a saloon's chairs slid about the floor lie every which way. A prop of a
    /// kind no model has is ShipDrawing's box. The meshes of a run of props are gathered into
    /// one, a submesh to each finish, and made again only when one of them moves. Drawn only:
    /// the match reads none of it (D5, D6).
    /// </summary>
    public static class PropModels
    {
        public const string Crate = "cargo_crate";
        public const string Table = "dining_table";
        public const string Chair = "dining_chair";

        /// <summary>How far a piece turns for every metre it stands from where it stood, in radians (PropPlacing.DRIFT_TURN).</summary>
        public const double DriftTurn = 0.3;

        /// <summary>The part a prop of a kind is drawn as, or null for none.</summary>
        public static string? PartOf(string kind)
        {
            switch (kind)
            {
                case "cargo":
                    return Crate;
                case "dining_table":
                    return Table;
                case "dining_chair":
                    return Chair;
                default:
                    return null;
            }
        }

        /// <summary>Whether a prop is drawn as a model of the kit.</summary>
        public static bool Modelled(ModelKit? kit, ShipProp prop)
        {
            string? part = PartOf(prop.Kind);
            return kit != null && part != null && kit.Has(part);
        }

        /// <summary>The way a prop faces standing at a point, in her plan, as a turn from her +x toward her +z in radians.</summary>
        public static double Yaw(ShipProp prop, Vec3 pos, int index)
        {
            double moved = new Vec2(pos.X - prop.Pos.X, pos.Z - prop.Pos.Z).Length();
            double turn = moved * DriftTurn * (index % 2 == 0 ? 1.0 : -1.0);
            return (prop.FacingDeg * Math.PI / 180.0) + turn;
        }

        /// <summary>
        /// Where a prop's model is set down standing at a point of her ship space, in Unity's
        /// axes: its pivot at the point, its front the way it faces, scaled from the model's own
        /// box to the prop's (ShipDrawing.CrateSide of its radius either side, its height up).
        /// </summary>
        public static Matrix4x4 Place(ModelKit kit, ShipProp prop, Vec3 pos, int index)
        {
            string part = PartOf(prop.Kind)!;
            Bounds made = Size(kit, part);
            double yaw = Yaw(prop, pos, index);
            Vec2 front = new Vec2(Math.Cos(yaw), Math.Sin(yaw));
            Vec2 across = new Vec2(front.Y, -front.X);
            double side = prop.Radius * ShipDrawing.CrateSide * 2.0;
            Vector3 scale = new Vector3(
                (float)(side / Math.Max(made.size.x, 0.01f)),
                (float)(side / Math.Max(made.size.z, 0.01f)),
                (float)(prop.Height / Math.Max(made.size.y, 0.01f)));
            return Fittings.Stand(Axes.Point(pos), Way(across), Way(front), Vector3.up, scale);
        }

        private static readonly Dictionary<(ModelKit, string), Bounds> Sizes = new Dictionary<(ModelKit, string), Bounds>();

        /// <summary>A part's own box, in its mesh's axes.</summary>
        public static Bounds Size(ModelKit kit, string part)
        {
            if (Sizes.TryGetValue((kit, part), out Bounds known))
            {
                return known;
            }

            Bounds? box = null;
            foreach (ModelKit.Piece piece in kit.Part(part))
            {
                foreach (Vector3 point in piece.Points)
                {
                    if (box == null)
                    {
                        box = new Bounds(point, Vector3.zero);
                    }
                    else
                    {
                        Bounds grown = box.Value;
                        grown.Encapsulate(point);
                        box = grown;
                    }
                }
            }

            Bounds found = box ?? new Bounds(Vector3.zero, Vector3.one);
            Sizes[(kit, part)] = found;
            return found;
        }

        private static Vector3 Way(Vec2 way)
        {
            return Axes.Point(new Vec3(way.X, 0.0, way.Y));
        }

        /// <summary>The models of a run of props gathered into one mesh, a submesh to each finish of the kit.</summary>
        public sealed class Gathered
        {
            private readonly List<Vector3> _points = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector4> _tangents = new List<Vector4>();
            private readonly List<Vector2> _places = new List<Vector2>();
            private readonly List<int>[] _corners = new List<int>[ModelKit.Finishes];

            public Gathered()
            {
                for (int finish = 0; finish < _corners.Length; finish++)
                {
                    _corners[finish] = new List<int>();
                }
            }

            public bool Empty => _points.Count == 0;

            public void Clear()
            {
                _points.Clear();
                _normals.Clear();
                _tangents.Clear();
                _places.Clear();
                foreach (List<int> corners in _corners)
                {
                    corners.Clear();
                }
            }

            /// <summary>A part set down at a place, its paint laid on as the model has it.</summary>
            public void Add(ModelKit kit, string part, Matrix4x4 place)
            {
                Matrix4x4 turned = place.inverse.transpose;
                foreach (ModelKit.Piece piece in kit.Part(part))
                {
                    int first = _points.Count;
                    for (int index = 0; index < piece.Points.Length; index++)
                    {
                        _points.Add(place.MultiplyPoint3x4(piece.Points[index]));
                        _normals.Add(turned.MultiplyVector(piece.Normals[index]).normalized);
                        Vector4 tangent = piece.Tangents[index];
                        Vector3 along = place.MultiplyVector(tangent).normalized;
                        _tangents.Add(new Vector4(along.x, along.y, along.z, tangent.w));
                        _places.Add(piece.Places[index]);
                    }

                    List<int> corners = _corners[(int)piece.Finish];
                    foreach (int corner in piece.Corners)
                    {
                        corners.Add(first + corner);
                    }
                }
            }

            /// <summary>What is gathered, into a mesh, which is emptied first.</summary>
            public void Into(Mesh mesh)
            {
                mesh.Clear();
                mesh.indexFormat = _points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(_points);
                mesh.SetNormals(_normals);
                mesh.SetTangents(_tangents);
                mesh.SetUVs(0, _places);
                mesh.subMeshCount = _corners.Length;
                for (int finish = 0; finish < _corners.Length; finish++)
                {
                    mesh.SetTriangles(_corners[finish], finish, false);
                }

                mesh.RecalculateBounds();
            }
        }
    }
}
