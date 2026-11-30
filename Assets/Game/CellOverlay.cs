using System.Collections.Generic;
using System.Globalization;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The ship's cells over the observer's view (--observer-cells, the Godot game's
    /// CellOverlay): every cell of her structure drawn from the data as a box and its name — a
    /// tool, never a player's view (D14). A cell people walk in has solid edges and a tint in its
    /// kind's colour; a void nobody walks in, grey dashed edges and none. Each is drawn a little
    /// inside its box, so no edge lies along a deck or a wall. Its water fills its box to the
    /// level the pose has, sea-blue, level with the world however she leans, its surface a
    /// brighter sheet; its depth at its deepest stands under its name, "full" when it is; a cell
    /// whose air is trapped is filled pale over its water, its pocket's pressure — metres of sea
    /// over the atmosphere's — under its depth.
    ///
    /// Where the Godot game draws meshes with depth testing off, this draws on a layer of the
    /// HUD: each box is worked out in the world from her node as drawn (CellShapes), cut at the
    /// camera's near plane and projected, so it lies over everything as the Godot game's does
    /// with no shader of its own; the names are the HUD's labels, in its type.
    /// </summary>
    public sealed class CellOverlay
    {
        /// <summary>Per FloodCell.CellKind, the colour of a cell people walk in; Void's is a void's.</summary>
        public static readonly Color[] KindColours =
        {
            new Color(0.38f, 0.72f, 1.0f),
            new Color(1.0f, 0.62f, 0.2f),
            new Color(0.5f, 0.92f, 0.42f),
            new Color(0.95f, 0.82f, 0.3f),
            new Color(0.72f, 0.74f, 0.78f),
            new Color(0.62f, 0.48f, 0.36f),
            new Color(0.4f, 0.9f, 0.9f),
        };

        /// <summary>How far inside its box a cell is drawn, a void's dashes and the gaps between them, in metres.</summary>
        public const float Inset = 0.08f;
        public const float Dash = 0.4f;
        public const float Gap = 0.25f;

        /// <summary>An edge's width in panel pixels; how much a walk-in cell's tint shows, and a void's edges against a walk-in's.</summary>
        public const float EdgeWidth = 2f;
        public const float Tint = 0.1f;
        public const float VoidAlpha = 0.75f;

        private static readonly Color Water = new Color(0.12f, 0.42f, 0.85f, 0.3f);
        private static readonly Color Surface = new Color(0.55f, 0.82f, 1.0f, 0.5f);
        private static readonly Color Air = new Color(0.92f, 0.96f, 1.0f, 0.22f);
        private static readonly Color Ink = new Color(0.04f, 0.06f, 0.09f);

        private readonly VisualElement _layer;
        private readonly ShipStructure _structure;
        private readonly Vec3[] _spots;
        private readonly Label[] _names;
        private readonly string[] _words;
        private readonly double _atmosphere;
        private readonly Vector3[][] _boxes;
        private Camera? _camera;
        private ShipPose? _pose;
        private bool _shown;

        /// <summary>The overlay of a structure's cells on a layer laid over the whole of a HUD, under the rest of it, hidden until shown.</summary>
        public CellOverlay(VisualElement hud, ShipStructure structure, SeaPhysics sea)
        {
            _structure = structure;
            _layer = new VisualElement { name = "cells", pickingMode = PickingMode.Ignore };
            _layer.style.position = Position.Absolute;
            _layer.style.left = 0;
            _layer.style.top = 0;
            _layer.style.right = 0;
            _layer.style.bottom = 0;
            _layer.generateVisualContent += Draw;
            hud.Insert(0, _layer);
            _atmosphere = sea.AirPressure / (sea.SeaDensity * sea.Gravity);
            _spots = CellShapes.NameSpots(structure.Cells);
            int count = structure.Cells.Count;
            _names = new Label[count];
            _words = new string[count];
            _boxes = new Vector3[count][];
            for (int index = 0; index < count; index++)
            {
                FloodCell cell = structure.Cells[index];
                bool walked = cell.Kind != FloodCell.CellKind.Void;
                Color colour = KindColours[(int)cell.Kind];
                string[] words = cell.Name.Split('_');
                _words[index] = words.Length > 1 ? words[0] + "\n" + string.Join(" ", words, 1, words.Length - 1) : words[0];
                Label name = new Label(_words[index]) { pickingMode = PickingMode.Ignore };
                name.style.position = Position.Absolute;
                name.style.fontSize = walked ? 15 : 12;
                name.style.unityTextAlign = TextAnchor.MiddleCenter;
                name.style.color = walked ? Color.Lerp(colour, Color.white, 0.55f) : new Color(colour.r, colour.g, colour.b, VoidAlpha);
                name.style.unityTextOutlineColor = Ink;
                name.style.unityTextOutlineWidth = 0.25f;
                name.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
                _layer.Add(name);
                _names[index] = name;
            }

            Show(false, null, null, null);
        }

        /// <summary>Shows the cells — or hides them — through a camera, on her node as drawn, their water as a pose has it.</summary>
        public void Show(bool shown, Camera? camera, Transform? ship, ShipPose? pose)
        {
            _shown = shown && camera != null && ship != null && pose != null;
            _layer.style.display = _shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_shown)
            {
                return;
            }

            _camera = camera;
            _pose = pose;
            for (int index = 0; index < _structure.Cells.Count; index++)
            {
                FloodCell cell = _structure.Cells[index];
                Vector3 low = Axes.Point(cell.Low);
                Vector3 high = Axes.Point(cell.High);
                Vector3 inset = new Vector3(Inset, Inset, Inset);
                Vector3[] corners = CellShapes.Corners(Vector3.Min(low, high) + inset, Vector3.Max(low, high) - inset);
                for (int corner = 0; corner < corners.Length; corner++)
                {
                    corners[corner] = ship!.TransformPoint(corners[corner]);
                }

                _boxes[index] = corners;
                Label name = _names[index];
                Vector2? at = Project(ship!.TransformPoint(Axes.Point(_spots[index])));
                name.style.display = at == null ? DisplayStyle.None : DisplayStyle.Flex;
                if (at == null)
                {
                    continue;
                }

                string text = _words[index] + Depth(index, ship, pose!);
                if (name.text != text)
                {
                    name.text = text;
                }

                name.style.left = at.Value.x;
                name.style.top = at.Value.y;
            }

            _layer.MarkDirtyRepaint();
        }

        /// <summary>What stands under a cell's name: its water's depth at its deepest — "full" when it is —, and its pocket's pressure over the atmosphere's.</summary>
        private string Depth(int index, Transform ship, ShipPose pose)
        {
            FloodCell cell = _structure.Cells[index];
            double level = index < pose.Levels.Length ? pose.Levels[index] : double.NegativeInfinity;
            Vector2 whole = CellShapes.Reach(WorldCorners(cell, ship));
            Vector2 reach = CellShapes.Reach(_boxes[index]);
            string depth = "";
            if (level >= whole.y - CellMap.Dry)
            {
                depth = "\nfull";
            }
            else if (level > whole.x + CellMap.Dry)
            {
                depth = "\n" + (level - whole.x).ToString("F2", CultureInfo.InvariantCulture) + " m";
            }

            double pocket = index < pose.Pockets.Length ? pose.Pockets[index] : 0.0;
            if (pocket > 0.0 && level < reach.y)
            {
                double over = pocket - _atmosphere;
                depth += "\npocket " + (over >= 0.0 ? "+" : "") + over.ToString("F2", CultureInfo.InvariantCulture) + " m";
            }

            return depth;
        }

        private static Vector3[] WorldCorners(FloodCell cell, Transform ship)
        {
            Vector3 low = Axes.Point(cell.Low);
            Vector3 high = Axes.Point(cell.High);
            Vector3[] corners = CellShapes.Corners(Vector3.Min(low, high), Vector3.Max(low, high));
            for (int corner = 0; corner < corners.Length; corner++)
            {
                corners[corner] = ship.TransformPoint(corners[corner]);
            }

            return corners;
        }

        private void Draw(MeshGenerationContext context)
        {
            if (!_shown || _camera == null || _pose == null)
            {
                return;
            }

            Painter2D paint = context.painter2D;
            for (int index = 0; index < _boxes.Length; index++)
            {
                FloodCell cell = _structure.Cells[index];
                Vector3[] box = _boxes[index];
                Color colour = KindColours[(int)cell.Kind];
                bool walked = cell.Kind != FloodCell.CellKind.Void;
                if (walked)
                {
                    for (int face = 0; face < CellShapes.Faces.Length; face++)
                    {
                        Fill(paint, CellShapes.Face(box, face), new Color(colour.r, colour.g, colour.b, Tint));
                    }
                }

                float level = index < _pose.Levels.Length ? (float)_pose.Levels[index] : float.NegativeInfinity;
                Vector2 reach = CellShapes.Reach(box);
                if (level > reach.x)
                {
                    for (int face = 0; face < CellShapes.Faces.Length; face++)
                    {
                        Fill(paint, CellShapes.Under(CellShapes.Face(box, face), level), Water);
                    }

                    if (level < reach.y)
                    {
                        Fill(paint, CellShapes.Sheet(box, level), Surface);
                    }
                }

                double pocket = index < _pose.Pockets.Length ? _pose.Pockets[index] : 0.0;
                if (pocket > 0.0 && level < reach.y)
                {
                    float above = Mathf.Max(level, reach.x);
                    for (int face = 0; face < CellShapes.Faces.Length; face++)
                    {
                        Fill(paint, CellShapes.Over(CellShapes.Face(box, face), above), Air);
                    }
                }

                paint.lineWidth = EdgeWidth;
                paint.strokeColor = walked ? colour : new Color(colour.r, colour.g, colour.b, VoidAlpha);
                foreach (int[] edge in CellShapes.Edges)
                {
                    Vector3 from = box[edge[0]];
                    Vector3 to = box[edge[1]];
                    if (walked)
                    {
                        Line(paint, from, to);
                        continue;
                    }

                    foreach (Vector2 dash in CellShapes.Dashes(Vector3.Distance(from, to), Dash, Gap))
                    {
                        Line(paint, Vector3.Lerp(from, to, dash.x), Vector3.Lerp(from, to, dash.y));
                    }
                }
            }
        }

        /// <summary>A world polygon filled on the layer, what of it lies behind the near plane cut away.</summary>
        private void Fill(Painter2D paint, List<Vector3> polygon, Color colour)
        {
            if (polygon.Count < 3)
            {
                return;
            }

            List<Vector2> drawn = OnLayer(polygon);
            if (drawn.Count < 3)
            {
                return;
            }

            paint.fillColor = colour;
            paint.BeginPath();
            paint.MoveTo(drawn[0]);
            for (int index = 1; index < drawn.Count; index++)
            {
                paint.LineTo(drawn[index]);
            }

            paint.ClosePath();
            paint.Fill();
        }

        /// <summary>A world segment stroked on the layer, cut at the near plane.</summary>
        private void Line(Painter2D paint, Vector3 from, Vector3 to)
        {
            List<Vector2> drawn = OnLayer(new List<Vector3> { from, to });
            if (drawn.Count < 2)
            {
                return;
            }

            paint.BeginPath();
            paint.MoveTo(drawn[0]);
            paint.LineTo(drawn[1]);
            paint.Stroke();
        }

        /// <summary>World points in the camera's space, cut at its near plane, projected onto the layer.</summary>
        private List<Vector2> OnLayer(List<Vector3> world)
        {
            Matrix4x4 view = _camera!.worldToCameraMatrix;
            List<Vector3> seen = new List<Vector3>(world.Count);
            foreach (Vector3 point in world)
            {
                seen.Add(view.MultiplyPoint3x4(point));
            }

            float near = _camera.nearClipPlane;
            List<Vector3> kept = world.Count == 2 ? CutSegment(seen, near) : CellShapes.Clip(seen, point => -point.z - near);
            List<Vector2> drawn = new List<Vector2>(kept.Count);
            foreach (Vector3 point in kept)
            {
                drawn.Add(OnLayer(_camera.projectionMatrix.MultiplyPoint(point)));
            }

            return drawn;
        }

        /// <summary>A segment in the camera's space cut at its near plane; empty when all of it is behind.</summary>
        private static List<Vector3> CutSegment(List<Vector3> seen, float near)
        {
            float a = -seen[0].z - near;
            float b = -seen[1].z - near;
            if (a < 0f && b < 0f)
            {
                return new List<Vector3>();
            }

            if (a >= 0f && b >= 0f)
            {
                return seen;
            }

            Vector3 cut = Vector3.Lerp(seen[0], seen[1], a / (a - b));
            return a >= 0f ? new List<Vector3> { seen[0], cut } : new List<Vector3> { cut, seen[1] };
        }

        /// <summary>A world point on the layer, or none behind the camera.</summary>
        private Vector2? Project(Vector3 world)
        {
            Vector3 seen = _camera!.worldToCameraMatrix.MultiplyPoint3x4(world);
            if (-seen.z < _camera.nearClipPlane)
            {
                return null;
            }

            return OnLayer(_camera.projectionMatrix.MultiplyPoint(seen));
        }

        /// <summary>A point of the camera's clip space on the layer, in its pixels from its top left.</summary>
        private Vector2 OnLayer(Vector3 clip)
        {
            Rect area = _layer.layout;
            return new Vector2((clip.x + 1f) * 0.5f * area.width, (1f - clip.y) * 0.5f * area.height);
        }
    }
}
