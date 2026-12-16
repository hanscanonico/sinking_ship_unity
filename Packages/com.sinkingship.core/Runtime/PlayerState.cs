using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// One seat's body and timers. Every field here is in the snapshot (D5): a field
    /// that affects the future and is missing from ToDict() is a continuation bug.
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

        /// <summary>
        /// What it hangs by (the Rust game's ADR 0106, HangHolds): 0 for nothing; a railing of the
        /// frame's layout as its index plus one; an open deck edge as minus one less four times its
        /// platform and its side. On its feet it holds on from her deck; in the air it hangs off her.
        /// </summary>
        public int Hang;

        /// <summary>
        /// Whether it went on hands and feet over a face past its stand limit this tick, Grab held
        /// (ADR 0106): what a figure shows, decided anew from its input every tick.
        /// </summary>
        public bool Scrambling;

        public PlayerState(int seatId = 0)
        {
            Seat = seatId;
        }

        public bool IsOut()
        {
            return Body == PlayerBody.Out;
        }

        public bool IsStaggered()
        {
            return StaggerTicks > 0;
        }

        public bool IsCharged()
        {
            return Charge > 0;
        }

        public bool IsFrozen()
        {
            return Hitstop > 0;
        }

        public bool IsClimbing()
        {
            return ClimbLeft > 0;
        }

        /// <summary>Whether it hangs by a railing or a deck edge (ADR 0106), pulling itself up or not.</summary>
        public bool IsHanging()
        {
            return Hang != 0;
        }

        /// <summary>The shove or the crate that sent this body no longer counts as what moves it.</summary>
        public void ForgetHit()
        {
            LastHitBy = -1;
            LastHitCrate = -1;
        }

        /// <summary>
        /// Whether this body braces against something coming at it along a direction: braced,
        /// with that inside the front arc of arcDeg either side of its facing.
        /// </summary>
        public bool BracedAgainst(Vec2 direction, double arcDeg)
        {
            return Bracing && SimMath.Abs(Vec2.FromAngle(Facing).AngleTo(-direction)) <= SimMath.DegToRad(arcDeg);
        }

        /// <summary>
        /// Freezes this body for some ticks — a longer stop already running wins — holding a
        /// velocity back until the stop ends; with no stop it moves at once.
        /// </summary>
        public void Freeze(Vec3 velocity, int ticks)
        {
            Hitstop = SimMath.Max(Hitstop, ticks);
            if (IsFrozen())
            {
                HeldVel = velocity;
                Vel = Vec3.Zero;
            }
            else
            {
                Vel = velocity;
            }
        }

        /// <summary>
        /// Takes a bonus of a kind, by its index among the bonus rules' kinds: one more of
        /// that kind beside those it has, kept in their kinds' order (Godot's bsearch for the
        /// place after the last of that kind).
        /// </summary>
        public void AddBonus(int kind)
        {
            int at = 0;
            while (at < Bonuses.Count && Bonuses[at] <= kind)
            {
                at++;
            }

            Bonuses.Insert(at, kind);
        }

        /// <summary>Spends one of its bonuses of a kind, which it has.</summary>
        public void SpendBonus(int kind)
        {
            Bonuses.RemoveAt(Bonuses.IndexOf(kind));
        }

        /// <summary>What ToDict() carries, one row per key in its order (SnapshotField).</summary>
        public static readonly IReadOnlyList<SnapshotField.Row> Fields = new[]
        {
            new SnapshotField.Row("seat", SnapshotField.Kind.Int),
            new SnapshotField.Row("piece", SnapshotField.Kind.Int),
            new SnapshotField.Row(
                "out", SnapshotField.Kind.Bool, digest: false, why: "derived from the body, which is digested"),
            new SnapshotField.Row("place", SnapshotField.Kind.Int),
            new SnapshotField.Row("out_tick", SnapshotField.Kind.Int),
            new SnapshotField.Row("out_cause", SnapshotField.Kind.Int),
            new SnapshotField.Row("pos", SnapshotField.Kind.Lengths),
            new SnapshotField.Row("vel", SnapshotField.Kind.Speeds),
            new SnapshotField.Row("facing", SnapshotField.Kind.Angle),
            new SnapshotField.Row("surface", SnapshotField.Kind.Int),
            new SnapshotField.Row("body", SnapshotField.Kind.Int, key: "state"),
            new SnapshotField.Row("fall_from", SnapshotField.Kind.Length),
            new SnapshotField.Row("jumped", SnapshotField.Kind.Bool),
            new SnapshotField.Row("action", SnapshotField.Kind.Int),
            new SnapshotField.Row("action_ticks", SnapshotField.Kind.Int),
            new SnapshotField.Row("shove_spent", SnapshotField.Kind.Bool),
            new SnapshotField.Row("shove_facing", SnapshotField.Kind.Angle),
            new SnapshotField.Row("charge", SnapshotField.Kind.Int),
            new SnapshotField.Row("bracing", SnapshotField.Kind.Bool),
            new SnapshotField.Row("stamina", SnapshotField.Kind.Amount),
            new SnapshotField.Row("stamina_wait", SnapshotField.Kind.Int),
            new SnapshotField.Row("exhausted", SnapshotField.Kind.Bool),
            new SnapshotField.Row("stagger_ticks", SnapshotField.Kind.Int, key: "stagger"),
            new SnapshotField.Row("hitstop", SnapshotField.Kind.Int),
            new SnapshotField.Row("held_vel", SnapshotField.Kind.Speeds),
            new SnapshotField.Row("cold", SnapshotField.Kind.Amount),
            new SnapshotField.Row("breath", SnapshotField.Kind.Amount),
            new SnapshotField.Row("wet_ticks", SnapshotField.Kind.Int),
            new SnapshotField.Row("shoves", SnapshotField.Kind.Int),
            new SnapshotField.Row("climb_left", SnapshotField.Kind.Int, key: "climb"),
            new SnapshotField.Row("climb_to", SnapshotField.Kind.Lengths),
            new SnapshotField.Row("last_hit_by", SnapshotField.Kind.Int),
            new SnapshotField.Row("last_hit_at", SnapshotField.Kind.Int),
            new SnapshotField.Row("last_hit_crate", SnapshotField.Kind.Int),
            new SnapshotField.Row("staggered_at", SnapshotField.Kind.Int),
            new SnapshotField.Row("bonuses", SnapshotField.Kind.Ints),
            new SnapshotField.Row("prev_buttons", SnapshotField.Kind.Int),
            new SnapshotField.Row("last_input", SnapshotField.Kind.Ints),
            new SnapshotField.Row("hang", SnapshotField.Kind.Int),
            new SnapshotField.Row("scrambling", SnapshotField.Kind.Bool),
        };

        /// <summary>
        /// The seat's entry in a snapshot, made as long as its table at once: one is made for
        /// every seat at every tick.
        /// </summary>
        public Dictionary<string, object> ToDict()
        {
            return new Dictionary<string, object>(Fields.Count)
            {
                { "seat", Seat },
                { "piece", Piece },
                { "out", IsOut() },
                { "place", Place },
                { "out_tick", OutTick },
                { "out_cause", (int)OutCause },
                { "pos", Pos },
                { "vel", Vel },
                { "facing", Facing },
                { "surface", Surface },
                { "state", (int)Body },
                { "fall_from", FallFrom },
                { "jumped", Jumped },
                { "action", (int)Action },
                { "action_ticks", ActionTicks },
                { "shove_spent", ShoveSpent },
                { "shove_facing", ShoveFacing },
                { "charge", Charge },
                { "bracing", Bracing },
                { "stamina", Stamina },
                { "stamina_wait", StaminaWait },
                { "exhausted", Exhausted },
                { "stagger", StaggerTicks },
                { "hitstop", Hitstop },
                { "held_vel", HeldVel },
                { "cold", Cold },
                { "breath", Breath },
                { "wet_ticks", WetTicks },
                { "shoves", Shoves },
                { "climb", ClimbLeft },
                { "climb_to", ClimbTo },
                { "last_hit_by", LastHitBy },
                { "last_hit_at", LastHitAt },
                { "last_hit_crate", LastHitCrate },
                { "staggered_at", StaggeredAt },
                { "bonuses", new List<int>(Bonuses) },
                { "prev_buttons", PrevButtons },
                { "last_input", new List<int> { LastMove.X, LastMove.Y, LastLook, LastButtons } },
                { "hang", Hang },
                { "scrambling", Scrambling },
            };
        }

        public static PlayerState FromDict(Dictionary<string, object> entry)
        {
            PlayerState player = new PlayerState((int)entry["seat"]);
            player.Piece = (int)entry["piece"];
            player.Place = (int)entry["place"];
            player.OutTick = (int)entry["out_tick"];
            player.OutCause = (Cause)(int)entry["out_cause"];
            player.Pos = (Vec3)entry["pos"];
            player.Vel = (Vec3)entry["vel"];
            player.Facing = (double)entry["facing"];
            player.Surface = (int)entry["surface"];
            player.Body = (PlayerBody)(int)entry["state"];
            player.FallFrom = (double)entry["fall_from"];
            player.Jumped = (bool)entry["jumped"];
            player.Action = (PlayerAction)(int)entry["action"];
            player.ActionTicks = (int)entry["action_ticks"];
            player.ShoveSpent = (bool)entry["shove_spent"];
            player.ShoveFacing = (double)entry["shove_facing"];
            player.Charge = (int)entry["charge"];
            player.Bracing = (bool)entry["bracing"];
            player.Stamina = (double)entry["stamina"];
            player.StaminaWait = (int)entry["stamina_wait"];
            player.Exhausted = (bool)entry["exhausted"];
            player.StaggerTicks = (int)entry["stagger"];
            player.Hitstop = (int)entry["hitstop"];
            player.HeldVel = (Vec3)entry["held_vel"];
            player.Cold = (double)entry["cold"];
            player.Breath = (double)entry["breath"];
            player.WetTicks = (int)entry["wet_ticks"];
            player.Shoves = (int)entry["shoves"];
            player.ClimbLeft = (int)entry["climb"];
            player.ClimbTo = (Vec3)entry["climb_to"];
            player.LastHitBy = (int)entry["last_hit_by"];
            player.LastHitAt = (int)entry["last_hit_at"];
            player.LastHitCrate = (int)entry["last_hit_crate"];
            player.StaggeredAt = (int)entry["staggered_at"];
            player.Bonuses = new List<int>((List<int>)entry["bonuses"]);
            player.PrevButtons = (int)entry["prev_buttons"];
            List<int> lastInput = (List<int>)entry["last_input"];
            player.LastMove = new Vec2i(lastInput[0], lastInput[1]);
            player.LastLook = lastInput[2];
            player.LastButtons = lastInput[3];
            player.Hang = (int)entry["hang"];
            player.Scrambling = (bool)entry["scrambling"];
            return player;
        }
    }
}
