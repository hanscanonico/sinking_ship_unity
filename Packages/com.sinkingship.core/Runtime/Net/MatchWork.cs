using System;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// Where the work that makes a match ready runs — her sinking baked, and on a server her
    /// sim made and her bots seated —, for a server's rooms and for a player's client alike:
    /// here, on the caller's beat, done as it is begun (this class: the tests', a tool's), or
    /// apart from it (the socket package's ThreadWork: the server's, the game's), so no room's
    /// beat and no frame waits on a bake — a Titanic's takes seconds. The sim starts no thread
    /// (D1); only where its work runs is a host's.
    /// <para>
    /// The work is handed whether it runs apart: work run apart shares nothing with the
    /// caller's match rules and makes the match on rules of its own (MatchRules.Load), as a
    /// match made ahead on a worker does (the game's NextMatch), since nothing of a loaded ship
    /// takes a lock. Work that throws ends as a failed making (Making.Wait answers null): the
    /// room it was for alone is closed, or the client refuses that match.
    /// </para>
    /// </summary>
    public class MatchWork
    {
        /// <summary>
        /// Begins work, called by a name for the log and a thread; null when it cannot begin
        /// now — no thread to be had —, and its match is not built. Here: done at once, on the
        /// caller's beat, never apart.
        /// </summary>
        public virtual Making<T>? Begin<T>(string name, Func<bool, T> work)
            where T : class
        {
            return Making<T>.Done(Run(work, false));
        }

        /// <summary>
        /// Bakes a config's sinking, called from within the work: here one bake after another
        /// (MatchConfig.Sinking); a host with threads to spare bakes her hits side by side.
        /// </summary>
        public virtual void Bake(MatchConfig config)
        {
            config.Sinking();
        }

        /// <summary>Runs work, apart or not; null where it threw.</summary>
        protected static T? Run<T>(Func<bool, T> work, bool apart)
            where T : class
        {
            try
            {
                return work(apart);
            }
            catch (Exception)
            {
                // A match that cannot be made fails its room or its client alone, whatever it threw.
                return null;
            }
        }
    }
}
