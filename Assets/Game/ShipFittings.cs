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
            DoorFittings.Dress(fittings);
            StairFittings.Dress(fittings);
            PortFittings.Dress(fittings);
            ShipStructure? structure = fittings.Layout.Structure;
            if (structure != null && structure.Sections.Count > 1)
            {
                HullShape shell = HullShape.Of(fittings.Layout);
                SternGear.Of(fittings.Layout, shell)?.Dress(fittings);
                HullGear.Of(fittings.Layout, shell)?.Dress(fittings);
            }

            MastFittings.Dress(fittings);
            BoatFittings.Dress(fittings);
            VentFittings.Dress(fittings);
            FurnitureFittings.Dress(fittings);
            CabinFittings.Dress(fittings);
            CorridorFittings.Dress(fittings);
            PublicFittings.Dress(fittings);
            ServiceFittings.Dress(fittings);
            GearFittings.Dress(fittings);
            DeckFittings.Dress(fittings);
            MooringFittings.Dress(fittings);
            MachineryFittings.Dress(fittings);
            SteamLines.Dress(fittings);
            EngineGratings.Dress(fittings);
            HoldFittings.Dress(fittings);
            LowerFittings.Dress(fittings);
            VehicleFittings.Dress(fittings);
        }
    }
}
