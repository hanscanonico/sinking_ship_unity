using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A match's sinking timeline on its way from the server to a room's players (D11,
    /// §5b.4): the server baked it, and a client never does. Its header goes out first, with
    /// the match's first beat; then its pages in order — each one by the time the match comes
    /// within TimelineLead of the first tick that reads a state of it, and beyond that as many
    /// more a beat as fit in TimelineBytesPerBeat (ServerRules). So the first minutes are
    /// there before the countdown ends, every page comes well ahead of the tick that needs
    /// it, and a long timeline never floods a connection.
    /// </summary>
    public sealed class TimelineStream
    {
        private readonly List<byte[]> _sections;

        /// <summary>
        /// Per section, the tick by which a client must hold it: the header's at once; a page's
        /// the tick the match reads between the page before and it.
        /// </summary>
        private readonly List<int> _needed = new List<int>();
        private readonly int _lead;
        private readonly int _budget;
        private int _next;

        /// <summary>The stream of a schedule's timeline, as the rules pace it.</summary>
        public TimelineStream(SinkSchedule schedule, ServerRules rules)
        {
            SinkTimeline timeline = schedule.Timeline()!;
            _sections = timeline.Sections();
            _lead = Ticks.FromSeconds(rules.TimelineLead);
            _budget = rules.TimelineBytesPerBeat;
            _needed.Add(-_lead);
            for (int page = 1; page < _sections.Count; page++)
            {
                int state = SimMath.Max(((page - 1) * SinkTimeline.PageStates) - 1, 0);
                _needed.Add(schedule.PhysicsTick(timeline.Times[state]));
            }
        }

        /// <summary>
        /// The sections to send on a tick, in order: every one due by then, and more as long as
        /// the beat's bytes stay within its budget.
        /// </summary>
        public List<int> Due(int tick)
        {
            List<int> sending = new List<int>();
            long spent = 0;
            while (_next < _sections.Count)
            {
                int bytes = _sections[_next].Length;
                if (_needed[_next] - _lead > tick && spent + bytes > _budget)
                {
                    break;
                }

                sending.Add(_next);
                spent += bytes;
                _next += 1;
            }

            return sending;
        }

        /// <summary>The bytes of a section, 0 the header.</summary>
        public byte[] Section(int index)
        {
            return _sections[index];
        }

        /// <summary>The tick by which a client must hold a section.</summary>
        public int NeededBy(int index)
        {
            return _needed[index];
        }

        public bool IsDone()
        {
            return _next == _sections.Count;
        }

        public int Size()
        {
            return _sections.Count;
        }
    }
}
