using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Match
{
    /// <summary>
    /// `make match`: one match, headless, as fast as it runs, printed as a transcript — its
    /// iceberg hit and how the must-sink rule came to it (after its goal, under
    /// --goal=survival), one line per exit and per thing the physics does, then the verdict
    /// and the digest — and, under survival, how many seats were still in at the plunge —,
    /// and where the sinking stood at the end and how its bake ends. STOP= (--stop) stops a
    /// match still on then, unfinished; the bake's time and the timeline's size go to stderr,
    /// as the time is the machine's, not the match's.
    ///
    ///   dotnet run --project sim/Match -- --data=Data --seed=1701 --seats=8
    ///
    /// The Godot game's tools/run_match.gd, without its bots and its host: until the bots are
    /// ported every seat stands still (IdleInputSource), and the match is stepped by the one
    /// loop itself (MatchRunner).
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

        /// <summary>A config's match with every seat standing still.</summary>
        public static MatchRunner Idle(MatchConfig config)
        {
            return new MatchRunner(MatchSim.Create(config), IdleInputSource.Fill(config));
        }

        /// <summary>Steps a runner to the end of its match, or to so many ticks.</summary>
        public static string Transcript(MatchRunner runner, int maxTicks)
        {
            MatchTranscript told = new MatchTranscript();
            told.Hit(runner.Sim.Schedule);
            told.Goal(runner.Sim.Config);
            told.Bonuses(runner.Sim.Config);
            while (!runner.IsOver() && runner.Tick() < maxTicks)
            {
                told.Add(runner.Step());
            }

            told.Finish(runner);
            return told.Text();
        }

        public static int Main(string[] arguments)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            MatchArgs args = MatchArgs.Parse(arguments);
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
            MatchRunner runner = Idle(config);
            string transcript = Transcript(runner, Ticks.FromSeconds(args.Seconds));
            Console.Error.WriteLine(
                "match " + watch.Elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture) + " s · "
                + runner.Tick().ToString(CultureInfo.InvariantCulture) + " ticks");
            Console.Out.Write(transcript);
            return 0;
        }
    }
}
