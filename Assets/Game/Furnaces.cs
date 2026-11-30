using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her furnaces' fires (the Godot game's ShipLamp of kind FIRE, as LinerBoiler.lights and
    /// EngineRoom.lights place them): one to each boiler front MachineryFittings sets down — a
    /// double-ended boiler's two, a boiler set in a bulkhead's one —, its grate and its mouth
    /// where the front's model has them (tools/models/machinery.py), and the way out of the
    /// front into the stokehold. A fire burns until the water in its cell reaches its grate,
    /// dimming over the last Dimming under it, as the pose has that water and nothing else; and
    /// it wavers as a fire does (Flame). Ship space, the sim's axes; drawn only.
    /// </summary>
    public static class Furnaces
    {
        /// <summary>The middle of a front's three furnaces over its foot, and its grate — the top of its ashpits —, in the model's metres (machinery.py's furnace_z, the ashpit's top).</summary>
        public const float Mouth = 1.5f;
        public const float Grate = 0.92f;

        /// <summary>How far proud of the front its light is, in the model's metres: clear of its doors' rings.</summary>
        public const float Proud = 0.25f;

        /// <summary>How far under its grate the water starts to dim a fire, in metres: it is out once the water is at it.</summary>
        public const double Dimming = 0.3;

        /// <summary>How much a fire wavers at most, a share of its full light, and how many times a second it changes its mind (the Godot game's ShipLamp.FIRE_WAVER and FIRE_RATE).</summary>
        public const double Waver = 0.3;
        public const double Rate = 7.0;

        /// <summary>A boiler front's fire.</summary>
        public sealed class Fire
        {
            /// <summary>Where the front is set down: its model's place, in Unity's axes, ship space.</summary>
            public Matrix4x4 Place;

            /// <summary>The middle of its grate and of its mouth, ship space, the sim's axes; and the way out of it, level.</summary>
            public Vec3 Grate;
            public Vec3 Mouth;
            public Vec3 Out;

            /// <summary>The room it stokes.</summary>
            public ShipRoom Room = null!;
        }

        /// <summary>Every boiler front's fire of a layout, in the order MachineryFittings sets the fronts down.</summary>
        public static List<Fire> Of(ShipLayout layout)
        {
            List<Fire> fires = new List<Fire>();
            foreach (MachineryFittings.Placed placed in MachineryFittings.Placements(layout))
            {
                if (placed.Part != MachineryFittings.Front)
                {
                    continue;
                }

                Matrix4x4 place = placed.Place;
                Vector3 outward = place.MultiplyVector(Vector3.back);
                outward.y = 0f;
                Vector3 grate = place.MultiplyPoint3x4(new Vector3(0f, Grate, 0f));
                Vector3 mouth = place.MultiplyPoint3x4(new Vector3(0f, Mouth, 0f));
                fires.Add(new Fire
                {
                    Place = place,
                    Grate = Axes.ToSim(grate),
                    Mouth = Axes.ToSim(mouth + (outward.normalized * Proud)),
                    Out = Axes.ToSim(outward.normalized),
                    Room = placed.Room,
                });
            }

            return fires;
        }

        /// <summary>
        /// How much of its light a fire whose grate is at a point gives under a pose — of the
        /// piece of her it is on —, 0 to 1: all of it while the water of its cell is Dimming
        /// under the grate or further, nothing once the water is at it; the sea's level where
        /// the grate is in no cell. A cell's water counts where it has run to the grate (Reached)
        /// and stands over its floor (ShipPose.WetAt's rule).
        /// </summary>
        public static double Burning(ShipPose pose, Vec3 grate)
        {
            double height = pose.WorldHeight(grate);
            int cell = pose.Levels.Length == 0 ? CellMap.None : pose.CellAt(grate);
            double level = 0.0;
            if (cell != CellMap.None)
            {
                level = pose.Levels[cell];
                double floor = pose.WorldHeight(new Vec3(grate.X, pose.Cells!.FloorOf(cell), grate.Z));
                if (level <= floor + CellMap.Dry || !pose.Reached(cell, grate))
                {
                    return 1.0;
                }
            }

            return Math.Max(0.0, Math.Min(1.0, (height - level) / Dimming));
        }

        /// <summary>How bright a fire burns at a moment, in seconds, 0.7 to 1 of its full light: the same at the same moment every time (ShipLamp.flame).</summary>
        public static double Flame(double clock)
        {
            double moment = Math.Floor(clock * Rate);
            double roll = Math.Sin((moment * 78.233) + 12.9898) * 43758.5453;
            roll -= Math.Floor(roll);
            return 1.0 - (Waver * roll);
        }
    }
}
