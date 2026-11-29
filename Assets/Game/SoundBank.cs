using System.Collections.Generic;

namespace SinkingShip.Game
{
    /// <summary>
    /// What every cue kind sounds like and how it carries (the Godot game's SoundBank): the
    /// files it draws from — a footfall and a landing by what they come down on —, its level,
    /// and for a positional cue the distance it plays at that level and the farthest it is
    /// heard, and its pitch. A file is named by its path under Assets/Audio without its
    /// extension (SoundKit); every one is listed in Assets/Art/SOURCES.md.
    /// </summary>
    public static class SoundBank
    {
        /// <summary>A seat's own sounds, heard in the head, sit this far under the same sounds heard from someone close by.</summary>
        public const double InHeadDb = -6.0;

        /// <summary>A heavy cue — a full charge's whoosh and impact — plays this much lower and louder than its kind.</summary>
        public const double HeavyPitch = 0.8;
        public const double HeavyDb = 3.0;

        private static readonly Dictionary<AudioCue.Ground, string[]> Steps = new Dictionary<AudioCue.Ground, string[]>
        {
            { AudioCue.Ground.Wood, Numbered("steps/wood_", 5) },
            { AudioCue.Ground.Metal, Numbered("steps/metal_", 5) },
            { AudioCue.Ground.Wet, Numbered("steps/wet_", 4) },
        };

        private static readonly Dictionary<AudioCue.Ground, string[]> Landings = new Dictionary<AudioCue.Ground, string[]>
        {
            { AudioCue.Ground.Wood, Numbered("brawl/land_wood_", 3) },
            { AudioCue.Ground.Metal, Numbered("brawl/land_metal_", 3) },
            { AudioCue.Ground.Wet, Numbered("brawl/land_wet_", 2) },
        };

        private static readonly Dictionary<AudioCue.CueKind, string[]> Kinds = new Dictionary<AudioCue.CueKind, string[]>
        {
            { AudioCue.CueKind.Grunt, Numbered("brawl/grunt_", 4) },
            { AudioCue.CueKind.Whoosh, Numbered("brawl/whoosh_", 4) },
            { AudioCue.CueKind.Impact, Numbered("brawl/impact_", 5) },
            { AudioCue.CueKind.Vault, Numbered("brawl/vault_", 3) },
            { AudioCue.CueKind.Fall, Numbered("brawl/fall_", 3) },
            { AudioCue.CueKind.Splash, Numbered("brawl/splash_", 3) },
            { AudioCue.CueKind.WinSting, new[] { "ship/bell" } },
            { AudioCue.CueKind.LossSting, new[] { "ship/bell" } },
            { AudioCue.CueKind.Creak, Numbered("ship/creak_", 6) },
            { AudioCue.CueKind.Groan, Numbered("ship/groan_", 3) },
            { AudioCue.CueKind.Flood, Numbered("ship/flood_", 2) },
            { AudioCue.CueKind.Horn, new[] { "ship/horn" } },
            { AudioCue.CueKind.Collapse, new[] { "ship/collapse_0" } },

            // Wet footfalls, slowed: a hand through the water.
            { AudioCue.CueKind.Stroke, Numbered("steps/wet_", 4) },

            // The hull's creaks, quick and high: wood dragged over planks.
            { AudioCue.CueKind.Scrape, Numbered("ship/creak_", 6) },

            // A body's landing on planks, low: a laden crate.
            { AudioCue.CueKind.Thud, Numbered("brawl/land_wood_", 3) },

            // A deck giving way, short and high: one span of rail.
            { AudioCue.CueKind.Crack, new[] { "ship/collapse_0" } },

            // Plates struck hard, far down: the iceberg booming through the hull.
            { AudioCue.CueKind.Holed, Numbered("brawl/land_metal_", 3) },

            // The sea rushing in, higher and nearer: one opening's stream.
            { AudioCue.CueKind.Pour, Numbered("ship/flood_", 2) },

            // A footfall on planks, soft and high: a ring knocked against the hands.
            { AudioCue.CueKind.Grab, new[] { "steps/wood_0", "steps/wood_2", "steps/wood_4" } },

            // The match's bell, small and bright: a bonus taken.
            { AudioCue.CueKind.BonusTaken, new[] { "ship/bell" } },
            { AudioCue.CueKind.DoubleLifeSpent, new[] { "bonus/double_life" } },
            { AudioCue.CueKind.Hum, new[] { "bonus/hum" } },
            { AudioCue.CueKind.Seek, new[] { "bonus/seek" } },
        };

