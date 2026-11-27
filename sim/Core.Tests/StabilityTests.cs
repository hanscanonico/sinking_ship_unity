using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_stability.gd. §5b.4 layer 1: the ship's
    /// motion against closed forms on box barges (BoxBarge) — a slack tank costs her
    /// the GM its free surface's formula says, her righting arm on the wall-sided formula,
    /// negative stability falls to the loll angle on the side it was seeded toward — and the
    /// rotation's two promises: it stays square through a full roll, and a capsize keeps its
    /// history, never snapping back.
    /// </summary>
    public class StabilityTests
    {
        private const long Seed = 27;

        /// <summary>Draughts within 2% (the plan's band).</summary>
        private const double DraughtShare = 0.02;

        /// <summary>Lever arms and angles within these.</summary>
        private const double Lever = 1e-3;
        private const double LollDeg = 0.5;

        /// <summary>Long enough for any barge here to come to rest, in physics seconds.</summary>
        private const double Settle = 3600.0;

        [Test]
        public void BowRoomFloodedTrimsTheBargeTo741And370M()
        {
            // 20 m long, 12 m wide, 10 m deep, floating 5 m deep with her weight 4 m over her
            // keel; the 1.5 m room at her bow holed at the keel, a hatch on deck letting its air
            // out. The wall-sided equilibrium —
            // the lift of what stays dry under a trimmed waterline straight over her weight —
            // puts her bow 7.39 m and her stern 3.70 m deep (est. dimensions: the plan names the
            // answer, not the barge).
            BoxBarge barge = new BoxBarge(20.0, 12.0, 10.0, 5.0, 4.0);
            barge.SectionLength = 0.5;
            barge.Cell("bow_room", new Vec3(8.5, -5.0, -6.0), new Vec3(10.0, 5.0, 6.0));
            barge.Hole("bow_room", new Vec3(9.25, -5.0, 0.0), 1.0, true);
            barge.Vent("bow_room", new Vec3(9.25, 5.0, 0.0), 1.0);
            ShipStructure structure = barge.Structure();
            SinkStepper stepper = new SinkStepper(structure, new HitDamage(), Sea());
            SinkTimeline timeline = SinkTimeline.Bake(stepper, Sea(), Settle);
            Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "she floats once the water stops");
            int last = timeline.Count() - 1;
            double[] rotation = timeline.Rotations.GetRange(last * 9, 9).ToArray();
            double sea = timeline.Seas[last];
            double bow = BoxBarge.DraughtAt(rotation, sea, 10.0, barge.Keel());
            double stern = BoxBarge.DraughtAt(rotation, sea, -10.0, barge.Keel());
            Assert.That(bow, Is.EqualTo(7.41).Within(7.41 * DraughtShare), "her bow 7.41 m deep");
            Assert.That(stern, Is.EqualTo(3.70).Within(3.70 * DraughtShare), "her stern 3.70 m deep");
            Assert.That(BoxBarge.HeelDeg(rotation), Is.EqualTo(0.0).Within(1e-6), "and no list");
        }

        [Test]
        public void FreeSurfaceLossMatchesItsFormula()
        {
            // Two barges carrying the same 160 m³ of water 2 m deep in a tank 10 by 8 m: in one
            // the tank is 4 m tall and the water's surface is free, in the other it is 2 m tall
            // and full. Her GM differs by the surface's moment over her displacement:
            // l b³ / 12 / V (Rawson & Tupper).
            List<double> gms = new List<double>();
            foreach (double tall in new[] { 4.0, 2.0 })
            {
                BoxBarge barge = new BoxBarge(40.0, 12.0, 10.0, 4.0, 3.0);
                barge.SectionLength = 2.0;
                barge.Cell("tank", new Vec3(-5.0, -3.5, -4.0), new Vec3(5.0, -3.5 + tall, 4.0));
                SinkStepper stepper = new SinkStepper(barge.Structure(), new HitDamage(), Sea());
                FloodState state = stepper.Start();
                state.Water[0] = 160.0;
                state.Heads[0] = stepper.Head(0, 160.0);
                state = Settled(stepper, state);
                double displaced = (40.0 * 12.0 * 4.0) + 160.0;
                gms.Add(state.RollStiffness / (Sea().Gravity * displaced));
            }

            double expected = 10.0 * 8.0 * 8.0 * 8.0 / 12.0 / ((40.0 * 12.0 * 4.0) + 160.0);
            Assert.That(gms[1] - gms[0], Is.EqualTo(expected).Within(expected * 0.01), "the loss: l b³ / 12 / V");
        }

        [Test]
        public void WallSidedRightingArm()
        {
            // 40 by 10 by 6 m, 3 m deep, her weight 3.78 m over her keel: GM 0.5 m, BM 2.78 m.
            // Wall-sided, until her deck edge dips at 31°: GZ = sin φ (GM + BM tan² φ / 2).
            BoxBarge barge = new BoxBarge(40.0, 10.0, 6.0, 3.0, 3.78);
            ShipStructure structure = barge.Structure();
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            ShipMotion motion = new ShipMotion(structure, sea, 0.0);
            double own = 40.0 * 10.0 * 3.0;
            double[] centre = motion.Centre();
            double bm = 10.0 * 10.0 / (12.0 * 3.0);
            double gm = 1.5 + bm - 3.78;
            foreach (double degrees in new[] { 5.0, 10.0, 15.0, 20.0, 25.0 })
            {
                double[] rotation = Attitude.Rolled(Attitude.Level(), degrees * Math.PI / 180.0);

                // The sea where she displaces her own weight at this list.
                double low = -10.0;
                double high = 10.0;
                for (int step = 0; step < 80; step++)
                {
                    double middle = (low + high) * 0.5;
                    if (motion.LiftUnder(rotation, middle)[(int)ShipMotion.Lift.Volume] < own)
                    {
                        low = middle;
                    }
                    else
                    {
                        high = middle;
                    }
                }

                double[] lift = motion.LiftUnder(rotation, (low + high) * 0.5);
                double arm = Attitude.Abeam(
                    rotation,
                    lift[(int)ShipMotion.Lift.X] - centre[0],
                    lift[(int)ShipMotion.Lift.Y] - centre[1],
                    lift[(int)ShipMotion.Lift.Z] - centre[2]);
                double phi = degrees * Math.PI / 180.0;
                double expected = Math.Sin(phi) * (gm + (bm * Math.Tan(phi) * Math.Tan(phi) * 0.5));
                Assert.That(arm, Is.EqualTo(expected).Within(Lever), "GZ at " + degrees + "°");
            }
        }

        [Test]
        public void NegativeStabilityFallsToTheLollAngleOnTheSeededSide()
        {
            // 40 by 10 by 6 m, 3 m deep, her weight 4.5 m over her keel: GM -0.22 m. Upright she
            // is unstable; nudged either way she lolls to tan φ = √(-2 GM / BM), 21.7°, on that
            // side — the side a seeded stream picks first, then the other.
            SimRng rng = new SimRng();
            rng.Seed = Seed;
            double bm = 10.0 * 10.0 / (12.0 * 3.0);
            double gm = 1.5 + bm - 4.5;
            double loll = Math.Atan(Math.Sqrt(-2.0 * gm / bm)) * 180.0 / Math.PI;
            double first = rng.Randf() < 0.5 ? 1.0 : -1.0;
            foreach (double side in new[] { first, -first })
            {
                BoxBarge barge = new BoxBarge(40.0, 10.0, 6.0, 3.0, 4.5);
                barge.SectionLength = 2.0;
                SinkStepper stepper = new SinkStepper(barge.Structure(), new HitDamage(), Sea());
                FloodState state = stepper.Start();
                state.Rotation = Attitude.Rolled(state.Rotation, side * 1e-3);
                state = Settled(stepper, state);
                double heel = BoxBarge.HeelDeg(state.Rotation);
                Assert.That(
                    heel, Is.EqualTo(side * loll).Within(LollDeg), "she lolls to " + loll + "° to the seeded side");
                Assert.That(state.RollStiffness, Is.GreaterThan(0.0), "stable there");
            }
        }

        [Test]
        public void RotationStaysSquareThroughAFullRoll()
        {
            // Rolled right round in steps of a third of a degree with a pitch along the way, the
            // rotation is square to 10⁻¹² at every step and back where it started.
            double[] rotation = Attitude.Level();
            int steps = 1080;
            double worst = 0.0;
            for (int step = 0; step < steps; step++)
            {
                rotation = Attitude.Squared(Attitude.Rolled(rotation, SimMath.Tau / steps));
                if (step < steps / 2)
                {
                    rotation = Attitude.Squared(Attitude.Pitched(rotation, 0.001));
                }
                else
                {
                    rotation = Attitude.Squared(Attitude.Pitched(rotation, -0.001));
                }

                worst = Math.Max(worst, Attitude.Squareness(rotation));
            }

            Assert.That(worst, Is.LessThan(1e-12), "square at every step");
            double[] level = Attitude.Level();
            for (int index = 0; index < 9; index++)
            {
                Assert.That(rotation[index], Is.EqualTo(level[index]).Within(1e-9), "back upright, entry " + index);
            }

            Assert.That(rotation[6], Is.EqualTo(0.0), "her bow never swings off its heading");

            // Each turn leaves her a hair off square, as rounding does; squaring brings her back:
            // skewed far past what rounding ever leaves, she is square again in one call.
            double[] skewed = Attitude.Rolled(Attitude.Pitched(Attitude.Level(), 0.2), 0.3);
            skewed[1] += 1e-6;
            skewed[4] *= 1.0 + 1e-6;
            skewed[8] -= 1e-6;
            Assert.That(Attitude.Squareness(skewed), Is.GreaterThan(1e-7), "skewed off square");
            Assert.That(Attitude.Squareness(Attitude.Squared(skewed)), Is.LessThan(1e-15), "squared back");
        }

        [Test]
        public void ACapsizeKeepsItsHistory()
        {
            // 40 by 10 by 6 m, 3 m deep, her weight 6 m over her keel: past her deck edge she
            // has nothing left to right her and turns over. At a long step as at a short one the
            // roll carries on from where it was — a few degrees a step at most, never a jump to
            // where a balance solved afresh would put her — and once past her beam ends she never
            // comes back toward upright: she comes to rest far over, alike at both steps.
            List<double> rests = new List<double>();
            foreach (double seconds in new[] { 0.05, 10.0 })
            {
                SeaPhysics sea = Sea();
                sea.StepMax = seconds;
                BoxBarge barge = new BoxBarge(40.0, 10.0, 6.0, 3.0, 6.0);
                barge.SectionLength = 2.0;
                SinkStepper stepper = new SinkStepper(barge.Structure(), new HitDamage(), sea);
                FloodState state = stepper.Start();
                state.Rotation = Attitude.Rolled(state.Rotation, 1e-3);
                List<FloodState> kept = new List<FloodState>();
                state = Settled(stepper, state, kept);
                double turned = 0.0;
                double biggest = 0.0;
                bool past = false;
                double leastPast = double.PositiveInfinity;
                double since = 0.0;
                foreach (FloodState keptState in kept)
                {
                    double rolled = keptState.RollRate * (keptState.Seconds - since);
                    since = keptState.Seconds;
                    turned += rolled;
                    biggest = Math.Max(biggest, Math.Abs(rolled));
                    past = past || turned > Math.PI * 0.5;
                    if (past)
                    {
                        leastPast = Math.Min(leastPast, turned);
                    }
                }

                Assert.That(biggest * 180.0 / Math.PI, Is.LessThanOrEqualTo(5.0), "step " + seconds + ": no jump");
                Assert.That(
                    leastPast * 180.0 / Math.PI,
                    Is.GreaterThan(90.0),
                    "step " + seconds + ": never back past her beam ends");
                rests.Add(Math.Abs(BoxBarge.HeelDeg(state.Rotation)));
            }

            Assert.That(rests[0], Is.GreaterThan(150.0), "at rest far over");
            Assert.That(rests[0], Is.EqualTo(rests[1]).Within(1.0), "alike at a long step");
        }

        private static SeaPhysics Sea()
        {
            return SeaPhysics.LoadDefault(TestData.Root);
        }

        /// <summary>
        /// A barge stepped from a state as the bake steps her until she lies still
        /// or Settle has passed, every state kept in kept when it is given.
        /// </summary>
        private static FloodState Settled(SinkStepper stepper, FloodState state, List<FloodState>? kept = null)
        {
            while (state.Seconds < Settle)
            {
                state = stepper.Advance(state);
                kept?.Add(state);
                bool still = Math.Abs(state.HeaveRate) < BakePiece.StillRise
                    && Math.Abs(state.PitchRate) < BakePiece.StillTurn
                    && Math.Abs(state.RollRate) < BakePiece.StillTurn;
                if (still && state.Seconds > 60.0)
                {
                    break;
                }
            }

            return state;
        }
    }
}
