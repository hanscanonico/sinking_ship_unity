using System.Collections.Generic;
using System.Globalization;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The arguments the game takes on its command line, after Unity's own:
    ///   --seed=N  --ship=NAME  --seats=N  --fast[=0]  --goal=last_standing|survival
    ///   --bonuses[=0]  --scenario=NAME  --watch  --data=FOLDER  --capture=FOLDER  --late=SECONDS  --replay=PATH
    /// The match choices are `make match`'s (sim/Match/MatchArgs), each one not given left to
    /// who asks; --watch seats a bot where the player would sit; --data is the Data folder the
    /// match plays from; --capture runs the capture sweep into a folder and quits (CaptureRun),
    /// its later shots at --late seconds of match time. Anything else is Unity's, and passed over.
    /// </summary>
    public sealed class MatchArguments
    {
        public MatchChoices Choices = new MatchChoices();

        /// <summary>The choices the command line made, by name: only these override the scene's.</summary>
        public HashSet<string> Given = new HashSet<string>();

        public string Data = "";
        public string Capture = "";

        /// <summary>A replay file to watch instead of playing a match (--replay=PATH); empty for none.</summary>
        public string Replay = "";
        public double Late = -1.0;

        /// <summary>The beginnings of the names of the only shots a capture takes, by commas; empty for every one.</summary>
        public string Shots = "";

        /// <summary>Whether every seat is drawn as the capsule of its body and no person: to time what the people cost.</summary>
        public bool Capsules;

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
                    case "--goal":
                        parsed.Choices.Goal = value;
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
                    case "--capsules":
                        parsed.Capsules = value != "0";
                        break;
                    case "--shots":
                        parsed.Shots = value;
                        break;
                    case "--late":
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed.Late);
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
