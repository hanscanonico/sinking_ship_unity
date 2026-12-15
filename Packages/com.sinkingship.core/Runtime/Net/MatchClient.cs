using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A player's end of the match (D11). A beat comes in two halves around the host's:
    /// Sample() reads this seat's frames and sends them, Step() takes in what the host sent
    /// and brings the prediction and the view on.
    ///
    /// It runs ahead of the host: its seat's frame for a tick is sent before the host steps
    /// that tick, the lead kept inside LeadBuffer…LeadBuffer + LeadSlack by what each
    /// snapshot says of the last frame heard — by sampling extra ticks when frames come
    /// late, holding when they come too early. It predicts by resetting its sim to the
    /// newest snapshot and re-running MatchSim.Step over its own frames since, every other
    /// seat repeating its last input; bots are never run here (D10). It draws its own seat
    /// from that prediction and every other one InterpDelay behind the newest snapshot,
    /// interpolated — and whatever a snapshot leaves out, as it last had it.
    ///
    /// Over an instant wire — a host in the same process, nothing in between — the lead and
    /// the delay are none: the frame sampled is the one the host steps in the same beat, and
    /// the view is the host's snapshot of that beat, nothing re-run.
    ///
    /// A reset is skipped when it cannot change anything (R7): the newest snapshot has this
    /// seat, the crates, the railings and the bonuses aboard as the prediction had them for
    /// that tick, within a quantum, nothing else could have touched the seat since
    /// (ContactWatch), and the prediction was reset less than TrustLimit ago — then only the
    /// new ticks are stepped.
    ///
    /// What it exposes is a snapshot (D5): View(), the match as this player sees it. The
    /// verdict is the host's alone: the view ends when the host's last snapshot is reached.
    /// The tick's events come from the host, as the view reaches their tick.
    /// </summary>
    public sealed class MatchClient
    {
        /// <summary>
        /// How the last Step() met the newest snapshot: none had come, the prediction agreed
        /// with it and stood, or it was reset to it and re-run.
        /// </summary>
        public enum Reconciled
        {
            NothingNew,
            Trusted,
            Rewound,
        }

        public readonly MatchConfig Config;

        /// <summary>
        /// The prediction: the newest snapshot re-run over this seat's frames since — the
        /// newest snapshot itself, when only watching. The scene may ask it what the data and
        /// the ship are, never what a seat is doing.
        /// </summary>
        public readonly MatchSim Sim;

        /// <summary>The seat this client plays, or -1 to only watch.</summary>
        public readonly int Seat;

        /// <summary>
        /// How far the last reset moved this seat's predicted body — what the scene draws away
        /// over CorrectionTime (D12).
        /// </summary>
        public Vec3 Correction = Vec3.Zero;
        public Reconciled HowReconciled = Reconciled.NothingNew;

        /// <summary>The ticks the last Step() re-ran after a reset (R7).</summary>
        public int ResimTicks;

        private readonly NetRules _rules;
        private readonly Transport _wire;
        private readonly int _host;
        private readonly WireCodec _codec;
        private readonly ContactWatch _watch;
        private readonly InputSource? _source;
        private readonly SnapshotHistory _history;

        /// <summary>The lead band and the interpolation delay, in ticks: NetRules', or none over an instant wire.</summary>
        private readonly int _leadTicks;
        private readonly int _slackTicks;
        private readonly int _interpTicks;

        /// <summary>The next tick a frame is sampled for: the prediction is stepped up to it.</summary>
        private int _sampled;

        /// <summary>This seat's frames by tick, from the oldest a reset or a packet needs.</summary>
        private readonly Dictionary<int, InputFrame> _frames = new Dictionary<int, InputFrame>();
        private InputFrame? _lastFrame;

        /// <summary>One tick of the prediction as noted: this seat's record, the crates', the railings' and the bonuses aboard.</summary>
        private sealed class Noted
        {
            public readonly Dictionary<string, object> Seat;
            public readonly List<Dictionary<string, object>> Props;
            public readonly double[] RailingHp;
            public readonly List<Dictionary<string, object>> Bonuses;

            public Noted(
                Dictionary<string, object> seat,
                List<Dictionary<string, object>> props,
                double[] railingHp,
                List<Dictionary<string, object>> bonuses)
            {
                Seat = seat;
                Props = props;
                RailingHp = railingHp;
                Bonuses = bonuses;
            }
        }

        /// <summary>
        /// The prediction by tick, from the newest snapshot's on: what a trusted prediction
        /// could get wrong unseen; the other seats are ContactWatch's. The rest cannot part:
        /// the rng is spent at the start alone, the phase moves on with the tick or ends (and
        /// the prediction with it), and the sinking — collapses and scheduled breaks — is the
        /// tick's (D7).
        /// </summary>
        private readonly Dictionary<int, Noted> _predicted = new Dictionary<int, Noted>();

        /// <summary>The tick of the snapshot the prediction was last reset to.</summary>
        private int _resetFrom;
        private int _ack = -1;

        /// <summary>Ticks to sample beyond this beat's one (positive), or beats to hold (negative).</summary>
        private int _shift;

        /// <summary>The first tick sent at the lead the last shift set: a report of an older frame predates the shift.</summary>
        private int _settleFrom;

        /// <summary>The tick the other seats are drawn at.</summary>
        private int _viewTick;

        /// <summary>The highest tick the events of are known; those of later ticks wait for a snapshot.</summary>
        private int _eventsThrough = -1;
        private readonly List<Dictionary<string, object>> _pending = new List<Dictionary<string, object>>();
        private Dictionary<string, object> _view;

        /// <summary>
        /// A client of a config, whose host is a peer on a wire, playing a seat with the frames
        /// a source makes — or only watching when that seat is -1. It starts from the match's
        /// first tick, which the config alone decides — or from a snapshot a tool jumped the
        /// match to (MatchJump), as its host does. It speaks a codec — a codec for its
        /// MatchHash, a tool's own — or, with none, the match's.
        /// </summary>
        public MatchClient(
            MatchConfig matchConfig,
            NetRules netRules,
            Transport wire,
            int hostPeer,
            int ownSeat,
            InputSource? source,
            Dictionary<string, object>? from = null,
            WireCodec? codec = null)
        {
            Config = matchConfig;
            _rules = netRules;
            _wire = wire;
            _host = hostPeer;
            Seat = ownSeat;
            _source = source;
            _codec = codec ?? new WireCodec(WireCodec.MatchHash(Config, netRules));
            bool instant = wire.Instant();
            _leadTicks = instant ? 0 : _rules.LeadTicks();
            _slackTicks = instant ? 0 : _rules.SlackTicks();
            _interpTicks = instant ? 0 : _rules.InterpTicks();
            Sim = from == null || from.Count == 0 ? MatchSim.Create(Config) : MatchSim.FromSnapshot(from, Config);
            _watch = new ContactWatch(Config, Sim.Schedule);
            _sampled = Sim.State.Tick;
            _resetFrom = _sampled;
            NotePrediction();
            _history = new SnapshotHistory(Sim.Snapshot());
            _viewTick = _sampled - _interpTicks;
            _view = Compose(new List<Dictionary<string, object>>());
        }

        /// <summary>The match as this player sees it now: a snapshot, its tick the prediction's.</summary>
        public Dictionary<string, object> View()
        {
            return _view;
        }

        /// <summary>Whether the view has reached the host's verdict.</summary>
        public bool IsOver()
        {
            return (int)_view["phase"] == (int)MatchState.MatchPhase.Ended;
        }

        /// <summary>The newest tick the host has stepped to that this client knows of.</summary>
        public int HostTick()
        {
            return (int)_history.Newest()["tick"];
        }

        /// <summary>The first half of a beat: this seat's frames for the ticks the lead runs to, sent to the host.</summary>
        public void Sample()
        {
            Dictionary<string, object> newest = _history.Newest();
            if (Seat < 0 || (int)newest["phase"] == (int)MatchState.MatchPhase.Ended)
            {
                return;
            }

            int ticks = 1;
            if (_shift > 0)
            {
                ticks += _shift;
                _shift = 0;
            }
            else if (_shift < 0)
            {
                ticks = 0;
                _shift += 1;
            }

            int cap = (int)newest["tick"] + _rules.PredictionCapTicks();
            bool made = false;
            for (int beat = 0; beat < ticks; beat++)
            {
                if (_sampled >= cap)
                {
                    break;
                }

                InputFrame? sampled = _source?.NextFrame(_sampled);
                InputFrame frame = sampled ?? Repeat(_sampled);
                _frames[_sampled] = frame;
                _lastFrame = frame;
                _sampled += 1;
                made = true;
            }

            if (made)
            {
                Send();
            }
        }

        /// <summary>
        /// The second half of a beat: what the host sent taken in, the prediction brought up to
        /// the ticks sampled, the view a tick on. Returns the events the view reached.
        /// </summary>
        public List<SimEvent> Step()
        {
            Correction = Vec3.Zero;
            ResimTicks = 0;
            HowReconciled = Reconciled.NothingNew;
            bool newer = Receive();
            if (newer)
            {
                Reconcile(_history.Newest());
            }

            while (Seat >= 0 && Sim.State.Tick < _sampled && !Sim.IsOver())
            {
                StepPrediction(Sim.State.Tick);
            }

            _viewTick += 1;
            if (newer)
            {
                int behind = HostTick() - _interpTicks - _viewTick;
                if (SimMath.Abs(behind) > _interpTicks)
                {
                    _viewTick += behind;
                }
                else if (SimMath.Abs(behind) >= 2)
                {
                    _viewTick += SimMath.Sign(behind);
                }
            }

            List<SimEvent> events = new List<SimEvent>();
            List<Dictionary<string, object>> reached = new List<Dictionary<string, object>>();
            while (_pending.Count > 0 && (int)_pending[0]["tick"] < _viewTick)
            {
                Dictionary<string, object> entry = _pending[0];
                _pending.RemoveAt(0);
                reached.Add(entry);
                events.Add(SimEvent.FromDict(entry));
            }

            _view = Compose(reached);
            _source?.Observe(_view, Sim.Schedule.PoseAt((int)_view["tick"]));
            return events;
        }

        /// <summary>Takes in every snapshot that came; true when one is newer than any before.</summary>
        private bool Receive()
        {
            bool newer = false;
            foreach (Transport.Packet packet in _wire.Receive())
            {
                if (packet.Peer != _host)
                {
                    continue;
                }

                SnapshotPacket? got = _codec.DecodeSnapshot(packet.Bytes);
                if (got == null || !_history.Add(got.Snapshot))
                {
                    continue;
                }

                newer = true;
                int tick = (int)got.Snapshot["tick"];
                foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)got.Snapshot["events"])
                {
                    if ((int)entry["tick"] > _eventsThrough)
                    {
                        _pending.Add(entry);
                    }
                }

                _eventsThrough = SimMath.Max(_eventsThrough, tick - 1);
                _ack = SimMath.Max(_ack, got.Ack);
                if (got.Heard >= _settleFrom)
                {
                    KeepLead(got.Early);
                }
            }

            return newer;
        }

        /// <summary>
        /// Shifts the sampling so a frame arrives in the middle of the lead band, when the one
        /// just heard of arrived early ticks ahead of need outside it.
        /// </summary>
        private void KeepLead(int early)
        {
            int most = _leadTicks + _slackTicks;
            if (early >= _leadTicks && early <= most)
            {
                return;
            }

            _shift = ((_leadTicks + most) >> 1) - early;
            _settleFrom = _sampled + SimMath.Max(_shift, 0);
        }

        /// <summary>
        /// Meets the newest snapshot: trusts the prediction where nothing can have changed it,
        /// else resets to the snapshot and re-runs the prediction to where it was — this seat's
        /// frames from the snapshot's tick on, which the host had not yet stepped when it sent
        /// it. Frames before it are in it, applied or repeated by the host.
        /// </summary>
        private void Reconcile(Dictionary<string, object> newest)
        {
            int from = (int)newest["tick"];
            int reached = Sim.State.Tick;
            if (Trusted(newest))
            {
                HowReconciled = Reconciled.Trusted;
            }
            else
            {
                HowReconciled = Reconciled.Rewound;
                Vec3 was = OwnPos();
                Sim.Restore(newest);
                _resetFrom = from;
                _predicted.Clear();
                NotePrediction((List<Dictionary<string, object>>)newest["props"]);
                for (int tick = from; tick < reached; tick++)
                {
                    if (Sim.IsOver())
                    {
                        break;
                    }

                    StepPrediction(tick);
                }

                ResimTicks = SimMath.Max(reached - from, 0);

                // Behind a snapshot the frames sampled had not reached — after a stall — the
                // seat leaps to it, and is drawn there smoothly too.
                if (reached >= from || _sampled < from)
                {
                    Correction = OwnPos() - was;
                }
            }

            List<int> stale = new List<int>();
            foreach (int tick in _predicted.Keys)
            {
                if (tick < from)
                {
                    stale.Add(tick);
                }
            }

            foreach (int tick in stale)
            {
                _predicted.Remove(tick);
            }

            int oldest = SimMath.Min(from, SimMath.Max(_ack + 1, _sampled - _rules.InputRedundancy));
            stale.Clear();
            foreach (int tick in _frames.Keys)
            {
                if (tick < oldest)
                {
                    stale.Add(tick);
                }
            }

            foreach (int tick in stale)
            {
                _frames.Remove(tick);
            }
        }

        /// <summary>
        /// Whether the prediction can stand against the newest snapshot as it is: it ran past
        /// the snapshot's tick and has not ended — an end may be its phantoms' — it was last
        /// reset less than TrustLimit before, it had at that tick what the snapshot has, and
        /// nothing in the snapshot — nor in the prediction itself, whose other seats only
        /// repeat their last inputs — can have come near this seat over the ticks since.
        /// </summary>
        private bool Trusted(Dictionary<string, object> newest)
        {
            int from = (int)newest["tick"];
            int reached = Sim.State.Tick;
            if (Seat < 0 || reached <= from || (int)newest["phase"] == (int)MatchState.MatchPhase.Ended)
            {
                return false;
            }

            if (Sim.IsOver() || from - _resetFrom >= _rules.TrustTicks())
            {
                return false;
            }

            if (!_predicted.TryGetValue(from, out Noted? then) || !Agrees(newest, then))
            {
                return false;
            }

            List<Vec3> path = new List<Vec3>();
            for (int tick = from; tick < reached + 1; tick++)
            {
                path.Add((Vec3)_predicted[tick].Seat["pos"]);
            }

            List<Vec3> here = new List<Vec3> { path[path.Count - 1] };
            return _watch.Clear(newest, Seat, path, 0) && _watch.Clear(Sim.Snapshot(), Seat, here, reached - from);
        }

        /// <summary>
        /// Whether the newest snapshot has this seat, the crates, the railings and the bonuses
        /// aboard as the prediction had them at its tick, within a quantum. A crate the
        /// prediction never moved from the entry it was reset to, which came again, is the same
        /// entry (PropState.ToDict, WireCodec): one at rest is passed over unread.
        /// </summary>
        private bool Agrees(Dictionary<string, object> newest, Noted then)
        {
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)newest["seats"];
            if (Seat >= seats.Count || !WireCodec.WithinQuantum("seats", seats[Seat], then.Seat))
            {
                return false;
            }

            if (!WireCodec.FieldWithinQuantum("snapshot", "railing_hp", newest["railing_hp"], then.RailingHp))
            {
                return false;
            }

            if (!SnapshotEntries.SameValue(newest["bonuses"], then.Bonuses))
            {
                return false;
            }

            List<Dictionary<string, object>> crates = (List<Dictionary<string, object>>)newest["props"];
            List<Dictionary<string, object>> held = then.Props;
            if (crates.Count != held.Count)
            {
                return false;
            }

            for (int index = 0; index < crates.Count; index++)
            {
                if (ReferenceEquals(crates[index], held[index]))
                {
                    continue;
                }

                if (!WireCodec.WithinQuantum("props", crates[index], held[index]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Steps the prediction over a tick with this seat's frame for it.</summary>
        private void StepPrediction(int tick)
        {
            InputFrame?[] row = new InputFrame?[Config.Seats];
            if (_frames.TryGetValue(tick, out InputFrame frame))
            {
                row[Seat] = frame;
            }

            Sim.Step(row);
            NotePrediction();
        }

        /// <summary>
        /// Notes the prediction at its tick; its crates the entries of the snapshot it was just
        /// reset to, when it was — each is what that crate's ToDict() hands out as it stands
        /// (MatchState.FromDict), so they are not asked again one by one.
        /// </summary>
        private void NotePrediction(List<Dictionary<string, object>>? restored = null)
        {
            if (Seat < 0)
            {
                return;
            }

            List<Dictionary<string, object>> crates = new List<Dictionary<string, object>>();
            if (restored != null && restored.Count > 0)
            {
                crates.AddRange(restored);
            }
            else
            {
                foreach (PropState crate in Sim.State.Props)
                {
                    crates.Add(crate.ToDict());
                }
            }

            List<Dictionary<string, object>> bonuses = new List<Dictionary<string, object>>();
            foreach (BonusState bonus in Sim.State.Bonuses)
            {
                bonuses.Add(bonus.ToDict());
            }

            _predicted[Sim.State.Tick] = new Noted(
                Sim.State.Seats[Seat].ToDict(), crates, (double[])Sim.State.RailingHp.Clone(), bonuses);
        }

        /// <summary>The packet of this seat's newest frames — the last InputRedundancy of them, none the host has applied — oldest first.</summary>
        private void Send()
        {
            int first = SimMath.Max(_ack + 1, _sampled - _rules.InputRedundancy);
            List<InputFrame> frames = new List<InputFrame>();
            int tick = _sampled - 1;
            while (tick >= first && _frames.TryGetValue(tick, out InputFrame frame))
            {
                frames.Insert(0, frame);
                tick -= 1;
            }

            if (frames.Count > 0)
            {
                _wire.Send(_host, _codec.EncodeInputs(frames, _codec.NewestTaken()));
            }
        }

        /// <summary>This seat's last frame again, for a tick; standing still before any.</summary>
        private InputFrame Repeat(int tick)
        {
            if (_lastFrame == null)
            {
                return new InputFrame(Seat, tick, Vec2i.Zero);
            }

            InputFrame last = _lastFrame.Value;
            return new InputFrame(Seat, tick, last.Move, last.Buttons, last.LookYaw);
        }

        private Vec3 OwnPos()
        {
            if (Seat < 0)
            {
                return Vec3.Zero;
            }

            return Sim.State.Seats[Seat].Pos;
        }

        /// <summary>
        /// The view: the host's match at the view tick, its events those reached — and, until
        /// the host's verdict is reached, this seat as predicted, at the prediction's tick and
        /// phase. A predicted end is not the host's, so it shows as play going on.
        /// </summary>
        private Dictionary<string, object> Compose(List<Dictionary<string, object>> reached)
        {
            Dictionary<string, object> view = _history.At(_viewTick);
            view["events"] = reached;
            if (Seat < 0 || (int)view["phase"] == (int)MatchState.MatchPhase.Ended)
            {
                return view;
            }

            view["tick"] = Sim.State.Tick;
            MatchState.MatchPhase predicted = Sim.State.Phase;
            view["phase"] = (int)(predicted == MatchState.MatchPhase.Ended ? MatchState.MatchPhase.Live : predicted);
            ((List<Dictionary<string, object>>)view["seats"])[Seat] = Sim.State.Seats[Seat].ToDict();
            return view;
        }
    }
}
