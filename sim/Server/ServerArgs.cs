using System.Collections.Generic;
using System.Globalization;
using SinkingShip.Core;

namespace SinkingShip.Server
{
    /// <summary>
    /// What `make serve` is told, the Godot game's `--server` flags of MatchArgs:
    ///
    ///   --data=DIR  --port=N  --bind=ADDRESS  --matches=N  --seed=N
    ///
    /// --port and --bind are ServerRules' unless given; the server quits once --matches
    /// matches have finished (forever at 0); --seed makes every match's seed repeat, never
    /// the room codes. Anything else is a problem, and the server does not start.
    /// </summary>
    public sealed class ServerArgs
    {
        /// <summary>The data root: Data/ of this checkout unless given.</summary>
        public string Data = "Data";

        /// <summary>0 and "" when not given: ServerRules' port and address.</summary>
        public int Port;
        public string BindAddress = "";

        /// <summary>Matches the server finishes before it quits; 0 for no end.</summary>
        public int Matches;

        /// <summary>The seed as typed, through MatchChoices' rule; "" for none.</summary>
        public MatchChoices Choices = new MatchChoices();

        public readonly List<string> Problems = new List<string>();

        public static ServerArgs Parse(IReadOnlyList<string> args)
        {
            ServerArgs parsed = new ServerArgs();
            foreach (string arg in args)
            {
                int equals = arg.IndexOf('=');
                string key = equals < 0 ? arg : arg.Substring(0, equals);
                string value = equals < 0 ? "" : arg.Substring(equals + 1);
                switch (key)
                {
                    case "--data":
                        parsed.Data = value;
                        break;
                    case "--port":
                        parsed.Port = parsed.Number(key, value, 1, 65535);
                        break;
                    case "--bind":
                        parsed.BindAddress = value;
                        break;
                    case "--matches":
                        parsed.Matches = parsed.Number(key, value, 0, int.MaxValue);
                        break;
                    case "--seed":
                        parsed.Choices = parsed.Choices.WithSeed(value);
                        break;
                    default:
                        parsed.Problems.Add("unknown argument: " + arg);
                        break;
                }
            }

            parsed.Problems.AddRange(parsed.Choices.SeedProblems());
            return parsed;
        }

        private int Number(string key, string value, int least, int most)
        {
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number >= least && number <= most)
            {
                return number;
            }

            Problems.Add(key + ": " + value + " is not a whole number from " + least + " to " + most);
            return 0;
        }
    }
}