        /// <summary>How each kind carries: its level in dB, the distance it plays at that level, the farthest it is heard, in metres, and its pitch.</summary>
        private static readonly Dictionary<AudioCue.CueKind, Carry> Carries = new Dictionary<AudioCue.CueKind, Carry>
        {
            { AudioCue.CueKind.Footstep, new Carry(-8.0, 2.5, 25.0) },
            { AudioCue.CueKind.Grunt, new Carry(-5.0, 3.0, 30.0) },
            { AudioCue.CueKind.Whoosh, new Carry(-4.0, 3.0, 25.0) },
            { AudioCue.CueKind.Impact, new Carry(-2.0, 4.0, 40.0) },
            { AudioCue.CueKind.Vault, new Carry(-5.0, 4.0, 35.0) },
            { AudioCue.CueKind.Fall, new Carry(-8.0, 3.0, 25.0) },
            { AudioCue.CueKind.Landing, new Carry(-3.0, 4.0, 40.0) },
            { AudioCue.CueKind.Splash, new Carry(0.0, 6.0, 60.0) },
            { AudioCue.CueKind.WinSting, new Carry(-4.0, 10.0, 0.0) },

            // The same bell, a fourth lower and slower: the knell.
            { AudioCue.CueKind.LossSting, new Carry(-4.0, 10.0, 0.0, 0.75) },
            { AudioCue.CueKind.Creak, new Carry(-9.0, 4.0, 30.0) },
            { AudioCue.CueKind.Groan, new Carry(-1.0, 25.0, 150.0) },
            { AudioCue.CueKind.Flood, new Carry(-2.0, 12.0, 100.0) },
            { AudioCue.CueKind.Horn, new Carry(0.0, 60.0, 400.0) },
            { AudioCue.CueKind.Collapse, new Carry(0.0, 10.0, 80.0) },
            { AudioCue.CueKind.Stroke, new Carry(-6.0, 2.5, 25.0, 0.8) },
            { AudioCue.CueKind.Scrape, new Carry(-8.0, 3.0, 30.0, 1.6) },
            { AudioCue.CueKind.Thud, new Carry(-1.0, 4.0, 45.0, 0.7) },
            { AudioCue.CueKind.Crack, new Carry(-2.0, 6.0, 60.0, 1.4) },
            { AudioCue.CueKind.Holed, new Carry(3.0, 40.0, 250.0, 0.4) },
            { AudioCue.CueKind.Pour, new Carry(-4.0, 6.0, 50.0, 1.3) },
            { AudioCue.CueKind.Grab, new Carry(-6.0, 2.5, 20.0, 1.5) },
            { AudioCue.CueKind.BonusTaken, new Carry(-8.0, 3.0, 30.0, 1.8) },
            { AudioCue.CueKind.DoubleLifeSpent, new Carry(-5.0, 4.0, 40.0) },

            // Faint, and heard only near it: silent 5 m off, so found once you are close.
            { AudioCue.CueKind.Hum, new Carry(-14.0, 1.0, 5.0) },

            // Clear, and heard the whole of BonusSeeker.Range: its pace, not its level, says how near.
            { AudioCue.CueKind.Seek, new Carry(-10.0, 8.0, 36.0) },
        };

        /// <summary>The files a kind draws from — a footfall's and a landing's by what they come down on.</summary>
        public static string[] Files(AudioCue.CueKind kind, AudioCue.Ground on = AudioCue.Ground.Wood)
        {
            switch (kind)
            {
                case AudioCue.CueKind.Footstep:
                    return Steps[on];
                case AudioCue.CueKind.Landing:
                    return Landings[on];
                default:
                    return Kinds[kind];
            }
        }

        public static double Db(AudioCue.CueKind kind) => Carries[kind].Db;

        public static double Near(AudioCue.CueKind kind) => Carries[kind].Near;

        public static double Far(AudioCue.CueKind kind) => Carries[kind].Far;

        public static double Pitch(AudioCue.CueKind kind) => Carries[kind].Pitch;

        /// <summary>Whether a kind is the match's music rather than a sound of the world: the stings.</summary>
        public static bool IsSting(AudioCue.CueKind kind)
        {
            return kind == AudioCue.CueKind.WinSting || kind == AudioCue.CueKind.LossSting;
        }

        /// <summary>Every file any kind draws from, once each.</summary>
        public static SortedSet<string> AllFiles()
        {
            SortedSet<string> all = new SortedSet<string>(System.StringComparer.Ordinal);
            foreach (string[] files in Steps.Values)
            {
                all.UnionWith(files);
            }

            foreach (string[] files in Landings.Values)
            {
                all.UnionWith(files);
            }

            foreach (string[] files in Kinds.Values)
            {
                all.UnionWith(files);
            }

            return all;
        }

        private static string[] Numbered(string stem, int count)
        {
            string[] files = new string[count];
            for (int index = 0; index < count; index++)
            {
                files[index] = stem + index;
            }

            return files;
        }

        private readonly struct Carry
        {
            public readonly double Db;
            public readonly double Near;
            public readonly double Far;
            public readonly double Pitch;

            public Carry(double db, double near, double far, double pitch = 1.0)
            {
                Db = db;
                Near = near;
                Far = far;
                Pitch = pitch;
            }
        }
    }
}
