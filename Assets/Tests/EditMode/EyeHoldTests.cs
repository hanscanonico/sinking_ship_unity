using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>A seat's eye, leaning off its body's upright on a listing ship, stays short of the wall the body stands against (EyeHold; the Godot game's test_eye_hold).</summary>
    public sealed class EyeHoldTests
    {
        private const double Eye = 1.6;
        private const double Wall = 2.0;
        private const double BodyRadius = 0.4;

        /// <summary>A deck with one wall along z, its near face at x = Wall.</summary>
        private static Surfaces Walled()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            ShipPlatform deck = new ShipPlatform();
            deck.Area = new Rect2(-10.0, -6.0, 20.0, 12.0);
            layout.Platforms = new List<ShipPlatform> { deck };
            ShipBlocker wall = new ShipBlocker();
            wall.Area = new Rect2(Wall, -6.0, 0.2, 12.0);
            wall.Top = 2.5;
            layout.Blockers = new List<ShipBlocker> { wall };
            layout.Spawns = new List<Vec3> { Vec3.Zero };
            return new Surfaces(layout, IndexRules.LoadDefault(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"))));
        }

        private static ShipPose Level()
        {
            return new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
        }

        /// <summary>The eye of feet on a ship heeled so many degrees toward -x, in her ship space: Eye over the feet along the world's up, which leans toward +x in hers.</summary>
        private static Vec3 Leaning(Vec3 feet, double heelDeg)
        {
            double heel = heelDeg * System.Math.PI / 180.0;
            return feet + (new Vec3(System.Math.Sin(heel), System.Math.Cos(heel), 0.0) * Eye);
        }

        [Test]
        public void TheEyeOfABodyAgainstAWallStaysThisSideOfIt()
        {
            Vec3 feet = new Vec3(Wall - BodyRadius, 0.0, 0.0);
            Vec3 wanted = Leaning(feet, 17.0);
            Assert.That(wanted.X, Is.GreaterThan(Wall), "at 17° the eye leans past the body's radius, into the wall");
            Vec3 held = EyeHold.Held(Walled(), Level(), feet, wanted);
            Assert.That(held.X, Is.LessThan(Wall - EyeHold.Clearance + 0.001), "held short of the wall");
            Assert.That(held.X, Is.GreaterThan(Wall - EyeHold.Clearance - 0.02), "and no shorter than it must be");
            Assert.That(held.Y, Is.EqualTo(wanted.Y).Within(0.0001), "as high as it stood");
            Assert.That(held.Z, Is.EqualTo(wanted.Z).Within(0.0001), "along its lean only");
        }

        [Test]
        public void AnEyeJustShortOfAWallKeepsTheNearPlaneOutOfIt()
        {
            Vec3 feet = new Vec3(Wall - 0.5, 0.0, 0.0);
            Vec3 wanted = Leaning(feet, 17.0);
            Assert.That(wanted.X, Is.LessThan(Wall), "short of the wall");
            Assert.That(wanted.X, Is.GreaterThan(Wall - EyeHold.Clearance), "but nearer than the clearance");
            Vec3 held = EyeHold.Held(Walled(), Level(), feet, wanted);
            Assert.That(held.X, Is.LessThan(Wall - EyeHold.Clearance + 0.001));
        }

        [Test]
        public void AnEyeWithNothingNearStandsWhereItLeans()
        {
            Surfaces walled = Walled();
            Vec3 open = new Vec3(-3.0, 0.0, 0.0);
            Assert.That(EyeHold.Held(walled, Level(), open, Leaning(open, 17.0)), Is.EqualTo(Leaning(open, 17.0)));
            // Leaning away from the wall it stands against.
            Vec3 feet = new Vec3(Wall - BodyRadius, 0.0, 0.0);
            Assert.That(EyeHold.Held(walled, Level(), feet, Leaning(feet, -17.0)), Is.EqualTo(Leaning(feet, -17.0)));
            // Upright, on a level ship.
            Assert.That(EyeHold.Held(walled, Level(), feet, Leaning(feet, 0.0)), Is.EqualTo(Leaning(feet, 0.0)));
        }

        [Test]
        public void ALungingFigureAtAWallStandsBackSoItsHeadIsThisSideOfIt()
        {
            // A shove's lunge: the crown 0.9 m ahead of feet held the body's radius off the wall.
            Vec3 feet = new Vec3(Wall - BodyRadius, 0.0, 0.0);
            Vec3 crown = feet + new Vec3(0.9, 1.3, 0.0);
            double back = EyeHold.CrownBack(Walled(), Level(), feet, crown);
            Assert.That(crown.X - back, Is.LessThan(Wall - EyeHold.CrownClearance + 0.01), "its crown held short of the wall");
            Assert.That(crown.X - back, Is.GreaterThan(Wall - EyeHold.CrownClearance - 0.02), "and no further back than it must be");
            Assert.That(back, Is.LessThanOrEqualTo(0.9), "never back past its feet");
        }

        [Test]
        public void AFigureClearOfAWallOrUprightStandsWhereItIs()
        {
            Surfaces walled = Walled();
            Vec3 open = new Vec3(-3.0, 0.0, 0.0);
            Assert.That(EyeHold.CrownBack(walled, Level(), open, open + new Vec3(0.9, 1.3, 0.0)), Is.EqualTo(0.0), "lunging at nothing");
            Vec3 feet = new Vec3(Wall - BodyRadius, 0.0, 0.0);
            Assert.That(EyeHold.CrownBack(walled, Level(), feet, feet + new Vec3(-0.9, 1.3, 0.0)), Is.EqualTo(0.0), "lunging away from the wall");
            Assert.That(EyeHold.CrownBack(walled, Level(), feet, feet + new Vec3(0.15, 1.7, 0.0)), Is.EqualTo(0.0), "a lean within the body's radius is not asked about");
        }

        [Test]
        public void TheStandBackGrowsWithTheLeanWithoutAJump()
        {
            Surfaces walled = Walled();
            Vec3 feet = new Vec3(Wall - BodyRadius, 0.0, 0.0);
            double last = 0.0;
            for (double lean = 0.2; lean <= 0.95; lean += 0.05)
            {
                double back = EyeHold.CrownBack(walled, Level(), feet, feet + new Vec3(lean, 1.4, 0.0));
                Assert.That(back, Is.GreaterThanOrEqualTo(last - 1e-9), "more lean, as far back or further");
                Assert.That(back - last, Is.LessThan(0.08), "a step of lean never jumps the figure back");
                last = back;
            }
        }

        [Test]
        public void AnEyeOverTheWallsTopLeansOverIt()
        {
            Vec3 feet = new Vec3(Wall - BodyRadius, 1.5, 0.0);
            Vec3 wanted = Leaning(feet, 17.0);
            Assert.That(EyeHold.Held(Walled(), Level(), feet, wanted), Is.EqualTo(wanted));
        }
    }
}
