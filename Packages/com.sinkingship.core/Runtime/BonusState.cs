using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// A bonus aboard (#307), as the match has it: which of the plan's bonuses it is
    /// (BonusPlan), its kind and the spot it lies at. It never moves: it lies at its spot
    /// until it is taken, or lost to the sea (#311). Every field is in the snapshot (D5).
    /// </summary>
    public sealed class BonusState
    {
        /// <summary>What ToDict() carries, one row per key in its order (SnapshotField).</summary>
        public static readonly IReadOnlyList<SnapshotField.Row> Fields = new[]
        {
            new SnapshotField.Row("planned", SnapshotField.Kind.Int),
            new SnapshotField.Row("kind", SnapshotField.Kind.Int),
            new SnapshotField.Row("spot", SnapshotField.Kind.Int),
        };

        /// <summary>Its index in the match's bonus plan; -1 for one put aboard by hand.</summary>
        public int Planned;

        /// <summary>Its kind, by its index in the bonus rules' kinds (BonusRules.kinds).</summary>
        public int Kind;

        /// <summary>Where it lies, by its index in ShipLayout.bonus_spots.</summary>
        public int Spot;

        public BonusState(int planIndex = -1, int kindIndex = 0, int spotIndex = 0)
        {
            Planned = planIndex;
            Kind = kindIndex;
            Spot = spotIndex;
        }

        public static BonusState FromDict(Dictionary<string, object> entry)
        {
            return new BonusState((int)entry["planned"], (int)entry["kind"], (int)entry["spot"]);
        }

        public Dictionary<string, object> ToDict()
        {
            return new Dictionary<string, object> { { "planned", Planned }, { "kind", Kind }, { "spot", Spot } };
        }
    }
}
