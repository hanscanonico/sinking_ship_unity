using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core
{
    /// <summary>
    /// The brawl's tuning (§6), authored in seconds, metres and degrees; the numbers
    /// live in Data/rules/brawl.json. Durations are converted to ticks once per match
    /// by Ticks; nothing here is read as a clock.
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

        /// <summary>
        /// A tick that moves a body further than FastRadii of its radius, any way, falls too,
        /// goes fine (the Rust game's ADR 0110): cut into steps of at most FineStep of its radius,
        /// each meeting what holds it, so no speed passes a wall, a floor, a deck's edge, a box's
        /// corner or a railing. The reference had no fine steps: infinite where its data has none.
        /// </summary>
        public double FastRadii = double.PositiveInfinity;

        public double FineStep = 0.25;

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
        /// Whether bodies scramble up steep faces and catch railings and deck edges at all (the
        /// Rust game's ADR 0106): on in the game's data; the reference's has none of it, so the
        /// tests held to the Godot game play without (TestData.AsReference turns it off too).
        /// </summary>
        public bool ScrambleAndHang;

        /// <summary>
        /// Scrambling: past the stand limit and up to the brace's hold, a body holding Grab goes
        /// the way it walks on hands and feet, at scramble_pace_low (m/s) by the stand limit easing
        /// to scramble_pace_high by the hold, spending scramble_drain of stamina a second.
        /// </summary>
        public double ScramblePaceLow;

        public double ScramblePaceHigh;
        public double ScrambleDrain;

        /// <summary>
        /// Hanging: a body falling, or sliding hang_slide (m/s) or faster, catches a railing or an
        /// open deck edge hang_reach past its circle and over its head at a Grab press, goes hand
        /// over hand at hang_speed (m/s) and spends hang_drain of stamina a second: run dry, it lets go.
        /// </summary>
        public double HangSlide;

        public double HangReach;
        public double HangSpeed;
        public double HangDrain;

        /// <summary>
        /// A body hanging off her pulls itself up onto the deck once its stick is pressed at least
        /// pull_up_press of the way, within pull_up_onto (a cosine) of the way onto it; both 0…1.
        /// </summary>
        public double PullUpPress;

        public double PullUpOnto;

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

        /// <summary>A copy of the rules, for a match or a test to change without changing the loaded ones.</summary>
        public BrawlRules Copy()
        {
            return (BrawlRules)MemberwiseClone();
        }

        /// <summary>
        /// The fastest these rules move anything across her deck — a walk, a vault, a shove's
        /// knockback, quick or charged, a crate's: what the online prediction takes another body
        /// or a crate to come at, at most (ContactWatch, R7). No bonus gives a speed as fast
        /// (BonusKind.Problems).
        /// </summary>
        public double FastestSpeed()
        {
            return SimMath.Max(
                SimMath.Max(WalkSpeed, VaultSpeed),
                SimMath.Max(ChargedKnockback, SimMath.Max(Knockback, CrateKnockback)));
        }

        /// <summary>
        /// Whether a deck tilted so pulls a body standing idle on it harder than slide_friction
        /// holds it back. A grip angle must be one where it does, or a body past it would hold
        /// all the same — theirs (Problems), and any a bonus gives (BonusKind.Problems).
        /// </summary>
        public bool PullsAt(double slopeDeg)
        {
            return IdleSlide(slopeDeg) > 0.0;
        }

        /// <summary>
        /// How fast a deck tilted so speeds up a body sliding idle on it, in m/s²: its pull less
        /// slide_friction (Movement), none where slide_friction holds it.
        /// </summary>
        public double IdleSlide(double slopeDeg)
        {
            return SimMath.Max((Gravity * SimMath.Sin(SimMath.DegToRad(slopeDeg))) - SlideFriction, 0.0);
        }

        /// <summary>
        /// The slope a body holding to an angle on a dry deck — a grip angle or a stand limit,
        /// its seat's — holds to with water so deep over its floor (#620): its friction, the
        /// angle's tangent, times wet_grip for its wet soles, less the share of its weight the
        /// water carries, depth over body_height. Dry, the angle itself.
        /// </summary>
        public double WetAngle(double angleDeg, double depth)
        {
            if (depth <= 0.0)
            {
                return angleDeg;
            }

            double buoyed = SimMath.Clamp(depth / BodyHeight, 0.0, 1.0);
            return SimMath.RadToDeg(SimMath.Atan(SimMath.Tan(SimMath.DegToRad(angleDeg)) * WetGrip * (1.0 - buoyed)));
        }

        /// <summary>
        /// How far over its feet a swimmer's head is reckoned, for whether it is in trapped air
        /// (Q22): halfway from the waterline it floats at, swim_depth, to the top of its head —
        /// of a body so tall, so a crawler's as much lower as it is (SwimDepthOf).
        /// </summary>
        public double HeadHeight()
        {
            return HeadHeight(BodyHeight);
        }

        public double HeadHeight(double height)
        {
            return Shrunk((SwimDepth + BodyHeight) * 0.5, height);
        }

        /// <summary>
        /// How far under the water a swimmer so tall floats: swim_depth standing, and a crawler
        /// as low for its height — its head rides above the water in a space too low to stand in.
        /// </summary>
        public double SwimDepthOf()
        {
            return SwimDepthOf(BodyHeight);
        }

        public double SwimDepthOf(double height)
        {
            return Shrunk(SwimDepth, height);
        }

        /// <summary>A length of a standing body, on a body so tall: itself standing.</summary>
        private double Shrunk(double length, double height)
        {
            if (height >= BodyHeight)
            {
                return length;
            }

            return length * height / BodyHeight;
        }

        /// <summary>
        /// How tall a body with its feet at a point is: crawl_height in a crawl space, where the
        /// headroom over its floor is less than body_height — crawling follows from where a body
        /// is, never from a button (D3) — and body_height anywhere else.
        /// </summary>
        public double HeightAt(Surfaces surfaces, Vec3 feet)
        {
            return HeightOn(surfaces, feet, surfaces.Landing(feet));
        }

        /// <summary>
        /// HeightAt for a body whose landing — surfaces.Landing(feet) — is ground, found
        /// already: the same answer without asking for it twice.
        /// </summary>
        public double HeightOn(Surfaces surfaces, Vec3 feet, int ground)
        {
            if (HeadroomOn(surfaces, feet, ground) < BodyHeight)
            {
                return CrawlHeight;
            }

            return BodyHeight;
        }

        /// <summary>
        /// The headroom over a body with its feet at a point, as the surfaces have her: from its
        /// floor — the deck or stair under it; a blocker's top or a crate's lid stands on one
        /// (Surfaces.Footing) and is no floor of its own, so a swimmer over a boiler is in its
        /// room's water — up to the lowest underside more than step_height over its feet
        /// (Surfaces.Ceiling). Infinite with nothing over it, or nothing under.
        /// </summary>
        public double Headroom(Surfaces surfaces, Vec3 feet)
        {
            return HeadroomOn(surfaces, feet, surfaces.Landing(feet));
        }

        /// <summary>Headroom for a body whose landing — surfaces.Landing(feet) — is ground, found already.</summary>
        public double HeadroomOn(Surfaces surfaces, Vec3 feet, int ground)
        {
            if (ground != Surfaces.None)
            {
                ground = surfaces.Footing(ground);
            }

            if (ground == Surfaces.None)
            {
                return double.PositiveInfinity;
            }

            return surfaces.Ceiling(feet, StepHeight) - surfaces.HeightAt(ground, feet);
        }

        /// <summary>
        /// Every reason these numbers cannot run a match; empty when they can. The Godot game
        /// reads each field by its name; here each is written beside it.
        /// </summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            foreach ((string field, double value) in new[]
            {
                ("walk_speed", WalkSpeed),
                ("ground_accel", GroundAccel),
                ("ground_friction", GroundFriction),
                ("body_radius", BodyRadius),
                ("body_give", BodyGive),
                ("fast_radii", FastRadii),
                ("fine_step", FineStep),
                ("body_height", BodyHeight),
                ("gravity", Gravity),
                ("body_impact_speed", BodyImpactSpeed),
                ("shove_windup", ShoveWindup),
                ("shove_active", ShoveActive),
                ("shove_reach", ShoveReach),
                ("grab_reach", GrabReach),
                ("knockback", Knockback),
                ("stagger", Stagger),
                ("stagger_guard", StaggerGuard),
                ("stagger_friction", StaggerFriction),
                ("slide_friction", SlideFriction),
                ("vault_speed", VaultSpeed),
                ("railing_height", RailingHeight),
                ("step_height", StepHeight),
                ("brace_drain", BraceDrain),
                ("charge_threshold", ChargeThreshold),
                ("charge_walk", ChargeWalk),
                ("stamina_max", StaminaMax),
                ("stamina_regen", StaminaRegen),
                ("jump_height", JumpHeight),
                ("crawl_height", CrawlHeight),
                ("crawl_speed", CrawlSpeed),
                ("swim_speed", SwimSpeed),
                ("swim_depth", SwimDepth),
                ("dunk_drag", DunkDrag),
                ("dunk_depth", DunkDepth),
                ("float_speed", FloatSpeed),
                ("wade_depth", WadeDepth),
                ("stand_depth", StandDepth),
                ("wade_speed", WadeSpeed),
                ("wade_speed_deep", WadeSpeedDeep),
                ("current_reach", CurrentReach),
                ("topple_hv", ToppleHv),
                ("pour_topple", PourTopple),
                ("blast_time", BlastTime),
                ("blast_reach", BlastReach),
                ("blast_speed", BlastSpeed),
                ("blast_full_air", BlastFullAir),
                ("breath_meter", BreathMeter),
                ("breath_regen", BreathRegen),
                ("cold_meter", ColdMeter),
                ("cold_regen", ColdRegen),
                ("pocket_cold_rate", PocketColdRate),
                ("climb_reach", ClimbReach),
                ("climb_time", ClimbTime),
                ("ladder_speed", LadderSpeed),
                ("body_mass", BodyMass),
                ("crate_impact_speed", CrateImpactSpeed),
                ("crate_knockback", CrateKnockback),
                ("railing_hp", RailingHp),
                ("railing_break_speed", RailingBreakSpeed),
                ("crate_draft", CrateDraft),
                ("crate_lift_depth", CrateLiftDepth),
                ("crate_float_drag", CrateFloatDrag),
                ("crate_float_pull", CrateFloatPull),
                ("crate_adrift_depth", CrateAdriftDepth),
                ("crate_aground_slack", CrateAgroundSlack),
                ("struck_knockback", StruckKnockback),
                ("struck_stagger", StruckStagger),
            })
            {
                if (value <= 0.0)
                {
                    found.Add("brawl rules: " + field + " must be positive");
                }
            }

            foreach ((string field, double value) in new[]
            {
                ("shove_recovery", ShoveRecovery),
                ("recoil", Recoil),
                ("vault_lift", VaultLift),
                ("fall_stagger_per_m", FallStaggerPerM),
                ("charge_cost", ChargeCost),
                ("stamina_regen_delay", StaminaRegenDelay),
                ("hitstop", Hitstop),
                ("hitstop_braced", HitstopBraced),
                ("jump_cost", JumpCost),
                ("climb_penalty", ClimbPenalty),
                ("credit_window", CreditWindow),
                ("vault_damage", VaultDamage),
                ("crate_damage", CrateDamage),
                ("current_least_flow", CurrentLeastFlow),
                ("current_least", CurrentLeast),
            })
            {
                if (value < 0.0)
                {
                    found.Add("brawl rules: " + field + " must not be negative");
                }
            }

            foreach ((string field, double value) in new[]
            {
                ("shove_cone_deg", ShoveConeDeg),
                ("autoaim_cone_deg", AutoaimConeDeg),
                ("grab_cone_deg", GrabConeDeg),
                ("brace_arc_deg", BraceArcDeg),
            })
            {
                if (value < 0.0 || value > 180.0)
                {
                    found.Add("brawl rules: " + field + " must be within 0…180");
                }
            }

            if (RestaggerMult < 1.0)
            {
                found.Add("brawl rules: restagger_mult must be at least 1");
            }

            if (GripAngleDeg <= 0.0 || GripAngleDeg >= 90.0)
            {
                found.Add("brawl rules: grip_angle_deg must be within 0…90");
            }
            else if (!PullsAt(GripAngleDeg))
            {
                found.Add("brawl rules: slide_friction must be below the pull at the grip angle");
            }

            if (StandLimitDeg <= GripAngleDeg || BraceHoldsTo < StandLimitDeg)
            {
                found.Add("brawl rules: the grip angle, stand limit and brace's hold must rise");
            }
            else if (BraceHoldsTo >= 90.0)
            {
                found.Add("brawl rules: brace_holds_to must be under 90");
            }

            if (StepHeight >= BodyHeight)
            {
                found.Add("brawl rules: step_height must be below body_height");
            }

            if (CrawlHeight >= BodyHeight)
            {
                found.Add("brawl rules: crawl_height must be below body_height");
            }

            if (BraceReduction < 0.0 || BraceReduction > 1.0)
            {
                found.Add("brawl rules: brace_reduction must be within 0…1");
            }

            foreach ((string field, double value) in new[]
            {
                ("air_control", AirControl),
                ("body_restitution", BodyRestitution),
                ("crate_restitution", CrateRestitution),
                ("crate_brace_reduction", CrateBraceReduction),
                ("current_wade_share", CurrentWadeShare),
                ("wet_grip", WetGrip),
            })
            {
                if (value < 0.0 || value > 1.0)
                {
                    found.Add("brawl rules: " + field + " must be within 0…1");
                }
            }

            // A railing must hold a jumper, so a perch keeps its defence: only the seat that took High
            // jump, by its kind's jump (BonusKind), gives that up.
            if (JumpHeight >= RailingHeight)
            {
                found.Add("brawl rules: jump_height must be below railing_height");
            }

            // Compared in ticks, as the sim counts them: a threshold that rounds onto the
            // windup would make every held tap a charge.
            int thresholdTicks = Ticks.FromSeconds(ChargeThreshold);
            if (thresholdTicks <= Ticks.FromSeconds(ShoveWindup))
            {
                found.Add("brawl rules: charge_threshold must be more ticks than shove_windup");
            }

            if (Ticks.FromSeconds(ChargeFull) <= thresholdTicks)
            {
                found.Add("brawl rules: charge_full must be more ticks than charge_threshold");
            }

            if (ChargedKnockback < Knockback)
            {
                found.Add("brawl rules: charged_knockback must be at least knockback");
            }

            if (HitstopCharged < Hitstop)
            {
                found.Add("brawl rules: hitstop_charged must be at least hitstop");
            }

            if (ChargeWalk > WalkSpeed)
            {
                found.Add("brawl rules: charge_walk must not exceed walk_speed");
            }

            if (ChargeCost > StaminaMax)
            {
                found.Add("brawl rules: charge_cost must not exceed stamina_max");
            }

            if (JumpCost > StaminaMax)
            {
                found.Add("brawl rules: jump_cost must not exceed stamina_max");
            }

            // A swimmer's head rides above the sea, and wading is shallower than swimming.
            if (SwimDepth >= BodyHeight)
            {
                found.Add("brawl rules: swim_depth must be below body_height");
            }

            if (WadeDepth >= SwimDepth)
            {
                found.Add("brawl rules: wade_depth must be below swim_depth");
            }

            if (StandDepth > WadeDepth)
            {
                found.Add("brawl rules: stand_depth must not exceed wade_depth");
            }

            if (PocketColdRate > 1.0)
            {
                found.Add("brawl rules: pocket_cold_rate must not exceed the open water's 1");
            }

            if (StaggerGuard <= Stagger)
            {
                found.Add("brawl rules: stagger_guard must be more than stagger");
            }

            if (WadeSpeed > WalkSpeed)
            {
                found.Add("brawl rules: wade_speed must not exceed walk_speed");
            }

            if (WadeSpeedDeep > WadeSpeed)
            {
                found.Add("brawl rules: wade_speed_deep must not exceed wade_speed");
            }

            if (CrawlSpeed > WalkSpeed)
            {
                found.Add("brawl rules: crawl_speed must not exceed walk_speed");
            }

            if (CrateFloatDrag > 1.0)
            {
                found.Add("brawl rules: crate_float_drag must not exceed 1");
            }

            if (CrateFloatPull > 1.0)
            {
                found.Add("brawl rules: crate_float_pull must not exceed 1");
            }

            if (CrateAdriftDepth <= CrateLiftDepth)
            {
                found.Add("brawl rules: crate_adrift_depth must be more than crate_lift_depth");
            }

            if (CrateAgroundSlack >= CrateLiftDepth)
            {
                found.Add("brawl rules: crate_aground_slack must be less than crate_lift_depth");
            }

            if (FineStep * BodyRadius >= BodyRadius - BodyGive)
            {
                found.Add("brawl rules: fine_step must be under a radius less body_give");
            }

            if (ScrambleAndHang)
            {
                ScrambleAndHangProblems(found);
            }

            return found;
        }

        /// <summary>
        /// Scrambling's and hanging's numbers, asked only of rules that play them: the reference's
        /// have none.
        /// </summary>
        private void ScrambleAndHangProblems(List<string> found)
        {
            foreach ((string field, double value) in new[]
            {
                ("scramble_pace_low", ScramblePaceLow),
                ("scramble_pace_high", ScramblePaceHigh),
                ("hang_slide", HangSlide),
                ("hang_reach", HangReach),
                ("hang_speed", HangSpeed),
            })
            {
                if (value <= 0.0)
                {
                    found.Add("brawl rules: " + field + " must be positive");
                }
            }

            foreach ((string field, double value) in new[]
            {
                ("scramble_drain", ScrambleDrain),
                ("hang_drain", HangDrain),
            })
            {
                if (value < 0.0)
                {
                    found.Add("brawl rules: " + field + " must not be negative");
                }
            }

            if (ScramblePaceHigh > ScramblePaceLow || ScramblePaceLow > WalkSpeed)
            {
                found.Add("brawl rules: scramble_pace_high must not exceed scramble_pace_low, nor that walk_speed");
            }

            if (HangSpeed > WalkSpeed)
            {
                found.Add("brawl rules: hang_speed must not exceed walk_speed");
            }

            if (PullUpPress < 0.0 || PullUpPress > 1.0 || PullUpOnto < 0.0 || PullUpOnto > 1.0)
            {
                found.Add("brawl rules: pull_up_press and pull_up_onto must be within 0…1");
            }
        }
    }
}
