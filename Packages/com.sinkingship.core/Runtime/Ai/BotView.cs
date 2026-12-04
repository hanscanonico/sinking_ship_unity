using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// What a bot perceives (D10): the snapshot from reaction_ticks ago, cut down to the
    /// bodies it could have perceived from where it stood then — those its eyes see, with
    /// no wall, deck or hull between (Surfaces.LineOfSight, the HUD's own question), and
    /// those within its hearing through anything, as a person hears footsteps; in the dark —
    /// either of them in a cell nothing lights, as the pose has it (SH31) — no farther than
    /// dark_sight_m — plus where it last perceived each of the others, for as long as it
    /// remembers; and the ship's
    /// current pose, the water with it. What a player sees on screen, never the
    /// schedule's future (Q16, R16). The cargo and the railings' hits left (SH10) come
    /// through as the delayed snapshot has them: for the MVP every crate is seen, walls or
    /// not, and only bodies are looked for, heard and remembered. So do the bonuses aboard
    /// (#307): the feed has told every player each one's kind and room. A bot thinks in the frame
    /// of the faces the match stood on then (Faces, SH32): the snapshot it reads has its
    /// bodies' points there, and the pose reads in it — "down" is the pose's. Once she has
    /// broken (SH33) it thinks on the piece of her it stood on then: its pose, its frame,
    /// its floors (BotFloors.Footing), every body it perceives carried into that piece's
    /// space as it stands now (Pieces.SeenFrom).
    /// </summary>
    public sealed class BotView
    {
        /// <summary>Marks a seat's entry that is a memory: where it was last perceived, not where it is.</summary>
        public const string Remembered = "remembered";

        private readonly int _seat;
        private readonly int _delay;
        private readonly double _eye;
        private readonly double _hearing;
        private readonly double _darkSight;
        private readonly int _memoryTicks;

        /// <summary>
        /// A body out of earshot is looked at once this many ticks — a think's worth — and
        /// between looks is where the last one saw it.
        /// </summary>
        private readonly int _lookEvery;
        private readonly BotFloors _floors;
        private readonly List<Dictionary<string, object>> _snapshots = new List<Dictionary<string, object>>();
        private ShipPose _pose = null!;

        /// <summary>The delayed snapshot as perceived, and the tick it is of.</summary>
        private Dictionary<string, object> _perceived = null!;
        private int _perceivedTick = -1;

        /// <summary>The perceived snapshot's entries by seat, built with it.</summary>
        private readonly Dictionary<int, Dictionary<string, object>> _perceivedBySeat =
            new Dictionary<int, Dictionary<string, object>>();

        /// <summary>
        /// A snapshot the bot does not perceive whole as it perceives it (Perceive): a copy of it
        /// with only the seats it perceives and remembers, made into this dictionary and this
        /// list snapshot after snapshot — nothing it is handed to keeps it past the tick it is of.
        /// </summary>
        private readonly Dictionary<string, object> _part = new Dictionary<string, object>();
        private readonly List<Dictionary<string, object>> _partSeats = new List<Dictionary<string, object>>();

        /// <summary>
        /// The piece the bot stood on in the delayed snapshot and that piece's frame, worked
        /// out from its own entry there once per push, when first asked for.
        /// </summary>
        private int _ownPiece = 0;
        private int _ownFrame = 0;
        private bool _ownStale = true;

        /// <summary>Per seat: the tick of the snapshot the next look at it is due on.</summary>
        private readonly Dictionary<int, int> _lookDue = new Dictionary<int, int>();

        /// <summary>
        /// Per seat: its entry when last perceived — marked Remembered once it no longer is —
        /// and the tick it was.
        /// </summary>
        private readonly Dictionary<int, Dictionary<string, object>> _memory =
            new Dictionary<int, Dictionary<string, object>>();
        private readonly Dictionary<int, int> _memoryTick = new Dictionary<int, int>();

        public BotView(int seat, BotProfile profile, BotFloors floors)
        {
            _seat = seat;
            _delay = profile.ReactionTicks;
            _eye = profile.EyeHeightM;
            _hearing = profile.HearingM;
            _darkSight = profile.DarkSightM;
            _memoryTicks = Ticks.FromSeconds(profile.MemorySeconds);
            _lookEvery = profile.ThinkPeriod;
            _floors = floors;
            floors.ReadsBack(_delay);
        }

        public void Push(Dictionary<string, object> latest, ShipPose poseAtLatest)
        {
            _snapshots.Add(latest);
            if (_snapshots.Count > _delay + 1)
            {
                _snapshots.RemoveAt(0);
            }

            _pose = poseAtLatest;
            _ownStale = true;
        }

        public bool IsEmpty()
        {
            return _snapshots.Count == 0;
        }

        /// <summary>
        /// The delayed snapshot — the oldest one held while the ring is still filling — with
        /// only the seats the bot perceives in it, and the ones it remembers, their points in
        /// the space of its piece and its frame (Pieces.SeenFrom, Faces.FramedSnapshot).
        /// </summary>
        public Dictionary<string, object> Snapshot()
        {
            Dictionary<string, object> delayed = _snapshots[0];
            if ((int)delayed["tick"] != _perceivedTick)
            {
                Dictionary<string, object> seen = _floors.SeenFrom(delayed, Piece(), _pose);
                _perceived = Faces.FramedSnapshot(Perceive(seen), Frame());
                _perceivedTick = (int)delayed["tick"];
                _perceivedBySeat.Clear();
                foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)_perceived["seats"])
                {
                    int seat = (int)entry["seat"];
                    if (!_perceivedBySeat.ContainsKey(seat))
                    {
                        _perceivedBySeat[seat] = entry;
                    }
                }
            }

            return _perceived;
        }

        /// <summary>The entry of a seat in Snapshot(), or none.</summary>
        public Dictionary<string, object>? Entry(int wanted)
        {
            Snapshot();
            return _perceivedBySeat.TryGetValue(wanted, out Dictionary<string, object>? entry) ? entry : null;
        }

        /// <summary>The pose now, its piece's, read in the frame of the delayed snapshot.</summary>
        public ShipPose Pose()
        {
            return _floors.Framed(_pose, Up());
        }

        /// <summary>
        /// What the bot stood on in the delayed snapshot: its piece and that piece's frame
        /// (BotFloors.Footing) — on a ship that never breaks, the frame (Faces.Up).
        /// </summary>
        public int Up()
        {
            return BotFloors.Footing(Piece(), Frame());
        }

        /// <summary>
        /// How many seats are still in the match in the delayed snapshot: the HUD's "Seats
        /// left", which every player reads on screen, not a sighting.
        /// </summary>
        public int SeatsLeft()
        {
            int left = 0;
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)_snapshots[0]["seats"])
            {
                if (!(bool)entry["out"])
                {
                    left += 1;
                }
            }

            return left;
        }

        /// <summary>The piece of her the bot stood on in the delayed snapshot.</summary>
        private int Piece()
        {
            SettleOwn();
            return _ownPiece;
        }

        /// <summary>The frame it stood in there.</summary>
        private int Frame()
        {
            SettleOwn();
            return _ownFrame;
        }

        private void SettleOwn()
        {
            if (!_ownStale)
            {
                return;
            }

            Dictionary<string, object> delayed = _snapshots[0];
            Dictionary<string, object>? me = Me(delayed);
            _ownPiece = me != null ? (int)me["piece"] : 0;
            _ownFrame = ((List<int>)delayed["up"])[_ownPiece];
            _ownStale = false;
        }

        /// <summary>The bot's own entry in a snapshot, or none.</summary>
        private Dictionary<string, object>? Me(Dictionary<string, object> snapshotOf)
        {
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)snapshotOf["seats"])
            {
                if ((int)entry["seat"] == _seat)
                {
                    return entry;
                }
            }

            return null;
        }

        private Dictionary<string, object> Perceive(Dictionary<string, object> delayed)
        {
            Dictionary<string, object>? me = Me(delayed);
            if (me == null)
            {
                return delayed;
            }

            int tick = (int)delayed["tick"];
            List<Dictionary<string, object>> seats = _partSeats;
            seats.Clear();
            bool whole = true;
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)delayed["seats"])
            {
                int seat = (int)entry["seat"];
                if (seat == _seat || (bool)entry["out"] || Hears(me, entry) || Sees(me, entry, tick))
                {
                    seats.Add(entry);
                    _memory[seat] = entry;
                    _memoryTick[seat] = tick;
                    continue;
                }

                whole = false;
                if (_memory.ContainsKey(seat) && tick - _memoryTick[seat] <= _memoryTicks)
                {
                    Dictionary<string, object> last = _memory[seat];
                    if (!last.ContainsKey(Remembered))
                    {
                        last = new Dictionary<string, object>(last);
                        last[Remembered] = true;
                        _memory[seat] = last;
                    }

                    seats.Add(last);
                }
            }

            if (whole)
            {
                return delayed;
            }

            // A copy of the snapshot, key for key in its order, its seats those perceived.
            Dictionary<string, object> perceived = _part;
            perceived.Clear();
            foreach (KeyValuePair<string, object> field in delayed)
            {
                perceived.Add(field.Key, field.Value);
            }

            perceived["seats"] = seats;
            return perceived;
        }

        /// <summary>Whether an entry is within the bot's hearing of its own: through anything.</summary>
        private bool Hears(Dictionary<string, object> me, Dictionary<string, object> entry)
        {
            Vec3 myPos = (Vec3)me["pos"];
            return myPos.DistanceTo((Vec3)entry["pos"]) <= _hearing;
        }

        /// <summary>
        /// Whether the bot looks at an entry in the snapshot of a tick and nothing stands
        /// between their eyes — a crawler's lower, while her decks are floors — nor, in the
        /// dark, more than dark_sight_m.
        /// </summary>
        private bool Sees(Dictionary<string, object> me, Dictionary<string, object> entry, int tick)
        {
            int seat = (int)entry["seat"];
            if (_lookDue.TryGetValue(seat, out int due) && tick < due)
            {
                return false;
            }

            // Spread over the period, so that every bot does not look at every body at once.
            int offset = (seat + _seat) % _lookEvery;
            _lookDue[seat] = tick + _lookEvery - SimMath.PosMod(tick - offset, _lookEvery);
            int piece = Piece();
            int frame = Frame();
            Vec3 eye = Faces.Axis(frame) * _eye;
            Vec3 myPos = (Vec3)me["pos"];
            Vec3 theirPos = (Vec3)entry["pos"];
            Vec3 mine = myPos + eye;
            Vec3 theirs = theirPos + eye;
            if (frame == (int)Faces.Up.Deck)
            {
                mine = myPos + (eye * _floors.HeightShare(myPos, piece));
                theirs = theirPos + (eye * _floors.HeightShare(theirPos, piece));
            }

            ShipPose own = _pose.OfPiece(piece);
            bool dark = own.LitAt(mine) == (int)ShipPower.Power.Dark || own.LitAt(theirs) == (int)ShipPower.Power.Dark;
            if (dark && myPos.DistanceTo(theirPos) > _darkSight)
            {
                return false;
            }

            return _floors.Surfaces(piece).LineOfSight(mine, theirs, own);
        }
    }
}
