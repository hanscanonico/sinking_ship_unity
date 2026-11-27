using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// A place along her hull where she can break (§5b.2, R27): an expansion joint, a big
    /// hatch, the end of a long superstructure — a candidate break station. Her hull parts
    /// there and nowhere else, and her art is cut there (SH33): the bending at it is measured
    /// against the share of her strength it keeps. Ship-local metres (D6); est. for every ship.
    /// </summary>
    public sealed class WeakSpot
    {
        public string Name = "";
        public double X;

        /// <summary>The share of her strength (GirderStrength) her hull keeps here, 0…1.</summary>
        public double Share = 1.0;

        /// <summary>
        /// The watertight walls (ShipWall names) her parting here wrecks: each gives way as she
        /// parts here — every panel of it and every opening in it — and never before, nor when she
        /// parts anywhere else (HullBreak). Est. for every ship.
        /// </summary>
        public List<string> Wrecks = new List<string>();
    }
}
