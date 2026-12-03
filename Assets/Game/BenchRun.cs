using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SinkingShip.Core;
using Unity.Profiling;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A match timed and left (--bench=SECONDS, `make bench`): the load said step by step
    /// (LoadClock), then, once her countdown is over, so many seconds of the match played
    /// from the watched seat's eyes with the cap and VSync off, every frame's time kept with
    /// the main thread's, the render thread's and the graphics card's share of it
    /// (FrameTimingManager), the sim's steps and the drawing of the match; then a `bench:` line
    /// of each, the engine's counters of what a frame draws, and the game quits. What a change
    /// made for speed is judged on, run against the same seed before and after it. Watches
    /// only: the match is played as it always is.
    /// </summary>
    public sealed class BenchRun : MonoBehaviour
    {
        /// <summary>Seconds of the match let play once her countdown is over before its frames are timed.</summary>
        public const float WarmSeconds = 3f;

        /// <summary>A frame slower than this is a hitch (two frames at 60 a second missed).</summary>
        public const float HitchMs = 33.4f;

        private MatchLoop _loop = null!;
        private MatchView _view = null!;
        private double _seconds;

        /// <summary>Starts a bench of so many seconds on the scene's loop and view.</summary>
        public static void Begin(MatchLoop loop, MatchView view, double seconds)
        {
            BenchRun bench = loop.gameObject.AddComponent<BenchRun>();
            bench._loop = loop;
            bench._view = view;
            bench._seconds = seconds;
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            while (!_view.Ready)
            {
                yield return null;
            }

            // Her countdown let run out, then a moment of play before anything is timed.
            while (_loop.Runner != null && !_loop.Runner.IsOver() && _loop.Runner.Tick() < _loop.Sim!.Config.CountdownTicks)
            {
                yield return null;
            }

            LoadClock.Mark("her countdown over, the match live");
            float warmed = 0f;
            while (warmed < WarmSeconds)
            {
                yield return null;
                warmed += Time.unscaledDeltaTime;
            }

            List<float> frames = new List<float>();
            List<float> main = new List<float>();
            List<float> render = new List<float>();
            List<float> gpu = new List<float>();
            List<float> steps = new List<float>();
            List<float> drawn = new List<float>();
            int collections = GC.CollectionCount(0);
            int startTick = _loop.Runner?.Tick() ?? 0;
            ProfilerRecorder[] counters = new ProfilerRecorder[Counters.Length];
            for (int at = 0; at < Counters.Length; at++)
            {
                counters[at] = ProfilerRecorder.StartNew(Counters[at].Category, Counters[at].Counter, 100000);
            }

            float timed = 0f;
            FrameTiming[] timing = new FrameTiming[1];
            while (timed < _seconds && _loop.Runner != null && !_loop.Runner.IsOver())
            {
                yield return null;
                float ms = Time.unscaledDeltaTime * 1000f;
                timed += Time.unscaledDeltaTime;
                frames.Add(ms);
                steps.Add(_loop.SteppedMs);
                drawn.Add(_view.DrawnMs);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) != 0)
                {
                    main.Add((float)timing[0].cpuMainThreadFrameTime);
                    render.Add((float)timing[0].cpuRenderThreadFrameTime);
                    gpu.Add((float)timing[0].gpuFrameTime);
                }
            }

            int ticks = (_loop.Runner?.Tick() ?? 0) - startTick;
            CultureInfo plain = CultureInfo.InvariantCulture;
            StringBuilder told = new StringBuilder();
            told.Append("bench: ").Append(Fleet.NameOf(_loop.Sim!.Config.Ship)).Append(" · seed ").Append(_loop.Sim.Config.MatchSeed.ToString(plain))
                .Append(" · ").Append(Screen.width.ToString(plain)).Append('×').Append(Screen.height.ToString(plain))
                .Append(" · ").Append(frames.Count.ToString(plain)).Append(" frames in ").Append(timed.ToString("F1", plain))
                .Append(" s, ").Append(ticks.ToString(plain)).Append(" ticks · ")
                .Append((frames.Count / Math.Max(timed, 0.001f)).ToString("F1", plain)).Append(" fps").Append((char)10);
            told.Append("bench: frame ").Append(Spread(frames)).Append(" · over ").Append(HitchMs.ToString("F1", plain)).Append(" ms: ")
                .Append(frames.FindAll(frame => frame > HitchMs).Count.ToString(plain)).Append((char)10);
            told.Append("bench: main thread ").Append(Spread(main)).Append((char)10);
            told.Append("bench: render thread ").Append(Spread(render)).Append((char)10);
            told.Append("bench: graphics card ").Append(Spread(gpu)).Append((char)10);
            told.Append("bench: sim steps ").Append(Spread(steps.FindAll(step => step > 0f))).Append((char)10);
            told.Append("bench: drawing the match ").Append(Spread(drawn)).Append((char)10);
            told.Append("bench: garbage collections ").Append((GC.CollectionCount(0) - collections).ToString(plain));
            for (int at = 0; at < Counters.Length; at++)
            {
                List<float> values = new List<float>();
                for (int sample = 0; counters[at].Valid && sample < counters[at].Count; sample++)
                {
                    values.Add(counters[at].GetSample(sample).Value);
                }

                values.Sort();
                told.Append(" · ").Append(Counters[at].Named).Append(' ')
                    .Append((values.Count == 0 ? 0f : values[values.Count / 2]).ToString("N0", plain));
                counters[at].Dispose();
            }

            told.Append((char)10).Append("bench: ").Append(LoadClock.Memory());
            Debug.Log(told.ToString());
            Application.Quit(0);
        }

        /// <summary>The median, 95th and 99th percentiles and the worst of a run of milliseconds, in a line.</summary>
        private static string Spread(List<float> values)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            if (values.Count == 0)
            {
                return "none";
            }

            List<float> sorted = new List<float>(values);
            sorted.Sort();
            float At(double share) => sorted[Math.Min(sorted.Count - 1, (int)(share * sorted.Count))];
            return "median " + At(0.5).ToString("F1", plain) + " · p95 " + At(0.95).ToString("F1", plain) + " · p99 "
                + At(0.99).ToString("F1", plain) + " · worst " + sorted[sorted.Count - 1].ToString("F1", plain) + " ms";
        }

        /// <summary>The engine's counters of a frame the bench says the median of: those a release player keeps.</summary>
        private static readonly (string Named, ProfilerCategory Category, string Counter)[] Counters =
        {
            ("set-pass calls", ProfilerCategory.Render, "SetPass Calls Count"),
            ("draw calls", ProfilerCategory.Render, "Draw Calls Count"),
            ("shadow casters", ProfilerCategory.Render, "Shadow Casters Count"),
            ("triangles", ProfilerCategory.Render, "Triangles Count"),
            ("vertices", ProfilerCategory.Render, "Vertices Count"),
        };
    }
}
