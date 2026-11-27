using System;
using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/fixtures/box_barge.gd. Box barges for the physics'
    /// textbook checks (§5b.4 layer 1) and the wreck hulls' test hulls (layer 2): a
    /// rectangle cut in sections, her weight at a stated height over her keel, cells as
    /// boxes and holes to the sea. Ship-local metres: x toward the bow, z to starboard, y
    /// up, her keel at -Draught so the sea stands at 0 at rest.
    /// Every vector she makes or is given — an outline's point, a cell's corner, an opening's
    /// centre and size, her mass's centre and stretch — is kept as the 32-bit floats Godot's
    /// Vector2 and Vector3 hold (Held), so a barge is the same numbers here as there.
    /// </summary>
    public sealed class BoxBarge
    {
        public const double SeaDensity = 1025.0;

        public double Length;
        public double Beam;
        public double Depth;
        public double Draught;

        /// <summary>Her centre of mass over her keel, and along her from amidships.</summary>
        public double CentreHeight;
        public double CentreX = 0.0;

        /// <summary>Her sections, each this long at most.</summary>
        public double SectionLength = 1.0;

        /// <summary>
        /// How her mass turns, the water moving with her and her motions' damping (est., the
        /// steamer's).
        /// </summary>
        public double RollRadius = 0.0;
        public double PitchRadius = 0.0;
        public List<FloodCell> Cells = new List<FloodCell>();
        public List<ShipOpening> Openings = new List<ShipOpening>();
        public List<ShipFitting> Fittings = new List<ShipFitting>();

        public BoxBarge(double bargeLength, double bargeBeam, double bargeDepth, double atDraught, double height)
        {
            Length = bargeLength;
            Beam = bargeBeam;
            Depth = bargeDepth;
            Draught = atDraught;
            CentreHeight = height;
            RollRadius = 0.4 * bargeBeam;
            PitchRadius = 0.25 * bargeLength;
        }

        public double Keel()
        {
            return -Draught;
        }

        /// <summary>A cell from low to high, all of it water's to fill.</summary>
        public FloodCell Cell(string cellName, Vec3 low, Vec3 high, double permeability = 1.0)
        {
            FloodCell made = new FloodCell();
            made.Name = cellName;
            made.Low = Held(low);
            made.High = Held(high);
            made.Permeability = permeability;
            Cells.Add(made);
            return made;
        }

        /// <summary>
        /// A hole of area m² from a cell to the sea, in her side or her
        /// bottom at centre.
        /// </summary>
        public void Hole(string cellName, Vec3 centre, double area, bool inBottom = false)
        {
            ShipOpening made = new ShipOpening();
            made.Name = "hole_" + cellName + "_" + Openings.Count;
            made.Kind = ShipOpening.OpeningKind.Gash;
            made.Joins = new List<string> { cellName, ShipOpening.Sea };
            made.Centre = Held(centre);
            double side = Math.Sqrt(area);
            made.Size = Held(inBottom ? new Vec3(side, 0.0, side) : new Vec3(side, side, 0.0));
            made.Area = area;
            Openings.Add(made);
        }

        /// <summary>
        /// A vent of area m² from a cell to the sky, a square in its
        /// ceiling at centre: its air goes free through it while its water stands under it.
        /// </summary>
        public void Vent(string cellName, Vec3 centre, double area)
        {
            ShipOpening made = new ShipOpening();
            made.Name = "vent_" + cellName + "_" + Openings.Count;
            made.Kind = ShipOpening.OpeningKind.Vent;
            made.Joins = new List<string> { cellName, ShipOpening.Sky };
            made.Centre = Held(centre);
            double side = Math.Sqrt(area);
            made.Size = Held(new Vec3(side, 0.0, side));
            made.Area = area;
            Openings.Add(made);
        }

        /// <summary>A lifeboat on a side, useless past limitDeg of list.</summary>
        public void Lifeboat(int side, double limitDeg)
        {
            ShipFitting made = new ShipFitting();
            made.Name = "lifeboat_" + side;
            made.Side = side;
            made.ListLimitDeg = limitDeg;
            Fittings.Add(made);
        }

        /// <summary>Her structure, floating level at her draught.</summary>
        public ShipStructure Structure()
        {
            ShipStructure made = new ShipStructure();
            int count = SimMath.CeilToInt((Length / SectionLength) - 1e-9);
            Vec2[] rectangle =
            {
                Held(new Vec2(-Beam * 0.5, Keel())),
                Held(new Vec2(Beam * 0.5, Keel())),
                Held(new Vec2(Beam * 0.5, Keel() + Depth)),
                Held(new Vec2(-Beam * 0.5, Keel() + Depth)),
            };
            for (int index = 0; index < count; index++)
            {
                HullSection section = new HullSection();
                section.X = (-Length * 0.5) + (Length * (index + 0.5) / count);
                section.Length = Length / count;
                section.Outline = (Vec2[])rectangle.Clone();
                made.Sections.Add(section);
            }

            MassItem item = new MassItem();
            item.Name = "barge";
            item.Mass = Length * Beam * Draught * SeaDensity;
            item.Centre = Held(new Vec3(CentreX, Keel() + CentreHeight, 0.0));
            item.Along = Held(new Vec2(-Length * 0.5, Length * 0.5));
            made.Mass.Add(item);
            made.Cells = Cells;
            made.Openings = Openings;
            made.Fittings = Fittings;
            made.WaterlineY = 0.0;
            made.KeelY = Keel();
            made.RollRadius = RollRadius;
            made.PitchRadius = PitchRadius;
            made.AddedMass = 1.0;
            made.HeaveDamping = 0.5;
            made.PitchDamping = 0.5;
            made.RollDamping = 0.08;
            return made;
        }

        /// <summary>A vector as Godot's Vector2 holds it: each component the nearest 32-bit float.</summary>
        public static Vec2 Held(Vec2 value)
        {
            return new Vec2(SimMath.RoundToSingle(value.X), SimMath.RoundToSingle(value.Y));
        }

        /// <summary>A vector as Godot's Vector3 holds it: each component the nearest 32-bit float.</summary>
        public static Vec3 Held(Vec3 value)
        {
            return new Vec3(
                SimMath.RoundToSingle(value.X), SimMath.RoundToSingle(value.Y), SimMath.RoundToSingle(value.Z));
        }

        /// <summary>
        /// How deep her keel stands under the sea at x in a state, square to her
        /// keel: her draught there.
        /// </summary>
        public static double DraughtAt(double[] stateRotation, double sea, double x, double keelY)
        {
            double[] up = Attitude.Up(stateRotation);
            return ((sea - (up[0] * x)) / up[1]) - keelY;
        }

        /// <summary>
        /// Her list in a rotation, in degrees, starboard down: read off the rotation, as
        /// the HUD reads it.
        /// </summary>
        public static double HeelDeg(double[] rotation)
        {
            return Math.Atan2(rotation[7], rotation[8]) * 180.0 / Math.PI;
        }

        /// <summary>Her trim in a rotation, in degrees, bow down.</summary>
        public static double TrimDeg(double[] rotation)
        {
            return Math.Atan2(-rotation[3], rotation[0]) * 180.0 / Math.PI;
        }
    }
}
