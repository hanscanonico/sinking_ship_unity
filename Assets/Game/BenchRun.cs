using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SinkingShip.Core;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// A match timed and left (--bench=SECONDS, `make bench`): the load said step by step
    /// (LoadClock), then, once her countdown is over, so many seconds of the match played
    /// from the watched seat's eyes with the cap and VSync off, every frame's time kept with
    /// the main thread's, the render thread's and the graphics card's share of it
    /// (FrameTimingManager), the sim's steps — each part of a step apart: the sim, its
    /// snapshot and each of what is told of it (MatchLoop.StepParts) — and the drawing of the
    /// match; then a `bench:` line of each, the engine's counters of what a frame draws, the
    /// process's memory as it went and what of the engine's objects it holds, and the game
    /// quits. With COSTS=1 the match is then held and the look's costly parts turned off in
    /// turn (Costs); in a development player (`make build DEV=1`) every timed marker of the
    /// engine is ranked by what it costs a frame (Markers). What a change made for speed is
    /// judged on, run against the same seed before and after it. Watches only: the match is
    /// played as it always is.
    /// </summary>
    public sealed class BenchRun : MonoBehaviour
    {
        /// <summary>Seconds of the match let play once her countdown is over before its frames are timed.</summary>
        public const float WarmSeconds = 3f;

        /// <summary>A frame slower than this is a hitch (two frames at 60 a second missed).</summary>
        public const float HitchMs = 33.4f;

        /// <summary>Seconds of the timing between two readings of the process's memory: a match that grows as it plays shows it.</summary>
        public const float MemoryEvery = 10f;

        /// <summary>How many of the engine's markers a development player's bench says, the costliest first.</summary>
        public const int MarkersTold = 90;

        /// <summary>A frame slower than this is told on its own, with what was done in it (Slow).</summary>
        public const float SlowMs = 2f * HitchMs;

        /// <summary>How many of the slowest frames a bench tells, the slowest first.</summary>
        public const int SlowTold = 12;

        /// <summary>How many frames of each render of the eye's room's probe a bench tells: its six faces and its filtering, and one after.</summary>
        public const int MirroredFrames = 8;

        /// <summary>How many of the engine's markers a development player tells of a hitch, the costliest first.</summary>
        public const int SlowMarkersTold = 14;

        /// <summary>How many of the engine's markers a development player tells of each of her first frames, waits and all, the costliest first.</summary>
        public const int FirstMarkersTold = 40;

        /// <summary>Frames the engine's timing of a frame comes after it: the graphics card's is read back late.</summary>
        public const int FrameTimingLag = 4;

        /// <summary>The environment's word that has the costs weighed (`make bench COSTS=1`).</summary>
        public const string CostsVariable = "BENCH_COSTS";

        /// <summary>
        /// The environment's word naming the folder a development player's bench writes the
        /// engine's profile into (`make bench RAW=1`), as binary logs the editor reads (`make
        /// profile`, Editor/BenchProfile): her load to her first frames shown (bench-load.raw)
        /// and the timing (bench-play.raw), every thread's samples.
        /// </summary>
        public const string RawVariable = "BENCH_RAW";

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
            string raw = Debug.isDebugBuild ? Environment.GetEnvironmentVariable(RawVariable) ?? string.Empty : string.Empty;
            Profile(raw, "bench-load.raw");

            // In a development player, the engine's costliest markers in each of her first frames,
            // waits and all — a wait says what the frame waited in: the engine's first draw of
            // her, all of her shown at once as she is ready, and what was made on it. The frame
            // she was made ready in is timed as the next begins.
            List<(string Named, ProfilerRecorder Recorder)> first = Markers();
            while (!_view.Ready)
            {
                yield return null;
            }

            // In a development player, the engine's costliest markers added up over every frame
            // of her load from here, waits and all: what her making's frames ran besides her making.
            if (first.Count > 0)
            {
                Debug.Log("bench: markers over her load's " + first[0].Recorder.Count + " frames:" + Summed(first));
            }

            if (Time.frameCount == _view.ReadyFrame)
            {
                yield return null;
            }

            for (int frame = 0; frame < MatchView.FirstFramesTold && first.Count > 0; frame++)
            {
                Debug.Log("bench: markers of her first frame " + (frame + 1) + ", " + (Time.unscaledDeltaTime * 1000f).ToString("F0", CultureInfo.InvariantCulture) + " ms:" + Costliest(first, true));
                yield return null;
            }

            first.ForEach(marker => marker.Recorder.Dispose());
            Profile(raw, null);

            // Her first frames' times as the engine took them — the main thread's, the render
            // thread's and the graphics card's —, the earliest first: which of them held her
            // first frame. The card's come a few frames late, so a few more frames go by first.
            for (int frame = 0; frame < FrameTimingLag; frame++)
            {
                yield return null;
            }

            FrameTimingManager.CaptureFrameTimings();
            FrameTiming[] shown = new FrameTiming[MatchView.FirstFramesTold + FrameTimingLag + 2];
            uint taken = FrameTimingManager.GetLatestTimings((uint)shown.Length, shown);
            StringBuilder firstTold = new StringBuilder("bench: her first frames, main thread / render thread / card ms:");
            for (int at = (int)taken - 1; at >= 0; at--)
            {
                firstTold.Append(' ').Append(shown[at].cpuMainThreadFrameTime.ToString("F0", CultureInfo.InvariantCulture)).Append('/')
                    .Append(shown[at].cpuRenderThreadFrameTime.ToString("F0", CultureInfo.InvariantCulture)).Append('/')
                    .Append(shown[at].gpuFrameTime.ToString("F0", CultureInfo.InvariantCulture));
            }

            Debug.Log(firstTold.ToString());

            // Her countdown let run out, then a moment of play before anything is timed.
            while (_loop.Runner != null && !_loop.Runner.IsOver() && _loop.Runner.Tick() < _loop.Sim!.Config.CountdownTicks)
            {
                yield return null;
            }

            LoadClock.Mark("her countdown over, the match live");
            if (_loop.Arguments.Late > 0.0 && _loop.Runner != null)
            {
                // LATE=: her match played ahead, held, to that many seconds of it, and timed from there.
                int late = Ticks.FromSeconds(_loop.Arguments.Late);
                _loop.Hold = true;
                while (_loop.Runner != null && !_loop.Runner.IsOver() && _loop.Runner.Tick() < late)
                {
                    _loop.Advance(Mathf.Min(CaptureRun.TicksPerFrame, late - _loop.Runner.Tick()));
                    yield return null;
                }

                _loop.Hold = false;
                LoadClock.Mark("her match played ahead to " + _loop.Arguments.Late.ToString("F0", CultureInfo.InvariantCulture) + " s");
            }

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
            List<float> presenting = new List<float>();
            List<float> steps = new List<float>();
            List<float> drawn = new List<float>();
            ProfilerRecorder[] counters = new ProfilerRecorder[Counters.Length];
            for (int at = 0; at < Counters.Length; at++)
            {
                counters[at] = ProfilerRecorder.StartNew(Counters[at].Category, Counters[at].Counter, 100000);
            }

            string before = Objects();
            List<(string Named, ProfilerRecorder Recorder)> markers = Markers();
            ProfilerRecorder triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 100000);

            // The frame that began them is not timed: a development player's thousands of
            // recorders and the count of the engine's objects took a quarter of a second of it,
            // told as the timing's slowest frame. What they hold of it is let go, and they record
            // again: a recorder Reset stops.
            yield return null;
            for (int at = 0; at < counters.Length; at++)
            {
                counters[at].Reset();
                counters[at].Start();
            }

            foreach ((string _, ProfilerRecorder recorder) in markers)
            {
                recorder.Reset();
                recorder.Start();
            }

            triangles.Reset();
            triangles.Start();
            Profile(raw, "bench-play.raw");
            int collections = GC.CollectionCount(0);
            int startTick = _loop.Runner?.Tick() ?? 0;
            List<double> memory = new List<double> { LoadClock.PrivateGb() };
            MatchLoop.StepParts = new Dictionary<string, List<float>>();
            int redrawn = ShipLamps.Redraws;
            int turnedBefore = ShipLamps.TurnedRedraws;
            float timed = 0f;
            FrameTiming[] timing = new FrameTiming[1];
            List<Slow> slowest = new List<Slow>();
            int collectedBefore = GC.CollectionCount(0);
            int redrawsBefore = ShipLamps.Redraws;
            int mirroredBefore = EyeReflection.Renders;
            List<int> mirroredAt = new List<int>();
            List<int> mirroredFrom = new List<int>();
            float stepped = 0f;
            while (timed < _seconds && _loop.Runner != null && !_loop.Runner.IsOver())
            {
                // Resumed after this frame's step and before its drawing: what is read here of
                // the drawing, the probe and the lamps was done in the frame just timed, and the
                // step of it was read the last time round.
                yield return null;
                float ms = Time.unscaledDeltaTime * 1000f;
                timed += Time.unscaledDeltaTime;
                frames.Add(ms);
                int tick = _loop.Runner?.Tick() ?? 0;
                bool mirrored = EyeReflection.Renders != mirroredBefore;
                if (mirrored)
                {
                    mirroredAt.Add(tick);
                    mirroredFrom.Add(frames.Count - 1);
                }

                if (ms > SlowMs)
                {
                    slowest.Add(new Slow(ms, timed, tick, GC.CollectionCount(0) - collectedBefore, stepped, _view.DrawnMs, ShipLamps.Redraws - redrawsBefore, mirrored));
                }

                if (ms > HitchMs && markers.Count > 0)
                {
                    Debug.Log("bench: markers of a hitch, " + ms.ToString("F0", CultureInfo.InvariantCulture) + " ms at tick " + tick + ":" + Costliest(markers));
                }

                collectedBefore = GC.CollectionCount(0);
                redrawsBefore = ShipLamps.Redraws;
                mirroredBefore = EyeReflection.Renders;
                stepped = _loop.SteppedMs;
                if (timed >= memory.Count * MemoryEvery)
                {
                    memory.Add(LoadClock.PrivateGb());
                }

                steps.Add(_loop.SteppedMs);
                drawn.Add(_view.DrawnMs);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) != 0)
                {
                    main.Add((float)timing[0].cpuMainThreadFrameTime);
                    render.Add((float)timing[0].cpuRenderThreadFrameTime);
                    gpu.Add((float)timing[0].gpuFrameTime);
                    presenting.Add((float)timing[0].cpuMainThreadPresentWaitTime);
                }
            }

            Profile(raw, null);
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
            told.Append("bench: of the main thread's, waiting on the card to show a frame ").Append(Spread(presenting)).Append((char)10);
            told.Append("bench: sim steps ").Append(Spread(steps.FindAll(step => step > 0f))).Append((char)10);
            foreach (KeyValuePair<string, List<float>> part in MatchLoop.StepParts)
            {
                float sum = 0f;
                part.Value.ForEach(partMs => sum += partMs);
                told.Append("bench: of a step, ").Append(part.Key).Append(' ').Append(Spread(part.Value)).Append(" · ")
                    .Append((sum / Math.Max(1, part.Value.Count)).ToString("F2", plain)).Append(" on average").Append((char)10);
            }

            MatchLoop.StepParts = null;
            slowest.Sort((a, b) => b.Ms.CompareTo(a.Ms));
            for (int at = 0; at < slowest.Count && at < SlowTold; at++)
            {
                told.Append(slowest[at].Told()).Append((char)10);
            }

            told.Append("bench: ticks ").Append(startTick.ToString(plain)).Append(" to ").Append((startTick + ticks).ToString(plain)).Append(" timed · her hit at tick ")
                .Append(_loop.Sim.Schedule.HitTick().ToString(plain)).Append(" · the eye's room mirrored anew at ")
                .Append(mirroredAt.Count == 0 ? "none" : string.Join(", ", mirroredAt.ConvertAll(at => at.ToString(plain)))).Append((char)10);

            // Each render of the eye's room's probe, frame by frame: HDRP's time-sliced render
            // draws a face of its cube a frame and filters it on the seventh (EyeReflection).
            for (int at = 0; at < mirroredFrom.Count && at < SlowTold; at++)
            {
                told.Append("bench: the eye's room mirrored anew at tick ").Append(mirroredAt[at].ToString(plain)).Append(", its frames:");
                for (int frame = mirroredFrom[at]; frame < frames.Count && frame < mirroredFrom[at] + MirroredFrames; frame++)
                {
                    told.Append(' ').Append(frames[frame].ToString("F0", plain));
                }

                told.Append(" ms").Append((char)10);
            }
            told.Append("bench: her lamps' kept shadows asked drawn again ").Append((ShipLamps.Redraws - redrawn).ToString(plain)).Append(" times (")
                .Append((ShipLamps.TurnedRedraws - turnedBefore).ToString(plain)).Append(" lamps as she turned), ")
                .Append(((ShipLamps.Redraws - redrawn) / Math.Max(timed, 0.001f)).ToString("F1", plain)).Append(" a second").Append((char)10);
            List<float> trianglesEach = new List<float>();
            for (int sample = 0; triangles.Valid && sample < triangles.Count; sample++)
            {
                trianglesEach.Add(triangles.GetSample(sample).Value / 1e6f);
            }

            triangles.Dispose();
            trianglesEach.Sort();
            float Share(double share) => trianglesEach.Count == 0 ? 0f : trianglesEach[Math.Min(trianglesEach.Count - 1, (int)(share * trianglesEach.Count))];
            told.Append("bench: millions of triangles a frame: p5 ").Append(Share(0.05).ToString("F1", plain)).Append(" · p25 ").Append(Share(0.25).ToString("F1", plain))
                .Append(" · median ").Append(Share(0.5).ToString("F1", plain)).Append(" · p75 ").Append(Share(0.75).ToString("F1", plain))
                .Append(" · p95 ").Append(Share(0.95).ToString("F1", plain)).Append((char)10);
            told.Append("bench: drawing the match ").Append(Spread(drawn)).Append((char)10);
            told.Append("bench: garbage collections ").Append((GC.CollectionCount(0) - collections).ToString(plain));
            for (int at = 0; at < Counters.Length; at++)
            {
                // The garbage a frame makes is counted in a development player only: a release
                // player's recorder reads none.
                if (Counters[at].Category == ProfilerCategory.Memory && !Debug.isDebugBuild)
                {
                    counters[at].Dispose();
                    continue;
                }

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

            told.Append(Ranked(markers));
            if (Environment.GetEnvironmentVariable(CostsVariable) == "1")
            {
                yield return Costs(told);
            }

            told.Append((char)10).Append("bench: ").Append(LoadClock.Memory());
            told.Append((char)10).Append("bench: private memory every ").Append(MemoryEvery.ToString("F0", plain)).Append(" s:");
            foreach (double gb in memory)
            {
                told.Append(' ').Append(gb.ToString("F2", plain));
            }

            told.Append(" GB");
            told.Append((char)10).Append("bench: objects when timing began: ").Append(before);
            told.Append((char)10).Append("bench: objects when it ended: ").Append(Objects());
            told.Append((char)10).Append("bench: renderers by name: ").Append(Census<Renderer>(30));
            told.Append((char)10).Append("bench: lights by name: ").Append(Census<Light>(12)).Append(" · HDRP holding ").Append(Held().ToString(CultureInfo.InvariantCulture));
            told.Append((char)10).Append("bench: game objects by name: ").Append(Census<Transform>(30));
            told.Append((char)10).Append("bench: shadow casters not kept still: ").Append(Moving());
            Debug.Log(told.ToString());
            Application.Quit(0);
        }

        /// <summary>
        /// The engine's profile written from now into a file of the folder RawVariable names, as
        /// a binary log (Profiler.enableBinaryLog), or no longer for no file. Nothing where no
        /// folder is named.
        /// </summary>
        private static void Profile(string folder, string? file)
        {
            if (folder.Length == 0)
            {
                return;
            }

            UnityEngine.Profiling.Profiler.enabled = false;
            UnityEngine.Profiling.Profiler.enableBinaryLog = false;
            if (file == null)
            {
                return;
            }

            UnityEngine.Profiling.Profiler.maxUsedMemory = 256 << 20;
            UnityEngine.Profiling.Profiler.logFile = System.IO.Path.Combine(folder, file);
            UnityEngine.Profiling.Profiler.enableBinaryLog = true;
            UnityEngine.Profiling.Profiler.enabled = true;
            Debug.Log("bench: the engine's profile written to " + UnityEngine.Profiling.Profiler.logFile);
        }

        /// <summary>The median, 95th and 99th percentiles and the worst of a run of milliseconds, in a line: the menu's frames' too (MatchLoop.PlayFromMenu).</summary>
        internal static string Spread(List<float> values)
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
            ("bytes of garbage", ProfilerCategory.Memory, "GC Allocated In Frame"),
        };

        /// <summary>
        /// A recorder on every timed marker the engine has, in a development player (`make build
        /// DEV=1`): what each costs a frame, every thread's samples summed. None in a release
        /// player, which keeps no markers.
        /// </summary>
        private static List<(string Named, ProfilerRecorder Recorder)> Markers()
        {
            List<(string Named, ProfilerRecorder Recorder)> markers = new List<(string Named, ProfilerRecorder Recorder)>();
            if (!Debug.isDebugBuild)
            {
                return markers;
            }

            List<ProfilerRecorderHandle> handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (ProfilerRecorderHandle handle in handles)
            {
                ProfilerRecorderDescription described = ProfilerRecorderHandle.GetDescription(handle);
                if (described.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds)
                {
                    markers.Add((described.Category.Name + "/" + described.Name, ProfilerRecorder.StartNew(described.Category, described.Name, 8192)));
                }
            }

            return markers;
        }

        /// <summary>
        /// The markers of the frame just gone, the costliest first and at least a millisecond
        /// each: a slow frame's own. Those that only wait, or hold the whole of a frame, are left
        /// out — every slow frame has them — unless waits are asked for, and those that say more
        /// than a minute, which count rather than time though the engine says they time (the
        /// jobs' and the loading's).
        /// </summary>
        private static string Costliest(List<(string Named, ProfilerRecorder Recorder)> markers, bool waits = false)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            List<(string Named, double Ms)> costs = new List<(string Named, double Ms)>();
            foreach ((string named, ProfilerRecorder recorder) in markers)
            {
                double ms = recorder.Valid ? recorder.LastValue / 1e6 : 0.0;
                if (ms >= 1.0 && ms < 60000.0 && (waits || !Array.Exists(Waits, wait => named.Contains(wait))))
                {
                    costs.Add((named, ms));
                }
            }

            costs.Sort((a, b) => b.Ms.CompareTo(a.Ms));
            StringBuilder told = new StringBuilder();
            for (int at = 0; at < costs.Count && at < (waits ? FirstMarkersTold : SlowMarkersTold); at++)
            {
                told.Append(at == 0 ? " " : ", ").Append(costs[at].Named).Append(' ').Append(costs[at].Ms.ToString("F0", plain));
            }

            return told.ToString();
        }

        /// <summary>The markers' milliseconds added up over every frame they hold, the costliest FirstMarkersTold, waits and all.</summary>
        private static string Summed(List<(string Named, ProfilerRecorder Recorder)> markers)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            List<(string Named, double Ms)> costs = new List<(string Named, double Ms)>();
            foreach ((string named, ProfilerRecorder recorder) in markers)
            {
                if (!recorder.Valid)
                {
                    continue;
                }

                double sum = 0.0;
                for (int sample = 0; sample < recorder.Count; sample++)
                {
                    double ms = recorder.GetSample(sample).Value / 1e6;
                    sum += ms < 60000.0 ? ms : 0.0;
                }

                if (sum >= 1.0)
                {
                    costs.Add((named, sum));
                }
            }

            costs.Sort((a, b) => b.Ms.CompareTo(a.Ms));
            StringBuilder told = new StringBuilder();
            for (int at = 0; at < costs.Count && at < FirstMarkersTold; at++)
            {
                told.Append(at == 0 ? " " : ", ").Append(costs[at].Named).Append(' ').Append(costs[at].Ms.ToString("F0", plain));
            }

            return told.ToString();
        }

        /// <summary>
        /// Words in the names of the markers that only wait, or hold the whole of a frame: the
        /// D3D12 submission thread's GfxTask_ReadValue among them, a task of its own thread that
        /// waits out the frame, as long as the frame whatever made it slow — never the main
        /// thread's, whose wait it was once taken for (`make profile`, #312).
        /// </summary>
        private static readonly string[] Waits = { "PlayerLoop", "Main Thread", "Frame Time", "Idle", "WaitFor", "Semaphore", "GfxTask_ReadValue" };

        /// <summary>The markers' mean milliseconds a frame, the costliest MarkersTold, a `bench: marker` line each.</summary>
        private static string Ranked(List<(string Named, ProfilerRecorder Recorder)> markers)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            List<(string Named, double Ms)> costs = new List<(string Named, double Ms)>();
            foreach ((string named, ProfilerRecorder recorder) in markers)
            {
                if (recorder.Valid && recorder.Count > 0)
                {
                    double sum = 0.0;
                    for (int sample = 0; sample < recorder.Count; sample++)
                    {
                        sum += recorder.GetSample(sample).Value;
                    }

                    costs.Add((named, sum / recorder.Count / 1e6));
                }

                recorder.Dispose();
            }

            costs.Sort((a, b) => b.Ms.CompareTo(a.Ms));
            StringBuilder told = new StringBuilder();
            for (int at = 0; at < costs.Count && at < MarkersTold; at++)
            {
                told.Append((char)10).Append("bench: marker ").Append(costs[at].Ms.ToString("F2", plain)).Append(" ms ").Append(costs[at].Named);
            }

            return told.ToString();
        }

        /// <summary>
        /// How many of the engine's objects of each costly kind there are, loaded or made and not
        /// destroyed, and what the engine holds: what a match that grows as it plays makes and
        /// never lets go, said as the timing begins and as it ends.
        /// </summary>
        private static string Objects()
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            const double mb = 1024.0 * 1024.0;
            const double gb = mb * 1024.0;
            long meshBytes = 0;
            Mesh[] meshes = Resources.FindObjectsOfTypeAll<Mesh>();
            foreach (Mesh mesh in meshes)
            {
                meshBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh);
            }

            long textureBytes = 0;
            Texture[] textures = Resources.FindObjectsOfTypeAll<Texture>();
            foreach (Texture texture in textures)
            {
                textureBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(texture);
            }

            return meshes.Length.ToString(plain) + " meshes (" + (meshBytes / mb).ToString("F0", plain) + " MB), "
                + Resources.FindObjectsOfTypeAll<Material>().Length.ToString(plain) + " materials, "
                + textures.Length.ToString(plain) + " textures (" + (textureBytes / mb).ToString("F0", plain) + " MB), "
                + Resources.FindObjectsOfTypeAll<RenderTexture>().Length.ToString(plain) + " render textures, "
                + Resources.FindObjectsOfTypeAll<GameObject>().Length.ToString(plain) + " game objects, "
                + Resources.FindObjectsOfTypeAll<Light>().Length.ToString(plain) + " lights, "
                + Resources.FindObjectsOfTypeAll<Renderer>().Length.ToString(plain) + " renderers; "
                + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / gb).ToString("F2", plain) + " GB the engine allocated, "
                + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / gb).ToString("F2", plain) + " GB it reserved, "
                + (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / gb).ToString("F2", plain) + " GB for the graphics driver, "
                + (UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() / gb).ToString("F2", plain) + " GB of managed heap";
        }

        /// <summary>How many lights HDRP holds in its lists, and goes over every frame: their HDRP data on, on nodes that are (LightSwitch).</summary>
        private static int Held()
        {
            int held = 0;
            foreach (HDAdditionalLightData data in FindObjectsByType<HDAdditionalLightData>(FindObjectsSortMode.None))
            {
                held += data.isActiveAndEnabled ? 1 : 0;
            }

            return held;
        }

        /// <summary>The node's name a component is counted under: its own, to its first " · " (a lamp's room, a fitting's stretch).</summary>
        private static string Kind(Component one)
        {
            string name = one.gameObject.name;
            int cut = name.IndexOf(" · ", StringComparison.Ordinal);
            return cut > 0 ? name.Substring(0, cut) : name;
        }

        /// <summary>A count by name, the most first, so many of them, in a line.</summary>
        private static string Most(Dictionary<string, int> counts, int most)
        {
            List<KeyValuePair<string, int>> sorted = new List<KeyValuePair<string, int>>(counts);
            sorted.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            StringBuilder told = new StringBuilder();
            for (int at = 0; at < sorted.Count && at < most; at++)
            {
                told.Append(at == 0 ? string.Empty : ", ").Append(sorted[at].Value).Append(' ').Append(sorted[at].Key);
            }

            return told.ToString();
        }

        /// <summary>How many of a kind of component the scene has by their nodes' names, the most first, and how many of them are on.</summary>
        private static string Census<T>(int most)
            where T : Component
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            int on = 0;
            int all = 0;
            foreach (T one in Resources.FindObjectsOfTypeAll<T>())
            {
                if (one.gameObject.scene.name == null)
                {
                    continue;
                }

                all++;
                bool shown = one is Behaviour behaviour ? behaviour.isActiveAndEnabled
                    : one is Renderer renderer ? renderer.enabled && renderer.gameObject.activeInHierarchy
                    : one.gameObject.activeInHierarchy;
                on += shown ? 1 : 0;
                string kind = Kind(one);
                counts[kind] = (counts.TryGetValue(kind, out int was) ? was : 0) + 1;
            }

            return all.ToString(CultureInfo.InvariantCulture) + " in all, " + on.ToString(CultureInfo.InvariantCulture) + " on: " + Most(counts, most);
        }

        /// <summary>
        /// The renderers on that cast a shadow and are not kept in her lamps' kept shadows
        /// (staticShadowCaster): what every lamp casting its shadow draws again every frame, by
        /// name, those inside her said so.
        /// </summary>
        private static string Moving()
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            int all = 0;
            foreach (Renderer drawn in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!drawn.enabled || drawn.staticShadowCaster || drawn.shadowCastingMode == ShadowCastingMode.Off)
                {
                    continue;
                }

                all++;
                string kind = Kind(drawn) + ((drawn.renderingLayerMask & MatchView.Inside) != 0 ? " (inside)" : string.Empty);
                counts[kind] = (counts.TryGetValue(kind, out int was) ? was : 0) + 1;
            }

            return all.ToString(CultureInfo.InvariantCulture) + ": " + Most(counts, 40);
        }

        /// <summary>What of the look is turned off in turn, to say what a frame pays for it (Costs).</summary>
        private static readonly FrameSettingsField[] Costly =
        {
            FrameSettingsField.SSGI, FrameSettingsField.SSR, FrameSettingsField.TransparentSSR, FrameSettingsField.VolumetricClouds,
            FrameSettingsField.Volumetrics, FrameSettingsField.ContactShadows, FrameSettingsField.SSAO, FrameSettingsField.ShadowMaps,
            FrameSettingsField.Water, FrameSettingsField.WaterExclusion, FrameSettingsField.Decals, FrameSettingsField.Antialiasing,
            FrameSettingsField.Bloom, FrameSettingsField.Refraction, FrameSettingsField.TransparentObjects, FrameSettingsField.MotionVectors,
            FrameSettingsField.AtmosphericScattering, FrameSettingsField.SubsurfaceScattering, FrameSettingsField.Transmission,
            FrameSettingsField.ExposureControl, FrameSettingsField.Distortion, FrameSettingsField.LowResTransparent,
            FrameSettingsField.CustomPass, FrameSettingsField.LensFlareDataDriven, FrameSettingsField.ReflectionProbe,
            FrameSettingsField.ScreenSpaceShadows, FrameSettingsField.DepthOfField,
        };

        /// <summary>Frames let go by after a part of the look is turned off or on, and frames then timed.</summary>
        public const int CostSettleFrames = 30;
        public const int CostFrames = 90;

        /// <summary>What a cost's median holds: the frame, main thread, render thread and graphics card in milliseconds, then the millions of triangles, the draw calls and the shadow casters of a frame.</summary>
        public const int Measures = 7;

        /// <summary>The median of each of the Measures over CostFrames, once CostSettleFrames are let go by.</summary>
        private static IEnumerator Median(float[] into)
        {
            for (int frame = 0; frame < CostSettleFrames; frame++)
            {
                yield return null;
            }

            List<float>[] lists = new List<float>[Measures];
            for (int at = 0; at < Measures; at++)
            {
                lists[at] = new List<float>();
            }

            ProfilerRecorder[] counters =
            {
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", CostFrames + 8),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", CostFrames + 8),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count", CostFrames + 8),
            };
            FrameTiming[] timing = new FrameTiming[1];
            for (int frame = 0; frame < CostFrames; frame++)
            {
                yield return null;
                lists[0].Add(Time.unscaledDeltaTime * 1000f);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) != 0)
                {
                    lists[1].Add((float)timing[0].cpuMainThreadFrameTime);
                    lists[2].Add((float)timing[0].cpuRenderThreadFrameTime);
                    lists[3].Add((float)timing[0].gpuFrameTime);
                }
            }

            for (int at = 0; at < counters.Length; at++)
            {
                for (int sample = 0; counters[at].Valid && sample < counters[at].Count; sample++)
                {
                    lists[4 + at].Add(counters[at].GetSample(sample).Value / (at == 0 ? 1e6f : 1f));
                }

                counters[at].Dispose();
            }

            for (int at = 0; at < Measures; at++)
            {
                lists[at].Sort();
                into[at] = lists[at].Count == 0 ? 0f : lists[at][lists[at].Count / 2];
            }
        }

        /// <summary>The median with every lamp's kept shadow asked drawn again every frame.</summary>
        private IEnumerator Redrawing(MatchView view, float[] into)
        {
            bool going = true;
            IEnumerator Again()
            {
                while (going)
                {
                    view.RecacheLamps();
                    yield return null;
                }
            }

            Coroutine again = StartCoroutine(Again());
            yield return Median(into);
            going = false;
            StopCoroutine(again);
        }

        /// <summary>A median's measures in a line.</summary>
        private static string Said(float[] median)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            return "frame " + median[0].ToString("F1", plain) + " · main " + median[1].ToString("F1", plain) + " · render "
                + median[2].ToString("F1", plain) + " · card " + median[3].ToString("F1", plain) + " · " + median[4].ToString("F1", plain)
                + "M triangles · " + median[5].ToString("N0", plain) + " draws · " + median[6].ToString("N0", plain) + " shadow casters";
        }

        /// <summary>A `bench: cost of` line: what the frame saved with a part off against everything on.</summary>
        private static void Cost(StringBuilder told, string what, float[] whole, float[] without)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            told.Append((char)10).Append("bench: cost of ").Append(what).Append(": card ").Append((whole[3] - without[3]).ToString("F1", plain))
                .Append(" · main ").Append((whole[1] - without[1]).ToString("F1", plain)).Append(" · render ")
                .Append((whole[2] - without[2]).ToString("F1", plain)).Append(" · ").Append((whole[4] - without[4]).ToString("F1", plain))
                .Append("M triangles (").Append(Said(without)).Append(')');
        }

        /// <summary>
        /// What each costly part of the look takes of a frame. While she plays: everything on;
        /// her props never kept in her lamps' shadows (MatchView.KeepingStill off); her lamps'
        /// kept shadows never drawn again as she turns. Then the match held where the timing
        /// ended: everything on; every lamp's kept shadow drawn again every frame; each of the
        /// camera's costly frame settings off in turn; her lamps' shadows past so many lamps,
        /// and what moves drawn into their kept shadows every frame; each kind of light by its
        /// nodes' name; the sun's shadows; the shadows of what is inside her; every light but the
        /// sun; and everything on again, to see the run held steady. Each against everything on
        /// in the same state, so what one part saves is said apart from the rest.
        /// </summary>
        private IEnumerator Costs(StringBuilder told)
        {
            Camera? eyes = Camera.main;
            HDAdditionalCameraData? data = eyes != null ? eyes.GetComponent<HDAdditionalCameraData>() : null;
            if (data == null)
            {
                yield break;
            }

            float[] whole = new float[Measures];
            float[] without = new float[Measures];

            // While she plays: what drawing her lamps' kept shadows again costs, as her props move and come to rest, and as she turns.
            int asked = ShipLamps.Redraws;
            yield return Median(whole);
            told.Append((char)10).Append("bench: costs, the match playing · everything on: ").Append(Said(whole)).Append(" · ")
                .Append(ShipLamps.Redraws - asked).Append(" lamps' kept shadows asked drawn again");
            _view.KeepingStill = false;
            asked = ShipLamps.Redraws;
            yield return Median(without);
            int askedOff = ShipLamps.Redraws - asked;
            _view.KeepingStill = true;
            Cost(told, "keeping her props in her lamps' shadows while still (" + askedOff + " asked drawn again without)", whole, without);
            ShipLamps.RedrawTurned = false;
            yield return Median(without);
            ShipLamps.RedrawTurned = true;
            Cost(told, "drawing her lamps' kept shadows again as she turns, " + ShipLamps.TurnedAFrame + " a frame", whole, without);

            _loop.Hold = true;
            yield return Median(whole);
            told.Append((char)10).Append("bench: costs, the match held · everything on: ").Append(Said(whole));
            yield return Redrawing(_view, without);
            Cost(told, "her lamps' kept shadows all drawn again every frame (a negative cost)", whole, without);

            foreach (FrameSettingsField field in Costly)
            {
                bool was = data.renderingPathCustomFrameSettings.IsEnabled(field);
                bool masked = data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field];
                data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true;
                data.renderingPathCustomFrameSettings.SetEnabled(field, false);
                yield return Median(without);
                data.renderingPathCustomFrameSettings.SetEnabled(field, was);
                data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = masked;
                Cost(told, field + (was ? string.Empty : " (off already)"), whole, without);
            }

            foreach (int shadowed in new[] { 0, ShipLamps.Shadowed / 4, ShipLamps.Shadowed / 2 })
            {
                ShipLamps.ShadowedNow = shadowed;
                yield return Median(without);
                ShipLamps.ShadowedNow = ShipLamps.Shadowed;
                Cost(told, "her lamps' shadows past " + shadowed + " lamps", whole, without);
            }

            List<HDAdditionalLightData> mixed = new List<HDAdditionalLightData>();
            foreach (HDAdditionalLightData light in FindObjectsByType<HDAdditionalLightData>(FindObjectsSortMode.None))
            {
                if (light.alwaysDrawDynamicShadows && light.GetComponent<Light>().type != LightType.Directional)
                {
                    mixed.Add(light);
                }
            }

            mixed.ForEach(light => light.alwaysDrawDynamicShadows = false);
            yield return Median(without);
            mixed.ForEach(light => light.alwaysDrawDynamicShadows = true);
            Cost(told, "what moves drawn into the lamps' kept shadows every frame", whole, without);

            Light? sun = null;
            Dictionary<string, List<Light>> kinds = new Dictionary<string, List<Light>>();
            List<Light> lamps = new List<Light>();
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!light.enabled)
                {
                    continue;
                }

                if (light.type == LightType.Directional)
                {
                    sun = light;
                    continue;
                }

                lamps.Add(light);
                string kind = Kind(light);
                if (!kinds.TryGetValue(kind, out List<Light>? those))
                {
                    those = new List<Light>();
                    kinds[kind] = those;
                }

                those.Add(light);
            }

            foreach (KeyValuePair<string, List<Light>> kind in kinds)
            {
                kind.Value.ForEach(light => LightSwitch.Turn(light, false));
                yield return Median(without);
                kind.Value.ForEach(light => LightSwitch.Turn(light, true));
                Cost(told, "the lights named " + kind.Key + " (" + kind.Value.Count + " " + kind.Value[0].type + ")", whole, without);
            }

            if (sun != null)
            {
                LightShadows shadows = sun.shadows;
                sun.shadows = LightShadows.None;
                yield return Median(without);
                sun.shadows = shadows;
                Cost(told, "the sun's shadows", whole, without);
            }

            List<Renderer> inside = new List<Renderer>();
            foreach (Renderer drawn in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if ((drawn.renderingLayerMask & MatchView.Inside) != 0 && (drawn.renderingLayerMask & MatchView.Weathered) == 0
                    && drawn.shadowCastingMode != ShadowCastingMode.Off)
                {
                    inside.Add(drawn);
                }
            }

            List<ShadowCastingMode> casting = inside.ConvertAll(drawn => drawn.shadowCastingMode);
            inside.ForEach(drawn => drawn.shadowCastingMode = ShadowCastingMode.Off);
            yield return Median(without);
            for (int at = 0; at < inside.Count; at++)
            {
                inside[at].shadowCastingMode = casting[at];
            }

            Cost(told, "the shadows of what is inside her (" + inside.Count + " renderers)", whole, without);
            lamps.ForEach(light => LightSwitch.Turn(light, false));
            yield return Median(without);
            lamps.ForEach(light => LightSwitch.Turn(light, true));
            Cost(told, "every light but the sun (" + lamps.Count + ")", whole, without);
            yield return Median(without);
            told.Append((char)10).Append("bench: everything on again: ").Append(Said(without));
        }

        /// <summary>A timed frame slower than SlowMs, and what was done in it.</summary>
        private readonly struct Slow
        {
            private readonly float _ms;
            private readonly float _at;
            private readonly int _tick;
            private readonly int _collected;
            private readonly float _stepped;
            private readonly float _drawn;
            private readonly int _redrawn;
            private readonly bool _mirrored;

            public Slow(float ms, float at, int tick, int collected, float stepped, float drawn, int redrawn, bool mirrored)
            {
                _ms = ms;
                _at = at;
                _tick = tick;
                _collected = collected;
                _stepped = stepped;
                _drawn = drawn;
                _redrawn = redrawn;
                _mirrored = mirrored;
            }

            public float Ms => _ms;

            /// <summary>Its `bench: slow frame` line: when it came, the steps and drawing in it, and what else was done.</summary>
            public string Told()
            {
                CultureInfo plain = CultureInfo.InvariantCulture;
                return "bench: slow frame " + _ms.ToString("F0", plain) + " ms at " + _at.ToString("F2", plain) + " s, tick " + _tick.ToString(plain)
                    + " · steps " + _stepped.ToString("F1", plain) + " · drawing " + _drawn.ToString("F1", plain)
                    + (_collected > 0 ? " · a garbage collection" : string.Empty)
                    + (_redrawn > 0 ? " · kept shadows drawn again " + _redrawn.ToString(plain) : string.Empty)
                    + (_mirrored ? " · the eye's room mirrored anew" : string.Empty);
            }
        }
    }
}
