using System;
using System.Globalization;

namespace SinkingShip.Crowd
{
    /// <summary>
    /// What `make crowd` is told:
    ///
    ///   --server=ws://127.0.0.1:47923/ws  --players=8  --per-room=8  --ship=NAME  --seats=N
    ///   --quick  --bots  --seconds=60  --every=5  --stagger=S  --data=Data
    /// </summary>
    public sealed class CrowdArgs
    {
        public string Server = "ws://127.0.0.1:47923/ws";
        public int Players = 8;
        public int PerRoom = 8;

        /// <summary>The ship a room's host chooses; "" for the server's own.</summary>
        public string Ship = "";

        /// <summary>The seats a room's host chooses; 0 for the ship's.</summary>
        public int Seats;

        /// <summary>Quick games, not rooms made, chosen and joined by code.</summary>
        public bool Quick;

        /// <summary>Each seat a bot of the match's tier, not a wanderer.</summary>
        public bool Bots;
        public double Seconds = 60.0;

        /// <summary>Seconds between reports.</summary>
        public double Every = 5.0;

        /// <summary>Seconds between one room's players dialling and the next's.</summary>
        public double Stagger;
        public string Data = "Data";

        /// <summary>The arguments read, or null with why on error when one is not known or not a number.</summary>
        public static CrowdArgs? Parse(string[] args, out string why)
        {
            CrowdArgs parsed = new CrowdArgs();
            why = "";
            foreach (string arg in args)
            {
                int equals = arg.IndexOf('=');
                string key = equals < 0 ? arg : arg.Substring(0, equals);
                string value = equals < 0 ? "" : arg.Substring(equals + 1);
                double number = 0.0;
                bool numeric = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
                switch (key)
                {
                    case "--quick":
                        parsed.Quick = true;
                        continue;
                    case "--bots":
                        parsed.Bots = true;
                        continue;
                    case "--server":
                        parsed.Server = value;
                        continue;
                    case "--ship":
                        parsed.Ship = value;
                        continue;
                    case "--data":
                        parsed.Data = value;
                        continue;
                }

                if (!numeric || number < 0.0)
                {
                    why = "not a number: " + arg;
                    return null;
                }

                switch (key)
                {
                    case "--players":
                        parsed.Players = (int)number;
                        break;
                    case "--per-room":
                        parsed.PerRoom = Math.Max(1, (int)number);
                        break;
                    case "--seats":
                        parsed.Seats = (int)number;
                        break;
                    case "--seconds":
                        parsed.Seconds = number;
                        break;
                    case "--every":
                        parsed.Every = Math.Max(0.5, number);
                        break;
                    case "--stagger":
                        parsed.Stagger = number;
                        break;
                    default:
                        why = "no switch " + key;
                        return null;
                }
            }

            return parsed;
        }
    }
}
