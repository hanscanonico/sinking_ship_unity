using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using SinkingShip.Core;
using SinkingShip.Core.Net;

namespace SinkingShip.Crowd
{
    /// <summary>
    /// `make crowd`: players played by a program against a server (`make serve`, or wss://),
    /// a thread a room, the Rust port's crowd (its PR #136, ADR 0129). Every --every seconds
    /// it prints the host tick rate each playing player sees, the longest gap between new
    /// snapshots, the clients' re-simulation and beat, and the refusals and closes; the
    /// server's own log gives its tick and bytes a room. How a change to the server's load
    /// is measured.
    ///
    ///   dotnet run --project sim/Crowd -- --players=64 --ship=titanic --seconds=120
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            CrowdArgs? parsed = CrowdArgs.Parse(args, out string why);
            if (parsed == null)
            {
                Console.Error.WriteLine("crowd: " + why);
                return 2;
            }

            MatchRules.Load(parsed.Data);
            NetRules.LoadDefault(parsed.Data);
            int rooms = (parsed.Players + parsed.PerRoom - 1) / parsed.PerRoom;
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "crowd: {0} players in {1} room(s) of up to {2} on {3} · ship {4} · {5} · {6} s",
                parsed.Players,
                rooms,
                parsed.PerRoom,
                parsed.Server,
                parsed.Quick ? "quick" : parsed.Ship.Length > 0 ? parsed.Ship : "the server's",
                parsed.Bots ? "bots" : "wanderers",
                parsed.Seconds));
            Stopwatch started = Stopwatch.StartNew();
            int stop = 0;
            Console.CancelKeyPress += (_, press) =>
            {
                press.Cancel = true;
                Interlocked.Exchange(ref stop, 1);
            };
            RoomSeen[] slots = new RoomSeen[rooms];
            List<Thread> threads = new List<Thread>();
            for (int index = 0; index < rooms; index++)
            {
                slots[index] = new RoomSeen();
                int at = index;
                int count = Math.Min(parsed.PerRoom, parsed.Players - (index * parsed.PerRoom));
                Thread thread = new Thread(() =>
                {
                    Thread.Sleep(TimeSpan.FromSeconds(parsed.Stagger * at));
                    // A room's own rules: MatchRules keeps what it loads, for one thread.
                    CrowdRoom room = new CrowdRoom(parsed, at, count, MatchRules.Load(parsed.Data), NetRules.LoadDefault(parsed.Data));
                    Run(room, () => Volatile.Read(ref stop) == 1 || started.Elapsed.TotalSeconds >= parsed.Seconds, seen =>
                    {
                        lock (slots)
                        {
                            slots[at] = seen;
                        }
                    });
                });
                thread.IsBackground = true;
                thread.Start();
                threads.Add(thread);
            }

            double next = parsed.Every;
            while (started.Elapsed.TotalSeconds < parsed.Seconds && Volatile.Read(ref stop) == 0)
            {
                Thread.Sleep(100);
                if (started.Elapsed.TotalSeconds >= next)
                {
                    next += parsed.Every;
                    lock (slots)
                    {
                        Console.WriteLine(Report(started.Elapsed.TotalSeconds, slots));
                    }
                }
            }

            Interlocked.Exchange(ref stop, 1);
            foreach (Thread thread in threads)
            {
                thread.Join();
            }

            return 0;
        }

        /// <summary>A room's beats at the sim's rate, five at most at a go, its window told each second.</summary>
        private static void Run(CrowdRoom room, Func<bool> done, Action<RoomSeen> tell)
        {
            Stopwatch clock = Stopwatch.StartNew();
            Stopwatch window = Stopwatch.StartNew();
            double last = 0.0;
            double owed = 0.0;
            while (!done())
            {
                double now = clock.Elapsed.TotalSeconds;
                owed += now - last;
                last = now;
                room.Read();
                room.Script();
                int beats = 0;
                while (owed >= Ticks.SecondsPerTick && beats < 5)
                {
                    owed -= Ticks.SecondsPerTick;
                    beats += 1;
                    room.Beat();
                }

                owed = Math.Min(owed, 5.0 * Ticks.SecondsPerTick);
                double span = window.Elapsed.TotalSeconds;
                if (span >= 1.0)
                {
                    tell(room.Window(span).Copy());
                    window.Restart();
                }

                Thread.Sleep(2);
            }

            room.HangUp();
        }

        private static string Report(double seconds, RoomSeen[] slots)
        {
            RoomSeen all = new RoomSeen();
            foreach (RoomSeen seen in slots)
            {
                all.Add(seen);
            }

            all.Rates.Sort();
            double low = all.Rates.Count > 0 ? all.Rates[0] : 0.0;
            double middle = all.Rates.Count > 0 ? all.Rates[all.Rates.Count / 2] : 0.0;
            return string.Format(
                CultureInfo.InvariantCulture,
                "t {0,4:0} s · connected {1,3} · playing {2,3} · host Hz min {3:0.0} p50 {4:0.0} · stall max {5:0} ms · resim max {6:0.0} · client beat max {7:0.0} ms · matches ended {8} · refused {9} · closed {10}",
                seconds,
                all.Connected,
                all.Playing,
                low,
                middle,
                all.StallMs,
                all.ResimMean,
                all.StepMs,
                all.Ended,
                Told(all.Refused),
                Told(all.Closed));
        }

        private static string Told(SortedDictionary<string, int> counts)
        {
            StringBuilder text = new StringBuilder("{");
            foreach (KeyValuePair<string, int> each in counts)
            {
                text.Append(text.Length > 1 ? ", " : "").Append(each.Key).Append(": ").Append(each.Value.ToString(CultureInfo.InvariantCulture));
            }

            return text.Append('}').ToString();
        }
    }
}
