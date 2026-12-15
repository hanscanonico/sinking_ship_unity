using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// What a server's rooms may play (the Rust port's RoomOffer): the fleet's ships, their
    /// scenarios and the bot tiers whose profiles read without a problem, each read once at the
    /// server's start. A host's CHOICES are checked here as the hostile input they are (Check):
    /// every unmade choice made, and refused where the server plays no such match.
    /// </summary>
    public sealed class RoomOffer
    {
        private readonly MatchRules _matchRules;

        /// <summary>The fleet's ships, the match rules' own among them.</summary>
        private readonly List<string> _ships;
        private readonly List<string> _scenarios;

        /// <summary>Each tier's profile, read without a problem.</summary>
        private readonly Dictionary<string, BotProfile> _profiles = new Dictionary<string, BotProfile>();

        /// <summary>The choices every match is made over: each ship and scenario read once.</summary>
        private readonly MatchChoices _over = new MatchChoices();

        public RoomOffer(MatchRules matchRules)
        {
            _matchRules = matchRules;
            _ships = new Fleet(matchRules.DataRoot).Names();
            string own = OwnShip();
            if (own.Length != 0 && !_ships.Contains(own))
            {
                _ships.Add(own);
            }

            List<string> tiers = Directory.Exists(Path.Combine(matchRules.DataRoot, BotProfile.Directory))
                ? BotProfile.Tiers(matchRules.DataRoot)
                : new List<string>();
            if (!tiers.Contains(matchRules.BotTier))
            {
                tiers.Add(matchRules.BotTier);
            }

            foreach (string tier in tiers)
            {
                BotProfile? profile = RoomChoices.IsName(tier) ? BotProfile.ForTier(matchRules.DataRoot, tier) : null;
                if (profile != null && profile.Problems().Count == 0)
                {
                    _profiles[tier] = profile;
                }
            }

            _scenarios = ScenariosOf(matchRules.DataRoot, _ships);
        }

        /// <summary>The ships a room may play, by name.</summary>
        public IReadOnlyList<string> Ships => _ships;

        /// <summary>A tier's profile; null for a tier the data has none of, or one with problems.</summary>
        public BotProfile? Profile(string tier)
        {
            return _profiles.TryGetValue(tier, out BotProfile profile) ? profile : null;
        }

        /// <summary>The match choices make with a seed, its ships shared with every match of this offer's; null, and why, for none.</summary>
        public MatchConfig? Config(RoomChoices choices, long matchSeed, out string why)
        {
            return choices.Config(_matchRules, _over, matchSeed, out why);
        }

        /// <summary>
        /// Choices asked for a room of so many players, every unmade one made — the ship her
        /// scenario's or the match rules', the bots the match rules', the seats as near the match
        /// rules' as she takes —; null, and why, where the server plays no such match.
        /// </summary>
        public RoomChoices? Check(RoomChoices asked, int players, out string why)
        {
            if (asked.Crowd)
            {
                why = "a crowd plays offline only";
                return null;
            }

            RoomChoices filled = asked.Copy();
            if (filled.Ship.Length == 0)
            {
                filled.Ship = ShipOf(filled.Scenario);
            }

            if (!_ships.Contains(filled.Ship))
            {
                why = "no ship called " + filled.Ship;
                return null;
            }

            if (filled.Scenario.Length != 0 && !(_scenarios.Contains(filled.Scenario) && ShipOf(filled.Scenario) == filled.Ship))
            {
                why = filled.Scenario + " is no scenario of " + filled.Ship;
                return null;
            }

            if (filled.BotTier.Length == 0)
            {
                filled.BotTier = _matchRules.BotTier;
            }

            if (filled.Time.Length == 0)
            {
                filled.Time = RoomChoices.Times[0];
            }

            if (Array.IndexOf(RoomChoices.Times, filled.Time) < 0)
            {
                why = "no time of day called " + filled.Time;
                return null;
            }

            if (!_profiles.ContainsKey(filled.BotTier))
            {
                why = "no bot tier called " + filled.BotTier;
                return null;
            }

            ShipLayout? layout = _over.LayoutOf(_matchRules, filled.Ship);
            if (layout == null)
            {
                why = filled.Ship + " does not read";
                return null;
            }

            if (filled.Seats == 0)
            {
                filled.Seats = layout.SeatsNear(_matchRules.Seats);
            }

            if (filled.Seats < layout.MinSeats || filled.Seats > SimMath.Min(layout.MaxSeats, 0xFF))
            {
                why = filled.Ship + " takes " + Whole(layout.MinSeats) + " to " + Whole(layout.MaxSeats) + " seats, not "
                    + Whole(filled.Seats);
                return null;
            }

            if (filled.Seats < players)
            {
                why = Whole(filled.Seats) + " seats for " + Whole(players) + " players";
                return null;
            }

            List<string> problems = filled.Choices(_over, 0).Problems(_matchRules);
            if (problems.Count != 0)
            {
                why = string.Join("; ", problems);
                return null;
            }

            why = "";
            return filled;
        }

        private string OwnShip()
        {
            return _matchRules.Ship != null ? Fleet.NameOf(_matchRules.Ship) : "";
        }

        /// <summary>The ship a scenario is of, among those offered; the match rules' own for none, "" for a scenario of no ship offered.</summary>
        private string ShipOf(string scenario)
        {
            if (scenario.Length == 0)
            {
                return OwnShip();
            }

            foreach (string ship in _ships)
            {
                if (scenario.StartsWith(ship + "_", StringComparison.Ordinal))
                {
                    return ship;
                }
            }

            return "";
        }

        /// <summary>The scenarios of the data that are a ship's of these, by name, sorted.</summary>
        private static List<string> ScenariosOf(string dataRoot, List<string> ships)
        {
            List<string> found = new List<string>();
            string folder = Path.Combine(dataRoot, Fleet.Scenarios);
            if (!Directory.Exists(folder))
            {
                return found;
            }

            foreach (string file in Directory.GetFiles(folder, "*.json"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (RoomChoices.IsName(name) && ships.Exists(ship => name.StartsWith(ship + "_", StringComparison.Ordinal)))
                {
                    found.Add(name);
                }
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }

        private static string Whole(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
