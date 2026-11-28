using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_furniture.gd, test for test. Furniture among
    /// her props (PropKind, Hazards): a dining table and a chair are crates of kinds of their
    /// own — lifted by the water only at a draft of their own and riding that deep, afloat
    /// aboard rather than lost, giving way to a body walking into them, a chair harmless and
    /// with no lid — and no shove sends a prop faster than itself.
    /// </summary>
    public class FurnitureTests
    {
        [Test]
        public void AKindOfFurnitureIsChecked()
        {
            PropKind kind = new PropKind();
            kind.Lid = true;
            kind.GivesWay = true;
            Assert.That(
                kind.Problems(), Does.Contain("prop kind: only a solid one has a lid, gives way or is harmless"));
            kind.Solid = true;
            kind.Radius = 0.5;
            kind.Height = 0.75;
            kind.Draft = 0.8;
            Assert.That(
                kind.Problems(), Does.Contain("prop kind: a draft is 0 or more, and no deeper than its height"));
            kind.Draft = 0.6;
            Assert.That(kind.Problems(), Is.Empty);
            PropKinds kinds = new PropKinds(TestData.Root);
            foreach (string name in new[] { "dining_table", "dining_chair" })
            {
                Assert.That(kinds.Named(name)!.Problems(), Is.Empty, name);
            }
        }

        [Test]
        public void AnAgroundSlackAsDeepAsTheWaterThatLiftsCargoIsRefused()
        {
            BrawlRules rules = TestData.Rules();
            rules.CrateAgroundSlack = rules.CrateLiftDepth;
            Assert.That(
                rules.Problems(), Does.Contain("brawl rules: crate_aground_slack must be less than crate_lift_depth"));
        }

        private const int Shove = InputFrame.Shove;

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        private static PropKind Kind(string name)
        {
            return new PropKinds(TestData.Root).Named(name)!;
        }

        /// <summary>
        /// The sea from the flat deck's edge rising so many metres over it in some seconds,
        /// then held.
        /// </summary>
        private static SinkScenario Rising(double metres, double seconds)
        {
            double edge = TestData.Layout("flat_deck").Freeboard;
            return TestData.ScenarioOf(
                new[] { new[] { 0.0, edge, 0.0, 0.0 }, new[] { seconds, edge + metres, 0.0, 0.0 } });
        }

        /// <summary>The water over a point as a sim's last step had it.</summary>
        private static double Water(MatchSim sim, Vec3 point)
        {
            return sim.Schedule.PoseAt(sim.State.Tick - 1).WaterHeight(point);
        }

        /// <summary>
        /// The flat deck carrying some props, with a roof so many metres over the deck from x
        /// -2 to 2 across her beam — none when it is not given: test data.
        /// </summary>
        private static ShipLayout Laid(List<ShipProp> props, double roof = -1.0)
        {
            ShipLayout layout = TestData.Crated(props);
            if (roof >= 0.0)
            {
                ShipPlatform over = new ShipPlatform();
                over.Name = "roof";
                over.Area = new Rect2(-2.0, -4.0, 4.0, 8.0);
                over.Height = roof;
                layout.Platforms.Add(over);
            }

            return layout;
        }

        private static ShipLayout Laid(ShipProp prop)
        {
            return Laid(new List<ShipProp> { prop });
        }

        /// <summary>
        /// A match on a layout under a sinking, its one seat standing dry on the roof (Laid) so
        /// many metres up, so the match goes on however deep the deck floods.
        /// </summary>
        private static MatchSim KeptDry(SinkScenario sinking, ShipLayout layout, double roof)
        {
            MatchSim sim = Sims.Sim(1, sinking, layout);
            Sims.Place(sim, 0, new Vec3(1.5, roof, 3.5));
            return sim;
        }

        /// <summary>
        /// How fast a prop of a sim slides at its fastest over so many ticks from seat 0
        /// pressing Shove for one of them and letting go.
        /// </summary>
        private static double Shoved(MatchSim sim, int prop, int ticks)
        {
            double fastest = 0.0;
            for (int tick = 0; tick < ticks; tick++)
            {
                int buttons = tick == 0 ? Shove : 0;
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, buttons));
                Vec3 vel = sim.State.Props[prop].Vel;
                fastest = SimMath.Max(fastest, SimMath.RoundToSingle(new Vec2(vel.X, vel.Z).Held().Length()));
            }

            return fastest;
        }

        [Test]
        public void ATableStandsInTheWaterUntilItFloats()
        {
            Vec3 at = new Vec3(-8.0, 0.0, 0.0);
            MatchSim sim = KeptDry(Rising(1.2, 12.0), Laid(new List<ShipProp> { Sims.Table(at) }, 2.5), 2.5);
            PropState table = sim.State.Props[0];
            double draft = Kind("dining_table").Draft;
            Assert.That(
                draft, Is.GreaterThan(Rules().CrateLiftDepth), "a table rides deeper than cargo is lifted at");
            Sims.Step(sim, Ticks.FromSeconds(5.0));
            Assert.That(Water(sim, at), Is.InRange(Rules().CrateLiftDepth, draft), "deep enough to lift cargo");
            Assert.That(table.Body, Is.EqualTo(PropState.PropBody.Grounded), "the table still stands");
            Assert.That(table.Pos.Y, Is.EqualTo(0.0));
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(2.5));
            Assert.That(table.Body, Is.EqualTo(PropState.PropBody.Floating), "lifted once its draft is under water");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropAfloat).Count, Is.EqualTo(1));
            Assert.That(table.Pos.Y, Is.EqualTo(Water(sim, at) - draft).Within(0.0001), "riding its draft deep");
        }

        /// <summary>
        /// The sea over the flat deck risen to a chair's draft in 4 s, wavering 4 mm either
        /// side of it — as a room's water does while she pitches — until so many seconds, then
        /// fallen so far under the draft a second later and back at it a second after.
        /// </summary>
        private static SinkScenario Wavering(double until, double fall)
        {
            double edge = TestData.Layout("flat_deck").Freeboard;
            double draft = Kind("dining_chair").Draft;
            List<double[]> rows = new List<double[]>
            {
                new[] { 0.0, edge, 0.0, 0.0 }, new[] { 4.0, edge + draft + 0.004, 0.0, 0.0 },
            };
            double at = 4.2;
            bool under = true;
            while (at < until)
            {
                rows.Add(new[] { at, edge + draft + (under ? -0.004 : 0.004), 0.0, 0.0 });
                under = !under;
                at += 0.2;
            }

            rows.Add(new[] { until + 1.0, edge + draft - fall, 0.0, 0.0 });
            rows.Add(new[] { until + 2.0, edge + draft + 0.004, 0.0, 0.0 });
            return TestData.ScenarioOf(rows.ToArray());
        }

        [Test]
        public void AChairAfloatInWaterWaveringAtItsDraftIsAnnouncedOnce()
        {
            Vec3 at = new Vec3(-8.0, 0.0, 0.0);
            double slack = Rules().CrateAgroundSlack;
            MatchSim sim = KeptDry(
                Wavering(10.0, slack * 2.0), Laid(new List<ShipProp> { Sims.Chair(at) }, 2.5), 2.5);
            PropState chair = sim.State.Props[0];
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(4.1));
            Assert.That(chair.Body, Is.EqualTo(PropState.PropBody.Floating), "lifted as the water reached its draft");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropAfloat).Count, Is.EqualTo(1));
            double lowest = chair.Pos.Y;
            double highest = chair.Pos.Y;
            int stood = 0;
            int again = 0;
            int ticks = Ticks.FromSeconds(5.9);
            for (int tick = 0; tick < ticks; tick++)
            {
                again += Sims.Of(Sims.Step(sim), SimEvent.EventKind.PropAfloat).Count;
                stood += chair.Body == PropState.PropBody.Floating ? 0 : 1;
                lowest = SimMath.Min(lowest, chair.Pos.Y);
                highest = SimMath.Max(highest, chair.Pos.Y);
            }

            Assert.That(again, Is.EqualTo(0), "not announced again while it stays afloat");
            Assert.That(stood, Is.EqualTo(0), "afloat all along, never set down and lifted by turns");
            Assert.That(highest - lowest, Is.LessThan(0.01), "its height steady");
            Sims.Step(sim, Ticks.FromSeconds(1.0));
            Assert.That(
                chair.Body, Is.EqualTo(PropState.PropBody.Grounded), "set down once the water fell well short");
            Assert.That(chair.Pos.Y, Is.EqualTo(0.0));
            events = Sims.Step(sim, Ticks.FromSeconds(1.0));
            Assert.That(chair.Body, Is.EqualTo(PropState.PropBody.Floating), "and lifted again at its draft");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropAfloat).Count, Is.EqualTo(1));
        }

        [Test]
        public void FurnitureAfloatRidesPressedUnderARoofWhereCargoIsLost()
        {
            List<ShipProp> props = new List<ShipProp>
            {
                Sims.Table(new Vec3(0.0, 0.0, -1.5)), TestData.Crate(new Vec3(0.0, 0.0, 1.5)),
            };
            double roof = 1.2;
            MatchSim sim = KeptDry(Rising(1.1, 6.0), Laid(props, roof), roof);
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(7.0));
            Assert.That(Water(sim, Vec3.Zero), Is.EqualTo(1.1).Within(0.0001));
            PropState table = sim.State.Props[0];
            PropState crate = sim.State.Props[1];
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Lost), "cargo is lost as its lid meets the roof");
            Assert.That(table.Body, Is.EqualTo(PropState.PropBody.Floating), "a table is kept afloat");
            double height = Kind("dining_table").Height;
            Assert.That(table.Pos.Y, Is.EqualTo(roof - height).Within(0.0001), "pressed under the roof");
            List<SimEvent> lost = Sims.Of(events, SimEvent.EventKind.PropLost);
            Assert.That(lost.Count, Is.EqualTo(1));
            Assert.That(lost[0].Prop, Is.EqualTo(1));
        }

        [Test]
        public void FurnitureFallingIntoTheWaterComesDownAfloatWhereCargoIsLost()
        {
            List<ShipProp> props = new List<ShipProp>
            {
                Sims.Chair(new Vec3(-4.0, 0.0, 0.0)), TestData.Crate(new Vec3(4.0, 0.0, 0.0)),
            };
            MatchSim sim = KeptDry(Rising(0.8, 1.0), Laid(props, 2.5), 2.5);
            Sims.Step(sim, Ticks.FromSeconds(2.0));
            foreach (PropState crate in sim.State.Props)
            {
                crate.Body = PropState.PropBody.Airborne;
                crate.Pos = crate.Pos.WithY(3.0);
                crate.Vel = Vec3.Zero;
                crate.Surface = Surfaces.None;
            }

            Sims.Step(sim, Ticks.FromSeconds(1.5));
            PropState chair = sim.State.Props[0];
            Assert.That(chair.Body, Is.EqualTo(PropState.PropBody.Floating), "the chair comes down afloat");
            double draft = Kind("dining_chair").Draft;
            Assert.That(chair.Pos.Y, Is.EqualTo(Water(sim, chair.Pos) - draft).Within(0.0001));
            Assert.That(sim.State.Props[1].Body, Is.EqualTo(PropState.PropBody.Lost), "the crate goes into the sea");
        }

        [Test]
        public void AWalkerPushesAChairBeforeItAndLeansOnCargo()
        {
            MatchSim pushing = Sims.Sim(1, null, Laid(Sims.Chair(new Vec3(0.0, 0.0, 0.0))));
            Sims.Place(pushing, 0, new Vec3(-1.0, 0.0, 0.0));
            Sims.Step(pushing, Sims.Frame(0, new Vec2(1.0, 0.0)), Ticks.Rate);
            PropState pushed = pushing.State.Props[0];
            Assert.That(pushed.Pos.X, Is.GreaterThan(2.0), "the chair goes on before the body");
            Assert.That(pushing.State.Seats[0].Pos.X, Is.GreaterThan(1.0), "and the body after it");
            Assert.That(pushed.Pos.Z, Is.EqualTo(0.0).Within(0.0001), "straight on");

            MatchSim leaning = Sims.Sim(1, null, Laid(TestData.Crate(new Vec3(0.0, 0.0, 0.0))));
            Sims.Place(leaning, 0, new Vec3(-1.0, 0.0, 0.0));
            Sims.Step(leaning, Sims.Frame(0, new Vec2(1.0, 0.0)), Ticks.Rate);
            Assert.That(
                leaning.State.Props[0].Pos, Is.EqualTo(Vec3.Zero), "a laden crate does not give to a walk");
            double reach = leaning.Config.Ship.Props[0].Radius + Rules().BodyRadius;
            Assert.That(leaning.State.Seats[0].Pos.X, Is.EqualTo(-reach).Within(0.01), "the body leans on it");
        }

        [Test]
        public void AShoveSendsALightPropNoFasterThanItself()
        {
            MatchSim sim = Sims.Sim(1, null, Laid(Sims.Chair(new Vec3(0.9, 0.0, 0.0))));
            Sims.Place(sim, 0, Vec3.Zero);
            double fastest = Shoved(sim, 0, Ticks.Rate);
            double knockback = Rules().Knockback;
            double light = Rules().BodyMass / sim.Config.Ship.Props[0].Mass;
            Assert.That(
                light, Is.GreaterThan(1.0), "lighter than a body: by the masses alone it would fly off faster");
            Assert.That(fastest, Is.LessThanOrEqualTo(knockback + 0.0001), "never faster than the shove");
            Assert.That(fastest, Is.GreaterThan(knockback * 0.8), "but sent at about its speed");

            MatchSim heavy = Sims.Sim(1, null, Laid(TestData.Crate(new Vec3(1.0, 0.0, 0.0))));
            Sims.Place(heavy, 0, Vec3.Zero);
            double sent = Shoved(heavy, 0, Ticks.Rate);
            double weighed = knockback * Rules().BodyMass / heavy.Config.Ship.Props[0].Mass;
            Assert.That(sent, Is.EqualTo(weighed).Within(0.0001), "a laden crate still by the two masses");
        }

        /// <summary>A Godot Vector2 times a number: each of its floats times the number's float.</summary>
        private static Vec2 Times(Vec2 vector, double scale)
        {
            return (vector * SimMath.RoundToSingle(scale)).Held();
        }

        /// <summary>A Godot Vector2 over a number: each of its floats over the number's float.</summary>
        private static Vec2 Over(Vec2 vector, double divisor)
        {
            return (vector / SimMath.RoundToSingle(divisor)).Held();
        }

        /// <summary>
        /// A platform's goldens hold its matches to the bit: a crate heavier than a body is
        /// sent as it always was, the shove's speed times the body's mass over the crate's in
        /// that order — the weight worked out first rounds apart for some shoves. The vectors
        /// of the Godot test are worked here as its 32-bit ones are (Times, Over).
        /// </summary>
        [Test]
        public void ALadenCrateIsSentToTheBitAsBeforeFurniture()
        {
            MatchSim sim = Sims.Sim(1, null, Laid(TestData.Crate(new Vec3(1.0, 0.0, 0.0))));
            Hazards hazards = new Hazards(sim.Config, sim.Surfaces);
            double body = Rules().BodyMass;
            double mass = sim.Config.Ship.Props[0].Mass;
            double speed = Rules().Knockback;
            Assert.That(mass, Is.GreaterThan(body), "laden");
            Vec2 direction = Vec2.Right;
            for (int degrees = 0; degrees < 360; degrees++)
            {
                direction = Vec2.Right.Rotated(SimMath.DegToRad(degrees + 0.5)).Held();
                if (Over(Times(Times(direction, speed), body), mass) != Times(Times(direction, speed), body / mass))
                {
                    break;
                }
            }

            Assert.That(
                Over(Times(Times(direction, speed), body), mass),
                Is.Not.EqualTo(Times(Times(direction, speed), body / mass)),
                "one apart");
            hazards.Shove(sim.State, new ShoveResolver.Hit(0, 1, direction), 1, speed, 0);
            Vec3 vel = sim.State.Props[0].Vel;
            Assert.That(
                new Vec2(vel.X, vel.Z).Held(), Is.EqualTo(Over(Times(Times(direction, speed), body), mass)));
        }

        [Test]
        public void AChairRunningIntoABodyNeverStaggersItAsATableDoes()
        {
            foreach (string kind in new[] { "dining_chair", "dining_table" })
            {
                Vec3 start = new Vec3(-1.8, 0.0, 0.0);
                ShipProp prop = kind == "dining_chair" ? Sims.Chair(start) : Sims.Table(start);
                MatchSim sim = Sims.Sim(1, null, Laid(prop));
                Sims.Place(sim, 0, Vec3.Zero);
                sim.State.Props[0].Vel = new Vec3(6.0, 0.0, 0.0);
                List<SimEvent> events = Sims.Step(sim, Ticks.Rate / 2);
                PlayerState body = sim.State.Seats[0];
                if (kind == "dining_chair")
                {
                    Assert.That(Sims.Of(events, SimEvent.EventKind.PropHit), Is.Empty, "a chair hits nobody");
                    Assert.That(body.StaggerTicks, Is.EqualTo(0), "nor staggers anyone");
                    Assert.That(body.Pos.X, Is.GreaterThan(0.001), "it nudges the body");
                }
                else
                {
                    Assert.That(
                        Sims.Of(events, SimEvent.EventKind.PropHit).Count, Is.EqualTo(1), "a table hits the body");
                }
            }
        }

        [Test]
        public void ATableHasALidToStandOnAndAChairNone()
        {
            List<ShipProp> props = new List<ShipProp>
            {
                Sims.Table(new Vec3(-3.0, 0.0, 0.0)), Sims.Chair(new Vec3(3.0, 0.0, 0.0)),
            };
            MatchSim sim = Sims.Sim(1, null, Laid(props));
            Sims.Place(sim, 0, new Vec3(10.0, 0.0, 0.0));
            Sims.Step(sim);
            double step = Rules().StepHeight;
            int lids = sim.Surfaces.Count();
            Vec3 tableTop = new Vec3(-3.0, props[0].Height, 0.0).Held();
            Assert.That(sim.Surfaces.Under(tableTop, step), Is.EqualTo(lids), "a body stands on the table");
            Assert.That(sim.Surfaces.Landing((tableTop + Vec3.Up).Held()), Is.EqualTo(lids), "and lands on it");
            Vec3 chairTop = new Vec3(3.0, props[1].Height, 0.0).Held();
            Assert.That(
                sim.Surfaces.Under(chairTop, step), Is.EqualTo(Surfaces.None), "nothing to stand on over a chair");
            Assert.That(sim.Surfaces.Landing((chairTop + Vec3.Up).Held()), Is.EqualTo(0), "a fall goes on to the deck");
            List<Surfaces.Contact> held = sim.Surfaces.ObstacleContacts(new Vec3(2.5, 0.0, 0.0), 0.4, 1.7, step);
            Assert.That(held.Count, Is.EqualTo(1), "but the chair holds a body back");
            Assert.That(held[0].Prop, Is.EqualTo(1));
        }
    }
}
