using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_prop_walls.gd, test for test. A body a crate
    /// runs into or presses on is held by her walls as a walking or shoved one is: the crate
    /// never puts it into a wall, so it never comes out of the wall's far side — and the crate
    /// stops against it as against the wall, given no speed by what the wall holds back.
    /// </summary>
    public class PropWallsTests
    {
        /// <summary>The wall: a thin bulkhead across the flat deck, its near face at WallX.</summary>
        private const double WallX = 2.0;
        private const double WallThick = 0.2;

        /// <summary>
        /// A second wall, for a corner: along the deck up to the first, its near face at CornerZ.
        /// </summary>
        private const double CornerZ = 1.0;

        /// <summary>What no rounding of a contact reaches across.</summary>
        private const double Tolerance = 0.001;

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        private static double CrateRadius()
        {
            return TestData.Crate(Vec3.Zero).Radius;
        }

        private static ShipBlocker Wall(Rect2 area)
        {
            ShipBlocker wall = new ShipBlocker();
            wall.Area = area;
            wall.Top = 2.3;
            return wall;
        }

        /// <summary>
        /// The flat deck with the wall across it — and, cornered, the second wall making a
        /// corner with it — one crate at a point, trimmed slopeDeg down toward the wall and
        /// heeled heelDeg along it, and seat 0 standing against the wall's near face at seatZ.
        /// </summary>
        private static MatchSim AgainstTheWall(
            Vec3 crateAt, double slopeDeg, double heelDeg = 0.0, double seatZ = 0.0, bool cornered = false)
        {
            List<ShipBlocker> blockers = new List<ShipBlocker> { Wall(new Rect2(WallX, -2.0, WallThick, 4.0)) };
            if (cornered)
            {
                blockers.Add(Wall(new Rect2(WallX - 4.0, CornerZ, 4.0, WallThick)));
            }

            ShipLayout layout = TestData.Layout("flat_deck");
            layout.Blockers = blockers;
            List<ShipProp> crates = new List<ShipProp> { TestData.Crate(crateAt) };
            MatchSim sim = Sims.Sim(1, Sims.Tilted(slopeDeg, heelDeg), TestData.Crated(crates, layout));
            Sims.Place(sim, 0, new Vec3(WallX - Rules().BodyRadius, 0.0, seatZ));
            return sim;
        }

        /// <summary>
        /// Steps a sim so many ticks, seat 0 idle, asserting after each that the seat is on the
        /// wall's near side and no further into it than Tolerance — and, cornered, the same of
        /// the second wall. Returns the events.
        /// </summary>
        private static List<SimEvent> HeldThrough(MatchSim sim, int ticks, bool cornered = false)
        {
            PlayerState player = sim.State.Seats[0];
            double nearest = WallX - Rules().BodyRadius;
            double nearestZ = cornered ? CornerZ - Rules().BodyRadius : double.PositiveInfinity;
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < ticks; tick++)
            {
                events.AddRange(Sims.Step(sim));
                if (player.Pos.X > nearest + Tolerance || player.Pos.Z > nearestZ + Tolerance)
                {
                    Assert.Fail(
                        "tick " + tick + ": the seat at (" + SimText.Fixed(player.Pos.X, 3) + ", "
                        + SimText.Fixed(player.Pos.Z, 3) + ") is in a wall, or past it (held at "
                        + SimText.Fixed(nearest, 3) + ", " + nearestZ + ")");
                    break;
                }
            }

            return events;
        }

        [Test]
        public void ACrateSHitKnocksNoBodyThroughAWall()
        {
            BrawlRules rules = Rules();
            MatchSim sim = AgainstTheWall(new Vec3(WallX - 2.5, 0.0, 0.0), 12.0);
            PropState crate = sim.State.Props[0];
            crate.Vel = new Vec3(rules.CrateImpactSpeed + 2.0, 0.0, 0.0).Held();
            List<SimEvent> events = HeldThrough(sim, 4 * Ticks.Rate);
            List<SimEvent> hits = Sims.Of(events, SimEvent.EventKind.PropHit);
            Assert.That(hits, Is.Not.Empty, "the crate hits the seat");
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Pos.X, Is.EqualTo(WallX - rules.BodyRadius).Within(Tolerance), "held by the wall");
            Assert.That(
                crate.Pos.X,
                Is.LessThanOrEqualTo(player.Pos.X - rules.BodyRadius - CrateRadius() + Tolerance),
                "and the crate is held by the seat");
        }

        [Test]
        public void ACrateSHitKnocksNoBodyInTheAirThroughAWall()
        {
            BrawlRules rules = Rules();
            double reach = rules.BodyRadius + CrateRadius();
            double at = WallX - rules.BodyRadius;
            MatchSim sim = AgainstTheWall(new Vec3(at - reach - 0.3, 0.0, 0.0), 12.0);

            // The seat falling by the wall, the crate reaching it before it lands.
            Sims.Fly(sim, 0, new Vec3(at, 0.25, 0.0), Vec3.Zero);
            sim.State.Props[0].Vel = new Vec3(rules.CrateImpactSpeed + 2.0, 0.0, 0.0).Held();
            List<SimEvent> events = HeldThrough(sim, 2 * Ticks.Rate);
            List<SimEvent.EventKind> kinds = events.ConvertAll(simEvent => simEvent.Kind);
            int hit = kinds.IndexOf(SimEvent.EventKind.PropHit);
            Assert.That(hit, Is.Not.EqualTo(-1), "the crate hits the seat");
            Assert.That(hit, Is.LessThan(kinds.IndexOf(SimEvent.EventKind.Landed)), "before it lands");
            Assert.That(sim.State.Seats[0].Pos.X, Is.EqualTo(at).Within(Tolerance), "held by the wall");
        }

        [Test]
        public void ACratePressingABodyOnAWallPutsItIntoNone()
        {
            BrawlRules rules = Rules();
            double reach = rules.BodyRadius + CrateRadius();

            // The crate starts touching the seat, and her heel leans it on: a push, never a hit.
            MatchSim sim = AgainstTheWall(new Vec3(WallX - rules.BodyRadius - reach, 0.0, 0.0), 12.0);
            List<SimEvent> events = HeldThrough(sim, 4 * Ticks.Rate);
            List<SimEvent> hits = Sims.Of(events, SimEvent.EventKind.PropHit);
            Assert.That(hits, Is.Empty, "a push, no hit");
            PlayerState player = sim.State.Seats[0];
            PropState crate = sim.State.Props[0];
            Assert.That(player.Pos.X, Is.EqualTo(WallX - rules.BodyRadius).Within(Tolerance), "held by the wall");
            Assert.That(
                crate.Pos.X, Is.LessThanOrEqualTo(player.Pos.X - reach + Tolerance), "the crate held by the seat");
            Assert.That(crate.Vel.X, Is.EqualTo(0.0).Within(Tolerance), "and stopped, as against the wall");
        }

        [Test]
        public void ACratePressingABodyIntoACornerPutsItThroughNeitherWall()
        {
            BrawlRules rules = Rules();
            double reach = rules.BodyRadius + CrateRadius();
            Vec3 corner = new Vec3(WallX - rules.BodyRadius, 0.0, CornerZ - rules.BodyRadius).Held();

            // The crate touching the seat from the open quarter, her trim and her heel leaning it on.
            Vec3 crateAt = (corner - (new Vec3(1.0, 0.0, 1.0).Normalized().Held() * reach).Held()).Held();
            MatchSim sim = AgainstTheWall(crateAt, 12.0, 12.0, corner.Z, true);
            HeldThrough(sim, 4 * Ticks.Rate, true);
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Pos.X, Is.EqualTo(corner.X).Within(Tolerance), "held by the one wall");
            Assert.That(player.Pos.Z, Is.EqualTo(corner.Z).Within(Tolerance), "and by the other");
        }

        [Test]
        public void ACrateStillPushesABodyAlongAWall()
        {
            BrawlRules rules = Rules();
            double reach = rules.BodyRadius + CrateRadius();
            double at = WallX - rules.BodyRadius;

            // The crate behind the seat along the wall, her heel leaning it on, the seat's side
            // touching the wall all the way.
            MatchSim sim = AgainstTheWall(new Vec3(at, 0.0, -1.0 - reach), 0.0, 12.0, -1.0);
            HeldThrough(sim, 2 * Ticks.Rate);
            PlayerState player = sim.State.Seats[0];
            PropState crate = sim.State.Props[0];
            Assert.That(player.Pos.Z, Is.GreaterThan(-1.0 + 0.2), "pushed on along the wall");
            Assert.That(crate.Pos.Z, Is.GreaterThan(-1.0 - reach + 0.2), "the crate going on behind it");
        }

        /// <summary>
        /// What the wall takes of a body's speed is no speed of the crate's: the seat is sent
        /// as a shove sends it (MatchSim) — staggered, its speed held through the hit-stop —
        /// along the wall toward the side the crate leans on it from, and into the wall.
        /// </summary>
        [Test]
        public void ABodySentAlongTheWallAtTheCratePressingItThrowsNoCrate()
        {
            BrawlRules rules = Rules();
            double reach = rules.BodyRadius + CrateRadius();
            Vec3 from = new Vec3(SimMath.Cos(SimMath.DegToRad(35.0)), 0.0, SimMath.Sin(SimMath.DegToRad(35.0))).Held();
            Vec3 seatAt = new Vec3(WallX - rules.BodyRadius, 0.0, 0.0).Held();
            MatchSim sim = AgainstTheWall((seatAt - (from * reach).Held()).Held(), 12.0);
            HeldThrough(sim, 3);
            PlayerState player = sim.State.Seats[0];
            PropState crate = sim.State.Props[0];
            player.StaggerTicks = Ticks.FromSeconds(rules.Stagger);
            Vec3 along = new Vec3(SimMath.Sin(SimMath.DegToRad(30.0)), 0.0, -SimMath.Cos(SimMath.DegToRad(30.0))).Held();
            player.Freeze((along * rules.Knockback).Held(), Ticks.FromSeconds(rules.Hitstop));
            double fastest = 0.0;
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                HeldThrough(sim, 1);
                fastest = SimMath.Max(fastest, BoxBarge.Held(new Vec2(new Vec2(crate.Vel.X, crate.Vel.Z).Length(), 0.0)).X);
            }

            Assert.That(fastest, Is.LessThan(rules.CrateImpactSpeed), "the crate is thrown at nobody");
        }
    }
}
