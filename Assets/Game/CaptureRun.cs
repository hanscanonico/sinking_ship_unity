using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// `make capture`: with --capture=FOLDER on the command line, the running game shoots
    /// itself at a few moments of the match and quits. Each shot stands the eyes where a seat
    /// spawns — a place her data says a body can stand —, steps the match straight to its
    /// moment, holds it there while the exposure and the sea settle, and writes NAME.png; and
    /// captures.txt says what the sim has at each shot — her trim, list and sinking, the water
    /// in each cell, where the eye is — to hold the picture to. The early shots are before her
    /// hit; the later ones at --late seconds of match time. Without --capture it does nothing.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class CaptureRun : MonoBehaviour
    {
        /// <summary>Frames a shot is held before it is taken, and after, for the file to be written.</summary>
        public const int SettleFrames = 120;
        public const int WriteFrames = 5;

        /// <summary>Ticks stepped a frame on the way to a shot's moment.</summary>
        public const int TicksPerFrame = 90;

        public const double EarlySeconds = 2.0;
        public const double LateSeconds = 150.0;

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        private readonly struct Shot
        {
            public readonly string Name;
            public readonly bool Late;
            public readonly int Spawn;
            public readonly double YawDeg;
            public readonly double PitchDeg;

            public Shot(string name, bool late, int spawn, double yawDeg, double pitchDeg)
            {
                Name = name;
                Late = late;
                Spawn = spawn;
                YawDeg = yawDeg;
                PitchDeg = pitchDeg;
            }
        }

        /// <summary>
        /// The sweep, by the steamer's spawns: 7 her main deck forward to starboard, 5 her poop,
        /// 0 her forward hold. A yaw is from her bow toward starboard.
        /// </summary>
        private static readonly Shot[] Shots =
        {
            new Shot("01_on_deck", false, 7, 0.0, 0.0),
            new Shot("02_along_the_deck", false, 5, 0.0, -4.0),
            new Shot("03_over_the_side", false, 7, 90.0, -18.0),
            new Shot("04_below_decks", false, 0, 180.0, -5.0),
            new Shot("05_listing_along_the_deck", true, 5, 0.0, -4.0),
            new Shot("06_listing_on_deck", true, 7, 0.0, 0.0),
            new Shot("07_water_below_decks", true, 0, 180.0, -12.0),
            new Shot("08_listing_over_the_side", true, 7, 90.0, -18.0),
        };

        private IEnumerator Start()
        {
            string folder = loop.Arguments.Capture;
            if (folder.Length == 0 || loop.Runner == null)
            {
                if (folder.Length != 0)
                {
                    Application.Quit(1);
                }

                yield break;
            }

            Application.runInBackground = true;
            loop.Hold = true;
            Directory.CreateDirectory(folder);
            MatchRunner runner = loop.Runner;
            ShipLayout layout = runner.Sim.Config.Ship;
            double late = loop.Arguments.Late > 0.0 ? loop.Arguments.Late : LateSeconds;
            StringBuilder told = new StringBuilder();
            foreach (Shot shot in Shots)
            {
                int tick = Ticks.FromSeconds(shot.Late ? late : EarlySeconds);
                while (runner.Tick() < tick && !runner.IsOver())
                {
                    loop.Advance(Mathf.Min(TicksPerFrame, tick - runner.Tick()));
                    yield return null;
                }

                view.Station = layout.Spawns[Mathf.Min(shot.Spawn, layout.Spawns.Count - 1)];
                view.StationYaw = SimMath.DegToRad(shot.YawDeg);
                view.StationPitch = SimMath.DegToRad(shot.PitchDeg);
                for (int frame = 0; frame < SettleFrames; frame++)
                {
                    yield return null;
                }

                ScreenCapture.CaptureScreenshot(Path.Combine(folder, shot.Name + ".png"));
                for (int frame = 0; frame < WriteFrames; frame++)
                {
                    yield return null;
                }

                told.Append(Told(shot.Name, runner));
            }

            File.WriteAllText(Path.Combine(folder, "captures.txt"), told.ToString(), new UTF8Encoding(false));
            Debug.Log("capture: " + Shots.Length + " shots in " + folder);
            Application.Quit(0);
        }

        /// <summary>What the sim has at a shot: the lines of captures.txt for it.</summary>
        private string Told(string shot, MatchRunner runner)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            ShipPose pose = runner.Sim.Pose();
            ShipStructure? structure = runner.Sim.Config.Ship.Structure;
            StringBuilder line = new StringBuilder();
            line.Append(shot).Append(" · ").Append(MatchTranscript.Clock(runner.Tick()));
            line.Append(" · trim ").Append(pose.TrimDeg.ToString("+0.0;-0.0", plain)).Append("°");
            line.Append(" · list ").Append(pose.HeelDeg.ToString("+0.0;-0.0", plain)).Append("°");
            line.Append(" · sunk ").Append(pose.Sink.ToString("F2", plain)).Append(" m");
            line.Append(" · ").Append(runner.Sim.State.Remaining().ToString(plain)).Append(" seats in");
            Vec3 eye = view.EyeInShip;
            line.Append(" · eye x ").Append(eye.X.ToString("F1", plain));
            line.Append(" y ").Append(eye.Y.ToString("F1", plain));
            line.Append(" z ").Append(eye.Z.ToString("F1", plain));
            line.Append(" (").Append(pose.WorldHeight(eye).ToString("F1", plain)).Append(" m over the sea)\n");
            List<string> wet = new List<string>();
            for (int cell = 0; structure != null && cell < pose.Levels.Length; cell++)
            {
                FloodCell held = structure.Cells[cell];
                Vec3 floor = new Vec3((held.Low.X + held.High.X) * 0.5, held.Low.Y, (held.Low.Z + held.High.Z) * 0.5);
                double depth = pose.Levels[cell] - pose.WorldHeight(floor);
                if (depth > CellMap.Dry)
                {
                    wet.Add(held.Name + " " + depth.ToString("F2", plain) + " m");
                }
            }

            line.Append("    water over the middle of the floor of: ");
            line.Append(wet.Count != 0 ? string.Join(", ", wet) : "no cell").Append('\n');
            return line.ToString();
        }
    }
}
