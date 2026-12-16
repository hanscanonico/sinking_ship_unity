using System;
using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// A bot's difficulty (D10) — this and nothing else: §7's knobs, the weights its
    /// intents are scored by, and what it perceives. The numbers live in
    /// Data/bots/*.json, one file per tier.
    /// </summary>
    public sealed class BotProfile
    {
        public const string Directory = "bots";

        /// <summary>
        /// The knobs that are shares, 0…1, and those that must not be negative: what
        /// Problems() checks, each the name of one of the knobs below.
        /// </summary>
        public static readonly IReadOnlyList<string> Shares = new[]
        {
            "brace_read",
            "charge_read",
            "lineup_weight",
            "hunt_weight",
            "wander_weight",
            "king_of_hill_bias",
            "heedless_lapses",
            "crowd_taper",
            "exposure_weight",
            "braced_exposure",
            "crowd_aversion",
            "late_margin_share",
            "spar_until",
            "refuge_from",
            "perch_lead",
            "survival_hunt_scale",
            "buoy_from",
            "bonus_walk_share",
            "climb_across",
        };

        public static readonly IReadOnlyList<string> NonNegative = new[]
        {
            "aim_error_deg",
            "edge_margin_m",
            "late_hunt_gain",
            "spar_margin_m",
            "spar_patience_s",
            "spar_release_s",
            "mistake_rate",
            "mistake_seconds",
            "climb_margin_m",
            "refuge_window_s",
            "refuge_rise_s",
            "refuge_keep_m",
            "refuge_margin_m",
            "guard_range_m",
            "ride_margin_m",
            "detour_after_s",
            "narrow_stair_m",
            "hysteresis",
            "eye_height_m",
            "hearing_m",
            "memory_seconds",
            "dark_sight_m",
            "buoy_weight",
            "buoy_range_m",
            "bonus_weight",
            "bonus_swim_m",
            "finder_range_share",
            "bonus_give_up_s",
            "bonus_forsake_s",
            "bonus_nearer_m",
            "bonus_by_it_m",
        };

        /// <summary>
        /// Where the tier stands among the others, easiest first: the order the menu lists
        /// them in.
        /// </summary>
        public int Difficulty;

        /// <summary>How many ticks old the snapshot a bot acts on is.</summary>
        public int ReactionTicks;

        /// <summary>Ticks between thinks: re-scoring its intents and re-choosing its target.</summary>
        public int ThinkPeriod;

        /// <summary>
        /// On a ship whose decks' walk graph has more than BigShipZones zones, the ticks
        /// between thinks instead (ForShip): a think there costs many times what it does on a
        /// small ship. 0 zones for none.
        /// </summary>
        public int BigShipZones;
        public int BigShipThinkPeriod;

        /// <summary>Each choice of heading is off by up to this many degrees either way.</summary>
        public double AimErrorDeg;

        /// <summary>The fastest a bot turns its look, so that none turns faster than a person.</summary>
        public double TurnRateDeg;

        /// <summary>The chance, rolled each think, that a bot braces against a facing windup.</summary>
        public double BraceRead;

        /// <summary>The chance, rolled each think, that a bot answers a bracing target with a charge.</summary>
        public double ChargeRead;

        /// <summary>
        /// How much a bot wants its target between itself and the water before it shoves:
        /// the line-up intent's score, against the plain approach's.
        /// </summary>
        public double LineupWeight;

        /// <summary>
        /// The plain approach's score: the bar LineupWeight, times how near its drop the
        /// target stands, must clear for the bot to come round it first.
        /// </summary>
        public double HuntWeight;

        /// <summary>
        /// The score of making for high ground with nobody to go at: anything beats it, and it
        /// beats standing still.
        /// </summary>
        public double WanderWeight;

        /// <summary>How far a bot keeps from the waterline and the deck's open edges, in metres.</summary>
        public double EdgeMarginM;

        /// <summary>
        /// Late in the sinking a bot presses. Times the share of her deck area under
        /// water: how much more the hunt and the line-up score, and the share of its edge
        /// margin it gives up — the last perches are fought for at their edges, not shared.
        /// </summary>
        public double LateHuntGain;
        public double LateMarginShare;

        /// <summary>
        /// While the ship is level a bot spars: it charges nobody, holds a shove that would
        /// send a seat at the water, an open drop or a railing it could go over within
        /// SparMargin(), and lines up none at a drop nearer than that — a shove costs
        /// position, not a life. The margin shrinks as her deck area goes under and is
        /// gone once SparUntil of it is: the sinking makes the fight a fight to the death.
        /// </summary>
        public double SparMarginM;
        public double SparUntil;

        /// <summary>
        /// Sparring, a bot that has held its shove at one seat this many seconds running — a
        /// shove that would send it at a railing, say, backed into a corner — lets that seat be
        /// for SparReleaseS and goes at another (#776): it neither stands over it nor lets it go.
        /// </summary>
        public double SparPatienceS;
        public double SparReleaseS;

        /// <summary>
        /// How much a bot would rather go at whoever stands highest than at whoever stands
        /// nearest, 0…1.
        /// </summary>
        public double KingOfHillBias;

        /// <summary>
        /// How much less KingOfHillBias counts once CrowdSeats or more stand on the highest
        /// ground the bot can reach, 0…1: up there is a crowd, not a prize.
        /// </summary>
        public double CrowdTaper;
        public int CrowdSeats;

        /// <summary>
        /// How much a target counts for how far over a shove would put it — the water or an
        /// open drop close behind it — 0…1, and the share of that which counts while it braces.
        /// </summary>
        public double ExposureWeight;
        public double BracedExposure;

        /// <summary>How much less a target counts that another seat stands nearer than the bot, 0…1.</summary>
        public double CrowdAversion;

        /// <summary>
        /// Whether a bot holds its shove while a seat other than its victim could land one on
        /// it: a shove thrown then leaves its back open.
        /// </summary>
        public bool MindsItsBack;

        /// <summary>
        /// How long, in seconds, a bot making for a stair across an open deck goes without
        /// headway before it goes round through the rooms beside the deck.
        /// </summary>
        public double DetourAfterS;

        /// <summary>
        /// Up or down a stair no wider than this, in metres, along its route, a bot walks the
        /// stair's middle and keeps off its open sides by that alone (BotStair): the easy tier's
        /// wide edge margin and late reckoning would walk it off a ladder's side. 0 for none.
        /// </summary>
        public double NarrowStairM;

        /// <summary>
        /// How often, per second, a bot lapses: for MistakeSeconds it walks a heading of
        /// its own stream's choosing, still keeping off the water — and off open drops too,
        /// but for the share HeedlessLapses of its lapses, which may take it off an unrailed
        /// edge or through a gap in a railing.
        /// </summary>
        public double MistakeRate;
        public double MistakeSeconds;
        public double HeedlessLapses;

        /// <summary>
        /// The climb intent's weight: once the floor it stands on — its room's lowest corner,
        /// or the open deck where it stands — is less than this many metres above the sea, or,
        /// once RefugeFrom of the ship is under water, a portal on its way to its refuge lower
        /// than its feet is less than RefugeMarginM, the bot makes for its refuge.
        /// </summary>
        public double ClimbMarginM;
        public double RefugeMarginM;

        /// <summary>
        /// A bot's refuge, where it climbs out and flees to: the highest ground it can reach —
        /// once the share RefugeFrom of her deck area is under water, the highest less
        /// RefugeRiseS seconds of how fast it has seen the water under each come up over its
        /// last RefugeWindowS (BotRefuge); a refuge once made for is kept through a lurch, and
        /// else unless another would stand RefugeKeepM higher: a heel swinging across by a
        /// little does not swap it.
        /// </summary>
        public double RefugeWindowS;
        public double RefugeRiseS;
        public double RefugeKeepM;
        public double RefugeFrom;

        /// <summary>
        /// Once it and its target stand on its perch — its refuge or the highest ground — how
        /// far ahead of the target a bot aims, 0…1: this share of where the target's seen
        /// velocity carries it over the bot's reaction time. The last perch is fought for, not
        /// circled round.
        /// </summary>
        public double PerchLead;

        /// <summary>
        /// A bot fights over the spot it stands on, once it sees RefugeFrom of the ship under
        /// water: going at a target neither in its refuge nor on its highest ground — or at
        /// anyone before then — scores this share of what it would, 0…1 — 0 leaves it be.
        /// </summary>
        public double SurvivalHuntScale;

        /// <summary>
        /// How near, in metres, a seat in the sea must be for the bot to make it its
        /// target and guard the edge against its climbing out.
        /// </summary>
        public double GuardRangeM;

        /// <summary>
        /// Told of a lurch, a bot within this many metres of the side it will put down, or
        /// of an unrailed drop that way, walks away from it; any farther, it stays.
        /// </summary>
        public double RideMarginM;

        /// <summary>
        /// Whether a bot steps out of the path of a crate it sees sliding at it (SH10): the
        /// easy tier is caught by the cargo.
        /// </summary>
        public bool DodgesCargo;

        /// <summary>
        /// Once this share of her deck area is under water, a bot with its hands empty goes for
        /// the nearest lifebuoy it can walk to within BuoyRangeM (#273), scored BuoyWeight by
        /// that share against its other intents: the easy tier only when it is late; and one
        /// that steals charges a seat holding one, so as to take it as it falls.
        /// </summary>
        public double BuoyFrom;
        public double BuoyWeight;
        public double BuoyRangeM;
        public bool Steals;

        /// <summary>
        /// A bot goes below decks for a bonus aboard (#307) worth more to it than its own bonus, a
        /// walk of BonusRangeM or less away, scored BonusWeight times how much more it is worth
        /// — less, by up to BonusWalkShare of that, the farther it lies within that range —
        /// against its other intents, while the floor the bonus lies on, the floor of every room on
        /// its way and both ends of every portal there stand BonusMarginM or more above the water:
        /// the easy tier only near and well clear of it, the hard one deeper, later and farther. A
        /// bot climbs out of any floor nearer the sea than ClimbMarginM, so its bonus margin is
        /// never less (Problems). What a bonus of each kind is worth to it is BonusWorth's; a kind
        /// the table leaves out is worth nothing to it, and it never goes for one. BonusRangeM is
        /// its range on a hull BonusRangeHullM long or shorter; on a longer one it grows with her
        /// length (BonusRange).
        /// </summary>
        public double BonusWeight;
        public double BonusRangeM;
        public double BonusRangeHullM;
        public double BonusWalkShare;
        public double BonusMarginM;

        /// <summary>
        /// How much of a unit walk or hold must run uphill for it to climb (the Rust game's ADR
        /// 0106), 0…1: under it, it runs across the slope — where it holds Grab to scramble on a
        /// face too steep to stand on, and which way it goes hand over hand along a hold.
        /// </summary>
        public double ClimbAcross;

        /// <summary>
        /// In the sea, a bot swims for a bonus afloat within BonusSwimM that its cold lasts for
        /// twice over, before it makes for a way out (Rust ADR 0105); none at 0, the reference's.
        /// </summary>
        public double BonusSwimM;

        /// <summary>
        /// Each Finder it holds (BonusKind.Finds) widens its bonus range and its swim for one
        /// afloat by this share of theirs (the Rust game's ADR 0111); 0, the reference's.
        /// </summary>
        public double FinderRangeShare;

        /// <summary>
        /// A bonus it has gone for BonusGiveUpS without getting nearer by its way there — held
        /// back, shoved off it, no way round — it lets be for BonusForsakeS (Rust ADR 0113); it
        /// never gives one up at 0, the reference's.
        /// </summary>
        public double BonusGiveUpS;
        public double BonusForsakeS;

        /// <summary>
        /// How much nearer by its way, in metres, a bonus must come for it to be getting nearer;
        /// and how near the one it lets be another must lie for it to let that be too (the Rust
        /// game's #117: its constants put in the data).
        /// </summary>
        public double BonusNearerM = 0.25;

        public double BonusByItM = 2.0;

        /// <summary>
        /// What a bonus of each kind is worth, kind by kind in the file's order: the Godot
        /// game's Dictionary of kinds, read through WorthOf.
        /// </summary>
        public List<KeyValuePair<BonusKind, double>> BonusWorth = new List<KeyValuePair<BonusKind, double>>();

        /// <summary>
        /// How much better another intent or target must score than the bot's current one
        /// before it switches: what keeps it from dithering between two.
        /// </summary>
        public double Hysteresis;

        /// <summary>
        /// A bot sees a body only where no wall, deck or hull stands between their eyes, and
        /// hears one within HearingM through anything; it remembers where it last saw or
        /// heard one for MemorySeconds. Where either stands in a cell nothing lights (SH31), it
        /// sees no farther than DarkSightM, so the dark is as fair to it as to a player.
        /// </summary>
        public double EyeHeightM;
        public double HearingM;
        public double MemorySeconds;
        public double DarkSightM;

        /// <summary>
        /// How far from the water, an open drop or a railing a bot keeps the seats it shoves
        /// while the share under of her deck area is under water: SparMarginM with every deck
        /// dry, down to none once SparUntil are under. Only the sinking takes it away: every
        /// match is played to her end, so the clock does not.
        /// </summary>
        public double SparMargin(double under)
        {
            if (under >= SparUntil)
            {
                return 0.0;
            }

            return SparMarginM * (1.0 - (under / SparUntil));
        }

        /// <summary>
        /// A tier's profile, read from the Data folder at dataRoot, or null when there is none.
        /// </summary>
        public static BotProfile? ForTier(string dataRoot, string tier)
        {
            string relative = Directory + "/" + tier + ".json";
            if (!File.Exists(Path.Combine(dataRoot, relative)))
            {
                return null;
            }

            DataFiles files = new DataFiles(dataRoot);
            return BotLoaders.ReadBotProfile(files.File(relative), relative, files);
        }

        /// <summary>Every tier there is a profile for under dataRoot, by file name, easiest first.</summary>
        public static List<string> Tiers(string dataRoot)
        {
            List<string> files = new List<string>();
            foreach (string file in System.IO.Directory.GetFiles(Path.Combine(dataRoot, Directory), "*.json"))
            {
                files.Add(Path.GetFileNameWithoutExtension(file));
            }

            // The folder's order is the machine's: by name, then steadily by difficulty.
            files.Sort(StringComparer.Ordinal);
            List<KeyValuePair<int, string>> found = new List<KeyValuePair<int, string>>();
            foreach (string name in files)
            {
                found.Add(new KeyValuePair<int, string>(ForTier(dataRoot, name)!.Difficulty, name));
            }

            found.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : string.CompareOrdinal(a.Value, b.Value));
            List<string> names = new List<string>();
            foreach (KeyValuePair<int, string> profile in found)
            {
                names.Add(profile.Value);
            }

            return names;
        }

        /// <summary>A profile as this one is, its own.</summary>
        public BotProfile Copy()
        {
            BotProfile made = (BotProfile)MemberwiseClone();
            made.BonusWorth = new List<KeyValuePair<BonusKind, double>>(BonusWorth);
            return made;
        }

        /// <summary>
        /// This profile as a bot plays it on a ship whose decks' walk graph has so many
        /// zones: itself, or past BigShipZones a copy thinking every BigShipThinkPeriod.
        /// </summary>
        public BotProfile ForShip(int zones)
        {
            if (BigShipZones <= 0 || zones <= BigShipZones)
            {
                return this;
            }

            BotProfile big = Copy();
            big.ThinkPeriod = BigShipThinkPeriod;
            return big;
        }

        /// <summary>
        /// Its bonus range on a hull so many metres long (ShipStructure.Length):
        /// BonusRangeM on one no longer than BonusRangeHullM — the steamer's, which the ranges
        /// were weighed on — and in proportion to her length on a longer one, so that a bot on the
        /// Titanic goes as far through her, for her size, as one on the steamer does (#340).
        /// </summary>
        public double BonusRange(double hullLength)
        {
            return BonusRangeM * SimMath.Max(1.0, hullLength / BonusRangeHullM);
        }

        /// <summary>
        /// How much farther it looks for bonuses holding so many finds (BonusKind.Finds): 1, and
        /// FinderRangeShare more for each.
        /// </summary>
        public double Finding(int finds)
        {
            return 1.0 + (FinderRangeShare * finds);
        }

        /// <summary>
        /// What a bonus of a kind is worth to the tier, nothing for one its table leaves out.
        /// The Godot game keeps each file's resource once, so the kind a match's bonus rules
        /// name is the very one the profile's table does; here each file read is a kind of its
        /// own, and one read from the same file (BonusKind.ResourcePath) is that kind too.
        /// </summary>
        public double WorthOf(BonusKind kind)
        {
            foreach (KeyValuePair<BonusKind, double> worth in BonusWorth)
            {
                if (ReferenceEquals(worth.Key, kind))
                {
                    return worth.Value;
                }
            }

            if (kind.ResourcePath.Length != 0)
            {
                foreach (KeyValuePair<BonusKind, double> worth in BonusWorth)
                {
                    if (worth.Key != null && worth.Key.ResourcePath == kind.ResourcePath)
                    {
                        return worth.Value;
                    }
                }
            }

            return 0.0;
        }

        /// <summary>A knob of Shares or NonNegative by its name, as the Godot game's get().</summary>
        public double Get(string field)
        {
            switch (field)
            {
                case "brace_read": return BraceRead;
                case "charge_read": return ChargeRead;
                case "lineup_weight": return LineupWeight;
                case "hunt_weight": return HuntWeight;
                case "wander_weight": return WanderWeight;
                case "king_of_hill_bias": return KingOfHillBias;
                case "heedless_lapses": return HeedlessLapses;
                case "crowd_taper": return CrowdTaper;
                case "exposure_weight": return ExposureWeight;
                case "braced_exposure": return BracedExposure;
                case "crowd_aversion": return CrowdAversion;
                case "late_margin_share": return LateMarginShare;
                case "spar_until": return SparUntil;
                case "refuge_from": return RefugeFrom;
                case "perch_lead": return PerchLead;
                case "survival_hunt_scale": return SurvivalHuntScale;
                case "buoy_from": return BuoyFrom;
                case "bonus_walk_share": return BonusWalkShare;
                case "climb_across": return ClimbAcross;
                case "aim_error_deg": return AimErrorDeg;
                case "edge_margin_m": return EdgeMarginM;
                case "late_hunt_gain": return LateHuntGain;
                case "spar_margin_m": return SparMarginM;
                case "spar_patience_s": return SparPatienceS;
                case "spar_release_s": return SparReleaseS;
                case "mistake_rate": return MistakeRate;
                case "mistake_seconds": return MistakeSeconds;
                case "climb_margin_m": return ClimbMarginM;
                case "refuge_window_s": return RefugeWindowS;
                case "refuge_rise_s": return RefugeRiseS;
                case "refuge_keep_m": return RefugeKeepM;
                case "refuge_margin_m": return RefugeMarginM;
                case "guard_range_m": return GuardRangeM;
                case "ride_margin_m": return RideMarginM;
                case "detour_after_s": return DetourAfterS;
                case "narrow_stair_m": return NarrowStairM;
                case "hysteresis": return Hysteresis;
                case "eye_height_m": return EyeHeightM;
                case "hearing_m": return HearingM;
                case "memory_seconds": return MemorySeconds;
                case "dark_sight_m": return DarkSightM;
                case "buoy_weight": return BuoyWeight;
                case "buoy_range_m": return BuoyRangeM;
                case "bonus_weight": return BonusWeight;
                case "bonus_range_m": return BonusRangeM;
                case "bonus_margin_m": return BonusMarginM;
                case "bonus_swim_m": return BonusSwimM;
                case "finder_range_share": return FinderRangeShare;
                case "bonus_give_up_s": return BonusGiveUpS;
                case "bonus_forsake_s": return BonusForsakeS;
                case "bonus_nearer_m": return BonusNearerM;
                case "bonus_by_it_m": return BonusByItM;
                default: throw new ArgumentException(field + " is no knob of a bot's");
            }
        }

        /// <summary>Sets a knob of Shares or NonNegative by its name, as the Godot game's set().</summary>
        public void Set(string field, double value)
        {
            switch (field)
            {
                case "brace_read": BraceRead = value; break;
                case "charge_read": ChargeRead = value; break;
                case "lineup_weight": LineupWeight = value; break;
                case "hunt_weight": HuntWeight = value; break;
                case "wander_weight": WanderWeight = value; break;
                case "king_of_hill_bias": KingOfHillBias = value; break;
                case "heedless_lapses": HeedlessLapses = value; break;
                case "crowd_taper": CrowdTaper = value; break;
                case "exposure_weight": ExposureWeight = value; break;
                case "braced_exposure": BracedExposure = value; break;
                case "crowd_aversion": CrowdAversion = value; break;
                case "late_margin_share": LateMarginShare = value; break;
                case "spar_until": SparUntil = value; break;
                case "refuge_from": RefugeFrom = value; break;
                case "perch_lead": PerchLead = value; break;
                case "survival_hunt_scale": SurvivalHuntScale = value; break;
                case "buoy_from": BuoyFrom = value; break;
                case "bonus_walk_share": BonusWalkShare = value; break;
                case "climb_across": ClimbAcross = value; break;
                case "aim_error_deg": AimErrorDeg = value; break;
                case "edge_margin_m": EdgeMarginM = value; break;
                case "late_hunt_gain": LateHuntGain = value; break;
                case "spar_margin_m": SparMarginM = value; break;
                case "spar_patience_s": SparPatienceS = value; break;
                case "spar_release_s": SparReleaseS = value; break;
                case "mistake_rate": MistakeRate = value; break;
                case "mistake_seconds": MistakeSeconds = value; break;
                case "climb_margin_m": ClimbMarginM = value; break;
                case "refuge_window_s": RefugeWindowS = value; break;
                case "refuge_rise_s": RefugeRiseS = value; break;
                case "refuge_keep_m": RefugeKeepM = value; break;
                case "refuge_margin_m": RefugeMarginM = value; break;
                case "guard_range_m": GuardRangeM = value; break;
                case "ride_margin_m": RideMarginM = value; break;
                case "detour_after_s": DetourAfterS = value; break;
                case "narrow_stair_m": NarrowStairM = value; break;
                case "hysteresis": Hysteresis = value; break;
                case "eye_height_m": EyeHeightM = value; break;
                case "hearing_m": HearingM = value; break;
                case "memory_seconds": MemorySeconds = value; break;
                case "dark_sight_m": DarkSightM = value; break;
                case "buoy_weight": BuoyWeight = value; break;
                case "buoy_range_m": BuoyRangeM = value; break;
                case "bonus_weight": BonusWeight = value; break;
                case "bonus_range_m": BonusRangeM = value; break;
                case "bonus_margin_m": BonusMarginM = value; break;
                case "bonus_swim_m": BonusSwimM = value; break;
                case "finder_range_share": FinderRangeShare = value; break;
                case "bonus_give_up_s": BonusGiveUpS = value; break;
                case "bonus_forsake_s": BonusForsakeS = value; break;
                case "bonus_nearer_m": BonusNearerM = value; break;
                case "bonus_by_it_m": BonusByItM = value; break;
                default: throw new ArgumentException(field + " is no knob of a bot's");
            }
        }

        /// <summary>
        /// Every reason this profile cannot play; empty when it can. The Godot game reads each
        /// knob by its name; here Get does, a name it does not know refused where Godot's says
        /// it is no knob.
        /// </summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (ReactionTicks < 0)
            {
                found.Add("bot: reaction_ticks must not be negative");
            }

            if (ThinkPeriod < 1)
            {
                found.Add("bot: think_period must be at least 1");
            }

            if (BigShipZones < 0)
            {
                found.Add("bot: big_ship_zones must not be negative");
            }

            if (BigShipZones > 0 && BigShipThinkPeriod < 1)
            {
                found.Add("bot: big_ship_think_period must be at least 1");
            }

            if (TurnRateDeg <= 0.0)
            {
                found.Add("bot: turn_rate_deg must be positive");
            }

            if (CrowdSeats < 1)
            {
                found.Add("bot: crowd_seats must be at least 1");
            }

            if (BonusRangeM <= 0.0)
            {
                found.Add("bot: bonus_range_m must be positive");
            }

            if (BonusRangeHullM <= 0.0)
            {
                found.Add("bot: bonus_range_hull_m must be positive");
            }

            if (BonusMarginM < ClimbMarginM)
            {
                found.Add("bot: bonus_margin_m must be at least climb_margin_m");
            }

            foreach (KeyValuePair<BonusKind, double> worth in BonusWorth)
            {
                if (worth.Key == null || worth.Value < 0.0)
                {
                    found.Add("bot: bonus_worth must be of kinds there are, none negative");
                    break;
                }
            }

            List<string> fields = new List<string>(Shares);
            fields.AddRange(NonNegative);
            foreach (string field in fields)
            {
                bool share = false;
                foreach (string name in Shares)
                {
                    share = share || name == field;
                }

                if (Get(field) < 0.0)
                {
                    found.Add("bot: " + field + " must " + (share ? "be within 0…1" : "not be negative"));
                }
                else if (share && Get(field) > 1.0)
                {
                    found.Add("bot: " + field + " must be within 0…1");
                }
            }

            return found;
        }
    }
}
