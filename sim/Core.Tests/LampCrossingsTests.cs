using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_lamp_crossings.gd, test for test. #112: a
    /// cell's lamps are presentation — they short as its water reaches them, and say so — and
    /// never steer the physics. A barge whose hold has lamps, baked beside the same barge
    /// whose hold has none, steps through the same states to the same end: only the hold's
    /// SHORTED differs, placed inside the step whose water passed its lamps. Her generator's
    /// room keeps its lamps in both, and her generator its thresholds, which the bake still
    /// lands on — they gate her pumps.
    /// </summary>
    public class LampCrossingsTests
    {
        /// <summary>
        /// The hold: its lamps hang the sea's lamp_drop under its ceiling, which stands this
        /// far over her waterline.
        /// </summary>
        private const double HoldCeiling = 0.5;

        [Test]
        public void ALampNeverChangesTheBake()
        {
            SeaPhysics sea = TestData.Sea();
            SinkBake dark = Baked(Barge(false), sea);
            SinkBake lit = Baked(Barge(true), sea);
            double shorted = ShortedAt(lit, "hold");
            Assert.That(shorted, Is.GreaterThan(0.0), "the hold's water reaches its lamps");
            Assert.That(ShortedAt(dark, "hold"), Is.EqualTo(-1.0), "a hold without lamps never shorts");
            Assert.That(ShortedAt(lit, "engine_room"), Is.GreaterThan(0.0), "the engine room's lamps short in the lit one");
            Assert.That(lit.Times(), Is.EqualTo(dark.Times()), "the same steps");
            Assert.That(lit.Rotations(), Is.EqualTo(dark.Rotations()), "the same attitudes");
            Assert.That(lit.Seas(), Is.EqualTo(dark.Seas()), "the same sea up her");
            Assert.That(lit.Waters(), Is.EqualTo(dark.Waters()), "the same water in every cell");
            Assert.That(lit.Heads(), Is.EqualTo(dark.Heads()), "the same heads in every cell");
            Assert.That(lit.End(), Is.EqualTo(dark.End()), "the same end");
            Assert.That(lit.GoneAt(), Is.EqualTo(dark.GoneAt()), "gone at the same second");
            Assert.That(Others(lit, "hold"), Is.EqualTo(Others(dark, "hold")), "every other event alike");
        }

        [Test]
        public void ALampShortsInsideTheStepThatReachedIt()
        {
            // The hold's lamps stand lamp_drop under its ceiling's middle: the step before the
            // event stands under them, the step after at or past them.
            SeaPhysics sea = TestData.Sea();
            ShipStructure structure = Barge(true);
            SinkBake bake = Baked(structure, sea);
            double shorted = ShortedAt(bake, "hold");
            List<double> times = bake.Times();
            int after = 1;
            while (after < times.Count && times[after] < shorted)
            {
                after += 1;
            }

            Assert.That(after, Is.LessThan(times.Count), "a step ends at or after it");
            Assert.That(shorted, Is.GreaterThan(times[after - 1]), "after the step's start");
            Assert.That(shorted <= times[after], Is.True, "by the step's end");
            int cell = structure.CellNamed("hold");
            FloodCell hold = structure.Cells[cell];
            Vec3 lamp = new Vec3(
                (hold.Low.X + hold.High.X) * 0.5, hold.High.Y - sea.LampDrop, (hold.Low.Z + hold.High.Z) * 0.5);
            List<double> gaps = new List<double>();
            foreach (int state in new[] { after - 1, after })
            {
                double[] up = Attitude.Up(bake.Rotations().GetRange(state * 9, 9).ToArray());
                double height = (up[0] * lamp.X) + (up[1] * lamp.Y) + (up[2] * lamp.Z);
                gaps.Add(height - bake.Heads()[(state * bake.Cells()) + cell]);
            }

            Assert.That(gaps[0], Is.GreaterThan(SinkFailures.Reached), "under its lamps before the step");
            Assert.That(gaps[1] <= SinkFailures.Reached, Is.True, "at or past them after it");

            // The timeline keeps the state ending that step — at its microsecond — the hold dark
            // from it.
            SinkTimeline timeline = bake.Timeline();
            int frame = timeline.FrameAt(times[after] + 1e-6);
            Assert.That(timeline.Times[frame], Is.EqualTo(times[after]).Within(1e-6), "the step's end kept");
            Assert.That(timeline.Lit(frame, cell), Is.EqualTo((int)ShipPower.Power.Dark), "the hold dark there");
            Assert.That(timeline.Lit(frame - 1, cell), Is.Not.EqualTo((int)ShipPower.Power.Dark), "and lit before it");

            // Kept for the light it changes, not for its fit: however loose the compaction, the
            // state survives.
            SinkTimeline loose = SinkTimeline.Made(bake, 1000.0, 180.0, 1000.0);
            int kept = loose.FrameAt(times[after] + 1e-6);
            Assert.That(loose.Times[kept], Is.EqualTo(times[after]).Within(1e-6), "kept however loose the fit");
            Assert.That(loose.Lit(kept, cell), Is.EqualTo((int)ShipPower.Power.Dark), "the hold dark there too");
        }

        /// <summary>
        /// A barge holed in her engine room aft and her hold forward, her generator aft, its
        /// emergency power lighting both for an hour; the hold with lamps — a room in it — or
        /// none.
        /// </summary>
        private static ShipStructure Barge(bool litHold)
        {
            BoxBarge barge = new BoxBarge(40.0, 10.0, 8.0, 3.0, 3.0);
            barge.SectionLength = 2.0;
            FloodCell engine = barge.Cell("engine_room", new Vec3(-15.0, -3.0, -5.0), new Vec3(-5.0, 1.0, 5.0));
            engine.Rooms = new List<string> { "engine room" };
            FloodCell hold = barge.Cell("hold", new Vec3(5.0, -3.0, -5.0), new Vec3(15.0, HoldCeiling, 5.0));
            if (litHold)
            {
                hold.Rooms = new List<string> { "hold" };
            }

            barge.Hole("engine_room", new Vec3(-10.0, -3.0, 0.0), 0.02, true);
            barge.Vent("engine_room", new Vec3(-10.0, 1.0, 0.0), 0.5);
            barge.Hole("hold", new Vec3(10.0, -3.0, 2.0), 0.05, true);
            barge.Vent("hold", new Vec3(10.0, HoldCeiling, 0.0), 0.5);
            ShipFitting generator = new ShipFitting();
            generator.Kind = ShipFitting.FittingKind.Generator;
            generator.Name = "generator";
            generator.Cell = "engine_room";
            generator.Base = new Vec3(-10.0, -3.0, 2.0);
            generator.DrownsAt = 0.5;
            generator.ListLimitDeg = 25.0;
            generator.TrimLimitDeg = 12.0;
            generator.RecoversDeg = 3.0;
            generator.EmergencyMinutes = 60.0;
            generator.EmergencyCells = new List<string> { "engine_room", "hold" };
            barge.Fittings.Add(generator);
            return barge.Structure();
        }

        private static SinkBake Baked(ShipStructure structure, SeaPhysics sea)
        {
            SinkBake bake = new SinkBake(new SinkStepper(structure, new HitDamage(), sea), sea, 3600.0);
            bake.Run(SinkBake.EveryStep);
            return bake;
        }

        /// <summary>A bake's events but the SHORTED ones naming a cell, as text.</summary>
        private static List<string> Others(SinkBake bake, string cell)
        {
            List<string> found = new List<string>();
            foreach (SinkTimeline.Event happened in bake.Events())
            {
                if (happened.Kind == SinkTimeline.EventKind.Shorted && happened.Name == cell)
                {
                    continue;
                }

                found.Add(
                    happened.Seconds.ToString("R", CultureInfo.InvariantCulture) + " " + (int)happened.Kind + " "
                    + happened.Name + " " + happened.Piece);
            }

            return found;
        }

        private static double ShortedAt(SinkBake bake, string cell)
        {
            foreach (SinkTimeline.Event happened in bake.Events())
            {
                if (happened.Kind == SinkTimeline.EventKind.Shorted && happened.Name == cell)
                {
                    return happened.Seconds;
                }
            }

            return -1.0;
        }
    }
}
