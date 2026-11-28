using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>Ported from the Godot tests/unit/core/test_hitstop.gd, test for test.</summary>
    public class HitstopTests
    {
        private const int Shove = InputFrame.Shove;
        private const int Brace = InputFrame.Brace;

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        /// <summary>The gap between two bodies' centres that leaves 0.3 m of reach between them.</summary>
        private static double Apart()
        {
            return (Rules().BodyRadius * 2.0) + 0.3;
        }

        /// <summary>
        /// Seat 0 at the origin facing the bow, seat 1 in reach in front of it facing back, and
        /// any other seats well clear.
        /// </summary>
        private static MatchSim Duel(int seats = 2)
        {
            MatchSim sim = Sims.Sim(seats);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3(Apart(), 0.0, 0.0), 180.0);
            for (int seat = 2; seat < seats; seat++)
            {
                Sims.Place(sim, seat, new Vec3(-8.0, 0.0, (2.0 * seat) - 6.0), 0.0);
            }

            return sim;
        }

        /// <summary>Some seats' frames with seat 0's put among them.</summary>
        private static Dictionary<int, InputFrame> With(Dictionary<int, InputFrame>? others, InputFrame mine)
        {
            Dictionary<int, InputFrame> frames = others == null
                ? new Dictionary<int, InputFrame>()
                : new Dictionary<int, InputFrame>(others);
            frames[mine.Seat] = mine;
            return frames;
        }

        /// <summary>
        /// Seat 0 taps a quick shove, the others sending their frames all along; steps through
        /// the tick it lands on, and returns that tick's landings.
        /// </summary>
        private static List<SimEvent> Land(MatchSim sim, Dictionary<int, InputFrame>? others = null)
        {
            Sims.Step(sim, With(others, Sims.Frame(0, Vec2.Zero, Shove)));
            Dictionary<int, InputFrame> after = With(others, Sims.Frame(0));
            Sims.Step(sim, after, Ticks.FromSeconds(Rules().ShoveWindup) - 1);
            List<SimEvent> landings = Landings(Sims.Step(sim, after));
            Assert.That(landings, Is.Not.Empty, "the shove lands");
            return landings;
        }

        private static List<SimEvent> Landings(List<SimEvent> events)
        {
            return Sims.Of(events, SimEvent.EventKind.ShoveLanded);
        }

        [Test]
        public void HitstopFreezesBothAndResumes()
        {
            BrawlRules rules = Rules();
            int stop = Ticks.FromSeconds(rules.Hitstop);
            Assert.That(stop, Is.EqualTo(3), "a quick shove stops for about a tenth of a second");
            MatchSim sim = Duel();
            Land(sim);
            PlayerState shover = sim.State.Seats[0];
            PlayerState target = sim.State.Seats[1];
            Assert.That(new[] { shover.Hitstop, target.Hitstop }, Is.EqualTo(new[] { stop, stop }), "both frozen");
            Vec3 shoverAt = shover.Pos;
            Vec3 targetAt = target.Pos;
            int actionTicks = shover.ActionTicks;
            int stagger = target.StaggerTicks;
            for (int frozen = 0; frozen < stop; frozen++)
            {
                Assert.That(shover.IsFrozen() && target.IsFrozen(), Is.True, "frozen tick " + frozen);

                // The shover pushes on with the stick, and still nothing moves.
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Right), Sims.Frame(1)));
                Assert.That(shover.Pos, Is.EqualTo(shoverAt), "the shover holds still");
                Assert.That(target.Pos, Is.EqualTo(targetAt), "the target holds still");
                Assert.That(shover.Action, Is.EqualTo(PlayerState.PlayerAction.Active));
                Assert.That(shover.ActionTicks, Is.EqualTo(actionTicks), "its shove waits");
                Assert.That(target.StaggerTicks, Is.EqualTo(stagger), "its stagger waits");
            }

            Assert.That(shover.IsFrozen() || target.IsFrozen(), Is.False, "the stop is over");
            Assert.That(target.Vel.X, Is.EqualTo(rules.Knockback).Within(0.0001), "the knockback, held back till now");
            Assert.That(shover.Vel.X, Is.EqualTo(-rules.Recoil).Within(0.0001), "and the recoil");
            Sims.Step(sim, Sims.Frame(0));
            Assert.That(target.Pos.X, Is.GreaterThan(targetAt.X), "the target slides away");
            Assert.That(shover.Pos.X, Is.LessThan(shoverAt.X), "the shover rocks back");
            Assert.That(shover.ActionTicks, Is.EqualTo(actionTicks + 1), "its shove goes on where it stopped");
            Assert.That(target.StaggerTicks, Is.EqualTo(stagger - 1));
        }

        [Test]
        public void HitstopDoesNotFreezeOthers()
        {
            int stop = Ticks.FromSeconds(Rules().Hitstop);
            MatchSim sim = Duel(4);
            PlayerState walker = sim.State.Seats[2];
            PlayerState shover = sim.State.Seats[3];
            InputFrame walk = Sims.Frame(2, Vec2.Right);
            Land(sim, Sims.Frames(walk, Sims.Frame(3)));
            Dictionary<int, InputFrame> frames = Sims.Frames(walk, Sims.Frame(3, Vec2.Zero, Shove));
            for (int frozen = 0; frozen < stop; frozen++)
            {
                Assert.That(sim.State.Seats[0].IsFrozen() && sim.State.Seats[1].IsFrozen(), Is.True);
                Vec3 walkedFrom = walker.Pos;
                Sims.Step(sim, frames);
                Assert.That(
                    walker.Pos.X, Is.GreaterThan(walkedFrom.X), "frozen tick " + frozen + ": the walker walks on");
                Assert.That(walker.IsFrozen() || shover.IsFrozen(), Is.False);
            }

            Assert.That(shover.Action, Is.EqualTo(PlayerState.PlayerAction.Windup), "a third seat's press is read");
            Assert.That(shover.ActionTicks, Is.EqualTo(stop - 1), "and its windup runs on");
        }

        /// <summary>The frames of the continuation test's five seats on a tick.</summary>
        private static InputFrame?[] Script(int tick)
        {
            return new InputFrame?[]
            {
                Sims.Frame(0, Vec2.Zero, tick == 0 ? Shove : 0, 0.0),
                Sims.Frame(1, Vec2.Zero, 0, 180.0),
                Sims.Frame(2, Vec2.Zero, tick == 1 ? Shove : 0, 180.0),
                Sims.Frame(3, Vec2.Zero, Brace, 0.0),
                Sims.Frame(4, Vec2.Zero, tick == 0 ? Shove : 0, 180.0),
            };
        }

        [Test]
        public void HitstopSurvivesSnapshotContinuation()
        {
            BrawlRules rules = Rules();

            // Seat 0 lands a quick shove on seat 1; seat 2, behind seat 1, lands one on it
            // while it is frozen; seat 3 braces against seat 4's quick shove, a short stop.
            MatchSim sim = Sims.Sim(5);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3(Apart(), 0.0, 0.0), 180.0);
            Sims.Place(sim, 2, new Vec3(2.0 * Apart(), 0.0, 0.0), 180.0);
            Sims.Place(sim, 3, new Vec3(-8.0, 0.0, 2.0), 0.0);
            Sims.Place(sim, 4, new Vec3(-8.0 + Apart(), 0.0, 2.0), 180.0);
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                sim.Step(Script(tick));
                played.Add(sim.Snapshot());
            }

            int frozenStarts = 0;
            HashSet<int> stops = new HashSet<int>();
            for (int start = 0; start < played.Count - 1; start++)
            {
                bool frozen = false;
                foreach (Dictionary<string, object> entry in Snapshots.Seats(played[start]))
                {
                    if ((int)entry["hitstop"] > 0)
                    {
                        frozen = true;
                        stops.Add((int)entry["hitstop"]);
                    }
                }

                if (!frozen)
                {
                    continue;
                }

                frozenStarts += 1;
                MatchSim resumed = MatchSim.FromSnapshot(played[start], sim.Config);
                int last = SimMath.Min(Ticks.Rate, played.Count - 1 - start);
                for (int offset = 1; offset < last + 1; offset++)
                {
                    resumed.Step(Script(start + offset - 1));
                    if (!Snapshots.Same(resumed.Snapshot(), played[start + offset]))
                    {
                        Assert.Fail("continuation from tick " + start + " diverged at tick " + offset);
                        return;
                    }
                }
            }

            Assert.That(frozenStarts, Is.GreaterThan(0), "resumed from inside a stop");
            Assert.That(
                stops.Contains(Ticks.FromSeconds(rules.HitstopBraced)), Is.True, "a braced stop was resumed");
        }

        [Test]
        public void AFrozenSeatStillTurnsItsLook()
        {
            MatchSim sim = Duel();
            Land(sim);
            PlayerState shover = sim.State.Seats[0];
            double aimed = shover.ShoveFacing;
            foreach (double lookDeg in new[] { 90.0, -135.0 })
            {
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, 0, lookDeg));
                Assert.That(shover.IsFrozen(), Is.True);
                double look = InputFrame.YawAngle(InputFrame.QuantizeYaw(SimMath.DegToRad(lookDeg)));
                Assert.That(shover.Facing, Is.EqualTo(look), "frozen, the look turns it to " + lookDeg + "°");
                Assert.That(shover.Pos, Is.EqualTo(Vec3.Zero), "where it stands");
            }

            Assert.That(shover.ShoveFacing, Is.EqualTo(aimed), "the shove keeps its aim");
        }

        [Test]
        public void MetersAreFrozenDuringTheStop()
        {
            BrawlRules rules = Rules();
            int stop = Ticks.FromSeconds(rules.HitstopBraced);

            // Seat 1 braces facing the shove, so it spends stamina the whole time; seat 0,
            // low on stamina and done waiting, would be regaining it.
            MatchSim sim = Duel();
            InputFrame brace = Sims.Frame(1, Vec2.Zero, Brace);
            List<SimEvent> landings = Land(sim, Sims.Frames(brace));
            Assert.That(landings.Count, Is.EqualTo(1));
            PlayerState shover = sim.State.Seats[0];
            PlayerState target = sim.State.Seats[1];
            Assert.That(target.Bracing, Is.True, "the brace took it");
            Assert.That(target.Hitstop, Is.EqualTo(stop));
            shover.Stamina = rules.StaminaMax * 0.5;
            shover.StaminaWait = 0;
            double[] held = { shover.Stamina, shover.StaminaWait, target.Stamina, target.StaminaWait };
            Assert.That(target.StaminaWait, Is.GreaterThan(0), "the brace has been spending");
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), brace), stop);
            Assert.That(
                new[] { shover.Stamina, shover.StaminaWait, target.Stamina, target.StaminaWait },
                Is.EqualTo(held),
                "no drain, no regen, no wait counted");
            Assert.That(target.Bracing, Is.True, "and the brace holds");
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), brace));
            Assert.That(shover.Stamina, Is.GreaterThan(held[0]), "the shover's stamina comes back");
            Assert.That(target.Stamina, Is.LessThan(held[2]), "the brace spends again");
        }

        [Test]
        public void APressDuringTheStopCountsAsItEnds()
        {
            int stop = Ticks.FromSeconds(Rules().HitstopBraced);

            // Seat 1, braced, is not staggered: only the stop stands between its press and
            // a windup. Held through the stop, the press is read the tick the stop is over.
            MatchSim sim = Duel();
            InputFrame brace = Sims.Frame(1, Vec2.Zero, Brace);
            Land(sim, Sims.Frames(brace));
            PlayerState target = sim.State.Seats[1];
            Assert.That(target.IsStaggered(), Is.False);
            InputFrame press = Sims.Frame(1, Vec2.Zero, Shove);
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), press), stop);
            Assert.That(target.Action, Is.EqualTo(PlayerState.PlayerAction.Idle), "nothing moves on inside the stop");
            Assert.That(target.IsFrozen(), Is.False);
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), press));
            Assert.That(
                target.Action, Is.EqualTo(PlayerState.PlayerAction.Windup), "pressed in the stop, held after: read");
            Assert.That(target.ActionTicks, Is.EqualTo(0), "on the first tick after it");

            // Pressed and let go inside the stop, it never happened.
            MatchSim tapped = Duel();
            Land(tapped, Sims.Frames(brace));
            PlayerState tapper = tapped.State.Seats[1];
            Sims.Step(tapped, Sims.Frames(Sims.Frame(0), press));
            Sims.Step(tapped, Sims.Frames(Sims.Frame(0), brace), stop);
            Assert.That(tapper.Action, Is.EqualTo(PlayerState.PlayerAction.Idle), "a tap inside the stop: nothing");
            Assert.That(tapper.Bracing, Is.True, "and the brace it never let go of holds");
        }

        [Test]
        public void AThirdSeatHittingAFrozenSeatLandsAndTheLongerStopWins()
        {
            BrawlRules rules = Rules();
            int quick = Ticks.FromSeconds(rules.Hitstop);

            // Seat 2 stands behind seat 1 and taps one tick after seat 0: its shove lands on
            // seat 1 while seat 0's stop holds it.
            MatchSim sim = Duel(3);
            Sims.Place(sim, 2, new Vec3(2.0 * Apart(), 0.0, 0.0), 180.0);
            PlayerState target = sim.State.Seats[1];
            Dictionary<int, InputFrame> frames = Sims.Frames(Sims.Frame(0, Vec2.Zero, Shove), Sims.Frame(2));
            Sims.Step(sim, frames);
            frames = Sims.Frames(Sims.Frame(0), Sims.Frame(2, Vec2.Zero, Shove));
            Sims.Step(sim, frames);
            frames[2] = Sims.Frame(2);
            Sims.Step(sim, frames, Ticks.FromSeconds(rules.ShoveWindup) - 2);
            Assert.That(Landings(Sims.Step(sim, frames)).Count, Is.EqualTo(1), "seat 0's lands");
            Assert.That(target.Hitstop, Is.EqualTo(quick));
            List<SimEvent> landings = Landings(Sims.Step(sim, frames));
            Assert.That(landings.Count, Is.EqualTo(1), "seat 2's lands on the frozen seat");
            Assert.That(landings[0].Seat, Is.EqualTo(2));
            Assert.That(landings[0].Target, Is.EqualTo(1));
            Assert.That(target.Hitstop, Is.EqualTo(quick), "a fresh stop outlasts the one left");
            Assert.That(sim.State.Seats[0].Hitstop, Is.EqualTo(quick - 1), "seat 0's own stop runs on");
            Assert.That(target.LastHitBy, Is.EqualTo(2));
            Assert.That(
                Sims.Sent(target).X,
                Is.EqualTo(-rules.Knockback * rules.RestaggerMult).Within(0.0001),
                "the new hit sends it back, a combo on a staggered body");
            Sims.Step(sim, frames, quick);
            Assert.That(target.IsFrozen(), Is.False);
            Assert.That(target.Vel.X, Is.EqualTo(-rules.Knockback * rules.RestaggerMult).Within(0.0001));

            // A stop with more left than a new hit's keeps it: a full charge, then a tap.
            int full = Ticks.FromSeconds(rules.ChargeFull);
            int windup = Ticks.FromSeconds(rules.ShoveWindup);
            MatchSim longer = Duel(3);
            Sims.Place(longer, 2, new Vec3(2.0 * Apart(), 0.0, 0.0), 180.0);
            PlayerState chargedTarget = longer.State.Seats[1];
            int tapAt = full + 1 - windup;
            for (int tick = 0; tick < full + 2; tick++)
            {
                int hold = tick < full ? Shove : 0;
                int tap = tick == tapAt ? Shove : 0;
                Sims.Step(longer, Sims.Frames(Sims.Frame(0, Vec2.Zero, hold), Sims.Frame(2, Vec2.Zero, tap)));
            }

            Assert.That(longer.State.Seats[2].Hitstop, Is.EqualTo(quick), "the tap landed on the frozen seat");
            Assert.That(
                chargedTarget.Hitstop,
                Is.EqualTo(Ticks.FromSeconds(rules.HitstopCharged) - 1),
                "the charge's longer stop is kept");
        }

        [Test]
        public void AChargedHitStopsLongerThanAQuickOne()
        {
            BrawlRules rules = Rules();
            int quick = Ticks.FromSeconds(rules.Hitstop);
            int charged = Ticks.FromSeconds(rules.HitstopCharged);
            int braced = Ticks.FromSeconds(rules.HitstopBraced);
            Assert.That(charged, Is.GreaterThan(quick));
            Assert.That(braced, Is.LessThan(quick));
            MatchSim sim = Duel();
            Land(sim);
            Assert.That(sim.State.Seats[1].Hitstop, Is.EqualTo(quick), "a quick shove");

            MatchSim full = Duel();
            Sims.Step(full, Sims.Frame(0, Vec2.Zero, Shove), Ticks.FromSeconds(rules.ChargeFull));
            Assert.That(Landings(Sims.Step(full, Sims.Frame(0))).Count, Is.EqualTo(1));
            Assert.That(
                new[] { full.State.Seats[0].Hitstop, full.State.Seats[1].Hitstop },
                Is.EqualTo(new[] { charged, charged }),
                "a full charge stops both longer");

            MatchSim clang = Duel();
            Land(clang, Sims.Frames(Sims.Frame(1, Vec2.Zero, Brace)));
            Assert.That(
                new[] { clang.State.Seats[0].Hitstop, clang.State.Seats[1].Hitstop },
                Is.EqualTo(new[] { braced, braced }),
                "a braced hit, briefly");
        }

        [Test]
        public void RecoilIsAppliedOnceWhenAShoveLandsOnTwoBodies()
        {
            BrawlRules rules = Rules();

            // Two bodies 35° either side of the look: outside autoaim, so the shove goes
            // straight ahead, and inside its cone, so it lands on both.
            MatchSim sim = Sims.Sim(3);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            int[] seats = { 1, 2 };
            double[] angles = { 35.0, -35.0 };
            for (int index = 0; index < seats.Length; index++)
            {
                Vec2 along = (Vec2.FromAngle(SimMath.DegToRad(angles[index])).Held()
                    * SimMath.RoundToSingle(Apart() - 0.1)).Held();
                Sims.Place(sim, seats[index], new Vec3(along.X, 0.0, along.Y), 180.0);
            }

            List<SimEvent> landings = Land(sim);
            Assert.That(landings.Count, Is.EqualTo(2), "one shove, two bodies");
            PlayerState shover = sim.State.Seats[0];
            Assert.That(Sims.Sent(shover).Length(), Is.EqualTo(rules.Recoil).Within(0.0001), "rocked back once");
            Sims.Step(sim, Sims.Frame(0), shover.Hitstop);
            Assert.That(new Vec2(shover.Vel.X, shover.Vel.Z).Length(), Is.EqualTo(rules.Recoil).Within(0.0001));
        }
    }
}
