using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>The eyes' kick and shake (ViewKick): the Godot game's test_view_kick.</summary>
    public class ViewKickTests
    {
        private static Dictionary<string, object> Snapshot(params (Vec3 Pos, double ShoveFacing)[] seats)
        {
            List<Dictionary<string, object>> entries = new List<Dictionary<string, object>>();
            foreach ((Vec3 pos, double facing) in seats)
            {
                entries.Add(new Dictionary<string, object> { { "pos", pos }, { "shove_facing", facing } });
            }

            return new Dictionary<string, object> { { "seats", entries } };
        }

        private static SimEvent Shove(int shover, int target)
        {
            return new SimEvent(SimEvent.EventKind.ShoveLanded, 10, shover) { Target = target };
        }

        private static ViewKick Watching(int seat, Dictionary<string, object> snapshot)
        {
            ViewKick kick = new ViewKick();
            kick.Follow(snapshot, new List<SimEvent>(), seat, 0.0);
            return kick;
        }

        [Test]
        public void ALandedShoveKicksTheViewAndItSettles()
        {
            Dictionary<string, object> snapshot = Snapshot((Vec3.Zero, 0.0), (Vec3.Zero, 0.0));
            ViewKick kick = Watching(0, snapshot);
            kick.Follow(snapshot, new List<SimEvent> { Shove(0, 1) }, 0, 0.0);
            kick.Advance(ViewKick.KickRise);
            Assert.That(kick.Offset().x, Is.EqualTo(-ViewKick.LandDeg * Mathf.Deg2Rad).Within(1e-6), "a nod forward at its peak");
            kick.Advance(ViewKick.KickSeconds);
            Assert.That(kick.Offset(), Is.EqualTo(Vector3.zero), "settled to nothing");
            Assert.That(kick.Turn(), Is.EqualTo(Quaternion.identity));
        }

        [Test]
        public void TakingAShoveTipsTheViewTheWayItIsSent()
        {
            // Shoved from behind, along the look: tipped forward, down.
            Dictionary<string, object> snapshot = Snapshot((Vec3.Zero, 0.0), (Vec3.Zero, 0.0));
            ViewKick kick = Watching(0, snapshot);
            kick.Follow(snapshot, new List<SimEvent> { Shove(1, 0) }, 0, 0.0);
            kick.Advance(ViewKick.KickRise);
            Assert.That(kick.Offset().x, Is.EqualTo(-ViewKick.TakeDeg * Mathf.Deg2Rad).Within(1e-6));
            Assert.That(kick.Offset().z, Is.EqualTo(0f).Within(1e-6));

            // Shoved toward starboard, a quarter turn round from the look: rolled that way.
            snapshot = Snapshot((Vec3.Zero, 0.0), (Vec3.Zero, System.Math.PI / 2.0));
            kick.Follow(snapshot, new List<SimEvent> { Shove(1, 0) }, 0, 0.0);
            kick.Advance(ViewKick.KickRise);
            Assert.That(kick.Offset().x, Is.EqualTo(0f).Within(1e-6));
            Assert.That(kick.Offset().z, Is.EqualTo(-ViewKick.TakeDeg * Mathf.Deg2Rad).Within(1e-6));
        }

        [Test]
        public void BeingBowledOverTipsTheViewTheWayItIsSent()
        {
            // The body that ran into it stands aft of it: it is sent forward.
            Dictionary<string, object> snapshot = Snapshot((new Vec3(1.0, 0.0, 0.0), 0.0), (Vec3.Zero, 0.0));
            ViewKick kick = Watching(0, snapshot);
            kick.Follow(snapshot, new List<SimEvent> { new SimEvent(SimEvent.EventKind.Bowled, 10, 0) { Target = 1 } }, 0, 0.0);
            kick.Advance(ViewKick.KickRise);
            Assert.That(kick.Offset().x, Is.EqualTo(-ViewKick.TakeDeg * Mathf.Deg2Rad).Within(1e-6));
        }

        [Test]
        public void ViewKickZeroTurnsItOff()
        {
            Dictionary<string, object> snapshot = Snapshot((Vec3.Zero, 0.0), (Vec3.Zero, 0.0));
            ViewKick kick = Watching(0, snapshot);
            kick.Strength = 0f;
            kick.Follow(snapshot, new List<SimEvent> { Shove(0, 1), new SimEvent(SimEvent.EventKind.Holed, 10, -1) }, 0, 0.0);
            for (int frame = 0; frame < 20; frame++)
            {
                kick.Advance(1f / 60f);
                Assert.That(kick.Offset(), Is.EqualTo(Vector3.zero));
            }
        }

        [Test]
        public void ALurchShakeIsSmallAndOverWithinHalfASecond()
        {
            ViewKick kick = new ViewKick();
            kick.Shake(SimEvent.EventKind.ShipLurched);
            float most = 0f;
            for (float age = 0f; age < 0.5f; age += 1f / 120f)
            {
                kick.Advance(1f / 120f);
                Vector3 offset = kick.Offset();
                most = Mathf.Max(most, Mathf.Abs(offset.x), Mathf.Abs(offset.y), Mathf.Abs(offset.z));
            }

            Assert.That(most, Is.GreaterThan(0f), "it shook");
            Assert.That(most, Is.LessThanOrEqualTo(ViewKick.ShakeDeg * Mathf.Deg2Rad), "never past its strongest");
            Assert.That(kick.Offset(), Is.EqualTo(Vector3.zero), "and is over");
        }

        [Test]
        public void SwitchingSeatsNeverKicks()
        {
            Dictionary<string, object> snapshot = Snapshot((Vec3.Zero, 0.0), (Vec3.Zero, 0.0));
            ViewKick kick = Watching(0, snapshot);
            kick.Follow(snapshot, new List<SimEvent> { Shove(0, 1) }, 1, 0.0);
            kick.Advance(ViewKick.KickRise);
            Assert.That(kick.Offset(), Is.EqualTo(Vector3.zero), "the tick it switches to seat 1, whose shove it took");
        }
    }
}
