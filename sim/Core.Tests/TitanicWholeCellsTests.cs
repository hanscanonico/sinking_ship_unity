using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_whole_cells.gd, test for test. A
    /// cell of the Titanic's her sections fill but for their outlines' simplifying is
    /// whole (#365): tools/gen_titanic.py writes a fill at or over SHAPE_WHOLE, read to the
    /// four decimals it is written to, as shape 1, so no cell pokes out of her (CellMap
    /// asking her hull of every point of it) by the luck of the fourth decimal. Once her
    /// boiler room 2 was such a cell, a hair under whole, and the room behind its watertight
    /// door stood sealed from the walk graph; her sisters' C deck cell over x 19.18–36.46
    /// (c_deck_3) was still written 0.9999, its fill a hair under SHAPE_WHOLE before rounding.
    /// Her sisters are read as their structures alone (TestData.FixtureStructure).
    /// </summary>
    public class TitanicWholeCellsTests
    {
        /// <summary>gen_titanic.py's SHAPE_WHOLE.</summary>
        private const double ShapeWhole = 0.9999;

        [Test]
        public void NoCellOfHersIsAHairUnderWhole()
        {
            KeyValuePair<string, ShipStructure>[] ships =
            {
                new KeyValuePair<string, ShipStructure>("titanic", TestData.Structure("titanic")),
                new KeyValuePair<string, ShipStructure>(
                    "titanic_olympic_1913", TestData.FixtureStructure("titanic_olympic_1913")),
                new KeyValuePair<string, ShipStructure>("titanic_britannic", TestData.FixtureStructure("titanic_britannic")),
            };
            foreach (KeyValuePair<string, ShipStructure> ship in ships)
            {
                List<string> near = new List<string>();
                foreach (FloodCell cell in ship.Value.Cells)
                {
                    if (cell.Shape >= ShapeWhole && cell.Shape < 1.0)
                    {
                        near.Add(cell.Name + " " + cell.Shape.ToString("R", CultureInfo.InvariantCulture));
                    }
                }

                Assert.That(near, Is.Empty, ship.Key + ": cells a hair under whole, not written whole");
            }
        }

        /// <summary>Her deck chair store's box her sections fill but for the fourth decimal: whole.</summary>
        [Test]
        public void HerDeckChairStoreIsWhole()
        {
            bool found = false;
            foreach (FloodCell cell in TestData.Structure("titanic").Cells)
            {
                if (cell.Name == "deck_chair_store")
                {
                    found = true;
                    Assert.That(cell.Shape, Is.EqualTo(1.0), "her deck chair store is whole");
                }
            }

            Assert.That(found, Is.True, "her deck chair store is a cell of hers");
        }
    }
}
