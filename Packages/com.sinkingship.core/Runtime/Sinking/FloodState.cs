using System;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The sinking physics' state at one moment (§5b.1): what SinkStepper takes in and
    /// gives back — never changed once given. Match data like the timeline it is baked
    /// into, never in a snapshot (D5). Ship-local metres.
    /// </summary>
    public sealed class FloodState
    {
        /// <summary>Physics seconds since the hit, and the steps taken to get here.</summary>
        public double Seconds = 0.0;
        public int Steps = 0;

        /// <summary>
        /// Per cell, in her cells' order, the water in it, in m³, and how high it stands
        /// (SinkStepper.head) — for a full cell the step held, the head it pushed with.
        /// </summary>
        public double[] Water = Array.Empty<double>();
        public double[] Heads = Array.Empty<double>();

        /// <summary>
        /// Per cell, the air trapped in it as the m³ it would fill at the atmosphere's
        /// pressure, or SinkAir.FREE where its air is free (SinkAir).
        /// </summary>
        public double[] Air = Array.Empty<double>();

        /// <summary>
        /// The height of the sea up her: how far along the world's up from her origin it
        /// stands (Hydrostatics.Sea).
        /// </summary>
        public double Sea = 0.0;

        /// <summary>Her attitude (Attitude): the rotation from ship space to the world, row by row.</summary>
        public double[] Rotation = Attitude.Level();

        /// <summary>
        /// How fast her centre of mass rises, in m/s, and she pitches — bow up — and rolls —
        /// starboard down — in radians a second (ShipMotion).
        /// </summary>
        public double HeaveRate = 0.0;
        public double PitchRate = 0.0;
        public double RollRate = 0.0;

        /// <summary>
        /// How hard a roll is pushed back, per radian, as a volume of sea times metres times g:
        /// at or under 0 she has lost her stability.
        /// </summary>
        public double RollStiffness = 0.0;

        /// <summary>
        /// The step the physics tries next, in seconds, and how far the highest point of her
        /// hull stands over the sea, under it when negative (SinkStepper.advance).
        /// </summary>
        public double NextStep = 0.0;
        public double Above = double.PositiveInfinity;

        /// <summary>
        /// The sea as an account (§5b.1): the water it has given her, less what it took back.
        /// Her water always adds up to it — water is never made or lost.
        /// </summary>
        public double SeaGiven = 0.0;

        /// <summary>
        /// Per opening the stepper moves water through, in its order, what passed in the step
        /// that led here: positive from its first side to its second.
        /// </summary>
        public double[] Moved = Array.Empty<double>();

        /// <summary>
        /// What has given way (SinkFailures, SH31): per opening, in the stepper's order, how far
        /// a failure has opened it — 0 for none, its leak's share of its area once it leaks, 1
        /// once it has given way, for good; and per funnel, 1 once it has fallen.
        /// </summary>
        public double[] Opened = Array.Empty<double>();
        public byte[] Fallen = Array.Empty<byte>();

        /// <summary>
        /// Her lights (ShipPower): whether her generator runs, her emergency power does or
        /// neither (ShipPower.Power); whether the sea has drowned the generator, for good; the
        /// seconds her emergency power has left, under 0 once spent; per cell, 1 once its water
        /// has reached its lamps, for good; and per cell what lights it now (ShipPower.Power).
        /// </summary>
        public int Power = 0;
        public bool Drowned = false;
        public double Battery = 0.0;
        public byte[] Shorted = Array.Empty<byte>();
        public byte[] Lit = Array.Empty<byte>();

        /// <summary>
        /// Her bending at the station worst off against its strength (HullGirder): the share
        /// of that strength, positive hogging, negative sagging, and where along her.
        /// </summary>
        public double Bending = 0.0;
        public double BendingX = 0.0;

        /// <summary>The total of her cells' water, in m³.</summary>
        public double Total()
        {
            double sum = 0.0;
            foreach (double volume in Water)
            {
                sum += volume;
            }

            return sum;
        }

        public FloodState Copy()
        {
            FloodState made = new FloodState();
            made.Seconds = Seconds;
            made.Steps = Steps;
            made.Water = (double[])Water.Clone();
            made.Heads = (double[])Heads.Clone();
            made.Air = (double[])Air.Clone();
            made.Sea = Sea;
            made.Rotation = (double[])Rotation.Clone();
            made.HeaveRate = HeaveRate;
            made.PitchRate = PitchRate;
            made.RollRate = RollRate;
            made.RollStiffness = RollStiffness;
            made.NextStep = NextStep;
            made.Above = Above;
            made.SeaGiven = SeaGiven;
            made.Moved = (double[])Moved.Clone();
            made.Opened = (double[])Opened.Clone();
            made.Fallen = (byte[])Fallen.Clone();
            made.Power = Power;
            made.Drowned = Drowned;
            made.Battery = Battery;
            made.Shorted = (byte[])Shorted.Clone();
            made.Lit = (byte[])Lit.Clone();
            made.Bending = Bending;
            made.BendingX = BendingX;
            return made;
        }
    }
}
