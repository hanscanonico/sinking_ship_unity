using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_collision_bulkhead.gd, test for test. Bulkhead A,
    /// her collision bulkhead, stands whole on the plates (#565). Under F deck her floors stop
    /// at it: forward of it the chain locker, the stores in her eyes and the peak tank wait for
    /// a floor of hers to stand on. On G deck it was cut at their faces and then left open
    /// where they stood, 3.07 m into the greasers' quarters and 1.57 m into the leading
    /// firemen's, and on the orlop and the lower orlop into No. 1 hold: doorways onto nothing.
    /// A body in any of those rooms pressing forward stays aft of A, held by its wall.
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

        /// <summary>How far aft of A a body sets out, and the ways it presses forward.</summary>
        private const double Aft = 0.8;
        private static readonly Vec2[] Presses = { new Vec2(1.0, 0.0), new Vec2(1.0, 0.3), new Vec2(1.0, -0.3) };
        private const double Seconds = 2.0;

        private ShipLayout _layout = null!;
        private MatchSim _sim = null!;
        private Surfaces _surfaces = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
            SinkScenario sinking = TestData.Scenario("titanic_open_sea").Copy();
            sinking.Hit = null;
            sinking.ExplicitHit = null;
            MatchConfig config = TestData.Config(1, sinking, 1, _layout);
            config.CountdownTicks = 0;
            _sim = MatchSim.Create(config);
            _surfaces = _sim.Surfaces;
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

        [Test]
        public void ABodyInHerRoomsOnAStaysAftOfIt()
        {
            BrawlRules rules = TestData.Rules();
            foreach (string roomName in RoomsOnA)
            {
                ShipRoom? room = RoomOnA(roomName);
                if (room == null)
                {
                    Assert.Fail(roomName + " ends on A");
                    continue;
                }

                Vec3 start = new Vec3(BulkheadA - Aft, room.FloorHeight, room.Area.GetCenter().Y).Held();
                Assert.That(
                    _sim.Surfaces.Blocked(
                        start, (start + new Vec3(Aft * 2.0, 0.0, 0.0)).Held(), rules.BodyHeight, rules.StepHeight),
                    Is.True,
                    roomName + ": A's wall stands across the way forward");
                foreach (Vec2 press in Presses)
                {
                    Sims.Place(_sim, 0, start, 0.0);
                    PlayerState body = _sim.State.Seats[0];
                    Vec2 stick = press.Held().Normalized().Held();
                    InputFrame frame = Sims.Frame(0, stick, 0, SimMath.RadToDeg(SimMath.RoundToSingle(stick.Angle())));
                    double furthest = double.NegativeInfinity;
                    int ticks = Ticks.FromSeconds(Seconds);
                    for (int tick = 0; tick < ticks; tick++)
                    {
                        Sims.Step(_sim, frame);
                        furthest = SimMath.Max(furthest, body.Pos.X);
                    }

                    Assert.That(
                        furthest,
                        Is.LessThan(BulkheadA - rules.BodyRadius + 0.01),
                        roomName + ", pressing " + TestData.Text(stick.X) + ", " + TestData.Text(stick.Y) + ": held aft of A");
                    Assert.That(
                        body.Pos.Y, Is.EqualTo(room.FloorHeight).Within(0.01), roomName + ": on its floor");
                }
            }
        }
    }
}
