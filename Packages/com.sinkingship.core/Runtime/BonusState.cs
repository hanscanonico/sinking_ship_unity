using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// A bonus lying in the match (#307), as the match has it: which of the plan's bonuses it is
    /// (BonusPlan), its kind and where it lies until it is taken or lost to the sea (#311) — at a
    /// spot of her rooms, where it never moves; loose at a point on a piece of her, where it fell;
    /// or afloat, riding the water and drifting with it (Rust ADR 0105). Every field is in the
    /// snapshot (D5).
    /// </summary>
    public sealed class BonusState
    {
        /// <summary>What ToDict() carries, one row per key in its order (SnapshotField).</summary>
        public static readonly IReadOnlyList<SnapshotField.Row> Fields = new[]
        {
            new SnapshotField.Row("planned", SnapshotField.Kind.Int),
            new SnapshotField.Row("kind", SnapshotField.Kind.Int),
            new SnapshotField.Row("spot", SnapshotField.Kind.Int),
            new SnapshotField.Row("id", SnapshotField.Kind.Int),
            new SnapshotField.Row("piece", SnapshotField.Kind.Int),
            new SnapshotField.Row("pos", SnapshotField.Kind.Lengths),
            new SnapshotField.Row("afloat", SnapshotField.Kind.Bool),
            new SnapshotField.Row("loosed", SnapshotField.Kind.Int),
            new SnapshotField.Row("loser", SnapshotField.Kind.Int),
            new SnapshotField.Row("knocker", SnapshotField.Kind.Int),
        };

        /// <summary>Its index in the match's bonus plan; -1 for one put aboard by hand, or come loose.</summary>
        public int Planned;

        /// <summary>Its kind, by its index in the bonus rules' kinds (BonusRules.kinds).</summary>
        public int Kind;

        /// <summary>Where it lies, by its index in ShipLayout.bonus_spots; -1 for one loose at Pos.</summary>
        public int Spot;

        /// <summary>
        /// What tells it from every other bonus of the match (MatchState.BonusIds): what a bot goes
        /// for; -1 for one put aboard by hand without one.
        /// </summary>
        public int Id = -1;

        /// <summary>
        /// The piece of her it lies on, or floats by (Pieces), and where, in her space (ship-local,
        /// on her decks' frame): its foot. At a spot, the spot's point.
        /// </summary>
        public int Piece;

        public Vec3 Pos = Vec3.Zero;

        /// <summary>Riding the water rather than lying on a floor: what a swimmer reaches.</summary>
        public bool Afloat;

        /// <summary>
        /// The tick a shove's knock landed it loose, the seat it was knocked from and the shover:
        /// whose waits it keeps (Rust ADR 0113); -1 for each, for one that came any other way.
        /// </summary>
        public int Loosed = -1;

        public int Loser = -1;
        public int Knocker = -1;

        /// <summary>A bonus at a spot, on the whole ship (piece 0), with no id.</summary>
        public BonusState(int planIndex = -1, int kindIndex = 0, int spotIndex = 0)
        {
            Planned = planIndex;
            Kind = kindIndex;
            Spot = spotIndex;
        }

        /// <summary>A bonus loose at a point of a piece of her, lying there or afloat.</summary>
        public static BonusState Loose(int kind, int id, int piece, Vec3 pos, bool afloat)
        {
            BonusState made = new BonusState(-1, kind, -1);
            made.Id = id;
            made.Piece = piece;
            made.Pos = pos;
            made.Afloat = afloat;
            return made;
        }

        /// <summary>
        /// The first tick a seat may take it: knocked loose on Loosed, once the settle and that
        /// seat's own wait are over (Rust ADR 0113); any tick for one come any other way.
        /// </summary>
        public int OpenTo(int seat, LooseWaits waits)
        {
            if (Loosed < 0)
            {
                return int.MinValue;
            }

            int wait = waits.Settle;
            if (seat == Loser)
            {
                wait = SimMath.Max(wait, waits.Loser);
            }

            if (seat == Knocker)
            {
                wait = SimMath.Max(wait, waits.Knocker);
            }

            return Loosed + wait;
        }

        /// <summary>Where it lies in her space: its spot's point, or its own.</summary>
        public Vec3 Point(ShipLayout layout)
        {
            return Spot >= 0 ? layout.BonusSpots[Spot].Point : Pos;
        }

        /// <summary>
        /// Where the bonus of a snapshot's entry lies in her space (Point): for a reader of the
        /// snapshot — a view, a sound, a bot. Null for a spot she has not.
        /// </summary>
        public static Vec3? PointOf(Dictionary<string, object> entry, ShipLayout layout)
        {
            int spot = (int)entry["spot"];
            if (spot < 0)
            {
                return (Vec3)entry["pos"];
            }

            return spot < layout.BonusSpots.Count ? layout.BonusSpots[spot].Point : (Vec3?)null;
        }

        public static BonusState FromDict(Dictionary<string, object> entry)
        {
            BonusState made = new BonusState((int)entry["planned"], (int)entry["kind"], (int)entry["spot"]);
            made.Id = (int)entry["id"];
            made.Piece = (int)entry["piece"];
            made.Pos = (Vec3)entry["pos"];
            made.Afloat = (bool)entry["afloat"];
            made.Loosed = (int)entry["loosed"];
            made.Loser = (int)entry["loser"];
            made.Knocker = (int)entry["knocker"];
            return made;
        }

        public Dictionary<string, object> ToDict()
        {
            return new Dictionary<string, object>
            {
                { "planned", Planned },
                { "kind", Kind },
                { "spot", Spot },
                { "id", Id },
                { "piece", Piece },
                { "pos", Pos },
                { "afloat", Afloat },
                { "loosed", Loosed },
                { "loser", Loser },
                { "knocker", Knocker },
            };
        }
    }
}
