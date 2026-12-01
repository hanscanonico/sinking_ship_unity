using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her portholes and her deckhouse windows, where her structure has one and nowhere else:
    /// each opening of the kind is a rectangle of her data on a wall or on her side, and it
    /// is dressed there — a porthole to the sea with a brass rim and a rigol on her shell and
    /// the hinged brass port with its deadlight on the inside of her side; a window with a
    /// brass frame on both faces of its wall. They are fittings on a surface: no hole is cut,
    /// the pane is dark glass from outside her and the day from inside her where the open air is
    /// on its other face (Finish.Daylight: the sky, or the sea under its face), and one with no
    /// wall or shell behind it, or with a door's leaf
    /// lying open over it, is not drawn. The sizes are the models' (tools/models/ports.py).
    /// Over every fitting of a pane the sinking can break (BrokenGlass.Breaks), at its place,
    /// its broken look is set down apart under the opening's name, for BrokenGlass to show.
    /// </summary>
    public static class PortFittings
    {
        public const string Outer = "porthole_outer";
        public const string Inner = "porthole_inner";
        public const string Window = "window_frame";

        /// <summary>Each fitting's pane broken: set over it at its place (tools/models/ports.py).</summary>
        public const string OuterBroken = "porthole_outer_broken";
        public const string InnerBroken = "porthole_inner_broken";
        public const string WindowBroken = "window_broken";

        /// <summary>The glass the porthole models have, and the window the frame was made for.</summary>
        public const float Glass = 0.32f;
        public const float Wide = 0.55f;
        public const float High = 0.60f;

        /// <summary>How far off its surface a fitting's back stands, so the two are never one face.</summary>
        public const float Proud = 0.003f;

        /// <summary>How far from an opening's plane the wall it is in may stand, and how thick it may be.</summary>
        public const double Reach = 0.26;
        public const double WallThick = 0.3;

        private const double Step = 0.05;

        public static void Dress(Fittings fittings)
        {
            ShipLayout layout = fittings.Layout;
            ShipStructure? structure = layout.Structure;
            if (structure == null || !fittings.Kit.Has(Outer) || !fittings.Kit.Has(Window))
            {
                return;
            }

            HullShape? shell = structure.Sections.Count > 1 ? HullShape.Of(layout) : null;
            CellMap cells = new CellMap(structure);
            foreach (ShipOpening opening in structure.Openings)
            {
                bool porthole = opening.Kind == ShipOpening.OpeningKind.Porthole;
                if (!porthole && opening.Kind != ShipOpening.OpeningKind.Window)
                {
                    continue;
                }

                int axis = opening.Facing();
                if (axis != 0 && axis != 2)
                {
                    continue;
                }

                bool alongX = axis == 2;
                foreach (ShipOpening port in porthole ? Ports(opening) : new List<ShipOpening> { opening })
                {
                    ShipBlocker? wall = Wall(layout, port, alongX);
                    if (porthole && alongX && shell != null && port.Joins.Contains(ShipOpening.Sea))
                    {
                        OnHerSide(fittings, shell, cells, port, wall);
                    }
                    else if (wall != null)
                    {
                        OnAWall(fittings, cells, port, wall, alongX, porthole);
                    }
                }
            }
        }

        /// <summary>
        /// The ports a porthole opening stands for, each an opening of its own: a ship's data
        /// may make one opening of a row of them, its area a whole number of ports, and the
        /// row is so many ports Glass across spread evenly along it — the Godot game's
        /// ShipFittings.glass_of —, and a lone port in an opening longer than it is one port
        /// at its middle, never a port as long as the opening.
        /// </summary>
        public static List<ShipOpening> Ports(ShipOpening opening)
        {
            List<ShipOpening> ports = new List<ShipOpening>();
            int across = opening.Facing();
            if (across != 0 && across != 2)
            {
                ports.Add(opening);
                return ports;
            }

            int along = 2 - across;
            double port = Math.PI * Glass * Glass * 0.25;
            int count = Math.Max(1, (int)Math.Round(opening.FlowArea() / port));
            double length = opening.Size[along];
            double wide = Math.Min(opening.Size.Y, length / count);
            for (int index = 0; index < count; index++)
            {
                ShipOpening one = opening.Copy();
                double at = opening.Centre[along] + (length * (((index + 0.5) / count) - 0.5));
                one.Centre = along == 0 ? new Vec3(at, opening.Centre.Y, opening.Centre.Z) : new Vec3(opening.Centre.X, opening.Centre.Y, at);
                one.Size = along == 0 ? new Vec3(wide, opening.Size.Y, 0.0) : new Vec3(0.0, opening.Size.Y, wide);
                one.Area = 0.0;
                ports.Add(one);
            }

            return ports;
        }

        /// <summary>A porthole through her side: its rim on her shell, turned as her plating lies there, and the port inside.</summary>
        private static void OnHerSide(Fittings fittings, HullShape shell, CellMap cells, ShipOpening opening, ShipBlocker? wall)
        {
            Vec3 centre = opening.Centre;
            int side = centre.Z >= 0.0 ? 1 : -1;
            double breadth = shell.Breadth(centre.X, centre.Y, side);
            if (double.IsNaN(breadth))
            {
                return;
            }

            // The way her plating looks there, from how her breadth changes along her and up her.
            double along = Slope(shell.Breadth(centre.X + Step, centre.Y, side), shell.Breadth(centre.X - Step, centre.Y, side), breadth);
            double upward = Slope(shell.Breadth(centre.X, centre.Y + Step, side), shell.Breadth(centre.X, centre.Y - Step, side), breadth);
            Vector3 outward = Axes.Point(new Vec3(-along, -upward, side)).normalized;
            Vector3 up = (Vector3.up - (outward * Vector3.Dot(outward, Vector3.up))).normalized;
            Vector3 across = Vector3.Cross(outward, up);
            Vector3 onShell = Axes.Point(centre.X, centre.Y, side * breadth);
            float scale = (float)Math.Max(opening.Size.X, opening.Size.Y) / Glass;
            Vector3 sized = Vector3.one * scale;
            Matrix4x4 outer = Fittings.Stand(onShell + (outward * Proud), across, outward, up, sized);
            fittings.Add(Outer, outer, false);
            Broken(fittings, opening, OuterBroken, outer, false);

            // Inside: on the wall that lines her side there, where it stands clear of her plating; else on her plating's own inside.
            double lined = wall == null
                ? double.PositiveInfinity
                : Math.Min(Math.Abs(wall.Area.Position.Y), Math.Abs(wall.Area.End.Y));
            Vector3 inward = -outward;
            Vector3 within = onShell;
            if (lined < breadth - ShipDrawing.ShellInset)
            {
                inward = Axes.Point(0.0, 0.0, -side);
                up = Vector3.up;
                within = Axes.Point(centre.X, centre.Y, side * lined);
            }
            else if (wall != null)
            {
                within = onShell + (inward * ShipDrawing.ShellInset);
            }

            if (fittings.Kit.Has(Inner) && fittings.Inside(within + (inward * 0.1f)))
            {
                Matrix4x4 inner = Fittings.Stand(within + (inward * Proud), Vector3.Cross(inward, up), inward, up, sized);
                fittings.Add(Inner, inner, true, glazed: Finish.Daylight);
                fittings.Daylit.Add(new WindowDaylight.Pane(within + (inward * Proud), inward, Glass * scale, Glass * scale));
                Broken(fittings, opening, InnerBroken, inner, true);
                Lit(fittings, cells, Outer, outer, outward, Axes.ToSim(within + (inward * 0.1f)));
            }
        }

        /// <summary>A window, or a porthole, in a wall: on each face of it that no door's leaf lies over.</summary>
        private static void OnAWall(Fittings fittings, CellMap cells, ShipOpening opening, ShipBlocker wall, bool alongX, bool porthole)
        {
            Vec3 centre = opening.Centre;
            float wide = (float)(alongX ? opening.Size.X : opening.Size.Z);
            float high = (float)opening.Size.Y;
            bool[] indoors = new bool[2];
            for (int which = 0; which < 2; which++)
            {
                indoors[which] = fittings.Inside(Axes.Point(Face(opening, wall, alongX, which, 0.2)));
            }

            for (int which = 0; which < 2; which++)
            {
                double away = which == 0 ? -1.0 : 1.0;
                Vec3 on = Face(opening, wall, alongX, which, 0.0);
                Vec3 looks = alongX ? new Vec3(0.0, 0.0, away) : new Vec3(away, 0.0, 0.0);
                Vec3 before = on + (looks * 0.06);
                if (Behind(fittings, before))
                {
                    continue;
                }

                Vector3 outward = Axes.Point(looks);
                Vector3 at = Axes.Point(on) + (outward * Proud);
                Vector3 across = Vector3.Cross(outward, Vector3.up);
                bool inside = indoors[which];

                // Seen from inside her with the open air on the wall's other face, the pane shows the day.
                Finish? glazed = inside && !indoors[1 - which] ? Finish.Daylight : (Finish?)null;
                // Seen from the open air with a room inside her on the wall's other face, it glows as that room is lit.
                bool lamplit = !inside && indoors[1 - which];
                Vec3 room = Face(opening, wall, alongX, 1 - which, 0.2);
                if (glazed != null)
                {
                    float glass = porthole ? Mathf.Max(wide, high) : 0f;
                    fittings.Daylit.Add(new WindowDaylight.Pane(at, outward, porthole ? glass : wide, porthole ? glass : high));
                }

                if (!porthole)
                {
                    Matrix4x4 frame = Fittings.Stand(at, across, outward, Vector3.up, new Vector3(wide / Wide, 1f, high / High));
                    fittings.Add(Window, frame, inside, glazed: glazed);
                    Broken(fittings, opening, WindowBroken, frame, inside);
                    if (lamplit)
                    {
                        Lit(fittings, cells, Window, frame, outward, room);
                    }

                    continue;
                }

                string part = inside && fittings.Kit.Has(Inner) ? Inner : Outer;
                Matrix4x4 place = Fittings.Stand(at, across, outward, Vector3.up, Vector3.one * (Mathf.Max(wide, high) / Glass));
                fittings.Add(part, place, inside, glazed: glazed);
                Broken(fittings, opening, part == Inner ? InnerBroken : OuterBroken, place, inside);
                if (lamplit)
                {
                    Lit(fittings, cells, part, place, outward, room);
                }
            }
        }

        /// <summary>The middle of an opening on one face of its wall (0 the lower, 1 the upper), or so far off that face out of the wall.</summary>
        private static Vec3 Face(ShipOpening opening, ShipBlocker wall, bool alongX, int which, double off)
        {
            Vec3 centre = opening.Centre;
            double face = alongX
                ? (which == 0 ? wall.Area.Position.Y : wall.Area.End.Y)
                : (which == 0 ? wall.Area.Position.X : wall.Area.End.X);
            face += which == 0 ? -off : off;
            return alongX ? new Vec3(centre.X, centre.Y, face) : new Vec3(face, centre.Y, centre.Z);
        }

        /// <summary>A fitting's pane broken, set down apart under its opening's name where the sinking can break it.</summary>
        private static void Broken(Fittings fittings, ShipOpening opening, string part, Matrix4x4 place, bool inside)
        {
            if (BrokenGlass.Breaks(opening) && fittings.Kit.Has(part))
            {
                fittings.Apart(opening.Name).Add(part, place, inside);
            }
        }

        /// <summary>
        /// A pane seen from the open air with a room of hers behind it, at a ship point in that
        /// room: its pane alone again, a hair proud of the dark one, glowing (Finish.Lamplit),
        /// set down apart with the rest of that room's cell's (LitPanes.Key) for LitPanes to
        /// light as the cell is lit.
        /// </summary>
        private static void Lit(Fittings fittings, CellMap cells, string part, Matrix4x4 place, Vector3 outward, Vec3 room)
        {
            int cell = cells.CellAt(room);
            if (cell == CellMap.None)
            {
                return;
            }

            Matrix4x4 proud = Matrix4x4.Translate(outward.normalized * LitPanes.Proud) * place;
            fittings.Apart(LitPanes.Key(cell)).Add(part, proud, false, glazed: Finish.Lamplit, only: Finish.Dark);
        }

        /// <summary>Whether a point just off a wall is where a door's leaf lies open against it.</summary>
        private static bool Behind(Fittings fittings, Vec3 point)
        {
            for (int index = 0; index < fittings.Leaves.Count; index++)
            {
                double sill = fittings.LeavesAt[index];
                if (point.Y > sill && point.Y < sill + DoorFittings.Tallest && fittings.Leaves[index].Grow(0.2).HasPoint(new Vec2(point.X, point.Z)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The wall an opening is in: a box no thicker than a wall, within reach of the
        /// opening's plane, that stands behind the whole of its rectangle.
        /// </summary>
        private static ShipBlocker? Wall(ShipLayout layout, ShipOpening opening, bool alongX)
        {
            Vec3 centre = opening.Centre;
            double half = (alongX ? opening.Size.X : opening.Size.Z) * 0.5;
            double middle = alongX ? centre.X : centre.Z;
            double plane = alongX ? centre.Z : centre.X;
            ShipBlocker? nearest = null;
            double off = double.PositiveInfinity;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape != ShipBlocker.BlockerShape.Box
                    || blocker.Bottom > centre.Y - (opening.Size.Y * 0.5)
                    || blocker.Top < centre.Y + (opening.Size.Y * 0.5))
                {
                    continue;
                }

                Rect2 area = blocker.Area;
                double thick = alongX ? area.Size.Y : area.Size.X;
                double from = alongX ? area.Position.X : area.Position.Y;
                double to = alongX ? area.End.X : area.End.Y;
                double low = alongX ? area.Position.Y : area.Position.X;
                double high = alongX ? area.End.Y : area.End.X;
                double away = Math.Max(Math.Max(low - plane, plane - high), 0.0);
                if (thick > WallThick || from > middle - half || to < middle + half || away > Reach || away >= off)
                {
                    continue;
                }

                nearest = blocker;
                off = away;
            }

            return nearest;
        }

        private static double Slope(double ahead, double behind, double here)
        {
            if (double.IsNaN(ahead))
            {
                ahead = here;
            }

            if (double.IsNaN(behind))
            {
                behind = here;
            }

            return (ahead - behind) / (2.0 * Step);
        }
    }
}
