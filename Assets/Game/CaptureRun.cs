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
    /// hit, two of them the observer's, from off her; then the match is played for a while as
    /// a player has it, out of a seat's eyes, and its frames timed; the later shots are at
    /// --late seconds of match time. Without --capture it does nothing.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class CaptureRun : MonoBehaviour
    {
        /// <summary>
        /// Seconds a shot is held before it is taken, for the exposure to come to it from the
        /// last one's and the sea to settle; frames the match is played before its frames are
        /// timed; and frames after a shot, for the file to be written.
        /// </summary>
        public const float SettleSeconds = 6f;
        public const int SettleFrames = 120;
        public const int WriteFrames = 5;

        /// <summary>Ticks stepped a frame on the way to a shot's moment.</summary>
        public const int TicksPerFrame = 90;

        public const double EarlySeconds = 2.0;
        public const double LateSeconds = 150.0;

        /// <summary>The shot out of a seat's own eyes, the match playing, and how many frames of it are timed.</summary>
        public const string SeatShot = "09_out_of_a_seat";
        public const int TimedFrames = 600;

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        private readonly struct Shot
        {
            public readonly string Name;
            public readonly bool Late;
            public readonly Vec3 Feet;
            public readonly int Spawn;
            public readonly double YawDeg;
            public readonly double PitchDeg;

            /// <summary>A shot from where a seat spawns.</summary>
            public Shot(string name, bool late, int spawn, double yawDeg, double pitchDeg)
            {
                Name = name;
                Late = late;
                Feet = Vec3.Zero;
                Spawn = spawn;
                YawDeg = yawDeg;
                PitchDeg = pitchDeg;
            }

            /// <summary>
            /// A shot from feet at a point of the world off her — x toward her bow, y over the
            /// sea, z to starboard —, looking at her middle: the observer's.
            /// </summary>
            public Shot(string name, bool late, Vec3 feet, double pitchDeg)
            {
                Name = name;
                Late = late;
                Feet = feet;
                Spawn = -1;
                YawDeg = SimMath.RadToDeg(System.Math.Atan2(-feet.Z, -feet.X));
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
            new Shot("05_off_her_starboard_bow", false, new Vec3(36.0, 2.4, 24.0), -3.0),
            new Shot("06_off_her_port_quarter", false, new Vec3(-38.0, 2.4, -22.0), -3.0),
            new Shot("07_over_her_port_quarter", false, new Vec3(-34.0, 15.0, -18.0), -28.0),
            new Shot("08_over_her_starboard_side", false, new Vec3(2.0, 19.0, 26.0), -35.0),
            new Shot("10_listing_along_the_deck", true, 5, 0.0, -4.0),
            new Shot("11_listing_on_deck", true, 7, 0.0, 0.0),
            new Shot("12_water_below_decks", true, 0, 40.0, -20.0),
            new Shot("13_listing_over_the_side", true, 7, 90.0, -18.0),
            new Shot("14_listing_off_her_starboard_bow", true, new Vec3(36.0, 2.4, 24.0), -3.0),
            new Shot("15_listing_over_her_starboard_side", true, new Vec3(2.0, 19.0, 26.0), -35.0),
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
            bool played = false;
            foreach (Shot shot in Shots)
            {
                if (shot.Late && !played)
                {
                    played = true;
                    List<float> frames = new List<float>();
                    yield return Played(folder, frames);
                    told.Append(Timed(frames));
                    told.Append(Told(SeatShot, runner));
                    loop.Hold = true;
                }

                int tick = Ticks.FromSeconds(shot.Late ? late : EarlySeconds);
                while (runner.Tick() < tick && !runner.IsOver())
                {
                    loop.Advance(Mathf.Min(TicksPerFrame, tick - runner.Tick()));
                    yield return null;
                }

                view.Station = shot.Spawn < 0 ? shot.Feet : layout.Spawns[Mathf.Min(shot.Spawn, layout.Spawns.Count - 1)];
                view.StationYaw = SimMath.DegToRad(shot.YawDeg);
                view.StationPitch = SimMath.DegToRad(shot.PitchDeg);
                view.StationInWorld = shot.Spawn < 0;
                yield return new WaitForSecondsRealtime(SettleSeconds);

                ScreenCapture.CaptureScreenshot(Path.Combine(folder, shot.Name + ".png"));
                for (int frame = 0; frame < WriteFrames; frame++)
                {
                    yield return null;
                }

                told.Append(Told(shot.Name, runner));
            }

            File.WriteAllText(Path.Combine(folder, "captures.txt"), told.ToString(), new UTF8Encoding(false));
            Debug.Log("capture: " + (Shots.Length + 1) + " shots in " + folder);
            Application.Quit(0);
        }

        /// <summary>
        /// The match played as a player has it — stepped at 30 Hz, looked at out of a seat's
        /// eyes — with the frame cap off: every frame's time, and at the end a shot.
        /// </summary>
        private IEnumerator Played(string folder, List<float> frames)
        {
            int vSync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            view.Station = null;
            loop.Hold = false;
            for (int frame = 0; frame < SettleFrames; frame++)
            {
                yield return null;
            }

            for (int frame = 0; frame < TimedFrames; frame++)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
            }

            ScreenCapture.CaptureScreenshot(Path.Combine(folder, SeatShot + ".png"));
            for (int frame = 0; frame < WriteFrames; frame++)
            {
                yield return null;
            }

            QualitySettings.vSyncCount = vSync;
        }

        /// <summary>The line of captures.txt for the frames timed: the median, the hundredth worst and the worst.</summary>
        private static string Timed(List<float> frames)
        {
            List<float> sorted = new List<float>(frames);
            sorted.Sort();
            CultureInfo plain = CultureInfo.InvariantCulture;
            return "frames · " + sorted.Count.ToString(plain) + " played with the cap off at "
                + Screen.width.ToString(plain) + "×" + Screen.height.ToString(plain) + " · median "
                + sorted[sorted.Count / 2].ToString("F1", plain) + " ms · 99th "
                + sorted[sorted.Count * 99 / 100].ToString("F1", plain) + " ms · worst "
                + sorted[sorted.Count - 1].ToString("F1", plain) + " ms · "
                + SystemInfo.graphicsDeviceName + (char)10;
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
            line.Append(" (").Append(pose.WorldHeight(eye).ToString("F1", plain)).Append(" m over the sea)");
            line.Append((char)10);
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
            line.Append(wet.Count != 0 ? string.Join(", ", wet) : "no cell").Append((char)10);
            return line.ToString();
        }
    }
}
