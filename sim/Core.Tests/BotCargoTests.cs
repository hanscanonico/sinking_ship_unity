using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_cargo.gd: bots and the ship's hazards
    /// (SH10): a bot of a tier that dodges cargo steps out of a sliding crate's path, as it
    /// sees the crate — through its delayed view, like everything else (D10) — and the deck it
    /// feels under it now; never off an open edge, which a railing the match has broken is.
    /// </summary>
    [Category("Bots")]
    public class BotCargoTests
    {
        /// <summary>
        /// What a seat's brain, of a profile — normal when none is given — answers to one view
        /// of a sim as it stands.
        /// </summary>
        private static Vec2 FirstMove(MatchSim sim, int seat, BotProfile? profile = null)
        {
            profile ??= TestData.Bot();
            BotInputSource source = new BotInputSource(seat, profile, sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            Vec2i move = source.NextFrame(sim.State.Tick)!.Value.Move;
            return new Vec2(move.X, move.Y);
        }

        /// <summary>
        /// Seat 0 a little to port of a crate's line, seat 1 — its target — far aft on that
        /// line, so that left alone the bot walks aft; the crate at a velocity, and
        /// a body — standing, or afloat.
        /// </summary>
        private static Vec2 FacingACrate(
            Vec3 crateVel, BotProfile? profile = null, PropState.PropBody body = PropState.PropBody.Grounded)
        {
            List<ShipProp> crates = new List<ShipProp> { TestData.Crate(new Vec3(3.0, 0.0, 0.0)) };
            MatchSim sim = Sims.Sim(2, null, TestData.Crated(crates));
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, -0.3), 180.0);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            sim.State.Props[0].Vel = crateVel;
            sim.State.Props[0].Body = body;
            return FirstMove(sim, 0, profile);
        }

        [Test]
        public void ABotStepsOutOfASlidingCratesPath()
        {
            Vec2 still = FacingACrate(Vec3.Zero);
            Assert.That(still.X, Is.LessThan(0.0), "a still crate is no matter: the bot walks to its target");
            Vec2 coming = FacingACrate(new Vec3(-4.0, 0.0, 0.0));
            Assert.That(coming.Y, Is.LessThan(0.0), "a crate sliding at it: the bot steps aside, to port");
            Assert.That(coming.X, Is.EqualTo(0.0).Within(1.0), "square to the crate's path");
            Vec2 going = FacingACrate(new Vec3(4.0, 0.0, 0.0));
            Assert.That(going.X, Is.LessThan(0.0), "a crate sliding away: no matter");
        }

        [Test]
        public void ABotStepsOutOfAFastDriftingFloatingCratesPathOnly()
        {
            PropState.PropBody afloat = PropState.PropBody.Floating;
            Vec2 still = FacingACrate(Vec3.Zero, null, afloat);
            Assert.That(still.X, Is.LessThan(0.0), "a crate afloat and still is a blocker: the bot walks on");

            // As slow as her water carries one down a gentle heel: three metres off, no matter.
            Vec2 drifting = FacingACrate(new Vec3(-0.1, 0.0, 0.0).Held(), null, afloat);
            Assert.That(drifting, Is.EqualTo(still), "a slow drift from three metres off changes nothing");
            Vec2 coming = FacingACrate(new Vec3(-4.0, 0.0, 0.0), null, afloat);
            Assert.That(coming.Y, Is.LessThan(0.0), "one shoved at it across the water: the bot steps aside");
            Assert.That(coming.X, Is.EqualTo(0.0).Within(1.0), "square to the crate's path");
        }

        /// <summary>
        /// A crate sliding at the bot from behind a wall slides into the wall: it is not dodged
        /// (the Rust game's ADR 0059: a steamer bot stepping aside from one beyond her saloon's
        /// wall stood in its corner for five minutes).
        /// </summary>
        [Test]
        public void ACrateBehindAWallIsNotDodged()
        {
            Vec2 still = Walled(Vec3.Zero);
            Vec2 coming = Walled(new Vec3(-4.0, 0.0, 0.0));
            Assert.That(coming, Is.EqualTo(still), "a crate sliding at the wall between changes nothing");
            Assert.That(FacingACrate(new Vec3(-4.0, 0.0, 0.0)).Y, Is.LessThan(0.0), "with no wall it is dodged");
        }

        /// <summary>FacingACrate's crate and bot with a wall between them, square to the crate's line.</summary>
        private static Vec2 Walled(Vec3 crateVel)
        {
            List<ShipProp> crates = new List<ShipProp> { TestData.Crate(new Vec3(3.0, 0.0, 0.0)) };
            ShipLayout layout = TestData.Crated(crates);
            layout.Blockers.Add(new ShipBlocker
            {
                Shape = ShipBlocker.BlockerShape.Box,
                Area = new Rect2(new Vec2(1.4, -3.0), new Vec2(0.2, 6.0)),
                Bottom = 0.0,
                Top = 2.5,
                Name = "wall",
            });
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, -0.3), 180.0);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            sim.State.Props[0].Vel = crateVel;
            return FirstMove(sim, 0);
        }

        /// <summary>
        /// A bot stuck for two thinks dodges no crate: on a slope a crate resting against it reads
        /// as coming for good, and dodging it held the bot against a wall (the Rust game's ADR
        /// 0059). Stuck, a crate coming changes nothing of its walk; not stuck, it does.
        /// </summary>
        [Test]
        public void AStuckBotDodgesNoCrate()
        {
            Assert.That(StuckMove(new Vec3(-4.0, 0.0, 0.0), 2), Is.EqualTo(StuckMove(Vec3.Zero, 2)), "stuck");
            Assert.That(StuckMove(new Vec3(-4.0, 0.0, 0.0), 0), Is.Not.EqualTo(StuckMove(Vec3.Zero, 0)), "not stuck");
        }

        /// <summary>FacingACrate's walk on the tick after the bot's first think, with the thinks it has been stuck set so.</summary>
        private static Vec2 StuckMove(Vec3 crateVel, int stuck)
        {
            List<ShipProp> crates = new List<ShipProp> { TestData.Crate(new Vec3(3.0, 0.0, 0.0)) };
            MatchSim sim = Sims.Sim(2, null, TestData.Crated(crates));
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, -0.3), 180.0);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            sim.State.Props[0].Vel = crateVel;
            BotInputSource source = new BotInputSource(0, TestData.Bot(), sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            source.NextFrame(sim.State.Tick);
            typeof(BotBrain).GetField("_stuck", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .SetValue(source.Brain, stuck);
            source.Observe(sim.Snapshot(), sim.Pose());
            Vec2i move = source.NextFrame(sim.State.Tick + 1)!.Value.Move;
            return new Vec2(move.X, move.Y);
        }

        [Test]
        public void AnEasyBotDoesNotDodgeCargo()
        {
            BotProfile easy = TestData.Bot("easy");
            Vec2 still = FacingACrate(Vec3.Zero, easy);
            Vec2 coming = FacingACrate(new Vec3(-4.0, 0.0, 0.0), easy);
            Assert.That(coming, Is.EqualTo(still), "a crate sliding at it changes nothing");
            Assert.That(coming.X, Is.LessThan(0.0), "it walks on aft at its target, into the crate's path");
        }

        /// <summary>
        /// A match of two on the flat deck with one crate at its middle, tilted past the crate's
        /// grip and short of a body's; the bot a little downhill of the crate and to one side of
        /// its line, its target beyond the crate, uphill, so that left alone it walks up past it.
        /// </summary>
        private static MatchSim TiltedWithACrate(out Vec2 downhill, out Vec2 aside, out Vec2 bot, out Vec2 mark)
        {
            ShipProp crate = TestData.Crate(Vec3.Zero);
            double tilt = (crate.GripAngleDeg + TestData.Rules().GripAngleDeg) * 0.5;
            List<ShipProp> crates = new List<ShipProp> { crate };
            MatchSim sim = Sims.Sim(2, Sims.Tilted(tilt, 0.0), TestData.Crated(crates));
            Vec3 gravity = sim.Pose().ShipGravity(1.0);
            downhill = new Vec2(gravity.X, gravity.Z).Normalized();
            aside = downhill.Orthogonal();
            bot = downhill + (aside * 0.3);
            mark = -downhill * 10.0;
            Sims.Place(sim, 0, new Vec3(bot.X, 0.0, bot.Y), SimMath.RadToDeg((mark - bot).Angle()));
            Sims.Place(sim, 1, new Vec3(mark.X, 0.0, mark.Y));
            return sim;
        }

        [Test]
        public void ACrateSeenStillOnADeckTiltedPastItsGripIsComing()
        {
            // Past the crate's grip, short of a body's: the deck pulls the crate, not the bot.
            MatchSim sim = TiltedWithACrate(out Vec2 _, out Vec2 aside, out Vec2 _, out Vec2 _);
            Vec2 move = FirstMove(sim, 0).Normalized();
            Assert.That(move.Dot(aside), Is.GreaterThan(0.9), "out of the line the crate will slide down, its side");
        }

        [Test]
        public void AFloatingCrateSeenStillOnATiltedDeckIsNoMatter()
        {
            // Tilted as the last test's, but the crate afloat: the water holds it, not its grip.
            MatchSim sim = TiltedWithACrate(out Vec2 downhill, out Vec2 aside, out Vec2 bot, out Vec2 mark);
            sim.State.Props[0].Body = PropState.PropBody.Floating;
            Vec2 move = FirstMove(sim, 0).Normalized();
            Assert.That(move.Dot(aside), Is.LessThan(0.9), "no dodge out of a line it will not slide down");
            Assert.That(move.Dot((mark - bot).Normalized()), Is.GreaterThan(0.0), "the bot goes on toward its target");
            sim.State.Props[0].Vel = new Vec3(downhill.X, 0.0, downhill.Y) * 4.0;
            move = FirstMove(sim, 0).Normalized();
            Assert.That(Math.Abs(move.Dot(aside)), Is.GreaterThan(0.9), "one coming at it afloat is dodged as any other");
        }

        /// <summary>
        /// Seat 0 alone, half a metre aft of a point along the deck — at the flat deck's
        /// bow end, unrailed, an open edge — and a crate sliding athwartships at it, its line
        /// just aft of the bot: the side the bot would dodge to is toward the bow.
        /// </summary>
        private static Vec2 CrateAthwart(double bowX)
        {
            List<ShipProp> crates = new List<ShipProp> { TestData.Crate(new Vec3(bowX - 0.8, 0.0, -2.5)) };
            MatchSim sim = Sims.Sim(1, null, TestData.Crated(crates));
            Sims.Place(sim, 0, new Vec3(bowX - 0.5, 0.0, 0.0), 90.0);
            sim.State.Props[0].Vel = new Vec3(0.0, 0.0, 4.0);
            return FirstMove(sim, 0);
        }

        [Test]
        public void ADodgeTowardAnOpenEdgeDoesNotStepOffIt()
        {
            double bow = TestData.Layout("flat_deck").Platforms[0].Area.End.X;
            Vec2 inboard = CrateAthwart(bow - 4.0);
            Assert.That(inboard.Normalized().X, Is.GreaterThan(0.9), "clear of the edge: it dodges toward the bow");

            // At the bow end, the same dodge would walk it off: edge-keeping has the last word.
            Vec2 atTheEdge = CrateAthwart(bow);
            Assert.That(atTheEdge.X, Is.LessThan(0.0), "on the open edge: it does not step off, it backs off it");
        }

        [Test]
        public void ABotKeepsOffARailingSpanTheMatchHasBroken()
        {
            double edge = TestData.Layout("flat_deck").Platforms[0].Area.End.Y;
            double near = edge - (TestData.Bot().EdgeMarginM * 0.8);
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, near));
            Assert.That(FirstMove(sim, 0), Is.EqualTo(Vec2.Zero), "its railing between it and the sea: safe");

            // The span beside it broken by the match — a vault, a crate — not by the sinking:
            // its view's railings say so, its pose does not.
            int span = -1;
            List<ShipRailing> railings = TestData.Layout("flat_deck").Railings;
            for (int index = 0; index < railings.Count; index++)
            {
                ShipRailing railing = railings[index];
                if (SimMath.IsEqualApprox(railing.From.Y, edge) && railing.From.X < -8.0 && railing.To.X > -8.0)
                {
                    span = index;
                }
            }

            Assert.That(span, Is.Not.EqualTo(-1), "a span of the starboard railing beside the bot");
            sim.State.RailingHp[span] = 0.0;
            Assert.That(sim.Pose().BrokenRailings, Is.Empty, "the sinking has broken nothing");
            Assert.That(FirstMove(sim, 0).Y, Is.LessThan(0.0), "an open edge now: it backs off from it");
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_survival.gd: bots under survival (#61),
    /// every match's goal since the battle royale went, its comparisons with it gone: they
    /// climb and fight only over the spot they stand on — Hunt and LineUp score against a target
    /// in their refuge or on their highest ground, and elsewhere only at the profile's
    /// survival_hunt_scale.
    /// </summary>
    [Category("Bots")]
    public class BotSurvivalTests
    {
        private const long Seed = 1701;

        private static bool AtIt(BotBrain brain)
        {
            return brain.Does == BotBrain.Intent.Hunt || brain.Does == BotBrain.Intent.LineUp;
        }

        /// <summary>A bot plays seat 0 of a sim; every other seat stands where it is.</summary>
        private static MatchRunner Runner(MatchSim sim, BotInputSource bot)
        {
            List<InputSource> sources = new List<InputSource> { bot };
            for (int seat = 1; seat < sim.Config.Seats; seat++)
            {
                sources.Add(new InputSource());
            }

            return new MatchRunner(sim, sources);
        }

        private static MatchSim Sim(ShipLayout? layout = null)
        {
            return MatchSim.Create(TestData.Config(2, null, Seed, layout));
        }

        /// <summary>
        /// On a dry, level ship a bot on the main deck hears its target in the cabin under it:
        /// it leaves it be and goes up.
        /// </summary>
        [Test]
        public void UnderSurvivalABotLeavesATargetBelowDecksAlone()
        {
            MatchSim sim = Sim(TestData.Layout("steamer"));
            Sims.Place(sim, 0, new Vec3(-7.0, 0.0, 3.5));
            Sims.Place(sim, 1, new Vec3(-7.0, -2.6, 2.8));
            BotProfile profile = TestData.Bot().Copy();
            profile.SurvivalHuntScale = 0.0;
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            MatchRunner runner = Runner(sim, source);
            double nearest = double.PositiveInfinity;
            double highest = double.NegativeInfinity;
            bool wentAt = false;
            for (int tick = 0; tick < 20 * Ticks.Rate; tick++)
            {
                runner.Step();
                PlayerState bot = sim.State.Seats[0];
                nearest = Math.Min(nearest, bot.Pos.DistanceTo(sim.State.Seats[1].Pos));
                highest = Math.Max(highest, bot.Pos.Y);
                wentAt = wentAt || AtIt(source.Brain);
            }

            Assert.That(wentAt, Is.False, "it never set out after the seat below");
            Assert.That(nearest, Is.GreaterThan(2.5), "nor came at it");
            Assert.That(highest, Is.GreaterThan(2.0), "it climbed above the main deck");
        }

        /// <summary>
        /// The flat deck is one zone, its highest: a bot fights whoever stands on it with it —
        /// once it sees her founder, refuge_from of her under water; before, it leaves them be.
        /// </summary>
        [Test]
        public void UnderSurvivalABotFightsForTheSpotItIsOnOnceSheFounders()
        {
            foreach (double refugeFrom in new[] { 0.0, 0.5 })
            {
                bool foundering = refugeFrom == 0.0;
                MatchSim sim = Sim();
                Sims.Place(sim, 0, new Vec3(-3.0, 0.0, 0.0));
                Sims.Place(sim, 1, new Vec3(1.0, 0.0, 0.0));
                BotProfile profile = TestData.Bot().Copy();
                profile.SurvivalHuntScale = 0.0;
                profile.RefugeFrom = refugeFrom;
                BotInputSource source = new BotInputSource(0, profile, sim.Config);
                MatchRunner runner = Runner(sim, source);
                double nearest = double.PositiveInfinity;
                bool wentAt = false;
                for (int tick = 0; tick < 10 * Ticks.Rate; tick++)
                {
                    runner.Step();
                    nearest = Math.Min(nearest, sim.State.Seats[0].Pos.DistanceTo(sim.State.Seats[1].Pos));
                    wentAt = wentAt || AtIt(source.Brain);
                }

                string label = foundering ? "foundering" : "dry";
                Assert.That(wentAt, Is.EqualTo(foundering), label + ": whether it went at the seat on its perch");
                if (foundering)
                {
                    Assert.That(nearest, Is.LessThan(1.5), "and came at it");
                }
            }
        }

        [Test]
        public void EveryTierStatesItsSurvivalHuntScale()
        {
            foreach (string tier in new[] { "easy", "normal", "hard" })
            {
                BotProfile profile = TestData.Bot(tier);
                Assert.That(profile.Problems(), Is.Empty, tier + " is a valid profile");
                Assert.That(profile.SurvivalHuntScale, Is.InRange(0.0, 0.5), tier + " mostly leaves others be");
            }
        }

        /// <summary>
        /// A bot already hunting a target off its perch lets it go at the shipped scale: the
        /// hysteresis that keeps a chosen intent does not keep a hunt survival has scaled down.
        /// </summary>
        [Test]
        public void UnderSurvivalAHuntOffThePerchIsLetGo()
        {
            MatchSim sim = Sim(TestData.Layout("steamer"));
            Sims.Place(sim, 0, new Vec3(-7.0, 0.0, 3.5));
            Sims.Place(sim, 1, new Vec3(-7.0, -2.6, 2.8));
            BotInputSource source = new BotInputSource(0, TestData.Bot(), sim.Config);
            source.Brain.Does = BotBrain.Intent.Hunt;
            MatchRunner runner = Runner(sim, source);
            runner.Run(Ticks.Rate);
            Assert.That(AtIt(source.Brain), Is.False, "it no longer goes at the seat below");
        }

        /// <summary>
        /// On the boat deck, one seat beside it and one up on the bridge, her highest deck: the
        /// easy bot goes at the one on its perch, not the nearest — foundering from the start,
        /// refuge_from nothing.
        /// </summary>
        [Test]
        public void UnderSurvivalABotPicksItsTargetOnItsPerch()
        {
            MatchSim sim = MatchSim.Create(TestData.Config(3, null, Seed, TestData.Layout("steamer")));
            Sims.Place(sim, 0, new Vec3(1.0, 2.5, 2.5));
            Sims.Place(sim, 1, new Vec3(3.0, 2.5, 2.5));
            Sims.Place(sim, 2, new Vec3(-2.5, 4.7, 0.0));
            BotProfile profile = TestData.Bot("easy").Copy();
            profile.RefugeFrom = 0.0;
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            source.NextFrame(sim.State.Tick);
            Assert.That(source.Brain.Target, Is.EqualTo(2), "the one on its perch");
        }

        /// <summary>
        /// Without a spar margin, the bot throws the shove that sends its target over the
        /// railing a metre off: what the two below hold it from.
        /// </summary>
        [Test]
        public void WithoutASparMarginABotShovesAtTheRail()
        {
            Assert.That(ShovesAtTheRail(2, 0.0, 0.0), Is.True);
        }

        /// <summary>
        /// Two seats left on a dry, level ship long after it went live: only the sinking ends
        /// the sparring, so it holds the shove.
        /// </summary>
        [Test]
        public void UnderSurvivalOnlyTheSinkingEndsTheSparring()
        {
            Assert.That(ShovesAtTheRail(2, 1800.0, 2.5), Is.False);
        }

        /// <summary>
        /// Sparring as the match goes live, with a spar margin short of the railing a metre off:
        /// a survival bot spars by a shove's whole carry more, which the railing is within, so
        /// it holds it.
        /// </summary>
        [Test]
        public void ASurvivalBotSparsByAShovesCarry()
        {
            Assert.That(ShovesAtTheRail(3, 0.0, 0.5), Is.False);
        }

        /// <summary>
        /// A seat on another piece of her stands on that piece's surfaces, numbered its own way:
        /// it is no target, and its surface reads as none (the Rust game's ADR 0059: a 64-seat
        /// Titanic broken in two read one past the end of the bot's own).
        /// </summary>
        [Test]
        public void ASeatOnAnotherPieceIsNoTarget()
        {
            Assert.That(TargetOf(0), Is.EqualTo(1), "on its piece, beside it on its perch");
            Assert.That(TargetOf(1), Is.EqualTo(-1), "on another piece");
            Dictionary<string, object> entry = new Dictionary<string, object> { ["piece"] = 1, ["surface"] = 7 };
            Assert.That(BotTargeting.SurfaceOn(entry, 1), Is.EqualTo(7));
            Assert.That(BotTargeting.SurfaceOn(entry, 0), Is.EqualTo(Surfaces.None));
        }

        /// <summary>
        /// Whom the normal bot, foundering from the start, goes at on the flat deck with one seat
        /// beside it, that seat seen on a piece of her, a surface past the end of the bot's.
        /// </summary>
        private static int TargetOf(int piece)
        {
            MatchSim sim = Sim();
            Sims.Place(sim, 0, new Vec3(-3.0, 0.0, 0.0));
            Sims.Place(sim, 1, new Vec3(-1.0, 0.0, 0.0));
            BotProfile profile = TestData.Bot().Copy();
            profile.RefugeFrom = 0.0;
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            Dictionary<string, object> seen = sim.Snapshot();
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
            {
                if ((int)entry["seat"] == 1 && piece != 0)
                {
                    entry["piece"] = piece;
                    entry["surface"] = 100000;
                }
            }

            source.Observe(seen, sim.Pose());
            source.NextFrame(sim.State.Tick);
            return source.Brain.Target;
        }

        /// <summary>
        /// Sparring, a bot going at a seat under a metre from the railing presses at another
        /// before it, the deck clear behind that one: its shove goes where it pressed, and nobody
        /// goes over the side (the Rust game's ADR 0081: its look held through the windup).
        /// </summary>
        [Test]
        public void ASparringBotsShoveGoesWhereItPressed()
        {
            double gap = (TestData.Rules().BodyRadius * 2.0) + 0.3;
            Vec3 at = new Vec3(-6.0, 0.0, 3.1 - gap);
            BotProfile profile = TestData.GoesAtAnyone(TestData.Bot("normal"));
            profile.BraceRead = 0.0;
            profile.MistakeRate = 0.0;
            profile.SparMarginM = 0.5;
            profile.RefugeFrom = 0.0;
            MatchSim sim = MatchSim.Create(TestData.Config(3, null, Seed));
            Sims.Place(sim, 0, at, 0.0);
            Sims.Place(sim, 1, at + new Vec3(gap, 0.0, 0.0), 0.0);
            Sims.Place(sim, 2, at + new Vec3(0.0, 0.0, gap), 0.0);
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            source.Brain.Target = 2;
            source.Brain.Does = BotBrain.Intent.Hunt;
            MatchRunner runner = Runner(sim, source);
            List<int> landed = new List<int>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                foreach (SimEvent simEvent in runner.Step())
                {
                    Assert.That(simEvent.Kind, Is.Not.EqualTo(SimEvent.EventKind.Vaulted), "over the railing");
                    if (simEvent.Kind == SimEvent.EventKind.ShoveLanded)
                    {
                        landed.Add(simEvent.Target);
                    }
                }
            }

            Assert.That(landed, Is.EqualTo(new[] { 1 }), "on the one it pressed at, and no other");
        }

        /// <summary>
        /// The sim turns a shove on whoever is nearest within its autoaim's cone: sparring, a bot
        /// keeps a seat from the railing that far either side of its look, not only straight on.
        /// </summary>
        [Test]
        public void ASparringBotKeepsASeatFromTheRailingEitherSideOfItsLook()
        {
            double forward = 0.0;
            Assert.That(SparsAt(0.0, new Vec3(-6.0, 0.0, 1.4), forward), Is.True);
            Assert.That(
                SparsAt(0.0, new Vec3(-6.0, 0.0, 2.0), forward),
                Is.False,
                "the railing 4 m off, 30 degrees to starboard of its look");
        }

        /// <summary>
        /// Her deck heeled past the grip angle carries a shoved body further down it: sparring, a
        /// bot keeps a seat from the railing below by that much more.
        /// </summary>
        [Test]
        public void ASparringBotKeepsASeatFurtherFromTheRailingDownAHeeledDeck()
        {
            double toStarboard = 90.0;
            Vec3 railing5mOn = new Vec3(-6.0, 0.0, -2.3);
            Assert.That(SparsAt(0.0, railing5mOn, toStarboard), Is.True, "level");
            Assert.That(SparsAt(20.0, railing5mOn, toStarboard), Is.False, "heeled");
        }

        /// <summary>
        /// Past the stand limit nobody shoved stops short of whatever lies below: sparring, a bot
        /// throws no shove there, even along the deck.
        /// </summary>
        [Test]
        public void ASparringBotThrowsNoShovePastTheStandLimit()
        {
            double forward = 0.0;
            Vec3 amidships = new Vec3(-6.0, 0.0, 0.0);
            Assert.That(SparsAt(30.0, amidships, forward), Is.True, "under it");
            Assert.That(SparsAt(40.0, amidships, forward), Is.False, "past it");
        }

        /// <summary>
        /// Whether the normal bot, sparring by its tier's margin on the flat deck held at a heel
        /// (starboard down), shoves at once: it stands at a point and a seat a gap before it, the
        /// way it faces.
        /// </summary>
        /// <summary>
        /// A heavier shove carries a body further — Heavy hands, a Brace kick, as the sim's
        /// ShoveSpeed throws it: sparring, a bot holding one keeps a seat further from the railing.
        /// </summary>
        [Test]
        public void ASparringBotWithHeavierHandsKeepsASeatFurtherFromTheRailing()
        {
            double toStarboard = 90.0;
            Vec3 railingOn = new Vec3(-6.0, 0.0, -2.0);
            Assert.That(SparsAt(0.0, railingOn, toStarboard), Is.True, "bare-handed");
            Assert.That(SparsAt(0.0, railingOn, toStarboard, "heavy_hands"), Is.False, "Heavy hands");
            Assert.That(SparsAt(0.0, railingOn, toStarboard, "brace_kick"), Is.False, "a Brace kick");
        }

        private static bool SparsAt(double heelDeg, Vec3 at, double facingDeg, string? holding = null)
        {
            double gap = (TestData.Rules().BodyRadius * 2.0) + 0.3;
            Vec2 way = Vec2.FromAngle(SimMath.DegToRad(facingDeg)) * gap;
            BotProfile profile = TestData.Bot("normal").Copy();
            profile.BraceRead = 0.0;
            profile.MistakeRate = 0.0;
            profile.RefugeFrom = 0.0;
            MatchConfig config = TestData.Config(2, Sims.Tilted(0.0, heelDeg), Seed);
            if (holding != null)
            {
                config.BonusRules = TestData.BonusRulesOf(600.0, 45.0, 0.0, new List<BonusKind> { TestData.BonusKindNamed(holding) });
            }

            MatchSim sim = MatchSim.Create(config);
            if (holding != null)
            {
                sim.State.Seats[0].Bonuses = new List<int> { 0 };
            }

            Sims.Place(sim, 0, at, facingDeg);
            Sims.Place(sim, 1, at + new Vec3(way.X, 0.0, way.Y), 0.0);
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            return source.NextFrame(sim.State.Tick)!.Value.IsHeld(InputFrame.Shove);
        }

        /// <summary>
        /// Whether the normal bot, a gap inboard of its target a metre from the railing, throws
        /// a shove within a second, so many seats in the match — any third well off down
        /// the deck — so many seconds after it went live, with a spar margin: foundering from
        /// the start, refuge_from nothing, so it fights over the flat deck, its perch.
        /// </summary>
        private static bool ShovesAtTheRail(int seats, double liveS, double spar)
        {
            double gap = (TestData.Rules().BodyRadius * 2.0) + 0.3;
            Vec3 targetAt = new Vec3(-6.0, 0.0, 3.0);
            BotProfile profile = TestData.Bot().Copy();
            profile.BraceRead = 0.0;
            profile.MistakeRate = 0.0;
            profile.SparMarginM = spar;
            profile.RefugeFrom = 0.0;
            MatchSim sim = MatchSim.Create(TestData.Config(seats, null, Seed));
            Sims.Place(sim, 0, targetAt - new Vec3(0.0, 0.0, gap), 90.0);
            Sims.Place(sim, 1, targetAt);
            if (seats > 2)
            {
                Sims.Place(sim, 2, new Vec3(10.0, 0.0, -3.0));
            }

            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            bool pressed = source.NextFrame(sim.State.Tick)!.Value.IsHeld(InputFrame.Shove);
            sim.State.Tick += Ticks.FromSeconds(liveS);
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                source.Observe(sim.Snapshot(), sim.Pose());
                pressed = pressed || source.NextFrame(sim.State.Tick + tick)!.Value.IsHeld(InputFrame.Shove);
            }

            return pressed;
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_deck_gear.gd: bots round the Titanic's deck
    /// gear (#497), her dry world held still. The step up onto her head runs the breadth of her
    /// forecastle, and the walk graph's point for it lies on a body's own line, not on her
    /// centreline where the steam winch and No. 1 hatch stand; a bot going for a seat in its
    /// own zone — behind the steam windlass from the head of the ladder up out of her forward
    /// well, behind the electric winch on her poop — goes round by the floor. On main each
    /// stalled against the gear.
    /// </summary>
    [Category("Bots")]
    public class BotDeckGearTests
    {
        private const double Poop = 3.3125;
        private const double Forecastle = 4.3125;
        private const double Head = 4.9375;
        private const double ForwardWell = 1.5625;

        /// <summary>On her forecastle's port side, abreast of the steam winch.</summary>
        private static readonly Vec3 ByTheWinch = new Vec3(102.0, Forecastle, -7.0);

        /// <summary>Her head's fore end, past the cable holders and capstans.</summary>
        private static readonly Vec3 HeadForeEnd = new Vec3(127.0, Head, 0.0);

        /// <summary>
        /// In her forward well, on her centreline abaft its hatches: its route up runs by the
        /// ladder to port, the cheapest way into her forecastle's zone, whose head the windlass
        /// stands beside.
        /// </summary>
        private static readonly Vec3 InTheForwardWell = new Vec3(77.0, ForwardWell, 0.0);

        /// <summary>
        /// On her forecastle by the head of the starboard ladder, the windlass between it and the
        /// port ladder's.
        /// </summary>
        private static readonly Vec3 StarboardLadderHead = new Vec3(95.0, Forecastle, 6.0);

        /// <summary>
        /// On her poop to starboard, and to port abaft its fore rail: the electric winch on her
        /// centreline between, its fore face 0.31 m short of that rail.
        /// </summary>
        private static readonly Vec3 PoopStarboard = new Vec3(-108.25, Poop, 4.5);
        private static readonly Vec3 PoopForeEnd = new Vec3(-107.25, Poop, -3.0);

        /// <summary>
        /// On her boat deck to port, beside her officers' house and forward of the electric winch
        /// that stands 0.98 m off its side: abaft the winch the house steps out to 0.71 m from it,
        /// the end of a pocket no body gets through. And the head of the flight up onto the raised
        /// roof over her first-class lounge, 80 m aft along that deck.
        /// </summary>
        private const double BoatDeck = 8.375;
        private static readonly Vec3 ByTheOfficersHouse = new Vec3(40.0, BoatDeck, -7.0);
        private static readonly Vec3 RaisedRoofStairHead = new Vec3(-45.625, 9.575, -5.0625).Held();

        /// <summary>Abaft this the bot is out of the pocket and past the step in the house's side.</summary>
        private const double PastTheHouseStep = 30.0;

        /// <summary>How near the seat it goes for a bot comes: a shove's reach, about.</summary>
        private const double There = 1.6;

        /// <summary>How long a walk is given.</summary>
        private const double Seconds = 40.0;

        private ShipLayout _layout = null!;
        private MatchConfig _config = null!;
        private BotFloors _floors = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
            _config = TestData.Config(2, null, 1, _layout);
            _floors = BotInputSource.FloorsOf(_config);
        }

        private ShipPose Dry()
        {
            return HeldPose.Flooded(_layout, -_layout.Freeboard, new Dictionary<string, double[]>());
        }

        /// <summary>
        /// Where a normal bot, lapses off, standing at a point gets to going for a seat
        /// standing at another: the first point within There of it, else where it stands at the
        /// end of Seconds.
        /// </summary>
        private Vec3 BotWalk(Vec3 from, Vec3 at)
        {
            MatchSim sim = MatchSim.Create(_config);
            Sims.Place(sim, 0, from);
            Sims.Place(sim, 1, at);
            HeldPose.Hold(sim, Dry());
            BotProfile profile = TestData.GoesAtAnyone(TestData.Bot());
            profile.MistakeRate = 0.0;
            List<InputSource> sources = new List<InputSource>
            {
                new BotInputSource(0, profile, _config, _floors), new InputSource(),
            };
            MatchRunner runner = new MatchRunner(sim, sources);
            PlayerState bot = sim.State.Seats[0];
            for (int tick = 0; tick < Ticks.FromSeconds(Seconds); tick++)
            {
                runner.Step();
                if (bot.Pos.DistanceTo(at) < There)
                {
                    break;
                }
            }

            return bot.Pos;
        }

        /// <summary>
        /// Where a body steered by the walk graph alone from a point gets to on its way to
        /// another — the graph's point for the next portal, then straight at it once in its zone:
        /// the first point within a body's radius of it, else where it stands at the end of Seconds.
        /// </summary>
        private Vec3 GraphWalk(Vec3 from, Vec3 at)
        {
            MatchConfig config = TestData.Config(1, null, 1, _layout);
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, from);
            HeldPose.Hold(sim, Dry());
            WalkGraph graph = _floors.Graph((int)Faces.Up.Deck);
            int goal = graph.ZoneAt(at, sim.Surfaces.Under(at, config.Rules.StepHeight));
            ShipPose pose = sim.Pose();
            PlayerState walker = sim.State.Seats[0];
            for (int tick = 0; tick < Ticks.FromSeconds(Seconds); tick++)
            {
                if (walker.Pos.DistanceTo(at) < config.Rules.BodyRadius)
                {
                    break;
                }

                Vec3 aim = at;
                if (graph.ZoneAt(walker.Pos, walker.Surface) != goal || sim.Surfaces.IsRamp(walker.Surface))
                {
                    Vec3[] toward = graph.Steer(walker.Pos, walker.Surface, goal, pose);
                    if (toward.Length != 0)
                    {
                        aim = toward[0];
                    }
                }

                Vec2 move = new Vec2(aim.X - walker.Pos.X, aim.Z - walker.Pos.Z).Normalized();
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, move)));
            }

            return walker.Pos;
        }

        /// <summary>
        /// The step up onto her head is 16.5 m wide: abreast of the steam winch, the walk graph's
        /// point for it lies straight ahead along the body's own line, not on her centreline, and a
        /// body walked by the graph alone goes up onto her head and on to its fore end. On main it
        /// walked into the winch frame at (103.6, 4.31, -1.40).
        /// </summary>
        [Test]
        public void TheWalkGraphTakesABodyUpOntoHerHeadAlongItsOwnLine()
        {
            WalkGraph graph = _floors.Graph((int)Faces.Up.Deck);
            Surfaces surfaces = graph.Surfaces();
            double step = TestData.Rules().StepHeight;
            int surface = surfaces.Under(ByTheWinch, step);
            int head = graph.ZoneAt(HeadForeEnd, surfaces.Under(HeadForeEnd, step));
            Vec3[] point = graph.Steer(ByTheWinch, surface, head, Dry());
            Assert.That(point.Length, Is.EqualTo(1), "a way up onto her head");
            Assert.That(point[0].Z, Is.EqualTo(ByTheWinch.Z).Within(0.001), "along its own line");
            Assert.That(point[0].X, Is.GreaterThan(ByTheWinch.X), "ahead of it");
            Vec3 gotTo = GraphWalk(ByTheWinch, HeadForeEnd);
            Assert.That(gotTo.DistanceTo(HeadForeEnd), Is.LessThan(0.4), "at her head's fore end: at " + gotTo);
        }

        /// <summary>
        /// A normal bot abreast of the steam winch goes for a seat at her head's fore end, and gets
        /// there. On main it stalled against the winch frame at (103.6, 4.31, -1.40).
        /// </summary>
        [Test]
        public void ABotByTheSteamWinchGoesUpOntoHerHeadForASeat()
        {
            Vec3 gotTo = BotWalk(ByTheWinch, HeadForeEnd);
            Assert.That(gotTo.DistanceTo(HeadForeEnd), Is.LessThan(There), "at the seat: at " + gotTo);
        }

        /// <summary>
        /// A normal bot in her forward well goes for a seat by the head of her starboard ladder. Its
        /// route goes up the port ladder, and from its head the seat stands behind the steam windlass:
        /// it goes round. On main it stalled on the windlass's bedplate at (92.57, 4.63, -2.02).
        /// </summary>
        [Test]
        public void ABotUpFromHerForwardWellGoesRoundTheWindlassForASeat()
        {
            Vec3 gotTo = BotWalk(InTheForwardWell, StarboardLadderHead);
            Assert.That(gotTo.DistanceTo(StarboardLadderHead), Is.LessThan(There), "at the seat: at " + gotTo);
        }

        /// <summary>
        /// A normal bot on her poop to starboard goes for a seat abaft its fore rail to port, round
        /// the electric winch's after end. On main it stalled between the winch and the rail at
        /// (-107.03, 3.31, 0.84).
        /// </summary>
        [Test]
        public void ABotOnHerPoopGoesRoundTheElectricWinchForASeat()
        {
            Vec3 gotTo = BotWalk(PoopStarboard, PoopForeEnd);
            Assert.That(gotTo.DistanceTo(PoopForeEnd), Is.LessThan(There), "at the seat: at " + gotTo);
        }

        /// <summary>
        /// A normal bot on her boat deck beside her officers' house goes for a seat at the head of
        /// the flight onto her raised roof, 80 m aft: too far for a way round by the floor to be
        /// found to (BotFloorWay), so it walks straight, into the pocket between the house and the
        /// electric winch. Making no headway there, it goes round by the floor and on aft. On main
        /// it walked to and fro between (35.94, 8.38, -7.0) and (36.48, 8.38, -6.98) for six minutes
        /// of a match, until the sea took it (BotHeadway).
        /// </summary>
        [Test]
        public void ABotOnHerBoatDeckComesOutOfThePocketByTheElectricWinch()
        {
            Vec3 gotTo = BotWalk(ByTheOfficersHouse, RaisedRoofStairHead);
            Assert.That(gotTo.X, Is.LessThan(PastTheHouseStep), "aft of the house's step: at " + gotTo);
        }
    }
}
