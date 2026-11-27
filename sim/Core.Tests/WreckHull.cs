using System.Collections.Generic;
using SinkingShip.Core.Data;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/fixtures/wrecks/wreck_hull.gd. A real wreck as a test-only
    /// hull (§5b.4 layer 2): not one of our ships, but a box generated from a few published
    /// dimensions — as long as her displacement needs at her beam and draught, her weight as
    /// high as her stated stability puts it — with the spaces her damage opened as cells and
    /// the damage as holes to the sea. Every number the sources do not give is an estimate,
    /// and Notes says which. Read from sim/Core.Tests/Fixtures/wrecks/NAME.json
    /// (make export-fixtures).
    /// </summary>
    public sealed class WreckHull
    {
        /// <summary>
        /// Each space the damage opened breathes through an air pipe this big, in m², up to her
        /// deck (est.): her tanks and compartments had them, so the sea fills each to its own
        /// level, as the sources tell it, rather than squeezing air trapped in it (SH29).
        /// </summary>
        public const double AirPipe = 0.01;

        public string Name = "";

        /// <summary>
        /// The box standing for her: length, beam, depth to her bulkhead deck, draught, and her
        /// centre of mass over her keel, in metres.
        /// </summary>
        public double Length;
        public double Beam;
        public double Depth;
        public double Draught;
        public double CentreHeight;

        /// <summary>
        /// The spaces the damage opened and the holes it made, in her ship space: x toward
        /// the bow from amidships, z to starboard, y up from her waterline (BoxBarge); and what
        /// the sinking fails aboard her — her generator (SH31).
        /// </summary>
        public List<FloodCell> Cells = new List<FloodCell>();
        public List<ShipOpening> Openings = new List<ShipOpening>();
        public List<ShipFitting> Fittings = new List<ShipFitting>();

        /// <summary>The list past which the high side's lifeboats are useless, in degrees.</summary>
        public double BoatLimitDeg;

        /// <summary>
        /// How deep the sea is under her, in metres (SH32): where she can come to rest; infinite
        /// for water deeper than she reaches.
        /// </summary>
        public double SeaDepth = double.PositiveInfinity;

        /// <summary>
        /// How fast her roll dies away, as a share of critical (BoxBarge's 0.08 unless her
        /// notes say otherwise): a flat side driven broadside through the water as she goes over
        /// is damped far harder than a small roll is.
        /// </summary>
        public double RollDamping = 0.08;

        /// <summary>
        /// Her cells shut fast, with no air pipe: their air is trapped once their openings are
        /// under, and leaks only through their seams (FloodCell.LeakArea).
        /// </summary>
        public List<string> Sealed = new List<string>();

        /// <summary>Where every number comes from, est. or a source.</summary>
        public string Notes = "";

        /// <summary>The wreck of a name (tests/fixtures/wrecks/NAME.tres), loaded anew.</summary>
        public static WreckHull Load(string name)
        {
            string file = "wrecks/" + name + ".json";
            DataReader reader = new DataReader(TestData.Fixture(file), "WreckHull", file);
            WreckHull wreck = new WreckHull();
            wreck.Name = reader.ReadString("name");
            wreck.Length = reader.ReadDouble("length");
            wreck.Beam = reader.ReadDouble("beam");
            wreck.Depth = reader.ReadDouble("depth");
            wreck.Draught = reader.ReadDouble("draught");
            wreck.CentreHeight = reader.ReadDouble("centre_height");
            wreck.Cells = reader.ReadObjects("cells", SinkingLoaders.ReadFloodCell);
            wreck.Openings = reader.ReadObjects("openings", SinkingLoaders.ReadShipOpening);
            wreck.Fittings = reader.ReadObjects("fittings", SinkingLoaders.ReadShipFitting);
            wreck.BoatLimitDeg = reader.ReadDouble("boat_limit_deg");
            wreck.SeaDepth = reader.ReadDouble("sea_depth");
            wreck.RollDamping = reader.ReadDouble("roll_damping");
            wreck.Sealed = reader.ReadStrings("sealed");
            wreck.Notes = reader.ReadString("notes");
            reader.End();
            return wreck;
        }

        /// <summary>
        /// Her structure, as BoxBarge builds it: level at her draught, her lifeboats both sides;
        /// its cells and holes her own copies, free to change, each cell but a sealed one with
        /// its air pipe.
        /// </summary>
        public ShipStructure Structure()
        {
            BoxBarge barge = new BoxBarge(Length, Beam, Depth, Draught, CentreHeight);
            barge.SectionLength = Length / 40.0;
            foreach (FloodCell cell in Cells)
            {
                barge.Cells.Add(cell.Copy());
                if (Sealed.Contains(cell.Name))
                {
                    continue;
                }

                // Godot adds the two corners as 32-bit vectors before halving them.
                Vec3 middle = BoxBarge.Held(cell.Low + cell.High) * 0.5;
                barge.Vent(cell.Name, new Vec3(middle.X, barge.Keel() + Depth, middle.Z), AirPipe);
            }

            foreach (ShipOpening opening in Openings)
            {
                barge.Openings.Add(opening.Copy());
            }

            barge.Lifeboat(1, BoatLimitDeg);
            barge.Lifeboat(-1, BoatLimitDeg);
            foreach (ShipFitting fitting in Fittings)
            {
                barge.Fittings.Add(fitting.Copy());
            }

            ShipStructure made = barge.Structure();
            made.RollDamping = RollDamping;
            return made;
        }
    }
}
