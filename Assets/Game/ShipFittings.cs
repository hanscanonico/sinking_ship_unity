using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Everything a layout of hers is dressed with that never moves, but her lamps (ShipLamps
    /// hangs those as it makes them): each family set down from the layout the Fittings were
    /// made for — the whole ship's, or a piece's.
    /// </summary>
    public static class ShipFittings
    {
        public static void Dress(Fittings fittings)
        {
            foreach (bool _ in Dressing(fittings))
            {
            }
        }

        /// <summary>
        /// Dress, one family of fittings at a time, a step after each: so her view, making a
        /// ship of a Titanic's size a frame's share at a time, never stands still long enough
        /// for the window to stop answering (#298).
        /// </summary>
        public static IEnumerable<bool> Dressing(Fittings fittings)
        {
            DoorFittings.Dress(fittings);
            yield return true;
            StairFittings.Dress(fittings);
            yield return true;
            PortFittings.Dress(fittings);
            yield return true;
            ShipStructure? structure = fittings.Layout.Structure;
            if (structure != null && structure.Sections.Count > 1)
            {
                HullShape shell = HullShape.Of(fittings.Layout);
                SternGear.Of(fittings.Layout, shell)?.Dress(fittings);
                HullGear.Of(fittings.Layout, shell)?.Dress(fittings);
                yield return true;
            }
            MastFittings.Dress(fittings);
            yield return true;
            BoatFittings.Dress(fittings);
            yield return true;
            VentFittings.Dress(fittings);
            yield return true;
            FurnitureFittings.Dress(fittings);
            yield return true;
            CabinFittings.Dress(fittings);
            yield return true;
            CorridorFittings.Dress(fittings);
            yield return true;
            PublicFittings.Dress(fittings);
            yield return true;
            ServiceFittings.Dress(fittings);
            yield return true;
            GearFittings.Dress(fittings);
            yield return true;
            DeckFittings.Dress(fittings);
            yield return true;
            MooringFittings.Dress(fittings);
            yield return true;
            MachineryFittings.Dress(fittings);
            yield return true;
            SteamLines.Dress(fittings);
            yield return true;
            EngineGratings.Dress(fittings);
            yield return true;
            HoldFittings.Dress(fittings);
            yield return true;
            LowerFittings.Dress(fittings);
            yield return true;
            VehicleFittings.Dress(fittings);
            yield return true;
        }
    }
}
