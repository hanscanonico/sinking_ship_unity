using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Whether a point of hers is under cover — in one of her cells and not an open well (a
    /// trawler's working deck, a tug's towing deck, the Godot game's OPEN_WELL): what decides
    /// how it is lit (indoors, by her lamps alone, or by the sky), whether rain and spray
    /// reach it, and the indoors' exposure. An open well is a cell for her water — it ships the
    /// sea over its bulwarks and holds it — and for the sea's excluder, but its sky is open.
    /// </summary>
    public static class Cover
    {
        public static bool Covered(this CellMap? cells, Vec3 point)
        {
            if (cells == null)
            {
                return false;
            }

            int cell = cells.CellAt(point);
            return cell != CellMap.None && cells.Structure.Cells[cell].Kind != FloodCell.CellKind.OpenWell;
        }
    }
}
