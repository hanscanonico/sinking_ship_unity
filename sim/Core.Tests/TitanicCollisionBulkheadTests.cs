using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_collision_bulkhead.gd. Bulkhead A,
    /// her collision bulkhead, stands whole on the plates (#565). Under F deck her floors stop
    /// at it: forward of it the chain locker, the stores in her eyes and the peak tank wait for
    /// a floor of hers to stand on. On G deck it was cut at their faces and then left open
    /// where they stood, 3.07 m into the greasers' quarters and 1.57 m into the leading
    /// firemen's, and on the orlop and the lower orlop into No. 1 hold: doorways onto nothing.
    /// A body in any of those rooms pressing forward stays aft of A, held by its wall.
    /// Left out: test_a_body_in_her_rooms_on_a_stays_aft_of_it waits for MatchSim. The Godot
    /// suite asks a match's Surfaces of her doorways; MatchSim is not ported, so here they are
    /// her layout's own, honouring a level pose with her props stood where she carries them.
    /// </summary>
    public class TitanicCollisionBulkheadTests
    {
        /// <summary>Bulkhead A's after face (gen_titanic.py's BX["A"] on a 1/128 m grid).</summary>
        private const double BulkheadA = 115.8125;

        private static readonly string[] RoomsOnA =
        {
            "greasers' quarters, G deck, aft of A",
            "leading firemen's quarters",
            "No. 1 hold, orlop",
            "No. 1 hold, lower orlop",
        };

        private ShipLayout _layout = null!;
        private Surfaces _surfaces = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
            _surfaces = TestData.Surfaces(_layout);
            ShipPose level = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            _surfaces.Honour(level, new List<int>(), PropState.FromLayout(_layout));
        }

        /// <summary>The room of a name whose forward side stands on A.</summary>
        private ShipRoom? RoomOnA(string roomName)
        {
            foreach (ShipRoom room in _layout.Rooms)
            {
                if (room.Name == roomName && SimMath.IsEqualApprox(room.Area.End.X, BulkheadA))
                {
                    return room;
                }
            }

            return null;
        }

        [Test]
        public void HerRoomsOnAHaveNoDoorwayThroughIt()
        {
            BrawlRules rules = TestData.Rules();
            foreach (string roomName in RoomsOnA)
            {
                ShipRoom? room = RoomOnA(roomName);
                Assert.That(room, Is.Not.Null, roomName + " ends on A");
                if (room == null)
                {
                    continue;
                }

                foreach (ShipRoom.Door door in room.Doors(_surfaces, rules.CrawlHeight, rules.StepHeight))
                {
                    Assert.That(
                        SimMath.IsEqualApprox(door.Middle().X, BulkheadA),
                        Is.False,
                        roomName + ": a doorway on A at " + TestData.Text(door.Middle()));
                }
            }
        }
    }
}
