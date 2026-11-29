using System;
using System.Globalization;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the first-person HUD's dials and readouts say (the Godot game's FirstPersonHud
    /// and WarningChips): the heel and the trim signed to a tenth of a degree and the side
    /// low, the height over the sea, a swimmer's water, and the lurch's chip. Pure, so the
    /// edit-mode tests hold it to the Godot game's.
    /// </summary>
    public static class DialText
    {
        /// <summary>A reading of under this many degrees, or metres, is level, or at the waterline.</summary>
        public const double Level = 0.05;

        /// <summary>Degrees signed to a tenth, a level reading always "+0.0°", never "-0.0°".</summary>
        public static string Degrees(double signedDeg)
        {
            double shown = Math.Abs(signedDeg) < Level ? 0.0 : signedDeg;
            return (shown >= 0.0 ? "+" : "-") + Math.Abs(shown).ToString("F1", CultureInfo.InvariantCulture) + "°";
        }

        /// <summary>Which side is low by a signed reading: the positive's or the negative's, or level.</summary>
        public static string Low(double signedDeg, string positive, string negative)
        {
            if (Math.Abs(signedDeg) < Level)
            {
                return "level";
            }

            return signedDeg > 0.0 ? positive : negative;
        }

        /// <summary>The heel's dial: "Heel +3.1°" over "starboard low".</summary>
        public static string Heel(double heelDeg)
        {
            return "Heel " + Degrees(heelDeg) + "\n" + Low(heelDeg, "starboard low", "port low");
        }

        /// <summary>The trim's dial: "Trim +1.2°" over "bow low".</summary>
        public static string Trim(double trimDeg)
        {
            return "Trim " + Degrees(trimDeg) + "\n" + Low(trimDeg, "bow low", "stern low");
        }

        /// <summary>How high the eyes' feet stand over the sea, to a tenth of a metre.</summary>
        public static string Height(double aboveSea)
        {
            if (Math.Abs(aboveSea) < Level)
            {
                return "At the waterline";
            }

            string metres = Math.Abs(aboveSea).ToString("F1", CultureInfo.InvariantCulture);
            return aboveSea < 0.0 ? metres + " m under the sea" : metres + " m above the sea";
        }

        /// <summary>What the height readout says of a swimmer: in the sea, or in the water inside one of her rooms.</summary>
        public static string Swimming(bool inRoom)
        {
            return inRoom ? "In the water" : "In the sea";
        }

        /// <summary>
        /// The chip for a lurch telegraphed to starboard (a warning over 0) or to port, with
        /// the key to brace on, or the lurch alone where no press would brace.
        /// </summary>
        public static string Lurch(double warning, string braceKey)
        {
            string lurch = warning < 0.0 ? "LURCH TO PORT" : "LURCH TO STARBOARD";
            return braceKey.Length == 0 ? lurch : lurch + " — BRACE (" + braceKey + ")";
        }
    }
}
