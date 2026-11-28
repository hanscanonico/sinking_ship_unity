using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// One seat's body and timers. Every field here is in the snapshot (D5): a field
    /// that affects the future and is missing from ToDict() is a continuation bug.
    ///
    /// Its fields only, as the Godot game's PlayerState declares them, for what moves a
    /// body's points between her frames and her pieces (Faces, Pieces): what it answers and
    /// does (is_out, is_staggered, is_charged, is_frozen, is_climbing, forget_hit,
    /// braced_against, freeze, add_bonus, spend_bonus), its FIELDS and its to_dict and
    /// from_dict come with the bodies.
    /// </summary>
    public sealed class PlayerState
    {
        /// <summary>Swimming: in the sea (SH5), climbing out of it while ClimbLeft counts down.</summary>
        public enum PlayerBody
        {
            Grounded,
            Airborne,
            Swimming,
            Out,
        }

        /// <summary>Charge: the shove held past charge_threshold, until it is released.</summary>
        public enum PlayerAction
        {
            Idle,
            Windup,
            Active,
            Recovery,
            Charge,
        }

        /// <summary>
        /// How a seat went out. Cold: its meter ran out in the water, or the sea settled it by
        /// the cold once she was gone and every surface was under (MatchVerdict.by_the_cold).
        /// WithHer: it was inside a piece of her on the tick that piece was gone
        /// (MatchVerdict.gone_with) — dry, maybe, in a hold that kept its air all the way down.
        /// Drowned: its breath ran out with its head under the water (#861).
        /// </summary>
        public enum Cause
        {
            None,
            Cold,
            WithHer,
            Drowned,
        }

        public int Seat;
        /// <summary>
        /// The piece of her hull it is on (Pieces, SH33): 0, the whole ship, until she breaks.
        /// Its points are in that piece's space — her ship space, where that piece stands.
        /// </summary>
        public int Piece;

        /// <summary>Ship-local; y is the feet's height above the main deck.</summary>
        public Vec3 Pos;

        public Vec3 Vel;
        /// <summary>
        /// Radians in the ship plane, measured from +x (the bow) toward +z (starboard):
        /// the look yaw of the last frame applied (D14).
        /// </summary>
        public double Facing;

        public PlayerBody Body = PlayerBody.Grounded;
        public int Surface = Surfaces.None;
        /// <summary>
        /// While airborne, the highest the feet have been since leaving a surface — or,
        /// after a jump, the height it left from: a landing staggers by the drop from here.
        /// </summary>
        public double FallFrom;

        /// <summary>
        /// Whether this time in the air began with a jump: it steers a little, and its
        /// landing forgives the jump's own height.
        /// </summary>
        public bool Jumped;

        public PlayerAction Action = PlayerAction.Idle;
        /// <summary>Ticks spent in the current action phase.</summary>
        public int ActionTicks;

        /// <summary>Whether this shove's active window has already landed.</summary>
        public bool ShoveSpent;

        /// <summary>Where this shove goes, in the facing's radians: set as its active window starts.</summary>
        public double ShoveFacing;

        /// <summary>
        /// Ticks the shove was held for, from the press, once it became a charge (capped at
        /// charge_full); kept through the charged shove's active window, 0 otherwise.
        /// </summary>
        public int Charge;

        /// <summary>Planted: rooted, and a shove into the front arc loses brace_reduction.</summary>
        public bool Bracing;

        public double Stamina;
        /// <summary>Ticks left before stamina starts to come back.</summary>
        public int StaminaWait;

        /// <summary>Run dry: no brace and no charge until stamina is full again.</summary>
        public bool Exhausted;

        public int StaggerTicks;
        /// <summary>
        /// Ticks left frozen in a hit-stop: the body holds still and nothing it does or
        /// spends moves on, though its look still turns it (D12).
        /// </summary>
        public int Hitstop;

        /// <summary>The velocity a hit-stop holds back, handed back as the stop ends.</summary>
        public Vec3 HeldVel;

        /// <summary>Seconds of swimming left before the cold puts the seat out.</summary>
        public double Cold;

        /// <summary>Seconds its breath holds with its head under the water before the seat drowns (#861).</summary>
        public double Breath;

        /// <summary>
        /// Ticks it has swum, all match: of seats out on one tick with as much cold left, the
        /// drier places higher (MatchVerdict.place).
        /// </summary>
        public int WetTicks;

        /// <summary>
        /// The shoves it has landed on a seat, all match: what places it higher when those seats
        /// have swum as long as well.
        /// </summary>
        public int Shoves;

        /// <summary>Ticks of a climb out of the sea left; 0 when not climbing.</summary>
        public int ClimbLeft;

        /// <summary>Where the climb puts the feet, standing.</summary>
        public Vec3 ClimbTo;

        /// <summary>
        /// The seat whose shove last landed on this one, until this body moves under its
        /// own input again on deck — through a swim, until it regains one; -1 otherwise.
        /// </summary>
        public int LastHitBy = -1;

        /// <summary>The tick that shove landed on, or -1.</summary>
        public int LastHitAt = -1;

        /// <summary>
        /// The tick a shove last staggered this one, or -1: the guard after it runs from there
        /// (BrawlRules.stagger_guard, #776).
        /// </summary>
        public int StaggeredAt = -1;

        /// <summary>
        /// The crate, by its index in the layout, that last ran into this one — under the
        /// same terms as last_hit_by, which is then the seat that shoved the crate, if any
        /// did within credit_window; -1 otherwise (SH10).
        /// </summary>
        public int LastHitCrate = -1;

        /// <summary>
        /// The bonuses it took (#307), each by its kind's index among the bonus rules' kinds, in
        /// their kinds' order — two of one kind listed twice — kept until it is out, and one that
        /// gives a spare cold meter until that is spent; empty for none. A bonus taken adds to
        /// those it has, replacing none — any number, of any kind — and each further one of a kind
        /// gives more again, by less each time (SeatRules, BonusKind.stack_share).
        /// </summary>
        public List<int> Bonuses = new List<int>();

        /// <summary>0 while still in; the shared finishing place once out.</summary>
        public int Place;

        public int OutTick = -1;
        public Cause OutCause = Cause.None;
        public int PrevButtons;
        /// <summary>The last frame applied, repeated when a tick's frame is missing.</summary>
        public Vec2i LastMove;

        public int LastLook;
        public int LastButtons;

        public PlayerState(int seatId = 0)
        {
            Seat = seatId;
        }
    }
}
