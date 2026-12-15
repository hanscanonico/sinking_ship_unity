using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// MatchSim in the water, on a second ship, held to what the Godot game's does
    /// (WetMatchGoldens, printed by tools/godot_goldens/wet_match.gd, the game's extension
    /// off) with scripted seats, no bots: every seat handed a frame a tick drawn from a seeded
    /// stream, as MatchSimGoldenTests draws them.
    ///
    /// Twelve brawls of 120 ticks on the trawler as an authored sinking takes her main deck a
    /// metre under and heels her — her decks dry and listing in the first, awash in the last —
    /// eight seats in two rows on the points Godot printed, each with little of its cold meter
    /// left, so the sea takes whoever swims. Then three scenes on her, level and calm, their
    /// seats stood as SimFixtures stands them: "buoy", a seat taking the lifebuoy off her
    /// forecastle rail with a Grab press, two more swimming off her side; "bonus", a seat
    /// taking a Double life at a bonus spot of hers; and "swim", four seats in the sea round
    /// her until the cold has taken three.
    ///
    /// A scene's seats start where Godot's did, to the last bit, and after one tick every seat
    /// and prop of every run is within a 32-bit float's rounding of Godot's, the tick's events
    /// the same. From then on a body at a threshold goes one way there and another here
    /// (MatchSimGoldenTests), so the later ticks count the seats and props still with Godot's
    /// and hold how many are not, and how many runs tell another run of events, to a few over
    /// what was measured; the test's output says what it measured: 0, 4, 6, 5 and 6 of 144
    /// after ticks 0, 9, 29, 59 and 119 — all but one of them in the fifth brawl — every brawl
    /// telling Godot's events, all 227 of them, sixty-odd seats out by the cold among them;
    /// and each scene every event of Godot's and every seat and prop within 3e-6 at every
    /// tick told.
    /// </summary>
    [Reference]
    [Category("Matches")]
    public class WetMatchGoldenTests
    {
        private const long Seed = 2912;
        private const int Seats = 8;
        private const int Episodes = 12;
        private const int Ticks = 120;
        private const int First = 2400;
        private const int Step = 400;
        private const int Ring = 2;
        private static readonly int[] Looks = { 16384, 49152 };

        /// <summary>How near Godot's a point, a speed or a meter is held after one tick.</summary>
        private const double FirstNear = 2e-6;

        /// <summary>How near a seat or a prop still with Godot's is to it, after the later ticks.</summary>
        private const double Near = 1e-4;

        /// <summary>The ticks of a brawl Godot printed, and how many seats and props of all the brawls may be off Godot's after each.</summary>
        private static readonly (int Tick, int Strays)[] Told = { (0, 0), (9, 7), (29, 9), (59, 8), (119, 9) };

        /// <summary>How many of the brawls may tell another run of events than Godot's over their ticks.</summary>
        private const int EventStrays = 1;

        private static SinkScenario Scenario()
        {
            return TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 240.0, 2.2, 2.0, 8.0 } });
        }

        private static int Int(string word) => int.Parse(word, CultureInfo.InvariantCulture);

        /// <summary>What Godot printed of a run: its events in order, and its other lines by kind and place.</summary>
        private sealed class Printed
        {
            public readonly List<string> Events = new List<string>();
            public readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>();
        }

        private static Dictionary<string, Printed> Read()
        {
            Dictionary<string, Printed> runs = new Dictionary<string, Printed>();
            foreach (string line in WetMatchGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (!runs.TryGetValue(words[1], out Printed? run))
                {
                    run = new Printed();
                    runs.Add(words[1], run);
                }

                if (words[0] == "event")
                {
                    run.Events.Add(line);
                }
                else if (words[0] == "spot")
                {
                    run.Lines.Add("spot", words);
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
        public void WetBrawlsPlayAsGodots()
        {
            Dictionary<string, Printed> runs = Read();
            SimRng rng = new SimRng();
            rng.Seed = Seed;
            Tally[] tallies = new Tally[Told.Length];
            int[] told = new int[Told.Length];
            for (int index = 0; index < tallies.Length; index++)
            {
                tallies[index] = new Tally();
                told[index] = Told[index].Tick;
            }

            int strayedEvents = 0;
            int events = 0;
            List<string> firstOff = new List<string>();
            for (int episode = 0; episode < Episodes; episode++)
            {
                string named = episode.ToString(CultureInfo.InvariantCulture);
                Printed printed = runs[named];
                BrawlRules rules = TestData.Rules();
                ShipLayout layout = TestData.Layout("trawler");
                MatchConfig config = TestData.AsReference(new MatchConfig(TestData.Root, episode + 1, Seats, rules, layout, Scenario()));
                MatchSim sim = MatchSim.Create(config);
                int start = First + (episode * Step);
                sim.State.Tick = start;
                foreach (PlayerState player in sim.State.Seats)
                {
                    string[] spawn = printed.Lines["spawn " + player.Seat];
                    double[] point = GoldenText.Numbers(spawn, 3, 3);
                    player.Pos = new Vec3(point[0], point[1], point[2]);
                    player.Surface = sim.Surfaces.Under(player.Pos, rules.StepHeight);
                    Assert.That(
                        player.Surface, Is.EqualTo(Int(spawn[6])), "the deck under seat " + player.Seat + " of brawl " + episode);
                    player.LastLook = Looks[player.Seat / 4];
                    player.Facing = InputFrame.YawAngle(player.LastLook);
                    player.Cold = 1.0 + (0.5 * player.Seat);
                }

                List<string> told2 = Play(sim, named, start, Ticks, told, rng, null, printed, tallies);
                events += printed.Events.Count;
                int same = SameUntil(told2, printed.Events);
                if (same < Math.Max(told2.Count, printed.Events.Count))
                {
                    strayedEvents++;
                    firstOff.Add("brawl " + episode + " after " + same + " of " + printed.Events.Count + " events");
                }

                // The first tick's events are Godot's, whatever comes later.
                Assert.That(Of(told2, 0), Is.EqualTo(Of(printed.Events, 0)), "brawl " + episode + ": the first tick's events");
            }

            for (int index = 0; index < Told.Length; index++)
            {
                TestContext.Out.WriteLine(
                    "after tick " + Told[index].Tick + ": " + tallies[index].Strays + " of " + tallies[index].Asked
                    + " off Godot's, the others within " + tallies[index].Farthest.ToString("G3", CultureInfo.InvariantCulture)
                    + ": " + string.Join("; ", tallies[index].Strayed));
            }

            TestContext.Out.WriteLine(
                strayedEvents + " of " + Episodes + " brawls tell another run of events (" + events + " events in all): "
                + string.Join("; ", firstOff));
            for (int index = 0; index < Told.Length; index++)
            {
                Assert.That(tallies[index].Asked, Is.GreaterThanOrEqualTo(Episodes * Seats), "tick " + Told[index].Tick);
                Assert.That(
                    tallies[index].Strays,
                    Is.LessThanOrEqualTo(Told[index].Strays),
                    "after tick " + Told[index].Tick + ": " + string.Join("; ", tallies[index].Strayed));
            }

            Assert.That(strayedEvents, Is.LessThanOrEqualTo(EventStrays), string.Join("; ", firstOff));

            // The scenes draw their frames on from the brawls' stream, as Godot's script does.
            Buoy(rng, runs["buoy"]);
            Bonus(rng, runs["bonus"]);
            Swim(rng, runs["swim"]);
        }

        /// <summary>
        /// A seat by the ring hung on her forecastle's port rail pressing Grab, one beside it,
        /// and two in the sea off that side.
        /// </summary>
        private static void Buoy(SimRng rng, Printed printed)
        {
            ShipLayout layout = TestData.Layout("trawler");
            MatchSim sim = Sims.Sim(4, Sims.CalmUntil(600.0), layout);
            Vec3 ring = layout.Props[Ring].Pos;
            Sims.Place(sim, 0, ring + new Vec3(0.0, 0.0, 0.6), -90.0);
            Sims.Place(sim, 1, ring + new Vec3(-1.0, 0.0, 1.9), 180.0);
            Sims.Swim(sim, 2, new Vec3(9.5, 0.0, -6.0), 90.0);
            Sims.Swim(sim, 3, new Vec3(6.0, 0.0, -6.0), 90.0);
            sim.State.Seats[3].Cold = 2.0;
            Spawned(sim, "buoy", printed);
            Scene(sim, "buoy", 90, new[] { 0, 9, 29, 59, 89 }, rng, new Dictionary<int, int> { [0] = InputFrame.Grab }, printed, 2);
            Assert.That(
                Kinds(printed.Events),
                Does.Contain((int)SimEvent.EventKind.PropGrabbed).And.Contain((int)SimEvent.EventKind.SeatOut),
                "Godot's scene takes the ring and loses a swimmer to the cold");
        }

        /// <summary>
        /// A seat pressing Grab by a Double life brought aboard at the first of her bonus spots
        /// a body stands clear beside, and one in the sea with a second of cold left.
        /// </summary>
        private static void Bonus(SimRng rng, Printed printed)
        {
            ShipLayout layout = TestData.Layout("trawler");
            List<BonusKind> kinds = new List<BonusKind> { TestData.DoubleLife(), TestData.HighJump() };
            BonusRules bonusRules = TestData.BonusRulesOf(600.0, 45.0, 0.0, 2, kinds);
            MatchSim sim = Sims.BonusSim(bonusRules, 2, layout);
            BrawlRules rules = TestData.Rules();
            int chosen = -1;
            Vec3 beside = Vec3.Zero;
            for (int spot = 0; spot < layout.BonusSpots.Count; spot++)
            {
                beside = (layout.BonusSpots[spot].Point - new Vec3(0.9, 0.0, 0.0)).Held();
                if (sim.Surfaces.Under(beside, rules.StepHeight) == Surfaces.None)
                {
                    continue;
                }

                List<Surfaces.Contact> held = sim.Surfaces.ObstacleContacts(
                    beside, rules.BodyRadius, rules.BodyHeight, rules.StepHeight);
                if (held.Count == 0)
                {
                    chosen = spot;
                    break;
                }
            }

            Assert.That(chosen, Is.EqualTo(Int(printed.Lines["spot"][2])), "the bonus spot a body stands clear beside");
            Sims.BringAboard(sim, chosen, 0);
            Sims.Place(sim, 0, beside, 0.0);
            Sims.Swim(sim, 1, new Vec3(0.0, 0.0, 8.0), -90.0);
            sim.State.Seats[1].Cold = 1.0;
            Spawned(sim, "bonus", printed);
            Scene(sim, "bonus", 60, new[] { 0, 9, 29, 59 }, rng, new Dictionary<int, int> { [0] = InputFrame.Grab }, printed, 2);
            Assert.That(
                Kinds(printed.Events), Does.Contain((int)SimEvent.EventKind.BonusTaken), "Godot's scene takes the bonus");
        }

        /// <summary>Four seats in the sea round her, one to four seconds of cold left.</summary>
        private static void Swim(SimRng rng, Printed printed)
        {
            MatchSim sim = Sims.Sim(4, Sims.CalmUntil(600.0), TestData.Layout("trawler"));
            Vec3[] places =
            {
                new Vec3(0.0, 0.0, 7.0), new Vec3(0.0, 0.0, -7.0), new Vec3(16.0, 0.0, 0.0), new Vec3(-17.5, 0.0, 0.0),
            };
            for (int seat = 0; seat < places.Length; seat++)
            {
                Sims.Swim(sim, seat, places[seat], 90.0 * seat);
                sim.State.Seats[seat].Cold = 1.0 + seat;
            }

            Spawned(sim, "swim", printed);
            Scene(sim, "swim", 150, new[] { 0, 9, 29, 59, 149 }, rng, null, printed, 2);
        }

        /// <summary>Every seat of a scene starts where Godot's did, on the deck it did, looking as it did.</summary>
        private static void Spawned(MatchSim sim, string named, Printed printed)
        {
            foreach (PlayerState player in sim.State.Seats)
            {
                string[] spawn = printed.Lines["spawn " + player.Seat];
                double[] point = GoldenText.Numbers(spawn, 3, 3);
                string what = named + ": seat " + player.Seat;
                Assert.That(player.Pos, Is.EqualTo(new Vec3(point[0], point[1], point[2])), what + "'s place");
                Assert.That(player.Surface, Is.EqualTo(Int(spawn[6])), what + "'s deck");
                Assert.That(player.LastLook, Is.EqualTo(Int(spawn[7])), what + "'s look");
                Assert.That((int)player.Body, Is.EqualTo(Int(spawn[8])), what + "'s body");
            }
        }

        /// <summary>
        /// Plays a scene and holds it to Godot's: its events the same, every one, and no more
        /// than so many of its seats and props off Godot's over the ticks told.
        /// </summary>
        private static void Scene(
            MatchSim sim,
            string named,
            int ticks,
            int[] told,
            SimRng rng,
            Dictionary<int, int>? first,
            Printed printed,
            int strays)
        {
            Tally[] tallies = new Tally[told.Length];
            for (int index = 0; index < told.Length; index++)
            {
                tallies[index] = new Tally();
            }

            List<string> events = Play(sim, named, 0, ticks, told, rng, first, printed, tallies);
            int off = 0;
            int asked = 0;
            double farthest = 0.0;
            List<string> strayed = new List<string>();
            foreach (Tally tally in tallies)
            {
                off += tally.Strays;
                asked += tally.Asked;
                farthest = Math.Max(farthest, tally.Farthest);
                strayed.AddRange(tally.Strayed);
            }

            int same = SameUntil(events, printed.Events);
            TestContext.Out.WriteLine(
                named + ": " + same + " of " + printed.Events.Count + " events the same before one differs ("
                + events.Count + " told here); " + off + " of " + asked + " seats and props off Godot's over its ticks, "
                + "the others within " + farthest.ToString("G3", CultureInfo.InvariantCulture) + ": "
                + string.Join("; ", strayed));
            Assert.That(tallies[0].Strays, Is.EqualTo(0), named + ": after one tick " + string.Join("; ", tallies[0].Strayed));
            Assert.That(events, Is.EqualTo(printed.Events), named + ": its events");
            Assert.That(off, Is.LessThanOrEqualTo(strays), named + ": " + string.Join("; ", strayed));
        }

        /// <summary>
        /// Steps a sim so many ticks from a start, its seats handed the frames the stream draws
        /// as Godot's script draws them — on the first tick, for the seats of first, those
        /// buttons and no stick instead, the draws taken all the same; its events as Godot's
        /// script prints them, its seats and props held to Godot's after the ticks told.
        /// </summary>
        private static List<string> Play(
            MatchSim sim,
            string named,
            int start,
            int ticks,
            int[] told,
            SimRng rng,
            Dictionary<int, int>? first,
            Printed printed,
            Tally[] tallies)
        {
            int seats = sim.Config.Seats;
            Vec2i[] moves = new Vec2i[seats];
            int[] looks = new int[seats];
            foreach (PlayerState player in sim.State.Seats)
            {
                looks[player.Seat] = player.LastLook;
            }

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

                    if (at == 0 && first != null && first.ContainsKey(seat))
                    {
                        frames[seat] = new InputFrame(seat, tick, new Vec2i(0, 0), first[seat], looks[seat]);
                    }
                    else
                    {
                        frames[seat] = new InputFrame(seat, tick, moves[seat], buttons, look[seat]);
                    }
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
                            simEvent.Bonus,
                            simEvent.Spot,
                            name));
                }

                for (int index = 0; index < told.Length; index++)
                {
                    if (told[index] == at)
                    {
                        Hold(named, at, sim.State, events.Count, printed, at == 0 ? FirstNear : Near, tallies[index]);
                    }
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
            string[] told = printed.Lines["tick " + at];
            if (at == 0)
            {
                Assert.That(events, Is.EqualTo(Int(told[3])), named + ": the first tick's events");
                Assert.That(state.BrokenRailings().Count, Is.EqualTo(Int(told[4])), named + ": broken railings");
                Assert.That(state.Bonuses.Count, Is.EqualTo(Int(told[5])), named + ": bonuses aboard");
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
                    && player.Shoves == Int(words[19])
                    && player.Bonuses.Count == Int(words[21])
                    && (int)player.OutCause == Int(words[22]);
                double far = Math.Max(
                    Farthest(player.Pos, GoldenText.Numbers(words, 4, 3)), Farthest(player.Vel, GoldenText.Numbers(words, 7, 3)));
                far = Math.Max(far, Math.Abs(player.Stamina - GoldenText.Number(words[16])));
                far = Math.Max(far, Math.Abs(player.Cold - GoldenText.Number(words[17])));
                far = Math.Max(far, Math.Abs(player.FallFrom - GoldenText.Number(words[18])));
                far = Math.Max(far, Math.Abs(player.Breath - GoldenText.Number(words[20])));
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

        /// <summary>The kinds of the events of a run.</summary>
        private static List<int> Kinds(List<string> events)
        {
            List<int> kinds = new List<int>();
            foreach (string line in events)
            {
                kinds.Add(Int(GoldenText.Words(line)[3]));
            }

            return kinds;
        }
    }
}
