using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_props.gd, test for test. The ship's loose
    /// cargo (SH10): crates slide on their own grip angle, meet the ship through Surfaces,
    /// stagger or push the brawlers they run into, take shoves, and go into the sea — and all
    /// of it is in the snapshot (D5).
    /// </summary>
    public class PropsTests
    {
        [Test]
        public void TheSteamerSCratesStandClearByTheHatch()
        {
            ShipLayout layout = TestData.Layout("steamer");
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = TestData.Surfaces(layout);

            // Her cargo: the props of hers that are crates, not her lifebuoys (#273).
            List<int> cargo = new List<int>();
            for (int index = 0; index < layout.Props.Count; index++)
            {
                if (layout.Props[index].Kind == "cargo")
                {
                    cargo.Add(index);
                }
            }

            Assert.That(cargo.Count, Is.EqualTo(4), "the hatch carries four crates");
            Rect2 hatch = new Rect2(4.0, -1.0, 4.0, 2.0);
            int onTheLid = 0;
            foreach (int index in cargo)
            {
                ShipProp prop = layout.Props[index];
                int under = surfaces.Under(prop.Pos, rules.StepHeight);
                Assert.That(under, Is.Not.EqualTo(Surfaces.None), "crate " + index + " stands on something");
                Assert.That(surfaces.HeightAt(under, prop.Pos), Is.EqualTo(prop.Pos.Y).Within(0.0001));
                List<Surfaces.Contact> contacts = surfaces.ObstacleContacts(
                    prop.Pos, prop.Radius, prop.Height, rules.StepHeight);
                Assert.That(contacts, Is.Empty, "crate " + index + " is clear of everything");
                if (hatch.HasPoint(new Vec2(prop.Pos.X, prop.Pos.Z)))
                {
                    onTheLid += 1;
                }
                else
                {
                    Assert.That(prop.Pos.Z, Is.LessThan(hatch.Position.Y), "crate " + index + " stowed to port");
                    Assert.That(prop.Pos.X, Is.GreaterThan(hatch.End.X), "forward of the hatch");
                }

                Assert.That(prop.Problems(), Is.Empty);
            }

            Assert.That(onTheLid, Is.EqualTo(2), "two on the hatch's lid");
        }

        [Test]
        public void ACrateDraftAsTallAsACrateIsRefused()
        {
            BrawlRules rules = TestData.Rules();
            ShipProp crateDef = TestData.Layout("steamer").Props[0];
            MatchConfig config = TestData.Config(1, null, 1, TestData.Layout("steamer"));
            Assert.That(config.Problems(), Is.Empty, "the shipped rules float her crates");
            rules.CrateDraft = crateDef.Height;
            config = new MatchConfig(TestData.Root, 1, 1, rules, TestData.Layout("steamer"), TestData.Calm());
            Assert.That(
                config.Problems(),
                Does.Contain("match: crate_draft must be below every crate's height"),
                "a crate floats with its top out of the water");
            rules = TestData.Rules();
            rules.CrateFloatDrag = 1.5;
            rules.CrateFloatPull = 1.5;
            rules.CrateAdriftDepth = rules.CrateLiftDepth;
            Assert.That(
                rules.Problems(),
                Is.EqualTo(
                    new List<string>
                    {
                        "brawl rules: crate_float_drag must not exceed 1",
                        "brawl rules: crate_float_pull must not exceed 1",
                        "brawl rules: crate_adrift_depth must be more than crate_lift_depth",
                    }));
            rules.CrateDraft = 0.0;
            rules.CrateFloatPull = 0.0;
            Assert.That(rules.Problems(), Does.Contain("brawl rules: crate_draft must be positive"));
            Assert.That(rules.Problems(), Does.Contain("brawl rules: crate_float_pull must be positive"));
        }

        private const int Shove = InputFrame.Shove;
        private const int Brace = InputFrame.Brace;
        private const int Jump = InputFrame.Jump;

        /// <summary>Clear of the flat deck's railing gaps on either side.</summary>
        private const double RailedX = -8.0;

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        private static ShipProp SteamerCrate()
        {
            return TestData.Layout("steamer").Props[0];
        }

        private static ShipLayout Deck()
        {
            return TestData.Layout("flat_deck");
        }

        /// <summary>
        /// A match of so many seats on the flat deck — or a layout — carrying one crate at a
        /// point, under a sinking.
        /// </summary>
        private static MatchSim OneCrate(int seats, Vec3 at, SinkScenario? sinking = null, ShipLayout? layout = null)
        {
            return Sims.Sim(seats, sinking, TestData.Crated(new List<ShipProp> { TestData.Crate(at) }, layout));
        }

        [Test]
        public void CrateHoldsBelowItsGripAngle()
        {
            double grip = SteamerCrate().GripAngleDeg;
            Assert.That(grip, Is.LessThan(Rules().GripAngleDeg), "a crate gives before a brawler does");
            Vec3 start = new Vec3(0.0, 0.0, -2.0);
            MatchSim holding = OneCrate(1, start, Sims.Tilted(0.0, grip - 1.0));
            Sims.Place(holding, 0, new Vec3(-10.0, 0.0, 0.0));
            Sims.Step(holding, 2 * Ticks.Rate);
            PropState held = holding.State.Props[0];
            Assert.That(held.Pos, Is.EqualTo(start), "below its grip angle it stays put");
            Assert.That(held.Vel, Is.EqualTo(Vec3.Zero));

            MatchSim sliding = OneCrate(1, start, Sims.Tilted(0.0, grip + 2.0));
            Sims.Place(sliding, 0, new Vec3(-10.0, 0.0, 0.0));
            Sims.Step(sliding, Ticks.Rate);
            PropState slid = sliding.State.Props[0];
            Assert.That(slid.Pos.Z, Is.GreaterThan(start.Z), "past it, it slides downhill, to starboard");
            Assert.That(slid.Vel.Z, Is.GreaterThan(0.0));
            Assert.That(slid.Body, Is.EqualTo(PropState.PropBody.Grounded));
            Assert.That(
                sliding.State.Seats[0].Pos, Is.EqualTo(new Vec3(-10.0, 0.0, 0.0)), "a brawler still holds there");
        }

        [Test]
        public void SlidingCrateStaggersABrawler()
        {
            BrawlRules rules = Rules();

            // Steep enough for the crate, not for the brawler, who stands idle in its path.
            MatchSim sim = OneCrate(1, new Vec3(0.0, 0.0, -3.5), Sims.Tilted(0.0, 12.0));
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, 1.5));
            PropState crate = sim.State.Props[0];
            PlayerState player = sim.State.Seats[0];
            List<SimEvent> hits = new List<SimEvent>();
            double closing = 0.0;
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                closing = crate.Vel.Z;
                hits = Sims.Of(Sims.Step(sim), SimEvent.EventKind.PropHit);
                if (hits.Count != 0)
                {
                    break;
                }
            }

            Assert.That(hits.Count, Is.EqualTo(1), "the crate runs into the brawler");
            Assert.That(new[] { hits[0].Seat, hits[0].Prop }, Is.EqualTo(new[] { 0, 0 }));
            Assert.That(closing, Is.GreaterThanOrEqualTo(rules.CrateImpactSpeed), "at its impact speed or more");
            Assert.That(player.StaggerTicks, Is.EqualTo(Ticks.FromSeconds(rules.Stagger)), "staggered");
            Assert.That(player.Hitstop, Is.EqualTo(Ticks.FromSeconds(rules.Hitstop)), "frozen in a hit-stop");
            Assert.That(
                Sims.Sent(player).Y, Is.EqualTo(rules.CrateKnockback).Within(0.0001), "knocked on at crate_knockback");
            Assert.That(player.LastHitCrate, Is.EqualTo(0), "the crate is what hit it");
            Assert.That(crate.Vel.Z, Is.GreaterThan(0.0), "and the crate slides on");
        }

        [Test]
        public void ShovedCrateMovesLessThanABrawler()
        {
            BrawlRules rules = Rules();
            double apart = (rules.BodyRadius * 2.0) + 0.3;
            MatchSim bodies = Sims.Sim(2);
            Sims.Place(bodies, 0, Vec3.Zero, 0.0);
            Sims.Place(bodies, 1, new Vec3(apart, 0.0, 0.0), 180.0);
            Vec3 crateAt = new Vec3(rules.BodyRadius + SteamerCrate().Radius + 0.3, 0.0, 0.0).Held();
            MatchSim cargo = OneCrate(1, crateAt);
            Sims.Place(cargo, 0, Vec3.Zero, 0.0);
            foreach (MatchSim sim in new[] { bodies, cargo })
            {
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Shove));
                Sims.Step(sim, Sims.Frame(0), 3 * Ticks.Rate);
            }

            double bodyWent = bodies.State.Seats[1].Pos.X - apart;
            PropState crate = cargo.State.Props[0];
            double crateWent = crate.Pos.X - crateAt.X;
            Assert.That(crateWent, Is.GreaterThan(0.0), "a shove moves a crate");
            Assert.That(crateWent, Is.LessThan(bodyWent), "but less far than a brawler");
            Assert.That(crate.Vel, Is.EqualTo(Vec3.Zero), "and it comes to rest");
            Assert.That(crate.ShovedBy, Is.EqualTo(0), "it remembers who shoved it");
            Assert.That(cargo.State.Seats[0].Pos.X, Is.GreaterThan(-0.5), "the shover rocks back, as off a body");
            Assert.That(cargo.State.Seats[0].Pos.X, Is.LessThan(0.0));
        }

        /// <summary>
        /// A scripted scene carries everything a crate can be in: on the flat deck in a lurch
        /// to starboard, seat 0 shoves a crate into seat 1, who freezes in the hit-stop and
        /// staggers, while a second crate slides into the starboard rail, breaks it, goes over
        /// the edge and is lost in the sea — a sim rebuilt from any of it must continue.
        /// </summary>
        [Test]
        public void CrateStateSurvivesSnapshotContinuation()
        {
            BrawlRules rules = Rules();
            List<ShipProp> crates = new List<ShipProp>
            {
                TestData.Crate(new Vec3(6.0, 0.0, -1.25)), TestData.Crate(new Vec3(RailedX, 0.0, 1.0)),
            };
            SinkScenario scenario = TestData.WithEvents(
                TestData.Calm(), new List<SinkEvent> { TestData.Lurch(0.5, 15.0) });
            MatchSim sim = Sims.Sim(3, scenario, TestData.Crated(crates));
            Sims.Place(sim, 0, new Vec3(6.0, 0.0, -2.4), 90.0);
            Sims.Place(sim, 1, new Vec3(6.0, 0.0, 0.2), -90.0);
            Sims.Place(sim, 2, new Vec3(-12.0, 0.0, -2.0), 0.0);
            System.Func<int, InputFrame?[]> scene = tick => new InputFrame?[]
            {
                Sims.Frame(0, Vec2.Zero, tick == 0 ? Shove : 0, 90.0),
                Sims.Frame(1, Vec2.Zero, 0, -90.0),
                Sims.Frame(2, Vec2.Zero, Brace, 0.0),
            };
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            for (int tick = 0; tick < 5 * Ticks.Rate; tick++)
            {
                sim.Step(scene(tick));
                played.Add(sim.Snapshot());
            }

            string[] fields =
            {
                "shoved crate", "sliding crate", "falling crate", "lost crate", "damaged railing", "crate hit",
            };
            Dictionary<string, bool> covered = new Dictionary<string, bool>();
            foreach (string field in fields)
            {
                covered[field] = false;
            }

            for (int start = 0; start < played.Count - 1; start++)
            {
                Dictionary<string, object> snapshot = played[start];
                Dictionary<string, bool> inFlight = new Dictionary<string, bool>();
                foreach (string field in fields)
                {
                    inFlight[field] = false;
                }

                inFlight["damaged railing"] = ((double[])snapshot["railing_hp"])[2] < rules.RailingHp;
                foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)snapshot["props"])
                {
                    Vec3 vel = (Vec3)entry["vel"];
                    int shovedBy = (int)entry["shoved_by"];
                    int state = (int)entry["state"];
                    inFlight["shoved crate"] |= shovedBy != -1 && vel != Vec3.Zero;
                    inFlight["sliding crate"] |= shovedBy == -1 && vel != Vec3.Zero;
                    inFlight["falling crate"] |= state == (int)PropState.PropBody.Airborne;
                    inFlight["lost crate"] |= state == (int)PropState.PropBody.Lost;
                }

                foreach (Dictionary<string, object> entry in Snapshots.Seats(snapshot))
                {
                    inFlight["crate hit"] |= (int)entry["last_hit_crate"] != -1 && (int)entry["hitstop"] > 0;
                }

                bool seen = false;
                foreach (string field in fields)
                {
                    if (inFlight[field])
                    {
                        covered[field] = true;
                        seen = true;
                    }
                }

                if (seen && !Continues(played, start, sim.Config, scene))
                {
                    return;
                }
            }

            foreach (string field in fields)
            {
                Assert.That(covered[field], Is.True, "the scene resumes from a " + field);
            }
        }

        [Test]
        public void AWallStopsACrate()
        {
            ShipBlocker wall = new ShipBlocker();
            wall.Area = new Rect2(2.0, -1.0, 0.2, 2.0);
            wall.Top = 2.0;
            ShipLayout layout = Deck();
            layout.Blockers = new List<ShipBlocker> { wall };
            MatchSim sim = OneCrate(1, new Vec3(0.0, 0.0, 0.0), Sims.Tilted(12.0, 0.0), layout);
            Sims.Place(sim, 0, new Vec3(-10.0, 0.0, -3.0));
            Sims.Step(sim, 3 * Ticks.Rate);
            PropState crate = sim.State.Props[0];
            Assert.That(crate.Pos.X, Is.EqualTo(2.0 - SteamerCrate().Radius).Within(0.0001), "against the wall");
            Assert.That(crate.Vel.X, Is.EqualTo(0.0).Within(0.0001), "with no speed into it");
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Grounded));
        }

        [Test]
        public void ACrateBreaksASpanAndGoesThroughItIntoTheSea()
        {
            BrawlRules rules = Rules();
            double edge = Deck().Platforms[0].Area.End.Y;
            MatchSim sim = OneCrate(1, new Vec3(RailedX, 0.0, edge - 1.5));
            Sims.Place(sim, 0, new Vec3(10.0, 0.0, -2.0));
            PropState crate = sim.State.Props[0];
            crate.Vel = new Vec3(0.0, 0.0, 4.0);
            List<SimEvent> events = Sims.Step(sim, 3 * Ticks.Rate);
            List<SimEvent> broke = Sims.Of(events, SimEvent.EventKind.RailingBroke);
            Assert.That(broke.Count, Is.EqualTo(1), "the span it runs into breaks");
            Assert.That(new[] { broke[0].Railing, broke[0].Prop, broke[0].Seat }, Is.EqualTo(new[] { 2, 0, -1 }));
            Assert.That(sim.State.RailingHp[2], Is.EqualTo(0.0));
            Assert.That(sim.State.RailingHp[0], Is.EqualTo(rules.RailingHp), "the others stand whole");
            Assert.That(
                Sims.Of(events, SimEvent.EventKind.PropLost).Count, Is.EqualTo(1), "over the edge and lost to the sea");
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Lost));
            Assert.That(crate.Pos.Z, Is.GreaterThan(edge));
        }

        [Test]
        public void ASlowCrateIsHeldByASpan()
        {
            BrawlRules rules = Rules();
            double edge = Deck().Platforms[0].Area.End.Y;
            double radius = SteamerCrate().Radius;
            MatchSim sim = OneCrate(1, new Vec3(RailedX, 0.0, edge - radius - 0.1));
            Sims.Place(sim, 0, new Vec3(10.0, 0.0, -2.0));
            PropState crate = sim.State.Props[0];
            crate.Vel = new Vec3(0.0, 0.0, rules.RailingBreakSpeed - 0.5).Held();
            List<SimEvent> events = Sims.Step(sim, Ticks.Rate);
            Assert.That(Sims.Of(events, SimEvent.EventKind.RailingBroke), Is.Empty);
            Assert.That(sim.State.RailingHp[2], Is.EqualTo(rules.RailingHp), "no damage below the break speed");
            Assert.That(crate.Pos.Z, Is.EqualTo(edge - radius).Within(0.0001), "held at the rail");
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Grounded));
        }

        /// <summary>
        /// Two crates sliding together into a span, too slowly to break it: the first is moved
        /// by nothing but the railing's hold, and the second, close behind, meets it where the
        /// railing left it, not where it slid to.
        /// </summary>
        [Test]
        public void ACrateMeetsAnotherWhereARailingHeldIt()
        {
            BrawlRules rules = Rules();
            double edge = Deck().Platforms[0].Area.End.Y;
            double radius = SteamerCrate().Radius;
            Vec3 firstAt = new Vec3(RailedX, 0.0, edge - radius - 0.03).Held();
            List<ShipProp> crates = new List<ShipProp>
            {
                TestData.Crate(firstAt),
                TestData.Crate((firstAt - new Vec3(0.0, 0.0, radius * 2.0).Held()).Held()),
            };
            MatchSim sim = Sims.Sim(1, null, TestData.Crated(crates));
            Sims.Place(sim, 0, new Vec3(10.0, 0.0, -2.0));

            // A tick at rest first: a crate meets its deck's railings once it stands on the deck.
            Sims.Step(sim);
            Vec3 slide = new Vec3(0.0, 0.0, rules.RailingBreakSpeed - 0.5).Held();
            Assert.That(
                slide.Z * Ticks.SecondsPerTick, Is.GreaterThan(0.03), "a tick's slide takes the first past the rail");
            foreach (PropState crate in sim.State.Props)
            {
                crate.Vel = slide;
            }

            Sims.Step(sim);
            PropState first = sim.State.Props[0];
            PropState second = sim.State.Props[1];
            Assert.That(first.Pos.Z, Is.EqualTo(edge - radius).Within(0.0001), "the railing holds the first");
            Assert.That(
                second.Pos.Z, Is.EqualTo(first.Pos.Z - (radius * 2.0)).Within(0.0001), "the second meets it there");
        }

        /// <summary>
        /// A sim reset to a snapshot (MatchSim.Restore) whose span is whole holds its crate at
        /// that span, though a crate broke it in the same sim ticks before: what a client's
        /// prediction does every snapshot. It goes on exactly as a sim rebuilt from the
        /// snapshot does.
        /// </summary>
        [Test]
        public void ARestoredCrateMeetsTheSpansItsSnapshotHas()
        {
            BrawlRules rules = Rules();
            double edge = Deck().Platforms[0].Area.End.Y;
            double radius = SteamerCrate().Radius;
            MatchSim used = OneCrate(1, new Vec3(RailedX, 0.0, edge - radius - 0.1));
            Sims.Place(used, 0, new Vec3(10.0, 0.0, -2.0));
            used.State.Props[0].Vel = new Vec3(0.0, 0.0, rules.RailingBreakSpeed - 0.5).Held();
            Dictionary<string, object> whole = used.Snapshot();
            used.State.Props[0].Vel = new Vec3(0.0, 0.0, 4.0);
            List<SimEvent> events = Sims.Step(used, Ticks.Rate);
            Assert.That(
                Sims.Of(events, SimEvent.EventKind.RailingBroke).Count, Is.EqualTo(1), "the used sim's crate broke it");
            used.Restore(whole);
            MatchSim rebuilt = MatchSim.FromSnapshot(whole, used.Config);
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                Sims.Step(used);
                Sims.Step(rebuilt);
                if (!Snapshots.Same(used.Snapshot(), rebuilt.Snapshot()))
                {
                    Assert.Fail("the reset sim left the rebuilt one " + (tick + 1) + " ticks after the reset");
                    return;
                }
            }

            PropState crate = used.State.Props[0];
            Assert.That(crate.Pos.Z, Is.EqualTo(edge - radius).Within(0.0001), "held at the span");
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Grounded));
        }

        /// <summary>
        /// Seat 0 standing idle, seat 1 braced and looking at the crate: both staggered, the
        /// brace halving the knockback and shortening the stop.
        /// </summary>
        [Test]
        public void ABraceHalvesACrateSKnockbackButDoesNotStopIt()
        {
            BrawlRules rules = Rules();
            List<double> sent = new List<double>();
            List<int> stops = new List<int>();
            foreach (bool braced in new[] { false, true })
            {
                MatchSim sim = OneCrate(1, new Vec3(0.0, 0.0, -1.0));
                Sims.Place(sim, 0, new Vec3(0.0, 0.0, 0.5), -90.0);
                sim.State.Props[0].Vel = new Vec3(0.0, 0.0, 4.0);
                InputFrame frame = Sims.Frame(0, Vec2.Zero, braced ? Brace : 0);
                List<SimEvent> hits = new List<SimEvent>();
                for (int tick = 0; tick < Ticks.Rate; tick++)
                {
                    hits = Sims.Of(Sims.Step(sim, frame), SimEvent.EventKind.PropHit);
                    if (hits.Count != 0)
                    {
                        break;
                    }
                }

                Assert.That(hits.Count, Is.EqualTo(1), "braced: " + braced + ", hit");
                PlayerState player = sim.State.Seats[0];
                Assert.That(player.IsStaggered(), Is.True, "braced: " + braced + ", staggered all the same");
                Assert.That(player.Bracing, Is.False, "a hit takes the brace");
                sent.Add(Sims.Sent(player).Y);
                stops.Add(player.Hitstop);
            }

            Assert.That(sent[1], Is.EqualTo(sent[0] * (1.0 - rules.CrateBraceReduction)).Within(0.0001));
            Assert.That(stops[0], Is.EqualTo(Ticks.FromSeconds(rules.Hitstop)));
            Assert.That(stops[1], Is.EqualTo(Ticks.FromSeconds(rules.HitstopBraced)));
        }

        [Test]
        public void ACrateHitFreezesTheBrawlerAndTheCrateKeepsMoving()
        {
            BrawlRules rules = Rules();
            MatchSim sim = OneCrate(1, new Vec3(0.0, 0.0, -1.0));
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, 0.5));
            PropState crate = sim.State.Props[0];
            crate.Vel = new Vec3(0.0, 0.0, 4.0);
            PlayerState player = sim.State.Seats[0];
            List<SimEvent> hits = new List<SimEvent>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                hits = Sims.Of(Sims.Step(sim), SimEvent.EventKind.PropHit);
                if (hits.Count != 0)
                {
                    break;
                }
            }

            Assert.That(hits.Count, Is.EqualTo(1), "the crate runs into the brawler");
            int stop = Ticks.FromSeconds(rules.Hitstop);
            Vec3 held = player.HeldVel;
            Assert.That(player.Hitstop, Is.EqualTo(stop));
            Assert.That(player.Vel, Is.EqualTo(Vec3.Zero), "the brawler holds still");
            Assert.That(held.Z, Is.GreaterThan(crate.Vel.Z), "holding back more speed than the crate keeps");
            Vec3 crateAt = crate.Pos;
            for (int frozen = 0; frozen < stop; frozen++)
            {
                Vec3 playerAt = player.Pos;
                Sims.Step(sim);
                Assert.That(player.Pos.X, Is.EqualTo(playerAt.X), "frozen tick " + frozen + ": still");
                Assert.That(
                    crate.Pos.Z, Is.GreaterThan(crateAt.Z), "frozen tick " + frozen + ": the crate moves on");
                crateAt = crate.Pos;
            }

            Assert.That(player.IsFrozen(), Is.False);
            Assert.That(player.Vel, Is.EqualTo(held), "the knockback, held back till now");
        }

        [Test]
        public void ASlowCratePushesABrawlerWithoutStaggeringIt()
        {
            BrawlRules rules = Rules();
            MatchSim sim = OneCrate(1, new Vec3(0.0, 0.0, -1.0));
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, 0.0));
            PropState crate = sim.State.Props[0];
            crate.Vel = new Vec3(0.0, 0.0, rules.CrateImpactSpeed - 0.5).Held();
            PlayerState player = sim.State.Seats[0];
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                events.AddRange(Sims.Step(sim));
                if (player.Pos.Z > 0.0)
                {
                    break;
                }
            }

            Assert.That(player.Pos.Z, Is.GreaterThan(0.0), "pushed along");
            Assert.That(player.LastHitCrate, Is.EqualTo(0), "by the crate");
            Assert.That(player.Vel.Z, Is.GreaterThan(0.0), "at the speed they share");
            Assert.That(player.Vel.Z, Is.EqualTo(crate.Vel.Z).Within(0.0001));
            events.AddRange(Sims.Step(sim, Ticks.Rate));
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropHit), Is.Empty, "no impact");
            Assert.That(player.IsStaggered(), Is.False);
            Assert.That(player.IsFrozen(), Is.False);
            Assert.That(
                player.Pos.Z - crate.Pos.Z,
                Is.GreaterThanOrEqualTo(rules.BodyRadius + SteamerCrate().Radius - 0.0001),
                "and out of the crate");
        }

        /// <summary>
        /// Seat 0 staggered by a shove of seat 1's that landed so many ticks ago, a slow crate
        /// drifting into it: within credit_window the push takes nothing from seat 1; past it,
        /// the crate is credited.
        /// </summary>
        [Test]
        public void APushTakesNoCreditFromAFreshShove()
        {
            BrawlRules rules = Rules();
            int window = Ticks.FromSeconds(rules.CreditWindow);
            foreach (int since in new[] { 0, window })
            {
                MatchSim sim = OneCrate(2, new Vec3(0.0, 0.0, -1.0));
                Sims.Place(sim, 0, Vec3.Zero);
                Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
                PlayerState player = sim.State.Seats[0];
                player.StaggerTicks = Ticks.FromSeconds(rules.Stagger);
                player.LastHitBy = 1;
                player.LastHitAt = sim.State.Tick - since;
                sim.State.Props[0].Vel = new Vec3(0.0, 0.0, rules.CrateImpactSpeed - 0.5).Held();
                for (int tick = 0; tick < Ticks.Rate; tick++)
                {
                    Sims.Step(sim);
                    if (player.Pos.Z > 0.0)
                    {
                        break;
                    }
                }

                Assert.That(player.Pos.Z, Is.GreaterThan(0.0), "pushed along");
                int[] credit = { player.LastHitBy, player.LastHitCrate };
                if (since < window)
                {
                    Assert.That(credit, Is.EqualTo(new[] { 1, -1 }), "still seat 1's shove");
                }
                else
                {
                    Assert.That(credit, Is.EqualTo(new[] { -1, 0 }), "past the window, the crate's push");
                }
            }
        }

        /// <summary>
        /// Seat 0 staggered by crate 0 so many ticks ago, which seat 1 had shoved; seat 1's
        /// shove of the crate is now past credit_window, and the crate drifts back into seat 0:
        /// within the window of the hit the push keeps seat 1's credit; past it, the crate's
        /// alone.
        /// </summary>
        [Test]
        public void APushKeepsItsCrateSFreshShoverCredit()
        {
            BrawlRules rules = Rules();
            int window = Ticks.FromSeconds(rules.CreditWindow);
            foreach (int since in new[] { 0, window })
            {
                MatchSim sim = OneCrate(2, new Vec3(0.0, 0.0, -1.0));
                Sims.Place(sim, 0, Vec3.Zero);
                Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
                PlayerState player = sim.State.Seats[0];
                player.StaggerTicks = Ticks.FromSeconds(rules.Stagger);
                player.LastHitBy = 1;
                player.LastHitCrate = 0;
                player.LastHitAt = sim.State.Tick - since;
                PropState crate = sim.State.Props[0];
                crate.ShovedBy = 1;
                crate.ShovedAt = sim.State.Tick - window;
                crate.Vel = new Vec3(0.0, 0.0, rules.CrateImpactSpeed - 0.5).Held();
                for (int tick = 0; tick < Ticks.Rate; tick++)
                {
                    Sims.Step(sim);
                    if (player.Pos.Z > 0.0)
                    {
                        break;
                    }
                }

                Assert.That(player.Pos.Z, Is.GreaterThan(0.0), "pushed along");
                int[] credit = { player.LastHitBy, player.LastHitCrate };
                if (since < window)
                {
                    Assert.That(credit, Is.EqualTo(new[] { 1, 0 }), "the crate's hit, still seat 1's");
                }
                else
                {
                    Assert.That(credit, Is.EqualTo(new[] { -1, 0 }), "past the window, the crate's push alone");
                }
            }
        }

        /// <summary>
        /// Seat 1 stands in the railing gap with a crate sliding at it; in one match seat 0 has
        /// shoved the crate on its way, in the other nobody has.
        /// </summary>
        [Test]
        public void AnExitACrateCausesCreditsTheCrateAndItsShover()
        {
            Vec2 gap = Sims.RailGap(Deck().Platforms[0].Area.End.Y);
            Vec3 crateAt = new Vec3(gap.X, 0.0, -2.5);
            foreach (bool shoved in new[] { false, true })
            {
                MatchSim sim = OneCrate(2, crateAt, Sims.Tilted(0.0, 12.0));
                double shoverZ = crateAt.Z - Rules().BodyRadius - SteamerCrate().Radius - 0.3;
                Sims.Place(sim, 0, new Vec3(gap.X, 0.0, shoverZ), 90.0);
                Sims.Place(sim, 1, new Vec3(gap.X, 0.0, gap.Y - 0.7));
                MatchTranscript told = new MatchTranscript();
                List<SimEvent> outs = new List<SimEvent>();
                int ticks = Sims.ToTheCold();
                for (int tick = 0; tick < ticks; tick++)
                {
                    int buttons = shoved && tick == 0 ? Shove : 0;
                    List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Zero, buttons));
                    told.Add(events);
                    outs.AddRange(Sims.Of(events, SimEvent.EventKind.SeatOut));
                    if (sim.IsOver())
                    {
                        break;
                    }
                }

                Assert.That(outs.Count, Is.EqualTo(1), "shoved: " + shoved + ", the crate puts seat 1 out");
                Assert.That(new[] { outs[0].Seat, outs[0].Prop }, Is.EqualTo(new[] { 1, 0 }), "credited to the crate");
                Assert.That(outs[0].Credit, Is.EqualTo(shoved ? 0 : -1), "and to its shover, if any");
                string line = shoved ? "credit crate 0 shoved by seat 0" : "credit crate 0";
                Assert.That(told.Text(), Does.Contain(line));
            }
        }

        /// <summary>
        /// The sea from the flat deck's edge rising so many metres over it in some seconds,
        /// then held — and, from fallsAt seconds when it is given, back down to the deck's edge
        /// by fallsBy.
        /// </summary>
        private static SinkScenario Rising(double metres, double seconds, double fallsAt = -1.0, double fallsBy = -1.0)
        {
            double edge = Deck().Freeboard;
            List<double[]> rows = new List<double[]>
            {
                new[] { 0.0, edge, 0.0, 0.0 }, new[] { seconds, edge + metres, 0.0, 0.0 },
            };
            if (fallsAt >= 0.0)
            {
                rows.Add(new[] { fallsAt, edge + metres, 0.0, 0.0 });
                rows.Add(new[] { fallsBy, edge, 0.0, 0.0 });
            }

            return TestData.ScenarioOf(rows.ToArray());
        }

        /// <summary>The water over a point as a sim's last step had it.</summary>
        private static double Water(MatchSim sim, Vec3 point)
        {
            return sim.Schedule.PoseAt(sim.State.Tick - 1).WaterHeight(point);
        }

        /// <summary>
        /// The flat deck carrying one crate at a point, with a roof so many metres over the
        /// deck from x -2 to 2 across her beam — none when it is not given: test data.
        /// </summary>
        private static ShipLayout Roofed(Vec3 at, double roof = -1.0)
        {
            ShipLayout layout = TestData.Crated(new List<ShipProp> { TestData.Crate(at) });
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

        /// <summary>
        /// Steps a sim a tick at a time, up to so many, until its crate 0 is in a state; the
        /// events of every tick stepped.
        /// </summary>
        private static List<SimEvent> Until(MatchSim sim, PropState.PropBody body, int ticks)
        {
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < ticks; tick++)
            {
                events.AddRange(Sims.Step(sim));
                if (sim.State.Props[0].Body == body)
                {
                    break;
                }
            }

            return events;
        }

        [Test]
        public void TheWaterFloatsAStandingCrateOffItsFloorAndItRisesWithIt()
        {
            BrawlRules rules = Rules();
            Vec3 at = new Vec3(0.0, 0.0, 0.0);
            MatchSim sim = Sims.Sim(1, Rising(0.9, 3.0), Roofed(at));
            Sims.Place(sim, 0, new Vec3(-10.0, 0.0, 0.0));
            PropState crate = sim.State.Props[0];
            List<SimEvent> events = Until(sim, PropState.PropBody.Floating, 3 * Ticks.Rate);
            List<SimEvent> afloat = Sims.Of(events, SimEvent.EventKind.PropAfloat);
            Assert.That(afloat.Count, Is.EqualTo(1), "the water lifts it off its floor");
            Assert.That(afloat[0].Prop, Is.EqualTo(0));
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating));
            double water = Water(sim, crate.Pos);
            Assert.That(
                water, Is.GreaterThanOrEqualTo(rules.CrateLiftDepth), "once crate_lift_depth stands over its floor");
            Assert.That(
                crate.Pos.Y,
                Is.EqualTo(SimMath.Max(water - rules.CrateDraft, 0.0)),
                "crate_draft deep, on its floor");
            double risenFrom = crate.Pos.Y;
            events = Sims.Step(sim, 3 * Ticks.Rate);
            water = Water(sim, crate.Pos);
            Assert.That(water, Is.EqualTo(0.9).Within(0.0001), "the sea held 0.9 m over the deck");
            Assert.That(
                crate.Body, Is.EqualTo(PropState.PropBody.Floating), "short of crate_adrift_depth: still aboard");
            Assert.That(
                crate.Pos.Y,
                Is.EqualTo(water - rules.CrateDraft).Within(0.0001),
                "riding crate_draft deep in the water");
            Assert.That(crate.Pos.Y, Is.GreaterThan(risenFrom), "risen with it");
            Assert.That(
                new Vec2(crate.Pos.X, crate.Pos.Z).Held(), Is.EqualTo(new Vec2(at.X, at.Z)), "where it lifted");
            Assert.That(crate.Surface, Is.EqualTo(0), "over the deck it stood on");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropAfloat), Is.Empty, "lifted once");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropLost), Is.Empty);
        }

        [Test]
        public void AnOpenDeckSCrateIsSweptAwayAtCrateAdriftDepth()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(1, Rising(4.0, 2.0), Roofed(Vec3.Zero));
            Sims.Place(sim, 0, new Vec3(-10.0, 0.0, 0.0));
            PropState crate = sim.State.Props[0];
            List<SimEvent> events = Until(sim, PropState.PropBody.Floating, 2 * Ticks.Rate);
            double depth = 0.0;
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                depth = Water(sim, crate.Pos);
                events.AddRange(Sims.Step(sim));
                if (crate.IsLost())
                {
                    break;
                }
            }

            Assert.That(Sims.Of(events, SimEvent.EventKind.PropAfloat).Count, Is.EqualTo(1), "afloat first");
            List<SimEvent> lost = Sims.Of(events, SimEvent.EventKind.PropLost);
            Assert.That(lost.Count, Is.EqualTo(1), "then the sea sweeps it away");
            Assert.That(lost[0].Prop, Is.EqualTo(0));
            Assert.That(depth, Is.LessThan(rules.CrateAdriftDepth), "not while the water was shallower");
            Assert.That(Water(sim, crate.Pos), Is.GreaterThanOrEqualTo(rules.CrateAdriftDepth), "but at it");
            Vec3 feet = new Vec3(0.0, 0.0, 0.0);
            Assert.That(
                sim.Surfaces.ObstacleContacts(feet, rules.BodyRadius, rules.BodyHeight, 0.0),
                Is.Empty,
                "and nothing stands where it was");
        }

        [Test]
        public void ARoofedCrateIsLostAsItsTopMeetsTheCeiling()
        {
            BrawlRules rules = Rules();
            double roof = 2.0;
            double height = SteamerCrate().Height;
            Assert.That(
                roof - height + rules.CrateDraft,
                Is.GreaterThan(rules.CrateAdriftDepth),
                "deeper than the open deck's");
            MatchSim sim = Sims.Sim(1, Rising(4.0, 2.0), Roofed(Vec3.Zero, roof));
            Sims.Place(sim, 0, new Vec3(-10.0, 0.0, 0.0));
            PropState crate = sim.State.Props[0];
            List<SimEvent> events = Until(sim, PropState.PropBody.Floating, 2 * Ticks.Rate);
            double top = 0.0;
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                top = crate.Pos.Y + height;
                events.AddRange(Sims.Step(sim));
                if (crate.IsLost())
                {
                    break;
                }
            }

            Assert.That(Sims.Of(events, SimEvent.EventKind.PropLost).Count, Is.EqualTo(1), "lost under its roof");
            Assert.That(top, Is.LessThan(roof), "not while its top was under the ceiling");
            Assert.That(crate.Pos.Y + height, Is.GreaterThanOrEqualTo(roof), "but once it met it");
            Assert.That(
                Water(sim, crate.Pos), Is.GreaterThan(rules.CrateAdriftDepth), "past the open deck's depth");
        }

        [Test]
        public void AFloatingCrateStillStopsABodyWalkingIntoIt()
        {
            BrawlRules rules = Rules();
            ShipProp crateDef = SteamerCrate();

            // A quay 0.5 m over the deck aft of x -0.6: the sea 0.6 m over the deck floats the
            // crate, while a body on the quay wades in 0.1 m of it.
            ShipLayout layout = Roofed(Vec3.Zero);
            ShipPlatform quay = new ShipPlatform();
            quay.Name = "quay";
            quay.Area = new Rect2(-12.0, -4.0, 11.4, 8.0);
            quay.Height = 0.5;
            layout.Platforms.Add(quay);
            MatchSim sim = Sims.Sim(1, Rising(0.6, 1.0), layout);
            double start = -crateDef.Radius - rules.BodyRadius - 1.0;
            Sims.Place(sim, 0, new Vec3(start, 0.5, 0.0));
            PropState crate = sim.State.Props[0];
            Sims.Step(sim, 2 * Ticks.Rate);
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating), "afloat by the quay");
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "the body wades on the quay");
            Sims.Step(sim, Sims.Frame(0, Vec2.Right), 2 * Ticks.Rate);
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "still on the quay");
            Assert.That(
                player.Pos.X - crate.Pos.X,
                Is.LessThanOrEqualTo(-(crateDef.Radius + rules.BodyRadius) + 0.0001),
                "held off the crate as by one standing");
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating));
        }

        [Test]
        public void AFloatingCrateSettlesOnItsFloorAsTheWaterFallsBack()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(1, Rising(0.6, 1.0, 2.0, 4.0), Roofed(Vec3.Zero));
            Sims.Place(sim, 0, new Vec3(-10.0, 0.0, 0.0));
            PropState crate = sim.State.Props[0];
            List<SimEvent> events = Until(sim, PropState.PropBody.Floating, 2 * Ticks.Rate);
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Floating));
            events.AddRange(Until(sim, PropState.PropBody.Grounded, 4 * Ticks.Rate));
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Grounded), "set down again");
            Assert.That(Water(sim, crate.Pos), Is.LessThan(rules.CrateLiftDepth), "as the water fell back");
            Assert.That(crate.Pos.Y, Is.EqualTo(0.0), "on its floor");
            Assert.That(crate.Surface, Is.EqualTo(0));
            events.AddRange(Sims.Step(sim, Ticks.Rate));
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Grounded), "and it stays there");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropAfloat).Count, Is.EqualTo(1), "lifted once");
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropLost), Is.Empty, "never lost");
        }

        [Test]
        public void AFloatingCrateSurvivesSnapshotContinuation()
        {
            MatchSim sim = Sims.Sim(1, Rising(1.5, 3.0), Roofed(Vec3.Zero));
            Sims.Place(sim, 0, new Vec3(-10.0, 0.0, 0.0));
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            List<int> floating = new List<int>();
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                Sims.Step(sim);
                played.Add(sim.Snapshot());
                if (sim.State.Props[0].Body == PropState.PropBody.Floating)
                {
                    floating.Add(played.Count - 1);
                }
            }

            Assert.That(floating.Count, Is.GreaterThan(2), "the crate floats a while");
            Assert.That(sim.State.Props[0].IsLost(), Is.True, "and is swept away");

            // As Sims.Step sends: no frame, the seat repeating its last.
            int[] starts =
            {
                floating[0] - 1, floating[0], floating[floating.Count / 2], floating[floating.Count - 1],
            };
            foreach (int start in starts)
            {
                if (!Continues(played, start, sim.Config, tick => new InputFrame?[1]))
                {
                    return;
                }
            }
        }

        /// <summary>
        /// A run-up at three metres a second and a jump from 1.6 m short lands on a still
        /// crate's lid — from nearer, its side holds the brawler off until its feet clear the
        /// lid too late (#472); once the crate slides off under it, the brawler drops to the
        /// deck.
        /// </summary>
        [Test]
        public void ABrawlerJumpsOntoAStillCrateAndDropsOffASlidingOne()
        {
            BrawlRules rules = Rules();
            ShipProp crateDef = SteamerCrate();
            Assert.That(crateDef.Height, Is.LessThan(rules.JumpHeight), "a jump clears a crate's lid");
            MatchSim sim = OneCrate(1, Vec3.Zero);
            Sims.Place(sim, 0, new Vec3(-1.6, 0.0, 0.0));
            PlayerState player = sim.State.Seats[0];
            player.Vel = new Vec3(3.0, 0.0, 0.0);
            Sims.Step(sim, Sims.Frame(0, new Vec2(0.6, 0.0), Jump));
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            int lid = sim.Surfaces.Count();
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "landed");
            Assert.That(player.Surface, Is.EqualTo(lid), "on the crate's lid");
            Assert.That(player.Pos.Y, Is.EqualTo(crateDef.Height).Within(0.0001));
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            Assert.That(player.Surface, Is.EqualTo(lid), "and stays there");

            sim.State.Props[0].Vel = new Vec3(0.0, 0.0, 2.0);
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            Assert.That(Sims.Of(events, SimEvent.EventKind.Fell).Count, Is.EqualTo(1), "a sliding crate carries nobody");
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(player.Surface, Is.EqualTo(0), "down on the deck");
            Assert.That(player.Pos.Y, Is.EqualTo(0.0));
            Assert.That(Sims.Of(events, SimEvent.EventKind.PropHit), Is.Empty, "the lid slid out from under it");
        }

        [Test]
        public void ACrateGoesDownAStairOpening()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario bowDown = Sims.Tilted(12.0, 0.0);
            MatchSim sim = OneCrate(1, new Vec3(8.6, 0.0, 1.45), bowDown, layout);
            Sims.Place(sim, 0, new Vec3(-17.5, 1.2, -2.5));
            Sims.Step(sim, 4 * Ticks.Rate);
            PropState crate = sim.State.Props[0];
            Assert.That(crate.Body, Is.EqualTo(PropState.PropBody.Grounded));
            Assert.That(TestData.NameOf(layout, crate.Surface), Is.EqualTo("lower deck"), "down in the hold");
            Assert.That(crate.Pos.Y, Is.EqualTo(-2.6).Within(0.0001));
        }

        /// <summary>
        /// Rebuilds a sim from snapshots at a start and steps it up to a second on, fed the
        /// frames of each tick; false, failing the test, when it leaves the recorded snapshots.
        /// </summary>
        private static bool Continues(
            List<Dictionary<string, object>> snapshots, int start, MatchConfig config, System.Func<int, InputFrame?[]> framesAt)
        {
            MatchSim resumed = MatchSim.FromSnapshot(snapshots[start], config);
            int last = SimMath.Min(Ticks.Rate, snapshots.Count - 1 - start);
            for (int offset = 1; offset < last + 1; offset++)
            {
                int tick = start + offset - 1;
                resumed.Step(framesAt(tick));
                if (!Snapshots.Same(resumed.Snapshot(), snapshots[start + offset]))
                {
                    Assert.Fail("continuation from tick " + start + " diverged at tick " + tick);
                    return false;
                }
            }

            return true;
        }
    }
}
