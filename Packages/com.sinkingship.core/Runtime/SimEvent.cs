using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// A typed hint of what happened on a tick. Presentation may announce or animate
    /// one; it never infers state from one — the snapshot is the truth (D5). Holed is the
    /// iceberg striking: where, the match's SinkSchedule says. CellFlooding, CellFull,
    /// WaterSpilling and ShipGone are the physics' (SinkTimeline): a cell takes its first
    /// water or is full, water first passes an opening over a low wall or down a stair, and
    /// she is wholly under; the physics announces PlungeBegan too, as her deck goes under,
    /// ShipLurching and ShipLurched by §5b.4's lurch rule, BoatsUseless as one side's
    /// lifeboats stand too high to lower — a label, never a rule — and AirTrapped and
    /// AirVented as a cell's air is trapped under its ceiling and a pocket's air let out;
    /// from SH31 what gives way: an opening or a wall's panel starts to leak, or gives way,
    /// a funnel creaks and falls, her generator stops or runs again, her lights go out, a
    /// cell's water drowns its lamps, her hull creaks under its bending; from SH32
    /// Grounded as her hull first touches the bottom; and from SH33 HullHinging as a hinge
    /// starts at a weak spot of hers, HullParted as her hull parts there. KnockedDown is a
    /// rule's: a falling funnel landing on a body (Hazards, D12); PropAfloat too: a prop
    /// its cell's water lifts off its floor; Bowled: a staggered body running into another
    /// and knocking it off its feet (Movement, §6); the props' (#273): a seat grabbing
    /// one, letting go of it, and a landed shove knocking it loose; and the bonuses' (#307): one
    /// coming aboard on the plan (BonusPlan), a seat taking one, a seat's Double life spent
    /// as its cold meter ran out, and one lost to the sea (#311); and the powers' (the Rust
    /// game's ADR 0109): a slide tackle knocking a seat over, a shove from a braced stance landing
    /// as a kick, and a swimmer's shove pulling a seat toward the sea.
    /// </summary>
    public sealed class SimEvent
    {
        public enum EventKind
        {
            SeatOut,
            MatchEnded,
            Vaulted,
            Fell,
            Landed,
            ShoveLanded,
            ShipLurching,
            ShipLurched,
            PlatformCollapsing,
            PlatformCollapsed,
            RailingBroke,
            PlungeBegan,
            EnteredWater,
            ClimbedOut,
            KnockedBackIn,
            PropHit,
            PropLost,
            Holed,
            CellFlooding,
            CellFull,
            WaterSpilling,
            ShipGone,
            BoatsUseless,
            AirTrapped,
            AirVented,
            OpeningLeaking,
            OpeningGaveWay,
            FunnelStraining,
            FunnelFalling,
            PowerLost,
            PowerBack,
            LightsOut,
            LampsDrowned,
            HullStressed,
            KnockedDown,
            Grounded,
            HullHinging,
            HullParted,
            PropAfloat,
            Bowled,
            PropGrabbed,
            PropLetGo,
            KnockedLoose,
            BonusCame,
            BonusTaken,
            DoubleLifeSpent,
            BonusLost,
            BonusKnockedLoose,
            BonusDropped,
            Tackled,
            Kicked,
            PulledIn,
        }

        /// <summary>How many kinds of event there are: one past the last.</summary>
        public const int KindCount = (int)EventKind.PulledIn + 1;

        /// <summary>What ToDict() carries, one row per key in its order (SnapshotField).</summary>
        public static readonly IReadOnlyList<SnapshotField.Row> Fields = new[]
        {
            new SnapshotField.Row("kind", SnapshotField.Kind.Int),
            new SnapshotField.Row("tick", SnapshotField.Kind.Int),
            new SnapshotField.Row("seat", SnapshotField.Kind.Int),
            new SnapshotField.Row("place", SnapshotField.Kind.Int),
            new SnapshotField.Row("cause", SnapshotField.Kind.Int),
            new SnapshotField.Row("credit", SnapshotField.Kind.Int),
            new SnapshotField.Row("surface", SnapshotField.Kind.Int),
            new SnapshotField.Row("stagger_ticks", SnapshotField.Kind.Int, "stagger"),
            new SnapshotField.Row("target", SnapshotField.Kind.Int),
            new SnapshotField.Row("heel_deg", SnapshotField.Kind.Degrees, "heel"),
            new SnapshotField.Row("platform", SnapshotField.Kind.Name),
            new SnapshotField.Row("railing", SnapshotField.Kind.Int),
            new SnapshotField.Row("prop", SnapshotField.Kind.Int),
            new SnapshotField.Row("cell", SnapshotField.Kind.Name),
            new SnapshotField.Row("bonus", SnapshotField.Kind.Int),
            new SnapshotField.Row("spot", SnapshotField.Kind.Int),
        };

        /// <summary>The kinds the physics' events are announced as, by SinkTimeline's kind (Physics).</summary>
        private static readonly EventKind[] PhysicsKinds =
        {
            EventKind.CellFlooding,
            EventKind.CellFull,
            EventKind.WaterSpilling,
            EventKind.ShipGone,
            EventKind.PlungeBegan,
            EventKind.ShipLurching,
            EventKind.ShipLurched,
            EventKind.BoatsUseless,
            EventKind.AirTrapped,
            EventKind.AirVented,
            EventKind.OpeningLeaking,
            EventKind.OpeningGaveWay,
            EventKind.FunnelStraining,
            EventKind.FunnelFalling,
            EventKind.PowerLost,
            EventKind.PowerBack,
            EventKind.LightsOut,
            EventKind.LampsDrowned,
            EventKind.HullStressed,
            EventKind.Grounded,
            EventKind.HullHinging,
            EventKind.HullParted,
        };

        public EventKind Kind;
        public int Tick;

        /// <summary>
        /// SeatOut: who went out. MatchEnded: the winner, or -1 for a draw. Vaulted:
        /// who tipped over a railing. Fell: who went off an edge. Landed: who came down.
        /// ShoveLanded: the shover. EnteredWater: who started swimming. ClimbedOut: who
        /// stood up out of the sea. KnockedBackIn: the climber a shove sent back.
        /// PropHit: the seat a prop ran into. RailingBroke: the seat whose vault broke
        /// the span, or -1. KnockedDown: the seat a funnel landed on. Bowled: the seat knocked
        /// off its feet. PropGrabbed, PropLetGo, KnockedLoose: the seat that took the prop,
        /// or held it. BonusTaken: the seat that took it. DoubleLifeSpent: the seat whose meter
        /// filled again. The sinking's events, PropAfloat, PropLost, BonusCame and BonusLost:
        /// -1.
        /// </summary>
        public int Seat;
        public int Place;
        public PlayerState.Cause Cause = PlayerState.Cause.None;

        /// <summary>
        /// SeatOut: the seat whose shove last landed on the one going out — or that shoved
        /// the crate credited — or -1. KnockedBackIn, KnockedLoose, BonusKnockedLoose: the
        /// shover.
        /// </summary>
        public int Credit = -1;

        /// <summary>
        /// SeatOut: the crate that last ran into the one going out, or -1. PropHit,
        /// PropAfloat, PropLost, PropGrabbed, PropLetGo, KnockedLoose: the prop.
        /// RailingBroke: the crate that broke the span, or -1. By its index in the layout's
        /// props.
        /// </summary>
        public int Prop = -1;

        /// <summary>Landed: the surface it came down on. ClimbedOut: the surface it stands on.</summary>
        public int Surface = Surfaces.None;

        /// <summary>Landed: the ticks of stagger the drop cost.</summary>
        public int StaggerTicks;

        /// <summary>
        /// ShoveLanded, Kicked: the seat the shove hit. Bowled: the seat that ran into it.
        /// Tackled: the tackler. PulledIn: the swimmer that pulled.
        /// </summary>
        public int Target = -1;

        /// <summary>ShipLurching, ShipLurched: the heel the lurch swings by, signed as the pose's.</summary>
        public double HeelDeg;

        /// <summary>PlatformCollapsing, PlatformCollapsed: the name of the platforms giving way.</summary>
        public string Platform = "";

        /// <summary>RailingBroke: the layout's railing, by index.</summary>
        public int Railing = -1;

        /// <summary>
        /// CellFlooding, CellFull, LampsDrowned: the cell, by name. WaterSpilling,
        /// OpeningLeaking, OpeningGaveWay: the opening, or the wall's panel. BoatsUseless:
        /// the side, port or starboard. FunnelStraining, FunnelFalling, KnockedDown: the
        /// funnel. PowerLost, PowerBack: her generator.
        /// </summary>
        public string Cell = "";

        /// <summary>
        /// BonusCame, BonusTaken, DoubleLifeSpent, BonusLost, BonusKnockedLoose, BonusDropped: the
        /// bonus's kind, by its index among the bonus rules' kinds (BonusRules.kinds).
        /// </summary>
        public int Bonus = -1;

        /// <summary>
        /// BonusCame, BonusTaken, BonusLost: the bonus spot it lies at, by its index in the
        /// layout's bonus spots; -1 for one loose or afloat (Rust ADR 0105).
        /// </summary>
        public int Spot = -1;

        public SimEvent(EventKind eventKind, int eventTick, int eventSeat)
        {
            Kind = eventKind;
            Tick = eventTick;
            Seat = eventSeat;
        }

        public static SimEvent SeatOut(
            int eventTick, int outSeat, int outPlace, PlayerState.Cause outCause, int by, int byCrate = -1)
        {
            SimEvent made = new SimEvent(EventKind.SeatOut, eventTick, outSeat);
            made.Place = outPlace;
            made.Cause = outCause;
            made.Credit = by;
            made.Prop = byCrate;
            return made;
        }

        public static SimEvent Vaulted(int eventTick, int vaultingSeat)
        {
            return new SimEvent(EventKind.Vaulted, eventTick, vaultingSeat);
        }

        public static SimEvent Fell(int eventTick, int fallingSeat)
        {
            return new SimEvent(EventKind.Fell, eventTick, fallingSeat);
        }

        public static SimEvent Landed(int eventTick, int landingSeat, int onSurface, int stagger)
        {
            SimEvent made = new SimEvent(EventKind.Landed, eventTick, landingSeat);
            made.Surface = onSurface;
            made.StaggerTicks = stagger;
            return made;
        }

        public static SimEvent ShoveLanded(int eventTick, int shover, int hit)
        {
            SimEvent made = new SimEvent(EventKind.ShoveLanded, eventTick, shover);
            made.Target = hit;
            return made;
        }

        /// <summary>
        /// What the sinking announces of an event on a tick: its telegraph starting when
        /// telegraph says so, else its happening.
        /// </summary>
        public static SimEvent Sinking(int eventTick, SinkEvent sinkEvent, bool telegraph)
        {
            EventKind kind = EventKind.PlungeBegan;
            switch (sinkEvent.Kind)
            {
                case SinkEvent.EventKind.Lurch:
                    kind = telegraph ? EventKind.ShipLurching : EventKind.ShipLurched;
                    break;
                case SinkEvent.EventKind.Collapse:
                    kind = telegraph ? EventKind.PlatformCollapsing : EventKind.PlatformCollapsed;
                    break;
                case SinkEvent.EventKind.RailingFail:
                    kind = EventKind.RailingBroke;
                    break;
            }

            SimEvent announced = new SimEvent(kind, eventTick, -1);
            announced.HeelDeg = sinkEvent.HeelDeg;
            announced.Platform = sinkEvent.Platform;
            if (sinkEvent.Kind == SinkEvent.EventKind.RailingFail)
            {
                announced.Railing = sinkEvent.Railing;
            }

            return announced;
        }

        /// <summary>The iceberg striking the ship on a tick.</summary>
        public static SimEvent Holed(int eventTick)
        {
            return new SimEvent(EventKind.Holed, eventTick, -1);
        }

        /// <summary>
        /// What the physics announces at a tick: a kind of SinkTimeline's, naming something; a
        /// lurch swinging her by a heel.
        /// </summary>
        public static SimEvent Physics(int eventTick, int physicsKind, string named, double heel = 0.0)
        {
            SimEvent made = new SimEvent(PhysicsKinds[physicsKind], eventTick, -1);
            made.Cell = named;
            made.HeelDeg = heel;
            return made;
        }

        public static SimEvent EnteredWater(int eventTick, int swimmingSeat)
        {
            return new SimEvent(EventKind.EnteredWater, eventTick, swimmingSeat);
        }

        public static SimEvent ClimbedOut(int eventTick, int climbingSeat, int onSurface)
        {
            SimEvent made = new SimEvent(EventKind.ClimbedOut, eventTick, climbingSeat);
            made.Surface = onSurface;
            return made;
        }

        public static SimEvent KnockedBackIn(int eventTick, int climbingSeat, int by)
        {
            SimEvent made = new SimEvent(EventKind.KnockedBackIn, eventTick, climbingSeat);
            made.Credit = by;
            return made;
        }

        /// <summary>The match breaking a railing (SH10): a vault by a seat, or a crate running into it.</summary>
        public static SimEvent RailingBroke(int eventTick, int broken, int by, int byCrate)
        {
            SimEvent made = new SimEvent(EventKind.RailingBroke, eventTick, by);
            made.Railing = broken;
            made.Prop = byCrate;
            return made;
        }

        /// <summary>A funnel landing on a seat (Hazards).</summary>
        public static SimEvent KnockedDown(int eventTick, int struckSeat, string funnel)
        {
            SimEvent made = new SimEvent(EventKind.KnockedDown, eventTick, struckSeat);
            made.Cell = funnel;
            return made;
        }

        public static SimEvent PropHit(int eventTick, int hitSeat, int crate)
        {
            SimEvent made = new SimEvent(EventKind.PropHit, eventTick, hitSeat);
            made.Prop = crate;
            return made;
        }

        /// <summary>A seat knocked off its feet by another, a staggered body running into it (Movement).</summary>
        public static SimEvent Bowled(int eventTick, int bowledSeat, int by)
        {
            SimEvent made = new SimEvent(EventKind.Bowled, eventTick, bowledSeat);
            made.Target = by;
            return made;
        }

        /// <summary>A seat knocked over by another's slide tackle (Movement; the Rust game's ADR 0109).</summary>
        public static SimEvent Tackled(int eventTick, int pin, int by)
        {
            SimEvent made = new SimEvent(EventKind.Tackled, eventTick, pin);
            made.Target = by;
            return made;
        }

        /// <summary>A shove from a braced stance landed as a kick (Brace kick).</summary>
        public static SimEvent Kicked(int eventTick, int kicker, int hit)
        {
            SimEvent made = new SimEvent(EventKind.Kicked, eventTick, kicker);
            made.Target = hit;
            return made;
        }

        /// <summary>A seat pulled toward the sea by a swimmer's shove (Undertow).</summary>
        public static SimEvent PulledIn(int eventTick, int pin, int by)
        {
            SimEvent made = new SimEvent(EventKind.PulledIn, eventTick, pin);
            made.Target = by;
            return made;
        }

        /// <summary>A crate lifted off its floor by its cell's water (Hazards).</summary>
        public static SimEvent PropAfloat(int eventTick, int crate)
        {
            SimEvent made = new SimEvent(EventKind.PropAfloat, eventTick, -1);
            made.Prop = crate;
            return made;
        }

        public static SimEvent PropLost(int eventTick, int crate)
        {
            SimEvent made = new SimEvent(EventKind.PropLost, eventTick, -1);
            made.Prop = crate;
            return made;
        }

        /// <summary>A seat taking a prop in its hands (#273).</summary>
        public static SimEvent PropGrabbed(int eventTick, int taking, int taken)
        {
            SimEvent made = new SimEvent(EventKind.PropGrabbed, eventTick, taking);
            made.Prop = taken;
            return made;
        }

        /// <summary>A seat letting go of the prop it holds.</summary>
        public static SimEvent PropLetGo(int eventTick, int holding, int held)
        {
            SimEvent made = new SimEvent(EventKind.PropLetGo, eventTick, holding);
            made.Prop = held;
            return made;
        }

        /// <summary>A seat's shove knocking a prop out of another's hands.</summary>
        public static SimEvent KnockedLoose(int eventTick, int holding, int held, int by)
        {
            SimEvent made = new SimEvent(EventKind.KnockedLoose, eventTick, holding);
            made.Prop = held;
            made.Credit = by;
            return made;
        }

        /// <summary>A bonus of a kind coming aboard at a bonus spot (#307).</summary>
        public static SimEvent BonusCame(int eventTick, int kind, int at)
        {
            SimEvent made = new SimEvent(EventKind.BonusCame, eventTick, -1);
            made.Bonus = kind;
            made.Spot = at;
            return made;
        }

        /// <summary>A seat taking the bonus of a kind lying at a bonus spot.</summary>
        public static SimEvent BonusTaken(int eventTick, int taking, int kind, int at)
        {
            SimEvent made = new SimEvent(EventKind.BonusTaken, eventTick, taking);
            made.Bonus = kind;
            made.Spot = at;
            return made;
        }

        /// <summary>
        /// The bonus of a kind a seat has filling its cold meter again as it ran out in the
        /// sea: its Double life spent.
        /// </summary>
        public static SimEvent DoubleLifeSpent(int eventTick, int spending, int kind)
        {
            SimEvent made = new SimEvent(EventKind.DoubleLifeSpent, eventTick, spending);
            made.Bonus = kind;
            return made;
        }

        /// <summary>The bonus of a kind lying at a bonus spot lost to the sea (#311).</summary>
        public static SimEvent BonusLost(int eventTick, int kind, int at)
        {
            SimEvent made = new SimEvent(EventKind.BonusLost, eventTick, -1);
            made.Bonus = kind;
            made.Spot = at;
            return made;
        }

        /// <summary>
        /// A seat's shove knocking a bonus of a kind out of another's hands (Rust ADR 0105): it
        /// lies loose, or floats.
        /// </summary>
        public static SimEvent BonusKnockedLoose(int eventTick, int holding, int kind, int by)
        {
            SimEvent made = new SimEvent(EventKind.BonusKnockedLoose, eventTick, holding);
            made.Bonus = kind;
            made.Credit = by;
            return made;
        }

        /// <summary>A seat going out dropping a bonus of a kind it had where it was (Rust ADR 0105).</summary>
        public static SimEvent BonusDropped(int eventTick, int dropping, int kind)
        {
            SimEvent made = new SimEvent(EventKind.BonusDropped, eventTick, dropping);
            made.Bonus = kind;
            return made;
        }

        public static SimEvent MatchEnded(int eventTick, int winner)
        {
            SimEvent made = new SimEvent(EventKind.MatchEnded, eventTick, winner);
            made.Place = 1;
            return made;
        }

        public Dictionary<string, object> ToDict()
        {
            return new Dictionary<string, object>(Fields.Count)
            {
                { "kind", (int)Kind },
                { "tick", Tick },
                { "seat", Seat },
                { "place", Place },
                { "cause", (int)Cause },
                { "credit", Credit },
                { "surface", Surface },
                { "stagger", StaggerTicks },
                { "target", Target },
                { "heel", HeelDeg },
                { "platform", Platform },
                { "railing", Railing },
                { "prop", Prop },
                { "cell", Cell },
                { "bonus", Bonus },
                { "spot", Spot },
            };
        }

        /// <summary>The event an entry — a ToDict() of one, as a snapshot carries it — is, again.</summary>
        public static SimEvent FromDict(Dictionary<string, object> entry)
        {
            SimEvent made = new SimEvent((EventKind)(int)entry["kind"], (int)entry["tick"], (int)entry["seat"]);
            made.Place = (int)entry["place"];
            made.Cause = (PlayerState.Cause)(int)entry["cause"];
            made.Credit = (int)entry["credit"];
            made.Surface = (int)entry["surface"];
            made.StaggerTicks = (int)entry["stagger"];
            made.Target = (int)entry["target"];
            made.HeelDeg = (double)entry["heel"];
            made.Platform = (string)entry["platform"];
            made.Railing = (int)entry["railing"];
            made.Prop = (int)entry["prop"];
            made.Cell = (string)entry["cell"];
            made.Bonus = (int)entry["bonus"];
            made.Spot = (int)entry["spot"];
            return made;
        }
    }
}
