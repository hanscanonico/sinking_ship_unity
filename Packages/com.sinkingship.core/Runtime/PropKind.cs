using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// What a kind of prop is (#273), the same for every prop of the kind: whether a Grab
    /// press may take it and what holding it costs — its holder's rules read it (SeatRules) —
    /// whether it is solid, how it meets bodies and the water while it lies loose, and what it
    /// does in the sea. What is about one prop's form — where it starts, its size, mass and
    /// grip — is its layout entry's (ShipProp). One file per kind, Data/props/NAME.json, as the
    /// bot tiers are one per tier. The kinds there are, by name, are a PropKinds: the Godot
    /// game's PropKind.named and PropKind.names, which keep what they load in a static.
    /// </summary>
    public sealed class PropKind
    {
        public const string Directory = "props";

        /// <summary>Whether a Grab press may take it.</summary>
        public bool Holdable;

        /// <summary>
        /// Whether it holds bodies back, its lid is a surface, a shove lands on it, it runs into
        /// bodies and it damages railings, as cargo does (Hazards); one that is not, bodies walk
        /// through, and it meets only her walls, blockers, railings and solid props.
        /// </summary>
        public bool Solid;

        /// <summary>
        /// Whether a solid one's top is a surface a body stands and lands on, as a crate's lid
        /// is; one with none — a chair, its top a back rail — holds bodies back all the same.
        /// </summary>
        public bool Lid;

        /// <summary>
        /// The size every prop of the kind is (ShipProp.radius, ShipProp.height) — its model
        /// stays inside it; 0 for a kind whose props are each their own size, as cargo is.
        /// </summary>
        public double Radius;

        public double Height;
        /// <summary>
        /// How deep the water stands over its underside as it lifts it, and how deep its
        /// underside rides under the water afloat, in metres; 0 for cargo's: lifted at the
        /// rules' crate_lift_depth, riding their crate_draft deep — or half its height, for one
        /// less than twice that tall. Furniture rides low, its top near the water, and stands until then.
        /// </summary>
        public double Draft;

        /// <summary>
        /// Whether in the water inside her it floats wherever it is: falling into it, it comes
        /// down afloat, and afloat it rides pressed under the ceiling over it — lost only as the
        /// sea sweeps it off her (crate_adrift_depth) or with nothing under it, never as cargo is
        /// when it falls in or its top meets the ceiling.
        /// </summary>
        public bool FloatsAboard;

        /// <summary>
        /// Whether a body moving into it pushes it before it rather than leaning on it as on a
        /// wall: the two share the speed into it by their masses — furniture, not laden cargo.
        /// </summary>
        public bool GivesWay;

        /// <summary>
        /// Whether, running into a body however fast, it only pushes it, by the two masses, never
        /// staggering it, and crossing a railing never damages it: too light to hurt anyone.
        /// </summary>
        public bool Harmless;

        /// <summary>The fastest a body holding it walks, in m/s.</summary>
        public double CarryWalk;

        /// <summary>
        /// Whether a body holding it may brace, and charge a shove: one that may not throws its
        /// shove quick, as an exhausted one does.
        /// </summary>
        public bool CarryBrace;

        public bool CarryCharge;
        /// <summary>Whether a landed charged shove knocks it out of its holder's hands, at its feet.</summary>
        public bool LooseOnCharge;

        /// <summary>
        /// Whether it keeps its holder afloat in the sea, and the share of the open water's rate
        /// the holder's cold meter drains at while it does: above 0, so every match still ends.
        /// In a pocket of trapped air the lower of this and pocket_cold_rate drains.
        /// </summary>
        public bool Afloat;

        public double SeaColdRate;

        /// <summary>
        /// How deep the water over the underside of one of this kind lifts it: its draft, or
        /// for cargo's the rules' crate_lift_depth.
        /// </summary>
        public double Lift(BrawlRules rules)
        {
            return Draft > 0.0 ? Draft : rules.CrateLiftDepth;
        }

        /// <summary>
        /// How deep the underside of one of this kind so tall rides under the water afloat:
        /// its draft, or cargo's — the rules' crate_draft, or half its height.
        /// </summary>
        public double Ride(BrawlRules rules, double tall)
        {
            return Draft > 0.0 ? Draft : SimMath.Min(rules.CrateDraft, tall * 0.5);
        }

        /// <summary>Every reason this kind cannot be played; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Radius < 0.0 || Height < 0.0 || (Radius == 0.0) != (Height == 0.0))
            {
                found.Add("prop kind: a size is a radius and a height, both positive or both 0");
            }

            if (Holdable && CarryWalk <= 0.0)
            {
                found.Add("prop kind: one that can be held needs a positive carry_walk");
            }

            if (Afloat && (SeaColdRate <= 0.0 || SeaColdRate > 1.0))
            {
                found.Add("prop kind: sea_cold_rate must be above 0 and at most 1: the cold still ends");
            }

            if (Afloat && !Holdable)
            {
                found.Add("prop kind: only one that can be held keeps its holder afloat");
            }

            if (Draft < 0.0 || (Height > 0.0 && Draft > Height))
            {
                found.Add("prop kind: a draft is 0 or more, and no deeper than its height");
            }

            if (!Solid && (Lid || GivesWay || Harmless))
            {
                found.Add("prop kind: only a solid one has a lid, gives way or is harmless");
            }

            return found;
        }
    }
}
