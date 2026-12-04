using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace SinkingShip.Game.Editor
{
    /// <summary>
    /// `make profile`: the engine's profiles a development player's bench wrote (`make bench
    /// RAW=1`: BenchRun.RawVariable) read here and said as text, every thread's samples: what
    /// a frame of the engine's ran and waited in, under which of the game's calls — the
    /// engine's markers name only its own work, never the script that asked for it, and the
    /// bench's sums of them say neither the thread nor the caller. For each profile, its
    /// frames' times; every sample whose name holds one of PROFILE_FIND's words (`|` between
    /// them; by default the waits of the graphics device's tasks) with its thread and the
    /// chain of samples it ran under, summed by chain; each frame slower than PROFILE_MS (33)
    /// as the main thread's and the render thread's trees; and the main thread's tree summed
    /// over all the profile's frames. Written to Logs/bench-profile.txt.
    /// </summary>
    public static class BenchProfile
    {
        /// <summary>The profiles a bench writes, in the folder BenchRun.RawVariable names.</summary>
        public static readonly string[] Profiles = { "bench-load.raw", "bench-play.raw" };

        /// <summary>The most frames the editor keeps of a profile: a bench's timing is hundreds.</summary>
        public const int MostFrames = 2000;

        /// <summary>A tree's samples shorter than this, summed, are left out.</summary>
        public const double LeastMs = 1.0;

        /// <summary>How deep a tree is said.</summary>
        public const int Deepest = 14;

        /// <summary>How many of a found word's samples are said one by one, the longest first.</summary>
        public const int FoundTold = 40;

        public static void Read()
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            string folder = Environment.GetEnvironmentVariable("BENCH_RAW") is { Length: > 0 } given ? given : "Logs";
            string[] finds = (Environment.GetEnvironmentVariable("PROFILE_FIND") is { Length: > 0 } words ? words : "ReadValue|WaitOnGpuFence|SyncJobFence")
                .Split('|');
            double slowMs = double.TryParse(Environment.GetEnvironmentVariable("PROFILE_MS"), NumberStyles.Float, plain, out double ms) ? ms : 33.4;
            StringBuilder told = new StringBuilder();
            KeepFrames(MostFrames);
            bool any = false;
            foreach (string name in Profiles)
            {
                string path = Path.Combine(folder, name);
                if (!File.Exists(path))
                {
                    continue;
                }

                any = true;
                ProfilerDriver.ClearAllFrames();
                if (!ProfilerDriver.LoadProfile(path, false))
                {
                    told.Append("profile: ").Append(path).Append(" could not be read").Append('\n');
                    continue;
                }

                Tell(told, path, finds, slowMs);
            }

            if (!any)
            {
                told.Append("profile: none in ").Append(folder).Append(": make bench RAW=1 on a development player (make build DEV=1) writes them").Append('\n');
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText(Path.Combine("Logs", "bench-profile.txt"), told.ToString());
            Debug.Log("profile: written to Logs/bench-profile.txt, " + told.Length + " characters");
            if (!any)
            {
                EditorApplication.Exit(1);
            }
        }

        /// <summary>The editor's frame history made long enough for a bench's profile (ProfilerDriver.SetMaxFrameHistoryLength, not public).</summary>
        private static void KeepFrames(int frames)
        {
            MethodInfo? keep = typeof(ProfilerDriver).GetMethod("SetMaxFrameHistoryLength", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (keep == null)
            {
                Debug.Log("profile: the editor's frame history could not be lengthened: a profile is read to its last few hundred frames");
                return;
            }

            keep.Invoke(null, new object[] { frames });
        }

        /// <summary>A merged tree of samples: each node a name under its parent's, with the milliseconds and count of every sample of that chain.</summary>
        private sealed class Node
        {
            public readonly string Name;
            public double Ms;
            public int Count;
            public readonly Dictionary<string, Node> Children = new Dictionary<string, Node>();

            public Node(string name)
            {
                Name = name;
            }

            public Node Child(string name)
            {
                if (!Children.TryGetValue(name, out Node? child))
                {
                    child = new Node(name);
                    Children.Add(name, child);
                }

                return child;
            }

            public void Tell(StringBuilder told, int depth, double leastMs, int deepest, double frames)
            {
                List<Node> children = new List<Node>(Children.Values);
                children.Sort((a, b) => b.Ms.CompareTo(a.Ms));
                foreach (Node child in children)
                {
                    if (child.Ms / frames < leastMs)
                    {
                        continue;
                    }

                    told.Append(' ', 2 + (depth * 2)).Append((child.Ms / frames).ToString("F1", CultureInfo.InvariantCulture)).Append(" ms ")
                        .Append(child.Name);
                    if (child.Count > frames)
                    {
                        told.Append(" ×").Append((child.Count / frames).ToString(frames > 1.0 ? "F1" : "F0", CultureInfo.InvariantCulture));
                    }

                    told.Append('\n');
                    if (depth + 1 < deepest)
                    {
                        child.Tell(told, depth + 1, leastMs, deepest, frames);
                    }
                }
            }
        }

        /// <summary>A sample found by name: where it ran and under what.</summary>
        private readonly struct Found
        {
            public readonly int Frame;
            public readonly string Thread;
            public readonly double Ms;
            public readonly string Chain;

            public Found(int frame, string thread, double ms, string chain)
            {
                Frame = frame;
                Thread = thread;
                Ms = ms;
                Chain = chain;
            }
        }

        private static void Tell(StringBuilder told, string path, string[] finds, double slowMs)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            int first = ProfilerDriver.firstFrameIndex;
            int last = ProfilerDriver.lastFrameIndex;
            told.Append("profile: ").Append(path).Append(" · frames ").Append(first).Append(" to ").Append(last).Append('\n');
            StringBuilder times = new StringBuilder("profile: frames' times, main thread ms:");
            List<Found> found = new List<Found>();
            Dictionary<string, (double Ms, int Count, double Most)> chains = new Dictionary<string, (double Ms, int Count, double Most)>();
            Node summed = new Node("all");
            int framesSummed = 0;
            StringBuilder slow = new StringBuilder();
            for (int frame = first; frame <= last && first >= 0; frame++)
            {
                double frameMs = 0.0;
                for (int thread = 0; ; thread++)
                {
                    using RawFrameDataView view = ProfilerDriver.GetRawFrameDataView(frame, thread);
                    if (view == null || !view.valid)
                    {
                        break;
                    }

                    string threadName = (string.IsNullOrEmpty(view.threadGroupName) ? string.Empty : view.threadGroupName + "/") + (view.threadName ?? "(unnamed thread)");
                    bool main = thread == 0;
                    if (main)
                    {
                        frameMs = view.frameTimeMs;
                        times.Append(' ').Append(frame).Append(':').Append(frameMs.ToString("F0", plain));
                    }

                    Node tree = Walk(view, finds, threadName, frame, found, chains);
                    if (main)
                    {
                        Merge(summed, tree);
                        framesSummed++;
                    }

                    bool render = threadName.Contains("Render Thread");
                    if (frameMs > slowMs && (main || render))
                    {
                        slow.Append("profile: frame ").Append(frame).Append(", ").Append(frameMs.ToString("F0", plain)).Append(" ms · ").Append(threadName).Append('\n');
                        tree.Tell(slow, 0, LeastMs, main ? Deepest : 6, 1.0);
                    }
                }
            }

            told.Append(times).Append('\n');
            List<KeyValuePair<string, (double Ms, int Count, double Most)>> byChain = new List<KeyValuePair<string, (double Ms, int Count, double Most)>>(chains);
            byChain.Sort((a, b) => b.Value.Ms.CompareTo(a.Value.Ms));
            told.Append("profile: samples named ").Append(string.Join(" or ", finds)).Append(", by thread and chain, summed over the profile:").Append('\n');
            foreach (KeyValuePair<string, (double Ms, int Count, double Most)> chain in byChain)
            {
                told.Append("  ").Append(chain.Value.Ms.ToString("F1", plain)).Append(" ms in ").Append(chain.Value.Count).Append(", the longest ")
                    .Append(chain.Value.Most.ToString("F1", plain)).Append(" ms: ").Append(chain.Key).Append('\n');
            }

            found.Sort((a, b) => b.Ms.CompareTo(a.Ms));
            told.Append("profile: the longest of them:").Append('\n');
            for (int at = 0; at < found.Count && at < FoundTold; at++)
            {
                told.Append("  frame ").Append(found[at].Frame).Append(' ').Append(found[at].Ms.ToString("F1", plain)).Append(" ms · ")
                    .Append(found[at].Thread).Append(": ").Append(found[at].Chain).Append('\n');
            }

            told.Append(slow);
            told.Append("profile: the main thread's samples summed over ").Append(framesSummed).Append(" frames, a frame's mean:").Append('\n');
            summed.Tell(told, 0, 0.1, Deepest, Math.Max(1, framesSummed));
        }

        /// <summary>
        /// A thread's samples of a frame as a merged tree — a raw view lays them out depth
        /// first, each followed by its children —, those found by name kept with their chains.
        /// </summary>
        private static Node Walk(
            RawFrameDataView view,
            string[] finds,
            string threadName,
            int frame,
            List<Found> found,
            Dictionary<string, (double Ms, int Count, double Most)> chains)
        {
            Node root = new Node(threadName);
            List<(Node Node, int Left, int Sample)> open = new List<(Node Node, int Left, int Sample)>();
            int count = view.sampleCount;
            for (int sample = 0; sample < count; sample++)
            {
                while (open.Count > 0 && open[open.Count - 1].Left == 0)
                {
                    open.RemoveAt(open.Count - 1);
                }

                Node parent = root;
                if (open.Count > 0)
                {
                    (Node node, int left, int at) = open[open.Count - 1];
                    open[open.Count - 1] = (node, left - 1, at);
                    parent = node;
                }

                string name = view.GetSampleName(sample) ?? "(unnamed)";
                double ms = view.GetSampleTimeMs(sample);
                Node child = parent.Child(name);
                child.Ms += ms;
                child.Count++;
                foreach (string word in finds)
                {
                    if (name.IndexOf(word, StringComparison.Ordinal) < 0)
                    {
                        continue;
                    }

                    StringBuilder chain = new StringBuilder();
                    foreach ((Node Node, int Left, int Sample) above in open)
                    {
                        chain.Append(view.GetSampleName(above.Sample) ?? "(unnamed)").Append(" (").Append(view.GetSampleTimeMs(above.Sample).ToString("F1", CultureInfo.InvariantCulture)).Append(") > ");
                    }

                    chain.Append(name);
                    found.Add(new Found(frame, threadName, ms, chain.ToString()));
                    StringBuilder key = new StringBuilder(threadName).Append(": ");
                    foreach ((Node Node, int Left, int Sample) above in open)
                    {
                        key.Append(view.GetSampleName(above.Sample) ?? "(unnamed)").Append(" > ");
                    }

                    key.Append(name);
                    string keyed = key.ToString();
                    chains.TryGetValue(keyed, out (double Ms, int Count, double Most) was);
                    chains[keyed] = (was.Ms + ms, was.Count + 1, Math.Max(was.Most, ms));
                    break;
                }

                open.Add((child, view.GetSampleChildrenCount(sample), sample));
            }

            return root;
        }

        /// <summary>One tree's samples added into another's, chain by chain.</summary>
        private static void Merge(Node into, Node from)
        {
            foreach (Node child in from.Children.Values)
            {
                Node mine = into.Child(child.Name);
                mine.Ms += child.Ms;
                mine.Count += child.Count;
                Merge(mine, child);
            }
        }
    }
}
