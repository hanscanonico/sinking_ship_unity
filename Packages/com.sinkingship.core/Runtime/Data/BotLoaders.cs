using System.Collections.Generic;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Data
{
    /// <summary>
    /// Reads the bots' rules from their exported JSON (DataReader): every field a tier's
    /// profile has in the Godot game, and no other.
    /// </summary>
    public static class BotLoaders
    {
        /// <summary>
        /// A tier's profile, each kind its bonus_worth names written inline or as a file of its
        /// own, read from the files when it is one.
        /// </summary>
        public static BotProfile ReadBotProfile(JsonValue value, string where, DataFiles? files = null)
        {
            DataReader reader = new DataReader(value, "BotProfile", where);
            BotProfile made = new BotProfile();
            made.Difficulty = reader.ReadInt("difficulty");
            made.ReactionTicks = reader.ReadInt("reaction_ticks");
            made.ThinkPeriod = reader.ReadInt("think_period");
            made.BigShipZones = reader.ReadInt("big_ship_zones");
            made.BigShipThinkPeriod = reader.ReadInt("big_ship_think_period");
            made.AimErrorDeg = reader.ReadDouble("aim_error_deg");
            made.TurnRateDeg = reader.ReadDouble("turn_rate_deg");
            made.BraceRead = reader.ReadDouble("brace_read");
            made.ChargeRead = reader.ReadDouble("charge_read");
            made.LineupWeight = reader.ReadDouble("lineup_weight");
            made.HuntWeight = reader.ReadDouble("hunt_weight");
            made.WanderWeight = reader.ReadDouble("wander_weight");
            made.EdgeMarginM = reader.ReadDouble("edge_margin_m");
            made.LateHuntGain = reader.ReadDouble("late_hunt_gain");
            made.LateMarginShare = reader.ReadDouble("late_margin_share");
            made.SparMarginM = reader.ReadDouble("spar_margin_m");
            made.SparUntil = reader.ReadDouble("spar_until");
            reader.Gone("spar_for_s");
            made.SparPatienceS = reader.ReadDouble("spar_patience_s");
            made.SparReleaseS = reader.ReadDouble("spar_release_s");
            reader.Gone("hunt_at_seats");
            reader.Gone("search_forget_s");
            made.KingOfHillBias = reader.ReadDouble("king_of_hill_bias");
            made.CrowdTaper = reader.ReadDouble("crowd_taper");
            made.CrowdSeats = reader.ReadInt("crowd_seats");
            made.ExposureWeight = reader.ReadDouble("exposure_weight");
            made.BracedExposure = reader.ReadDouble("braced_exposure");
            made.CrowdAversion = reader.ReadDouble("crowd_aversion");
            made.MindsItsBack = reader.ReadBool("minds_its_back");
            made.DetourAfterS = reader.ReadDouble("detour_after_s");
            made.NarrowStairM = reader.ReadDouble("narrow_stair_m");
            made.MistakeRate = reader.ReadDouble("mistake_rate");
            made.MistakeSeconds = reader.ReadDouble("mistake_seconds");
            made.HeedlessLapses = reader.ReadDouble("heedless_lapses");
            made.ClimbMarginM = reader.ReadDouble("climb_margin_m");
            made.RefugeMarginM = reader.ReadDouble("refuge_margin_m");
            made.RefugeWindowS = reader.ReadDouble("refuge_window_s");
            made.RefugeRiseS = reader.ReadDouble("refuge_rise_s");
            made.RefugeKeepM = reader.ReadDouble("refuge_keep_m");
            made.RefugeFrom = reader.ReadDouble("refuge_from");
            made.PerchLead = reader.ReadDouble("perch_lead");
            made.SurvivalHuntScale = reader.ReadDouble("survival_hunt_scale");
            made.GuardRangeM = reader.ReadDouble("guard_range_m");
            made.RideMarginM = reader.ReadDouble("ride_margin_m");
            made.DodgesCargo = reader.ReadBool("dodges_cargo");
            made.BuoyFrom = reader.ReadDouble("buoy_from");
            made.BuoyWeight = reader.ReadDouble("buoy_weight");
            made.BuoyRangeM = reader.ReadDouble("buoy_range_m");
            made.Steals = reader.ReadBool("steals");
            made.BonusWeight = reader.ReadDouble("bonus_weight");
            made.BonusRangeM = reader.ReadDouble("bonus_range_m");
            made.BonusRangeHullM = reader.ReadDouble("bonus_range_hull_m");
            made.BonusWalkShare = reader.ReadDouble("bonus_walk_share");
            made.BonusMarginM = reader.ReadDouble("bonus_margin_m");
            made.BonusSwimM = reader.Added("bonus_swim_m", 0.0);
            made.FinderRangeShare = reader.Added("finder_range_share", 0.0);
            made.BonusGiveUpS = reader.Added("bonus_give_up_s", 0.0);
            made.BonusForsakeS = reader.Added("bonus_forsake_s", 0.0);
            made.BonusNearerM = reader.Added("bonus_nearer_m", made.BonusNearerM);
            made.BonusByItM = reader.Added("bonus_by_it_m", made.BonusByItM);
            List<JsonValue> worths = reader.Items("bonus_worth");
            for (int index = 0; index < worths.Count; index++)
            {
                JsonValue pair = worths[index];
                string at = reader.At("bonus_worth", index);
                if (pair.Kind != JsonValue.JsonKind.Array
                    || pair.Items.Count != 2
                    || pair.Items[1].Kind != JsonValue.JsonKind.Number)
                {
                    throw new DataException(at + ": must be a kind and what it is worth");
                }

                JsonValue kind = pair.Items[0];
                made.BonusWorth.Add(
                    new KeyValuePair<BonusKind, double>(
                        kind.Kind == JsonValue.JsonKind.Null ? null! : RulesLoaders.ReadBonusKindOf(kind, at, files),
                        pair.Items[1].Number));
            }

            made.ClimbAcross = reader.Added("climb_across", 0.0);
            made.Hysteresis = reader.ReadDouble("hysteresis");
            made.EyeHeightM = reader.ReadDouble("eye_height_m");
            made.HearingM = reader.ReadDouble("hearing_m");
            made.MemorySeconds = reader.ReadDouble("memory_seconds");
            made.DarkSightM = reader.ReadDouble("dark_sight_m");
            reader.End();
            return made;
        }
    }
}
