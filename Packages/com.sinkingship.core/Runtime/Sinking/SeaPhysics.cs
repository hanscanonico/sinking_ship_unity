using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The physics' constants, the same for every ship (§5b.2): the sea, the air, how
    /// much of each kind of cell water can fill, the step's limits, and the stages of the
    /// physics, each switched on by the milestone that builds it. The numbers live in
    /// Data/physics/sea.json. SinkStepper reads them (D13).
    /// </summary>
    public sealed class SeaPhysics
    {
        /// <summary>Where the numbers are, under the Data folder.</summary>
        public const string Path = "physics/sea.json";

        /// <summary>In m/s², kg/m³ and Pa.</summary>
        public double Gravity;
        public double SeaDensity;
        public double AirDensity;
        public double AirPressure;

        /// <summary>The share of the ideal flow a real opening passes.</summary>
        public double Discharge;

        /// <summary>
        /// A cell filled to its ceiling keeps a thin imaginary surface over it, this share of
        /// its floor, so the push of the water behind it passes on (§5b.1).
        /// </summary>
        public double FullSurface;

        /// <summary>
        /// How hard a hull going down broadside is dragged by the water: the drag coefficient
        /// of her waterplane, est.
        /// </summary>
        public double SinkDrag;

        /// <summary>
        /// How far under the sea, in metres, the top of a hull that has gone is followed before
        /// the bake stops: past where anything of her is seen or stood on.
        /// </summary>
        public double GoneDepth;

        /// <summary>The share of a cell water can fill, by FloodCell.CellKind, where the cell states none.</summary>
        public double PermeabilityAccommodation;
        public double PermeabilityMachinery;
        public double PermeabilityCargo;
        public double PermeabilityStores;
        public double PermeabilityVoid;
        public double PermeabilityBunker;
        public double PermeabilityOpenWell;

        /// <summary>
        /// Green water over an open well's edge (ShippedWater), est.: the share of the ideal
        /// weir flow that comes over, and how far over the still sea a crest stands — and under
        /// it a trough — as a share of the wave height.
        /// </summary>
        public double ShippingDischarge;
        public double WaveReach;

        /// <summary>
        /// The Froude number of the front of a cell's first water running over its dry floor as a
        /// thin gravity current (WaterFronts), est.: Huppert &amp; Simpson's 1.19 for a current much
        /// thinner than the space over it.
        /// </summary>
        public double SpreadFroude;

        /// <summary>In kg/m³.</summary>
        public double SteelDensity;

        /// <summary>
        /// The seabed: this many contacts hold her weight sunk this far into it, in metres,
        /// and slide on it against this friction.
        /// </summary>
        public int SeabedContacts;
        public double SeabedSink;
        public double SeabedFriction;

        /// <summary>
        /// The step's least and greatest length in seconds, and the most a step may turn or
        /// sink her: degrees of list and of trim, metres.
        /// </summary>
        public double StepMin;
        public double StepMax;
        public double StepListDeg;
        public double StepTrimDeg;
        public double StepSink;

        /// <summary>
        /// A lurch: the list changing faster than this, in degrees a second, warned at least
        /// this many seconds ahead.
        /// </summary>
        public double LurchRateDeg;
        public double LurchWarning;

        /// <summary>
        /// The timeline keeps a state only where its neighbours, read between, would miss its
        /// water or her height in the sea by more than KeepLevel metres, her attitude by more
        /// than KeepTurnDeg degrees, or a pocket's pressure by more than KeepAir metres of
        /// sea — or whether a cell holds one at all (§5b.4, est.).
        /// </summary>
        public double KeepLevel;
        public double KeepTurnDeg;
        public double KeepAir;

        /// <summary>
        /// A pocket holding less air than this, in m³ at the atmosphere's pressure, is gone:
        /// its cell's water moves as though its air were free (§5b.1, est.).
        /// </summary>
        public double PocketLeast;

        /// <summary>
        /// Things that give way (§5b.1, est.): a funnel creaks once she stands this share of the
        /// way to a limit of its stays, and its fall is warned at least FallWarning seconds
        /// ahead; the hull creaks once its bending reaches this share of its strength; a cell's
        /// lamps hang this far under its ceiling, in metres, and once its water reaches them its
        /// lights are out for good.
        /// </summary>
        public double CreakShare;
        public double FallWarning;
        public double StressedShare;
        public double LampDrop;

        /// <summary>
        /// Breaking (§5b.1, SH33, est.): a weak spot whose bending reaches its strength starts a
        /// hinge, and over HingeSeconds the hinge falls to keeping HingeKeeps of that strength;
        /// still overloaded then, the pieces part there. Never more than MostPieces, none
        /// shorter than ShortestPiece of her length. Each piece's decks are torn back Tear metres
        /// from the cut, past which nothing stands.
        /// </summary>
        public double HingeKeeps;
        public double HingeSeconds;
        public int MostPieces;
        public double ShortestPiece;
        public double Tear;

        /// <summary>
        /// The stages of the physics (§5b.3), each off until its milestone switches it on:
        /// bending is measured and reported from SH31, and breaks the hull at its weak spots
        /// once breaking is on (SH33).
        /// </summary>
        public bool Flooding;
        public bool Attitude;
        public bool Air;
        public bool Failures;
        public bool Bending;
        public bool CapsizedMovement;
        public bool Breaking;

        /// <summary>
        /// Whether her parting spends what is left of her emergency power: the break tears
        /// through every cable along her, so the piece that keeps her generator stays lit only
        /// while it runs (the Titanic's lights failed as she broke). The game's; the reference
        /// carries its emergency power across a break, and its file has no such field.
        /// </summary>
        public bool PartingSpendsEmergency;

        /// <summary>The constants in the Data folder at a path.</summary>
        public static SeaPhysics LoadDefault(string dataRoot)
        {
            string file = System.IO.Path.Combine(dataRoot, Path);
            return SinkingLoaders.ReadSeaPhysics(Json.Parse(File.ReadAllText(file)), Path);
        }

        /// <summary>The share of a cell of a kind water can fill.</summary>
        public double Permeability(FloodCell.CellKind kind)
        {
            double[] byKind =
            {
                PermeabilityAccommodation,
                PermeabilityMachinery,
                PermeabilityCargo,
                PermeabilityStores,
                PermeabilityVoid,
                PermeabilityBunker,
                PermeabilityOpenWell,
            };
            return byKind[(int)kind];
        }

        /// <summary>Every reason these constants cannot be read; empty when they can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (Gravity <= 0.0 || SeaDensity <= 0.0 || AirDensity <= 0.0 || AirPressure <= 0.0)
            {
                found.Add("sea: gravity, densities and pressure must be positive");
            }

            if (SpreadFroude <= 0.0)
            {
                found.Add("sea: spread_froude must be positive");
            }

            if (Discharge <= 0.0 || Discharge > 1.0)
            {
                found.Add("sea: discharge must be within 0…1");
            }

            if (ShippingDischarge <= 0.0 || ShippingDischarge > 1.0 || WaveReach < 0.0)
            {
                found.Add("sea: green water needs a discharge within 0…1 and a reach not negative");
            }

            if (FullSurface <= 0.0 || FullSurface > 1.0 || SinkDrag <= 0.0 || GoneDepth <= 0.0)
            {
                found.Add("sea: a full cell's surface, the drag and the depth gone must be positive");
            }

            for (int kind = 0; kind < FloodCell.KindCount; kind++)
            {
                double share = Permeability((FloodCell.CellKind)kind);
                if (share <= 0.0 || share > 1.0)
                {
                    found.Add("sea: permeability " + KindKeys[kind] + " must be within 0…1");
                }
            }

            if (SteelDensity <= 0.0 || SeabedContacts < 1 || SeabedSink <= 0.0 || SeabedFriction < 0.0)
            {
                found.Add("sea: steel and the seabed need positive numbers");
            }

            if (StepMin <= 0.0 || StepMax < StepMin)
            {
                found.Add("sea: the step must run from a positive least to a greatest");
            }

            if (StepListDeg <= 0.0 || StepTrimDeg <= 0.0 || StepSink <= 0.0)
            {
                found.Add("sea: a step's limits must be positive");
            }

            if (LurchRateDeg <= 0.0 || LurchWarning < 0.0)
            {
                found.Add("sea: a lurch needs a rate and a warning");
            }

            if (KeepLevel < 0.0 || KeepTurnDeg < 0.0 || KeepTurnDeg >= 90.0 || KeepAir < 0.0)
            {
                found.Add("sea: the timeline's tolerances must not be negative, nor its turn reach 90°");
            }

            if (PocketLeast <= 0.0)
            {
                found.Add("sea: the least air a pocket holds must be positive");
            }

            if (CreakShare <= 0.0 || CreakShare >= 1.0 || StressedShare <= 0.0 || StressedShare >= 1.0)
            {
                found.Add("sea: a creak comes at a share of a limit within 0…1");
            }

            if (FallWarning < 0.0 || LampDrop < 0.0)
            {
                found.Add("sea: a fall's warning and a lamp's drop must not be negative");
            }

            if (HingeKeeps <= 0.0 || HingeKeeps >= 1.0 || HingeSeconds <= 0.0)
            {
                found.Add("sea: a hinge keeps a share of its strength within 0…1, over a time");
            }

            if (MostPieces < 1 || ShortestPiece <= 0.0 || ShortestPiece >= 0.5 || Tear < 0.0)
            {
                found.Add("sea: pieces need a most, a shortest share under half, and a tear");
            }

            return found;
        }

        /// <summary>FloodCell.CellKind's names as the Godot game writes them (its Kind.keys()).</summary>
        private static readonly string[] KindKeys =
        {
            "ACCOMMODATION", "MACHINERY", "CARGO", "STORES", "VOID", "BUNKER", "OPEN_WELL",
        };
    }
}
