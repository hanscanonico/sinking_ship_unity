using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A ship's meshes, generated from her ShipLayout and nothing else (D6): a plank top on
    /// every platform over a painted underside, treads up every ramp, a box or a cylinder for
    /// every blocker — her walls among them, the gaps between them her doorways —, a ladder
    /// down her side from every boarding ladder, and her shell (HullDrawing). In her own
    /// space, in Unity's axes (Axes). Drawn only: the sim never reads a mesh, and no collider
    /// is made of one.
    /// </summary>
    public static class ShipDrawing
    {
        public const int Paints = 8;

        /// <summary>A deck's planks and the plating under them, together.</summary>
        public const float DeckThickness = 0.1f;

        /// <summary>A blocker stops this far short of its top, so a deck standing on it shows.</summary>
        public const float BlockerShort = 0.06f;

        /// <summary>A blocker's box lower than this is deck gear — a hatch, a coaming, a bench — not a wall.</summary>
        public const float GearHeight = 1.2f;

        public const float StepRise = 0.2f;
        public const float TreadThickness = 0.04f;
        public const float StringerDepth = 0.25f;
        public const float RailThickness = 0.05f;
        public const float PostSpacing = 1.5f;
        public const float LadderThickness = 0.05f;
        public const float RungSpacing = 0.35f;

        /// <summary>How far a ladder hangs under its deck when her freeboard does not say.</summary>
        public const float LadderDraft = 2.0f;

        /// <summary>A funnel is a cylinder at least this wide; a narrower one is a mast or a post.</summary>
        public const float FunnelRadius = 0.5f;

        /// <summary>
        /// Her body — everything but her railings — and, in inside, a copy of every face of it
        /// that looks into one of her cells: what the sea is not drawn over (the excluder).
        /// </summary>
        public static Mesh Body(ShipLayout layout, MeshBuilder inside)
        {
            MeshBuilder mesh = new MeshBuilder(Paints);
            if (layout.Structure != null)
            {
                CellMap cells = new CellMap(layout.Structure);
                mesh.Indoors = point => cells.CellAt(Axes.ToSim(point)) != CellMap.None;
                mesh.Inside = inside;
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                Rect2 area = platform.Area;
                mesh.Box(
                    (int)ShipPaint.Ceiling,
                    (int)ShipPaint.Deck,
                    Axes.Point(area.Position.X, platform.Height - DeckThickness, area.Position.Y),
                    Axes.Point(area.End.X, platform.Height, area.End.Y));
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                Stair(mesh, ramp);
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                Blocker(mesh, blocker);
            }

            foreach (ShipLadder ladder in layout.Ladders)
            {
                Ladder(mesh, layout, ladder);
            }

            if (layout.Structure != null)
            {
                HullDrawing.Into(mesh, layout);
            }

            return mesh.ToMesh(layout.ResourceName + " body");
        }

        /// <summary>
        /// Her railings but those gone: a top rail and one halfway up on posts along every span,
        /// as high as the rules have a railing stand.
        /// </summary>
        public static void Railings(MeshBuilder mesh, ShipLayout layout, double railingHeight, ICollection<int> gone)
        {
            int paint = (int)ShipPaint.Steel;
            for (int index = 0; index < layout.Railings.Count; index++)
            {
                if (gone.Contains(index))
                {
                    continue;
                }

                ShipRailing railing = layout.Railings[index];
                double deck = layout.Platforms[railing.Platform].Height;
                Vector3 from = Axes.Point(railing.From.X, deck, railing.From.Y);
                Vector3 to = Axes.Point(railing.To.X, deck, railing.To.Y);
                Vector3 top = Vector3.up * ((float)railingHeight - (RailThickness * 0.5f));
                mesh.Bar(paint, from + top, to + top, RailThickness);
                mesh.Bar(paint, from + (top * 0.5f), to + (top * 0.5f), RailThickness * 0.6f);
                int posts = Mathf.Max(1, Mathf.CeilToInt((to - from).magnitude / PostSpacing));
                for (int post = 0; post <= posts; post++)
                {
                    Vector3 at = Vector3.Lerp(from, to, (float)post / posts);
                    mesh.Bar(paint, at, at + top, RailThickness);
                }
            }
        }

        /// <summary>A stair up a ramp: treads at the heights the ramp has under their middles, between two stringers.</summary>
        private static void Stair(MeshBuilder mesh, ShipRamp ramp)
        {
            bool alongX = ramp.Axis == ShipRamp.RampAxis.X;
            Rect2 area = ramp.Area;
            double run = alongX ? area.Size.X : area.Size.Y;
            double rise = Math.Abs(ramp.EndHeight - ramp.StartHeight);
            int steps = Mathf.Max(2, Mathf.CeilToInt((float)rise / StepRise));
            int paint = (int)ShipPaint.Tread;
            for (int step = 0; step < steps; step++)
            {
                double from = run * step / steps;
                double to = run * (step + 1) / steps;
                double height = SimMath.Lerp(ramp.StartHeight, ramp.EndHeight, (step + 0.5) / steps);
                Vector3 low = alongX
                    ? Axes.Point(area.Position.X + from, height - TreadThickness, area.Position.Y)
                    : Axes.Point(area.Position.X, height - TreadThickness, area.Position.Y + from);
                Vector3 high = alongX
                    ? Axes.Point(area.Position.X + to, height, area.End.Y)
                    : Axes.Point(area.End.X, height, area.Position.Y + to);
                mesh.Box(paint, Vector3.Min(low, high), Vector3.Max(low, high));
            }

            for (int side = 0; side < 2; side++)
            {
                double across = side == 0
                    ? (alongX ? area.Position.Y : area.Position.X)
                    : (alongX ? area.End.Y : area.End.X);
                Vector3 foot = alongX
                    ? Axes.Point(area.Position.X, ramp.StartHeight, across)
                    : Axes.Point(across, ramp.StartHeight, area.Position.Y);
                Vector3 head = alongX
                    ? Axes.Point(area.End.X, ramp.EndHeight, across)
                    : Axes.Point(across, ramp.EndHeight, area.End.Y);
                Vector3 drop = Vector3.down * StringerDepth;
                Vector3 facing = Vector3.Cross(head - foot, Vector3.up);
                mesh.Sheet((int)ShipPaint.Steel, (int)ShipPaint.Steel, foot, head, head + drop, foot + drop, facing);
            }
        }

        private static void Blocker(MeshBuilder mesh, ShipBlocker blocker)
        {
            float top = (float)blocker.Top - BlockerShort;
            float bottom = (float)blocker.Bottom;
            if (top <= bottom)
            {
                return;
            }

            if (blocker.Shape == ShipBlocker.BlockerShape.Box)
            {
                Rect2 area = blocker.Area;
                int paint = top - bottom < GearHeight && bottom > -0.01f ? (int)ShipPaint.Steel : (int)ShipPaint.House;
                Vector3 low = Axes.Point(area.Position.X, bottom, area.Position.Y);
                Vector3 high = Axes.Point(area.End.X, top, area.End.Y);
                mesh.Box(paint, Vector3.Min(low, high), Vector3.Max(low, high));
                return;
            }

            int coat = blocker.Radius >= FunnelRadius ? (int)ShipPaint.Funnel : (int)ShipPaint.Steel;
            mesh.Cylinder(
                coat,
                Axes.Point(blocker.Centre.X, bottom, blocker.Centre.Y),
                (float)blocker.Radius,
                top - bottom,
                blocker.Radius >= FunnelRadius ? 32 : 12);
        }

        /// <summary>
        /// Two stiles and their rungs just outboard of where a ladder hangs at each height
        /// (ShipLayout.LadderAt): down her side, on her shell, from its deck to under her waterline.
        /// </summary>
        private static void Ladder(MeshBuilder mesh, ShipLayout layout, ShipLadder ladder)
        {
            double top = layout.Platforms[ladder.Platform].Height;
            double bottom = top - layout.Freeboard - LadderDraft;
            Vec2 off = layout.LadderOutward(ladder) * LadderThickness;
            int paint = (int)ShipPaint.Steel;
            List<Vector3[]> lines = new List<Vector3[]>();
            for (double height = top; height > bottom; height -= RungSpacing)
            {
                Vec2[] hangs = layout.LadderAt(ladder, height);
                lines.Add(new[]
                {
                    Axes.Point(hangs[0].X + off.X, height, hangs[0].Y + off.Y),
                    Axes.Point(hangs[1].X + off.X, height, hangs[1].Y + off.Y),
                });
            }

            for (int index = 1; index < lines.Count; index++)
            {
                mesh.Bar(paint, lines[index - 1][0], lines[index][0], LadderThickness);
                mesh.Bar(paint, lines[index - 1][1], lines[index][1], LadderThickness);
                mesh.Bar(paint, lines[index][0], lines[index][1], LadderThickness * 0.6f);
            }
        }
    }
}
