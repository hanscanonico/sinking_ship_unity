using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Match
{
    /// <summary>
    /// How she went down, one way a sinking, so a census of many seeds tells whether her
    /// sinkings look alike (the Rust game's ADR 0146, its bots::sink_variety): how she lay going
    /// down — capsized, a lasting list, aground, afloat, level, by the head or by the stern —
    /// and whether she broke up; how long it took, and how the must-sink rule came to it.
    /// </summary>
    public sealed class SinkVariety
    {
        /// <summary>How she lay going down.</summary>
        public enum Way
        {
            Capsized,
            Listed,
            ByTheHead,
            ByTheStern,
            Level,
            Aground,
            Afloat,
        }

        /// <summary>Degrees: under this much trim all the way down to her plunge, she went level.</summary>
        public const double LevelDeg = 8.0;

        /// <summary>Physics seconds: a sinking this quick is fast, one past the second slow.</summary>
        public const double FastSeconds = 1200.0;
        public const double SlowSeconds = 3600.0;

        public Way How;
        public bool Broke;

        /// <summary>Physics seconds; infinite where she never went.</summary>
        public double GoneAt;

        /// <summary>Degrees: the most she trimmed and heeled before her plunge.</summary>
        public double MostTrim;
        public double MostHeel;
        public List<OutcomeClassifier.Outcome> Labels = new List<OutcomeClassifier.Outcome>();

        /// <summary>Her wounds, a mirrored cause's two sides counted, 1 for a lone hit; their words.</summary>
        public int Gashes = 1;
        public List<string> Told = new List<string>();

        /// <summary>How the must-sink rule came to it (MustSink.Choice).</summary>
        public int Rung;
        public bool Sure;
        public int Draws;
        public int Thrown;
        public int Bakes;

        /// <summary>A chosen sinking's way, its choice's counts with it.</summary>
        public static SinkVariety Of(MustSink.Choice choice)
        {
            SinkVariety sinking = OfTimeline(choice.Timeline!);
            sinking.Gashes = Math.Max(choice.Wounds.Count, 1);
            List<IcebergHit> wounds = choice.Wounds.Count == 0 ? new List<IcebergHit> { choice.Hit! } : choice.Wounds;
            foreach (IcebergHit wound in wounds)
            {
                string words = wound.Told.Length != 0 ? wound.Told : MatchTranscript.SureHitTold;
                if (!sinking.Told.Contains(words))
                {
                    sinking.Told.Add(words);
                }
            }

            sinking.Rung = choice.Rung;
            sinking.Sure = choice.Sure;
            sinking.Draws = choice.Draws;
            sinking.Thrown = choice.Thrown;
            sinking.Bakes = choice.Bakes;
            return sinking;
        }

        /// <summary>A timeline's way: its labels, and how she lay until her plunge.</summary>
        public static SinkVariety OfTimeline(SinkTimeline timeline)
        {
            SinkVariety sinking = new SinkVariety();
            sinking.Labels = OutcomeClassifier.Labels(timeline);
            sinking.GoneAt = timeline.IsGone() ? timeline.GoneAt : double.PositiveInfinity;
            double plunges = sinking.GoneAt;
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Kind == SinkTimeline.EventKind.Plunging)
                {
                    plunges = happened.Seconds;
                    break;
                }
            }

            for (int frame = 0; frame < timeline.Count(); frame++)
            {
                if (timeline.Times[frame] > plunges)
                {
                    break;
                }

                double[] leans = OutcomeClassifier.LeansAt(timeline, frame);
                sinking.MostTrim = Math.Max(sinking.MostTrim, Math.Abs(leans[0]));
                sinking.MostHeel = Math.Max(sinking.MostHeel, Math.Abs(leans[1]));
            }

            if (sinking.Has(OutcomeClassifier.Outcome.Capsized))
            {
                sinking.How = Way.Capsized;
            }
            else if (sinking.Has(OutcomeClassifier.Outcome.OntoHerSide) || sinking.Has(OutcomeClassifier.Outcome.HeavyList))
            {
                sinking.How = Way.Listed;
            }
            else if (sinking.Has(OutcomeClassifier.Outcome.Aground))
            {
                sinking.How = Way.Aground;
            }
            else if (!timeline.IsGone())
            {
                sinking.How = Way.Afloat;
            }
            else if (sinking.MostTrim < LevelDeg)
            {
                sinking.How = Way.Level;
            }
            else
            {
                sinking.How = sinking.Has(OutcomeClassifier.Outcome.ByTheHead) ? Way.ByTheHead : Way.ByTheStern;
            }

            sinking.Broke = sinking.Has(OutcomeClassifier.Outcome.BrokeInTwo) || sinking.Has(OutcomeClassifier.Outcome.BrokeInThree);
            return sinking;
        }

        public static string NameOf(Way way)
        {
            switch (way)
            {
                case Way.Capsized:
                    return "capsized";
                case Way.Listed:
                    return "lasting list";
                case Way.ByTheHead:
                    return "by the head";
                case Way.ByTheStern:
                    return "by the stern";
                case Way.Level:
                    return "level";
                case Way.Aground:
                    return "aground";
                default:
                    return "afloat";
            }
        }

        /// <summary>What the census counts: how she lay going down, and whether she broke up.</summary>
        public string Counted()
        {
            return Broke ? NameOf(How) + ", broke up" : NameOf(How);
        }

        public string Pace()
        {
            return GoneAt <= FastSeconds ? "fast" : (GoneAt <= SlowSeconds ? "steady" : "slow");
        }

        public string Origin()
        {
            return Sure ? "sure hit" : (Rung > 0 ? "heavier rung" : "drawn");
        }

        /// <summary>One seed's line of the census.</summary>
        public string Line()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0,-24} gone {1,6:0} s  trim {2,5:0.0}  heel {3,5:0.0}  gashes {4}  {5,-12} {6}d {7}t {8}b  {9}  [{10}]",
                Counted(), GoneAt, MostTrim, MostHeel, Gashes, Origin(), Draws, Thrown, Bakes,
                OutcomeClassifier.Told(Labels), string.Join("; ", Told));
        }

        private bool Has(OutcomeClassifier.Outcome label) => Labels.Contains(label);

        /// <summary>
        /// Each seed's sinking of a ship of a Data folder's fleet, on her open sea or the
        /// scenario named, in the seeds' order: each chosen by the must-sink rule as her match
        /// chooses it, the seeds side by side on the machine's threads.
        /// </summary>
        public static List<SinkVariety> Census(string dataRoot, string ship, string? setting, IReadOnlyList<long> seeds)
        {
            // Her structure, scenario and sea loaded once a thread: nothing of one is shared.
            using ThreadLocal<(ShipStructure, SinkScenario, SeaPhysics)> loaded = new ThreadLocal<(ShipStructure, SinkScenario, SeaPhysics)>(() =>
            {
                Fleet fleet = new Fleet(dataRoot);
                ShipLayout layout = fleet.Layout(ship) ?? throw new ArgumentException("no ship " + ship);
                SinkScenario scenario = (setting == null ? fleet.Scenario(ship) : fleet.Setting(setting))
                    ?? throw new ArgumentException("no scenario " + (setting ?? ship));
                return (layout.Structure!, scenario, SeaPhysics.LoadDefault(dataRoot));
            });
            SinkVariety[] found = new SinkVariety[seeds.Count];
            Parallel.For(0, seeds.Count, at =>
            {
                (ShipStructure structure, SinkScenario scenario, SeaPhysics sea) = loaded.Value;
                MustSink.Choice choice = MustSink.Choose(structure, scenario, SeedStreams.Derive(seeds[at], "sink"), sea);
                found[at] = Of(choice);
            });
            return new List<SinkVariety>(found);
        }

        /// <summary>
        /// `make census`: each seed's way, then the census of them — how she lay going down,
        /// how fast, how the rule came to it, how often she broke up — and 1 where one way takes
        /// more than most of them. --data=FOLDER --ship=NAME --scenario=NAME --census=FROM..TO --most=SHARE.
        /// </summary>
        public static int Run(IReadOnlyList<string> arguments)
        {
            string data = "Data";
            string ship = "titanic";
            string? setting = null;
            long from = 1;
            long to = 200;
            double most = 0.4;
            foreach (string argument in arguments)
            {
                int cut = argument.IndexOf('=');
                string name = cut < 0 ? argument : argument.Substring(0, cut);
                string value = cut < 0 ? "" : argument.Substring(cut + 1);
                switch (name)
                {
                    case "--data":
                        data = value;
                        break;
                    case "--ship":
                        ship = value;
                        break;
                    case "--scenario":
                        setting = value.Length == 0 ? null : value;
                        break;
                    case "--census":
                        int dots = value.IndexOf("..", StringComparison.Ordinal);
                        if (dots > 0)
                        {
                            from = long.Parse(value.Substring(0, dots), CultureInfo.InvariantCulture);
                            to = long.Parse(value.Substring(dots + 2), CultureInfo.InvariantCulture);
                        }

                        break;
                    case "--most":
                        most = double.Parse(value, CultureInfo.InvariantCulture);
                        break;
                    default:
                        Console.Error.WriteLine("unknown argument " + argument);
                        return 2;
                }
            }

            List<long> seeds = new List<long>();
            for (long seed = from; seed <= to; seed++)
            {
                seeds.Add(seed);
            }

            List<SinkVariety> found = Census(data, ship, setting, seeds);
            for (int at = 0; at < seeds.Count; at++)
            {
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "seed {0,4}: {1}", seeds[at], found[at].Line()));
            }

            List<double> gones = new List<double>();
            SortedDictionary<string, int> ways = new SortedDictionary<string, int>(StringComparer.Ordinal);
            SortedDictionary<string, int> paces = new SortedDictionary<string, int>(StringComparer.Ordinal);
            SortedDictionary<string, int> origins = new SortedDictionary<string, int>(StringComparer.Ordinal);
            SortedDictionary<string, int> causes = new SortedDictionary<string, int>(StringComparer.Ordinal);
            int broke = 0;
            foreach (SinkVariety sinking in found)
            {
                Count(ways, sinking.Counted());
                Count(paces, sinking.Pace());
                Count(origins, sinking.Origin());
                foreach (string told in sinking.Told)
                {
                    Count(causes, told);
                }

                gones.Add(sinking.GoneAt);
                broke += sinking.Broke ? 1 : 0;
            }

            gones.Sort();
            double total = found.Count;
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "\n{0} {1}, {2} seeds; gone {3:0}…{4:0} s, median {5:0}",
                ship, setting ?? "open sea", found.Count, gones[0], gones[gones.Count - 1], gones[gones.Count / 2]));
            foreach ((string title, SortedDictionary<string, int> counts) in new[] { ("way", ways), ("pace", paces), ("chosen by", origins), ("wounds told", causes) })
            {
                Console.WriteLine(title + ":");
                foreach (KeyValuePair<string, int> counted in counts)
                {
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  {0,-44} {1,4}  {2,5:0.0}%", counted.Key, counted.Value, 100.0 * counted.Value / total));
                }
            }

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "broke up: {0} ({1:0.0}%)", broke, 100.0 * broke / total));
            double top = TopShare(found);
            if (top > most)
            {
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "variety: FAILED, one way takes {0:0}% (most {1:0}%)", top * 100.0, most * 100.0));
                return 1;
            }

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "variety: OK, no way over {0:0}%", most * 100.0));
            return 0;
        }

        private static void Count(SortedDictionary<string, int> counts, string key)
        {
            counts[key] = (counts.TryGetValue(key, out int count) ? count : 0) + 1;
        }

        /// <summary>The share of a census its commonest way takes.</summary>
        public static double TopShare(List<SinkVariety> sinkings)
        {
            Dictionary<string, int> ways = new Dictionary<string, int>();
            int most = 0;
            foreach (SinkVariety sinking in sinkings)
            {
                string counted = sinking.Counted();
                ways[counted] = (ways.TryGetValue(counted, out int count) ? count : 0) + 1;
                most = Math.Max(most, ways[counted]);
            }

            return (double)most / Math.Max(sinkings.Count, 1);
        }
    }
}
