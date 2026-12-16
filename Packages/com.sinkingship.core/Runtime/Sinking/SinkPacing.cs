using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// How a sinking is paced in match time (Q20, decided 2026-10-18): the physics untouched,
    /// its seconds played faster or slower by how far she has flooded — her share of the most
    /// water she ever holds, which while she floats is the spare buoyancy she has lost. The
    /// opening, the middle and the end each take their share of the match's length; the
    /// plunge, the last of it, at least PlungeLeast; and the clock never runs slower than
    /// Slowest or faster than Fastest times the physics, where realism wins over the length.
    /// A scenario's clock (Fast sinking) plays the whole of it that many times quicker. The
    /// numbers live in rules/sink_pacing.json; a scenario may carry its own.
    /// </summary>
    public sealed class SinkPacing
    {
        public const string Path = "rules/sink_pacing.json";

        /// <summary>
        /// Where a share of her flooding stands: the opening, the middle, the end before the
        /// plunge, and the plunge.
        /// </summary>
        public enum Phase
        {
            Opening,
            Middle,
            End,
            Plunge,
        }

        /// <summary>Match seconds from the hit to her going, the clock at 1.</summary>
        public double Length;

        /// <summary>Where her flooding share leaves the opening, the middle, and starts the plunge.</summary>
        public double OpeningUntil;
        public double MiddleUntil;
        public double PlungeFrom;

        /// <summary>The shares of the length the opening and the middle take; the end takes the rest.</summary>
        public double OpeningShare;
        public double MiddleShare;

        /// <summary>The plunge's least match seconds.</summary>
        public double PlungeLeast;

        /// <summary>Physics seconds per match second, at least and at most.</summary>
        public double Slowest;
        public double Fastest;

        /// <summary>
        /// The least and the most share of the length a sinking plays in (the Rust game's ADR
        /// 0146): the square root of its physics seconds against her typical sinking's
        /// (SinkScenario.SinksTypically), held within these. 1 and 1 play every one in the length.
        /// </summary>
        public double LengthLeast = 1.0;
        public double LengthMost = 1.0;

        /// <summary>The shared pacing in the Data folder at a path.</summary>
        public static SinkPacing LoadDefault(string dataRoot)
        {
            string file = System.IO.Path.Combine(dataRoot, Path);
            return SinkingLoaders.ReadSinkPacing(Json.Parse(File.ReadAllText(file)), Path);
        }

        /// <summary>
        /// The paced clock of a sinking whose sunk is the physics second she first holds
        /// each SinkTimeline.SunkSteps-th of her water (SinkTimeline.Sunk), -1 for never: each
        /// step its phase's share of the length, split evenly among the phase's steps — the
        /// plunge's at least PlungeLeast among them — at the pace that takes, held within
        /// Slowest…Fastest. Past the last step she reached, the clock keeps that step's pace;
        /// with no flooding recorded, it is the physics itself.
        /// </summary>
        public PacedClock ClockOf(double[] sunk)
        {
            return ClockWith(sunk, 0.0);
        }

        /// <summary>
        /// ClockOf over the length her sinking plays in (LengthOf): typical, the physics seconds
        /// her sinkings take, which play in the length; 0 plays every one in it.
        /// </summary>
        public PacedClock ClockWith(double[] sunk, double typical)
        {
            PacedClock clock = PacedClock.Even();
            int steps = sunk.Length;
            int[] counts = { 0, 0, 0, 0 };
            for (int step = 0; step < steps; step++)
            {
                counts[(int)PhaseOf((step + 0.5) / steps)] += 1;
            }

            double[] shares = { OpeningShare, MiddleShare, EndShare(), EndShare() };
            int endSteps = counts[(int)Phase.End] + counts[(int)Phase.Plunge];
            double length = LengthOf(sunk, typical);
            double before = 0.0;
            for (int step = 0; step < steps; step++)
            {
                if (sunk[step] < 0.0)
                {
                    break;
                }

                Phase phase = PhaseOf((step + 0.5) / steps);
                int among = phase >= Phase.End ? endSteps : counts[(int)phase];
                double wanted = length * shares[(int)phase] / among;
                if (phase == Phase.Plunge)
                {
                    wanted = SimMath.Max(wanted, PlungeLeast / counts[(int)Phase.Plunge]);
                }

                double physics = sunk[step] - before;
                clock.Add(physics, SimMath.Clamp(physics / wanted, Slowest, Fastest));
                before = sunk[step];
            }

            return clock;
        }

        /// <summary>
        /// Match seconds from the hit to her going: the length times the square root of the
        /// physics seconds she took against her typical sinking's, held within LengthLeast and
        /// LengthMost; the length itself where she never went or typical is 0.
        /// </summary>
        public double LengthOf(double[] sunk, double typical)
        {
            double gone = -1.0;
            foreach (double at in sunk)
            {
                if (at < 0.0)
                {
                    break;
                }

                gone = at;
            }

            if (typical > 0.0 && gone > 0.0)
            {
                double share = SimMath.Sqrt(gone / typical);
                return Length * SimMath.Clamp(share, LengthLeast, LengthMost);
            }

            return Length;
        }

        /// <summary>
        /// The share of the length the end, the plunge with it, takes: what the opening and the
        /// middle leave.
        /// </summary>
        public double EndShare()
        {
            return 1.0 - OpeningShare - MiddleShare;
        }

        /// <summary>The phase a flooding share stands in.</summary>
        private Phase PhaseOf(double share)
        {
            if (share < OpeningUntil)
            {
                return Phase.Opening;
            }

            if (share < MiddleUntil)
            {
                return Phase.Middle;
            }

            return share < PlungeFrom ? Phase.End : Phase.Plunge;
        }

        /// <summary>Every reason this pacing cannot pace a sinking; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Length <= 0.0)
            {
                found.Add("pacing: the length must be over 0");
            }

            if (!(0.0 < OpeningUntil && OpeningUntil < MiddleUntil && MiddleUntil < PlungeFrom && PlungeFrom < 1.0))
            {
                found.Add("pacing: the phases' marks must rise within 0…1");
            }

            if (OpeningShare <= 0.0 || MiddleShare <= 0.0 || OpeningShare + MiddleShare >= 1.0)
            {
                found.Add("pacing: the shares must be over 0 and leave the end some");
            }

            if (Slowest <= 0.0 || Fastest < Slowest)
            {
                found.Add("pacing: the limits must run from over 0 up");
            }

            if (LengthLeast <= 0.0 || LengthMost < LengthLeast)
            {
                found.Add("pacing: the length's bounds must run from over 0 up");
            }

            if (PlungeLeast < 0.0)
            {
                found.Add("pacing: the plunge's least must not be negative");
            }

            return found;
        }
    }
}
