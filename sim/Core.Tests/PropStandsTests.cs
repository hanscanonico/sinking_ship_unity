using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_prop_stands.gd, test for test. Where her
    /// solid props stand, on a grid (PropStands): asked about a point, it answers with every
    /// prop whose circle's box, Slack wider, reaches it — exactly those, in index order,
    /// however the props are spread over its cells, moved between them, taken off or off the
    /// grid — and so with every prop a question rounding the point finds.
    /// The props a match starts with are TestData.PropStates', PropState.from_layout coming
    /// with the match's state.
    /// </summary>
    public class PropStandsTests
    {
        private const int Count = 120;
        private static readonly Rect2 Area = new Rect2(-20.0, -6.0, 40.0, 12.0);

        /// <summary>So many crates of every size the grid meets, spread over Area by an rng.</summary>
        private static ShipLayout Layout(SimRng rng, int count)
        {
            List<ShipProp> props = new List<ShipProp>();
            for (int index = 0; index < count; index++)
            {
                ShipProp crate = TestData.Crate(Vec3.Zero);
                crate.Radius = rng.RandfRange(0.2, 0.6);
                double x = rng.RandfRange(Area.Position.X, Area.End.X);
                double z = rng.RandfRange(Area.Position.Y, Area.End.Y);
                crate.Pos = new Vec3(x, 0.0, z).Held();
                props.Add(crate);
            }

            return TestData.Crated(props);
        }

        /// <summary>
        /// Every prop of some stands standing whose circle's box, Slack wider, reaches within a
        /// reach of x, z, but one, one by one.
        /// </summary>
        private static List<int> Reaching(PropStands stands, double x, double z, double reach, int exceptProp = -1)
        {
            List<int> found = new List<int>();
            for (int prop = 0; prop < stands.Count(); prop++)
            {
                if (prop == exceptProp || stands.Gone[prop] == 1)
                {
                    continue;
                }

                Vec3 at = stands.Feet[prop];
                double within = stands.Radii[prop] + reach + PropStands.Slack;
                if (SimMath.Abs(at.X - x) <= within && SimMath.Abs(at.Z - z) <= within)
                {
                    found.Add(prop);
                }
            }

            return found;
        }

        [Test]
        public void NearFindsAPropAPointIsOnOnceRounded()
        {
            ShipProp crate = TestData.Crate(Vec3.Zero);
            crate.Radius = 0.5;
            List<ShipProp> props = new List<ShipProp> { crate };
            ShipLayout layout = TestData.Crated(props);
            PropStands stands = new PropStands(layout, Area);
            stands.StandAll(TestData.PropStates(layout));
            double x = 0.5 + 1e-8;
            Assert.That(x, Is.GreaterThan(crate.Radius), "a hair past its edge, in double precision");
            Assert.That(stands.Covers(0, x, 0.0), Is.True, "on it in single, as Surfaces asks");
            Assert.That(stands.Near(x, 0.0, 0.0), Is.EqualTo(new List<int> { 0 }), "and near() leaves it in");
        }

        [Test]
        public void NearAnswersExactlyThePropsReachingAPointInIndexOrder()
        {
            SimRng rng = new SimRng();
            rng.Seed = 273;
            ShipLayout layout = Layout(rng, Count);
            PropStands stands = new PropStands(layout, Area);
            stands.StandAll(TestData.PropStates(layout));
            for (int query = 0; query < 400; query++)
            {
                double x = rng.RandfRange(Area.Position.X - 3.0, Area.End.X + 3.0);
                double z = rng.RandfRange(Area.Position.Y - 3.0, Area.End.Y + 3.0);
                double reach = rng.RandfRange(0.0, 1.5);
                int except = rng.RandiRange(-1, Count - 1);
                List<int> expected = Reaching(stands, x, z, reach, except);
                List<int> found = stands.Near(x, z, reach, except);
                if (!Same(found, expected))
                {
                    Assert.Fail(
                        "at (" + SimText.Num(x) + ", " + SimText.Num(z) + ") within " + SimText.Num(reach) + ": ["
                        + string.Join(", ", found) + "], not [" + string.Join(", ", expected) + "]");
                    return;
                }
            }

            Assert.Pass("every answer was exact");
        }

        [Test]
        public void APropMovedTakenOrOffTheGridIsFoundWhereItStands()
        {
            SimRng rng = new SimRng();
            rng.Seed = 294;
            ShipLayout layout = Layout(rng, 3);
            PropStands stands = new PropStands(layout, Area);
            List<PropState> crates = TestData.PropStates(layout);
            stands.StandAll(crates);
            PropState moved = crates[1];
            Vec3 from = moved.Pos;
            moved.Pos = new Vec3(from.X + (PropStands.Cell * 3.0), 0.0, from.Z).Held();
            stands.Stand(moved);
            Assert.That(stands.Near(from.X, from.Z, 0.0).Contains(1), Is.False, "gone from where it stood");
            Assert.That(stands.Near(moved.Pos.X, moved.Pos.Z, 0.0).Contains(1), Is.True, "found where it went");
            moved.Pos = new Vec3(Area.End.X + 25.0, 0.0, Area.End.Y + 9.0).Held();
            stands.Stand(moved);
            Assert.That(stands.Near(moved.Pos.X, moved.Pos.Z, 0.0), Is.EqualTo(new List<int> { 1 }), "off the grid");
            moved.Body = PropState.PropBody.Held;
            stands.Stand(moved);
            Assert.That(stands.Gone[1], Is.EqualTo(1), "held, it stands nowhere");
            Assert.That(stands.Near(moved.Pos.X, moved.Pos.Z, 1.0).Contains(1), Is.False);
            List<PropState> one = new List<PropState> { crates[0] };
            stands.StandAll(one);
            Assert.That(stands.Gone, Is.EqualTo(new byte[] { 0, 1, 1 }), "only those told of stand");
            stands.Clear();
            Assert.That(stands.Gone, Is.EqualTo(new byte[] { 1, 1, 1 }));
        }

        /// <summary>Whether two lists hold the same numbers in the same order: GDScript's == on packed arrays.</summary>
        private static bool Same(List<int> a, List<int> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int index = 0; index < a.Count; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
