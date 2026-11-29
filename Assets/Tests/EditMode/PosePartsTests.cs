using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>PoseParts: she is whole until she stands in more than her whole self, whatever pieces she will break into.</summary>
    public class PosePartsTests
    {
        private static ShipPose Pose() => new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);

        [Test]
        public void AHullThatNeverBreaksIsWhole()
        {
            Assert.That(PoseParts.Whole(Pose()), Is.True);
        }

        [Test]
        public void AHullThatWillBreakIsWholeUntilItParts()
        {
            // The Titanic's poses carry her three pieces from the first tick (the bug: her water went unheard all match).
            ShipPose pose = Pose();
            pose.Pieces = new List<ShipPose> { pose, Pose(), Pose() };
            Assert.That(PoseParts.Whole(pose), Is.True, "before she parts");
            pose.Standing = new[] { 1, 2 };
            Assert.That(PoseParts.Whole(pose), Is.False, "once she has");
        }
    }
}
