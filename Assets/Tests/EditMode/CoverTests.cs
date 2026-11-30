using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>What is under cover (Cover): her cells, but not an open well, whose sky is open.</summary>
    public class CoverTests
    {
        private static ShipLayout Trawler()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data")).Layout("trawler")!;
        }

        /// <summary>
        /// Her working deck is an open well: a point over it is in a cell — her water's, the
        /// sea's excluder's — but not under cover, so what stands there is lit by the sky and
        /// not as a room gone dark. Her galley is.
        /// </summary>
        [Test]
        public void AnOpenWellIsUnderTheSky()
        {
            ShipLayout layout = Trawler();
            CellMap cells = new CellMap(layout.Structure!);
            Vec3 well = new Vec3(2.0, 0.5, 0.0);
            Vec3 galley = new Vec3(-6.5, 1.0, 0.0);
            Assert.That(layout.Structure!.Cells[cells.CellAt(well)].Kind, Is.EqualTo(FloodCell.CellKind.OpenWell));
            Assert.That(cells.Covered(well), Is.False, "her working deck is open to the sky");
            Assert.That(cells.Covered(galley), Is.True, "her galley is a room");
            Assert.That(cells.Covered(new Vec3(2.0, 5.0, 0.0)), Is.False, "nor is the air over her");
            Assert.That(((CellMap?)null).Covered(galley), Is.False, "a ship with no cells has nothing under cover");

            System.Func<Vector3, bool> indoors = ShipDrawing.Indoors(layout)!;
            Assert.That(indoors(Axes.Point(well)), Is.False, "a face looking over her working deck is drawn out of doors");
            Assert.That(indoors(Axes.Point(galley)), Is.True, "one looking into her galley indoors");
        }
    }
}
