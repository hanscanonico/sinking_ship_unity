namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A match being made ready where MatchWork runs it: on the caller's beat, done as it is
    /// begun, or elsewhere — a thread of the socket package's — looked in on each beat until
    /// it is done. Its result is null when the work failed (threw): its room alone is closed,
    /// or its client refuses the match.
    /// </summary>
    public abstract class Making<T>
        where T : class
    {
        /// <summary>Whether the work has ended, made or failed: Wait() then returns at once.</summary>
        public abstract bool IsDone();

        /// <summary>The work's result, waited for where it is not done yet; null where it failed.</summary>
        public abstract T? Wait();

        /// <summary>A making done already, with its result — null for one that failed.</summary>
        public static Making<T> Done(T? result)
        {
            return new Finished(result);
        }

        private sealed class Finished : Making<T>
        {
            private readonly T? _result;

            public Finished(T? result)
            {
                _result = result;
            }

            public override bool IsDone()
            {
                return true;
            }

            public override T? Wait()
            {
                return _result;
            }
        }
    }
}
