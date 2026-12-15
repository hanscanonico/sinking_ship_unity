using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_flights.gd. Her flights narrower than
    /// a body (#566). Four of the Titanic's flights are 0.75 m wide and a body is 0.8 m across,
    /// so a body on one is pressed against both its sides at once: the decks' edges either side
    /// stand over its feet. On ramp 52, the engineers' ladder from E deck down to F, E deck's
    /// side is two pieces meeting at x -46.6875, and the end of one held a body against the
    /// flight as a corner would: a bot pressing down it stayed there for the whole of #491's
    /// sample's row 9, and most bodies pressing along it either way, or along the flight from
    /// F deck down to G at x 72.4, stopped at such a seam. A body pressing along every flight
    /// narrower than itself, down or up, from off its end, square or to one side, its stick a
    /// little across, comes off the far end.
    /// </summary>
    [Category("Long")]
    public class TitanicFlightsTests
    {
        /// <summary>
        /// How far off a flight's end a body sets out, how far to one side of its middle line,
        /// and how far across its stick presses for each metre along.
        /// </summary>
        private const double SetOut = 0.6;
        private static readonly double[] Aside = { -0.2, 0.0, 0.2 };
        private static readonly double[] PressedAcross = { -0.05, 0.0, 0.05 };

        /// <summary>
        /// Off the far end: its middle this far past the end, its feet at that end's height,
        /// within this many seconds of setting out.
        /// </summary>
        private const double Past = 0.45;
        private const double Seconds = 3.0;

        /// <summary>
        /// Ramp 52's side where the bot stood (#566): pressed south of its middle by the
        /// squeeze, just down from the seam, pressing down the flight.
        /// </summary>
        private static readonly Vec2 ByTheSeam = BoxBarge.Held(new Vec2(-46.87, -10.01));
        private static readonly Vec2 DownRamp52 = BoxBarge.Held(new Vec2(0.99, 0.01));
        private static readonly Vec3 SeamProbe = BoxBarge.Held(new Vec3(-46.9, -6.45, -9.95));

        private ShipLayout _layout = null!;
        private MatchSim _sim = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
            SinkScenario sinking = TestData.Scenario("titanic_open_sea").Copy();
            sinking.Hit = null;
            sinking.ExplicitHit = null;

            // Unstruck, a lone seat would outlast her at its first tick: held level, as calm is.
            sinking.Keyframes = TestData.Calm().Keyframes;
            MatchConfig config = TestData.Config(1, sinking, 1, _layout);
            config.CountdownTicks = 0;
            _sim = MatchSim.Create(config);
        }

        /// <summary>
        /// Seconds a body set at a point, pressing a stick, takes to stand Past beyond finish
        /// along a way, its feet at that end's height; infinity if not within Seconds.
        /// </summary>
        private double Through(Vec3 at, Vec2 stick, Vec3 finish, Vec2 along)
        {
            Sims.Place(_sim, 0, at, 0.0);
            PlayerState body = _sim.State.Seats[0];
            InputFrame frame = Sims.Frame(0, stick, 0, SimMath.RadToDeg(stick.Angle()));
            int ticks = Ticks.FromSeconds(Seconds);
            for (int tick = 0; tick < ticks; tick++)
            {
                Sims.Step(_sim, frame);
                double beyond = BoxBarge.Held(
                    BoxBarge.Held(new Vec2(body.Pos.X, body.Pos.Z)) - BoxBarge.Held(new Vec2(finish.X, finish.Z)))
                    .Dot(along);
                if (beyond > Past && SimMath.Abs(body.Pos.Y - finish.Y) < 0.05)
                {
                    return (tick + 1) * Ticks.SecondsPerTick;
                }
            }

            return double.PositiveInfinity;
        }

        [Test]
        public void ABodyPressesAlongEveryFlightNarrowerThanItselfBothWays()
        {
            BrawlRules rules = TestData.Rules();
            int narrow = 0;
            List<string> stuck = new List<string>();
            for (int index = 0; index < _layout.Ramps.Count; index++)
            {
                ShipRamp ramp = _layout.Ramps[index];
                bool xAxis = ramp.Axis == ShipRamp.RampAxis.X;
                double width = xAxis ? ramp.Area.Size.Y : ramp.Area.Size.X;
                if (width >= rules.BodyRadius * 2.0)
                {
                    continue;
                }

                narrow += 1;
                Vec2 across = xAxis ? Vec2.Down : Vec2.Right;
                int high = ramp.StartHeight > ramp.EndHeight ? 0 : 1;
                foreach (int from in new[] { high, 1 - high })
                {
                    Vec3 start = ramp.EndPoint(from);
                    Vec3 finish = ramp.EndPoint(1 - from);
                    Vec2 along = BoxBarge.Held(
                        BoxBarge.Held(new Vec2(finish.X - start.X, finish.Z - start.Z)).Normalized());
                    foreach (double aside in Aside)
                    {
                        foreach (double pressed in PressedAcross)
                        {
                            Vec2 off = BoxBarge.Held(
                                BoxBarge.Held(
                                    BoxBarge.Held(new Vec2(start.X, start.Z)) - BoxBarge.Held(along * SetOut))
                                + BoxBarge.Held(across * aside));
                            Vec2 stick = BoxBarge.Held(
                                BoxBarge.Held(along + BoxBarge.Held(across * pressed)).Normalized());
                            double took = Through(
                                BoxBarge.Held(new Vec3(off.X, start.Y, off.Y)), stick, finish, along);
                            if (double.IsPositiveInfinity(took))
                            {
                                stuck.Add(
                                    "ramp " + index + " " + (from == high ? "down" : "up") + " from "
                                    + TestData.Text(off) + ", pressing " + TestData.Text(stick) + ": held at "
                                    + TestData.Text(_sim.State.Seats[0].Pos));
                            }
                        }
                    }
                }
            }

            Assert.That(narrow, Is.EqualTo(4), "her flights narrower than a body");
            Assert.That(stuck, Is.Empty, "every one passed both ways");
        }

        [Test]
        public void ABodyPressedAgainstRamp52SSideByItsSeamGoesOnDown()
        {
            // (Ramp 52 on #566's layout: found where it stands, as her flights' indices move.)
            ShipRamp? ramp = null;
            foreach (ShipRamp each in _layout.Ramps)
            {
                if (ramp == null && each.Area.HasPoint(ByTheSeam))
                {
                    ramp = each;
                }
            }

            Assert.That(ramp, Is.Not.Null, "the engineers' ladder stands by the seam");
            if (ramp == null)
            {
                return;
            }

            Vec3 at = BoxBarge.Held(new Vec3(ByTheSeam.X, ramp.HeightAt(ByTheSeam.X, ByTheSeam.Y), ByTheSeam.Y));
            Vec3 finish = ramp.EndPoint(1);
            double took = Through(at, BoxBarge.Held(DownRamp52.Normalized()), finish, Vec2.Right);
            Assert.That(took, Is.LessThan(1.5), "down onto F deck");

            // E deck's two pieces beside the flight hold it square off their one edge.
            BrawlRules rules = TestData.Rules();
            List<Surfaces.Contact> held = _sim.Surfaces.ObstacleContacts(
                SeamProbe, rules.BodyRadius, rules.BodyHeight, rules.StepHeight);
            Assert.That(held.Count, Is.EqualTo(1), "held once");
            if (held.Count == 1)
            {
                Assert.That(held[0].Normal.IsEqualApprox(new Vec2(0, 1)), Is.True, "square off the side");
            }
        }
    }
}
