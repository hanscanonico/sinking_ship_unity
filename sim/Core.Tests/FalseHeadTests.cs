using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_false_head.gd. A wall gives way to the
    /// water's true push (SinkFailures). A cell's head over its ceiling is water past its box
    /// on the thin surface there, so a slip of a few m³ reads as metres of head: true only
    /// where a surface somewhere in her stands that high to drive it.
    /// </summary>
    public class FalseHeadTests
    {
        private const double CollapseHead = 3.0;

        /// <summary>
        /// Three tanks over the barge's sea, which stands at 0: "tall" beside "wet" beside "dry",
        /// a shut door between wet and dry, up from their floor. Each tank 10 × 10 m.
        /// </summary>
        private const double Floor = 1.0;
        private const double Ceiling = 3.0;
        private const double TallCeiling = 12.0;

        /// <summary>A slip of wet's: 5 m³ over its 200, on its 1 m² of thin surface.</summary>
        private const double Wet = 205.0;

        /// <summary>A room higher up her, dry: its floor over wet's ceiling and the door's collapse head.</summary>
        private const double LoftFloor = 6.0;
        private const double LoftCeiling = 8.0;

        [Test]
        public void ASlipPastTheBoxBurstsNothing()
        {
            SinkStepper stepper = Stepper();
            FloodState state = stepper.Start();
            state.Water[0] = Wet;
            Assert.That(stepper.Head(0, Wet), Is.GreaterThan(Floor + CollapseHead), "it reads over the door's head");
            Assert.That(Bursts(stepper, state), Is.False, "yet nothing drives it: the door holds");
        }

        [Test]
        public void AFullCellASurfaceStandsOverStillBursts()
        {
            SinkStepper stepper = Stepper();
            FloodState state = stepper.Start();
            state.Water[0] = Wet;

            // Tall's surface over wet's head: the same head is true now.
            state.Water[2] = 900.0;
            Assert.That(stepper.Head(2, 900.0), Is.GreaterThan(stepper.Head(0, Wet)), "a surface higher still");
            Assert.That(Bursts(stepper, state), Is.True, "the door gives way");
        }

        [Test]
        public void ADryRoomsFloorIsNoSurfaceToDriveASlip()
        {
            SinkStepper stepper = Stepper();
            FloodState state = stepper.Start();
            state.Water[0] = Wet;
            Assert.That(LoftFloor, Is.GreaterThan(Floor + CollapseHead), "the loft's floor stands over the door's head");
            Assert.That(stepper.Head(3, 0.0), Is.LessThan(stepper.CeilingOf(3)), "dry, it reads its floor");
            Assert.That(Bursts(stepper, state), Is.False, "no water there, so nothing drives the slip");
        }

        [Test]
        public void APocketPushesNoHigherThanAnythingDrivesIt()
        {
            SinkStepper stepper = Stepper();
            Squeeze(stepper);
            FloodState state = stepper.Start();
            state.Water[0] = 100.0;
            Assert.That(Bursts(stepper, state), Is.False, "over the sea, its water alone stands there");
        }

        [Test]
        public void APocketUnderTheSeaPushesAsFarAsTheSeaDoes()
        {
            SinkStepper stepper = Stepper();
            Squeeze(stepper);
            FloodState state = stepper.Start();
            state.Water[0] = 100.0;
            state.Sea = Floor + CollapseHead + 1.0;
            Assert.That(Bursts(stepper, state), Is.True, "the sea truly stands that high: the door gives way");
        }

        private static SinkStepper Stepper()
        {
            BoxBarge barge = new BoxBarge(1000.0, 1000.0, 40.0, 20.0, 10.0);
            barge.SectionLength = 250.0;
            barge.Cell("wet", new Vec3(0.0, Floor, 0.0), new Vec3(10.0, Ceiling, 10.0));
            barge.Cell("dry", new Vec3(10.0, Floor, 0.0), new Vec3(20.0, Ceiling, 10.0));
            barge.Cell("tall", new Vec3(-10.0, Floor, 0.0), new Vec3(0.0, TallCeiling, 10.0));
            barge.Cell("loft", new Vec3(0.0, LoftFloor, 0.0), new Vec3(10.0, LoftCeiling, 10.0));
            ShipOpening door = new ShipOpening();
            door.Name = "door";
            door.Kind = ShipOpening.OpeningKind.Door;
            door.Joins = new List<string> { "wet", "dry" };
            door.Centre = new Vec3(10.0, Floor + 1.0, 5.0);
            door.Size = new Vec3(0.0, 2.0, 1.0);
            door.Starts = ShipOpening.OpeningStart.Shut;
            door.CollapseHead = CollapseHead;
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            sea.Attitude = false;
            sea.Air = false;
            barge.Openings.Add(door);
            return new SinkStepper(barge.Structure(), new HitDamage(), sea);
        }

        /// <summary>
        /// Puts a squeezed pocket in the place of the failures' air, as the Godot test sets the
        /// failures' own _air: the field is private here, so it is reached by its name.
        /// </summary>
        private static void Squeeze(SinkStepper stepper)
        {
            FieldInfo? air = typeof(SinkFailures).GetField("_air", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(air, Is.Not.Null, "SinkFailures keeps its air in _air");
            air!.SetValue(stepper.Failures(), new SqueezedPocket(SeaPhysics.LoadDefault(TestData.Root)));
        }

        /// <summary>Whether the door has given way at a state, its heads worked out from its water.</summary>
        private static bool Bursts(SinkStepper stepper, FloodState state)
        {
            for (int cell = 0; cell < state.Water.Length; cell++)
            {
                state.Heads[cell] = stepper.Head(cell, state.Water[cell]);
            }

            stepper.Pressures(state);
            FloodState next = state.Copy();
            stepper.Failures()!.Follow(state, next, 1.0, stepper);
            return next.Opened[stepper.OpeningNames().IndexOf("door")] >= SinkFailures.GaveWay;
        }

        /// <summary>A pocket squeezed past anything that drives it: wet's air reading Push m of sea.</summary>
        private sealed class SqueezedPocket : SinkAir
        {
            private const double Push = 50.0;

            public SqueezedPocket(SeaPhysics sea)
                : base(sea)
            {
            }

            public override double Lift(int cell, int other, double[] heads)
            {
                return cell == 0 ? Push : 0.0;
            }
        }
    }
}
