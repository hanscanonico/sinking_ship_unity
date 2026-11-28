using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Ai;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The sim under Unity's own runtime: the golden match — seed 1701, eight seats, every one
    /// a bot, what `make match SEED=1701` prints — played by the editor's Mono, and its
    /// transcript held against the one golden every platform and runtime is held to
    /// (sim/Core.Tests/Golden/golden_1701_8.txt, which .NET records). The sim keeps doubles
    /// and its own trigonometry and power (ExactMath) so that every runtime gives the same
    /// bits: the table .NET worked (exact_math.txt) is worked again here, to the bit, and a
    /// product is seen rounded before it is added to. A run that parts from .NET's is a bug
    /// in the sim's determinism (docs/porting.md, One answer on every machine), not a golden
    /// to record again. How fast Mono steps it is logged, since the time is the machine's.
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
                + runner.Digest.Hex().Substring(0, MatchTranscript.DigestLength) + " · data " + config.DataHash() + "\n" + transcript);

            Assert.That(runner.IsOver(), Is.True, "the match ends");
            Assert.That(
                Lines(transcript),
                Is.EqualTo(Lines(File.ReadAllText(Golden("golden_1701_8"), Encoding.UTF8))),
                "Mono's transcript against the golden of every platform");
        }

        /// <summary>
        /// The table of the sim's maths (sim/Core.Tests/ExactMathTests wrote it under .NET):
        /// a function, its numbers and its answer a line, each as a double's bits.
        /// </summary>
        [Test]
        public void TheMathsTableIsWorkedToTheBit()
        {
            List<string> lines = Lines(File.ReadAllText(Golden("exact_math"), Encoding.UTF8));
            Assert.That(lines.Count, Is.GreaterThan(2000));
            List<string> parted = new List<string>();
            foreach (string line in lines)
            {
                string[] parts = line.Split(' ');
                double a = Bits(parts[1]);
                double b = parts.Length == 4 ? Bits(parts[2]) : 0.0;
                string worked = BitConverter.DoubleToInt64Bits(Worked(parts[0], a, b)).ToString("x16", CultureInfo.InvariantCulture);
                if (worked != parts[parts.Length - 1])
                {
                    parted.Add(line + " but " + worked);
                }
            }

            Assert.That(parted, Is.Empty, "the sim's maths under this runtime against the table");
        }

        /// <summary>
        /// Every number written in Data/, read as the sim's JSON reader reads one, against
        /// what .NET read (sim/Core.Tests/DataNumbersTests wrote data_numbers.txt and works
        /// the table this way): a file a line, its numbers' bits hashed.
        /// </summary>
        [Test]
        public void EveryNumberOfTheDataIsReadAsDotNetReadsIt()
        {
            string dataRoot = Path.Combine(Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..")), "Data");
            Regex number = new Regex(@"-?[0-9]+(\.[0-9]+)?([eE][+-]?[0-9]+)?", RegexOptions.CultureInvariant);
            List<string> files = new List<string>();
            foreach (string path in Directory.GetFiles(dataRoot, "*.json", SearchOption.AllDirectories))
            {
                files.Add(path.Substring(dataRoot.Length).Replace('\\', '/').TrimStart('/'));
            }

            files.Sort(StringComparer.Ordinal);
            List<string> told = new List<string>();
            using (SHA256 hashing = SHA256.Create())
            {
                foreach (string file in files)
                {
                    MatchCollection numbers = number.Matches(File.ReadAllText(Path.Combine(dataRoot, file), Encoding.UTF8));
                    byte[] bits = new byte[numbers.Count * 8];
                    for (int i = 0; i < numbers.Count; i++)
                    {
                        long read = BitConverter.DoubleToInt64Bits(
                            double.Parse(numbers[i].Value, NumberStyles.Float, CultureInfo.InvariantCulture));
                        for (int part = 0; part < 8; part++)
                        {
                            bits[(i * 8) + part] = (byte)(read >> (8 * part));
                        }
                    }

                    StringBuilder line = new StringBuilder(file + " " + numbers.Count.ToString(CultureInfo.InvariantCulture) + " ");
                    foreach (byte part in hashing.ComputeHash(bits))
                    {
                        line.Append(part.ToString("x2", CultureInfo.InvariantCulture));
                    }

                    told.Add(line.ToString());
                }
            }

            Assert.That(told, Is.EqualTo(Lines(File.ReadAllText(Golden("data_numbers"), Encoding.UTF8))), "the data's numbers under this runtime");
        }

        /// <summary>
        /// A product rounded and then a sum rounded, never the two fused: (1 + 2^-27)² less
        /// 1 + 2^-26 is nothing when the square is rounded first, and 2^-54 fused.
        /// </summary>
        [Test]
        public void AProductIsRoundedBeforeItIsAddedTo()
        {
            double a = 1.0 + 7.450580596923828e-09;
            Assert.That(TimesPlus(a, a, -(1.0 + 1.4901161193847656e-08)), Is.EqualTo(0.0));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double TimesPlus(double a, double b, double c)
        {
            return (a * b) + c;
        }

        private static double Worked(string name, double a, double b)
        {
            switch (name)
            {
                case "sin":
                    return SimMath.Sin(a);
                case "cos":
                    return SimMath.Cos(a);
                case "tan":
                    return SimMath.Tan(a);
                case "atan":
                    return SimMath.Atan(a);
                case "asin":
                    return ExactMath.Asin(a);
                case "round":
                    return SimMath.RoundHalfAway(a);
                case "even":
                    return SimMath.RoundHalfEven(a);
                case "single":
                    return SimMath.RoundToSingle(a);
                case "atan2":
                    return SimMath.Atan2(a, b);
                case "pow":
                    return SimMath.Pow(a, b);
                default:
                    throw new ArgumentException(name);
            }
        }

        private static double Bits(string hex)
        {
            return BitConverter.Int64BitsToDouble(long.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        private static string Golden(string name)
        {
            string root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
            string golden = Path.Combine(root, "sim", "Core.Tests", "Golden", name + ".txt");
            Assert.That(File.Exists(golden), Is.True, golden);
            return golden;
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
