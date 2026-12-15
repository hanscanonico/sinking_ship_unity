using System;
using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// The one loop (D13). The scene, the headless tool, the tests and later the server
    /// all step a match through here: one frame per seat in seat order, the sim steps,
    /// the frames go to the log, the snapshot goes to the digest and to every source.
    /// </summary>
    public sealed class MatchRunner
    {
        public MatchSim Sim;
        public InputLog InputLog;
        public SnapshotDigest Digest = new SnapshotDigest();

        /// <summary>The latest snapshot — what presentation and bots read.</summary>
        public Dictionary<string, object> Snapshot;

        private readonly List<InputSource> _sources;

        /// <summary>sources holds one source per seat, indexed by seat id.</summary>
        public MatchRunner(MatchSim matchSim, List<InputSource> sources)
        {
            if (sources.Count != matchSim.Config.Seats)
            {
                throw new ArgumentException("one input source per seat");
            }

            Sim = matchSim;
            _sources = sources;
            InputLog = new InputLog(Sim.Config, Sim.State.Tick);
            Snapshot = Sim.Snapshot();
            Digest.Add(Snapshot, Sim.IsOver());
            Show(Snapshot);
        }

        public bool IsOver()
        {
            return Sim.IsOver();
        }

        /// <summary>Whether the match has its result (MatchSim.IsDecided); it may play on (Rust ADR 0107).</summary>
        public bool IsDecided()
        {
            return Sim.IsDecided();
        }

        public int Tick()
        {
            return Sim.State.Tick;
        }

        public List<SimEvent> Step()
        {
            if (Sim.IsOver())
            {
                return new List<SimEvent>();
            }

            int tickNow = Sim.State.Tick;
            List<InputFrame?> frames = new List<InputFrame?>(_sources.Count);
            foreach (InputSource source in _sources)
            {
                frames.Add(source.NextFrame(tickNow));
            }

            InputLog.Record(tickNow, frames);
            List<SimEvent> events = Sim.Step(frames);
            Snapshot = Sim.Snapshot();
            Digest.Add(Snapshot, Sim.IsOver());
            Show(Snapshot);
            return events;
        }

        /// <summary>
        /// Steps until the match ends or so many more ticks have run; returns
        /// every event, in order.
        /// </summary>
        public List<SimEvent> Run(int maxTicks)
        {
            List<SimEvent> events = new List<SimEvent>();
            int stop = Sim.State.Tick + maxTicks;
            while (!Sim.IsOver() && Sim.State.Tick < stop)
            {
                events.AddRange(Step());
            }

            return events;
        }

        private void Show(Dictionary<string, object> latest)
        {
            ShipPose pose = Sim.Pose();
            foreach (InputSource source in _sources)
            {
                source.Observe(latest, pose);
            }
        }
    }
}
