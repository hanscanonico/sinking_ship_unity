using System.Collections.Generic;
using System.Threading.Tasks;
using SinkingShip.Core;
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
        /// A layout's fittings and her rigging dressed on a worker, into fittings of their own:
        /// what Dress and RigFittings set down in turn, and what each family took, by name.
        /// Only arithmetic over the layout and the kit's corners, read off its meshes on the
        /// main thread first (ModelKit.Load): appended after her lamps' as if set down there in
        /// turn (MatchView.Make, #312).
        /// </summary>
        public static Task<(Fittings Dressed, LoadClock.Parts Took)> OnAWorker(ModelKit kit, ShipLayout layout, BrawlRules rules)
        {
            return Task.Run(() =>
            {
                LoadClock.Parts families = new LoadClock.Parts();
                Fittings dressed = new Fittings(kit, layout);
                families.Took("her cells");
                foreach (string family in Dressing(dressed))
                {
                    families.Took(family);
                }

                RigFittings.Dress(dressed, rules);
                families.Took(nameof(RigFittings));
                return (dressed, families);
            });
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
