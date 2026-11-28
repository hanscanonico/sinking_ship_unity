using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_saloons.gd, test for test. Her
    /// laid saloons (tools/gen_titanic.py): every dining table a prop with a chair at each
    /// quarter facing it, and as she sails nothing of her furniture stands in anything —
    /// another piece, a wall, a blocker, a railing — nor on a seat's start, so every piece
    /// starts at rest where it is laid.
    /// The props she starts with are TestData.PropStates', PropState.from_layout coming with
    /// the match's state.
    /// </summary>
    public class TitanicSaloonsTests
    {
        private ShipLayout _layout = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
        }

        private List<int> Of(string kind)
        {
            List<int> found = new List<int>();
            for (int index = 0; index < _layout.Props.Count; index++)
            {
                if (_layout.Props[index].Kind == kind)
                {
                    found.Add(index);
                }
            }

            return found;
        }

        [Test]
        public void EveryLaidTableHasAChairAtEachQuarterFacingIt()
        {
            List<int> tables = Of("dining_table");
            List<int> chairs = Of("dining_chair");
            Assert.That(tables.Count, Is.GreaterThan(90), "her dining saloons and restaurant are laid");
            Assert.That(chairs.Count, Is.EqualTo(tables.Count * 4));
            PropKinds kinds = new PropKinds(TestData.Root);
            double reach = kinds.Named("dining_table")!.Radius + kinds.Named("dining_chair")!.Radius;
            HashSet<int> seated = new HashSet<int>();
            foreach (int table in tables)
            {
                Vec3 at = _layout.Props[table].Pos;
                int around = 0;
                foreach (int chair in chairs)
                {
                    Vec3 pos = _layout.Props[chair].Pos;
                    Vec2 off = new Vec2(at.X - pos.X, at.Z - pos.Z).Held();
                    if (SimMath.Abs(pos.Y - at.Y) > 0.001 || SimMath.RoundToSingle(off.Length()) > reach + 0.1)
                    {
                        continue;
                    }

                    around += 1;
                    seated.Add(chair);
                    double facing = SimMath.DegToRad(_layout.Props[chair].FacingDeg);
                    Assert.That(
                        Vec2.FromAngle(facing).Held().Dot(off.Normalized().Held()), Is.GreaterThan(0.999), "it faces its table");
                }

                Assert.That(around, Is.EqualTo(4), "four chairs at table " + table);
            }

            Assert.That(seated.Count, Is.EqualTo(chairs.Count), "every chair is at a table");
        }

        [Test]
        public void NoPieceOfFurnitureStandsInAnythingOrOnAStart()
        {
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = TestData.Surfaces(_layout);
            ShipPose calm = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            surfaces.Honour(calm, new List<int>(), TestData.PropStates(_layout));
            for (int index = 0; index < _layout.Props.Count; index++)
            {
                ShipProp prop = _layout.Props[index];
                if (prop.Railing != -1)
                {
                    continue;
                }

                int floor = surfaces.Under(prop.Pos, rules.StepHeight, index);
                Assert.That(floor, Is.Not.EqualTo(Surfaces.None), "prop " + index + " stands on her deck");
                List<Surfaces.Contact> held = surfaces.ObstacleContacts(
                    prop.Pos, prop.Radius, prop.Height, rules.StepHeight, index);
                Assert.That(
                    held.Count, Is.EqualTo(0), "prop " + index + " at " + TestData.Text(prop.Pos) + " stands in nothing");
                Assert.That(
                    surfaces.RailContacts(prop.Pos, prop.Radius, floor, rules.StepHeight, rules.RailingHeight).Count,
                    Is.EqualTo(0));
                foreach (Vec3 spawn in _layout.Spawns)
                {
                    double apart = SimMath.RoundToSingle(new Vec2(spawn.X - prop.Pos.X, spawn.Z - prop.Pos.Z).Held().Length());
                    if (SimMath.Abs(spawn.Y - prop.Pos.Y) < rules.StepHeight)
                    {
                        Assert.That(
                            apart, Is.GreaterThan(prop.Radius + rules.BodyRadius), "prop " + index + " clear of a start");
                    }
                }
            }
        }
    }
}
