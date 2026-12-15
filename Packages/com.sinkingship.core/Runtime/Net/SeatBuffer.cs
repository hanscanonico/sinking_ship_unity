using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A client's seat on the host (D11): the frames heard from it, keyed by tick, behind
    /// the same door as every other seat's source (D3). A tick whose frame has not come is
    /// answered null, and the sim repeats the seat's last frame; a frame that comes after
    /// its tick was stepped is dropped, never rewound.
    /// </summary>
    public sealed class SeatBuffer : InputSource
    {
        public readonly int Seat;

        /// <summary>The tick of the last frame of this seat's that was applied, or -1: its ack.</summary>
        public int Applied = -1;

        /// <summary>The newest tick a frame has been heard for, or -1.</summary>
        public int Heard = -1;

        /// <summary>
        /// How many ticks before its tick was stepped that newest frame arrived; below zero
        /// it came late, and was dropped.
        /// </summary>
        public int Early;

        /// <summary>The newest snapshot tick its client says it holds, or -1: its next snapshot is told against it (WireCodec).</summary>
        public int Held = -1;

        private readonly Dictionary<int, InputFrame> _frames = new Dictionary<int, InputFrame>();

        public SeatBuffer(int seatId)
        {
            Seat = seatId;
        }

        /// <summary>
        /// Keeps each of the frames whose tick is the next to be stepped or later, and has not
        /// been heard before. Of a packet, only its last InputRedundancy frames count, and
        /// none past what a client may predict to: a frame further ahead is not heard of at
        /// all.
        /// </summary>
        public void Take(List<InputFrame> frames, int nextTick, NetRules netRules)
        {
            int horizon = nextTick + netRules.PredictionCapTicks();
            int newest = -1;
            int first = SimMath.Max(frames.Count - netRules.InputRedundancy, 0);
            for (int index = first; index < frames.Count; index++)
            {
                InputFrame frame = frames[index];
                if (frame.Tick > horizon)
                {
                    continue;
                }

                newest = SimMath.Max(newest, frame.Tick);
                if (frame.Tick >= nextTick && !_frames.ContainsKey(frame.Tick))
                {
                    _frames[frame.Tick] = frame;
                }
            }

            if (newest > Heard)
            {
                Heard = newest;
                Early = newest - nextTick;
            }
        }

        public override InputFrame? NextFrame(int tick)
        {
            bool found = _frames.TryGetValue(tick, out InputFrame frame);
            List<int> stale = new List<int>();
            foreach (int buffered in _frames.Keys)
            {
                if (buffered <= tick)
                {
                    stale.Add(buffered);
                }
            }

            foreach (int buffered in stale)
            {
                _frames.Remove(buffered);
            }

            if (!found)
            {
                return null;
            }

            Applied = tick;
            return frame;
        }
    }
}
