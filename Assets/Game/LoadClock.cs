using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// How long a match's load takes, step by step, said in the player's log as it goes: a
    /// `load:` line at each step, with the seconds since the load was asked for — the player
    /// started, Play or a rematch pressed — and since the step before. What a change to her
    /// making is judged on (BenchRun, `make bench`). It reads the clock and the process's
    /// memory only, and decides nothing. Called on the main thread.
    /// </summary>
    public static class LoadClock
    {
        /// <summary>The moment the load was asked for, and the last step's, in seconds since the player started.</summary>
        private static double _asked;
        private static double _last;

        /// <summary>The seconds since the player started (Unity's clock: it includes the engine's own start).</summary>
        private static double Now => Time.realtimeSinceStartupAsDouble;

        /// <summary>Seconds since the load was asked for.</summary>
        public static double Seconds => Now - _asked;

        /// <summary>A load asked for now: its steps are timed from here.</summary>
        public static void Begin(string what)
        {
            _asked = Now;
            _last = _asked;
            UnityEngine.Debug.Log("load: " + what + " asked for");
        }

        /// <summary>A step of the load done: its line in the log.</summary>
        public static void Mark(string step)
        {
            double now = Now;
            CultureInfo plain = CultureInfo.InvariantCulture;
            UnityEngine.Debug.Log("load: " + step + " · " + (now - _asked).ToString("F2", plain) + " s (+"
                + (now - _last).ToString("F2", plain) + " s) · " + Memory());
            _last = now;
        }

        /// <summary>
        /// The process's private memory now and at its most, and the managed heap, in GB, as a
        /// log line says them: Windows' own count (the Mono runtime's Process answers 0 there);
        /// the heap alone elsewhere.
        /// </summary>
        public static string Memory()
        {
            return Memory(out _);
        }

        /// <summary>The process's private memory in GB as Windows counts it, or NaN where it is not counted.</summary>
        public static double PrivateGb()
        {
            Memory(out double gb);
            return gb;
        }

        private static string Memory(out double privateGb)
        {
            privateGb = double.NaN;
            CultureInfo plain = CultureInfo.InvariantCulture;
            double gb = 1024.0 * 1024.0 * 1024.0;
            string managed = (System.GC.GetTotalMemory(false) / gb).ToString("F2", plain) + " GB managed";
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            Counters counters = new Counters { Size = (uint)Marshal.SizeOf(typeof(Counters)) };
            if (GetProcessMemoryInfo(GetCurrentProcess(), ref counters, counters.Size))
            {
                privateGb = (ulong)counters.PrivateUsage / gb;
                return ((ulong)counters.PrivateUsage / gb).ToString("F1", plain) + " GB private (at most "
                    + ((ulong)counters.PeakPagefileUsage / gb).ToString("F1", plain) + "), " + managed;
            }
#endif
            return managed;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        /// <summary>Windows' PROCESS_MEMORY_COUNTERS_EX.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Counters
        {
            public uint Size;
            public uint PageFaults;
            public System.UIntPtr PeakWorkingSet;
            public System.UIntPtr WorkingSet;
            public System.UIntPtr PeakPagedPool;
            public System.UIntPtr PagedPool;
            public System.UIntPtr PeakNonPagedPool;
            public System.UIntPtr NonPagedPool;
            public System.UIntPtr PagefileUsage;
            public System.UIntPtr PeakPagefileUsage;
            public System.UIntPtr PrivateUsage;
        }

        [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessMemoryInfo(System.IntPtr process, ref Counters counters, uint size);

        [DllImport("kernel32.dll")]
        private static extern System.IntPtr GetCurrentProcess();
#endif

        /// <summary>
        /// Milliseconds of one piece of her making, by part, on the thread that makes it: each
        /// part's time is what ran between the step before it and its own, on the main thread
        /// the frames between left out (Resume after each); a body's runs on several workers
        /// added together (Add).
        /// </summary>
        public sealed class Parts
        {
            private readonly Stopwatch _watch = Stopwatch.StartNew();
            private readonly List<string> _names = new List<string>();
            private readonly List<double> _ms = new List<double>();

            /// <summary>Its main thread taken up again after a frame went by: the frame is no part's.</summary>
            public void Resume()
            {
                _watch.Restart();
            }

            /// <summary>A part done: the main thread's time since the last part, or since it was resumed, is its.</summary>
            public void Took(string part)
            {
                double ms = _watch.Elapsed.TotalMilliseconds;
                int at = _names.IndexOf(part);
                if (at < 0)
                {
                    _names.Add(part);
                    _ms.Add(ms);
                }
                else
                {
                    _ms[at] += ms;
                }

                _watch.Restart();
            }

            /// <summary>Milliseconds of a part timed elsewhere added to it.</summary>
            public void Add(string part, double ms)
            {
                int at = _names.IndexOf(part);
                if (at < 0)
                {
                    _names.Add(part);
                    _ms.Add(ms);
                }
                else
                {
                    _ms[at] += ms;
                }
            }

            /// <summary>Another's milliseconds added to these, part by part: the runs of one body on several workers (Bodywork).</summary>
            public void Add(Parts other)
            {
                for (int at = 0; at < other._names.Count; at++)
                {
                    int mine = _names.IndexOf(other._names[at]);
                    if (mine < 0)
                    {
                        _names.Add(other._names[at]);
                        _ms.Add(other._ms[at]);
                    }
                    else
                    {
                        _ms[mine] += other._ms[at];
                    }
                }
            }

            /// <summary>The main thread's milliseconds in all.</summary>
            public double Total()
            {
                double total = 0.0;
                foreach (double ms in _ms)
                {
                    total += ms;
                }

                return total;
            }

            /// <summary>Each part's milliseconds, in the order they were first taken.</summary>
            public override string ToString()
            {
                CultureInfo plain = CultureInfo.InvariantCulture;
                StringBuilder told = new StringBuilder();
                for (int at = 0; at < _names.Count; at++)
                {
                    told.Append(at == 0 ? string.Empty : ", ").Append(_names[at]).Append(' ').Append(_ms[at].ToString("F0", plain)).Append(" ms");
                }

                return told.ToString();
            }
        }
    }
}
