using System;
using System.Threading;
using SinkingShip.Core;
using SinkingShip.Core.Net;

namespace SinkingShip.Socket
{
    /// <summary>
    /// A match made ready apart from the beat (MatchWork): each making on a background thread
    /// of its own, her hits baked side by side on workers (SideBySideBakes), so a server's
    /// rooms and a player's frames step on while a Titanic bakes. The server's and the game's;
    /// the sim starts no thread. A making that cannot get a thread is not begun (null): the
    /// server refuses its START BUSY, a client bakes on its poll instead.
    /// </summary>
    public class ThreadWork : MatchWork
    {
        public override Making<T>? Begin<T>(string name, Func<bool, T> work)
            where T : class
        {
            OnThread<T> making = new OnThread<T>();
            Thread thread = new Thread(() => making.Finish(Run(work, true)))
            {
                IsBackground = true,
                Name = name,
            };
            try
            {
                thread.Start();
            }
            catch (OutOfMemoryException)
            {
                return null;
            }
            catch (ThreadStartException)
            {
                return null;
            }

            return making;
        }

        public override void Bake(MatchConfig config)
        {
            SideBySideBakes.Bake(config);
        }

        /// <summary>A making on a thread: done once the thread has handed its result over.</summary>
        private sealed class OnThread<T> : Making<T>
            where T : class
        {
            private readonly ManualResetEventSlim _done = new ManualResetEventSlim(false);
            private T? _result;

            public void Finish(T? result)
            {
                _result = result;
                _done.Set();
            }

            public override bool IsDone()
            {
                return _done.IsSet;
            }

            public override T? Wait()
            {
                _done.Wait();
                return _result;
            }
        }
    }
}
