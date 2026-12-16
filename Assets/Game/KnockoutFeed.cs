using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// Who went into the sea, top right under the dials: a line for each seat going out, and
    /// beside them the bonuses — one coming aboard, one taken —, each in its kind's colour
    /// (FeedText says what each line says). The newest at the bottom, at most MaxLines, each
    /// fading out once it has stood LineSeconds. Read from every stepped tick's events
    /// (MatchLoop.Stepped), so a hitch never eats one and none is posted twice; a new match
    /// clears it. The Godot game's KnockoutFeed.
    /// </summary>
    public sealed class KnockoutFeed
    {
        /// <summary>The most lines standing at once: a newer one pushes the oldest off.</summary>
        public const int MaxLines = 4;

        /// <summary>How long a line stands before it is gone, and the last part of it it fades over, in seconds.</summary>
        public const float LineSeconds = 5f;
        public const float FadeSeconds = 1f;

        /// <summary>How far toward white a bonus's line is written from its kind's mark.</summary>
        public const float InkLighter = 0.3f;

        /// <summary>How near its surface, in metres, the feet of a seat out are for it to have gone out standing there.</summary>
        public const double Stood = 0.02;

        private readonly VisualElement _box;
        private readonly List<(Label Line, float Age)> _lines = new List<(Label Line, float Age)>();
        private readonly Dictionary<ShipLayout, RoomIndex> _indexes = new Dictionary<ShipLayout, RoomIndex>();
        private MatchSim? _sim;
        private int _ownSeat = -1;
        private readonly List<string> _names = new List<string>();

        public KnockoutFeed(VisualElement box)
        {
            _box = box;
        }

        /// <summary>A new match: the own seat is said as "You"; -1 for a watcher, every seat named as the results do.</summary>
        public void Setup(MatchSim sim, int ownSeat)
        {
            List<string> names = new List<string>();
            for (int seat = 0; seat < sim.Config.Seats; seat++)
            {
                names.Add(ResultsText.SeatName(seat, ownSeat < 0));
            }

            Setup(names, ownSeat, sim);
        }

        /// <summary>A new match of named seats, the own one said as "You"; without its sim, no bonus is posted and no seat is out aboard.</summary>
        public void Setup(IReadOnlyList<string> names, int ownSeat, MatchSim? sim)
        {
            _sim = sim;
            _ownSeat = ownSeat;
            _names.Clear();
            _names.AddRange(names);
            _set = true;
            Clear();
        }

        private bool _set;

        /// <summary>
        /// Posts a line for each seat going out in a tick's events, each bonus come or dropped,
        /// and each bonus taken or knocked loose that the own seat is in, so two bots passing one
        /// bonus back and forth never fill the feed (the Rust game's ADR 0113); and each slide
        /// tackle, brace kick and undertow's pull the own seat is in, inked in the colour of the
        /// kind that gives it, so a crowd's kicks never push its seats going out off the feed
        /// (the Rust game's ADR 0112).
        /// </summary>
        public void Add(Dictionary<string, object> snapshot, List<SimEvent> events)
        {
            if (!_set)
            {
                return;
            }

            MatchConfig? config = _sim?.Config;
            foreach (SimEvent sim in events)
            {
                switch (sim.Kind)
                {
                    case SimEvent.EventKind.SeatOut:
                        bool aboard = OutAboard(snapshot, sim.Seat);
                        Post(FeedText.Out(_names, sim.Seat, sim.Credit, _ownSeat, sim.Cause, aboard));
                        break;
                    case SimEvent.EventKind.BonusCame when config?.BonusRules != null:
                        BonusKind came = config.BonusRules.Kinds[sim.Bonus];
                        ShipLayout layout = config.Ship;
                        if (sim.Spot < 0 || sim.Spot >= layout.BonusSpots.Count)
                        {
                            InColour(Post(FeedText.CameLoose(came)), came);
                            break;
                        }

                        int room = layout.BonusSpots[sim.Spot].Room;
                        InColour(Post(FeedText.Came(came, room >= 0 && room < layout.Rooms.Count ? layout.Rooms[room].Name : string.Empty)), came);
                        break;
                    case SimEvent.EventKind.BonusTaken when config?.BonusRules != null && _ownSeat >= 0 && sim.Seat == _ownSeat:
                        BonusKind taken = config.BonusRules.Kinds[sim.Bonus];
                        InColour(Post(FeedText.Taken(_names, sim.Seat, _ownSeat, taken)), taken);
                        break;
                    case SimEvent.EventKind.BonusKnockedLoose when config?.BonusRules != null && _ownSeat >= 0 && (sim.Seat == _ownSeat || sim.Credit == _ownSeat):
                        BonusKind knocked = config.BonusRules.Kinds[sim.Bonus];
                        InColour(Post(FeedText.KnockedLoose(_names, sim.Seat, sim.Credit, _ownSeat, knocked)), knocked);
                        break;
                    case SimEvent.EventKind.BonusDropped when config?.BonusRules != null:
                        BonusKind dropped = config.BonusRules.Kinds[sim.Bonus];
                        InColour(Post(FeedText.Dropped(_names, sim.Seat, _ownSeat, dropped)), dropped);
                        break;
                    case SimEvent.EventKind.Tackled when _ownSeat >= 0 && (sim.Seat == _ownSeat || sim.Target == _ownSeat):
                        Powered(Post(FeedText.Tackled(_names, sim.Seat, sim.Target, _ownSeat)), config, kind => kind.GivesTackle());
                        break;
                    case SimEvent.EventKind.Kicked when _ownSeat >= 0 && (sim.Seat == _ownSeat || sim.Target == _ownSeat):
                        Powered(Post(FeedText.Kicked(_names, sim.Seat, sim.Target, _ownSeat)), config, kind => kind.GivesKick());
                        break;
                    case SimEvent.EventKind.PulledIn when _ownSeat >= 0 && (sim.Seat == _ownSeat || sim.Target == _ownSeat):
                        Powered(Post(FeedText.PulledIn(_names, sim.Seat, sim.Target, _ownSeat)), config, kind => kind.GivesUndertow());
                        break;
                }
            }
        }

        /// <summary>Ages every line by a frame, fading each over its last second and dropping it once it has stood its time.</summary>
        public void Tick(float seconds)
        {
            for (int index = _lines.Count - 1; index >= 0; index--)
            {
                (Label line, float age) = _lines[index];
                age += seconds;
                if (age >= LineSeconds)
                {
                    line.RemoveFromHierarchy();
                    _lines.RemoveAt(index);
                    continue;
                }

                _lines[index] = (line, age);
                line.style.opacity = Mathf.Clamp01((LineSeconds - age) / FadeSeconds);
            }
        }

        /// <summary>Every line taken down.</summary>
        public void Clear()
        {
            foreach ((Label line, float _) in _lines)
            {
                line.RemoveFromHierarchy();
            }

            _lines.Clear();
        }

        /// <summary>The colour a line about a bonus kind is written in: its mark, lightened.</summary>
        public static Color Ink(BonusKind kind)
        {
            Color mark = new Color((float)kind.Mark.X, (float)kind.Mark.Y, (float)kind.Mark.Z, 1f);
            return Color.Lerp(mark, Color.white, InkLighter);
        }

        private Label Post(string text)
        {
            Label line = new Label(text) { pickingMode = PickingMode.Ignore };
            line.AddToClassList("feed-line");
            _box.Add(line);
            _lines.Add((line, 0f));
            while (_lines.Count > MaxLines)
            {
                _lines[0].Line.RemoveFromHierarchy();
                _lines.RemoveAt(0);
            }

            return line;
        }

        private static void InColour(Label line, BonusKind kind)
        {
            line.style.color = Ink(kind);
        }

        /// <summary>A power's line inked in the colour of the first kind that gives it; as any line without its sim's kinds.</summary>
        private static void Powered(Label line, MatchConfig? config, Predicate<BonusKind> gives)
        {
            BonusKind? giver = config?.BonusRules?.Kinds.Find(gives);
            if (giver != null)
            {
                InColour(line, giver);
            }
        }

        /// <summary>
        /// Whether a seat out of the match lies inside one of her rooms or stands on one of her
        /// decks the water came up to: the cold put it out aboard, never overboard. The Godot
        /// game's SeatRoom.out_aboard.
        /// </summary>
        private bool OutAboard(Dictionary<string, object> snapshot, int seat)
        {
            if (_sim == null || !snapshot.ContainsKey("seats"))
            {
                return false;
            }

            MatchSim sim = _sim;
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            if (seat < 0 || seat >= seats.Count || !(bool)seats[seat]["out"])
            {
                return false;
            }

            Dictionary<string, object> mine = seats[seat];
            Vec3 feet = (Vec3)mine["pos"];
            if (sim.Surfaces.Under(feet, Stood) != Surfaces.None)
            {
                return true;
            }

            ShipLayout layout = sim.Config.Ship;
            if (!_indexes.TryGetValue(layout, out RoomIndex? index))
            {
                index = new RoomIndex(layout);
                _indexes[layout] = index;
            }

            double step = sim.Config.Rules.StepHeight;
            if (index.RoomAt(feet, step) != -1)
            {
                return true;
            }

            ShipPose pose = sim.Schedule.PoseAt((int)snapshot["tick"]).OfPiece((int)mine["piece"]);
            return pose.CellAt(feet) != CellMap.None && index.RoomAround(feet, step) != -1;
        }
    }
}
