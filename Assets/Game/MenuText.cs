using System.Collections.Generic;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the menu says and keeps (the Godot game's MainMenu): a ship's or a tier's name as
    /// its list shows it, the seat counts a ship takes, what the seed field keeps of what is
    /// typed, and the build's version for its corner. Pure, so the edit-mode tests hold it
    /// to the Godot game's.
    /// </summary>
    public static class MenuText
    {
        /// <summary>The most digits the seed field takes: every such number is a seed (MatchChoices).</summary>
        public const int SeedDigits = 18;

        /// <summary>A name out of the data as a list shows it: in words, each first letter up ("Small Titanic"), or translated ("Petit Titanic").</summary>
        public static string Shown(string named)
        {
            return Language.Titled(named);
        }

        /// <summary>The seat counts a ship takes, fewest first.</summary>
        public static List<int> SeatCounts(int least, int most)
        {
            List<int> counts = new List<int>();
            for (int count = least; count <= most; count++)
            {
                counts.Add(count);
            }

            return counts;
        }

        /// <summary>What the seed field keeps of a text typed or pasted: its digits, SeedDigits at the most; blank for a seed still to be drawn.</summary>
        public static string SeedTyped(string text)
        {
            char[] digits = new char[SeedDigits];
            int kept = 0;
            foreach (char letter in text)
            {
                if (letter >= '0' && letter <= '9' && kept < SeedDigits)
                {
                    digits[kept++] = letter;
                }
            }

            return new string(digits, 0, kept);
        }

        /// <summary>The build's version as the menu's corner shows it: "v" and the version, or "dev" for a build that sets none.</summary>
        public static string Version(string version)
        {
            string trimmed = version.Trim();
            return trimmed.Length == 0 ? "dev" : "v" + trimmed;
        }

        /// <summary>The fold's line: a plus while folded, a minus while open.</summary>
        public static string Fold(bool open)
        {
            return (open ? "− " : "+ ") + Language.T("Custom match");
        }
    }
}
