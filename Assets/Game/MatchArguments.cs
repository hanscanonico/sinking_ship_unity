using System.Collections.Generic;
using System.Globalization;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The arguments the game takes on its command line, after Unity's own:
    ///   --seed=N  --ship=NAME  --seats=N  --fast[=0]
    ///   --bonuses[=0]  --scenario=NAME  --watch  --autopilot  --data=FOLDER  --capture=FOLDER  --late=SECONDS
    ///   --observer  --observer-side=starboard|port  --observer-cells  --replay=PATH  --language=en|fr|es
    ///   --settings=sound|controls|keys|graphics  --time=afternoon|dusk
    ///   --connect=ws://HOST:PORT  --create | --room=CODE  --name=NAME  --autoplay  --start-at=N
    ///   --bench=SECONDS
    /// The match choices are `make match`'s (sim/Match/MatchArgs), each one not given left to
    /// who asks; --watch seats a bot where the player would sit; --autopilot has a bot play the
    /// player's seat, the seat still the player's to see and be told of — its out plate, its
    /// win's plate — so a script reaches them (the Rust game's --autopilot); --data is the Data folder the
    /// match plays from; --capture runs the capture sweep into a folder and quits (CaptureRun),
    /// its later shots at --late seconds of match time; --observer opens the observer camera for
    /// QA in place of the eyes (ObserverCamera, D14), watching from her starboard side, or from
    /// her port side with --observer-side=port, her cells drawn over it with --observer-cells
    /// (CellOverlay); --language speaks that language this run, over
    /// the one saved in the settings and the system's (Language.Chosen), saving nothing;
    /// --settings opens the menu's settings screen on that page (SettingsMenu), to see it;
    /// --time sees the run's matches in that light (SkyClock), over the settings', saving nothing;
    /// --connect plays online on that server (OnlineLink), creating a room or joining one by
    /// its code, under --name or the one remembered; with --autoplay a bot plays there with no
    /// scene (OnlineAutoplay), the room's creator starting the match once --start-at players are in;
    /// --bench times the match's load and so many seconds of its frames once it is live, and quits (BenchRun).
    /// Anything else is Unity's, and passed over.
    /// </summary>
    public sealed class MatchArguments
    {
        public MatchChoices Choices = new MatchChoices();

        /// <summary>The choices the command line made, by name: only these override the scene's.</summary>
        public HashSet<string> Given = new HashSet<string>();

        public string Data = "";
        public string Capture = "";

        /// <summary>Seconds of the match a bench times once it is live (--bench=SECONDS, BenchRun); 0 or less for none.</summary>
        public double Bench = -1.0;

        /// <summary>A replay file to watch instead of playing a match (--replay=PATH); empty for none.</summary>
        public string Replay = "";
        public double Late = -1.0;

        /// <summary>
        /// Seconds the menu stands before it plays the match the command line names, with a seed
        /// of its own (--menu=SECONDS): a bench of a Play from the menu, her sinking baked ahead
        /// meanwhile as it is for someone choosing (NextMatch). Less than 0 for none.
        /// </summary>
        public double Menu = -1.0;

        /// <summary>--play=DIR: the folder a driver plays the local seat from (PlayDriver); empty for the keys.</summary>
        public string Play = "";

        /// <summary>The language this run speaks (--language=fr), by its code; empty for the saved one or the system's.</summary>
        public string Language = "";

        /// <summary>The time of day this run is seen in (--time=dusk), by its code (Dusk.Codes); empty for the settings'.</summary>
        public string Time = "";

        /// <summary>The page of the settings screen the menu opens on (--settings=keys); empty for none.</summary>
        public string Settings = "";

        /// <summary>The beginnings of the names of the only shots a capture takes, by commas; empty for every one.</summary>
        public string Shots = "";

        /// <summary>The server to play online on (--connect=ws://HOST:PORT); empty to play here.</summary>
        public string Connect = "";

        /// <summary>Online: create a room (--create), or join the one of this code (--room=CODE), as this name (--name=NAME).</summary>
        public bool CreateRoom;
        public string Room = "";
        public string Name = "";

        /// <summary>Online, a bot plays the seat with no scene (OnlineAutoplay), its room's creator starting once StartAt players are in.</summary>
        public bool Autoplay;
        public int StartAt = 1;

        /// <summary>A bot plays the player's seat, which stays the player's to see and be told of (--autopilot): the match is `make match`'s on the same choices.</summary>
        public bool Autopilot;

        /// <summary>Whether every seat is drawn as the capsule of its body and no person: to time what the people cost.</summary>
        public bool Capsules;

        /// <summary>The elevated observer camera instead of a seat's eyes: a tool, never a menu's (D14).</summary>
        public bool Observer;

        /// <summary>Which side of her the observer camera watches from.</summary>
        public ObserverCamera.Beam ObserverSide = ObserverCamera.Beam.Starboard;

        /// <summary>Her cells and their water drawn over the observer's view (CellOverlay): a tool, never a player's view.</summary>
        public bool ObserverCells;

        public static MatchArguments Parse(IReadOnlyList<string> args)
        {
            MatchArguments parsed = new MatchArguments();
            foreach (string arg in args)
            {
                int cut = arg.IndexOf('=');
                string name = cut < 0 ? arg : arg.Substring(0, cut);
                string value = cut < 0 ? "" : arg.Substring(cut + 1);
                switch (name)
                {
                    case "--seed":
                        parsed.Choices.SeedText = value;
                        break;
                    case "--ship":
                        parsed.Choices.Ship = value;
                        break;
                    case "--seats":
                        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed.Choices.Seats);
                        break;
                    case "--fast":
                        parsed.Choices.Fast = value != "0";
                        break;
                    case "--bonuses":
                        parsed.Choices.Bonuses = value != "0";
                        break;
                    case "--scenario":
                        parsed.Choices.Scenario = value;
                        break;
                    case "--watch":
                        parsed.Choices.Watch = value != "0";
                        break;
                    case "--data":
                        parsed.Data = value;
                        break;
                    case "--replay":
                        parsed.Replay = value;
                        break;
                    case "--capture":
                        parsed.Capture = value;
                        break;
                    case "--autopilot":
                        parsed.Autopilot = value != "0";
                        break;
                    case "--capsules":
                        parsed.Capsules = value != "0";
                        break;
                    case "--shots":
                        parsed.Shots = value;
                        break;
                    case "--observer":
                        parsed.Observer = value != "0";
                        break;
                    case "--observer-side":
                        ObserverCamera.Beam? side = ObserverCamera.SideNamed(value);
                        if (side == null)
                        {
                            UnityEngine.Debug.LogWarning("--observer-side takes starboard or port, not " + value);
                        }

                        parsed.ObserverSide = side ?? ObserverCamera.Beam.Starboard;
                        break;
                    case "--observer-cells":
                        parsed.ObserverCells = value != "0";
                        break;
                    case "--language":
                        parsed.Language = value;
                        break;
                    case "--time":
                        if (Dusk.Parse(value) == null)
                        {
                            UnityEngine.Debug.LogWarning("--time takes afternoon or dusk, not " + value);
                        }

                        parsed.Time = value;
                        break;
                    case "--settings":
                        parsed.Settings = value;
                        break;
                    case "--play":
                        parsed.Play = value;
                        break;
                    case "--connect":
                        parsed.Connect = value;
                        break;
                    case "--create":
                        parsed.CreateRoom = value != "0";
                        break;
                    case "--room":
                        parsed.Room = value;
                        break;
                    case "--name":
                        parsed.Name = value;
                        break;
                    case "--autoplay":
                        parsed.Autoplay = value != "0";
                        break;
                    case "--start-at":
                        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed.StartAt);
                        break;
                    case "--late":
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed.Late);
                        break;
                    case "--bench":
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed.Bench);
                        break;
                    case "--menu":
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed.Menu);
                        break;
                    default:
                        continue;
                }

                parsed.Given.Add(name);
            }

            return parsed;
        }
    }
}
