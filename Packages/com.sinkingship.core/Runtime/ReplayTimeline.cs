using System;
using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// A replay played back a tick at a time, and sought to any tick of it (R2, #210):
    /// the match's sim run again from its ReplayFile's log through the one loop
    /// (MatchRunner, D13). A position is the sim's tick — the next to be stepped — from the
    /// log's first tick to one past its last, the state after the last frame.
    ///
    /// Stepping forward keeps a keyframe — the sim's snapshot — every keyframe_every ticks
    /// of ReplayRules, the first tick included. Seek() restores the latest keyframe at or
    /// before its target (MatchSim.Restore, D5) and steps on to it, keeping keyframes as it
    /// goes past the furthest kept; the events of those steps are dropped, since
    /// presentation resyncs from the snapshot. Keyframes are bounded by the log: at 60
    /// ticks between them an 8-seat steamer match keeps one snapshot of about 20 kB every
    /// two seconds, some 600 kB a minute of match, however often it is sought.
    /// </summary>
    public sealed class ReplayTimeline
    {
        public ReplayFile File;

        private readonly MatchConfig _config;
        private readonly MatchSim _sim;
        private readonly List<InputSource> _sources;
        private MatchRunner _runner;
        private readonly int _every;

        /// <summary>Keyframes by the tick they are the state at.</summary>
        private readonly Dictionary<int, Dictionary<string, object>> _keyframes =
            new Dictionary<int, Dictionary<string, object>>();

        /// <summary>
        /// A replay played under rules, on a config — the match its choices make
        /// (ReplayFile.Config), handed in so the caller can have its sinking baked ahead
        /// rather than here. A config the log was not played under is an error: the replay
        /// would not be the match (Playable()).
        /// </summary>
        public ReplayTimeline(ReplayFile replay, ReplayRules rules, MatchConfig config)
        {
            File = replay;
            _every = SimMath.Max(1, rules.KeyframeEvery);
            _config = config;
            if (config == null || replay.Log!.FirstTick != 0 || !replay.Log.Matches(config))
            {
                throw new ArgumentException("a timeline of a playable replay, on its own match");
            }

            _sim = MatchSim.Create(_config);
            _sources = replay.ReplaySources();
            _runner = new MatchRunner(_sim, _sources);
            Keep();
        }

        /// <summary>The sim's tick: the next to be stepped.</summary>
        public int Tick()
        {
            return _runner.Tick();
        }

        public int FirstTick()
        {
            return File.Log!.FirstTick;
        }

        /// <summary>The position after the last frame of the log: the end of the replay.</summary>
        public int LastTick()
        {
            return File.Log!.LastTick() + 1;
        }

        /// <summary>
        /// Whether there is nothing more to step: the log is used up, or the match ended before
        /// it was (the sim steps no further once over, whatever frames remain).
        /// </summary>
        public bool AtEnd()
        {
            return Tick() >= LastTick() || _sim.IsOver();
        }

        public Dictionary<string, object> Snapshot()
        {
            return _runner.Snapshot;
        }

        /// <summary>
        /// The sim as it stands at Tick(), for what presentation reads of a match beyond its
        /// snapshot (the schedule, the ship).
        /// </summary>
        public MatchSim Sim()
        {
            return _sim;
        }

        /// <summary>
        /// The one loop stepping the replay now: a seek back makes another (MatchRunner, D13),
        /// so whoever holds it asks again after one. Its sim is Sim(), the same object throughout.
        /// </summary>
        public MatchRunner Runner()
        {
            return _runner;
        }

        /// <summary>One tick on, from the log's frames; nothing, at the end.</summary>
        public List<SimEvent> Step()
        {
            if (AtEnd())
            {
                return new List<SimEvent>();
            }

            List<SimEvent> events = _runner.Step();
            Keep();
            return events;
        }

        /// <summary>
        /// To a target, clamped to the replay: back through the latest keyframe at or
        /// before it, or on from here — whichever is nearer — then step by step, those steps'
        /// events dropped.
        /// </summary>
        public void Seek(int target)
        {
            int to = SimMath.Clamp(target, FirstTick(), LastTick());
            int from = KeyframeBefore(to);
            if (to < Tick() || from > Tick())
            {
                _sim.Restore(_keyframes[from]);
                _runner = new MatchRunner(_sim, _sources);
            }

            while (Tick() < to && !_sim.IsOver())
            {
                _runner.Step();
                Keep();
            }
        }

        /// <summary>The latest keyframe's tick at or before a tick; there is always the first.</summary>
        private int KeyframeBefore(int at)
        {
            int found = FirstTick();
            foreach (int kept in _keyframes.Keys)
            {
                if (kept <= at && kept > found)
                {
                    found = kept;
                }
            }

            return found;
        }

        /// <summary>Keeps the snapshot of the tick now when it is on the keyframe beat and not kept yet.</summary>
        private void Keep()
        {
            int at = Tick();
            if ((at - FirstTick()) % _every != 0 || _keyframes.ContainsKey(at))
            {
                return;
            }

            _keyframes[at] = Copied(_runner.Snapshot);
        }

        /// <summary>
        /// A snapshot copied through and through, as the Godot game duplicates one: every list
        /// and every record of it its own, so nothing the match does later reaches a keyframe.
        /// </summary>
        private static Dictionary<string, object> Copied(Dictionary<string, object> record)
        {
            Dictionary<string, object> copy = new Dictionary<string, object>(record.Count);
            foreach (KeyValuePair<string, object> field in record)
            {
                switch (field.Value)
                {
                    case List<Dictionary<string, object>> records:
                        List<Dictionary<string, object>> copies = new List<Dictionary<string, object>>(records.Count);
                        foreach (Dictionary<string, object> entry in records)
                        {
                            copies.Add(Copied(entry));
                        }

                        copy[field.Key] = copies;
                        break;
                    case List<int> ints:
                        copy[field.Key] = new List<int>(ints);
                        break;
                    case double[] amounts:
                        copy[field.Key] = (double[])amounts.Clone();
                        break;
                    default:
                        copy[field.Key] = field.Value;
                        break;
                }
            }

            return copy;
        }
    }
}
