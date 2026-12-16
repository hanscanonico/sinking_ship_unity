using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Data;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The data the tests read, each file parsed once: the game's Data folder, or within a
    /// test marked [Reference] (or FromReference) the reference's, the Godot game's data/ as
    /// make export-data wrote it and frozen (sim/Core.Tests/Reference). Every call loads fresh objects, so a
    /// test may change what it is given.
    /// </summary>
    public static class TestData
    {
        /// <summary>Every ship of the game with a structure, as tests/unit/core/test_ship_structure_lint.gd finds them.</summary>
        public static readonly string[] Structured =
        {
            "barque", "ferry", "freighter", "steamer", "titanic", "trawler", "tug",
        };

        private static readonly Dictionary<string, JsonValue> Parsed = new Dictionary<string, JsonValue>();
        private static string? repoRoot;

        /// <summary>The checkout: the folder holding Data and Packages, up from where the tests run.</summary>
        public static string RepoRoot
        {
            get
            {
                if (repoRoot == null)
                {
                    DirectoryInfo? folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                    while (folder != null && !(Directory.Exists(Path.Combine(folder.FullName, "Data"))
                        && Directory.Exists(Path.Combine(folder.FullName, "Packages"))))
                    {
                        folder = folder.Parent;
                    }

                    if (folder == null)
                    {
                        throw new InvalidOperationException("no Data folder above the tests");
                    }

                    repoRoot = folder.FullName;
                }

                return repoRoot;
            }
        }

        /// <summary>The game's own data, Data: what the game plays.</summary>
        public static string GameRoot => Path.Combine(RepoRoot, "Data");

        /// <summary>
        /// The reference's data: the Godot game's data/ as make export-data wrote it, frozen
        /// (sim/Core.Tests/Reference). The tests that hold the sim to the Godot game's answers
        /// read it ([Reference]); ReferenceDataTests says how the game's data parts from it.
        /// </summary>
        public static string ReferenceRoot => Path.Combine(RepoRoot, "sim", "Core.Tests", "Reference");

        /// <summary>
        /// Whether what runs reads the reference's data: within a [Reference] test, or within
        /// FromReference.
        /// </summary>
        public static bool OnReference => Within.Value || ReferenceAttribute.Holds(TestContext.CurrentContext.Test);

        private static readonly System.Threading.AsyncLocal<bool> Within = new System.Threading.AsyncLocal<bool>();

        /// <summary>
        /// What load makes of the reference's data and rules, within a test of the game's: the
        /// small Titanic for a test of her spaces, the game's fleet no longer carrying her.
        /// </summary>
        public static T FromReference<T>(Func<T> load)
        {
            bool was = Within.Value;
            Within.Value = true;
            try
            {
                return load();
            }
            finally
            {
                Within.Value = was;
            }
        }

        /// <summary>The data folder the test running reads: the reference's within a [Reference] test, else Data.</summary>
        public static string Root => OnReference ? ReferenceRoot : GameRoot;

        /// <summary>A data file's JSON, by its path under the data folder the test reads (Root).</summary>
        public static JsonValue File(string relative)
        {
            string path = Path.Combine(Root, relative);
            lock (Parsed)
            {
                if (!Parsed.TryGetValue(path, out JsonValue? value))
                {
                    value = Json.Parse(System.IO.File.ReadAllText(path));
                    Parsed.Add(path, value);
                }

                return value;
            }
        }

        /// <summary>
        /// The Godot tests' fixtures as make export-fixtures wrote them
        /// (tests/fixtures/**/*.tres of the Godot game): sim/Core.Tests/Fixtures.
        /// </summary>
        public static string FixtureRoot => Path.Combine(RepoRoot, "sim", "Core.Tests", "Fixtures");

        /// <summary>A fixture's JSON, by its path under Fixtures.</summary>
        public static JsonValue Fixture(string relative)
        {
            lock (Parsed)
            {
                string key = "fixtures:" + relative;
                if (!Parsed.TryGetValue(key, out JsonValue? value))
                {
                    value = Json.Parse(System.IO.File.ReadAllText(Path.Combine(FixtureRoot, relative)));
                    Parsed.Add(key, value);
                }

                return value;
            }
        }

        /// <summary>A fixture hit (tests/fixtures/sinking/hits/NAME.tres), loaded anew.</summary>
        public static IcebergHit Hit(string name)
        {
            string file = "sinking/hits/" + name + ".json";
            return SinkingLoaders.ReadIcebergHit(Fixture(file), file);
        }

        /// <summary>
        /// SimFixtures.explicit_hit: the explicit hit on the steamer's side from one x to
        /// another along her, a depth under her waterline, a width as one even slit, biting in.
        /// </summary>
        public static IcebergHit ExplicitHit(int side, double from, double to, double depth, double width, double bite)
        {
            IcebergHit hit = new IcebergHit();
            hit.Side = side;
            hit.StartX = from;
            hit.Length = to - from;
            hit.DepthStart = depth;
            hit.DepthEnd = depth;
            hit.Width = width;
            hit.Bite = bite;
            return hit;
        }

        /// <summary>SimFixtures.bake: the bake of an explicit hit on the steamer, its area scaled.</summary>
        public static SinkTimeline Bake(IcebergHit hit, double scale = 1.0)
        {
            IcebergHit struck = hit.Copy();
            struck.Width = hit.Width * scale;
            ShipStructure structure = Structure("steamer");
            SinkScenario scenario = ReferenceScenario("steamer_open_sea");
            SeaPhysics sea = Sea();
            HitDamage damage = HitMapper.MapExplicit(struck, structure, scenario.Hit!);
            return SinkTimeline.Bake(new SinkStepper(structure, damage, sea), sea, scenario.BakeCap);
        }

        /// <summary>A fixture scenario (tests/fixtures/sinking/NAME.tres), loaded anew.</summary>
        public static SinkScenario FixtureScenario(string name)
        {
            string file = "sinking/" + name + ".json";
            return SinkingLoaders.ReadSinkScenario(Fixture(file), file, new DataFiles(FixtureRoot));
        }

        /// <summary>The fleet of the Data folder, its test-only ships the fixtures' (tests/fixtures/ships).</summary>
        public static Fleet Fleet() => new Fleet(Root, Path.Combine(FixtureRoot, "ships"));

        /// <summary>A test-only ship's layout (tests/fixtures/ships/NAME.tres), whole and loaded anew.</summary>
        public static ShipLayout FixtureLayout(string name)
        {
            string file = "ships/" + name + ".json";
            ShipLayout layout = ShipLoaders.ReadShipLayout(Fixture(file), file, new PropKinds(Root));
            layout.ResourceName = name;
            return layout;
        }

        /// <summary>The structure of a test-only ship (tests/fixtures/ships/NAME.tres), loaded anew.</summary>
        public static ShipStructure FixtureStructure(string name)
        {
            return FixtureLayout(name).Structure!;
        }

        /// <summary>A pinned seed by its name (tests/fixtures/pinned_seeds.tres, PinnedSeeds.seed_named).</summary>
        public static long PinnedSeed(string name)
        {
            DataReader reader = new DataReader(Fixture("pinned_seeds.json"), "PinnedSeeds", "pinned_seeds.json");
            foreach (JsonValue pair in reader.Items("seeds"))
            {
                if (pair.Items[0].Text == name)
                {
                    return long.Parse(pair.Items[1].Text, System.Globalization.CultureInfo.InvariantCulture);
                }
            }

            throw new InvalidOperationException("no pinned seed called " + name);
        }

        /// <summary>
        /// A ship's layout, whole and loaded anew, her props handed the kinds of the Data
        /// folder: the Godot tests' load("res://data/ships/NAME.tres").
        /// </summary>
        public static ShipLayout Layout(string name)
        {
            ShipLayout layout = ShipLoaders.ReadShipLayout(Ship(name), "ships/" + name + ".json", new PropKinds(Root));
            layout.ResourceName = name;
            return layout;
        }

        /// <summary>The brawl's rules as the Data folder has them, loaded anew.</summary>
        public static BrawlRules Rules() => BrawlRules.LoadDefault(Root);

        /// <summary>The bots' profile of a tier, the data's (the Godot tests' load of data/bots).</summary>
        public static BotProfile Bot(string tier = "normal") => BotProfile.ForTier(Root, tier)!;

        /// <summary>
        /// A profile made to go at any seat it can reach, wherever it stands, as the battle
        /// royale's bots went before every match was played for survival: off its perch at full
        /// score (survival_hunt_scale 1) and with no wander to pull it to the high ground
        /// instead (wander_weight 0) — for the tests of how a bot gets to a seat, not whether
        /// it would. A copy; the profile given is left as it was.
        /// </summary>
        public static BotProfile GoesAtAnyone(BotProfile profile)
        {
            BotProfile anyone = profile.Copy();
            anyone.SurvivalHuntScale = 1.0;
            anyone.WanderWeight = 0.0;
            return anyone;
        }

        /// <summary>One bot of a config's tier per seat (the Godot game's BotInputSource.fill).</summary>
        public static List<InputSource> Bots(MatchConfig config) =>
            BotInputSource.Fill(config, BotProfile.ForTier(config.DataRoot, config.BotTier)!);

        /// <summary>A config's match with every seat a bot of its tier (tools/run_match.gd's bots_only).</summary>
        public static MatchRunner BotsOnly(MatchConfig config) => new MatchRunner(MatchSim.Create(config), Bots(config));

        /// <summary>The spatial indexes' cells as the Data folder has them (IndexRules.load_default).</summary>
        public static IndexRules Grid() => IndexRules.LoadDefault(Root);

        /// <summary>A ship's Surfaces over a layout, on the Data folder's grid: Surfaces.new(layout).</summary>
        public static Surfaces Surfaces(ShipLayout layout) => new Surfaces(layout, Grid());

        /// <summary>A ship's layout as it was exported, unread (Layout loads it).</summary>
        public static JsonValue Ship(string name) => File("ships/" + name + ".json");

        /// <summary>
        /// A ship's structure, loaded anew: as the Godot game holds it, every component of a
        /// vector the 32-bit float Godot's vectors keep (DataReader).
        /// </summary>
        public static ShipStructure Structure(string name)
        {
            JsonValue? structure = Ship(name).Field("structure");
            Assert.That(structure, Is.Not.Null, name);
            return SinkingLoaders.ReadShipStructure(structure!, "ships/" + name + ".json.structure");
        }

        /// <summary>
        /// A ship's structure as the Godot game steps it (SinkStepper), loaded anew, with the
        /// panels of her watertight walls (SinkFailures.Panels) made
        /// here, their centres and sizes rounded to the 32-bit floats Godot's vectors keep them
        /// as, and put among her openings, shut — where the stepper compiles them, after every
        /// other, in the same order. Her walls are left flat, bottom to top, so the stepper
        /// makes no panel of its own; they still say which openings a hit weakens. The one
        /// rounding of the stepper's own that no rounding of her data stands in for.
        /// </summary>
        public static ShipStructure StructureAsGodotSteps(string name)
        {
            return WithPanelsAsGodotHolds(Structure(name));
        }

        /// <summary>The panels of a structure's walls put among her openings, as StructureAsGodotSteps does.</summary>
        public static ShipStructure WithPanelsAsGodotHolds(ShipStructure structure)
        {
            foreach (ShipOpening panel in SinkFailures.Panels(structure))
            {
                Assert.That(panel.CanFail(), Is.True, panel.Name + " would not be compiled as an opening of hers");
                panel.Centre = AsFloats(panel.Centre);
                panel.Size = AsFloats(panel.Size);
                structure.Openings.Add(panel);
            }

            foreach (ShipWall wall in structure.Walls)
            {
                wall.Top = wall.Bottom;
            }

            return structure;
        }

        /// <summary>
        /// A hit's damage as the Godot game holds it: each gash's centre and size, and its
        /// trace, rounded to the 32-bit floats Godot's vectors keep them as (HitMapper works
        /// them out in doubles and keeps them in a Vector3). The same damage, changed in place.
        /// </summary>
        public static HitDamage DamageAsGodotHolds(HitDamage damage)
        {
            foreach (ShipOpening opening in damage.Openings)
            {
                opening.Centre = AsFloats(opening.Centre);
                opening.Size = AsFloats(opening.Size);
            }

            for (int index = 0; index < damage.Trace.Length; index++)
            {
                damage.Trace[index] = AsFloats(damage.Trace[index]);
            }

            return damage;
        }

        /// <summary>
        /// A sinking scenario, loaded anew, by its file's name under Data/sinking: as the Godot
        /// game holds it, its pivot, its waves' band and every band its hit is drawn from the
        /// 32-bit floats Godot keeps them as (DataReader).
        /// </summary>
        public static SinkScenario Scenario(string name)
        {
            string file = "sinking/" + name + ".json";
            return SinkingLoaders.ReadSinkScenario(File(file), file, new DataFiles(Root));
        }

        /// <summary>
        /// A sinking scenario of the reference's, loaded anew (Scenario): the one hit its bands
        /// draw, which the ported tests' seeds were timed on, where the game's draws its wounds
        /// from causes (the Rust game's ADR 0146), within a test of the game's or of the reference's.
        /// </summary>
        public static SinkScenario ReferenceScenario(string name)
        {
            string file = "sinking/" + name + ".json";
            string path = Path.Combine(ReferenceRoot, file);
            return SinkingLoaders.ReadSinkScenario(Json.Parse(System.IO.File.ReadAllText(path)), file, new DataFiles(ReferenceRoot));
        }

        /// <summary>The sea's constants, loaded anew.</summary>
        public static SeaPhysics Sea() => SeaPhysics.LoadDefault(Root);

        /// <summary>
        /// The sea's constants with the physics held to a step of some seconds (the Godot
        /// tests' SimFixtures.held_at).
        /// </summary>
        public static SeaPhysics HeldAt(double seconds)
        {
            SeaPhysics held = Sea();
            held.StepMin = seconds;
            held.StepMax = seconds;
            return held;
        }

        /// <summary>
        /// The steamer's match hit on a seed in her open sea, as the must-sink rule chooses
        /// it; worked out once (the Godot tests' SimFixtures.match_hit and match_hits).
        /// </summary>
        public static MustSink.Choice MatchHit(long seed)
        {
            string key = Root + "|" + seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
            lock (MatchHits)
            {
                if (!MatchHits.TryGetValue(key, out MustSink.Choice? choice))
                {
                    choice = MustSink.Choose(
                        Structure("steamer"), ReferenceScenario("steamer_open_sea"), SeedStreams.Derive(seed, "sink"), Sea());
                    MatchHits.Add(key, choice);
                }

                return choice;
            }
        }

        private static readonly Dictionary<string, MustSink.Choice> MatchHits = new Dictionary<string, MustSink.Choice>();

        private static Vec3 AsFloats(Vec3 value) => new Vec3((float)value.X, (float)value.Y, (float)value.Z);

        /// <summary>A number a Godot vector holds, as GDScript's %s writes it: the 32-bit float's own text.</summary>
        public static string Text(double held)
        {
            float single = (float)held;
            if (float.IsNaN(single))
            {
                return "nan";
            }

            if (float.IsInfinity(single))
            {
                return single > 0.0f ? "inf" : "-inf";
            }

            string text = single.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            return text.IndexOf('.') < 0 && text.IndexOf('E') < 0 ? text + ".0" : text;
        }

        /// <summary>A vector as GDScript's %s writes a Vector2.</summary>
        public static string Text(Vec2 value) => "(" + Text(value.X) + ", " + Text(value.Y) + ")";

        /// <summary>A vector as GDScript's %s writes a Vector3.</summary>
        public static string Text(Vec3 value) => "(" + Text(value.X) + ", " + Text(value.Y) + ", " + Text(value.Z) + ")";

        /// <summary>A rectangle as GDScript's %s writes a Rect2.</summary>
        public static string Text(Rect2 value) => "[P: " + Text(value.Position) + ", S: " + Text(value.Size) + "]";

        /// <summary>A number to two decimals: GDScript's %.2f.</summary>
        public static string Hundredths(double value) =>
            value.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>SimFixtures.platform_named: the index of a layout's platform by its name.</summary>
        public static int PlatformNamed(ShipLayout layout, string platformName)
        {
            for (int index = 0; index < layout.Platforms.Count; index++)
            {
                if (layout.Platforms[index].Name == platformName)
                {
                    return index;
                }
            }

            return Core.Surfaces.None;
        }

        /// <summary>SimFixtures.crate: a crate as the steamer carries them, its underside at a point.</summary>
        public static ShipProp Crate(Vec3 at)
        {
            ShipProp first;
            lock (Parsed)
            {
                crate ??= Layout("steamer").Props[0];
                first = crate;
            }

            ShipProp made = new ShipProp();
            made.Kinds = first.Kinds;
            made.Kind = first.Kind;
            made.Railing = first.Railing;
            made.FacingDeg = first.FacingDeg;
            made.Radius = first.Radius;
            made.Height = first.Height;
            made.Mass = first.Mass;
            made.GripAngleDeg = first.GripAngleDeg;
            made.Friction = first.Friction;
            made.Pos = at;
            return made;
        }

        /// <summary>The steamer's first prop as loaded, never handed out: what Crate copies.</summary>
        private static ShipProp? crate;

        /// <summary>
        /// SimFixtures.lifebuoy: a lifebuoy (#273) at a point — its underside on the deck, or,
        /// hung on a railing span, the point of the span it hangs from at its deck's height —
        /// of its kind's size, as the ships carry them.
        /// </summary>
        public static ShipProp Lifebuoy(Vec3 at, int railing = -1)
        {
            PropKinds kinds = new PropKinds(Root);
            PropKind kind = kinds.Named("lifebuoy")!;
            ShipProp made = new ShipProp();
            made.Kinds = kinds;
            made.Kind = "lifebuoy";
            made.Railing = railing;
            made.Pos = at;
            made.Radius = kind.Radius;
            made.Height = kind.Height;
            made.Mass = 2.5;
            made.GripAngleDeg = 20.0;
            made.Friction = 3.0;
            return made;
        }

        /// <summary>SimFixtures.crated: a layout — the flat deck, when none is given — carrying some crates and no other.</summary>
        public static ShipLayout Crated(List<ShipProp> crates, ShipLayout? layout = null)
        {
            ShipLayout loaded = layout ?? Layout("flat_deck");
            loaded.Props = crates;
            return loaded;
        }

        /// <summary>SimFixtures.open_deck: the flat deck with its railings taken away, every side an open drop to the sea.</summary>
        public static ShipLayout OpenDeck()
        {
            ShipLayout layout = Layout("flat_deck");
            layout.Railings = new List<ShipRailing>();
            return layout;
        }

        /// <summary>SimFixtures.scenario: a scenario from rows of at, sink, trim_deg, heel_deg.</summary>
        public static SinkScenario ScenarioOf(double[][] rows, double startsAt = 0.0)
        {
            SinkScenario made = new SinkScenario();
            made.StartsAt = startsAt;
            List<SinkKeyframe> keyframes = new List<SinkKeyframe>();
            foreach (double[] row in rows)
            {
                SinkKeyframe keyframe = new SinkKeyframe();
                keyframe.At = row[0];
                keyframe.Sink = row[1];
                keyframe.TrimDeg = row[2];
                keyframe.HeelDeg = row[3];
                keyframes.Add(keyframe);
            }

            made.Keyframes = keyframes;
            return made;
        }

        /// <summary>
        /// SimFixtures.calm: a ship that never moves — held so for HeldSeconds outside the
        /// reference (Held), so a match on her plays on with one seat left.
        /// </summary>
        public static SinkScenario Calm()
        {
            SinkScenario calm = ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 } });
            return OnReference ? calm : Held(calm);
        }

        /// <summary>
        /// SimFixtures.lurch: a lurch at some seconds swinging the heel by so many degrees and
        /// back over a duration, telegraphed a warning ahead, unjittered.
        /// </summary>
        public static SinkEvent Lurch(double at, double heelDeg, double duration = 3.0, double warning = 1.0)
        {
            SinkEvent made = new SinkEvent();
            made.Kind = SinkEvent.EventKind.Lurch;
            made.At = at;
            made.HeelDeg = heelDeg;
            made.Duration = duration;
            made.Warning = warning;
            return made;
        }

        /// <summary>
        /// SimFixtures.collapse: the platforms called a name collapsing at some seconds,
        /// telegraphed a warning ahead, unjittered.
        /// </summary>
        public static SinkEvent Collapse(double at, string platform, double warning = 3.0)
        {
            SinkEvent made = new SinkEvent();
            made.Kind = SinkEvent.EventKind.Collapse;
            made.At = at;
            made.Platform = platform;
            made.Warning = warning;
            return made;
        }

        /// <summary>SimFixtures.with_events: a scenario with some events.</summary>
        public static SinkScenario WithEvents(SinkScenario scenario, List<SinkEvent> events)
        {
            scenario.Events = events;
            return scenario;
        }

        /// <summary>
        /// SimFixtures.surface_points: a point at every corner of every surface of a layout —
        /// platforms, the ends of ramps, blocker tops — at its height there.
        /// </summary>
        public static List<Vec3> SurfacePoints(ShipLayout layout)
        {
            List<Vec3> points = new List<Vec3>();
            List<Rect2> feet = new List<Rect2>();
            List<double> heights = new List<double>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                feet.Add(platform.Area);
                heights.Add(platform.Height);
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                Vec2 reach = new Vec2(blocker.Radius, blocker.Radius).Held();
                Vec2 box = (blocker.Centre - reach).Held();
                feet.Add(blocker.Shape == ShipBlocker.BlockerShape.Box ? blocker.Area : new Rect2(box, reach * 2.0));
                heights.Add(blocker.Top);
            }

            for (int index = 0; index < feet.Count; index++)
            {
                Rect2 area = feet[index];
                foreach (Vec2 corner in new[]
                {
                    area.Position,
                    area.End,
                    new Vec2(area.Position.X, area.End.Y),
                    new Vec2(area.End.X, area.Position.Y),
                })
                {
                    points.Add(new Vec3(corner.X, heights[index], corner.Y).Held());
                }
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                for (int end = 0; end < 2; end++)
                {
                    foreach (Vec2 corner in ramp.EndEdge(end))
                    {
                        points.Add(new Vec3(corner.X, ramp.EndPoint(end).Y, corner.Y).Held());
                    }
                }
            }

            return points;
        }

        /// <summary>SimFixtures.name_of: the name of a layout's platform by its surface, or "" for a ramp, a blocker top or nothing.</summary>
        public static string NameOf(ShipLayout layout, int surface)
        {
            if (surface < 0 || surface >= layout.Platforms.Count)
            {
                return "";
            }

            return layout.Platforms[surface].Name;
        }

        /// <summary>
        /// The schedule a match of a seed makes of a layout and a sinking — calm, when none is
        /// given — as SinkSchedule.for_match does: its sink stream the seed's, her structure
        /// the layout's, her funnels' falls placed on her decks. What a Godot test reads as
        /// SimFixtures.sim(seats, sinking, layout).schedule without stepping the match.
        /// A choice already made stands in for the must-sink rule's own.
        /// </summary>
        public static SinkSchedule MatchSchedule(
            ShipLayout layout, SinkScenario? sinking = null, long seed = 1, MustSink.Choice? chosen = null)
        {
            SinkSchedule schedule = new SinkSchedule(
                sinking ?? Calm(), layout.Freeboard, SeedStreams.Derive(seed, "sink"), layout.Structure, null, chosen, Root);
            schedule.PlaceFalls(layout, Rules().RailingHeight, Grid());
            return schedule;
        }

        /// <summary>
        /// The weak hull's (steamer_weak) match hit on a pinned seed in her open sea, as the
        /// must-sink rule chooses it: worked out once for every suite that reads it.
        /// </summary>
        public static MustSink.Choice WeakChoice(string seedName)
        {
            string key = Root + "|" + seedName;
            lock (WeakChoices)
            {
                if (!WeakChoices.TryGetValue(key, out MustSink.Choice? choice))
                {
                    choice = MustSink.Choose(
                        FixtureStructure("steamer_weak"),
                        ReferenceScenario("steamer_open_sea"),
                        SeedStreams.Derive(PinnedSeed(seedName), "sink"),
                        Sea());
                    WeakChoices.Add(key, choice);
                }

                return choice;
            }
        }

        private static readonly Dictionary<string, MustSink.Choice> WeakChoices = new Dictionary<string, MustSink.Choice>();

        /// <summary>
        /// SimFixtures.breaking's schedule: the weak hull's match on her pinned breaks_in_two
        /// seed, which parts her in two, as a MatchConfig of her (MatchConfig.from_rules on
        /// steamer_weak) has its schedule — over a layout of hers, her sinking baked once.
        /// </summary>
        public static SinkSchedule BreakingSchedule(ShipLayout layout)
        {
            return MatchSchedule(
                layout, ReferenceScenario("steamer_open_sea"), PinnedSeed("breaks_in_two"), WeakChoice("breaks_in_two"));
        }

        /// <summary>SimFixtures.after_parting: the tick some seconds after a schedule's hull first parts.</summary>
        public static int AfterParting(SinkSchedule schedule, double seconds)
        {
            foreach (SinkTimeline.Event happened in schedule.Timeline()!.Events)
            {
                if (happened.Kind == SinkTimeline.EventKind.Parted)
                {
                    return schedule.PhysicsTick(happened.Seconds) + Ticks.FromSeconds(seconds);
                }
            }

            return -1;
        }

        /// <summary>The pose such a match starts in: SimFixtures.sim(seats, sinking, layout).pose().</summary>
        public static ShipPose MatchPose(ShipLayout layout, SinkScenario? sinking = null)
        {
            return MatchSchedule(layout, sinking).PoseAt(0);
        }

        /// <summary>
        /// A layout's Surfaces as a match makes them and honours them at a pose: every prop
        /// stood where it starts, no railing broken (MatchSim.create's surfaces).
        /// </summary>
        public static Surfaces MatchSurfaces(ShipLayout layout, ShipPose pose)
        {
            Surfaces surfaces = Surfaces(layout);
            surfaces.Honour(pose, new List<int>(), PropState.FromLayout(layout));
            return surfaces;
        }

        /// <summary>
        /// SimFixtures.copy_of: a pose of the test's own holding a pose's values, for a test to
        /// change: the schedule's poses are shared and nobody changes them. Its doors,
        /// failures, falls and collapses are its own lists; a piece's pose is the one it was handed.
        /// </summary>
        public static ShipPose CopyOf(ShipPose pose)
        {
            ShipPose made = new ShipPose(pose.Sink, pose.TrimDeg, pose.HeelDeg, pose.Transform);
            made.Levels = pose.Levels;
            made.Pockets = pose.Pockets;
            made.Cells = pose.Cells;
            pose.ShareFronts(made);
            made.Lit = pose.Lit;
            made.DoorsShut = new Dictionary<string, double>(pose.DoorsShut);
            made.Opened = new Dictionary<string, int>(pose.Opened);
            made.Falls = new List<FunnelFall>(pose.Falls);
            made.Felled = new List<FunnelFall>(pose.Felled);
            made.Collapsed = new List<string>(pose.Collapsed);
            made.Collapsing = new List<string>(pose.Collapsing);
            made.BrokenRailings = new List<int>(pose.BrokenRailings);
            made.LurchWarning = pose.LurchWarning;
            made.Lurch = pose.Lurch;
            foreach (ShipPose piece in pose.Pieces)
            {
                made.Pieces.Add(ReferenceEquals(piece, pose) ? made : piece);
            }

            made.Standing = pose.Standing;
            return made;
        }

        /// <summary>A sinking scenario's hit bands, loaded anew.</summary>
        public static HitBands Bands(string scenario)
        {
            JsonValue? hit = File("sinking/" + scenario + ".json").Field("hit");
            Assert.That(hit, Is.Not.Null, scenario);
            return SinkingLoaders.ReadHitBands(hit!, "sinking/" + scenario + ".json.hit");
        }

        /// <summary>The match rules of a file under Data/match, loaded anew: the default match's when none is named.</summary>
        public static MatchRules MatchRules(string name = "default")
        {
            return Core.MatchRules.Load(Root, "match/" + name + ".json");
        }

        /// <summary>
        /// SimFixtures.config: a match on the flat deck, or on a layout when one is given, on a
        /// calm sea unless a sinking is — held at its last keyframe for HeldSeconds (Held), so
        /// a match of one seat plays on as it did under the Godot game's battle royale: every
        /// match here is played for survival, over once one seat is left and her sinking is,
        /// and a fixture's sinking is over in seconds or at once. Within a [Reference] test,
        /// the reference's match: its sinking as given, its rules the reference's (AsReference).
        /// </summary>
        public static MatchConfig Config(int seats, SinkScenario? sinking = null, long seed = 1, ShipLayout? layout = null)
        {
            if (OnReference)
            {
                return AsReference(ConfigOver(seats, sinking ?? Calm(), seed, layout));
            }

            return ConfigOver(seats, Held(sinking ?? Calm()), seed, layout);
        }

        /// <summary>
        /// A match on a sinking as it is given, not held: over at its last keyframe — a scene
        /// after her plunge, where a lone seat left has outlasted her at once.
        /// </summary>
        public static MatchConfig ConfigOver(int seats, SinkScenario sinking, long seed = 1, ShipLayout? layout = null)
        {
            return new MatchConfig(Root, seed, seats, Rules(), layout ?? Layout("flat_deck"), sinking);
        }

        /// <summary>How long Held holds a fixture's sinking at its last keyframe: an hour, longer than any test plays.</summary>
        public const double HeldSeconds = 3600.0;

        /// <summary>
        /// A scenario of keyframes held at its last until HeldSeconds, a copy: a match of one
        /// seat on a fixture over in seconds would otherwise end then, before what the test plays
        /// has happened. One the physics sinks is left as it is: her timeline says when she is over.
        /// </summary>
        public static SinkScenario Held(SinkScenario scenario)
        {
            if (scenario.IsPhysical() || scenario.Keyframes.Count == 0)
            {
                return scenario;
            }

            SinkKeyframe last = scenario.Keyframes[scenario.Keyframes.Count - 1];
            if (last.At >= HeldSeconds)
            {
                return scenario;
            }

            SinkScenario held = scenario.Copy();
            SinkKeyframe kept = new SinkKeyframe();
            kept.At = HeldSeconds;
            kept.Sink = last.Sink;
            kept.TrimDeg = last.TrimDeg;
            kept.HeelDeg = last.HeelDeg;
            held.Keyframes.Add(kept);
            return held;
        }

        /// <summary>
        /// A config set to play the reference's rules where the game's part from them: the
        /// battle royale's end (MatchConfig.LastStanding), which the Godot game played unless its
        /// data chose survival. What a test held to the Godot game's answers plays; Config gives
        /// it within a [Reference] test, and a test that makes its config otherwise asks for it.
        /// A rule the game changes later is put back here too, behind its own switch: no
        /// scrambling and no holds (BrawlRules.ScrambleAndHang, the Rust game's ADR 0106), and no
        /// fine steps for fast bodies (BrawlRules.FastRadii, its ADR 0110), which the reference's
        /// data has none of, and its rules here are a copy of the game's without.
        /// </summary>
        public static MatchConfig AsReference(MatchConfig config)
        {
            config.LastStanding = true;
            if (config.Rules.ScrambleAndHang || !double.IsPositiveInfinity(config.Rules.FastRadii))
            {
                config.Rules = ReferenceRules(config.Rules);
            }

            return config;
        }

        /// <summary>
        /// Brawl rules as the reference plays them: a copy of these without scrambling and holds
        /// (BrawlRules.ScrambleAndHang) or fine steps (BrawlRules.FastRadii), which its data has
        /// none of.
        /// </summary>
        public static BrawlRules ReferenceRules(BrawlRules rules)
        {
            BrawlRules reference = rules.Copy();
            reference.ScrambleAndHang = false;
            reference.FastRadii = double.PositiveInfinity;
            return reference;
        }

        /// <summary>SimFixtures.HOLD_AFT, HOLD_LENGTH and HOLD_FLOOR: where BelowDecks' holds start aft, how long each is, and how far under the main deck their floors stand.</summary>
        public const double HoldAft = -12.0;
        public const double HoldLength = 5.0;
        public const double HoldFloor = -2.0;

        /// <summary>
        /// SimFixtures.below_decks: the flat deck with some holds under it (#307) — rooms below
        /// her main deck, HoldFloor down, side by side aft to fore from the deck's after end,
        /// HoldLength long and a gap apart, each its own floor and one bonus spot in its middle.
        /// </summary>
        public static ShipLayout BelowDecks(int holds = 1)
        {
            ShipLayout layout = Layout("flat_deck");
            List<ShipPlatform> platforms = new List<ShipPlatform>(layout.Platforms);
            List<ShipRoom> rooms = new List<ShipRoom>();
            List<ShipBonusSpot> spots = new List<ShipBonusSpot>();
            for (int index = 0; index < holds; index++)
            {
                ShipPlatform bottom = new ShipPlatform();
                bottom.Name = "hold";
                bottom.Area = new Rect2(HoldAft + (index * (HoldLength + 1.0)), -3.0, HoldLength, 6.0);
                bottom.Height = HoldFloor;
                platforms.Add(bottom);
                ShipRoom hold = new ShipRoom();
                hold.Name = "hold";
                hold.Area = bottom.Area;
                hold.FloorHeight = HoldFloor;
                rooms.Add(hold);
                ShipBonusSpot spot = new ShipBonusSpot();
                spot.Point = HoldSpot(index);
                spot.Room = index;
                spots.Add(spot);
            }

            layout.Platforms = platforms;
            layout.Rooms = rooms;
            layout.BonusSpots = spots;
            return layout;
        }

        /// <summary>SimFixtures.hold_spot: where BelowDecks' hold has its bonus spot, the middle of its floor.</summary>
        public static Vec3 HoldSpot(int index)
        {
            return new Vec3(HoldAft + (index * (HoldLength + 1.0)) + (HoldLength * 0.5), HoldFloor, 0.0);
        }

        private static readonly Dictionary<string, BonusKind> BonusKinds = new Dictionary<string, BonusKind>();

        /// <summary>
        /// A kind of bonus of the Data folder's (Data/bonuses/NAME.json), the one object every
        /// test reads, as the Godot game's load hands out one resource a file: a test that
        /// changes it changes it back.
        /// </summary>
        public static BonusKind BonusKindNamed(string name)
        {
            string key = Root + "|" + name;
            lock (BonusKinds)
            {
                if (!BonusKinds.TryGetValue(key, out BonusKind? kind))
                {
                    string relative = "bonuses/" + name + ".json";
                    kind = RulesLoaders.ReadBonusKind(File(relative), relative);
                    kind.ResourcePath = relative;
                    BonusKinds.Add(key, kind);
                }

                return kind;
            }
        }

        public static BonusKind DoubleLife() => BonusKindNamed("double_life");

        public static BonusKind HighJump() => BonusKindNamed("high_jump");

        public static BonusKind Steady() => BonusKindNamed("steady");

        public static BonusKind StrongArms() => BonusKindNamed("strong_arms");

        public static BonusKind SureFooting() => BonusKindNamed("sure_footing");

        /// <summary>SimFixtures.plain_kind: a kind of bonus of Double life's size that gives nothing, a test's second kind.</summary>
        public static BonusKind PlainKind()
        {
            BonusKind made = new BonusKind();
            made.Title = "Plain";
            made.Radius = DoubleLife().Radius;
            made.Height = DoubleLife().Height;
            return made;
        }

        /// <summary>
        /// SimFixtures.bonus_rules: bonus rules (#307) of some kinds — Double life alone when
        /// none are given, every one as likely — the first coming first seconds in, then every
        /// interval give or take jitter, with no ceiling aboard (Rust ADR 0104).
        /// </summary>
        public static BonusRules BonusRulesOf(
            double first = 1.0, double interval = 45.0, double jitter = 0.0, List<BonusKind>? kinds = null)
        {
            BonusRules made = new BonusRules();
            List<BonusKind> playing = new List<BonusKind> { DoubleLife() };
            if (kinds != null && kinds.Count != 0)
            {
                playing = kinds;
            }

            made.Kinds = playing;
            made.Odds = new double[made.Kinds.Count];
            for (int index = 0; index < made.Odds.Length; index++)
            {
                made.Odds[index] = 1.0;
            }

            made.First = first;
            made.Interval = interval;
            made.Jitter = jitter;
            return made;
        }

        /// <summary>
        /// SimFixtures.bonus_rules_copy: a copy of some rules and of each of their kinds, for a
        /// test to change without changing the loaded data every other test reads.
        /// </summary>
        public static BonusRules BonusRulesCopy(BonusRules rules)
        {
            BonusRules copy = rules.Copy();
            List<BonusKind> kinds = new List<BonusKind>();
            foreach (BonusKind kind in rules.Kinds)
            {
                kinds.Add(kind.Copy());
            }

            copy.Kinds = kinds;
            return copy;
        }
    }
}
