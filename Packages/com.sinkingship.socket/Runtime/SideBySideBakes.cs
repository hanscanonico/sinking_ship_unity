using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Socket
{
    /// <summary>
    /// The must-sink rule's bakes side by side (MustSink.Choosing, R20): its hits made in the
    /// rule's order on the caller's thread, each baked on a worker of its own, so many at once,
    /// and handed back as each ends — the rule weighs them in its order and takes the first
    /// that sinks her, the very choice it makes baking them one after another, to the bit. The
    /// rule's wall time is then about its longest bake's rather than all of theirs. Here, beside
    /// the sim and not in it, since the sim runs on one thread; the game, `make match` and the
    /// tests run it, and a bake left to the sim (MatchConfig.BakeSome) runs them one at a time.
    /// </summary>
    public static class SideBySideBakes
    {
        /// <summary>
        /// How many bakes run at once by default: a Titanic's three drawn hits, her rung and her
        /// sure hit starting as those end. Under the player's Mono, whose collector takes one
        /// lock for every object made, her five bakes at once took about as long as three
        /// (Titanic 1701: 8.5 s one after another, 4.4 s three at once, 4.0 s five), and three
        /// waste half what five do where her first hit sinks her: the bakes past it run till it
        /// ends, each holding its states.
        /// </summary>
        public const int Width = 3;

        /// <summary>How many steps a worker takes between looks at whether its bake is still wanted.</summary>
        public const int Slice = 8;

        /// <summary>How long the caller waits on its workers, in milliseconds, between looks at whether it is to stop.</summary>
        public const int Look = 20;

        /// <summary>
        /// Bakes a config's sinking: every hit the rule makes baked side by side, so many at
        /// once (width), till the rule has chosen or stop says to; whether it has — at once for
        /// a match with nothing to bake. Stepped hears how many steps a worker took, from that
        /// worker's thread.
        /// </summary>
        public static bool Bake(MatchConfig config, int width = Width, Func<bool>? stop = null, Action<int>? stepped = null)
        {
            MustSink.Choosing? choosing = config.Choosing();
            return choosing == null || Bake(choosing, width, stop, stepped);
        }

        /// <summary>
        /// Bakes the rule's hits side by side, so many at once, till it has chosen or stop says
        /// to; whether it has. A bake past the one chosen is left unfinished; one left by a stop
        /// is never handed back, and the rule is to be dropped.
        /// </summary>
        public static bool Bake(MustSink.Choosing choosing, int width, Func<bool>? stop, Action<int>? stepped)
        {
            List<Running> running = new List<Running>();
            try
            {
                while (!choosing.IsDone())
                {
                    if (stop != null && stop())
                    {
                        break;
                    }

                    while (running.Count < Math.Max(1, width))
                    {
                        MustSink.Bake? next = choosing.Next();
                        if (next == null)
                        {
                            break;
                        }

                        running.Add(new Running(next, stepped));
                    }

                    if (running.Count == 0)
                    {
                        break;
                    }

                    Task[] tasks = new Task[running.Count];
                    for (int at = 0; at < running.Count; at++)
                    {
                        tasks[at] = running[at].Done;
                    }

                    Task.WaitAny(tasks, stop != null ? Look : Timeout.Infinite);
                    for (int at = 0; at < running.Count; at++)
                    {
                        Running ended = running[at];
                        if (!ended.Done.IsCompleted)
                        {
                            continue;
                        }

                        if (ended.Done.Exception != null)
                        {
                            ExceptionDispatchInfo.Capture(ended.Done.Exception.InnerException ?? ended.Done.Exception).Throw();
                        }

                        running.RemoveAt(at);
                        at -= 1;
                        choosing.Baked(ended.Bake);
                    }
                }
            }
            finally
            {
                // Bakes no longer wanted — past the one chosen, or all of them on a stop — end at
                // their next slice, and none is left running once this returns.
                foreach (Running left in running)
                {
                    left.Wanted = false;
                }

                foreach (Running left in running)
                {
                    try
                    {
                        left.Done.Wait();
                    }
                    catch (AggregateException)
                    {
                        // Its fault is the bake's own, of a bake no longer wanted.
                    }
                }
            }

            return choosing.IsDone();
        }

        /// <summary>One bake on a worker: run a slice at a time while it is wanted, till it ends.</summary>
        private sealed class Running
        {
            public readonly MustSink.Bake Bake;
            public readonly Task Done;
            public volatile bool Wanted = true;

            public Running(MustSink.Bake bake, Action<int>? stepped)
            {
                Bake = bake;
                Done = Task.Run(() => Run(stepped));
            }

            private void Run(Action<int>? stepped)
            {
                while (Wanted)
                {
                    int before = Bake.Steps();
                    bool over = Bake.Run(Slice);
                    stepped?.Invoke(Bake.Steps() - before);
                    if (over)
                    {
                        return;
                    }
                }
            }
        }
    }
}
