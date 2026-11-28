namespace SinkingShip.Core.Data
{
    /// <summary>
    /// Reads the rules a match is played by from their exported JSON, one function a class
    /// (DataReader): each reads every field the class has in the Godot game and refuses any
    /// other.
    /// </summary>
    public static class RulesLoaders
    {
        public static BrawlRules ReadBrawlRules(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "BrawlRules", where);
            BrawlRules made = new BrawlRules();
            made.WalkSpeed = reader.ReadDouble("walk_speed");
            made.GroundAccel = reader.ReadDouble("ground_accel");
            made.GroundFriction = reader.ReadDouble("ground_friction");
            made.BodyRadius = reader.ReadDouble("body_radius");
            made.BodyGive = reader.ReadDouble("body_give");
            made.BodyHeight = reader.ReadDouble("body_height");
            made.Gravity = reader.ReadDouble("gravity");
            made.BodyRestitution = reader.ReadDouble("body_restitution");
            made.BodyImpactSpeed = reader.ReadDouble("body_impact_speed");
            made.ShoveWindup = reader.ReadDouble("shove_windup");
            made.ShoveActive = reader.ReadDouble("shove_active");
            made.ShoveRecovery = reader.ReadDouble("shove_recovery");
            made.ShoveReach = reader.ReadDouble("shove_reach");
            made.ShoveConeDeg = reader.ReadDouble("shove_cone_deg");
            made.AutoaimConeDeg = reader.ReadDouble("autoaim_cone_deg");
            made.Knockback = reader.ReadDouble("knockback");
            made.RestaggerMult = reader.ReadDouble("restagger_mult");
            made.Recoil = reader.ReadDouble("recoil");
            made.Stagger = reader.ReadDouble("stagger");
            made.StaggerGuard = reader.ReadDouble("stagger_guard");
            made.Hitstop = reader.ReadDouble("hitstop");
            made.HitstopCharged = reader.ReadDouble("hitstop_charged");
            made.HitstopBraced = reader.ReadDouble("hitstop_braced");
            made.StaggerFriction = reader.ReadDouble("stagger_friction");
            made.GrabReach = reader.ReadDouble("grab_reach");
            made.GrabConeDeg = reader.ReadDouble("grab_cone_deg");
            made.GripAngleDeg = reader.ReadDouble("grip_angle_deg");
            made.SlideFriction = reader.ReadDouble("slide_friction");
            made.VaultSpeed = reader.ReadDouble("vault_speed");
            made.VaultLift = reader.ReadDouble("vault_lift");
            made.RailingHeight = reader.ReadDouble("railing_height");
            made.StandLimitDeg = reader.ReadDouble("stand_limit_deg");
            made.BraceHoldsTo = reader.ReadDouble("brace_holds_to");
            made.WetGrip = reader.ReadDouble("wet_grip");
            made.StepHeight = reader.ReadDouble("step_height");
            made.FallStaggerPerM = reader.ReadDouble("fall_stagger_per_m");
            made.JumpHeight = reader.ReadDouble("jump_height");
            made.AirControl = reader.ReadDouble("air_control");
            made.JumpCost = reader.ReadDouble("jump_cost");
            made.CrawlHeight = reader.ReadDouble("crawl_height");
            made.CrawlSpeed = reader.ReadDouble("crawl_speed");
            made.BraceReduction = reader.ReadDouble("brace_reduction");
            made.BraceArcDeg = reader.ReadDouble("brace_arc_deg");
            made.BraceDrain = reader.ReadDouble("brace_drain");
            made.ChargeThreshold = reader.ReadDouble("charge_threshold");
            made.ChargeFull = reader.ReadDouble("charge_full");
            made.ChargedKnockback = reader.ReadDouble("charged_knockback");
            made.ChargeWalk = reader.ReadDouble("charge_walk");
            made.ChargeCost = reader.ReadDouble("charge_cost");
            made.StaminaMax = reader.ReadDouble("stamina_max");
            made.StaminaRegen = reader.ReadDouble("stamina_regen");
            made.StaminaRegenDelay = reader.ReadDouble("stamina_regen_delay");
            made.SwimSpeed = reader.ReadDouble("swim_speed");
            made.SwimDepth = reader.ReadDouble("swim_depth");
            made.DunkDrag = reader.ReadDouble("dunk_drag");
            made.DunkDepth = reader.ReadDouble("dunk_depth");
            made.FloatSpeed = reader.ReadDouble("float_speed");
            made.WadeDepth = reader.ReadDouble("wade_depth");
            made.StandDepth = reader.ReadDouble("stand_depth");
            made.WadeSpeed = reader.ReadDouble("wade_speed");
            made.WadeSpeedDeep = reader.ReadDouble("wade_speed_deep");
            made.CurrentLeastFlow = reader.ReadDouble("current_least_flow");
            made.CurrentReach = reader.ReadDouble("current_reach");
            made.CurrentLeast = reader.ReadDouble("current_least");
            made.CurrentWadeShare = reader.ReadDouble("current_wade_share");
            made.ToppleHv = reader.ReadDouble("topple_hv");
            made.PourTopple = reader.ReadDouble("pour_topple");
            made.BlastTime = reader.ReadDouble("blast_time");
            made.BlastReach = reader.ReadDouble("blast_reach");
            made.BlastSpeed = reader.ReadDouble("blast_speed");
            made.BlastFullAir = reader.ReadDouble("blast_full_air");
            made.BreathMeter = reader.ReadDouble("breath_meter");
            made.BreathRegen = reader.ReadDouble("breath_regen");
            made.ColdMeter = reader.ReadDouble("cold_meter");
            made.ColdRegen = reader.ReadDouble("cold_regen");
            made.PocketColdRate = reader.ReadDouble("pocket_cold_rate");
            made.ClimbReach = reader.ReadDouble("climb_reach");
            made.ClimbTime = reader.ReadDouble("climb_time");
            made.LadderSpeed = reader.ReadDouble("ladder_speed");
            made.ClimbPenalty = reader.ReadDouble("climb_penalty");
            made.CreditWindow = reader.ReadDouble("credit_window");
            made.BodyMass = reader.ReadDouble("body_mass");
            made.CrateImpactSpeed = reader.ReadDouble("crate_impact_speed");
            made.CrateRestitution = reader.ReadDouble("crate_restitution");
            made.CrateKnockback = reader.ReadDouble("crate_knockback");
            made.CrateBraceReduction = reader.ReadDouble("crate_brace_reduction");
            made.RailingHp = reader.ReadDouble("railing_hp");
            made.RailingBreakSpeed = reader.ReadDouble("railing_break_speed");
            made.VaultDamage = reader.ReadDouble("vault_damage");
            made.CrateDamage = reader.ReadDouble("crate_damage");
            made.CrateDraft = reader.ReadDouble("crate_draft");
            made.CrateLiftDepth = reader.ReadDouble("crate_lift_depth");
            made.CrateFloatDrag = reader.ReadDouble("crate_float_drag");
            made.CrateFloatPull = reader.ReadDouble("crate_float_pull");
            made.CrateAdriftDepth = reader.ReadDouble("crate_adrift_depth");
            made.CrateAgroundSlack = reader.ReadDouble("crate_aground_slack");
            made.StruckKnockback = reader.ReadDouble("struck_knockback");
            made.StruckStagger = reader.ReadDouble("struck_stagger");
            reader.End();
            return made;
        }

        public static IndexRules ReadIndexRules(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "IndexRules", where);
            IndexRules made = new IndexRules();
            made.SurfaceCell = reader.ReadDouble("surface_cell");
            made.SurfaceBand = reader.ReadDouble("surface_band");
            made.ScanOver = reader.ReadDouble("scan_over");
            made.BodyCell = reader.ReadDouble("body_cell");
            reader.End();
            return made;
        }
    }
}
