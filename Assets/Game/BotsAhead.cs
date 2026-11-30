using System.Collections.Generic;
using System.Threading.Tasks;
using SinkingShip.Core;
using SinkingShip.Core.Ai;

namespace SinkingShip.Game
{
    /// <summary>
    /// A match's bots (D10) deciding each beat a beat ahead, on a worker thread, while the
    /// frames before it are drawn (the Godot game's BotsAhead): once every bot of them has
    /// been shown the snapshot a step made (InputSource.Observe), their frames for the next
    /// tick are worked out — each bot's NextFrame, in seat order, as the runner asks them at
    /// its next step — and handed over as the runner asks for them, waited for only if they
    /// are not done yet.
    /// <para>
    /// Nothing any bot decides changes, nor when: a bot reads only what it has been shown, so
    /// deciding as soon as it has been shown is deciding when asked; and it shares nothing
    /// with the rest of the match but what nobody changes while it works — the snapshot and
    /// the pose handed it, her baked schedule's pure reads — its views, floors, walk graphs
    /// and Surfaces its own. The runner's next step waits for the beat, so the sim never
    /// steps while a bot thinks: only the drawing runs beside it. Only which thread does the
    /// work, and when, is this class's: the beat's own time, outside the sim (D2).
    /// </para>
    /// </summary>
    public sealed class BotsAhead
    {
        private readonly List<InputSource> _bots = new List<InputSource>();

        /// <summary>How many of them have been shown the latest snapshot.</summary>
        private int _shown;

        /// <summary>The tick the frames worked out ahead are for, and per bot its frame and whether it is there to take.</summary>
        private int _tick = -1;
        private InputFrame?[] _frames = System.Array.Empty<InputFrame?>();
        private bool[] _ready = System.Array.Empty<bool>();

        /// <summary>The worker's beat deciding them, or null.</summary>
        private Task? _task;

        /// <summary>How many beats were decided ahead.</summary>
        public int Beats { get; private set; }

        /// <summary>
        /// Sources, one per seat, with each bot among them deciding ahead: one BotsAhead for
        /// them all, so they decide on one thread in seat order. Any other source — the local
        /// seat, a replay's — is left as it is.
        /// </summary>
        public static List<InputSource> Of(List<InputSource> sources, out BotsAhead group)
        {
            group = new BotsAhead();
            List<InputSource> made = new List<InputSource>(sources.Count);
            foreach (InputSource source in sources)
            {
                if (source is BotInputSource)
                {
                    made.Add(new Seat(group, group._bots.Count));
                    group._bots.Add(source);
                }
                else
                {
                    made.Add(source);
                }
            }

            group._frames = new InputFrame?[group._bots.Count];
            group._ready = new bool[group._bots.Count];
            return made;
        }

        /// <summary>Waits for the beat under way, if any: what the game does before it lets the match go.</summary>
        public void Finish()
        {
            if (_task == null)
            {
                return;
            }

            Task task = _task;
            _task = null;

            // A bot that threw throws here, on the main thread, as it would have deciding there.
            task.GetAwaiter().GetResult();
        }

        /// <summary>Bot index shown a snapshot at a pose; the last of them shown it, the next tick's decisions start — but for a match that has ended.</summary>
        private void Observe(int index, Dictionary<string, object> snapshot, ShipPose pose)
        {
            Finish();
            _bots[index].Observe(snapshot, pose);
            _shown++;
            if (_shown < _bots.Count)
            {
                return;
            }

            _shown = 0;
            System.Array.Clear(_ready, 0, _ready.Length);
            if ((int)snapshot["phase"] == (int)MatchState.MatchPhase.Ended)
            {
                return;
            }

            // The one thing of a pose worked out on first asking, worked out here: the rest of
            // the match reads the same pose meanwhile, so the bots' thread only reads it.
            pose.HighestWater();
            foreach (ShipPose piece in pose.Pieces)
            {
                piece.HighestWater();
            }

            _tick = (int)snapshot["tick"];
            Beats++;
            int tick = _tick;
            _task = Task.Run(() => Decide(tick));
        }

        /// <summary>On the worker: every bot's frame for the tick ahead, in seat order.</summary>
        private void Decide(int tick)
        {
            for (int index = 0; index < _bots.Count; index++)
            {
                _frames[index] = _bots[index].NextFrame(tick);
                _ready[index] = true;
            }
        }

        /// <summary>Bot index's frame for a tick: the one decided ahead, once its beat is done — else, for a tick it was not decided for, decided now.</summary>
        private InputFrame? Frame(int index, int tick)
        {
            Finish();
            if (tick == _tick && _ready[index])
            {
                _ready[index] = false;
                return _frames[index];
            }

            return _bots[index].NextFrame(tick);
        }

        /// <summary>A bot's seat, its frames decided ahead with the rest of the match's bots.</summary>
        private sealed class Seat : InputSource
        {
            private readonly BotsAhead _group;
            private readonly int _index;

            public Seat(BotsAhead group, int index)
            {
                _group = group;
                _index = index;
            }

            public override InputFrame? NextFrame(int tick)
            {
                return _group.Frame(_index, tick);
            }

            public override void Observe(Dictionary<string, object> snapshot, ShipPose pose)
            {
                _group.Observe(_index, snapshot, pose);
            }
        }
    }
}
