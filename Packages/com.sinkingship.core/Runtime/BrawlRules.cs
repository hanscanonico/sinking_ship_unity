using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core
{
    /// <summary>
    /// The brawl's tuning (§6), authored in seconds, metres and degrees; the numbers
    /// live in Data/rules/brawl.json. Durations are converted to ticks once per match
    /// by Ticks; nothing here is read as a clock.
    ///
    /// Its numbers only, as the Godot game's BrawlRules declares them: what it works out
    /// of them (fastest_speed, pulls_at, idle_slide, wet_angle, head_height,
    /// swim_depth_of, height_at, height_on, headroom, headroom_on, problems) comes with
    /// the bodies that ask it.
    /// </summary>
    public sealed class BrawlRules
    {
        public const string RulesPath = "rules/brawl.json";

        public double WalkSpeed;
        public double GroundAccel;
        public double GroundFriction;
        public double BodyRadius;
        /// <summary>
        /// How much less room than its width a body takes where walls and railings press it from
        /// both sides, in metres all told: through a gap that much narrower than itself it still
        /// squeezes, pressed into both; one narrower still it does not get into, and stands at its
        /// mouth (Movement, #591). The narrowest flights on the Titanic's plates, 0.75 m between
        /// their walls, take a body 0.8 m wide, as her crew took them; the 0.72 m strip beside C
        /// deck's stair head and E deck's 0.595 m pocket beside ramp 38 do not.
        /// </summary>
        public double BodyGive;

        public double BodyHeight;
        public double Gravity;
        /// <summary>
        /// How much of the speed two bodies meet at they part with, along the line between
        /// them, as bodies of one mass do (§6: a fast body hitting another hands over part of
        /// its speed); 0 sends them on together, 1 bounces them apart as fast. 0…1.
        /// </summary>
        public double BodyRestitution;

        /// <summary>
        /// A staggered body running into one still on its feet this fast or faster — the two
        /// meeting so, and it of itself — bowls it over: staggered as by a shove, and credited
        /// to whatever sent the first — shoving into a crowd is a bowling ball (§6, est.). A
        /// walk never does: only a body that has lost its footing bowls, and only one on its
        /// feet is bowled.
        /// </summary>
        public double BodyImpactSpeed;

        public double ShoveWindup;
        public double ShoveActive;
        public double ShoveRecovery;
        /// <summary>How far beyond the two bodies' edges a shove reaches, in metres.</summary>
        public double ShoveReach;

        /// <summary>Half-angle of the cone a shove lands in.</summary>
        public double ShoveConeDeg;

        /// <summary>Half-angle of the cone facing snaps to a target in, at windup start.</summary>
        public double AutoaimConeDeg;

        public double Knockback;
        /// <summary>Knockback on a body that is already staggered is multiplied by this.</summary>
        public double RestaggerMult;

        /// <summary>
        /// The speed a shover rocks back at when its shove lands, once however many bodies
        /// it lands on.
        /// </summary>
        public double Recoil;

        public double Stagger;
        /// <summary>
        /// Seconds from a shove staggering a body within which another, once that stagger has run
        /// out, pushes it but does not stagger it again, nor take the shove it readies (#776): backed
        /// into a corner, it gets a moment to shove back. More than stagger.
        /// </summary>
        public double StaggerGuard;

        /// <summary>How long a landed quick shove freezes its shover and its target (D12).</summary>
        public double Hitstop;

        /// <summary>A full charge's hit-stop; a charge let go sooner stops between hitstop and this.</summary>
        public double HitstopCharged;

        /// <summary>The hit-stop of a shove a front brace takes the edge off: short, a clang.</summary>
        public double HitstopBraced;

        /// <summary>Friction while staggered, in m/s².</summary>
        public double StaggerFriction;

        /// <summary>How far beyond a body's and a prop's edges a Grab press reaches, in metres (#273).</summary>
        public double GrabReach;

        /// <summary>Half-angle of the cone around its facing a Grab press takes a prop in.</summary>
        public double GrabConeDeg;

        /// <summary>The combined deck slope a body standing idle holds at; past it, the deck pulls.</summary>
        public double GripAngleDeg;

        /// <summary>Friction on an idle body sliding past the grip angle, in m/s².</summary>
        public double SlideFriction;

        /// <summary>Crossing a railing at this speed or faster tips a body over it.</summary>
        public double VaultSpeed;

        /// <summary>The upward speed a body tips over a railing with.</summary>
        public double VaultLift;

        /// <summary>How high a railing stands above its platform.</summary>
        public double RailingHeight;

        /// <summary>
        /// A face tilted further than this from level is no floor (§5b.3, SH32): between it and
        /// the angle where the face beside it becomes one, nobody walks.
        /// </summary>
        public double StandLimitDeg;

        /// <summary>
        /// In that band a brace holds its body where it is up to this tilt; anyone else slides
        /// into the corner (D8, est.).
        /// </summary>
        public double BraceHoldsTo;

        /// <summary>
        /// The share of its dry friction a sole keeps on a wet deck, 0…1: the grip angle and the
        /// stand limit hold in water as wet_angle has them (#620; est. 0.6, wet over dry floors in
        /// slip-resistance testing, 0.5–0.7).
        /// </summary>
        public double WetGrip;

        /// <summary>The most a body steps up or down without a ramp; a drop deeper than this is a fall.</summary>
        public double StepHeight;

        /// <summary>Seconds of stagger on landing, per metre fallen.</summary>
        public double FallStaggerPerM;

        /// <summary>
        /// How high a jump lifts the feet above where it left the ground, in metres: onto
        /// a hatch, never over a railing — but for a seat whose bonus jumps higher (High jump,
        /// BonusKind.jump_height).
        /// </summary>
        public double JumpHeight;

        /// <summary>The share of ground_accel a jumper steers with in the air; 0…1.</summary>
        public double AirControl;

        /// <summary>Stamina a jump spends as it leaves the ground; a jump needs this much to start.</summary>
        public double JumpCost;

        /// <summary>
        /// How tall a body is in a crawl space — where the headroom over its floor is less
        /// than body_height — in metres; a floor with less headroom than this takes no body.
        /// Low enough for the steamer's double bottom, about a metre deep, to take a crawler.
        /// </summary>
        public double CrawlHeight;

        /// <summary>A crawler's pace, in m/s: on hands and knees, slower than a swimmer.</summary>
        public double CrawlSpeed;

        /// <summary>
        /// The share of a shove's knockback a brace takes off, when the shove comes into
        /// its front arc and is not a full charge; 0…1.
        /// </summary>
        public double BraceReduction;

        /// <summary>Half-angle of a brace's front arc, around its facing.</summary>
        public double BraceArcDeg;

        /// <summary>Stamina a brace spends per second.</summary>
        public double BraceDrain;

        /// <summary>Holding shove this long, from the press, turns it into a charge.</summary>
        public double ChargeThreshold;

        /// <summary>Held this long, from the press, a charge is full.</summary>
        public double ChargeFull;

        /// <summary>A full charge's knockback; a charge released sooner sends between knockback and this.</summary>
        public double ChargedKnockback;

        /// <summary>The most a charging body walks at, in m/s.</summary>
        public double ChargeWalk;

        /// <summary>Stamina a charged shove spends on release; a charge needs this much to start.</summary>
        public double ChargeCost;

        public double StaminaMax;
        /// <summary>Stamina regained per second, once the regen delay has passed.</summary>
        public double StaminaRegen;

        /// <summary>Seconds after spending before stamina starts to come back.</summary>
        public double StaminaRegenDelay;

        /// <summary>How fast a swimmer moves, in m/s.</summary>
        public double SwimSpeed;

        /// <summary>How far under the sea a floating swimmer's feet hang: its eye rides just above.</summary>
        public double SwimDepth;

        /// <summary>
        /// How hard the water slows a body that drops into it, in m/s²: a fall in dunks
        /// it under before it floats back up.
        /// </summary>
        public double DunkDrag;

        /// <summary>
        /// The deepest a fall dunks a body, in metres under where it meets the water, however
        /// high it fell from: the water takes at once any speed past what dunk_drag stops
        /// within this, as it does from a height. A fall from a low deck stops short of it.
        /// </summary>
        public double DunkDepth;

        /// <summary>The speed the water floats a dunked body back up at, in m/s.</summary>
        public double FloatSpeed;

        /// <summary>Water shallower than this over the feet is wading, not swimming.</summary>
        public double WadeDepth;

        /// <summary>
        /// A swimmer finds its feet where the water over the bottom is shallower than this:
        /// below wade_depth, so that a body at the waterline does not flicker between the two.
        /// </summary>
        public double StandDepth;

        /// <summary>The fastest a body wades, in m/s: in a film of water over its floor.</summary>
        public double WadeSpeed;

        /// <summary>
        /// The fastest a body wades in water wade_depth deep, in m/s: the cap eases from
        /// wade_speed to this as the water over the floor deepens. At most wade_speed.
        /// </summary>
        public double WadeSpeedDeep;

        /// <summary>
        /// Moving water (Currents, #616): an opening passing less than this, in m³ a second,
        /// moves nothing a body feels (est. 0.05).
        /// </summary>
        public double CurrentLeastFlow;

        /// <summary>How far from an opening its current is felt, in metres (est. 8).</summary>
        public double CurrentReach;

        /// <summary>A current slower than this, in m/s, is none (est. 0.1).</summary>
        public double CurrentLeast;

        /// <summary>
        /// The share of the current a wader's walk is pushed by in water wade_depth deep, less in
        /// shallower; 0…1 (est. a half).
        /// </summary>
        public double CurrentWadeShare;

        /// <summary>
        /// The depth times the current's speed, in m²/s, that sweeps a wader off its feet into
        /// the water: the flood-safety limit for an adult (est. 0.6; Jonkman &amp; Penning-Rowsell
        /// 2008, RESCDAM 2000 0.64–1.26, Abt et al. 1989).
        /// </summary>
        public double ToppleHv;

        /// <summary>
        /// Falling water (Falls, #631): the push, in newtons, of a pour landing on a body that
        /// knocks it off its feet — about what makes a standing adult step (est. 350, from
        /// crowd-force and hose-reaction figures).
        /// </summary>
        public double PourTopple;

        /// <summary>
        /// Air going free (Falls, #631): how long, in seconds, a pocket's air blows out of the
        /// opening it leaves by (est. 0.6); how far from it, in metres, a swimmer is blown clear
        /// (est. 3); how fast at its mouth, in m/s (est. 4); and the air, in m³ at the
        /// atmosphere's pressure, that blows that hard — less blows less (est. 50).
        /// </summary>
        public double BlastTime;

        public double BlastReach;
        public double BlastSpeed;
        public double BlastFullAir;
        /// <summary>
        /// Seconds a full breath holds with a swimmer's head under the water (#861): the cold is
        /// the water's on its body, the breath the air it has not got — under a deck with no air
        /// over the water, or dunked by a dive or a pour.
        /// </summary>
        public double BreathMeter;

        /// <summary>Seconds of breath regained per second with its head in the air.</summary>
        public double BreathRegen;

        /// <summary>Seconds of swimming a full cold meter holds.</summary>
        public double ColdMeter;

        /// <summary>Seconds of the cold meter regained per second out of the sea.</summary>
        public double ColdRegen;

        /// <summary>
        /// The share of the open water's rate the cold meter drains at while a swimmer's head is
        /// in trapped air — a pocket under a ceiling, out of the open sea's wind and swell (Q22,
        /// est. a half: the 8 s meter lasts 16 s there). It never refills while swimming, so
        /// every match still ends.
        /// </summary>
        public double PocketColdRate;

        /// <summary>The highest a ledge may stand above the sea for a swimmer to climb onto it.</summary>
        public double ClimbReach;

        /// <summary>How long a climb out takes.</summary>
        public double ClimbTime;

        /// <summary>
        /// How fast a swimmer goes up a ladder, in m/s; a ladder's climb never takes less
        /// than climb_time.
        /// </summary>
        public double LadderSpeed;

        /// <summary>Seconds off the cold meter for a climber shoved back in.</summary>
        public double ClimbPenalty;

        /// <summary>
        /// A shove that lands this long or longer before its target goes into the sea is
        /// not credited with its going out.
        /// </summary>
        public double CreditWindow;

        /// <summary>A brawler's mass in kilograms, what a crate's (ShipProp.mass) is weighed against.</summary>
        public double BodyMass;

        /// <summary>
        /// A crate closing on a brawler this fast or faster staggers it and knocks it back;
        /// slower, it pushes it.
        /// </summary>
        public double CrateImpactSpeed;

        /// <summary>
        /// How much of the closing speed a crate and a brawler it staggers part with; 0…1. A
        /// push shares the speed, as with none.
        /// </summary>
        public double CrateRestitution;

        /// <summary>
        /// The least a crate at crate_impact_speed or more sends a brawler at, in m/s: a laden
        /// crate bowls a body over as a shove does, however slow it came.
        /// </summary>
        public double CrateKnockback;

        /// <summary>
        /// The share of a crate's knockback a brace takes off when the crate comes into its
        /// front arc; 0…1. Cargo is not a person: a braced body is still staggered.
        /// </summary>
        public double CrateBraceReduction;

        /// <summary>The hits a railing span takes before it breaks and holds nothing.</summary>
        public double RailingHp;

        /// <summary>A crate crossing a railing span this fast or faster damages it by crate_damage.</summary>
        public double RailingBreakSpeed;

        /// <summary>What a vault over a span takes off it.</summary>
        public double VaultDamage;

        /// <summary>What a crate at railing_break_speed or more takes off a span.</summary>
        public double CrateDamage;

        /// <summary>
        /// How deep a crate the water has lifted off its floor rides in it, in metres: it
        /// floats with its underside this far under its cell's water. Below every crate's
        /// height (MatchConfig).
        /// </summary>
        public double CrateDraft;

        /// <summary>
        /// How deep the water over a cargo crate's underside stands as it lifts it off its floor,
        /// in metres (PropKind.lift): its own, not wade_depth, so how deep a body wades moves no
        /// crate (#800).
        /// </summary>
        public double CrateLiftDepth;

        /// <summary>
        /// The share of its planar speed a floating crate keeps from tick to tick; 0…1, above
        /// 0. Near 1 the water drags little: a shove or a body's push sends one afloat farther
        /// than one standing.
        /// </summary>
        public double CrateFloatDrag;

        /// <summary>
        /// The share of the deck-plane pull of gravity — the slope a heel and a trim make —
        /// that carries a floating crate toward her low side, as her water runs there: no grip
        /// angle holds it, and on an even keel there is none. 0…1, above 0.
        /// </summary>
        public double CrateFloatPull;

        /// <summary>
        /// How deep the water over a floating crate's floor may stand where nothing roofs it
        /// before the sea sweeps it away, in metres: more than crate_lift_depth, which lifts it.
        /// </summary>
        public double CrateAdriftDepth;

        /// <summary>
        /// How far short of the depth that lifted it the water over a floating crate's floor
        /// must fall before it is set down again, in metres: one afloat where the water stands
        /// at that very depth stays afloat as the water wavers, rather than standing and
        /// lifting by turns. Less than crate_lift_depth.
        /// </summary>
        public double CrateAgroundSlack;

        /// <summary>
        /// A falling funnel landing on a body (Hazards, SH31): the speed it sends it out of the
        /// strip it lands across, in m/s, and the seconds it is staggered — knocked down; no
        /// brace takes anything off a funnel.
        /// </summary>
        public double StruckKnockback;

        public double StruckStagger;

        /// <summary>The rules in the Data folder at a path.</summary>
        public static BrawlRules LoadDefault(string dataRoot)
        {
            string file = Path.Combine(dataRoot, RulesPath);
            return RulesLoaders.ReadBrawlRules(Json.Parse(File.ReadAllText(file)), RulesPath);
        }
    }
}
