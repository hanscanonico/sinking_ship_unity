using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What a 1912 steel deckhouse shows on its outside, from her data's walls alone (#26): on
    /// each face of a house's wall that looks out onto the open air from a room inside, a dark
    /// steel coaming along its foot, where the wall is riveted to the deck; a teak capping along
    /// its top under the roof's edge; and between them the butt straps the plating is joined by,
    /// midway between its port lights or StrapPitch apart, none across a port light or window her data sets in that face. Drawn by
    /// ShipDrawing in her body's mesh, sorted out of doors by the face it stands on; nothing of
    /// it is read for the match, and a wall her data does not have gets none.
    /// </summary>
    public static class HouseTrim
    {
        /// <summary>The coaming: how high, and how far proud of its wall.</summary>
        public const float CoamingHigh = 0.16f;
        public const float CoamingProud = 0.03f;

        /// <summary>The capping: how deep under the wall's top, and how far proud.</summary>
        public const float CappingDeep = 0.09f;
        public const float CappingProud = 0.045f;

        /// <summary>The butt straps: how far apart, how wide, how far proud; and how far one keeps from a port's middle.</summary>
        public const float StrapPitch = 1.6f;
        public const float StrapWide = 0.08f;
        public const float StrapProud = 0.01f;
        public const float StrapClear = 0.45f;

        /// <summary>How far out of a face the point asked whether it looks onto the open air lies, and the least a face is long to be trimmed.</summary>
        public const float Probe = 0.3f;
        public const float Shortest = 0.6f;

        /// <summary>A trimmed face: the wall it is on, its plane, which way it looks, and its span along it.</summary>
        public readonly struct Face
        {
            public Face(ShipBlocker wall, bool alongX, int side, double plane, double from, double to)
            {
                Wall = wall;
                AlongX = alongX;
                Side = side;
                Plane = plane;
                From = from;
                To = to;
            }

            public ShipBlocker Wall { get; }

            /// <summary>Whether the face runs along her length (x), looking to a side; else across her, looking fore or aft.</summary>
            public bool AlongX { get; }

            /// <summary>+1 or -1: which way out of the wall the face looks along the axis across it.</summary>
            public int Side { get; }

            public double Plane { get; }

            public double From { get; }

            public double To { get; }
        }

        /// <summary>The faces of a wall that are a house's outside: the wall stands on a deck, as high as a room, with a room behind the face and the open air before it.</summary>
        public static List<Face> Faces(ShipBlocker wall, Func<Vector3, bool>? indoors)
        {
            List<Face> faces = new List<Face>();
            if (indoors == null || !RoomWalls.IsWall(wall) || wall.Top - wall.Bottom < ShipDrawing.GearHeight || wall.Bottom < -0.01)
            {
                return faces;
            }

            Rect2 area = wall.Area;
            bool alongX = area.Size.X >= area.Size.Y;
            double from = alongX ? area.Position.X : area.Position.Y;
            double to = alongX ? area.End.X : area.End.Y;
            if (to - from < Shortest)
            {
                return faces;
            }

            double middle = (from + to) * 0.5;
            double height = wall.Bottom + ((wall.Top - wall.Bottom) * 0.5);
            for (int side = -1; side <= 1; side += 2)
            {
                double plane = alongX ? (side < 0 ? area.Position.Y : area.End.Y) : (side < 0 ? area.Position.X : area.End.X);
                double other = alongX ? (side < 0 ? area.End.Y : area.Position.Y) : (side < 0 ? area.End.X : area.Position.X);
                Vector3 before = At(alongX, middle, height, plane + (side * Probe));
                Vector3 behind = At(alongX, middle, height, other - (side * Probe));
                if (!indoors(before) && indoors(behind))
                {
                    faces.Add(new Face(wall, alongX, side, plane, from, to));
                }
            }

            return faces;
        }

        /// <summary>
        /// Where along a face each butt strap stands: on a face with no port light, StrapPitch
        /// apart from half a pitch in; on one with, midway between each two ports and between
        /// its ends and its outermost ports, as a house's plating is laid between its lights.
        /// None within StrapClear of a port's middle, nor within a strap's width of an end.
        /// </summary>
        public static List<double> Straps(Face face, IReadOnlyList<double> ports)
        {
            List<double> tried = new List<double>();
            List<double> lights = new List<double>();
            foreach (double port in ports)
            {
                if (port > face.From && port < face.To)
                {
                    lights.Add(port);
                }
            }

            if (lights.Count == 0)
            {
                for (double at = face.From + (StrapPitch * 0.5); at < face.To - StrapWide; at += StrapPitch)
                {
                    tried.Add(at);
                }
            }
            else
            {
                lights.Sort();
                tried.Add((face.From + lights[0]) * 0.5);
                for (int index = 1; index < lights.Count; index++)
                {
                    tried.Add((lights[index - 1] + lights[index]) * 0.5);
                }

                tried.Add((lights[lights.Count - 1] + face.To) * 0.5);
            }

            List<double> straps = new List<double>();
            foreach (double at in tried)
            {
                bool clear = at > face.From + StrapWide && at < face.To - StrapWide;
                foreach (double port in ports)
                {
                    clear &= Math.Abs(port - at) > StrapClear;
                }

                if (clear)
                {
                    straps.Add(at);
                }
            }

            return straps;
        }

        /// <summary>Where along a face her data sets port lights and windows in it: each one's middle.</summary>
        public static List<double> PortsIn(Face face, ShipStructure? structure)
        {
            return PortsIn(face, new PortLights(structure));
        }

        /// <summary>Where along a face her port lights and windows (PortLights) stand in it: each one's middle, in her structure's order.</summary>
        public static List<double> PortsIn(Face face, PortLights lights)
        {
            List<double> along = new List<double>();
            foreach (Vec3 centre in lights.Across(face.AlongX ? 2 : 0))
            {
                double plane = face.AlongX ? centre.Z : centre.X;
                double at = face.AlongX ? centre.X : centre.Z;
                if (Math.Abs(plane - face.Plane) <= PortFittings.Reach && at >= face.From - StrapClear && at <= face.To + StrapClear
                    && centre.Y > face.Wall.Bottom && centre.Y < face.Wall.Top)
                {
                    along.Add(at);
                }
            }

            return along;
        }

        /// <summary>
        /// The middles of her port lights and windows (PortsIn), in her structure's order: each of
        /// her portholes' ports apart (PortFittings.Ports), each window whole, filed by the axis
        /// across the faces they are set in (ShipOpening.Facing). Worked out once for a piece of
        /// her (ShipDrawing.BodyFrame), never changed after, so read by her body's workers at once:
        /// every face of her houses' walls split each of her portholes afresh, thousands of objects
        /// made for each face, and Mono's collector takes one lock for every object made (#312).
        /// </summary>
        public sealed class PortLights
        {
            private readonly Vec3[] _acrossX;
            private readonly Vec3[] _acrossZ;

            public PortLights(ShipStructure? structure)
            {
                List<Vec3> acrossX = new List<Vec3>();
                List<Vec3> acrossZ = new List<Vec3>();
                foreach (ShipOpening opening in structure?.Openings ?? new List<ShipOpening>())
                {
                    bool porthole = opening.Kind == ShipOpening.OpeningKind.Porthole;
                    if (!porthole && opening.Kind != ShipOpening.OpeningKind.Window)
                    {
                        continue;
                    }

                    // A face asks only of those across its own axis: one looking to a side (2) or fore or aft (0).
                    int across = opening.Facing();
                    if (across != 0 && across != 2)
                    {
                        continue;
                    }

                    List<Vec3> into = across == 0 ? acrossX : acrossZ;
                    foreach (ShipOpening port in porthole ? PortFittings.Ports(opening) : new List<ShipOpening> { opening })
                    {
                        into.Add(port.Centre);
                    }
                }

                _acrossX = acrossX.ToArray();
                _acrossZ = acrossZ.ToArray();
            }

            /// <summary>The middles of those set in faces across an axis (0 her length's, 2 her breadth's), in order.</summary>
            public Vec3[] Across(int axis)
            {
                return axis == 0 ? _acrossX : _acrossZ;
            }
        }

        /// <summary>Draws a wall's trim on each of its faces a house shows the open air.</summary>
        public static void Trim(MeshBuilder mesh, ShipLayout layout, ShipBlocker wall, int coaming, int capping, int plating)
        {
            Trim(mesh, layout, wall, coaming, capping, plating, null);
        }

        /// <summary>Draws a wall's trim (Trim), her port lights and windows given (PortLights), or worked out for it where none are.</summary>
        public static void Trim(MeshBuilder mesh, ShipLayout layout, ShipBlocker wall, int coaming, int capping, int plating, PortLights? lights)
        {
            foreach (Face face in Faces(wall, mesh.Indoors))
            {
                lights ??= new PortLights(layout.Structure);
                float bottom = (float)wall.Bottom;
                float top = (float)wall.Top;
                Strip(mesh, coaming, face, face.From, face.To, bottom, bottom + CoamingHigh, CoamingProud);
                Strip(mesh, capping, face, face.From, face.To, top - CappingDeep, top, CappingProud);
                foreach (double at in Straps(face, PortsIn(face, lights)))
                {
                    Strip(mesh, plating, face, at - (StrapWide * 0.5), at + (StrapWide * 0.5), bottom + CoamingHigh, top - CappingDeep, StrapProud);
                }
            }
        }

        private static void Strip(MeshBuilder mesh, int paint, Face face, double from, double to, float bottom, float top, float proud)
        {
            double inner = face.Plane;
            double outer = face.Plane + (face.Side * proud);
            Vector3 a = At(face.AlongX, from, bottom, Math.Min(inner, outer));
            Vector3 b = At(face.AlongX, to, top, Math.Max(inner, outer));
            mesh.Box(paint, Vector3.Min(a, b), Vector3.Max(a, b));
        }

        /// <summary>A point of her ship space in Unity's axes: so far along a face, so high, at a place across it.</summary>
        private static Vector3 At(bool alongX, double along, double height, double across)
        {
            return alongX ? Axes.Point(along, height, across) : Axes.Point(across, height, along);
        }
    }
}
