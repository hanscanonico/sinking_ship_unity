using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// MatchSim held to what the Godot game's does (MatchSimGoldens, printed by
    /// tools/godot_goldens/match_sim.gd, the game's extension off) with scripted seats, no
    /// bots: every seat handed a frame a tick drawn from a seeded stream — a walk, a look, a
    /// shove tapped or held, a brace, now and then a jump or a grab.
    ///
    /// Twenty-four brawls of ninety ticks on the steamer as an authored sinking settles and
    /// heels her, eight seats in two rows a shove's reach apart on the points Godot printed;
    /// and the default match on seed 1701 as MatchSim.Create makes it, 750 ticks: its hit as
    /// the transcript tells it, its spawns and the look each starts with — the same, to the
    /// last number — and its events.
    ///
    /// Godot keeps a body's point and speed in 32-bit vectors and the sim keeps 64 bits
    /// (MovementGoldenTests): after one tick every seat and prop is held within a 32-bit
    /// float's rounding of Godot's, and what the tick announced is the same. From then on a
    /// body at a threshold goes one way there and another here, so the later ticks count the
    /// seats and props still with Godot's — the same body, surface, stagger, action,
    /// hit-stop, charge and shoves landed, its point, speed and meters near — and hold how
    /// many are not, and how many brawls tell another run of events, to a few over what was
    /// measured; the test's output says what it measured: 0, 4, 5, 8 and 16 of 360 after
    /// ticks 0, 9, 29, 59 and 89, every brawl telling Godot's events, and the match all 61 of
    /// its events and all fifteen seats and props at its 750th tick within 6e-6.
    /// </summary>
    [Reference]
    [Category("Matches")]
    public class MatchSimGoldenTests
    {
        private const long Seed = 1701;
        private const int Episodes = 24;
        private const int Ticks = 90;
        private const int Seats = 8;
        private const int Apart = 300;
        private const int MatchTicks = 750;
        private const int MatchEvery = 150;
        private static readonly int[] Looks = { 16384, 49152 };

        /// <summary>How near Godot's a point, a speed or a meter is held after one tick.</summary>
        private const double FirstNear = 2e-6;

        /// <summary>How near a seat or a prop still with Godot's is to it, after the later ticks.</summary>
        private const double Near = 1e-4;

        /// <summary>The ticks of a brawl Godot printed, and how many seats and props of all the brawls may be off Godot's after each.</summary>
        private static readonly (int Tick, int Strays)[] Told = { (0, 0), (9, 7), (29, 9), (59, 13), (89, 22) };

        /// <summary>How many of the brawls may tell another run of events than Godot's over their ninety ticks.</summary>
        private const int EventStrays = 2;

        /// <summary>How many seats and props of the match may be off Godot's at its last checkpoint.</summary>
        private const int MatchStrays = 3;

        /// <summary>How many of the match's events, from its last, may come after the first that is not Godot's.</summary>
        private const int MatchEventsShort = 8;

        private static SinkScenario Scenario()
        {
            return TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 240.0, 3.25, 3.0, 12.0 } });
        }

        private static int Int(string word) => int.Parse(word, CultureInfo.InvariantCulture);

        /// <summary>What Godot printed of a run: its events in order, and its other lines by kind and place.</summary>
        private sealed class Printed
        {
            public readonly List<string> Events = new List<string>();
            public readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>();
        }

        private static Dictionary<string, Printed> Read(List<string> told)
        {
            Dictionary<string, Printed> runs = new Dictionary<string, Printed>();
            foreach (string line in MatchSimGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[0] == "told")
                {
                    told.Add(line.Substring(5));
                    continue;
                }

                if (!runs.TryGetValue(words[1], out Printed? run))
                {
                    run = new Printed();
                    runs.Add(words[1], run);
                }

                if (words[0] == "event")
                {
                    run.Events.Add(line);
                }
                else if (words[0] == "spawn" || words[0] == "tick")
                {
                    run.Lines.Add(words[0] + " " + words[2], words);
                }
                else
                {
                    run.Lines.Add(words[0] + " " + words[2] + " " + words[3], words);
                }
            }

            return runs;
        }

        /// <summary>The tallies of one printed tick over every run that has it.</summary>
        private sealed class Tally
        {
            public int Strays;
            public int Asked;
            public double Farthest;
            public readonly List<string> Strayed = new List<string>();
        }

        [Test]
        public void MatchesPlayAsGodots()
        {
            List<string> told = new List<string>();
            Dictionary<string, Printed> runs = Read(told);
            SimRng rng = new SimRng();
            rng.Seed = Seed;
            Tally[] tallies = new Tally[Told.Length];
            for (int index = 0; index < tallies.Length; index++)
            {
                tallies[index] = new Tally();
            }

            int strayedEvents = 0;
            List<string> firstOff = new List<string>();
            for (int episode = 0; episode < Episodes; episode++)
            {
                string named = episode.ToString(CultureInfo.InvariantCulture);
                Printed printed = runs[named];
                BrawlRules rules = TestData.Rules();
                ShipLayout layout = TestData.Layout("steamer");
                MatchConfig config = TestData.AsReference(new MatchConfig(TestData.Root, episode + 1, Seats, rules, layout, Scenario()));
                MatchSim sim = MatchSim.Create(config);
                int start = episode * Apart;
                sim.State.Tick = start;
                int[] looks = new int[Seats];
                foreach (PlayerState player in sim.State.Seats)
                {
                    string[] spawn = printed.Lines["spawn " + player.Seat];
                    double[] point = GoldenText.Numbers(spawn, 3, 3);
                    player.Pos = new Vec3(point[0], point[1], point[2]);
                    player.Surface = sim.Surfaces.Under(player.Pos, rules.StepHeight);
                    Assert.That(player.Surface, Is.EqualTo(Int(spawn[6])), "the deck under seat " + player.Seat + " of brawl " + episode);
                    player.LastLook = Looks[player.Seat / 4];
                    player.Facing = InputFrame.YawAngle(player.LastLook);
                    looks[player.Seat] = player.LastLook;
                }

                List<string> events = Play(sim, named, start, Ticks, rng, looks, printed, tallies, null);
                int same = SameUntil(events, printed.Events);
                if (same < Math.Max(events.Count, printed.Events.Count))
                {
                    strayedEvents++;
                    firstOff.Add("brawl " + episode + " after " + same + " of " + printed.Events.Count + " events");
                }

                // The first tick's events are Godot's, whatever comes later.
                Assert.That(Of(events, 0), Is.EqualTo(Of(printed.Events, 0)), "brawl " + episode + ": the first tick's events");
            }

            for (int index = 0; index < Told.Length; index++)
            {
                TestContext.Out.WriteLine(
                    "after tick " + Told[index].Tick + ": " + tallies[index].Strays + " of " + tallies[index].Asked
                    + " off Godot's, the others within " + tallies[index].Farthest.ToString("G3", CultureInfo.InvariantCulture)
                    + ": " + string.Join("; ", tallies[index].Strayed));
            }

            TestContext.Out.WriteLine(
                strayedEvents + " of " + Episodes + " brawls tell another run of events: " + string.Join("; ", firstOff));
            for (int index = 0; index < Told.Length; index++)
            {
                Assert.That(tallies[index].Asked, Is.GreaterThanOrEqualTo(Episodes * Seats), "tick " + Told[index].Tick);
                Assert.That(
                    tallies[index].Strays,
                    Is.LessThanOrEqualTo(Told[index].Strays),
                    "after tick " + Told[index].Tick + ": " + string.Join("; ", tallies[index].Strayed));
            }

            Assert.That(strayedEvents, Is.LessThanOrEqualTo(EventStrays), string.Join("; ", firstOff));
            TheMatch(rng, runs["match"], told);
        }

        /// <summary>The default match on Seed as MatchSim.Create makes it, played MatchTicks ticks.</summary>
        private static void TheMatch(SimRng rng, Printed printed, List<string> told)
        {
            MatchConfig config = TestData.AsReference(MatchConfig.FromRules(TestData.MatchRules(), Seed, Seats));
            MatchSim sim = MatchSim.Create(config);
            MatchTranscript transcript = new MatchTranscript();
            transcript.Hit(sim.Schedule);
            Assert.That(transcript.Text().TrimEnd('\n').Split('\n'), Is.EqualTo(told.ToArray()), "her hit, as the transcript tells it");
            int[] looks = new int[Seats];
            foreach (PlayerState player in sim.State.Seats)
            {
                string[] spawn = printed.Lines["spawn " + player.Seat];
                double[] point = GoldenText.Numbers(spawn, 3, 3);
                Assert.That(player.Pos, Is.EqualTo(new Vec3(point[0], point[1], point[2])), "seat " + player.Seat + "'s spawn");
                Assert.That(player.Surface, Is.EqualTo(Int(spawn[6])), "the deck under seat " + player.Seat);
                Assert.That(player.LastLook, Is.EqualTo(Int(spawn[7])), "where seat " + player.Seat + " looks");
                looks[player.Seat] = player.LastLook;
            }

            Tally last = new Tally();
            List<string> events = Play(sim, "match", 0, MatchTicks, rng, looks, printed, null, last);
            int same = SameUntil(events, printed.Events);
            TestContext.Out.WriteLine(
                "the match: " + same + " of " + printed.Events.Count + " events the same before one differs ("
                + events.Count + " told here); at its last checkpoint " + last.Strays + " of " + last.Asked
                + " off Godot's, the others within " + last.Farthest.ToString("G3", CultureInfo.InvariantCulture) + ": "
                + string.Join("; ", last.Strayed));

            // What the sinking announces is the timeline's, and its ticks the schedule's: the same.
            Assert.That(Sinking(events), Is.EqualTo(Sinking(printed.Events)), "the sinking's events");
            Assert.That(same, Is.GreaterThanOrEqualTo(printed.Events.Count - MatchEventsShort), "the match's events");
            Assert.That(last.Asked, Is.GreaterThanOrEqualTo(Seats));
            Assert.That(last.Strays, Is.LessThanOrEqualTo(MatchStrays), string.Join("; ", last.Strayed));
        }

        /// <summary>
        /// Steps a sim so many ticks from a start, its seats handed the frames the stream
        /// draws as Godot's script draws them; its events as Godot's script prints them, its
        /// seats and props held to Godot's after the ticks it printed.
        /// </summary>
        private static List<string> Play(
            MatchSim sim,
            string named,
            int start,
            int ticks,
            SimRng rng,
            int[] looks,
            Printed printed,
            Tally[]? tallies,
            Tally? last)
        {
            int seats = sim.Config.Seats;
            Vec2i[] moves = new Vec2i[seats];
            int[] look = (int[])looks.Clone();
            int[] shoveUntil = new int[seats];
            byte[] brace = new byte[seats];
            List<string> events = new List<string>();
            for (int at = 0; at < ticks; at++)
            {
                int tick = start + at;
                InputFrame?[] frames = new InputFrame?[seats];
                for (int seat = 0; seat < seats; seat++)
                {
                    if (at % 8 == 0)
                    {
                        if (rng.RandiRange(0, 7) == 0)
                        {
                            moves[seat] = new Vec2i(0, 0);
                        }
                        else
                        {
                            int x = rng.RandiRange(-127, 127);
                            int y = rng.RandiRange(-127, 127);
                            moves[seat] = InputFrame.ClampAxes(new Vec2i(x, y));
                        }

                        if (rng.RandiRange(0, 1) == 0)
                        {
                            look[seat] = SimMath.PosMod(looks[seat] + rng.RandiRange(-4096, 4096), 65536);
                        }
                        else
                        {
                            look[seat] = rng.RandiRange(0, 65535);
                        }

                        int held = rng.RandiRange(1, 20);
                        shoveUntil[seat] = rng.RandiRange(0, 1) == 0 ? at + held : at;
                        brace[seat] = (byte)(rng.RandiRange(0, 9) == 0 ? 1 : 0);
                    }

                    int buttons = 0;
                    if (at < shoveUntil[seat])
                    {
                        buttons |= InputFrame.Shove;
                    }

                    if (brace[seat] == 1)
                    {
                        buttons |= InputFrame.Brace;
                    }

                    if (rng.RandiRange(0, 39) == 0)
                    {
                        buttons |= InputFrame.Jump;
                    }

                    if (rng.RandiRange(0, 29) == 0)
                    {
                        buttons |= InputFrame.Grab;
                    }

                    frames[seat] = new InputFrame(seat, tick, moves[seat], buttons, look[seat]);
                }

                foreach (SimEvent simEvent in sim.Step(frames))
                {
                    string name = simEvent.Cell.Length != 0
                        ? simEvent.Cell
                        : (simEvent.Platform.Length != 0 ? simEvent.Platform : "-");
                    events.Add(
                        string.Join(
                            " ",
                            "event",
                            named,
                            at,
                            (int)simEvent.Kind,
                            simEvent.Seat,
                            simEvent.Target,
                            simEvent.Prop,
                            simEvent.Railing,
                            simEvent.Credit,
                            simEvent.Place,
                            (int)simEvent.Cause,
                            name));
                }

                if (tallies != null)
                {
                    for (int index = 0; index < Told.Length; index++)
                    {
                        if (Told[index].Tick == at)
                        {
                            Hold(named, at, sim.State, events.Count, printed, at == 0 ? FirstNear : Near, tallies[index]);
                        }
                    }
                }
                else if ((at + 1) % MatchEvery == 0)
                {
                    Tally tally = at + 1 == ticks ? last! : new Tally();
                    Hold(named, at, sim.State, -1, printed, Near, tally);
                }
            }

            return events;
        }

        /// <summary>
        /// Every seat and prop of a state against Godot's after the same tick: one with Godot's
        /// adds how far off it is to the farthest yet; another is counted, and named.
        /// </summary>
        private static void Hold(string named, int at, MatchState state, int events, Printed printed, double near, Tally tally)
        {
            if (at == 0 && events >= 0)
            {
                string[] told = printed.Lines["tick " + at];
                Assert.That(events, Is.EqualTo(Int(told[3])), "brawl " + named + ": the first tick's events");
                Assert.That(state.BrokenRailings().Count, Is.EqualTo(Int(told[4])), "brawl " + named + ": broken railings");
            }

            foreach (PlayerState player in state.Seats)
            {
                string[] words = printed.Lines["seat " + at + " " + player.Seat];
                bool same = (int)player.Body == Int(words[10])
                    && player.Surface == Int(words[11])
                    && player.StaggerTicks == Int(words[12])
                    && (int)player.Action == Int(words[13])
                    && player.Hitstop == Int(words[14])
                    && player.Charge == Int(words[15])
                    && player.Shoves == Int(words[19]);
                double far = Math.Max(
                    Farthest(player.Pos, GoldenText.Numbers(words, 4, 3)), Farthest(player.Vel, GoldenText.Numbers(words, 7, 3)));
                far = Math.Max(far, Math.Abs(player.Stamina - GoldenText.Number(words[16])));
                far = Math.Max(far, Math.Abs(player.Cold - GoldenText.Number(words[17])));
                far = Math.Max(far, Math.Abs(player.FallFrom - GoldenText.Number(words[18])));
                Count("seat " + named + " " + at + " " + player.Seat, same, far, near, tally);
            }

            foreach (PropState prop in state.Props)
            {
                string[] words = printed.Lines["prop " + at + " " + prop.Prop];
                bool same = (int)prop.Body == Int(words[10]) && prop.Surface == Int(words[11]) && prop.Holder == Int(words[12]);
                double far = Math.Max(
                    Farthest(prop.Pos, GoldenText.Numbers(words, 4, 3)), Farthest(prop.Vel, GoldenText.Numbers(words, 7, 3)));
                Count("prop " + named + " " + at + " " + prop.Prop, same, far, near, tally);
            }
        }

        private static void Count(string what, bool same, double far, double near, Tally tally)
        {
            tally.Asked++;
            if (!same || far > near)
            {
                tally.Strays++;
                tally.Strayed.Add(what + (same ? " " : " in another state, ") + far.ToString("G3", CultureInfo.InvariantCulture) + " off");
                return;
            }

            tally.Farthest = Math.Max(tally.Farthest, far);
        }

        private static double Farthest(Vec3 actual, double[] expected)
        {
            return Math.Max(
                Math.Abs(actual.X - expected[0]), Math.Max(Math.Abs(actual.Y - expected[1]), Math.Abs(actual.Z - expected[2])));
        }

        /// <summary>How many events two runs tell the same, in order, before one differs.</summary>
        private static int SameUntil(List<string> one, List<string> other)
        {
            int same = 0;
            while (same < one.Count && same < other.Count && one[same] == other[same])
            {
                same++;
            }

            return same;
        }

        /// <summary>The events of one tick of a run.</summary>
        private static List<string> Of(List<string> events, int at)
        {
            List<string> found = new List<string>();
            foreach (string line in events)
            {
                if (Int(GoldenText.Words(line)[2]) == at)
                {
                    found.Add(line);
                }
            }

            return found;
        }

        /// <summary>The events of a run the sinking announces: those of no seat and no prop.</summary>
        private static List<string> Sinking(List<string> events)
        {
            List<string> found = new List<string>();
            foreach (string line in events)
            {
                string[] words = GoldenText.Words(line);
                int kind = Int(words[3]);
                if (kind >= (int)SimEvent.EventKind.Holed && kind <= (int)SimEvent.EventKind.HullParted
                    && kind != (int)SimEvent.EventKind.KnockedDown)
                {
                    found.Add(line);
                }
            }

            return found;
        }
    }
}
