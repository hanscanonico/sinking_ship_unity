using System;
using System.Collections.Generic;
using System.Globalization;

namespace SinkingShip.Core
{
    /// <summary>
    /// How a saved replay is named, and which of them a prune drops (R3, #211). A name
    /// starts with when the replay was recorded, year first, so names sort as the
    /// replays were played; the moment is passed in — no clock in the sim.
    /// </summary>
    public static class ReplayNames
    {
        /// <summary>
        /// The name of a replay recorded at a moment — its year, month, day, hour, minute and
        /// second, where the Godot game takes its engine's datetime dictionary — of a ship's
        /// match on a seed: yyyy-mm-dd_hh-mm-ss_ship_seed.
        /// </summary>
        public static string FileName(
            int year, int month, int day, int hour, int minute, int second, string ship, long seedValue)
        {
            return Padded(year, 4) + "-" + Padded(month, 2) + "-" + Padded(day, 2) + "_" + Padded(hour, 2) + "-"
                + Padded(minute, 2) + "-" + Padded(second, 2) + "_" + ship + "_"
                + seedValue.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Of paths, the ones past the newest keep by their names' dates,
        /// newest first; a path whose name carries no date is kept whatever the count.
        /// </summary>
        public static List<string> ToPrune(List<string> paths, int keep)
        {
            List<string> dated = new List<string>();
            foreach (string path in paths)
            {
                if (Dated(FileOf(path)))
                {
                    dated.Add(path);
                }
            }

            dated.Sort(StringComparer.Ordinal);
            dated.Reverse();
            List<string> dropped = new List<string>();
            for (int at = SimMath.Max(keep, 0); at < dated.Count; at++)
            {
                dropped.Add(dated[at]);
            }

            return dropped;
        }

        /// <summary>Whether a name starts with a yyyy-mm-dd_hh-mm-ss date.</summary>
        private static bool Dated(string name)
        {
            const string Shape = "0000-00-00_00-00-00";
            if (name.Length < 19)
            {
                return false;
            }

            for (int at = 0; at < 19; at++)
            {
                char glyph = name[at];
                char expected = Shape[at];
                bool digit = glyph >= '0' && glyph <= '9';
                if ((expected == '0') != digit || (expected != '0' && glyph != expected))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>A path's last part: its file's name, past the last slash of either kind.</summary>
        private static string FileOf(string path)
        {
            int slash = SimMath.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            return path.Substring(slash + 1);
        }

        private static string Padded(int value, int digits)
        {
            return value.ToString(new string('0', digits), CultureInfo.InvariantCulture);
        }
    }
}
