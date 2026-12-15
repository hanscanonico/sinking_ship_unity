using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Movement and Hazards held to what the Godot game's do (MovementGoldens, printed by
    /// tools/godot_goldens/movement.gd, the game's extension off): forty episodes of sixty
    /// ticks on the steamer, each a world made anew as a match makes its own, on an authored
    /// sinking that heels her to 30° — eight seats on the points Godot printed, handed seeded
    /// walks, braces, jumps and knocks, her props sliding as she tilts — the tick run as
    /// MatchSim runs it without its shoves and its water rules.
    ///
    /// Godot keeps a body's point and speed in 32-bit vectors, rounding each every tick; the
    /// sim keeps 64 bits. So after one tick every seat and prop is held within a 32-bit
    /// float's rounding of Godot's (FirstNear), and what is counted or chosen — its body, its
    /// surface, its stagger, the tick's events — the same. From then on the roundings add up,
    /// and a body that stands at a threshold goes one way there and another here: one
    /// walking along a wall it just touches as it meets a rail's end, a crate pinned in a
    /// corner, whose point stays Godot's while the speed its contacts leave it does not. So
    /// the later ticks count the seats and props still with Godot's — the same body, surface
    /// and stagger, within Near of its point and speed — and hold how many are not to
    /// Strays, a few over what was measured — 2 of 600 after the tenth tick, 10 after the
    /// thirtieth, 20 after the sixtieth, and the others within 6.5e-6, 1.6e-5 and 1.9e-5; the
    /// test's output names them, and the trigonometry may round another way on another
    /// machine and move a body across a threshold. The golden is what showed the three
    /// points held as Godot's vectors hold them (Movement.Hold, Hazards.Hold,
    /// Hazards.Knock): without them 5, 13 and 46 strayed.
    /// </summary>
    [Reference]
    public class MovementGoldenTests
    {
        private const int Seats = 8;
        private const int Ticks = 60;
        private const int Apart = 450;
        private const long Seed = 20;

        /// <summary>How near Godot's a point or a speed is held after one tick, in metres and metres a second.</summary>
        private const double FirstNear = 2e-6;

        /// <summary>How near a seat or a prop still with Godot's is to it, after the later ticks.</summary>
        private const double Near = 2e-5;

        /// <summary>The ticks of an episode Godot printed, and how many seats and props of all its episodes may be off Godot's after each.</summary>
        private static readonly (int Tick, int Strays)[] Told = { (0, 0), (9, 4), (29, 14), (59, 28) };

        private static SinkScenario Scenario()
        {
            return TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 600.0, 2.0, 6.0, 30.0 } });
        }

        /// <summary>What Godot printed, a line's words by its kind, episode, tick or seat, and index.</summary>
        private static Dictionary<string, string[]> Printed()
        {
            Dictionary<string, string[]> printed = new Dictionary<string, string[]>();
            foreach (string line in MovementGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                string key = words[0] + " " + words[1] + " " + words[2];
                if (words[0] == "seat" || words[0] == "prop")
                {
                    key += " " + words[3];
                }

                printed.Add(key, words);
            }

            return printed;
        }

        private static int Int(string word) => int.Parse(word, CultureInfo.InvariantCulture);

        [Test]
        public void BodiesAndPropsMoveAsGodots()
        {
            Dictionary<string, string[]> printed = Printed();
            SimRng rng = new SimRng();
            rng.Seed = Seed;
            int episodes = 0;
            while (printed.ContainsKey("tick " + episodes + " 0"))
            {
                episodes++;
            }

            Assert.That(episodes, Is.EqualTo(40), "every episode Godot printed");
            int[] strays = new int[Told.Length];
            int[] asked = new int[Told.Length];
            double[] farthest = new double[Told.Length];
            List<string>[] strayed = new List<string>[Told.Length];
            for (int index = 0; index < Told.Length; index++)
            {
                strayed[index] = new List<string>();
            }

            for (int episode = 0; episode < episodes; episode++)
            {
                Episode(episode, rng, printed, strays, asked, farthest, strayed);
            }

            for (int index = 0; index < Told.Length; index++)
            {
                TestContext.Out.WriteLine(
                    "after tick " + Told[index].Tick + ": " + strays[index] + " of " + asked[index]
                    + " off Godot's, the others within " + farthest[index].ToString("G3", CultureInfo.InvariantCulture)
                    + ": " + string.Join("; ", strayed[index]));
            }

            for (int index = 0; index < Told.Length; index++)
            {
                Assert.That(asked[index], Is.GreaterThanOrEqualTo(episodes * Seats), "tick " + Told[index].Tick);
                Assert.That(
                    strays[index],
                    Is.LessThanOrEqualTo(Told[index].Strays),
                    "after tick " + Told[index].Tick + ": " + string.Join("; ", strayed[index]));
            }
        }

        private static void Episode(
            int episode,
            SimRng rng,
            Dictionary<string, string[]> printed,
            int[] strays,
            int[] asked,
            double[] farthest,
            List<string>[] strayed)
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout("steamer");
            MatchConfig config = TestData.AsReference(new MatchConfig(TestData.Root, 1, Seats, rules, layout, Scenario()));
            SinkSchedule schedule = config.Schedule();
            ShapeStock stock = config.Shapes();
            Surfaces surfaces = new Surfaces(layout, config.Grid(), ShapeStock.DeckOf(stock, layout, config.Grid()));
            bool turns = config.Sea().CapsizedMovement;
            Faces faces = new Faces(layout, surfaces, rules.BraceHoldsTo, turns, stock);
            Pieces pieces = new Pieces(layout, schedule, faces, rules.BraceHoldsTo, turns, config.Sea(), stock);
            Currents? currents = Currents.OfPiece(config, schedule, 0);
            Hazards hazards = new Hazards(config, surfaces, 0, pieces, currents);
            Falls? falls = Falls.OfPiece(config, schedule, 0, currents);
            Movement movement = new Movement(rules, faces, hazards, config.Grid(), 0, currents, falls);
            MatchState state = new MatchState();
            state.MatchSeed = 1;
            state.Rng = SeedStreams.Derive(1, "match");
            state.Phase = MatchState.MatchPhase.Live;
            state.Props = PropState.FromLayout(layout);
            state.RailingHp = new double[layout.Railings.Count];
            Array.Fill(state.RailingHp, rules.RailingHp);
            state.Up = new List<int> { (int)Faces.Up.Deck };
            for (int piece = 1; piece < pieces.Count(); piece++)
            {
                state.Up.Add(-1);
            }

            int start = episode * Apart;
            pieces.Honour(0, schedule.PoseAt(start), state.BrokenRailings(), state.Props);
            List<SeatRules> rulesBySeat = new List<SeatRules>();
            for (int seat = 0; seat < Seats; seat++)
            {
                PlayerState player = new PlayerState(seat);
                string[] spawn = printed["spawn " + episode + " " + seat];
                double[] point = GoldenText.Numbers(spawn, 3, 3);
                player.Pos = new Vec3(point[0], point[1], point[2]);
                player.Surface = surfaces.Under(player.Pos, rules.StepHeight);
                Assert.That(player.Surface, Is.EqualTo(Int(spawn[6])), "the deck under seat " + seat + " of episode " + episode);
                player.Stamina = rules.StaminaMax;
                player.Cold = rules.ColdMeter;
                player.Breath = rules.BreathMeter;
                state.Seats.Add(player);
                rulesBySeat.Add(SeatRules.Of(rules, null));
            }

            int stagger = Core.Ticks.FromSeconds(rules.Stagger);
            int count = 0;
            for (int at = 0; at < Ticks; at++)
            {
                int tick = start + at;
                List<SimEvent> events = new List<SimEvent>();
                ShipPose pose = schedule.PoseAt(tick);
                pieces.Honour(0, pose, state.BrokenRailings(), state.Props);
                ShipPose framed = movement.Face(state, pose.OfPiece(0), tick, events);
                foreach (PlayerState player in state.Seats)
                {
                    if (at % 8 == 0)
                    {
                        if (rng.RandiRange(0, 7) == 0)
                        {
                            player.LastMove = new Vec2i(0, 0);
                        }
                        else
                        {
                            int x = rng.RandiRange(-127, 127);
                            int y = rng.RandiRange(-127, 127);
                            player.LastMove = InputFrame.ClampAxes(new Vec2i(x, y));
                        }

                        player.Bracing = rng.RandiRange(0, 9) == 0;
                    }

                    if (rng.RandiRange(0, 39) == 0 && !player.IsFrozen() && !player.IsStaggered())
                    {
                        if (movement.CanLeap(player, framed))
                        {
                            movement.Leap(player, framed, rules.JumpHeight);
                        }
                    }

                    if (rng.RandiRange(0, 59) == 0)
                    {
                        double angle = rng.RandiRange(0, 255) / 256.0 * SimMath.Tau;

                        // The knock is handed over as the 32-bit vector Godot's script made of it.
                        player.Vel = new Vec3(
                            SimMath.Cos(angle) * rules.Knockback, player.Vel.Y, SimMath.Sin(angle) * rules.Knockback).Held();
                        player.StaggerTicks = stagger;
                    }
                }

                movement.Forces(state.Seats, framed, rulesBySeat);
                double[] feetBefore = movement.Move(state, state.Seats, framed, tick, events);
                movement.Ground(state.Seats, tick, events, feetBefore);
                hazards.Step(state, pose, tick, events);
                movement.Unface(state);
                count += events.Count;
                for (int index = 0; index < Told.Length; index++)
                {
                    if (Told[index].Tick == at)
                    {
                        Hold(episode, at, state, count, printed, index, strays, asked, farthest, strayed[index]);
                    }
                }
            }
        }

        /// <summary>
        /// Every seat and prop of a state against Godot's after the same tick: one with Godot's
        /// — its body, surface and stagger the same, its point and speed near — adds how far off
        /// it is to the farthest yet; another is counted, and named. After the first tick the
        /// tick's events and broken railings are Godot's too.
        /// </summary>
        private static void Hold(
            int episode,
            int at,
            MatchState state,
            int events,
            Dictionary<string, string[]> printed,
            int index,
            int[] strays,
            int[] asked,
            double[] farthest,
            List<string> strayed)
        {
            string when = episode + " " + at;
            double near = at == 0 ? FirstNear : Near;
            if (at == 0)
            {
                string[] told = printed["tick " + when];
                Assert.That(events, Is.EqualTo(Int(told[3])), "episode " + episode + ": the first tick's events");
                Assert.That(state.BrokenRailings().Count, Is.EqualTo(Int(told[4])), "episode " + episode + ": broken railings");
            }

            foreach (PlayerState player in state.Seats)
            {
                string[] words = printed["seat " + when + " " + player.Seat];
                bool same = (int)player.Body == Int(words[10]) && player.Surface == Int(words[11])
                    && player.StaggerTicks == Int(words[12]);
                double far = Math.Max(
                    Farthest(player.Pos, GoldenText.Numbers(words, 4, 3)), Farthest(player.Vel, GoldenText.Numbers(words, 7, 3)));
                far = Math.Max(far, Math.Abs(player.FallFrom - GoldenText.Number(words[13])));
                Count("seat " + when + " " + player.Seat, same, far, near, index, strays, asked, farthest, strayed);
            }

            foreach (PropState prop in state.Props)
            {
                string[] words = printed["prop " + when + " " + prop.Prop];
                bool same = (int)prop.Body == Int(words[10]) && prop.Surface == Int(words[11]);
                double far = Math.Max(
                    Farthest(prop.Pos, GoldenText.Numbers(words, 4, 3)), Farthest(prop.Vel, GoldenText.Numbers(words, 7, 3)));
                Count("prop " + when + " " + prop.Prop, same, far, near, index, strays, asked, farthest, strayed);
            }
        }

        private static void Count(
            string what,
            bool same,
            double far,
            double near,
            int index,
            int[] strays,
            int[] asked,
            double[] farthest,
            List<string> strayed)
        {
            asked[index]++;
            if (!same || far > near)
            {
                strays[index]++;
                strayed.Add(what + (same ? " " : " in another state, ") + far.ToString("G3", CultureInfo.InvariantCulture) + " off");
                return;
            }

            farthest[index] = Math.Max(farthest[index], far);
        }

        private static double Farthest(Vec3 actual, double[] expected)
        {
            return Math.Max(
                Math.Abs(actual.X - expected[0]), Math.Max(Math.Abs(actual.Y - expected[1]), Math.Abs(actual.Z - expected[2])));
        }
    }
}
