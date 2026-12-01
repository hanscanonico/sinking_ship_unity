using System;

namespace SinkingShip.Game
{
    /// <summary>
    /// The dusk (the Godot game's SeaAndSky and dusk.gdshaderinc) as numbers: which time of day
    /// a run plays in, how far its gloom has come at a tick of the sinking, where the sun stands
    /// for it, and how far her haze reaches for her length. The Godot game painted its dusk in
    /// a sky of its own and dimmed it by hand, its sun high all the while; here the sky is
    /// physically based, so the dusk is the sun itself, low off her port bow, and its gloom is
    /// that sun going down: the atmosphere reddens and dims its light, the sky and the sea, and
    /// the eye opens toward the dark no further than the dusk's exposure lets it. Read off the
    /// schedule's progress, presentation only (D5).
    /// </summary>
    public static class Dusk
    {
        /// <summary>The times of day by the names the settings save and --time= takes, and as the menus say them, in TimeOfDay's order.</summary>
        public static readonly string[] Codes = { "afternoon", "dusk" };
        public static readonly string[] Names = { "Afternoon", "Dusk" };

        /// <summary>The gloom by the sinking's end, and the steps it takes there (the Godot game's GLOOM and GLOOM_STEP): each step lights the sky again.</summary>
        public const double Gloom = 0.7;
        public const double GloomStep = 1.0 / 48.0;

        /// <summary>The sun's height over the horizon as her sinking begins, and by its end, in degrees: a sunset seen through, the last of it gone as she goes.</summary>
        public const float HighDeg = 4f;
        public const float LowDeg = -1.5f;

        /// <summary>The sun's bearing as Unity turns it, degrees about the up: its light running aft and to starboard, so it stands off her port bow.</summary>
        public const float BearingDeg = 140f;

        /// <summary>
        /// How far the dusk's haze takes to swallow most of what it lies over, in metres, for a
        /// ship no longer than HazeLength (the Godot game's HAZE_LENGTH); a longer ship's reaches
        /// her length over HazeSpan times as far (HAZE_SPAN), so her bow sees her stern.
        /// </summary>
        public const double HazeMetres = 1600.0;
        public const double HazeLength = 72.0;
        public const double HazeSpan = 30.0;

        /// <summary>A time of day by its code, any case, or null for none: --time=dusk.</summary>
        public static TimeOfDay? Parse(string? code)
        {
            string trimmed = (code ?? "").Trim();
            for (int index = 0; index < Codes.Length; index++)
            {
                if (string.Equals(trimmed, Codes[index], StringComparison.OrdinalIgnoreCase))
                {
                    return (TimeOfDay)index;
                }
            }

            return null;
        }

        /// <summary>The code a time of day is saved and argued by.</summary>
        public static string Code(TimeOfDay time) => Codes[(int)time];

        /// <summary>
        /// The time a run plays in: the command line's when it names one, else the afternoon for
        /// a capture — whose shots are judged against the ones before them —, else the player's
        /// setting, else the afternoon.
        /// </summary>
        public static TimeOfDay Chosen(string argued, bool capture, string saved)
        {
            return Parse(argued) ?? (capture ? TimeOfDay.Afternoon : Parse(saved) ?? TimeOfDay.Afternoon);
        }

        /// <summary>
        /// The gloom at a tick of a sinking that ends at endTick (the Godot game's
        /// show_sinking): the square of its progress times Gloom, in GloomStep steps; none
        /// where the sinking has no end.
        /// </summary>
        public static double GloomAt(int tick, int endTick)
        {
            if (endTick <= 0)
            {
                return 0.0;
            }

            double progress = Math.Max(0.0, Math.Min(1.0, (double)tick / endTick));
            return Math.Round(Gloom * progress * progress / GloomStep) * GloomStep;
        }

        /// <summary>The sun's height over the horizon at a gloom, in degrees: HighDeg at none, LowDeg at the whole of it.</summary>
        public static float SunDeg(double gloom)
        {
            double share = Math.Max(0.0, Math.Min(1.0, gloom / Gloom));
            return (float)(HighDeg + ((LowDeg - HighDeg) * share));
        }

        /// <summary>How far the haze reaches over a ship this long, in metres (the Godot game's setup).</summary>
        public static double HazeFor(double length)
        {
            return HazeMetres * (length <= HazeLength ? 1.0 : length / HazeSpan);
        }
    }
}
