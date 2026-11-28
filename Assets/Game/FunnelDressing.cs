using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What a funnel of hers carries, drawn into the mesh of her standing part so it falls
    /// with her (StructureView): a black rim proud of her top; up her fore face the steam
    /// pipe to her whistle, WhistleAt of her standing height up; up her after face the
    /// waste steam pipe to its mouth WasteRise over her top; and a clamp holding each pipe
    /// every ClampSpacing — the Godot game's DeckWorks.funnel. A funnel of BigFrom round or
    /// more takes them all twice the size. Drawn only (D6).
    /// </summary>
    public static class FunnelDressing
    {
        /// <summary>How far proud of her side her rim stands, and how deep under her top it is.</summary>
        public const float RimOut = 0.04f;
        public const float RimDeep = 0.12f;

        /// <summary>A pipe's radius, and how far its axis stands out of her side.</summary>
        public const float Pipe = 0.06f;
        public const float PipeOut = 0.16f;

        public const float WhistleAt = 0.7f;
        public const float WasteRise = 0.5f;
        public const float ClampSpacing = 2.5f;

        /// <summary>A funnel this round or more has her fittings at twice the size.</summary>
        public const double BigFrom = 3.3;

        private const int PipeSides = 10;

        /// <summary>Her fittings on her standing part, from foot to top, in her ship space.</summary>
        public static void Dress(MeshBuilder mesh, ShipBlocker blocker, double foot, float top)
        {
            float scale = blocker.Radius >= BigFrom ? 2f : 1f;
            float radius = (float)blocker.Radius;
            float bottom = (float)foot;
            Vec2 centre = blocker.Centre;
            float out_ = PipeOut * scale;
            float pipe = Pipe * scale;

            // The rim.
            mesh.Cylinder((int)ShipPaint.FunnelTop, Axes.Point(centre.X, top - RimDeep, centre.Y), radius + RimOut, RimDeep, 48);

            // The steam pipe up her fore face to the whistle, the waste pipe up her after face over her top.
            float whistle = Mathf.Lerp(bottom, top, WhistleAt);
            double fore = centre.X + radius + out_;
            double aft = centre.X - radius - out_;
            if (whistle > bottom)
            {
                mesh.Cylinder((int)ShipPaint.Steel, Axes.Point(fore, bottom, centre.Y), pipe, whistle - bottom, PipeSides);
                Whistle(mesh, new Vec3(fore, whistle, centre.Y), scale);
            }

            mesh.Cylinder((int)ShipPaint.Funnel, Axes.Point(aft, bottom, centre.Y), pipe, top + (WasteRise * scale) - bottom, PipeSides);
            mesh.Cylinder((int)ShipPaint.FunnelTop, Axes.Point(aft, top + (WasteRise * scale) - (0.06f * scale), centre.Y), pipe * 1.35f, 0.06f * scale, PipeSides);

            // The clamps, a band from her face round each pipe.
            float spacing = ClampSpacing * scale;
            for (float height = bottom + (spacing * 0.5f); height < top - RimDeep - (spacing * 0.25f); height += spacing)
            {
                Clamp(mesh, centre.X - radius, -1.0, height, centre.Y, out_ + pipe, scale);
                if (height < whistle - (spacing * 0.25f))
                {
                    Clamp(mesh, centre.X + radius, 1.0, height, centre.Y, out_ + pipe, scale);
                }
            }
        }

        private static void Clamp(MeshBuilder mesh, double face, double way, float height, double z, float reach, float scale)
        {
            float half = 0.035f * scale;
            float wide = 0.072f * scale;
            Vector3 a = Axes.Point(face - (way * 0.01), height - half, z - wide);
            Vector3 b = Axes.Point(face + (way * (reach + (0.012 * scale))), height + half, z + wide);
            mesh.Box((int)ShipPaint.Steel, Vector3.Min(a, b), Vector3.Max(a, b));
        }

        /// <summary>A steam whistle on top of its pipe: a valve body, and three bells of falling height.</summary>
        private static void Whistle(MeshBuilder mesh, Vec3 at, float scale)
        {
            mesh.Cylinder((int)ShipPaint.Steel, Axes.Point(at.X, at.Y, at.Z), 0.09f * scale, 0.12f * scale, PipeSides);
            float[] heights = { 0.62f, 0.46f, 0.34f };
            for (int bell = 0; bell < heights.Length; bell++)
            {
                double z = at.Z + ((bell - 1) * 0.1 * scale);
                mesh.Cylinder((int)ShipPaint.Steel, Axes.Point(at.X, at.Y + (0.12 * scale), z), 0.045f * scale, heights[bell] * scale, PipeSides);
            }
        }
    }
}
