using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_titanic_stair_heads.gd: bots onto the Titanic's
    /// stairs from off their line (#543): a body walking to a stair's head turns onto it and goes
    /// down; it does not pace there. Its view lags its walk by its reaction time, and in a turn
    /// at a head the velocity it was seen at still carries on the walk it turned from. On main it
    /// followed its route from there: reckoned through the berth that had stopped it at the end
    /// of the railing it had to round, or short of the head it was turning onto, it walked back
    /// and forth for seconds on end; and between a doorway and the head of the stair beyond it,
    /// on a strip of floor no room holds, it went round by another stair 22 m forward.
    /// </summary>
    [Category("Stairs")]
    public class TitanicStairHeadsTests
    {
        private const double Inf = double.PositiveInfinity;
        private const double FDeck = -8.5625;
        private const double EDeck = -5.9375;

        /// <summary>
        /// F deck's ten-berth third-class room: the lane between the starboard railing of the
        /// stair down to her tank top and the room's wall, from its forward end; walked aft down it
        /// at a walk, a bot is handed its stick at each of these distances aft (z) — the railing
        /// ends at z -10.69, a hand short of the berth across the stair's head — going for the
        /// bonus in boiler room 6. Its feet below the stair's top are down it.
        /// </summary>
        private static readonly double[] Lane = { 66.98, 67.08, 67.18 };
        private const double LaneFrom = -8.8;
        private static readonly double[] HandedInTheLane = { -9.6, -9.9, -10.2 };
        private static readonly Vec3 BoilerRoom6 = new Vec3(62.2812, -18.1875, 0.2);
        private const double DownFromFDeck = -10.0;

        /// <summary>
        /// Her tank top, at the stair's foot: the bonus in boiler room 6 lies on it in the alley
        /// between two boilers, whose mouth is beside the foot.
        /// </summary>
        private const double TankTop = -18.1875;

        /// <summary>
        /// E deck aft of C, where a bot sets out at rest for the first- and second-class baggage
        /// room on the orlop: down the stair to F deck, off its foot and round onto the head of the
        /// next, in the passage beside it, on down. Its feet below F deck's are down that one.
        /// </summary>
        private static readonly Vec3[] OverThePassage =
        {
            new Vec3(79.5, EDeck, -7.0), new Vec3(80.0, EDeck, -7.1), new Vec3(81.0, EDeck, -7.1), new Vec3(80.5, EDeck, -6.6),
        };

        private static readonly Vec3 BaggageRoom = new Vec3(75.3789, -12.9375, -4.875);
        private const double DownFromThePassage = -10.9;

        /// <summary>
        /// E deck aft of J: the passage down to the doorway beside the head of the stair to F deck;
        /// walked aft down it at a walk, a bot is handed its stick at each of these distances aft
        /// (z), going for the bonus in boiler room 2: through the doorway, it turns onto the stair.
        /// </summary>
        private static readonly double[] Passage = { -22.9, -22.8, -22.7 };
        private const double PassageFrom = -4.8;
        private static readonly double[] HandedInThePassage = { -6.2, -6.4 };
        private static readonly Vec3 BoilerRoom2 = new Vec3(-8.1562, -18.1875, 2.65);
        private const double DownFromEDeck = -7.0;

        /// <summary>
        /// B deck's second-class entrance aft, beside the head of the stair down to C deck (ramp 16):
        /// to starboard of the railing along its side, short of a body's width aft of the head. The
        /// first is where a bot sets out for G deck's two-berth third-class room in #491's sample (row
        /// 2). Going for that room's bonus, a bot with its feet below DownFromBDeck is down the stair.
        /// </summary>
        private const double BDeck = 2.75;
        private static readonly Vec3[] BesideBDecksStair =
        {
            new Vec3(-90.53125, BDeck, 0.0625),
            new Vec3(-90.6, BDeck, 0.0),
            new Vec3(-90.5, BDeck, -0.3),
            new Vec3(-90.4, BDeck, -0.3),
            new Vec3(-90.3, BDeck, -0.3),
        };

        private static readonly Vec3 TwoBerthRoom = new Vec3(-95.4688, -11.0, -5.8438);
        private const double DownFromBDeck = 2.0;

        private ShipLayout _layout = null!;
        private BotFloors? _floors;
        private double _climbed;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
        }

        private static BotProfile Profile()
        {
            BotProfile profile = TestData.Bot().Copy();
            profile.MistakeRate = 0.0;
            return profile;
        }

        /// <summary>
        /// A match of three on her as she floats before any hit, and so for good, the bonus at
        /// a spot aboard; seat 0 placed at a point, the others standing where they are.
        /// </summary>
        private MatchSim Sim(Vec3 spotAt, Vec3 at)
        {
            SinkScenario sinking = TestData.Scenario("titanic_open_sea").Copy();
            sinking.Hit = null;
            sinking.ExplicitHit = null;
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), 3, _layout, sinking);
            int spot = -1;
            for (int index = 0; index < _layout.BonusSpots.Count; index++)
            {
                Vec3 point = _layout.BonusSpots[index].Point;
                if (SimMath.IsEqualApprox(point.X, spotAt.X)
                    && SimMath.IsEqualApprox(point.Y, spotAt.Y)
                    && SimMath.IsEqualApprox(point.Z, spotAt.Z))
                {
                    spot = index;
                }
            }

            Assert.That(spot, Is.Not.EqualTo(-1), "a spot at " + spotAt);
            Sims.BringAboard(sim, spot);
            Sims.Place(sim, 0, at, 0.0);
            return sim;
        }

        /// <summary>
        /// Seat 0's bot over a sim's floors, built once for her: they answer only for the
        /// pose they are handed.
        /// </summary>
        private BotInputSource Bot(MatchSim sim)
        {
            _floors ??= BotInputSource.FloorsOf(sim.Config);
            return new BotInputSource(0, Profile(), sim.Config, _floors);
        }

        /// <summary>
        /// Seat 0's stick, walking it the way a walk points — its look along it — until it
        /// stands so far along that way; from then on its bot's.
        /// </summary>
        private sealed class Walked : InputSource
        {
            public BotInputSource Bot = null!;
            public PlayerState Body = null!;
            public Vec2 Walk;
            public double Past;
            public bool Handed;

            public override InputFrame? NextFrame(int tick)
            {
                Handed = Handed || new Vec2(Body.Pos.X, Body.Pos.Z).Dot(Walk) >= Past;
                if (Handed)
                {
                    return Bot.NextFrame(tick);
                }

                Vec2i stick = InputFrame.Quantize(Walk);
                return new InputFrame(0, tick, stick, 0, InputFrame.QuantizeYaw(Walk.Angle()));
            }

            public override void Observe(Dictionary<string, object> snapshot, ShipPose pose)
            {
                Bot.Observe(snapshot, pose);
            }
        }

        /// <summary>
        /// Seconds a source, seat 0 of a sim, takes from its hand-over — at once if it
        /// was never walked — to put its feet below a height; infinity if not within
        /// so many seconds. How far its feet climbed back up once on a stair, in _climbed.
        /// </summary>
        private double Down(MatchSim sim, InputSource source, double below, double seconds)
        {
            MatchRunner runner = new MatchRunner(sim, new List<InputSource> { source, new InputSource(), new InputSource() });
            PlayerState body = sim.State.Seats[0];
            Walked? walked = source as Walked;
            while (walked != null && !walked.Handed && sim.State.Tick < Ticks.FromSeconds(3.0))
            {
                runner.Step();
            }

            Assert.That(walked == null || walked.Handed, Is.True, "walked there");
            int from = sim.State.Tick;
            Surfaces stairs = sim.Surfaces;
            double lowest = Inf;
            _climbed = 0.0;
            while (sim.State.Tick - from < Ticks.FromSeconds(seconds))
            {
                runner.Step();
                if (lowest != Inf || stairs.IsRamp(body.Surface))
                {
                    lowest = Math.Min(lowest, body.Pos.Y);
                    _climbed = Math.Max(_climbed, body.Pos.Y - lowest);
                }

                if (body.Pos.Y < below)
                {
                    return (sim.State.Tick - from) * Ticks.SecondsPerTick;
                }
            }

            return Inf;
        }

        /// <summary>
        /// Seconds a source, seat 0 of a sim, takes from the first tick its feet stand
        /// within a step of a floor's height to taking a bonus; infinity if not within so many
        /// seconds of its hand-over. How far its feet climbed over that floor from then, in _climbed.
        /// </summary>
        private double Taken(MatchSim sim, Walked source, double floorHeight, double seconds)
        {
            MatchRunner runner = new MatchRunner(sim, new List<InputSource> { source, new InputSource(), new InputSource() });
            PlayerState body = sim.State.Seats[0];
            while (!source.Handed && sim.State.Tick < Ticks.FromSeconds(3.0))
            {
                runner.Step();
            }

            Assert.That(source.Handed, Is.True, "walked there");
            int from = sim.State.Tick;
            double step = TestData.Rules().StepHeight;
            int down = -1;
            _climbed = 0.0;
            while (sim.State.Tick - from < Ticks.FromSeconds(seconds))
            {
                runner.Step();
                if (down == -1 && body.Pos.Y <= floorHeight + step)
                {
                    down = sim.State.Tick;
                }

                if (down != -1)
                {
                    _climbed = Math.Max(_climbed, body.Pos.Y - floorHeight);
                }

                if (down != -1 && body.Bonuses.Count != 0)
                {
                    return (sim.State.Tick - down) * Ticks.SecondsPerTick;
                }
            }

            return Inf;
        }

        /// <summary>
        /// A walk from a point the way a walk points, handed to the bot going for the
        /// bonus at a spot once it stands so far along it.
        /// </summary>
        private (MatchSim Sim, Walked Source) WalkedFrom(Vec3 spotAt, Vec3 from, Vec2 walk, double handed)
        {
            MatchSim sim = Sim(spotAt, from);
            Walked source = new Walked();
            source.Bot = Bot(sim);
            source.Body = sim.State.Seats[0];
            source.Walk = walk;
            source.Past = handed;
            return (sim, source);
        }

        /// <summary>
        /// Walked aft down the lane beside the ten-berth room's stair at a walk, a bot turns round
        /// the end of its railing onto it and goes down within 5 s of its hand-over, from wherever
        /// in the lane and however far aft it is handed its stick. On main it reckoned itself
        /// through the berth across the head, where the berth had stopped it, and walked back up
        /// the lane: four of these walks were not down in 5 s.
        /// </summary>
        [Test]
        public void ABotWalkingDownALaneTurnsRoundItsRailingOntoTheStair()
        {
            foreach (double x in Lane)
            {
                foreach (double handed in HandedInTheLane)
                {
                    (MatchSim sim, Walked source) = WalkedFrom(
                        BoilerRoom6, new Vec3(x, FDeck, LaneFrom), new Vec2(0.0, -1.0), -handed);
                    double down = Down(sim, source, DownFromFDeck, 5.0);
                    Assert.That(down, Is.LessThan(5.0), "from x " + x + ", handed at z " + handed + ": " + down + " s");
                }
            }
        }

        /// <summary>
        /// Down off the foot of E deck's stair aft of C, a bot turns round onto the head of the
        /// next, in the passage beside it, and goes down within 5 s of setting out, its feet never
        /// back up a stair once on one. On main, turning, it reckoned itself short of the head by
        /// its velocity a lag before, went on past it, and walked back and forth beside the stair's
        /// railing: from one of these spots it was not down in 5 s. Followed from where its walks
        /// had stepped it, it turned onto the head, but the way round over the floor to the head it
        /// still held took it back up the stair, 1.59 m from the first spot (#550).
        /// </summary>
        [Test]
        public void ABotOffAStairsFootTurnsOntoTheNextOnesHead()
        {
            foreach (Vec3 from in OverThePassage)
            {
                MatchSim sim = Sim(BaggageRoom, from);
                double down = Down(sim, Bot(sim), DownFromThePassage, 5.0);
                Assert.That(down, Is.LessThan(5.0), "from " + from + ": " + down + " s");
                Assert.That(_climbed, Is.LessThan(0.1), "from " + from + ": back up " + _climbed + " m");
            }
        }

        /// <summary>
        /// Walked aft down E deck's passage aft of J, a bot handed its stick by the doorway beside
        /// the head of the stair to F deck goes through it, turns onto the stair and goes down
        /// within 2 s. Between the doorway and the head lies a strip of floor no room holds: on main,
        /// there, it was off its leg and in another zone, whose route ran to another stair 22 m
        /// forward, and four of these walks went that way: none of them down in 2 s.
        /// </summary>
        [Test]
        public void ABotThroughADoorwayTurnsOntoTheStairBesideIt()
        {
            foreach (double x in Passage)
            {
                foreach (double handed in HandedInThePassage)
                {
                    (MatchSim sim, Walked source) = WalkedFrom(
                        BoilerRoom2, new Vec3(x, EDeck, PassageFrom), new Vec2(0.0, -1.0), -handed);
                    double down = Down(sim, source, DownFromEDeck, 2.0);
                    Assert.That(down, Is.LessThan(2.0), "from x " + x + ", handed at z " + handed + ": " + down + " s");
                }
            }
        }

        /// <summary>
        /// From beside the head of B deck's stair aft, a bot going for G deck's two-berth third-class
        /// room goes round the walls beside the head, onto the stair and down within 3.5 s. Before #555
        /// its way over the floor held a walk straight at the head across the railing along the
        /// stair's side, its steps stepping over the railing's line onto the stair: it walked into the
        /// pocket between the railing's end and the end of the wall beside the head, 0.68 m apart, and
        /// none of these was down in 3.5 s, the first not for 8 s (#550).
        /// </summary>
        [Test]
        public void ABotBesideAStairsHeadGoesRoundOntoIt()
        {
            foreach (Vec3 from in BesideBDecksStair)
            {
                MatchSim sim = Sim(TwoBerthRoom, from);
                double down = Down(sim, Bot(sim), DownFromBDeck, 3.5);
                Assert.That(down, Is.LessThan(3.5), "from " + from + ": " + down + " s");
            }
        }

        /// <summary>
        /// Down that stair from the lane, a bot takes the bonus in boiler room 6 within 2 s of its feet
        /// first standing within a step of her tank top, its feet never back over 0.55 m above it: off
        /// the stair's foot it steps across the foot into the alley. On main its route from the stair
        /// ran on along it past its foot, and re-planned from the foot's last step, again: it walked on
        /// past the foot, back, and up the stair, and four of these walks took 2.27–2.53 s, their feet
        /// 0.64–0.89 m back up it (#562).
        /// </summary>
        [Test]
        public void ABotDownAStairTakesTheBonusBesideItsFoot()
        {
            foreach (double x in Lane)
            {
                foreach (double handed in HandedInTheLane)
                {
                    (MatchSim sim, Walked source) = WalkedFrom(
                        BoilerRoom6, new Vec3(x, FDeck, LaneFrom), new Vec2(0.0, -1.0), -handed);
                    double took = Taken(sim, source, TankTop, 10.0);
                    string at = "from x " + x + ", handed at z " + handed;
                    Assert.That(took, Is.LessThan(2.0), at + ": " + took + " s");
                    Assert.That(_climbed, Is.LessThan(0.55), at + ": back up " + _climbed + " m");
                }
            }
        }
    }
}
