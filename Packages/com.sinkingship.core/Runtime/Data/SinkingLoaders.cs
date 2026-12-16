using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Data
{
    /// <summary>
    /// Reads the sinking's resources from their exported JSON: one function a class, each
    /// taking the object and where it is, reading every field the class has in the Godot
    /// game and refusing any other (DataReader). A class holding another's calls its
    /// loader, so a ship's layout, once it is ported, reads her structure with
    /// ReadShipStructure and a scenario its bands with ReadHitBands.
    /// </summary>
    public static class SinkingLoaders
    {
        public static ShipStructure ReadShipStructure(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipStructure", where);
            ShipStructure structure = new ShipStructure();
            structure.WaterlineY = reader.ReadDouble("waterline_y");
            structure.KeelY = reader.ReadDouble("keel_y");
            structure.Sections = reader.ReadObjects("sections", ReadHullSection);
            structure.SectionTolerance = reader.ReadDouble("section_tolerance");
            structure.Cells = reader.ReadObjects("cells", ReadFloodCell);
            structure.Walls = reader.ReadObjects("walls", ReadShipWall);
            structure.Openings = reader.ReadObjects("openings", ReadShipOpening);
            structure.Mass = reader.ReadObjects("mass", ReadMassItem);
            structure.RollRadius = reader.ReadDouble("roll_radius");
            structure.PitchRadius = reader.ReadDouble("pitch_radius");
            structure.AddedMass = reader.ReadDouble("added_mass");
            structure.HeaveDamping = reader.ReadDouble("heave_damping");
            structure.RollDamping = reader.ReadDouble("roll_damping");
            structure.PitchDamping = reader.ReadDouble("pitch_damping");
            structure.Fittings = reader.ReadObjects("fittings", ReadShipFitting);
            JsonValue? strength = reader.ReadObject("strength");
            structure.Strength = strength == null ? null : ReadGirderStrength(strength, reader.At("strength"));
            structure.HitZoneX = reader.ReadVec2("hit_zone_x");
            structure.HitZoneY = reader.ReadVec2("hit_zone_y");
            JsonValue? sureHit = reader.ReadObject("sure_hit");
            structure.SureHit = sureHit == null ? null : ReadIcebergHit(sureHit, reader.At("sure_hit"));
            reader.End();
            return structure;
        }

        public static HullSection ReadHullSection(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "HullSection", where);
            HullSection section = new HullSection();
            section.X = reader.ReadDouble("x");
            section.Length = reader.ReadDouble("length");
            section.Outline = reader.ReadVec2Array("outline");
            reader.End();
            return section;
        }

        public static FloodCell ReadFloodCell(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "FloodCell", where);
            FloodCell cell = new FloodCell();
            cell.Name = reader.ReadString("name");
            cell.Low = reader.ReadVec3("low");
            cell.High = reader.ReadVec3("high");
            cell.Kind = (FloodCell.CellKind)reader.ReadEnum("kind", FloodCell.KindCount);
            cell.Permeability = reader.ReadDouble("permeability");
            cell.Shape = reader.ReadDouble("shape");
            cell.Sideways = reader.ReadDouble("sideways");
            cell.Rooms = reader.ReadStrings("rooms");
            cell.LeakArea = reader.ReadDouble("leak_area");
            cell.ShippingEdges = reader.ReadVec3Array("shipping_edges");
            reader.End();
            return cell;
        }

        public static ShipWall ReadShipWall(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipWall", where);
            ShipWall wall = new ShipWall();
            wall.Name = reader.ReadString("name");
            wall.Axis = (ShipWall.WallAxis)reader.ReadEnum("axis", 2);
            wall.At = reader.ReadDouble("at");
            wall.Span = reader.ReadVec2("span");
            wall.Bottom = reader.ReadDouble("bottom");
            wall.Top = reader.ReadDouble("top");
            wall.CollapseHead = reader.ReadDouble("collapse_head");
            wall.LeakHead = reader.ReadDouble("leak_head");
            wall.LeakArea = reader.ReadDouble("leak_area");
            wall.Cells = reader.ReadStrings("cells");
            reader.End();
            return wall;
        }

        public static ShipOpening ReadShipOpening(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipOpening", where);
            ShipOpening opening = new ShipOpening();
            opening.Name = reader.ReadString("name");
            opening.Kind = (ShipOpening.OpeningKind)reader.ReadEnum("kind", ShipOpening.KindCount);
            opening.Joins = reader.ReadStrings("joins");
            opening.Centre = reader.ReadVec3("centre");
            opening.Size = reader.ReadVec3("size");
            opening.Area = reader.ReadDouble("area");
            opening.Starts = (ShipOpening.OpeningStart)reader.ReadEnum("starts", 2);
            opening.FlipChance = reader.ReadDouble("flip_chance");
            opening.ShutsAtHit = reader.ReadBool("shuts_at_hit");
            opening.ShutTime = reader.ReadDouble("shut_time");
            opening.LeakHead = reader.ReadDouble("leak_head");
            opening.CollapseHead = reader.ReadDouble("collapse_head");
            opening.LeakArea = reader.ReadDouble("leak_area");
            opening.OpensToward = reader.ReadString("opens_toward");
            reader.End();
            return opening;
        }

        public static MassItem ReadMassItem(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "MassItem", where);
            MassItem item = new MassItem();
            item.Name = reader.ReadString("name");
            item.Mass = reader.ReadDouble("mass");
            item.Centre = reader.ReadVec3("centre");
            item.Along = reader.ReadVec2("along");
            reader.End();
            return item;
        }

        public static ShipFitting ReadShipFitting(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipFitting", where);
            ShipFitting fitting = new ShipFitting();
            fitting.Kind = (ShipFitting.FittingKind)reader.ReadEnum("kind", 4);
            fitting.Name = reader.ReadString("name");
            fitting.Side = reader.ReadInt("side");
            fitting.X = reader.ReadDouble("x");
            fitting.ListLimitDeg = reader.ReadDouble("list_limit_deg");
            fitting.TrimLimitDeg = reader.ReadDouble("trim_limit_deg");
            fitting.Base = reader.ReadVec3("base");
            fitting.Height = reader.ReadDouble("height");
            fitting.Radius = reader.ReadDouble("radius");
            fitting.FallTime = reader.ReadDouble("fall_time");
            fitting.Crushes = reader.ReadStrings("crushes");
            fitting.DrownsAt = reader.ReadDouble("drowns_at");
            fitting.RecoversDeg = reader.ReadDouble("recovers_deg");
            fitting.EmergencyMinutes = reader.ReadDouble("emergency_minutes");
            fitting.EmergencyCells = reader.ReadStrings("emergency_cells");
            fitting.BoilerCells = reader.ReadStrings("boiler_cells");
            fitting.Cell = reader.ReadString("cell");
            fitting.Rate = reader.ReadDouble("rate");
            reader.End();
            return fitting;
        }

        public static GirderStrength ReadGirderStrength(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "GirderStrength", where);
            GirderStrength strength = new GirderStrength();
            strength.Hog = reader.ReadDouble("hog");
            strength.Sag = reader.ReadDouble("sag");
            strength.Weak = reader.ReadObjects("weak", ReadWeakSpot);
            reader.End();
            return strength;
        }

        public static WeakSpot ReadWeakSpot(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "WeakSpot", where);
            WeakSpot spot = new WeakSpot();
            spot.Name = reader.ReadString("name");
            spot.X = reader.ReadDouble("x");
            spot.Share = reader.ReadDouble("share");
            spot.Wrecks = reader.ReadStrings("wrecks");
            reader.End();
            return spot;
        }

        public static IcebergHit ReadIcebergHit(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "IcebergHit", where);
            IcebergHit hit = new IcebergHit();
            hit.Moment = reader.ReadDouble("moment");
            hit.Side = reader.ReadInt("side");
            hit.StartX = reader.ReadDouble("start_x");
            hit.Length = reader.ReadDouble("length");
            hit.DepthStart = reader.ReadDouble("depth_start");
            hit.DepthEnd = reader.ReadDouble("depth_end");
            hit.Width = reader.ReadDouble("width");
            hit.Bite = reader.ReadDouble("bite");
            hit.Jammed = reader.ReadStrings("jammed");
            hit.LeftOpen = reader.ReadStrings("left_open");
            reader.End();
            return hit;
        }

        public static HitBands ReadHitBands(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "HitBands", where);
            HitBands bands = new HitBands();
            bands.Moment = reader.ReadVec2("moment");
            bands.Starboard = reader.ReadDouble("starboard");
            bands.StartX = reader.ReadVec2("start_x");
            bands.Length = reader.ReadVec2("length");
            bands.Depth = reader.ReadVec2("depth");
            bands.Width = reader.ReadVec2("width");
            bands.Bite = reader.ReadVec2("bite");
            bands.Unevenness = reader.ReadVec2("unevenness");
            bands.LeastRun = reader.ReadDouble("least_run");
            bands.WeakensWithin = reader.ReadDouble("weakens_within");
            bands.WeakenedTo = reader.ReadDouble("weakened_to");
            if (reader.Has("causes"))
            {
                // The game's own wounds (the Rust game's ADR 0146); the reference's bands have none.
                bands.Wounds = reader.ReadVec2("wounds");
                bands.Causes = reader.ReadObjects("causes", ReadWoundCause);
            }

            reader.End();
            return bands;
        }

        public static WoundCause ReadWoundCause(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "WoundCause", where);
            WoundCause cause = new WoundCause();
            cause.Name = reader.ReadString("name");
            cause.Told = reader.ReadString("told");
            cause.Weight = reader.ReadDouble("weight");
            cause.Breach = reader.ReadBool("breach");
            cause.Mirrored = reader.ReadBool("mirrored");
            cause.Starboard = reader.ReadDouble("starboard");
            cause.StartX = reader.ReadVec2("start_x");
            cause.Length = reader.ReadVec2("length");
            cause.Depth = reader.ReadVec2("depth");
            cause.Width = reader.ReadVec2("width");
            cause.Bite = reader.ReadVec2("bite");
            cause.With = reader.ReadStrings("with");
            reader.End();
            return cause;
        }

        /// <summary>
        /// A sinking scenario. Its pacing, its bands and its explicit hit may each be a file
        /// of their own ({"external": path}), which files reads; none is needed where each is
        /// inline or null.
        /// </summary>
        public static SinkScenario ReadSinkScenario(JsonValue value, string where, DataFiles? files = null)
        {
            DataReader reader = new DataReader(value, "SinkScenario", where);
            SinkScenario scenario = new SinkScenario();
            scenario.Pivot = reader.ReadVec3("pivot");
            scenario.StartsAt = reader.ReadDouble("starts_at");
            scenario.Keyframes = reader.ReadObjects("keyframes", ReadSinkKeyframe);
            scenario.Events = reader.ReadObjects("events", ReadSinkEvent);
            JsonValue? hit = reader.ReadObject("hit");
            scenario.Hit = hit == null ? null : DataFiles.Read(hit, reader.At("hit"), files, ReadHitBands);
            JsonValue? explicitHit = reader.ReadObject("explicit_hit");
            scenario.ExplicitHit = explicitHit == null
                ? null
                : DataFiles.Read(explicitHit, reader.At("explicit_hit"), files, ReadIcebergHit);
            scenario.SeaDepth = reader.ReadDouble("sea_depth");
            scenario.WaveHeight = reader.ReadVec2("wave_height");
            scenario.SwellChance = reader.Added("swell_chance", 1.0);
            scenario.Clock = reader.ReadDouble("clock");
            JsonValue? pacing = reader.ReadObject("pacing");
            scenario.Pacing = pacing == null ? null : DataFiles.Read(pacing, reader.At("pacing"), files, ReadSinkPacing);
            scenario.BakeCap = reader.ReadDouble("bake_cap");
            scenario.SinksWithin = reader.ReadDouble("sinks_within");
            scenario.SinksAfter = reader.Added("sinks_after", 0.0);
            scenario.SinksTypically = reader.Added("sinks_typically", 0.0);
            scenario.QuickRedraws = reader.ReadInt("quick_redraws");
            scenario.Bakes = reader.ReadInt("bakes");
            scenario.Rungs = reader.ReadInt("rungs");
            scenario.SpareDeck = reader.ReadDouble("spare_deck");
            scenario.QuickFailing = reader.ReadDouble("quick_failing");
            reader.End();
            return scenario;
        }

        public static SinkKeyframe ReadSinkKeyframe(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "SinkKeyframe", where);
            SinkKeyframe keyframe = new SinkKeyframe();
            keyframe.At = reader.ReadDouble("at");
            keyframe.Sink = reader.ReadDouble("sink");
            keyframe.TrimDeg = reader.ReadDouble("trim_deg");
            keyframe.HeelDeg = reader.ReadDouble("heel_deg");
            keyframe.Phase = reader.ReadString("phase");
            reader.End();
            return keyframe;
        }

        public static SinkEvent ReadSinkEvent(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "SinkEvent", where);
            SinkEvent sinkEvent = new SinkEvent();
            sinkEvent.Kind = (SinkEvent.EventKind)reader.ReadEnum("kind", SinkEvent.KindCount);
            sinkEvent.At = reader.ReadDouble("at");
            sinkEvent.Warning = reader.ReadDouble("warning");
            sinkEvent.HeelDeg = reader.ReadDouble("heel_deg");
            sinkEvent.Duration = reader.ReadDouble("duration");
            sinkEvent.Platform = reader.ReadString("platform");
            sinkEvent.Railing = reader.ReadInt("railing");
            reader.End();
            return sinkEvent;
        }

        public static SinkPacing ReadSinkPacing(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "SinkPacing", where);
            SinkPacing pacing = new SinkPacing();
            pacing.Length = reader.ReadDouble("length");
            pacing.OpeningUntil = reader.ReadDouble("opening_until");
            pacing.MiddleUntil = reader.ReadDouble("middle_until");
            pacing.PlungeFrom = reader.ReadDouble("plunge_from");
            pacing.OpeningShare = reader.ReadDouble("opening_share");
            pacing.MiddleShare = reader.ReadDouble("middle_share");
            pacing.PlungeLeast = reader.ReadDouble("plunge_least");
            pacing.Slowest = reader.ReadDouble("slowest");
            pacing.Fastest = reader.ReadDouble("fastest");
            pacing.LengthLeast = reader.Added("length_least", 1.0);
            pacing.LengthMost = reader.Added("length_most", 1.0);
            reader.End();
            return pacing;
        }

        public static SeaPhysics ReadSeaPhysics(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "SeaPhysics", where);
            SeaPhysics sea = new SeaPhysics();
            sea.Gravity = reader.ReadDouble("gravity");
            sea.SeaDensity = reader.ReadDouble("sea_density");
            sea.AirDensity = reader.ReadDouble("air_density");
            sea.AirPressure = reader.ReadDouble("air_pressure");
            sea.Discharge = reader.ReadDouble("discharge");
            sea.FullSurface = reader.ReadDouble("full_surface");
            sea.SinkDrag = reader.ReadDouble("sink_drag");
            sea.GoneDepth = reader.ReadDouble("gone_depth");
            sea.PermeabilityAccommodation = reader.ReadDouble("permeability_accommodation");
            sea.PermeabilityMachinery = reader.ReadDouble("permeability_machinery");
            sea.PermeabilityCargo = reader.ReadDouble("permeability_cargo");
            sea.PermeabilityStores = reader.ReadDouble("permeability_stores");
            sea.PermeabilityVoid = reader.ReadDouble("permeability_void");
            sea.PermeabilityBunker = reader.ReadDouble("permeability_bunker");
            sea.PermeabilityOpenWell = reader.ReadDouble("permeability_open_well");
            sea.ShippingDischarge = reader.ReadDouble("shipping_discharge");
            sea.WaveReach = reader.ReadDouble("wave_reach");
            sea.SpreadFroude = reader.ReadDouble("spread_froude");
            sea.SteelDensity = reader.ReadDouble("steel_density");
            sea.SeabedContacts = reader.ReadInt("seabed_contacts");
            sea.SeabedSink = reader.ReadDouble("seabed_sink");
            sea.SeabedFriction = reader.ReadDouble("seabed_friction");
            sea.StepMin = reader.ReadDouble("step_min");
            sea.StepMax = reader.ReadDouble("step_max");
            sea.StepListDeg = reader.ReadDouble("step_list_deg");
            sea.StepTrimDeg = reader.ReadDouble("step_trim_deg");
            sea.StepSink = reader.ReadDouble("step_sink");
            sea.LurchRateDeg = reader.ReadDouble("lurch_rate_deg");
            sea.LurchWarning = reader.ReadDouble("lurch_warning");
            sea.KeepLevel = reader.ReadDouble("keep_level");
            sea.KeepTurnDeg = reader.ReadDouble("keep_turn_deg");
            sea.KeepAir = reader.ReadDouble("keep_air");
            sea.PocketLeast = reader.ReadDouble("pocket_least");
            sea.CreakShare = reader.ReadDouble("creak_share");
            sea.FallWarning = reader.ReadDouble("fall_warning");
            sea.StressedShare = reader.ReadDouble("stressed_share");
            sea.LampDrop = reader.ReadDouble("lamp_drop");
            sea.HingeKeeps = reader.ReadDouble("hinge_keeps");
            sea.HingeSeconds = reader.ReadDouble("hinge_seconds");
            sea.MostPieces = reader.ReadInt("most_pieces");
            sea.ShortestPiece = reader.ReadDouble("shortest_piece");
            sea.Tear = reader.ReadDouble("tear");
            sea.Flooding = reader.ReadBool("flooding");
            sea.Attitude = reader.ReadBool("attitude");
            sea.Air = reader.ReadBool("air");
            sea.Failures = reader.ReadBool("failures");
            sea.Bending = reader.ReadBool("bending");
            sea.CapsizedMovement = reader.ReadBool("capsized_movement");
            sea.Breaking = reader.ReadBool("breaking");
            sea.PartingSpendsEmergency = reader.Added("parting_spends_emergency", false);
            reader.End();
            return sea;
        }
    }
}
