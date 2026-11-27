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
        /// and stretch — rounded to the 32-bit float Godot's vectors keep, where the sim keeps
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

            return structure;
        }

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
