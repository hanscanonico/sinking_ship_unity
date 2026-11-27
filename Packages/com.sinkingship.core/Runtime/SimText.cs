using System.Globalization;

namespace SinkingShip.Core
{
    /// <summary>How the sim writes a number into a message, the same on every machine.</summary>
    public static class SimText
    {
        /// <summary>A float as GDScript's %s writes it: a whole one with its ".0".</summary>
        public static string Num(double value)
        {
            if (double.IsNaN(value))
            {
                return "nan";
            }

            if (double.IsInfinity(value))
            {
                return value > 0.0 ? "inf" : "-inf";
            }

            string text = value.ToString("R", CultureInfo.InvariantCulture);
            return text.IndexOf('.') < 0 && text.IndexOf('E') < 0 ? text + ".0" : text;
        }
    }
}
