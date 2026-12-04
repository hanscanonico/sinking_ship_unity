using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// One prop of hers as the match has it (SH10, #273): a crate of cargo, a lifebuoy, …
    /// Every field is in the snapshot (D5): what the prop is — its kind, size, mass and
    /// grip — is the layout's ShipProp at the same index.
    /// </summary>
    public sealed class PropState
    {
        /// <summary>
        /// Lost: gone into the sea, for the rest of the match. Floating: lifted off its floor
        /// by its cell's water, riding on it (Hazards). Hung: on the railing span its layout
        /// entry names, until a Grab press takes it or the span goes. Held: in its holder's
        /// hands. Appended, so the others keep their numbers in the snapshot. Hung or held, it
        /// is not in the world: no surface, no blocker, nothing a shove lands on, and it meets
        /// nothing.
        /// </summary>
        public enum PropBody
        {
            Grounded,
            Airborne,
            Lost,
            Floating,
            Hung,
            Held,
        }

        /// <summary>Its index in ShipLayout.Props.</summary>
        public int Prop;

        /// <summary>Ship-local; y is its underside's height.</summary>
        public Vec3 Pos;
        public Vec3 Vel;
        public PropBody Body = PropBody.Grounded;

        /// <summary>What it stands on — afloat, the floor under it.</summary>
        public int Surface = Surfaces.None;

        /// <summary>The seat whose shove last sent it, or -1.</summary>
        public int ShovedBy = -1;

        /// <summary>The tick that shove landed on, or -1.</summary>
        public int ShovedAt = -1;

        /// <summary>
        /// The seat holding it, or -1: the one truth of who holds what — what a seat holds is
        /// asked of the props, never kept on the seat. Held, its pos rides at its holder's feet.
        /// </summary>
        public int Holder = -1;

        /// <summary>
        /// The entry ToDict() last made, or FromDict() made it of, and the fields it holds:
        /// handed out again while every field is as it was, so a crate at rest is one entry from
        /// snapshot to snapshot — and from a host's to a client's (WireCodec) — what a reader
        /// passes over by its being the very same object. A snapshot's entries are never edited
        /// once made.
        /// </summary>
        private Dictionary<string, object> _entry = new Dictionary<string, object>();
        private int _madeBody = -1;
        private Vec3 _madePos;
        private Vec3 _madeVel;
        private int _madeSurface;
        private int _madeShovedBy;
        private int _madeShovedAt;
        private int _madeHolder;

        public PropState(int index = 0)
        {
            Prop = index;
        }

        public bool IsLost()
        {
            return Body == PropBody.Lost;
        }

        /// <summary>
        /// Whether it is loose in the world — standing, falling or afloat — rather than hung,
        /// held or lost: what the cargo step moves and Surfaces may stand.
        /// </summary>
        public bool IsLoose()
        {
            return Body == PropBody.Grounded || Body == PropBody.Airborne || Body == PropBody.Floating;
        }

        /// <summary>
        /// Whether a Grab press may take a prop standing so: lying on a deck, afloat at hand,
        /// or hung on its span (GrabReach) — never one in the air, held or lost.
        /// </summary>
        public static bool WithinGrasp(PropBody state)
        {
            return state == PropBody.Grounded || state == PropBody.Floating || state == PropBody.Hung;
        }

        /// <summary>
        /// The prop a seat holds in a snapshot — a ToDict() of a match's — or -1: asked only of
        /// holdable (GrabReach.holdable_of), the props a hand may hold, when given.
        /// </summary>
        public static int HeldIn(Dictionary<string, object> snapshot, int seat, List<int>? holdable = null)
        {
            List<Dictionary<string, object>> entries = (List<Dictionary<string, object>>)snapshot["props"];
            if (holdable != null && holdable.Count != 0)
            {
                foreach (int index in holdable)
                {
                    if ((int)entries[index]["holder"] == seat)
                    {
                        return index;
                    }
                }

                return -1;
            }

            foreach (Dictionary<string, object> entry in entries)
            {
                if ((int)entry["holder"] == seat)
                {
                    return (int)entry["prop"];
                }
            }

            return -1;
        }

        /// <summary>
        /// Every prop of a layout where it starts: at rest on the deck, or hung on the railing
        /// its entry names.
        /// </summary>
        public static List<PropState> FromLayout(ShipLayout layout)
        {
            List<PropState> props = new List<PropState>();
            for (int index = 0; index < layout.Props.Count; index++)
            {
                PropState crate = new PropState(index);
                crate.Pos = layout.Props[index].Pos;
                if (layout.Props[index].Railing != -1)
                {
                    crate.Body = PropBody.Hung;
                }

                props.Add(crate);
            }

            return props;
        }

        /// <summary>
        /// The crates a snapshot holds of some indices, each at its index, every other null:
        /// the few a question asks of, never made of the many.
        /// </summary>
        public static List<PropState?> SomeOf(Dictionary<string, object> snapshot, List<int> indices)
        {
            List<Dictionary<string, object>> entries = (List<Dictionary<string, object>>)snapshot["props"];
            List<PropState?> props = new List<PropState?>(entries.Count);
            for (int index = 0; index < entries.Count; index++)
            {
                props.Add(null);
            }

            foreach (int index in indices)
            {
                props[index] = FromDict(entries[index]);
            }

            return props;
        }

        /// <summary>
        /// The crates a snapshot holds: each of kept — the crates a match had till now — whose
        /// entry is the snapshot's own as it stands, every other made anew and put in made too.
        /// </summary>
        public static List<PropState> FromSnapshot(
            Dictionary<string, object> snapshot, List<PropState>? kept = null, List<PropState>? made = null)
        {
            List<Dictionary<string, object>> entries = (List<Dictionary<string, object>>)snapshot["props"];
            List<PropState> props = new List<PropState>(entries.Count);
            for (int index = 0; index < entries.Count; index++)
            {
                Dictionary<string, object> entry = entries[index];
                if (kept != null && index < kept.Count && ReferenceEquals(kept[index].ToDict(), entry))
                {
                    props.Add(kept[index]);
                }
                else
                {
                    props.Add(FromDict(entry));
                    made?.Add(props[index]);
                }
            }

            return props;
        }

        /// <summary>What ToDict() carries, one row per key in its order (SnapshotField).</summary>
        public static readonly IReadOnlyList<SnapshotField.Row> Fields = new[]
        {
            new SnapshotField.Row("prop", SnapshotField.Kind.Int),
            new SnapshotField.Row("body", SnapshotField.Kind.Int, key: "state"),
            new SnapshotField.Row("pos", SnapshotField.Kind.Lengths),
            new SnapshotField.Row("vel", SnapshotField.Kind.Speeds),
            new SnapshotField.Row("surface", SnapshotField.Kind.Int),
            new SnapshotField.Row("shoved_by", SnapshotField.Kind.Int),
            new SnapshotField.Row("shoved_at", SnapshotField.Kind.Int),
            new SnapshotField.Row("holder", SnapshotField.Kind.Int),
        };

        public Dictionary<string, object> ToDict()
        {
            if (_madeBody == (int)Body
                && _madePos == Pos
                && _madeVel == Vel
                && _madeSurface == Surface
                && _madeHolder == Holder
                && _madeShovedBy == ShovedBy
                && _madeShovedAt == ShovedAt)
            {
                return _entry;
            }

            Keep(
                new Dictionary<string, object>(Fields.Count)
                {
                    { "prop", Prop },
                    { "state", (int)Body },
                    { "pos", Pos },
                    { "vel", Vel },
                    { "surface", Surface },
                    { "shoved_by", ShovedBy },
                    { "shoved_at", ShovedAt },
                    { "holder", Holder },
                });
            return _entry;
        }

        /// <summary>The crate an entry holds, which hands that very entry out while it stays so.</summary>
        public static PropState FromDict(Dictionary<string, object> entry)
        {
            PropState crate = new PropState((int)entry["prop"]);
            crate.Body = (PropBody)(int)entry["state"];
            crate.Pos = (Vec3)entry["pos"];
            crate.Vel = (Vec3)entry["vel"];
            crate.Surface = (int)entry["surface"];
            crate.ShovedBy = (int)entry["shoved_by"];
            crate.ShovedAt = (int)entry["shoved_at"];
            crate.Holder = (int)entry["holder"];
            crate.Keep(entry);
            return crate;
        }

        /// <summary>An entry, of this crate as it stands, the one ToDict() hands out while it does.</summary>
        private void Keep(Dictionary<string, object> entry)
        {
            _entry = entry;
            _madeBody = (int)Body;
            _madePos = Pos;
            _madeVel = Vel;
            _madeSurface = Surface;
            _madeHolder = Holder;
            _madeShovedBy = ShovedBy;
            _madeShovedAt = ShovedAt;
        }
    }
}
