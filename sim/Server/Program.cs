using System;
using System.Diagnostics;
using System.Threading;

namespace SinkingShip.Server
{
    /// <summary>
    /// `make serve`: the game's rooms served over WebSocket until --matches matches have
    /// finished, or Ctrl+C. Frames are run at the rules' headless_fps, each as long as the
    /// clock says it was.
    ///
    ///   dotnet run --project sim/Server -- --data=Data --port=47923 --bind=0.0.0.0
    /// </summary>
    public static class Program
    {
        /// <summary>How long a stopped server waits for its closes to go out before the process ends.</summary>
        public const int DrainMilliseconds = 300;

        public static int Main(string[] args)
        {
            ServerLoop? loop = ServerLoop.Start(ServerArgs.Parse(args), Console.Out, Console.Error);
            if (loop == null)
            {
                return 1;
            }

            int stop = 0;
            Console.CancelKeyPress += (_, press) =>
            {
                press.Cancel = true;
                Interlocked.Exchange(ref stop, 1);
            };
            double frame = 1.0 / Math.Max(1, loop.Rules.HeadlessFps);
            Stopwatch clock = Stopwatch.StartNew();
            double last = 0.0;
            while (!loop.Served && Volatile.Read(ref stop) == 0)
            {
                double now = clock.Elapsed.TotalSeconds;
                loop.Frame(now - last);
                last = now;
                double rest = frame - (clock.Elapsed.TotalSeconds - now);
                if (rest > 0.0)
                {
                    Thread.Sleep(TimeSpan.FromSeconds(rest));
                }
            }

            loop.Stop();
            Thread.Sleep(DrainMilliseconds);
            return 0;
        }
    }
}
