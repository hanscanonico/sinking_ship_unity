using System;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// The beds' levels and the filters, from where the listener's ears are (the Godot game's
    /// AmbienceMix): how far above the sea (the world plane, D7), how fast she settles, and
    /// how enclosed the space round them is. Pure, so the mix is testable without a scene;
    /// MatchAudio applies it every frame.
    /// </summary>
    public static class AmbienceMix
    {
        /// <summary>The sea at the feet, and as quiet and dull as it gets SeaFarM above it.</summary>
        public const double SeaNearDb = -3.0;
        public const double SeaFarDb = -16.0;
        public const double SeaFarM = 14.0;
        public const double SeaNearHz = 16000.0;
        public const double SeaFarHz = 1500.0;

        /// <summary>The wind low over the water, and at its loudest WindHighM above it.</summary>
        public const double WindLowDb = -22.0;
        public const double WindHighDb = -9.0;
        public const double WindHighM = 12.0;

        /// <summary>The sea rushing in at its loudest once she settles this fast, m/s, fading to RushFarShare of that SeaFarM above the water.</summary>
        public const double RushFullRate = 0.15;
        public const double RushFullDb = -2.0;
        public const double RushFarShare = 0.35;

        /// <summary>The water rushing into the listener's own cell at its loudest once it rises this fast, m/s, and quieter heard from under it.</summary>
        public const double CellRushFullRate = 0.25;
        public const double CellRushUnderDb = -6.0;

        /// <summary>The water lapping round the listener's cell: none below LapFromM deep, LapDb from LapFullM to LapDeepFromM, down to LapDeepShare of that by LapDeepM.</summary>
        public const double LapDb = -10.0;
        public const double LapFromM = 0.02;
        public const double LapFullM = 0.3;
        public const double LapDeepFromM = 1.2;
        public const double LapDeepM = 3.0;
        public const double LapDeepShare = 0.25;

        /// <summary>Quieter than this is off.</summary>
        public const double SilentDb = -60.0;

        /// <summary>Fully enclosed, the outside is heard through the hull: muffled to EnclosedHz, the wind down, and the room's reverb up.</summary>
        public const double OpenHz = 20000.0;
        public const double EnclosedHz = 700.0;
        public const double EnclosedWindDb = -18.0;
        public const double EnclosedWet = 0.35;

        /// <summary>With the ears under the sea the outside is heard through the water.</summary>
        public const double UnderHz = 300.0;
        public const double UnderWindDb = -30.0;

        /// <summary>With the ears under, every cue in the room is heard through the water too.</summary>
        public const double UnderCueHz = 500.0;

        public static double SeaDb(double aboveSea) => SimMath.Lerp(SeaNearDb, SeaFarDb, Height(aboveSea, SeaFarM));

        public static double SeaCutoffHz(double aboveSea) => Sweep(SeaNearHz, SeaFarHz, Height(aboveSea, SeaFarM));

        public static double WindDb(double aboveSea, double enclosure, bool under = false)
        {
            double open = SimMath.Lerp(WindLowDb, WindHighDb, Height(aboveSea, WindHighM));
            double ducked = open + (EnclosedWindDb * Clamp01(enclosure));
            return under ? ducked + UnderWindDb : ducked;
        }

        /// <summary>The sea rushing in, as fast as she settles, metres a second.</summary>
        public static double RushDb(double sinkRate, double aboveSea)
        {
            double pace = Clamp01(sinkRate / RushFullRate);
            double near = SimMath.Lerp(1.0, RushFarShare, Height(aboveSea, SeaFarM));
            return Math.Max(RushFullDb + LinearToDb(pace * near), SilentDb);
        }

        /// <summary>The water climbing the listener's own cell, metres a second; heard with the ears under it, quieter.</summary>
        public static double CellRushDb(double rise, bool earsUnder)
        {
            if (rise <= 0.0)
            {
                return SilentDb;
            }

            double pace = Clamp01(rise / CellRushFullRate);
            return Math.Max(RushFullDb + LinearToDb(pace) + (earsUnder ? CellRushUnderDb : 0.0), SilentDb);
        }

        /// <summary>
        /// How fast the water in a cell climbs its walls, metres a second, from one pose to
        /// another a second later: its level less how far the cell's own middle rose, so water
        /// carried up as she rolls is not water coming in; 0 while the cell holds none.
        /// </summary>
        public static double CellRise(ShipPose pose, ShipPose before, int cell)
        {
            Aabb box = pose.Cells!.BoxOf(cell);
            double lowest = double.MaxValue;
            for (int corner = 0; corner < 8; corner++)
            {
                Vec3 at = new Vec3(
                    box.Position.X + ((corner & 1) == 0 ? 0.0 : box.Size.X),
                    box.Position.Y + ((corner & 2) == 0 ? 0.0 : box.Size.Y),
                    box.Position.Z + ((corner & 4) == 0 ? 0.0 : box.Size.Z));
                lowest = Math.Min(lowest, pose.WorldHeight(at));
            }

            if (pose.Levels[cell] <= lowest + CellMap.Dry)
            {
                return 0.0;
            }

            Vec3 middle = box.GetCenter();
            double climbed = pose.Levels[cell] - pose.WorldHeight(middle);
            return climbed - (before.Levels[cell] - before.WorldHeight(middle));
        }

        /// <summary>The water lapping in the listener's cell, so many metres of it over the floor; silent with the ears under it.</summary>
        public static double LapLevelDb(double depth, bool earsUnder)
        {
            if (earsUnder || depth <= LapFromM)
            {
                return SilentDb;
            }

            double share = Clamp01((depth - LapFromM) / (LapFullM - LapFromM));
            if (depth > LapDeepFromM)
            {
                double deep = Clamp01((depth - LapDeepFromM) / (LapDeepM - LapDeepFromM));
                share = SimMath.Lerp(1.0, LapDeepShare, deep);
            }

            return Math.Max(LapDb + LinearToDb(share), SilentDb);
        }

        /// <summary>The cutoff of everything heard from outside, by how enclosed the listener is, or whether its ears are under the sea.</summary>
        public static double OutsideCutoffHz(double enclosure, bool under = false)
        {
            return under ? UnderHz : Sweep(OpenHz, EnclosedHz, Clamp01(enclosure));
        }

        /// <summary>The cutoff of every cue in the room, by whether the ears are under the sea.</summary>
        public static double CueCutoffHz(bool under) => under ? UnderCueHz : OpenHz;

        public static double ReverbWet(double enclosure) => EnclosedWet * Clamp01(enclosure);

        /// <summary>A gain as decibels; silence as SilentDb and quieter.</summary>
        public static double LinearToDb(double gain)
        {
            return gain <= 0.0 ? -1000.0 : 20.0 * Math.Log10(gain);
        }

        /// <summary>Decibels as a gain.</summary>
        public static double DbToLinear(double db) => Math.Pow(10.0, db / 20.0);

        /// <summary>0 at the water, 1 at so many metres above it or higher.</summary>
        private static double Height(double aboveSea, double far) => Clamp01(aboveSea / far);

        /// <summary>From one frequency to another evenly in octaves, as the ear hears a cutoff move.</summary>
        private static double Sweep(double from, double to, double weight) => from * Math.Pow(to / from, weight);

        private static double Clamp01(double value) => Math.Max(0.0, Math.Min(1.0, value));
    }
}
