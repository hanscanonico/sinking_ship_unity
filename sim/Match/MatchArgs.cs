using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SinkingShip.Core;

namespace SinkingShip.Match
{
    /// <summary>
    /// The arguments a headless match takes:
    ///   --seed=N  --seats=N  --ship=NAME  --scenario=NAME  --stop=MM:SS  --hit=PATH|NAME  --fast[=0]
    ///   --goal=last_standing|survival  --bonuses[=0]  --seconds=S
    ///   --data=FOLDER  --fixtures=FOLDER
    /// --seed, --seats, --ship, --scenario, --hit, --fast, --goal and --bonuses are the match
    /// choices (MatchChoices), each one not given the match data's; --stop (or --seconds, in
    /// seconds) is the match time a run is stopped at and reported unfinished. The part of the
    /// Godot game's MatchArgs (scenes/match/match_args.gd) a headless match reads, and two
    /// arguments of the sim's own: the Data folder the match plays from, and the folder a
    /// tool's test fixtures lie in (MatchChoices.Fixtures).
    /// </summary>
    public sealed class MatchArgs
    {
        /// <summary>The match choices --ship, --seats, --seed, --fast, --goal, --bonuses, --scenario and --hit made.</summary>
        public MatchChoices Choices = new MatchChoices();

        /// <summary>Whether --fast or --fast=0 chose the pace, rather than leaving it to who plays.</summary>
        public bool PaceGiven = false;

        /// <summary>How much match time a headless run may take before it stops, unfinished (STOP=, --seconds).</summary>
        public double Seconds = 900.0;

        /// <summary>The Data folder the match plays from (--data).</summary>
        public string Data = "Data";

        /// <summary>The arguments nothing here reads, each as it was given.</summary>
        public List<string> Unknown = new List<string>();

        /// <summary>The seconds a text says: mm:ss, h:mm:ss or plain seconds.</summary>
        public static double ClockSeconds(string text)
        {
            double seconds = 0.0;
            foreach (string part in text.Split(':'))
            {
                seconds = (seconds * 60.0) + ToFloat(part);
            }

            return seconds;
        }

        public static MatchArgs Parse(IReadOnlyList<string> args)
        {
            MatchArgs parsed = new MatchArgs();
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
                    case "--seats":
                        parsed.Choices.Seats = ToInt(value);
                        break;
                    case "--ship":
                        parsed.Choices.Ship = value;
                        break;
                    case "--scenario":
                        parsed.Choices.Scenario = value;
                        break;
                    case "--seconds":
                        parsed.Seconds = ToFloat(value);
                        break;
                    case "--stop":
                        parsed.Seconds = ClockSeconds(value);
                        break;
                    case "--hit":
                        parsed.Choices.Hit = value;
                        break;
                    case "--fast":
                        parsed.Choices.Fast = value != "0";
                        parsed.PaceGiven = true;
                        break;
                    case "--goal":
                        parsed.Choices.Goal = value;
                        break;
                    case "--bonuses":
                        parsed.Choices.Bonuses = value != "0";
                        break;
                    case "--data":
                        parsed.Data = value;
                        break;
                    case "--fixtures":
                        parsed.Choices.Fixtures = value;
                        break;
                    default:
                        parsed.Unknown.Add(arg);
                        break;
                }
            }

            return parsed;
        }

        /// <summary>
        /// A text's whole number as the Godot engine reads one: its digits, whatever stands
        /// between them, up to the first point, with its sign; 0 for none.
        /// </summary>
        public static int ToInt(string text)
        {
            long number = 0;
            bool negative = false;
            bool any = false;
            foreach (char glyph in text)
            {
                if (glyph == '.')
                {
                    break;
                }

                if (glyph >= '0' && glyph <= '9')
                {
                    number = (number * 10) + (glyph - '0');
                    any = true;
                    if (number > int.MaxValue)
                    {
                        return negative ? int.MinValue : int.MaxValue;
                    }
                }
                else if (glyph == '-' && !any)
                {
                    negative = true;
                }
            }

            return (int)(negative ? -number : number);
        }

        /// <summary>A text's number, read as far as it is one; 0 for none.</summary>
        public static double ToFloat(string text)
        {
            StringBuilder number = new StringBuilder();
            bool point = false;
            foreach (char glyph in text.Trim())
            {
                bool digit = glyph >= '0' && glyph <= '9';
                bool sign = (glyph == '-' || glyph == '+') && number.Length == 0;
                bool dot = glyph == '.' && !point;
                if (!digit && !sign && !dot)
                {
                    break;
                }

                point = point || dot;
                number.Append(glyph);
            }

            return double.TryParse(number.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double read)
                ? read
                : 0.0;
        }
    }
}
