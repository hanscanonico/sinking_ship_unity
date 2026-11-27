using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_ship_structure.gd. A ShipStructure read
    /// as data (§5b.2): a malformed one tells its problems, and never stops on them.
    /// </summary>
    public class ShipStructureTests
    {
        [Test]
        public void AMissingCellIsAProblemNotAStop()
        {
            ShipStructure structure = TestData.Structure("steamer");
            string second = structure.Cells[1].Name;
            structure.Cells[0] = null!;
            Assert.That(structure.Problems(), Does.Contain("structure: a cell is missing"));
            Assert.That(structure.CellNamed(second), Is.EqualTo(1), "the cells after it are still found");
            Assert.That(structure.CellNamed("nowhere"), Is.EqualTo(-1));
        }
    }
}
