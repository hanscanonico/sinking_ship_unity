using System;
using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// What the ships' flooding tests (§5b.4 layer 3: tests/unit/core/test_NAME_flooding.gd)
    /// each keep a copy of in the Godot game: a hit's damage with its holes scaled, a bake
    /// that keeps every state, and the readings they take off a timeline.
    /// </summary>
    public static class Flooding
    {
        /// <summary>The holes' areas a signature is baked with: alone, and a tenth either way (R21).</summary>
        public static readonly double[] Margins = { 0.9, 1.0, 1.1 };

        /// <summary>
        /// A damage's doors, openings and weakened walls with every hole of its gash scale
        /// times as big: a new damage in a still sea over no bottom, for the test to set.
        /// </summary>
        public static HitDamage Scaled(HitDamage damage, double scale)
        {
            HitDamage scaled = new HitDamage();
            scaled.Jammed = damage.Jammed;
            scaled.LeftOpen = damage.LeftOpen;
            scaled.Weakened = damage.Weakened;
            scaled.WeakenedTo = damage.WeakenedTo;
            foreach (ShipOpening opening in damage.Openings)
            {
                ShipOpening hole = opening.Copy();
                hole.Area = opening.Area * scale;
                scaled.Openings.Add(hole);
            }

            return scaled;
        }

        /// <summary>A damage baked on a structure, every state the physics stepped through kept.</summary>
        public static SinkTimeline Uncompacted(ShipStructure structure, HitDamage damage, SeaPhysics sea, double cap)
        {
            SinkStepper stepper = new SinkStepper(structure, damage, sea);
            return new SinkBake(stepper, sea, cap).Uncompacted();
        }

        /// <summary>The second of a timeline's first event of a kind naming a thing, or -1.</summary>
        public static double First(SinkTimeline timeline, SinkTimeline.EventKind kind, string named)
        {
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Kind == kind && happened.Name == named)
                {
                    return happened.Seconds;
                }
            }

            return -1.0;
        }

        /// <summary>
        /// How high a ship point stands along the world's up from her origin at a timeline's
        /// kept step: as the sea's and the heads' heights are.
        /// </summary>
        public static double UpHeight(SinkTimeline timeline, int frame, Vec3 point)
        {
            List<double> r = timeline.Rotations;
            return (r[(frame * 9) + 3] * point.X) + (r[(frame * 9) + 4] * point.Y) + (r[(frame * 9) + 5] * point.Z);
        }

        /// <summary>A corner of a box from low to high: bit 0 its x, bit 1 its y, bit 2 its z.</summary>
        public static Vec3 Corner(Vec3 low, Vec3 high, int corner)
        {
            return new Vec3(
                (corner & 1) != 0 ? high.X : low.X, (corner & 2) != 0 ? high.Y : low.Y, (corner & 4) != 0 ? high.Z : low.Z);
        }

        /// <summary>The height along the world's up of the lowest corner of an opening at a kept step.</summary>
        public static double Bottom(SinkTimeline timeline, int frame, ShipOpening opening)
        {
            double lowest = double.PositiveInfinity;
            Vec3 low = opening.Centre - (opening.Size * 0.5);
            Vec3 high = opening.Centre + (opening.Size * 0.5);
            for (int corner = 0; corner < 8; corner++)
            {
                lowest = Math.Min(lowest, UpHeight(timeline, frame, Corner(low, high, corner)));
            }

            return lowest;
        }

        /// <summary>The first moment the sea stands over the lowest corner of an opening; infinite for never.</summary>
        public static double Under(SinkTimeline timeline, ShipOpening opening)
        {
            for (int frame = 0; frame < timeline.Count(); frame++)
            {
                if (timeline.Seas[frame] > Bottom(timeline, frame, opening))
                {
                    return timeline.Times[frame];
                }
            }

            return double.PositiveInfinity;
        }

        /// <summary>The first moment a timeline rolls past her beam ends, in seconds; infinite for never.</summary>
        public static double CapsizedAt(SinkTimeline timeline)
        {
            for (int frame = 0; frame < timeline.Count(); frame++)
            {
                if (Math.Abs(OutcomeClassifier.LeansAt(timeline, frame)[1]) > OutcomeClassifier.CapsizedDeg)
                {
                    return timeline.Times[frame];
                }
            }

            return double.PositiveInfinity;
        }

        /// <summary>Her list at a timeline's last kept state, in degrees, as the light hits read it.</summary>
        public static double LastHeel(SinkTimeline timeline)
        {
            int last = timeline.Count() - 1;
            return Math.Asin(timeline.Rotations[(last * 9) + 7]) * 180.0 / Math.PI;
        }

        /// <summary>An opening of a structure by its name, or null.</summary>
        public static ShipOpening? Opening(ShipStructure structure, string openingName)
        {
            foreach (ShipOpening opening in structure.Openings)
            {
                if (opening.Name == openingName)
                {
                    return opening;
                }
            }

            return null;
        }

        /// <summary>A scale as the Godot tests' messages write it: 0.9, 1.0, 1.1.</summary>
        public static string Times(double scale)
        {
            return "× " + scale.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
