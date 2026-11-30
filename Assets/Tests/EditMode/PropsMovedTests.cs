using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>Whether her props' mesh must be made again (ShipDrawing.PropsMoved): only when one is drawn elsewhere or changes state.</summary>
    public class PropsMovedTests
    {
        private static List<Dictionary<string, object>> Props(params (int State, Vec3 At)[] props)
        {
            List<Dictionary<string, object>> made = new List<Dictionary<string, object>>();
            foreach ((int state, Vec3 at) in props)
            {
                made.Add(new Dictionary<string, object> { ["state"] = state, ["pos"] = at });
            }

            return made;
        }

        [Test]
        public void StillPropsAreNotMadeAgain()
        {
            List<(int State, Vec3 At)> seen = new List<(int State, Vec3 At)>();
            List<Dictionary<string, object>> still = Props((0, new Vec3(1.0, 0.0, 2.0)), (0, new Vec3(-3.0, 1.0, 0.5)));
            Assert.That(ShipDrawing.PropsMoved(still, still, 0.3f, seen), Is.True, "the first drawing makes them");
            Assert.That(ShipDrawing.PropsMoved(still, still, 0.8f, seen), Is.False, "standing still, at any moment between two ticks");

            List<Dictionary<string, object>> slid = Props((0, new Vec3(1.2, 0.0, 2.0)), (0, new Vec3(-3.0, 1.0, 0.5)));
            Assert.That(ShipDrawing.PropsMoved(still, slid, 0.5f, seen), Is.True, "one sliding is drawn where it has slid to");
            Assert.That(ShipDrawing.PropsMoved(still, slid, 0.5f, seen), Is.False, "and not again at the same moment");
            Assert.That(ShipDrawing.PropsMoved(still, slid, 0.6f, seen), Is.True, "but at a later one");

            List<Dictionary<string, object>> lost = Props((0, new Vec3(1.2, 0.0, 2.0)), ((int)PropState.PropBody.Lost, new Vec3(-3.0, 1.0, 0.5)));
            Assert.That(ShipDrawing.PropsMoved(lost, lost, 0.6f, seen), Is.True, "one lost where it stood");
            Assert.That(ShipDrawing.PropsMoved(lost, Props((0, Vec3.Zero)), 0.6f, seen), Is.True, "a different count of them");
        }

        /// <summary>A run of them answers for itself alone: one sliding outside it leaves it as it was.</summary>
        [Test]
        public void ARunOfThemAnswersForItsOwn()
        {
            List<(int State, Vec3 At)> first = new List<(int State, Vec3 At)>();
            List<(int State, Vec3 At)> second = new List<(int State, Vec3 At)>();
            List<Dictionary<string, object>> still = Props((0, new Vec3(1.0, 0.0, 2.0)), (0, new Vec3(-3.0, 1.0, 0.5)), (0, new Vec3(4.0, 1.0, 0.5)));
            Assert.That(ShipDrawing.PropsMoved(still, still, 0.5f, first, 0, 2), Is.True);
            Assert.That(ShipDrawing.PropsMoved(still, still, 0.5f, second, 2, 3), Is.True);
            Assert.That(first, Has.Count.EqualTo(2));
            Assert.That(second, Has.Count.EqualTo(1));

            List<Dictionary<string, object>> slid = Props((0, new Vec3(1.0, 0.0, 2.0)), (0, new Vec3(-3.0, 1.0, 0.5)), (0, new Vec3(4.5, 1.0, 0.5)));
            Assert.That(ShipDrawing.PropsMoved(still, slid, 0.5f, first, 0, 2), Is.False, "the first run stood still");
            Assert.That(ShipDrawing.PropsMoved(still, slid, 0.5f, second, 2, 3), Is.True, "the last one slid");
        }
    }
}
