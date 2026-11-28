using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Ai;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The sim under Unity's own runtime: the golden match — seed 1701, eight seats, every one
    /// a bot, what `make match SEED=1701` prints — played by the editor's Mono, and its
    /// transcript held against the one .NET recorded for this platform
    /// (sim/Core.Tests/Golden/golden_1701_8.OS-ARCH.txt). The sim keeps doubles so that the
    /// two give the same bits; issue #24 is where they are known not to — the trigonometry is
    /// the platform's —, and a run that parts from .NET's is recorded there, not patched here.
    /// How fast Mono steps it is logged, since the time is the machine's.
    /// </summary>
    public class MonoMatchTests
    {
        private const string Seed = "1701";
        private const int MaxTicks = 900 * Ticks.Rate;

        [Test]
        public void TheGoldenMatchPlaysUnderMonoAsUnderDotNet()
        {
            string root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchChoices chosen = new MatchChoices().WithSeed(Seed);
            Assert.That(chosen.Problems(rules), Is.Empty);
            MatchConfig config = chosen.Config(rules)!;
            Assert.That(config.Problems(), Is.Empty);
            Assert.That(config.DataHash(), Has.Length.EqualTo(64), "the data hash, which reflects over the config");

            Stopwatch watch = Stopwatch.StartNew();
            MatchRunner runner = new MatchRunner(
                MatchSim.Create(config),
                BotInputSource.Fill(config, BotProfile.ForTier(config.DataRoot, config.BotTier)!));
            double made = watch.Elapsed.TotalSeconds;
            MatchTranscript told = new MatchTranscript();
            told.Hit(runner.Sim.Schedule);
            told.Goal(runner.Sim.Config);
            told.Bonuses(runner.Sim.Config);
            watch.Restart();
            double worst = 0.0;
            while (!runner.IsOver() && runner.Tick() < MaxTicks)
            {
                long began = Stopwatch.GetTimestamp();
                told.Add(runner.Step());
                worst = System.Math.Max(worst, (Stopwatch.GetTimestamp() - began) / (double)Stopwatch.Frequency);
            }

            double stepped = watch.Elapsed.TotalSeconds;
            told.Finish(runner);
            string transcript = told.Text();
            UnityEngine.Debug.Log(
                "mono match: made in " + made.ToString("F2", CultureInfo.InvariantCulture) + " s · "
                + runner.Tick() + " ticks in " + stepped.ToString("F2", CultureInfo.InvariantCulture) + " s · "
                + (runner.Tick() / stepped).ToString("F0", CultureInfo.InvariantCulture) + " ticks/s · worst tick "
                + (worst * 1e3).ToString("F1", CultureInfo.InvariantCulture) + " ms · digest "
                + runner.Digest.Hex().Substring(0, MatchTranscript.DigestLength) + "\n" + transcript);

            Assert.That(runner.IsOver(), Is.True, "the match ends");
            string golden = Path.Combine(root, "sim", "Core.Tests", "Golden", "golden_1701_8." + Platform() + ".txt");
            if (!File.Exists(golden))
            {
                Assert.Inconclusive("no golden for " + Platform() + ": .NET has not recorded this platform");
            }

            Assert.That(
                Lines(transcript),
                Is.EqualTo(Lines(File.ReadAllText(golden, Encoding.UTF8))),
                "Mono's transcript against .NET's golden (issue #24)");
        }

        /// <summary>The platform as the goldens name it (sim/Core.Tests/Goldens.cs): OS-ARCH.</summary>
        private static string Platform()
        {
            string os = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "windows"
                : RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "macos" : "linux";
            string arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x86_64";
            return os + "-" + arch;
        }

        private static List<string> Lines(string text)
        {
            List<string> lines = new List<string>();
            foreach (string line in text.Replace("\r", "").Split('\n'))
            {
                if (line.Length != 0)
                {
                    lines.Add(line);
                }
            }

            return lines;
        }
    }
}
