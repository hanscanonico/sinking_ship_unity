using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// A box of the ship that holds its own water and its own air (§5b.1): part of a
    /// compartment, an enclosed room above, or a void nobody walks in. Each room lies in
    /// exactly one cell. Ship-local metres (D6).
    /// </summary>
    public sealed class FloodCell
    {
        public enum CellKind
        {
            Accommodation,
            Machinery,
            Cargo,
            Stores,
            Void,
            Bunker,
            OpenWell,
        }

        /// <summary>How many kinds of cell there are.</summary>
        public const int KindCount = 7;

        public string Name = "";

        /// <summary>The box's least and greatest corners.</summary>
        public Vec3 Low;
        public Vec3 High;
        public CellKind Kind;

        /// <summary>
        /// The share of the box water can fill once furniture, machinery or cargo take their
        /// part; below 0, its kind's (SeaPhysics.Permeability).
        /// </summary>
        public double Permeability = -1.0;

        /// <summary>The share of the box inside the hull, where the box pokes outside its curve.</summary>
        public double Shape = 1.0;

        /// <summary>
        /// The share of the shift across her its water makes as she heels that counts — its
        /// centre's way from the box's middle athwartships: 1 for a box water crosses freely, less
        /// where cabins, corridors, casings or machinery break it up across (TiltedBox).
        /// </summary>
        public double Sideways = 1.0;

        /// <summary>The ShipRooms inside it, by name.</summary>
        public List<string> Rooms = new List<string>();

        /// <summary>The area its air leaks out through — rivets, seams, vents — in m².</summary>
        public double LeakArea;

        /// <summary>
        /// An open well's edges the sea can come over (ShippedWater) — a bulwark's top, a cut
        /// in it — each a straight stretch given by its two ends, in pairs; none for a cell the
        /// sea comes into only through its openings.
        /// </summary>
        public Vec3[] ShippingEdges = Array.Empty<Vec3>();

        /// <summary>The space inside the hull it holds, in m³: its box less what pokes outside.</summary>
        public double Volume()
        {
            return (High.X - Low.X) * (High.Y - Low.Y) * (High.Z - Low.Z) * Shape;
        }

        /// <summary>Its permeability, its kind's from the sea's constants when it states none.</summary>
        public double PermeabilityIn(SeaPhysics sea)
        {
            return Permeability >= 0.0 ? Permeability : sea.Permeability(Kind);
        }

        /// <summary>Godot's duplicate(): another FloodCell of the same numbers, its lists its own.</summary>
        public FloodCell Copy()
        {
            FloodCell made = (FloodCell)MemberwiseClone();
            made.Rooms = new List<string>(Rooms);
            made.ShippingEdges = (Vec3[])ShippingEdges.Clone();
            return made;
        }

        /// <summary>Every reason this cell cannot be read; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Name.Length == 0 || Name == ShipOpening.Sea || Name == ShipOpening.Sky)
            {
                found.Add("structure: a cell needs a name of its own, not " + Name);
            }

            if (High.X <= Low.X || High.Y <= Low.Y || High.Z <= Low.Z)
            {
                found.Add("structure: cell " + Name + " has no volume");
            }

            if (Permeability == 0.0 || Permeability > 1.0)
            {
                found.Add("structure: cell " + Name + "'s permeability must be within 0…1");
            }

            if (Shape <= 0.0 || Shape > 1.0)
            {
                found.Add("structure: cell " + Name + "'s shape must be within 0…1");
            }

            if (Sideways < 0.0 || Sideways > 1.0)
            {
                found.Add("structure: cell " + Name + "'s sideways share must be within 0…1");
            }

            if (LeakArea < 0.0)
            {
                found.Add("structure: cell " + Name + "'s leak area must not be negative");
            }

            if (ShippingEdges.Length % 2 == 1)
            {
                found.Add("structure: cell " + Name + "'s shipping edges must come in pairs of ends");
            }

            if (ShippingEdges.Length != 0 && Kind != CellKind.OpenWell)
            {
                found.Add("structure: only an open well has edges the sea comes over, not " + Name);
            }

            return found;
        }
    }
}
