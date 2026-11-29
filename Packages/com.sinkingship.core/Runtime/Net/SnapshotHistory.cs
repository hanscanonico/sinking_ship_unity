using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// The snapshots a client holds from its host, oldest first, kept for a second behind
    /// the newest — each with every seat of the match, by id: a snapshot that lists only
    /// some (D11, SH22) keeps the others where the one before it had them. Between two of
    /// them, a tick is drawn by interpolating the bodies and the crates.
    /// </summary>
    public sealed class SnapshotHistory
    {
        /// <summary>How far behind the newest a snapshot is kept.</summary>
        public const int KeptTicks = Ticks.Rate;

        private readonly List<Dictionary<string, object>> _snapshots = new List<Dictionary<string, object>>();

        /// <summary>A history that starts at a snapshot with every seat.</summary>
        public SnapshotHistory(Dictionary<string, object> first)
        {
            _snapshots.Add(first);
        }

        public Dictionary<string, object> Newest()
        {
            return _snapshots[_snapshots.Count - 1];
        }

        /// <summary>
        /// Takes a snapshot in where its tick falls; true when it is the newest yet. One
        /// already held, or older than any kept, is ignored.
        /// </summary>
        public bool Add(Dictionary<string, object> snapshot)
        {
            int tick = (int)snapshot["tick"];
            int index = _snapshots.Count;
            while (index > 0 && (int)_snapshots[index - 1]["tick"] >= tick)
            {
                if ((int)_snapshots[index - 1]["tick"] == tick)
                {
                    return false;
                }

                index -= 1;
            }

            if (index == 0)
            {
                return false;
            }

            _snapshots.Insert(index, Whole(snapshot, _snapshots[index - 1]));
            bool newer = index == _snapshots.Count - 1;
            while ((int)_snapshots[0]["tick"] < (int)Newest()["tick"] - KeptTicks)
            {
                _snapshots.RemoveAt(0);
            }

            return newer;
        }

        /// <summary>
        /// The match at a tick as the host had it: the snapshot of that tick, or the bodies and
        /// crates part of the way between the two either side of it — held at the oldest or
        /// the newest outside them. A copy whose top level and seat list may be changed.
        /// </summary>
        public Dictionary<string, object> At(int tick)
        {
            Dictionary<string, object> before = _snapshots[0];
            Dictionary<string, object> after = before;
            foreach (Dictionary<string, object> snapshot in _snapshots)
            {
                after = snapshot;
                if ((int)snapshot["tick"] > tick)
                {
                    break;
                }

                before = snapshot;
            }

            Dictionary<string, object> view = new Dictionary<string, object>(before);
            int beforeTick = (int)before["tick"];
            int span = (int)after["tick"] - beforeTick;
            if (span <= 0 || tick <= beforeTick)
            {
                view["seats"] = new List<Dictionary<string, object>>(Records(before, "seats"));
                return view;
            }

            double alpha = (double)(tick - beforeTick) / span;
            view["seats"] = Between(Records(before, "seats"), Records(after, "seats"), alpha);
            view["props"] = Between(Records(before, "props"), Records(after, "props"), alpha, true);
            return view;
        }

        private static List<Dictionary<string, object>> Records(Dictionary<string, object> snapshot, string key)
        {
            return (List<Dictionary<string, object>>)snapshot[key];
        }

        /// <summary>A snapshot with every seat an earlier one has that it leaves out, in seat order.</summary>
        private static Dictionary<string, object> Whole(Dictionary<string, object> snapshot, Dictionary<string, object> earlier)
        {
            List<Dictionary<string, object>> seats = new List<Dictionary<string, object>>(Records(earlier, "seats"));
            foreach (Dictionary<string, object> entry in Records(snapshot, "seats"))
            {
                int seat = (int)entry["seat"];
                if (seat >= 0 && seat < seats.Count)
                {
                    seats[seat] = entry;
                }
            }

            Dictionary<string, object> whole = new Dictionary<string, object>(snapshot);
            whole["seats"] = seats;
            return whole;
        }

        /// <summary>
        /// Each entry of then — seats or crates, in the same order as now — alpha of the way to
        /// now's: where it is, how fast and, for a seat, where it faces; the rest as then has
        /// it. Where shared, one the two hold alike is then's own — a crate is read, never
        /// edited: a laid saloon at rest is copied nowhere.
        /// </summary>
        private static List<Dictionary<string, object>> Between(
            List<Dictionary<string, object>> then, List<Dictionary<string, object>> now, double alpha, bool shared = false)
        {
            List<Dictionary<string, object>> entries = new List<Dictionary<string, object>>(then.Count);
            for (int index = 0; index < then.Count; index++)
            {
                Dictionary<string, object> from = then[index];
                // A host's snapshot is read as hostile: one shorter than the last holds the rest still.
                Dictionary<string, object> to = index < now.Count ? now[index] : from;
                if (shared && SnapshotEntries.Same(from, to))
                {
                    entries.Add(from);
                    continue;
                }

                Dictionary<string, object> entry = new Dictionary<string, object>(from);
                entry["pos"] = ((Vec3)from["pos"]).Lerp((Vec3)to["pos"], alpha);
                entry["vel"] = ((Vec3)from["vel"]).Lerp((Vec3)to["vel"], alpha);
                if (entry.ContainsKey("facing"))
                {
                    entry["facing"] = SimMath.LerpAngle((double)from["facing"], (double)to["facing"], alpha);
                }

                entries.Add(entry);
            }

            return entries;
        }
    }
}
