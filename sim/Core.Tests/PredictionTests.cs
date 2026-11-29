using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_prediction.gd. The client (D11): over a wire
    /// 120 ms long each way, jittered and lossy, it moves its own seat on the tick its input
    /// is pressed, predicts what the host then does, and after a shove it could not foresee,
    /// comes back to the host's answer. Over the offline game's honest wire it is the host,
    /// beat for beat.
    /// </summary>
    public class PredictionTests
    {
        private const string Lag = "latency:120,jitter:20,loss:5";

        /// <summary>
        /// How near a prediction must come to the host's answer for the same tick: a few quanta
        /// of the snapshot it started from, grown over the ticks re-run from it.
        /// </summary>
        private const double AgreeM = 0.01;

        /// <summary>Beats for the client's lead to settle before a test looks.</summary>
        private const int Settle = 2 * Ticks.Rate;

        /// <summary>The flat deck's starboard railing, along z 4 from the stern at x -15 to x 2.</summary>
        private const int StarboardSpan = 2;

        /// <summary>A seat that walks along its stick while it is set, looking along its look, with its buttons held.</summary>
        private sealed class Scripted : InputSource
        {
            public readonly int Seat;
            public Vec2 Stick = Vec2.Zero;
            public double LookDeg;
            public int Buttons;

            public Scripted(int seatId)
            {
                Seat = seatId;
            }

            public override InputFrame? NextFrame(int tick)
            {
                int look = InputFrame.QuantizeYaw(SimMath.DegToRad(LookDeg));
                return new InputFrame(Seat, tick, InputFrame.Quantize(Stick), Buttons, look);
            }
        }

        private static NetRules Rules() => NetRules.LoadDefault(TestData.Root);

        /// <summary>
        /// Two seats on the flat deck, standing at the spawns — in an order the match's stream
        /// picks — with the client playing seat 0 through mine and the host running seat 1
        /// through theirs, over a lag, by the rules given or the shipped ones.
        /// </summary>
        private static LoopbackMatch Match(
            Vec3[] spawns, InputSource mine, InputSource theirs, string lag = Lag, NetRules? rules = null)
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            layout.Spawns = new List<Vec3>(spawns);
            MatchConfig config = TestData.Config(2, null, 3, layout);
            List<InputSource?> sources = new List<InputSource?> { null, theirs };
            return new LoopbackMatch(config, rules ?? Rules(), NetConditions.Parse(lag)!, 0, mine, sources);
        }

        private static Dictionary<string, object> Own(LoopbackMatch played)
        {
            return ((List<Dictionary<string, object>>)played.Client.View()["seats"])[0];
        }

        private static Dictionary<string, object> HostSeat(LoopbackMatch played, int seat = 0)
        {
            return ((List<Dictionary<string, object>>)played.Host.Runner.Snapshot["seats"])[seat];
        }

        private static int ViewTick(LoopbackMatch played) => (int)played.Client.View()["tick"];

        /// <summary>
        /// Steps a match some beats, noting per tick the client's first prediction of seat 0
        /// and the host's answer; returns the events the client's view reached.
        /// </summary>
        private static List<SimEvent> Play(
            LoopbackMatch played, int beats, Dictionary<int, Vec3>? predicted = null, Dictionary<int, Vec3>? authority = null)
        {
            List<SimEvent> events = new List<SimEvent>();
            for (int beat = 0; beat < beats; beat++)
            {
                events.AddRange(played.Step());
                int tick = ViewTick(played);
                if (predicted != null && !predicted.ContainsKey(tick))
                {
                    predicted[tick] = (Vec3)Own(played)["pos"];
                }

                if (authority != null)
                {
                    authority[played.Host.Tick()] = (Vec3)HostSeat(played)["pos"];
                }
            }

            return events;
        }

        [Test]
        public void LocalInputMovesOnTheSameTick()
        {
            Scripted mine = new Scripted(0);
            LoopbackMatch played = Match(new[] { new Vec3(-5.0, 0.0, 0.0), new Vec3(5.0, 0.0, 0.0) }, mine, new InputSource());
            Play(played, Settle);
            Vec3 before = (Vec3)Own(played)["pos"];
            int lead = ViewTick(played) - played.Host.Tick();
            Assert.That(lead, Is.GreaterThan(Ticks.FromSeconds(0.12)), "the client runs more than a one-way trip ahead");
            mine.Stick = new Vec2(1.0, 0.0);
            played.Step();
            Vec3 moved = (Vec3)Own(played)["pos"];
            Assert.That(moved, Is.Not.EqualTo(before), "the seat moves on the beat the stick is pushed");
            Assert.That(HostSeat(played)["vel"], Is.EqualTo(Vec3.Zero), "long before the host has heard of it");
        }

        /// <summary>
        /// The other seat stands within reach but out of touch of the walk, so the prediction
        /// is seldom trusted as it stands: snapshot after snapshot resets it and re-runs the
        /// walk.
        /// </summary>
        [Test]
        public void PredictionMatchesAuthorityWithoutContact()
        {
            Scripted mine = new Scripted(0);
            LoopbackMatch played = Match(new[] { new Vec3(-6.0, 0.0, 0.0), new Vec3(-2.0, 0.0, 2.0) }, mine, new InputSource());
            Dictionary<int, Vec3> predicted = new Dictionary<int, Vec3>();
            Dictionary<int, Vec3> authority = new Dictionary<int, Vec3>();
            Play(played, Settle);
            int from = ViewTick(played);
            Vec3 start = (Vec3)HostSeat(played)["pos"];

            // A wavering walk round a square and back, with a turn of the look and a jump on
            // the way: a frame unlike the one before nearly every tick.
            int reRun = 0;
            int beat = 0;
            Vec2[] legs = { new Vec2(0.0, -1.0), new Vec2(1.0, 0.0), new Vec2(0.0, 1.0), new Vec2(-1.0, 0.0) };
            for (int index = 0; index < legs.Length; index++)
            {
                Vec2 leg = legs[index];
                mine.LookDeg += 90.0;
                mine.Buttons = index == 2 ? InputFrame.Jump : 0;
                for (int step = 0; step < Ticks.FromSeconds(0.5); step++)
                {
                    mine.Stick = leg.Rotated(0.6 * SimMath.Sin(beat * 0.9));
                    beat += 1;
                    Play(played, 1, predicted, authority);
                    reRun += played.Client.ResimTicks;
                }
            }

            mine.Stick = Vec2.Zero;
            Play(played, Ticks.Rate, predicted, authority);
            Assert.That(reRun, Is.GreaterThan(2 * Ticks.Rate), "the walk was re-run, snapshot after snapshot");
            int compared = 0;
            double farthest = 0.0;
            foreach (KeyValuePair<int, Vec3> entry in predicted)
            {
                if (entry.Key < from || !authority.ContainsKey(entry.Key))
                {
                    continue;
                }

                compared += 1;
                farthest = Math.Max(farthest, entry.Value.DistanceTo(authority[entry.Key]));
            }

            Assert.That(compared, Is.GreaterThan(2 * Ticks.Rate), "the walk is compared tick by tick");
            Assert.That(farthest, Is.LessThan(AgreeM), "every tick drawn where the host then put it");
            int last = 0;
            foreach (int tick in authority.Keys)
            {
                last = Math.Max(last, tick);
            }

            Assert.That(authority[last].DistanceTo(start), Is.GreaterThan(0.5), "the walk went somewhere");
        }

        [Test]
        public void ReconciliationConvergesAfterARemoteShove()
        {
            Scripted mine = new Scripted(0);
            Scripted shover = new Scripted(1);
            LoopbackMatch played = Match(new[] { new Vec3(-0.6, 0.0, 0.0), new Vec3(0.6, 0.0, 0.0) }, mine, shover);
            Vec3 at = (Vec3)HostSeat(played, 1)["pos"];
            Vec3 target = (Vec3)HostSeat(played, 0)["pos"];
            Vec2 toward = new Vec2(target.X - at.X, target.Z - at.Z);
            shover.LookDeg = SimMath.RadToDeg(toward.Angle());
            Play(played, Settle);
            Dictionary<int, Vec3> predicted = new Dictionary<int, Vec3>();
            Dictionary<int, Vec3> authority = new Dictionary<int, Vec3>();
            Vec3 stood = (Vec3)HostSeat(played)["pos"];
            shover.Buttons = InputFrame.Shove;
            List<SimEvent> events = Play(played, 2, predicted, authority);
            shover.Buttons = 0;
            double largest = 0.0;
            for (int beat = 0; beat < 2 * Ticks.Rate; beat++)
            {
                events.AddRange(Play(played, 1, predicted, authority));
                largest = Math.Max(largest, played.Client.Correction.Length());
            }

            int landed = 0;
            foreach (SimEvent simEvent in events)
            {
                if (simEvent.Kind == SimEvent.EventKind.ShoveLanded && simEvent.Target == 0)
                {
                    landed += 1;
                }
            }

            Assert.That(landed, Is.EqualTo(1), "the host's word of the shove reached the client's view");
            Vec3 shoved = (Vec3)HostSeat(played)["pos"];
            Assert.That(shoved.DistanceTo(stood), Is.GreaterThan(0.5), "the host's seat 1 shoved seat 0 away");
            Assert.That(largest, Is.GreaterThan(0.1), "the client could not foresee it, and was corrected");
            int settled = ViewTick(played) - Ticks.FromSeconds(0.5);
            double farthest = 0.0;
            foreach (KeyValuePair<int, Vec3> entry in predicted)
            {
                if (entry.Key >= settled && authority.ContainsKey(entry.Key))
                {
                    farthest = Math.Max(farthest, entry.Value.DistanceTo(authority[entry.Key]));
                }
            }

            Assert.That(farthest, Is.LessThan(AgreeM), "and once it settled, the prediction is the host's again");
        }

        /// <summary>A client over an honest wire beside the host end it hears from, its config and its codec.</summary>
        private static MatchClient Client(
            MatchConfig config, out LoopbackTransport hostEnd, out WireCodec codec)
        {
            NetClock clock = new NetClock();
            NetConditions honest = new NetConditions();
            hostEnd = new LoopbackTransport(0, clock, honest, SeedStreams.Derive(1, 0));
            LoopbackTransport clientEnd = new LoopbackTransport(1, clock, honest, SeedStreams.Derive(1, 1));
            LoopbackTransport.Link(hostEnd, clientEnd);
            codec = new WireCodec(WireCodec.MatchHash(config, Rules()));
            return new MatchClient(config, Rules(), clientEnd, 0, 0, new Scripted(0));
        }

        [Test]
        public void ASnapshotWithoutSomeSeatsKeepsThem()
        {
            MatchConfig config = TestData.Config(3);
            MatchClient client = Client(config, out LoopbackTransport hostEnd, out WireCodec codec);
            Vec3 first = (Vec3)((List<Dictionary<string, object>>)client.View()["seats"])[1]["pos"];
            MatchSim host = MatchSim.Create(config);
            Sims.Place(host, 1, new Vec3(4.0, 0.0, 2.5));
            Sims.Place(host, 2, new Vec3(-4.0, 0.0, -2.5));
            for (int tick = 0; tick < 5; tick++)
            {
                host.Step(new List<InputFrame?>());
            }

            Dictionary<string, object> partial = host.Snapshot();
            List<Dictionary<string, object>> all = (List<Dictionary<string, object>>)partial["seats"];
            partial["seats"] = new List<Dictionary<string, object>> { all[0], all[2] };
            hostEnd.Send(1, codec.EncodeSnapshot(partial, -1, -1, 0));
            for (int beat = 0; beat < 10; beat++)
            {
                client.Sample();
                client.Step();
            }

            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)client.View()["seats"];
            Assert.That(seats.Count, Is.EqualTo(3), "every seat is still drawn");
            Assert.That(seats[1]["pos"], Is.EqualTo(first), "the one left out where it was last known");
            Vec3 third = (Vec3)seats[2]["pos"];
            Assert.That(third.DistanceTo(new Vec3(-4.0, 0.0, -2.5)), Is.LessThan(0.002));
            Assert.That(client.Sim.State.Tick, Is.GreaterThanOrEqualTo(5), "and the prediction runs on from the snapshot");
        }

        /// <summary>
        /// After a stall the newest snapshot is past every frame sampled: the seat leaps to it,
        /// and the leap is a correction the scene draws away rather than a snap.
        /// </summary>
        [Test]
        public void ASnapshotPastTheFramesSampledIsACorrection()
        {
            MatchConfig config = TestData.Config(2);
            MatchClient client = Client(config, out LoopbackTransport hostEnd, out WireCodec codec);
            Vec3 was = (Vec3)((List<Dictionary<string, object>>)client.View()["seats"])[0]["pos"];
            MatchSim host = MatchSim.Create(config);
            Sims.Place(host, 0, was + new Vec3(2.0, 0.0, 1.0));
            for (int tick = 0; tick < 5; tick++)
            {
                host.Step(new List<InputFrame?>());
            }

            hostEnd.Send(1, codec.EncodeSnapshot(host.Snapshot(), -1, -1, 0));
            client.Sample();
            client.Step();
            Assert.That(client.Sim.State.Tick, Is.EqualTo(5), "the prediction leapt to the snapshot");
            Vec3 off = client.Correction - new Vec3(2.0, 0.0, 1.0);
            Assert.That(Math.Max(Math.Abs(off.X), Math.Max(Math.Abs(off.Y), Math.Abs(off.Z))), Is.LessThanOrEqualTo(0.002));
        }

        /// <summary>
        /// A two-seat match on a deck 0.4 m out of a sea that rises 2 m in 8 s — it ends — the
        /// seats at the spawns (in the match stream's order), over a lag.
        /// </summary>
        private static LoopbackMatch SinkingMatch(Vec3[] spawns, InputSource mine, InputSource theirs, string lag)
        {
            ShipLayout layout = Sims.LowDeck(0.4);
            layout.Spawns = new List<Vec3>(spawns);
            SinkScenario sinking = TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 8.0, 2.0, 0.0, 0.0 } });
            MatchConfig config = TestData.Config(2, sinking, 5, layout);
            List<InputSource?> sources = new List<InputSource?> { null, theirs };
            return new LoopbackMatch(config, Rules(), NetConditions.Parse(lag)!, 0, mine, sources);
        }

        /// <summary>What a beat's events were, comparably.</summary>
        private static List<string> Told(object events)
        {
            List<string> told = new List<string>();
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)events)
            {
                told.Add(string.Format(
                    CultureInfo.InvariantCulture, "{0} {1} {2} {3}", entry["tick"], entry["kind"], entry["seat"], entry["target"]));
            }

            return told;
        }

        [Test]
        public void OfflineTheViewIsTheHostsSnapshotOfTheSameBeat()
        {
            Scripted mine = new Scripted(0);
            Scripted theirs = new Scripted(1);
            LoopbackMatch played = SinkingMatch(new[] { new Vec3(-0.6, 0.0, 0.0), new Vec3(0.6, 0.0, 0.0) }, mine, theirs, "");
            int beats = 0;
            string differ = "";
            int reRun = 0;
            while (!played.Host.IsOver() && beats < 30 * Ticks.Rate)
            {
                // Both shove and walk about, so the match has contact, falls and the sea.
                mine.Buttons = beats % 20 < 3 ? InputFrame.Shove : 0;
                mine.Stick = Vec2.FromAngle(beats * 0.05) * 0.6;
                mine.LookDeg = beats * 3.0;
                theirs.Buttons = beats % 25 < 3 ? InputFrame.Shove : 0;
                theirs.LookDeg = 180.0 - (beats * 2.0);
                played.Step();
                beats += 1;
                reRun += played.Client.ResimTicks;
                Dictionary<string, object> view = played.Client.View();
                Dictionary<string, object> host = played.Host.Runner.Snapshot;
                if (differ.Length != 0)
                {
                    continue;
                }

                if ((int)view["tick"] != (int)host["tick"] || (int)view["phase"] != (int)host["phase"])
                {
                    differ = "beat " + beats + ": tick " + view["tick"] + " phase " + view["phase"]
                        + ", host's " + host["tick"] + " " + host["phase"];
                }

                List<Dictionary<string, object>> hostSeats = (List<Dictionary<string, object>>)host["seats"];
                List<Dictionary<string, object>> viewSeats = (List<Dictionary<string, object>>)view["seats"];
                for (int index = 0; index < hostSeats.Count; index++)
                {
                    if (!WireCodec.WithinQuantum("seats", hostSeats[index], viewSeats[index]))
                    {
                        differ = "beat " + beats + ": seat " + index + " is not the host's";
                    }
                }

                if (played.Client.Correction != Vec3.Zero)
                {
                    differ = "beat " + beats + ": corrected by " + TestData.Text(played.Client.Correction);
                }

                if (string.Join("|", Told(view["events"])) != string.Join("|", Told(host["events"])))
                {
                    differ = "beat " + beats + ": events " + string.Join("|", Told(view["events"]))
                        + ", host's " + string.Join("|", Told(host["events"]));
                }
            }

            Assert.That(played.Host.IsOver(), Is.True, "the match ended");
            Assert.That(beats, Is.GreaterThan(2 * Ticks.Rate), "after a while");
            Assert.That(differ, Is.EqualTo(""), "every beat, the view is the host's snapshot of it");
            Assert.That(reRun, Is.EqualTo(0), "and nothing was ever re-run");
            Assert.That(played.Client.IsOver(), Is.True, "the client saw the verdict the beat it came");
        }

        [Test]
        public void OverALyingWireOthersAreDrawnInterpDelayBehind()
        {
            Scripted walker = new Scripted(1);
            LoopbackMatch played = Match(new[] { new Vec3(-10.0, 0.0, -2.0), new Vec3(-10.0, 0.0, 2.0) }, new Scripted(0), walker);
            walker.Stick = new Vec2(0.5, 0.0);
            Dictionary<int, Vec3> walked = new Dictionary<int, Vec3>();
            for (int beat = 0; beat < Settle + Ticks.Rate; beat++)
            {
                played.Step();
                walked[played.Host.Tick()] = (Vec3)HostSeat(played, 1)["pos"];
            }

            Vec3 drawn = (Vec3)((List<Dictionary<string, object>>)played.Client.View()["seats"])[1]["pos"];
            int at = -1;
            foreach (KeyValuePair<int, Vec3> entry in walked)
            {
                if (entry.Value.DistanceTo(drawn) < 0.001)
                {
                    at = entry.Key;
                }
            }

            int behind = played.Client.HostTick() - at;
            int delay = Rules().InterpTicks();
            Assert.That(at, Is.GreaterThan(0), "seat 1 is drawn where the host had it at some tick");
            Assert.That(behind, Is.InRange(delay - 1, delay + 1), "interp_delay behind the newest snapshot");
            int lead = ViewTick(played) - played.Client.HostTick();
            Assert.That(lead, Is.GreaterThan(2 * Ticks.FromSeconds(0.12)), "and its own seat a round trip ahead");
        }

        [Test]
        public void ABodyComingWithinReachForcesAFullRewind()
        {
            Scripted walker = new Scripted(1);

            // The reset that comes now and then put off, so the first one is the contact's.
            NetRules patient = Rules().Copy();
            patient.TrustLimit = 60.0;
            LoopbackMatch played = Match(
                new[] { new Vec3(-12.0, 0.0, 0.0), new Vec3(4.0, 0.0, 0.0) }, new Scripted(0), walker, Lag, patient);
            Dictionary<int, Vec3> predicted = new Dictionary<int, Vec3>();
            Dictionary<int, Vec3> authority = new Dictionary<int, Vec3>();
            Play(played, Settle, predicted, authority);
            Vec3 mine = (Vec3)HostSeat(played, 0)["pos"];
            Vec3 from = (Vec3)HostSeat(played, 1)["pos"];
            walker.Stick = new Vec2(mine.X - from.X, mine.Z - from.Z).Normalized();
            walker.LookDeg = SimMath.RadToDeg(walker.Stick.Angle());
            Dictionary<int, Vec3> walked = new Dictionary<int, Vec3>();
            int trusted = 0;
            double rewoundAt = double.PositiveInfinity;
            for (int beat = 0; beat < 3 * Ticks.Rate; beat++)
            {
                Play(played, 1, predicted, authority);
                walked[played.Host.Tick()] = (Vec3)HostSeat(played, 1)["pos"];
                MatchClient client = played.Client;
                if (client.HowReconciled == MatchClient.Reconciled.Trusted)
                {
                    trusted += 1;
                }
                else if (client.HowReconciled == MatchClient.Reconciled.Rewound && double.IsPositiveInfinity(rewoundAt))
                {
                    // How far apart the snapshot it met had the two.
                    Vec3 other = walked.TryGetValue(client.HostTick(), out Vec3 there) ? there : from;
                    Vec3 known = authority[client.HostTick()] - other;
                    rewoundAt = new Vec2(known.X, known.Z).Length();
                }
            }

            BrawlRules rules = TestData.Rules();
            double touch = (2.0 * rules.BodyRadius) + rules.ShoveReach;
            Assert.That(trusted, Is.GreaterThan(Ticks.Rate), "far apart, the prediction stands without a rewind");
            Assert.That(rewoundAt, Is.InRange(touch, 10.0), "a body coming within reach forces one, early");
            double farthest = 0.0;
            foreach (KeyValuePair<int, Vec3> entry in predicted)
            {
                if (authority.ContainsKey(entry.Key))
                {
                    farthest = Math.Max(farthest, entry.Value.DistanceTo(authority[entry.Key]));
                }
            }

            Assert.That(farthest, Is.LessThan(AgreeM), "and every tick was predicted where the host had it");
        }

        /// <summary>Seat 0's view: the longest run of beats a match went on without its own seat moving, over some beats.</summary>
        private static int LongestStill(LoopbackMatch played, int beats)
        {
            Vec3 was = (Vec3)Own(played)["pos"];
            int still = 0;
            int longest = 0;
            for (int beat = 0; beat < beats; beat++)
            {
                played.Step();
                Vec3 now = (Vec3)Own(played)["pos"];
                still = now == was ? still + 1 : 0;
                longest = Math.Max(longest, still);
                was = now;
            }

            return longest;
        }

        /// <summary>
        /// However still a body stands in a snapshot, it may be knocked away at the fastest the
        /// rules move anything and slide down the heeled deck on top of that: a seat within
        /// that reach of it over the span is not clear of it, and one beyond is.
        /// </summary>
        [Test]
        public void AStillBodyIsNearWithinAKnockbackAndASlide()
        {
            MatchConfig config = TestData.Config(2, Sims.Tilted(0.0, 12.0));
            BrawlRules rules = config.Rules;
            MatchSim sim = MatchSim.Create(config);
            Vec3 at = new Vec3(-6.0, 0.0, 0.0);
            Sims.Place(sim, 0, at);
            List<Vec3> path = new List<Vec3>();
            for (int index = 0; index < Ticks.FromSeconds(0.3) + 1; index++)
            {
                path.Add(at);
            }

            double span = (path.Count - 1) * Ticks.SecondsPerTick;
            double fastest = Math.Max(
                Math.Max(rules.WalkSpeed, rules.VaultSpeed),
                Math.Max(rules.ChargedKnockback, Math.Max(rules.Knockback, rules.CrateKnockback)));
            double pull = rules.Gravity * SimMath.Sin(SimMath.DegToRad(12.0));
            double reach = (2.0 * rules.BodyRadius) + rules.ShoveReach + ((fastest + (pull * span)) * span);
            ContactWatch watch = new ContactWatch(config, sim.Schedule);
            Sims.Place(sim, 1, at + new Vec3(reach - 0.05, 0.0, 0.0));
            Assert.That(watch.Clear(sim.Snapshot(), 0, path, 0), Is.False, "within reach");
            Sims.Place(sim, 1, at + new Vec3(reach + 0.05, 0.0, 0.0));
            Assert.That(watch.Clear(sim.Snapshot(), 0, path, 0), Is.True, "beyond it");
        }

        [Test]
        public void ARailingBrokenFarAwayIsGoneFromThePrediction()
        {
            Scripted mine = new Scripted(0);
            mine.LookDeg = 90.0;
            LoopbackMatch played = Match(new[] { new Vec3(0.0, 0.0, 0.0), new Vec3(-12.0, 0.0, -3.0) }, mine, new InputSource());
            Play(played, Settle);
            Vec3 stood = (Vec3)HostSeat(played)["pos"];
            Assert.That(stood.Length(), Is.LessThan(0.02), "seat 0 stands mid-deck");

            // Broken as a body slammed into it far along would: out of reach of seat 0, whose
            // own record goes on agreeing with the prediction's.
            played.Host.Runner.Sim.State.RailingHp[StarboardSpan] = 0.0;
            int broke = played.Host.Tick();
            int goneAfter = -1;
            Dictionary<int, Vec3> predicted = new Dictionary<int, Vec3>();
            Dictionary<int, Vec3> authority = new Dictionary<int, Vec3>();
            double largest = 0.0;
            for (int beat = 0; beat < 3 * Ticks.Rate; beat++)
            {
                if (beat == Ticks.Rate)
                {
                    mine.Stick = new Vec2(0.0, 1.0);
                }

                Play(played, 1, predicted, authority);
                double held = played.Client.Sim.State.RailingHp[StarboardSpan];
                if (goneAfter < 0 && held == 0.0)
                {
                    goneAfter = played.Host.Tick() - broke;
                }

                largest = Math.Max(largest, played.Client.Correction.Length());
            }

            Assert.That(goneAfter, Is.InRange(0, Ticks.FromSeconds(0.3)), "gone from it within a round trip");
            Vec3 walked = (Vec3)HostSeat(played)["pos"];
            Assert.That(walked.Z, Is.GreaterThan(4.5), "seat 0 walked out where the railing was");
            Assert.That(largest, Is.LessThan(0.03), "and was never corrected by more than a few centimetres");
            double farthest = 0.0;
            foreach (KeyValuePair<int, Vec3> entry in predicted)
            {
                if (entry.Key > broke && authority.ContainsKey(entry.Key))
                {
                    farthest = Math.Max(farthest, entry.Value.DistanceTo(authority[entry.Key]));
                }
            }

            Assert.That(farthest, Is.LessThan(AgreeM), "every tick predicted where the host had it");
        }

        [Test]
        public void ACrateMovedFarAwayIsMovedInThePrediction()
        {
            ShipLayout layout = TestData.Crated(new List<ShipProp> { TestData.Crate(new Vec3(12.0, 0.0, -2.0)) });
            layout.Spawns = new List<Vec3> { new Vec3(-2.0, 0.0, 2.0), new Vec3(-14.0, 0.0, -2.0) };
            MatchConfig config = TestData.Config(2, null, 3, layout);
            List<InputSource?> sources = new List<InputSource?> { null, new InputSource() };
            LoopbackMatch played = new LoopbackMatch(config, Rules(), NetConditions.Parse(Lag)!, 0, new Scripted(0), sources);
            Play(played, Settle);

            // Moved as a shove far from seat 0 would.
            PropState crate = played.Host.Runner.Sim.State.Props[0];
            crate.Pos = crate.Pos + new Vec3(0.0, 0.0, 1.5);
            int moved = played.Host.Tick();
            int caughtUp = -1;
            for (int beat = 0; beat < Ticks.Rate; beat++)
            {
                played.Step();
                Vec3 held = played.Client.Sim.State.Props[0].Pos;
                if (caughtUp < 0 && held.DistanceTo(crate.Pos) < 0.01)
                {
                    caughtUp = played.Host.Tick() - moved;
                }
            }

            Assert.That(caughtUp, Is.InRange(0, Ticks.FromSeconds(0.3)), "moved in it within a round trip");
        }

        /// <summary>
        /// A bonus that came aboard on the plan (#310), then taken far from seat 0 — gone from
        /// the host's snapshot, seat 0's record agreeing all the while — is gone from the
        /// prediction too: a Grab press there would take what the host has, not what it had.
        /// </summary>
        [Test]
        public void ABonusTakenFarAwayIsGoneFromThePrediction()
        {
            ShipLayout layout = TestData.BelowDecks();
            layout.Spawns = new List<Vec3> { new Vec3(5.0, 0.0, 0.0), new Vec3(12.0, 0.0, 2.0) };
            MatchConfig config = TestData.Config(2, Sims.CalmUntil(600.0), 3, layout);
            config.BonusRules = TestData.BonusRulesOf(0.5);
            List<InputSource?> sources = new List<InputSource?> { null, new InputSource() };
            LoopbackMatch played = new LoopbackMatch(config, Rules(), NetConditions.Parse(Lag)!, 0, new Scripted(0), sources);
            Play(played, Settle);
            Assert.That(played.Client.Sim.State.Bonuses.Count, Is.EqualTo(1), "it came aboard in the prediction too");
            played.Host.Runner.Sim.State.Bonuses.Clear();
            int taken = played.Host.Tick();
            int goneAfter = -1;
            for (int beat = 0; beat < Ticks.Rate; beat++)
            {
                played.Step();
                if (goneAfter < 0 && played.Client.Sim.State.Bonuses.Count == 0)
                {
                    goneAfter = played.Host.Tick() - taken;
                }
            }

            Assert.That(goneAfter, Is.InRange(0, Ticks.FromSeconds(0.3)), "gone from it within a round trip");
        }

        /// <summary>
        /// The other seat, swimming with its cold all but spent, is pulled out on the host the
        /// tick after: the prediction, which only repeats its last input, ends the match on it
        /// — and is not trusted on, so seat 0 walks on.
        /// </summary>
        [Test]
        public void APredictionEndedByAPhantomDoesNotFreezeTheSeat()
        {
            Scripted mine = new Scripted(0);
            LoopbackMatch played = Match(new[] { new Vec3(-8.0, 0.0, 3.0), new Vec3(8.0, 0.0, -3.0) }, mine, new InputSource());
            Play(played, Settle);
            mine.Stick = new Vec2(0.5, 0.0);
            Assert.That(LongestStill(played, Ticks.FromSeconds(0.5)), Is.LessThanOrEqualTo(1), "seat 0 walks");
            MatchSim host = played.Host.Runner.Sim;
            Vec3 near = (Vec3)HostSeat(played)["pos"] + new Vec3(1.0, 0.0, 3.0);
            Sims.Swim(host, 1, near);
            host.State.Seats[1].Cold = 0.3;
            played.Step();

            // Out of the sea, far off and warm: nothing near seat 0 the host knows of.
            Sims.Place(host, 1, new Vec3(12.0, 0.0, -3.0));
            host.State.Seats[1].Cold = TestData.Rules().ColdMeter;
            int still = LongestStill(played, Ticks.Rate);
            Assert.That(played.Host.IsOver(), Is.False, "the host's match goes on");
            Assert.That(still, Is.LessThanOrEqualTo(2), "and seat 0 never stands still for more than a lost snapshot");
        }

        [Test]
        public void ATrustedPredictionIsStillResetNowAndThen()
        {
            LoopbackMatch played = Match(new[] { new Vec3(-12.0, 0.0, 0.0), new Vec3(12.0, 0.0, 0.0) }, new Scripted(0), new InputSource());
            Play(played, Settle);
            int limit = Rules().TrustTicks();
            int resetAt = played.Client.HostTick();
            int longest = 0;
            int resets = 0;
            int trusted = 0;
            for (int beat = 0; beat < 4 * Ticks.Rate; beat++)
            {
                played.Step();
                switch (played.Client.HowReconciled)
                {
                    case MatchClient.Reconciled.Trusted:
                        trusted += 1;
                        break;
                    case MatchClient.Reconciled.Rewound:
                        resets += 1;
                        longest = Math.Max(longest, played.Client.HostTick() - resetAt);
                        resetAt = played.Client.HostTick();
                        break;
                }
            }

            longest = Math.Max(longest, played.Client.HostTick() - resetAt);
            Assert.That(trusted, Is.GreaterThan(2 * Ticks.Rate), "far apart, the prediction is trusted");
            Assert.That(resets, Is.GreaterThan(1), "and still reset");
            Assert.That(longest, Is.LessThanOrEqualTo(limit + Ticks.FromSeconds(0.1)), "at least every trust_limit");
        }
    }
}
