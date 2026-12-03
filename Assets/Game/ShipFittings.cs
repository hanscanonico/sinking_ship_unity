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
            foreach (string _ in Dressing(fittings))
            {
            }
        }

        /// <summary>
        /// Dress, one family of fittings at a time, a step after each, named for the family
        /// just set down: so her view, making a ship of a Titanic's size a frame's share at a
        /// time, never stands still long enough for the window to stop answering (#298), and
        /// the load's log can say what each family took (LoadClock).
        /// </summary>
        public static IEnumerable<string> Dressing(Fittings fittings)
        {
            DoorFittings.Dress(fittings);
            yield return "DoorFittings";
            StairFittings.Dress(fittings);
            yield return "StairFittings";
            PortFittings.Dress(fittings);
            yield return "PortFittings";
            ShipStructure? structure = fittings.Layout.Structure;
            if (structure != null && structure.Sections.Count > 1)
            {
                HullShape shell = HullShape.Of(fittings.Layout);
                SternGear.Of(fittings.Layout, shell)?.Dress(fittings);
                HullGear.Of(fittings.Layout, shell)?.Dress(fittings);
                yield return "HullGear";
            }
            MastFittings.Dress(fittings);
            yield return "MastFittings";
            BoatFittings.Dress(fittings);
            yield return "BoatFittings";
            VentFittings.Dress(fittings);
            yield return "VentFittings";
            FurnitureFittings.Dress(fittings);
            yield return "FurnitureFittings";
            CabinFittings.Dress(fittings);
            yield return "CabinFittings";
            CorridorFittings.Dress(fittings);
            yield return "CorridorFittings";
            PublicFittings.Dress(fittings);
            yield return "PublicFittings";
            ServiceFittings.Dress(fittings);
            yield return "ServiceFittings";
            GearFittings.Dress(fittings);
            yield return "GearFittings";
            DeckFittings.Dress(fittings);
            yield return "DeckFittings";
            MooringFittings.Dress(fittings);
            yield return "MooringFittings";
            MachineryFittings.Dress(fittings);
            yield return "MachineryFittings";
            SteamLines.Dress(fittings);
            yield return "SteamLines";
            EngineGratings.Dress(fittings);
            yield return "EngineGratings";
            HoldFittings.Dress(fittings);
            yield return "HoldFittings";
            LowerFittings.Dress(fittings);
            yield return "LowerFittings";
            VehicleFittings.Dress(fittings);
            yield return "VehicleFittings";
        }
    }
}
