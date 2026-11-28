using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_reckoning.gd: a bot reckons where it stands
    /// now from the walks it has sent since its view's tick. By its walks summed (ByWalks,
    /// before #589), unless a wall or a railing stood across them: then from the velocity it
    /// was seen at. Any railing that would hold its body counts, not only one of the floor it
    /// was seen on (#553). In boiler room 6 on the Titanic's tank top, railing 1242 along the
    /// east side of the manhole down into the double bottom belongs to a 15 cm strip of floor
    /// between it and the floor the bot stands on: held by it, pressing west, the bot reckoned
    /// itself 0.6 m on, down the manhole, and #543's sample's row 25 paced there. And on a
    /// stair a body is held by the railing along its side near its head (#552): a walk through
    /// it is no more carried than one through the stair's floor's own. By its walks stepped
    /// (BySteps), its body is held by each railing on the way as the sim holds it (#557). By
    /// its walks taken at full pace (ByWalks) its body is held the same way (#589).
    /// </summary>
    [Category("Bots")]
    public class BotReckoningTests
    {
        private const double TankTop = -18.1875;

        /// <summary>Where row 25's bot was seen, held against railing 1242 on the floor east of the strip.</summary>
        private static readonly Vec3 ByTheManhole = new Vec3(58.05, TankTop, -0.85).Held();
        private const double Railing1242X = 57.66;

        /// <summary>
        /// The steamer's after hatch: its head at x -12.85, its sides at z ±0.55, railed both
        /// sides along the main deck.
        /// </summary>
        private const double HatchHead = -12.85;
        private const double HatchSide = 0.55;
        private const int SeenTick = 300;

        private WalkGraph _titanic = null!;
        private WalkGraph _steamer = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout("titanic");
            _titanic = new WalkGraph(layout, TestData.Surfaces(layout), rules);
            ShipLayout steamer = TestData.Layout("steamer");
            _steamer = new WalkGraph(steamer, TestData.Surfaces(steamer), rules);
        }

        [Test]
        public void AWalkIntoTheRailingOfTheFloorBesideItIsNotCarried()
        {
            WalkGraph graph = _titanic;
            Surfaces surfaces = graph.Surfaces();
            int floor = surfaces.Under(ByTheManhole, TestData.Rules().StepHeight);
            int strip = surfaces.Under(new Vec3(Railing1242X + 0.07, TankTop, -0.85).Held(), TestData.Rules().StepHeight);
            Assert.That(floor, Is.Not.EqualTo(strip), "seen on the floor east of the railing's strip");
            Dictionary<string, object> me = Seen(ByTheManhole, floor);
            foreach (Vec2 walk in new[] { Vec2.Left, new Vec2(-1.0, 0.2).Normalized() })
            {
                BotReckoning reckoning = Reckoning(graph, walk);

                // Stepped as the sim steps its body: into the strip, and pushed back out of the
                // railing once its middle is over the strip, never past it (#557).
                Vec3 stepped = reckoning.BySteps(me, SeenTick, ByTheManhole);
                Assert.That(stepped.X, Is.GreaterThan(Railing1242X), walk + ": stepped, held by the railing");
                Assert.That(stepped.Y, Is.EqualTo(TankTop), walk + ": stepped, still on the tank top");

                // Walked at full pace, held the same way (#589).
                Vec3 walked = reckoning.ByWalks(me, SeenTick, ByTheManhole);
                Assert.That(walked.X, Is.GreaterThan(Railing1242X), walk + ": walked, held by the railing");
                Assert.That(walked.Y, Is.EqualTo(TankTop), walk + ": walked, still on the tank top");
            }

            // Pressing away from the railing, nothing stands across the walk.
            Vec3 away = Reckoning(graph, Vec2.Right).BySteps(me, SeenTick, ByTheManhole);
            Assert.That(away.X, Is.GreaterThan(ByTheManhole.X + 0.5), "away from it: carried on");
        }

        [Test]
        public void AWalkOffAStairsSideThroughItsRailingIsNotCarried()
        {
            WalkGraph graph = _steamer;
            Surfaces surfaces = graph.Surfaces();
            BrawlRules rules = TestData.Rules();
            int stair = surfaces.Under(new Vec3(HatchHead + 0.05, 0.0, 0.0).Held(), rules.StepHeight);
            Assert.That(surfaces.IsRamp(stair), Is.True, "the hatch");
            Vec3 at = new Vec3(HatchHead + 0.25, 0.0, HatchSide - rules.BodyRadius).Held();
            at = at.WithY(surfaces.HeightAt(stair, at)).Held();
            Dictionary<string, object> me = Seen(at, stair);
            Vec3 stepped = Reckoning(graph, Vec2.Down).BySteps(me, SeenTick, at);
            Assert.That(stepped.Held(), Is.EqualTo(at), "held by the main deck's railing along the stair's side");

            // Down the stair, nothing stands across the walk.
            Vec3 down = Reckoning(graph, Vec2.Right).BySteps(me, SeenTick, at);
            Assert.That(down.X, Is.GreaterThan(at.X + 0.5), "down the stair: carried on");
        }

        [Test]
        public void ABodyHeldByARailingIsReckonedWhereTheSimHoldsIt()
        {
            // Ramp 38's head on the Titanic's D deck, drawn small: the floor west of the stair's well,
            // railed along the well from its head at z 0 on, and east of the railing the floor a body
            // would stand on past it. The walks a bot has sent since its view's tick are stepped as the
            // sim steps its body, the railing holding it (#557): seen running at the railing a hand
            // short of its end and pressing round it, as row 4's bot was; held by it at rest, pressing
            // round its end; and seen in front of its end, pressing on along it. On main a walk whose
            // line crossed the railing was reckoned by the seen velocity instead, on through it, and one
            // whose middle passed its end was carried round it as if nothing held its body.
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = RailedFloor();
            WalkGraph graph = new WalkGraph(layout, TestData.Surfaces(layout), rules);
            (Vec3 Pos, Vec3 Vel, Vec2 Walk)[] cases =
            {
                (new Vec3(-0.57, 0.0, 0.19), new Vec3(2.76, 0.0, 0.43), new Vec2(1.0, -0.25)),
                (new Vec3(-rules.BodyRadius, 0.0, 0.15), Vec3.Zero, new Vec2(0.85, -0.53)),
                (new Vec3(-0.06, 0.0, -0.04), new Vec3(3.0, 0.0, 0.3), new Vec2(0.3, 1.0)),
            };
            foreach ((Vec3 pos, Vec3 vel, Vec2 pressed) in cases)
            {
                Vec3 seenPos = pos.Held();
                Vec3 seenVel = vel.Held();
                Vec2 walk = pressed.Held().Normalized().Held();
                Dictionary<string, object> me = Seen(seenPos, 0);
                me["vel"] = seenVel;
                BotReckoning reckoning = Reckoning(graph, walk);
                Vec3 stepped = reckoning.BySteps(me, SeenTick, reckoning.Reckon(me));
                Vec3 body = SteppedBody(RailedFloor(), seenPos, seenVel, walk);
                string named = "seen at " + pos + " going " + vel + ", pressing " + pressed;
                Assert.That(stepped.X, Is.EqualTo(body.X).Within(0.001), named + ": x where the sim holds it");
                Assert.That(stepped.Z, Is.EqualTo(body.Z).Within(0.001), named + ": z where the sim holds it");
            }
        }

        [Test]
        public void AWalkHeldByARailingIsReckonedOnTheSideItCameFrom()
        {
            // #589's five cases on ramp 38's head drawn small: by its walks taken at full pace, its
            // body is held by the railing tick by tick as BySteps holds it. On main the summed walk's
            // line crossing the railing fell back on the seen velocity, on through it, and a line
            // passing its end within a body's radius was carried round it, past its side. Held, it
            // goes round the end only once its middle is past it.
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = RailedFloor();
            WalkGraph graph = new WalkGraph(layout, TestData.Surfaces(layout), rules);
            (Vec3 Pos, Vec3 Vel, Vec2 Walk)[] cases =
            {
                (new Vec3(-0.57, 0.0, 0.19), new Vec3(2.76, 0.0, 0.43), new Vec2(0.97, -0.24)),
                (new Vec3(-0.40, 0.0, 0.15), Vec3.Zero, new Vec2(0.53, -0.85)),
                (new Vec3(-0.40, 0.0, 0.15), Vec3.Zero, new Vec2(0.85, -0.53)),
                (new Vec3(-0.60, 0.0, 0.50), new Vec3(3.0, 0.0, 0.0), new Vec2(0.86, -0.51)),
                (new Vec3(-0.06, 0.0, -0.04), new Vec3(3.0, 0.0, 0.3), new Vec2(0.29, 0.96)),
            };
            foreach ((Vec3 pos, Vec3 vel, Vec2 pressed) in cases)
            {
                Dictionary<string, object> me = Seen(pos.Held(), 0);
                me["vel"] = vel.Held();
                BotReckoning reckoning = Reckoning(graph, pressed.Held().Normalized().Held());
                Vec3 walked = reckoning.ByWalks(me, SeenTick, reckoning.Reckon(me));
                string named = "seen at " + pos + " going " + vel + ", pressing " + pressed + ": " + walked;
                bool beside = walked.Z >= 0.0 && walked.Z <= 3.0;
                Assert.That(beside && walked.X > 0.0, Is.False, named + ": not through the railing");
            }
        }

        /// <summary>
        /// Two floors at one height either side of x 0: platform 0 west of it, railed along it from
        /// z 0 to z 3 beside a stair's well, and platform 1 east of it.
        /// </summary>
        private static ShipLayout RailedFloor()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            List<ShipPlatform> platforms = new List<ShipPlatform>();
            foreach (Rect2 area in new[] { new Rect2(-2.0, -2.0, 2.0, 5.0), new Rect2(0.0, -2.0, 1.0, 5.0) })
            {
                ShipPlatform platform = new ShipPlatform();
                platform.Area = area;
                platforms.Add(platform);
            }

            layout.Platforms = platforms;
            ShipRailing railing = new ShipRailing();
            railing.Platform = 0;
            railing.From = new Vec2(0.0, 0.0);
            railing.To = new Vec2(0.0, 3.0);
            layout.Railings = new List<ShipRailing> { railing };
            layout.Spawns = new List<Vec3> { new Vec3(-1.0, 0.0, 2.0) };
            return layout;
        }

        /// <summary>
        /// Where the sim takes a body on a layout at a point going a velocity that presses
        /// a walk for as many ticks as a normal bot's view lags.
        /// </summary>
        private static Vec3 SteppedBody(ShipLayout layout, Vec3 pos, Vec3 vel, Vec2 walk)
        {
            MatchConfig config = new MatchConfig(TestData.Root, 1, 1, TestData.Rules(), layout, TestData.Calm());
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, pos);
            sim.State.Seats[0].Vel = vel;
            int lag = TestData.Bot().ReactionTicks;
            Sims.Step(sim, Sims.Frames(Sims.Frame(0, walk)), lag);
            return sim.State.Seats[0].Pos;
        }

        /// <summary>
        /// A bot's reckoning on a graph's floors, a normal bot's, that has pressed
        /// a walk every tick since SeenTick.
        /// </summary>
        private static BotReckoning Reckoning(WalkGraph graph, Vec2 walk)
        {
            BrawlRules rules = TestData.Rules();
            BotProfile profile = TestData.Bot();
            BotReckoning reckoning = new BotReckoning(profile, rules);
            BotFooting footing = new BotFooting(graph.Surfaces(), graph, rules, profile.EdgeMarginM);
            reckoning.StandOn(footing, graph.Surfaces());
            for (int tick = SeenTick; tick < SeenTick + profile.ReactionTicks; tick++)
            {
                int look = InputFrame.QuantizeYaw(walk.Angle());
                reckoning.Sent(new InputFrame(0, tick, InputFrame.Quantize(walk), 0, look));
            }

            return reckoning;
        }

        /// <summary>How a bot's view shows it: at rest at a point on a surface, on its feet.</summary>
        private static Dictionary<string, object> Seen(Vec3 pos, int surface)
        {
            return new Dictionary<string, object>
            {
                { "pos", pos },
                { "vel", Vec3.Zero },
                { "surface", surface },
                { "state", (int)PlayerState.PlayerBody.Grounded },
                { "stagger", 0 },
                { "hitstop", 0 },
            };
        }
    }
}
