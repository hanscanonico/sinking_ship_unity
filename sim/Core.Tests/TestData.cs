using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core.Data;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The exported data the tests read: the repo's Data folder, each file parsed once.
    /// Every call loads fresh objects, so a test may change what it is given.
    /// </summary>
    public static class TestData
    {
        /// <summary>Every ship with a structure, as tests/unit/core/test_ship_structure_lint.gd finds them.</summary>
        public static readonly string[] Structured =
        {
            "barque", "ferry", "freighter", "small_titanic", "steamer", "titanic", "trawler", "tug",
        };

        private static readonly Dictionary<string, JsonValue> Parsed = new Dictionary<string, JsonValue>();
        private static string? root;

        /// <summary>The Data folder: beside Packages, up from where the tests run.</summary>
        public static string Root
        {
            get
            {
                if (root == null)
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

                    root = Path.Combine(folder.FullName, "Data");
                }

                return root;
            }
        }

        /// <summary>A data file's JSON, by its path under Data.</summary>
        public static JsonValue File(string relative)
        {
            lock (Parsed)
            {
                if (!Parsed.TryGetValue(relative, out JsonValue? value))
                {
                    value = Json.Parse(System.IO.File.ReadAllText(Path.Combine(Root, relative)));
                    Parsed.Add(relative, value);
                }

                return value;
            }
        }

        /// <summary>A ship's layout as it was exported; her layout's own loader comes with ShipLayout.</summary>
        public static JsonValue Ship(string name) => File("ships/" + name + ".json");

        /// <summary>A ship's structure, loaded anew.</summary>
        public static ShipStructure Structure(string name)
        {
            JsonValue? structure = Ship(name).Field("structure");
            Assert.That(structure, Is.Not.Null, name);
            return SinkingLoaders.ReadShipStructure(structure!, "ships/" + name + ".json.structure");
        }

        /// <summary>
        /// A ship's structure as the Godot game holds it, loaded anew: every component of a
        /// vector — an outline's point, a cell's corner or shipping edge, a mass item's centre
        /// and stretch, an opening's centre and size, a wall's span, a fitting's foot — rounded
        /// to the 32-bit float Godot's vectors keep, where the sim keeps
        /// the double nearest its text. What the sinking physics reads of her and no more:
        /// from the same bits it answers as Godot's does, to the last one.
        /// </summary>
        public static ShipStructure StructureAsGodotHolds(string name)
        {
            ShipStructure structure = Structure(name);
            foreach (HullSection section in structure.Sections)
            {
                for (int index = 0; index < section.Outline.Length; index++)
                {
                    section.Outline[index] = AsFloats(section.Outline[index]);
                }
            }

            foreach (FloodCell cell in structure.Cells)
            {
                cell.Low = AsFloats(cell.Low);
                cell.High = AsFloats(cell.High);
                for (int index = 0; index < cell.ShippingEdges.Length; index++)
                {
                    cell.ShippingEdges[index] = AsFloats(cell.ShippingEdges[index]);
                }
            }

            foreach (MassItem item in structure.Mass)
            {
                item.Centre = AsFloats(item.Centre);
                item.Along = AsFloats(item.Along);
            }

            foreach (ShipOpening opening in structure.Openings)
            {
                opening.Centre = AsFloats(opening.Centre);
                opening.Size = AsFloats(opening.Size);
            }

            foreach (ShipWall wall in structure.Walls)
            {
                wall.Span = AsFloats(wall.Span);
            }

            foreach (ShipFitting fitting in structure.Fittings)
            {
                fitting.Base = AsFloats(fitting.Base);
            }

            return structure;
        }

        /// <summary>
        /// A ship's structure as the Godot game steps it (SinkStepper), loaded anew: as Godot
        /// holds it, and with the panels of her watertight walls (SinkFailures.Panels) made
        /// here, their centres and sizes rounded to the 32-bit floats Godot's vectors keep them
        /// as, and put among her openings, shut — where the stepper compiles them, after every
        /// other, in the same order. Her walls are left flat, bottom to top, so the stepper
        /// makes no panel of its own; they still say which openings a hit weakens. The one
        /// rounding of the stepper's own that no rounding of her data stands in for.
        /// </summary>
        public static ShipStructure StructureAsGodotSteps(string name)
        {
            return WithPanelsAsGodotHolds(StructureAsGodotHolds(name));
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

        /// <summary>A sinking scenario, loaded anew, by its file's name under Data/sinking.</summary>
        public static SinkScenario Scenario(string name)
        {
            string file = "sinking/" + name + ".json";
            return SinkingLoaders.ReadSinkScenario(File(file), file, new DataFiles(Root));
        }

        /// <summary>
        /// A sinking scenario as the Godot game holds it, loaded anew: its vectors — its
        /// pivot, its waves' band and every band its hit is drawn from — rounded to the 32-bit
        /// floats Godot keeps them as.
        /// </summary>
        public static SinkScenario ScenarioAsGodotHolds(string name)
        {
            SinkScenario scenario = Scenario(name);
            scenario.Pivot = AsFloats(scenario.Pivot);
            scenario.WaveHeight = AsFloats(scenario.WaveHeight);
            HitBands? bands = scenario.Hit;
            if (bands != null)
            {
                bands.Moment = AsFloats(bands.Moment);
                bands.StartX = AsFloats(bands.StartX);
                bands.Length = AsFloats(bands.Length);
                bands.Depth = AsFloats(bands.Depth);
                bands.Width = AsFloats(bands.Width);
                bands.Bite = AsFloats(bands.Bite);
                bands.Unevenness = AsFloats(bands.Unevenness);
            }

            return scenario;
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
            lock (MatchHits)
            {
                if (!MatchHits.TryGetValue(seed, out MustSink.Choice? choice))
                {
                    choice = MustSink.Choose(
                        Structure("steamer"), Scenario("steamer_open_sea"), SeedStreams.Derive(seed, "sink"), Sea());
                    MatchHits.Add(seed, choice);
                }

                return choice;
            }
        }

        private static readonly Dictionary<long, MustSink.Choice> MatchHits = new Dictionary<long, MustSink.Choice>();

        private static Vec2 AsFloats(Vec2 value) => new Vec2((float)value.X, (float)value.Y);

        private static Vec3 AsFloats(Vec3 value) => new Vec3((float)value.X, (float)value.Y, (float)value.Z);

        /// <summary>A sinking scenario's hit bands, loaded anew.</summary>
        public static HitBands Bands(string scenario)
        {
            JsonValue? hit = File("sinking/" + scenario + ".json").Field("hit");
            Assert.That(hit, Is.Not.Null, scenario);
            return SinkingLoaders.ReadHitBands(hit!, "sinking/" + scenario + ".json.hit");
        }
    }
}
