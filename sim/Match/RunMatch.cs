using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Match
{
    /// <summary>
    /// `make match`: one bots-only match, headless, as fast as it runs, printed as a transcript — its
    /// iceberg hit and how the must-sink rule came to it, one line per exit and per thing the
    /// physics does, then the verdict and the digest and how many seats were still in at the
    /// plunge, and where the sinking stood at the end and how its bake ends. STOP= (--stop) stops a
    /// match still on then, unfinished; the bake's time and the timeline's size go to stderr,
    /// and how fast the match was stepped (ticks a second, its worst tick, how many took over
    /// a thirtieth of a second) and what a step allocated (its median, p90 and worst, in KB),
    /// as the time is the machine's, not the match's. TRACE= (--trace) writes the running
    /// digest of every tick to a file, for finding the tick two builds part on.
    ///
    ///   dotnet run --project sim/Match -- --data=Data --seed=1701 --seats=8
    ///
    /// The Godot game's tools/run_match.gd, without its host: every seat is a bot of the
    /// config's tier (BotInputSource), and the match is stepped by the one loop itself
    /// (MatchRunner).
    /// </summary>
    public static class RunMatch
    {
        public const long DefaultSeed = 1701;

        /// <summary>
        /// The command line's match choices: the arguments', their seed DefaultSeed when none
        /// is given.
        /// </summary>
        public static MatchChoices Choices(MatchArgs args)
        {
            MatchChoices chosen = args.Choices;
            return chosen.SeedText.Length != 0
                ? chosen
                : chosen.WithSeed(DefaultSeed.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// The match the command line chooses under the default match data: null, every
        /// problem written to problems, when its choices have any, or the config they make
        /// has any of its own.
        /// </summary>
        public static MatchConfig? ChosenConfig(MatchArgs args, List<string> problems)
        {
            MatchChoices chosen = Choices(args);
            MatchRules matchRules = MatchRules.Load(args.Data);
            problems.AddRange(chosen.Problems(matchRules));
            if (problems.Count == 0)
            {
                MatchConfig config = chosen.Config(matchRules)!;
                problems.AddRange(config.Problems());
                if (problems.Count == 0)
                {
                    return config;
                }
            }

            return null;
        }

        /// <summary>A config's match with every seat a bot of its tier.</summary>
        public static MatchRunner BotsOnly(MatchConfig config)
        {
            return BotsOnly(MatchSim.Create(config));
        }

        /// <summary>A match with every seat a bot of its config's tier.</summary>
        public static MatchRunner BotsOnly(MatchSim sim)
        {
            MatchConfig config = sim.Config;
            return new MatchRunner(sim, BotInputSource.Fill(config, BotProfile.ForTier(config.DataRoot, config.BotTier)!));
        }

        /// <summary>
        /// Steps a runner to the end of its match, or to so many ticks; with a trace, one line
        /// per tick written there (Traced), as
        /// tools/godot_goldens/match_transcript.gd writes the Godot game's; with a list to
        /// time into, the seconds each tick took to step, which are the machine's; with
        /// something to do between steps, done before each, untimed; and with a list to weigh
        /// into, the bytes each step allocated on this thread — the garbage a tick leaves the
        /// collector, Mono's in the game — not the transcript's own.
        /// </summary>
        public static string Transcript(
            MatchRunner runner,
            int maxTicks,
            TextWriter? trace = null,
            List<double>? stepSeconds = null,
            Action<MatchRunner>? beforeStep = null,
            List<long>? stepBytes = null)
        {
            MatchTranscript told = new MatchTranscript();
            told.Hit(runner.Sim.Schedule);
            told.Bonuses(runner.Sim.Config);
            while (!runner.IsOver() && runner.Tick() < maxTicks)
            {
                beforeStep?.Invoke(runner);
                long began = Stopwatch.GetTimestamp();
                long allocated = GC.GetAllocatedBytesForCurrentThread();
                List<SimEvent> events = runner.Step();
                stepBytes?.Add(GC.GetAllocatedBytesForCurrentThread() - allocated);
                told.Add(events);
                if (stepSeconds != null)
                {
                    stepSeconds.Add((Stopwatch.GetTimestamp() - began) / (double)Stopwatch.Frequency);
                }

                if (trace != null)
                {
                    trace.Write(Traced(runner));
                }
            }

            told.Finish(runner);
            return told.Text();
        }

        /// <summary>
        /// A trace's line for the tick a runner has just stepped: its tick, its running digest
        /// and every seat's frame of the tick before — walk, buttons and look.
        /// </summary>
        public static string Traced(MatchRunner runner)
        {
            StringBuilder line = new StringBuilder();
            line.Append(runner.Tick().ToString(CultureInfo.InvariantCulture));
            line.Append(' ').Append(runner.Digest.Hex().Substring(0, 16));
            for (int seat = 0; seat < runner.Sim.Config.Seats; seat++)
            {
                InputFrame frame = runner.InputLog.Frame(runner.Tick() - 1, seat)!.Value;
                line.Append(' ').Append(frame.Move.X.ToString(CultureInfo.InvariantCulture));
                line.Append(',').Append(frame.Move.Y.ToString(CultureInfo.InvariantCulture));
                line.Append(',').Append(frame.Buttons.ToString(CultureInfo.InvariantCulture));
                line.Append(',').Append(frame.LookYaw.ToString(CultureInfo.InvariantCulture));
            }

            return line.Append((char)10).ToString();
        }

        public static int Main(string[] arguments)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            foreach (string argument in arguments)
            {
                if (argument.StartsWith("--census", StringComparison.Ordinal))
                {
                    // `make census`: how her sinkings go over many seeds (SinkVariety).
                    return SinkVariety.Run(arguments);
                }
            }

            string tracePath = "";
            bool warm = false;
            List<string> passed = new List<string>();
            foreach (string argument in arguments)
            {
                if (argument.StartsWith("--trace=", StringComparison.Ordinal))
                {
                    tracePath = argument.Substring("--trace=".Length);
                }
                else if (argument == "--warm")
                {
                    warm = true;
                }
                else
                {
                    passed.Add(argument);
                }
            }

            MatchArgs args = MatchArgs.Parse(passed.ToArray());
            foreach (string unknown in args.Unknown)
            {
                Console.Error.WriteLine("unknown argument " + unknown);
            }

            List<string> problems = new List<string>();
            MatchConfig? config = ChosenConfig(args, problems);
            if (config == null)
            {
                Console.Error.WriteLine(string.Join("\n", problems));
                return 1;
            }

            Stopwatch watch = Stopwatch.StartNew();
            SinkTimeline? timeline = config.Schedule().Timeline();
            double took = watch.Elapsed.TotalSeconds;
            if (timeline != null)
            {
                Console.Error.WriteLine(
                    "bake " + took.ToString("F2", CultureInfo.InvariantCulture) + " s · "
                    + timeline.Steps.ToString(CultureInfo.InvariantCulture) + " steps · "
                    + timeline.Count().ToString(CultureInfo.InvariantCulture) + " of "
                    + timeline.States.ToString(CultureInfo.InvariantCulture) + " states kept · "
                    + (timeline.Size() / 1e3).ToString("F1", CultureInfo.InvariantCulture) + " kB");
            }

            watch.Restart();
            MatchSim sim = MatchSim.Create(config);
            ShapeWarmer.Rest? rest = null;
            System.Threading.Tasks.Task<int>? resting = null;
            double restSeconds = 0.0;
            if (warm)
            {
                // Her shapes warmed as the game warms them (ShapeWarmer): what her making and her
                // first minutes ask for ahead, before her bots are made, who take their floors from
                // them; the rest on another thread while she is played, taken in between her steps
                // before it is asked for (MatchLoop.TakeRest). The same match, without the ticks that
                // build them.
                Stopwatch warming = Stopwatch.StartNew();
                rest = ShapeWarmer.Ahead(sim);
                Console.Error.WriteLine("warm ahead " + warming.Elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture) + " s");
                if (rest != null)
                {
                    ShapeWarmer.Rest begun = rest;
                    resting = System.Threading.Tasks.Task.Run(() =>
                    {
                        Stopwatch restWatch = Stopwatch.StartNew();
                        int built = begun.Warm();
                        restSeconds = restWatch.Elapsed.TotalSeconds;
                        return built;
                    });
                }
            }

            void TakeRest(MatchRunner stepping)
            {
                if (rest == null || (stepping.Tick() < rest.By && !resting!.IsCompleted))
                {
                    return;
                }

                int shapes = resting!.GetAwaiter().GetResult();
                int kept = rest.TakeIn();
                rest = null;
                Console.Error.WriteLine(
                    "warm rest " + restSeconds.ToString("F2", CultureInfo.InvariantCulture) + " s · "
                    + shapes.ToString(CultureInfo.InvariantCulture) + " shapes, "
                    + kept.ToString(CultureInfo.InvariantCulture) + " taken in before tick "
                    + stepping.Tick().ToString(CultureInfo.InvariantCulture));
            }

            MatchRunner runner = BotsOnly(sim);
            Action<MatchRunner>? beforeStep = warm ? TakeRest : null;
            string transcript;
            List<double> stepSeconds = new List<double>();
            List<long> stepBytes = new List<long>();
            if (tracePath.Length != 0)
            {
                using StreamWriter trace = new StreamWriter(tracePath, false, new UTF8Encoding(false));
                transcript = Transcript(runner, Ticks.FromSeconds(args.Seconds), trace, stepSeconds, beforeStep, stepBytes);
            }
            else
            {
                transcript = Transcript(runner, Ticks.FromSeconds(args.Seconds), null, stepSeconds, beforeStep, stepBytes);
            }

            // How fast she plays here: a tick has a thirtieth of a second at 30 Hz.
            double stepped = 0.0;
            double worst = 0.0;
            int worstTick = 0;
            int late = 0;
            for (int tick = 0; tick < stepSeconds.Count; tick++)
            {
                stepped += stepSeconds[tick];
                late += stepSeconds[tick] > Ticks.SecondsPerTick ? 1 : 0;
                if (stepSeconds[tick] > worst)
                {
                    worst = stepSeconds[tick];
                    worstTick = tick + 1;
                }
            }

            Console.Error.WriteLine(
                "match " + watch.Elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture) + " s · "
                + runner.Tick().ToString(CultureInfo.InvariantCulture) + " ticks · "
                + (stepped > 0.0 ? stepSeconds.Count / stepped : 0.0).ToString("F0", CultureInfo.InvariantCulture)
                + " ticks/s · worst tick " + (worst * 1e3).ToString("F1", CultureInfo.InvariantCulture) + " ms at "
                + worstTick.ToString(CultureInfo.InvariantCulture) + " · "
                + late.ToString(CultureInfo.InvariantCulture) + " over a thirtieth of a second");

            // What a tick leaves the collector: in the game every collection marks her whole heap.
            if (stepBytes.Count != 0)
            {
                stepBytes.Sort();
                Console.Error.WriteLine(
                    "garbage " + Kilobytes(stepBytes[stepBytes.Count / 2]) + " KB a tick median · "
                    + Kilobytes(stepBytes[stepBytes.Count * 9 / 10]) + " p90 · "
                    + Kilobytes(stepBytes[stepBytes.Count - 1]) + " worst");
            }

            Console.Out.Write(transcript);
            return 0;
        }

        private static string Kilobytes(long bytes)
        {
            return (bytes / 1024.0).ToString("F0", CultureInfo.InvariantCulture);
        }
    }
}
