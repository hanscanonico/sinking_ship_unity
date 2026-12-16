using System.IO;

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
            made.FastRadii = reader.Added("fast_radii", double.PositiveInfinity);
            made.FineStep = reader.Added("fine_step", made.FineStep);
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
            made.ScrambleAndHang = reader.Added("scramble_and_hang", false);
            made.ScramblePaceLow = reader.Added("scramble_pace_low", 0.0);
            made.ScramblePaceHigh = reader.Added("scramble_pace_high", 0.0);
            made.ScrambleDrain = reader.Added("scramble_drain", 0.0);
            made.HangSlide = reader.Added("hang_slide", 0.0);
            made.HangReach = reader.Added("hang_reach", 0.0);
            made.HangSpeed = reader.Added("hang_speed", 0.0);
            made.HangDrain = reader.Added("hang_drain", 0.0);
            made.PullUpPress = reader.Added("pull_up_press", 0.0);
            made.PullUpOnto = reader.Added("pull_up_onto", 0.0);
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

        public static BonusKind ReadBonusKind(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "BonusKind", where);
            BonusKind made = new BonusKind();
            made.Title = reader.ReadString("title");
            made.Radius = reader.ReadDouble("radius");
            made.Height = reader.ReadDouble("height");
            made.Mark = reader.ReadColor("mark");
            made.Icon = reader.ReadString("icon");
            made.SpareMeter = reader.ReadBool("spare_meter");
            made.JumpHeight = reader.ReadDouble("jump_height");
            made.GripAngleDeg = reader.ReadDouble("grip_angle_deg");
            made.StandLimitDeg = reader.ReadDouble("stand_limit_deg");
            made.KnockbackShare = reader.ReadDouble("knockback_share");
            made.ClimbReach = reader.ReadDouble("climb_reach");
            made.LadderSpeedMult = reader.ReadDouble("ladder_speed_mult");
            reader.Gone("stack_share");
            made.PaceMult = reader.Added("pace_mult", 1.0);
            made.TackleShare = reader.Added("tackle_share", 0.0);
            made.TackleFrom = reader.Added("tackle_from", 0.0);
            made.KickMult = reader.Added("kick_mult", 1.0);
            made.UndertowReach = reader.Added("undertow_reach", 0.0);
            made.SwimPaceMult = reader.Added("swim_pace_mult", 1.0);
            made.ShoveMult = reader.Added("shove_mult", 1.0);
            made.ShoveStagger = reader.Added("shove_stagger", 0.0);
            made.KnocksLoose = reader.Added("knocks_loose", 0);
            made.KeepsHeld = reader.Added("keeps_held", 0);
            made.Finds = reader.Added("finds", 0);
            reader.End();
            return made;
        }

        /// <summary>
        /// A bonus kind written inline or as a file of its own, which it then goes by
        /// (BonusKind.ResourcePath).
        /// </summary>
        public static BonusKind ReadBonusKindOf(JsonValue value, string where, DataFiles? files)
        {
            BonusKind made = DataFiles.Read(value, where, files, ReadBonusKind);
            made.ResourcePath = DataFiles.ExternalPath(value) ?? "";
            return made;
        }

        /// <summary>
        /// The bonus rules, each kind written inline or as a file of its own, read from the
        /// files when it is one. A kind two rules name by its file is one kind to each of
        /// them, not the same one: the Godot game keeps each file's resource once.
        /// </summary>
        public static BonusRules ReadBonusRules(JsonValue value, string where, DataFiles? files = null)
        {
            DataReader reader = new DataReader(value, "BonusRules", where);
            BonusRules made = new BonusRules();
            made.Kinds = reader.ReadObjects("kinds", (item, at) => ReadBonusKindOf(item, at, files));
            made.Odds = reader.ReadDoubleArray("odds");
            made.First = reader.ReadDouble("first");
            made.Interval = reader.ReadDouble("interval");
            made.Jitter = reader.ReadDouble("jitter");
            reader.Gone("most_aboard");
            made.DeckSpots = reader.Added("deck_spots", false);
            made.KnockedLoose = reader.Added("knocked_loose", 0);
            made.KnockFlight = reader.Added("knock_flight", made.KnockFlight);
            made.LooseSettle = reader.Added("loose_settle", 0.0);
            made.LoserWaits = reader.Added("loser_waits", 0.0);
            made.KnockerWaits = reader.Added("knocker_waits", 0.0);
            made.DropOnOut = reader.Added("drop_on_out", false);
            made.SpillFunnel = reader.Added("spill_funnel", 0.0);
            made.SpillParted = reader.Added("spill_parted", 0.0);
            made.SpillPour = reader.Added("spill_pour", 0.0);
            made.SpillGaveWay = reader.Added("spill_gave_way", 0.0);
            made.SpillCargo = reader.Added("spill_cargo", 0.0);
            made.SpillMost = reader.Added("spill_most", made.SpillMost);
            made.SpillSpread = reader.Added("spill_spread", made.SpillSpread);
            made.SpillLift = reader.Added("spill_lift", made.SpillLift);
            made.PartedFrom = reader.Added("parted_from", made.PartedFrom);
            made.SpillAlongNear = reader.Added("spill_along_near", made.SpillAlongNear);
            made.SpillAlongFar = reader.Added("spill_along_far", made.SpillAlongFar);
            made.DeckClear = reader.Added("deck_clear", made.DeckClear);
            made.AgroundDepth = reader.Added("aground_depth", made.AgroundDepth);
            made.FallLift = reader.Added("fall_lift", made.FallLift);
            made.FinderSeatRange = reader.Added("finder_seat_range", made.FinderSeatRange);
            made.SeaFrom = reader.Added("sea_from", made.SeaFrom);
            made.SeaLeast = reader.Added("sea_least", 0);
            made.SeaOff = reader.Added("sea_off", made.SeaOff);
            made.SeaDrift = reader.Added("sea_drift", 0.0);
            made.AdriftAt = reader.Added("adrift_at", made.AdriftAt);
            reader.End();
            return made;
        }

        /// <summary>
        /// The match rules, what they play — the brawl rules, the ship, her sinking, the bonus
        /// rules — written inline or as files of their own under the Data folder at dataRoot,
        /// which the rules keep (MatchRules.DataRoot). A ship read from a file goes by that
        /// file's name (Fleet.NameOf), her props' kinds the Data folder's.
        /// </summary>
        public static MatchRules ReadMatchRules(JsonValue value, string where, string dataRoot)
        {
            DataFiles files = new DataFiles(dataRoot);
            DataReader reader = new DataReader(value, "MatchRules", where);
            MatchRules made = new MatchRules();
            made.DataRoot = dataRoot;
            made.Seats = reader.ReadInt("seats");
            made.Humans = reader.ReadInt("humans");
            made.BotTier = reader.ReadString("bot_tier");
            made.Countdown = reader.ReadDouble("countdown");
            JsonValue? rules = reader.ReadObject("rules");
            made.Rules = rules == null ? null : DataFiles.Read(rules, reader.At("rules"), files, ReadBrawlRules);
            JsonValue? ship = reader.ReadObject("ship");
            if (ship != null)
            {
                PropKinds kinds = new PropKinds(dataRoot);
                made.Ship = DataFiles.Read(
                    ship, reader.At("ship"), files, (item, at) => ShipLoaders.ReadShipLayout(item, at, kinds));
                string? file = DataFiles.ExternalPath(ship);
                if (file != null)
                {
                    made.Ship.ResourceName = Path.GetFileNameWithoutExtension(file);
                }
            }

            JsonValue? sinking = reader.ReadObject("sinking");
            made.Sinking = sinking == null
                ? null
                : DataFiles.Read(
                    sinking,
                    reader.At("sinking"),
                    files,
                    (item, at) => SinkingLoaders.ReadSinkScenario(item, at, files));
            made.FastClock = reader.ReadDouble("fast_clock");
            reader.Gone("goal");
            JsonValue? bonusRules = reader.ReadObject("bonus_rules");
            made.BonusRules = bonusRules == null
                ? null
                : DataFiles.Read(
                    bonusRules, reader.At("bonus_rules"), files, (item, at) => ReadBonusRules(item, at, files));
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

        public static ReplayRules ReadReplayRules(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ReplayRules", where);
            ReplayRules made = new ReplayRules();
            made.KeyframeEvery = reader.ReadInt("keyframe_every");
            made.KeepNewest = reader.ReadInt("keep_newest");
            made.Speeds = reader.ReadFloat32Array("speeds");
            reader.End();
            return made;
        }
    }
}
