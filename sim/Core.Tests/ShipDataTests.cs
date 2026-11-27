using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core.Data;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Every exported ship loads, part for part what the Godot game holds: the counts are
    /// what tools/export_godot_data.gd printed as it wrote them, and the answers what
    /// tools/godot_goldens/ship_structure.gd printed from the Godot game's own
    /// ShipStructure and CellMap. Godot's vectors hold 32-bit floats and this sim's 64-bit
    /// ones, so what passed through one is held to a float's precision.
    /// </summary>
    public class ShipDataTests
    {
        /// <summary>
        /// Per ship: platforms, ramps, blockers, railings, ladders, bonus spots; then her
        /// structure's sections, cells, walls, openings, mass and fittings, none for the
        /// one ship with no structure.
        /// </summary>
        private static readonly object[] Ships =
        {
            new object[] { "barque", new[] { 29, 12, 84, 67, 2, 5 }, new[] { 29, 12, 6, 54, 16, 2 } },
            new object[] { "ferry", new[] { 24, 9, 117, 107, 2, 2 }, new[] { 33, 16, 10, 116, 10, 7 } },
            new object[] { "flat_deck", new[] { 1, 0, 0, 4, 0, 0 }, new int[0] },
            new object[] { "freighter", new[] { 13, 6, 172, 173, 4, 1 }, new[] { 52, 20, 10, 185, 10, 7 } },
            new object[] { "small_titanic", new[] { 347, 112, 1314, 701, 4, 88 }, new[] { 40, 84, 15, 491, 11, 33 } },
            new object[] { "steamer", new[] { 97, 37, 199, 102, 2, 25 }, new[] { 28, 18, 8, 109, 13, 6 } },
            new object[] { "titanic", new[] { 1385, 143, 11260, 1225, 4, 1603 }, new[] { 419, 121, 23, 614, 11, 33 } },
            new object[] { "trawler", new[] { 45, 17, 84, 67, 2, 8 }, new[] { 20, 13, 6, 69, 9, 5 } },
            new object[] { "tug", new[] { 17, 5, 48, 32, 2, 2 }, new[] { 22, 9, 3, 29, 11, 5 } },
        };

        [Test]
        public void EveryShipFileIsListed()
        {
            List<string> found = new List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(TestData.Root, "ships"), "*.json"))
            {
                found.Add(Path.GetFileNameWithoutExtension(file));
            }

            found.Sort(string.CompareOrdinal);
            List<string> listed = new List<string>();
            foreach (object[] ship in Ships)
            {
                listed.Add((string)ship[0]);
            }

            Assert.That(found, Is.EqualTo(listed));
        }

        [TestCaseSource(nameof(Ships))]
        public void AShipLoadsPartForPart(string name, int[] parts, int[] structured)
        {
            // Her layout's own fields, her rooms and her props wait for the slices that port
            // ShipLayout, ShipRoom and ShipProp: skipped here by name, so a field the export
            // gains still fails this test.
            DataReader reader = new DataReader(TestData.Ship(name), "ShipLayout", "ships/" + name + ".json");
            foreach (string later in new[]
            {
                "freeboard", "deck_thickness", "spawns", "min_seats", "max_seats", "props", "rooms", "dressed",
                "white_above",
            })
            {
                reader.Skip(later);
            }

            List<ShipPlatform> platforms = reader.ReadObjects("platforms", ShipLoaders.ReadShipPlatform);
            List<ShipRamp> ramps = reader.ReadObjects("ramps", ShipLoaders.ReadShipRamp);
            List<ShipBlocker> blockers = reader.ReadObjects("blockers", ShipLoaders.ReadShipBlocker);
            List<ShipRailing> railings = reader.ReadObjects("railings", ShipLoaders.ReadShipRailing);
            List<ShipLadder> ladders = reader.ReadObjects("ladders", ShipLoaders.ReadShipLadder);
            List<ShipBonusSpot> spots = reader.ReadObjects("bonus_spots", ShipLoaders.ReadShipBonusSpot);
            JsonValue? exported = reader.ReadObject("structure");
            reader.End();

            Assert.That(
                new[] { platforms.Count, ramps.Count, blockers.Count, railings.Count, ladders.Count, spots.Count },
                Is.EqualTo(parts));
            foreach (ShipRailing railing in railings)
            {
                Assert.That(railing.Platform, Is.InRange(0, platforms.Count - 1));
            }

            if (structured.Length == 0)
            {
                Assert.That(exported, Is.Null, "a ship with no structure");
                return;
            }

            Assert.That(exported, Is.Not.Null);
            ShipStructure structure = SinkingLoaders.ReadShipStructure(exported!, reader.At("structure"));
            Assert.That(
                new[]
                {
                    structure.Sections.Count, structure.Cells.Count, structure.Walls.Count, structure.Openings.Count,
                    structure.Mass.Count, structure.Fittings.Count,
                },
                Is.EqualTo(structured));
            Assert.That(structure.Problems(), Is.Empty);
            Assert.That(structure.SureHit, Is.Not.Null);
        }

        [Test]
        public void EveryStructureAnswersAsTheGodotGameDoes()
        {
            int ships = 0;
            foreach (string line in ShipStructureGoldens.Lines)
            {
                string[] told = line.Split(' ');
                if (told[0] != "ship")
                {
                    continue;
                }

                ships++;
                string name = told[1];
                ShipStructure structure = TestData.Structure(name);
                Assert.That(structure.Problems().Count, Is.EqualTo(int.Parse(told[3], CultureInfo.InvariantCulture)));

                // Her data are Godot's bits (DataReader), so what Godot sums in doubles is held to
                // the last digits of its text: before the loaders read a vector as its 32-bit
                // float her mass centre and her volume stood up to 1e-5 m and 1e-6 of her off.
                Assert.That(structure.Length(), Is.EqualTo(Number(told[5])), name + " length");
                Assert.That(structure.TotalMass(), Is.EqualTo(Number(told[7])), name + " mass");
                double[] centre = structure.MassCentre();
                for (int axis = 0; axis < 3; axis++)
                {
                    Assert.That(centre[axis], Is.EqualTo(Number(told[9 + axis])).Within(1e-12), name + " centre");
                }

                double volume = 0.0;
                foreach (FloodCell cell in structure.Cells)
                {
                    volume += cell.Volume();
                }

                double expectedVolume = Number(told[13]);
                Assert.That(volume, Is.EqualTo(expectedVolume).Within(expectedVolume * 1e-12), name + " volume");

                double aft = structure.Sections[0].X - (structure.Sections[0].Length * 0.5);
                int at = 15;
                for (int step = 0; step < 7; step++)
                {
                    double x = aft + (structure.Length() * (step + 0.5) / 7.0);
                    double[] heights =
                    {
                        structure.WaterlineY, SimMath.Lerp(structure.KeelY, structure.WaterlineY, 0.5),
                    };
                    foreach (double y in heights)
                    {
                        double breadth = structure.HalfBreadth(x, y, step % 2 == 0 ? 1 : -1);
                        // A half breadth read straight off an outline's point is a 32-bit float,
                        // which the script's var_to_str wrote as its short text (14.0208 for
                        // 14.02079963684082): up to 4e-7 m off on these ships.
                        Assert.That(breadth, Is.EqualTo(Number(told[at])).Within(1e-6), name + " breadth " + step);
                        at++;
                    }
                }

                Assert.That(told[at], Is.EqualTo("under"));
                Assert.That(told[at + 2], Is.EqualTo("cells"));
                string[] expectedCells = told[at + 3].Split(',');
                CellMap cells = new CellMap(structure);
                Assert.That(cells.Count(), Is.EqualTo(structure.Cells.Count));
                Aabb box = default;
                for (int index = 0; index < structure.Cells.Count; index++)
                {
                    FloodCell cell = structure.Cells[index];
                    Aabb one = new Aabb(cell.Low, cell.High - cell.Low);
                    box = index == 0 ? one : box.Merge(one);
                }

                SimRng rng = new SimRng(635);
                int under = 0;
                List<string> differing = new List<string>();
                for (int index = 0; index < expectedCells.Length; index++)
                {
                    double px = rng.Randf();
                    double py = rng.Randf();
                    double pz = rng.Randf();
                    Vec3 point = box.Position + (box.Size * new Vec3(px, py, pz));
                    int found = cells.CellAt(point);
                    if (found != int.Parse(expectedCells[index], CultureInfo.InvariantCulture))
                    {
                        differing.Add(point + ": " + found + ", Godot " + expectedCells[index]);
                    }

                    under += cells.CellsUnder(point).Count;
                }

                Assert.That(differing, Is.Empty, name + " cells");
                Assert.That(under, Is.EqualTo(int.Parse(told[at + 1], CultureInfo.InvariantCulture)), name + " under");
            }

            Assert.That(ships, Is.EqualTo(TestData.Structured.Length));
        }

        [Test]
        public void EveryScenarioHasBandsToDrawFrom()
        {
            int scenarios = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(TestData.Root, "sinking"), "*.json"))
            {
                HitBands bands = TestData.Bands(Path.GetFileNameWithoutExtension(file));
                Assert.That(bands.Problems(), Is.Empty, file);
                scenarios++;
            }

            Assert.That(scenarios, Is.EqualTo(14));
        }

        [Test]
        public void TheSeaLoads()
        {
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            Assert.That(sea.Problems(), Is.Empty);
            Assert.That(sea.Gravity, Is.EqualTo(9.81));
            Assert.That(sea.AirPressure, Is.EqualTo(101325.0));
            Assert.That(sea.Permeability(FloodCell.CellKind.Cargo), Is.EqualTo(0.7));
            Assert.That(sea.Permeability(FloodCell.CellKind.OpenWell), Is.EqualTo(1.0));
            Assert.That(sea.SeabedContacts, Is.GreaterThanOrEqualTo(1));

            FloodCell cell = new FloodCell { Kind = FloodCell.CellKind.Cargo };
            Assert.That(cell.PermeabilityIn(sea), Is.EqualTo(0.7));
            cell.Permeability = 0.25;
            Assert.That(cell.PermeabilityIn(sea), Is.EqualTo(0.25));
        }

        private static double Number(string text) =>
            double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
