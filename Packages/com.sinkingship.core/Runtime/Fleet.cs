using System;
using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The ships a match can be played on, by name (SH30): each one's layout and structure
    /// Data/ships/NAME.json, struck in her open-sea scenario Data/sinking/NAME_open_sea.json
    /// — or in another of hers, Data/sinking/NAME_SETTING.json, a coast's shallow water
    /// (SH32). The menu's ship picker, --ship, --scenario and the tools' SHIP= and SCENARIO=
    /// all ask here (D13); the match data names the default (MatchRules). A test-only ship
    /// (SH33) — a variant of one of the fleet's, NAME_VARIANT, under the tests' fixture ships
    /// — plays by name, struck in her ship's open sea, and is never among Names(): the menu
    /// never offers one.
    ///
    /// The Godot game asks its resource loader by res:// path; here a fleet is of a Data
    /// folder, and of the folder the test-only ships lie in when there is one.
    /// </summary>
    public sealed class Fleet
    {
        public const string Ships = "ships";
        public const string Scenarios = "sinking";
        public const string OpenSea = "_open_sea";

        private readonly string _dataRoot;
        private readonly string? _testShips;

        /// <summary>
        /// The fleet of the Data folder at a path; its test-only ships, when given, the
        /// NAME.json files of a folder.
        /// </summary>
        public Fleet(string dataRoot, string? testShips = null)
        {
            _dataRoot = dataRoot;
            _testShips = testShips;
        }

        /// <summary>Every ship there is an open-sea scenario for, by name, in name order.</summary>
        public List<string> Names()
        {
            List<string> found = new List<string>();
            string directory = Path.Combine(_dataRoot, Ships);
            if (Directory.Exists(directory))
            {
                foreach (string file in Directory.GetFiles(directory, "*.json"))
                {
                    string shipName = Path.GetFileNameWithoutExtension(file);
                    if (File.Exists(ScenarioFile(shipName + OpenSea)))
                    {
                        found.Add(shipName);
                    }
                }
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }

        /// <summary>
        /// The ship called a name — of the fleet, or a test-only one; null when there is none.
        /// </summary>
        public ShipLayout? Layout(string shipName)
        {
            string? file = null;
            if (Names().Contains(shipName))
            {
                file = Path.Combine(_dataRoot, Ships, shipName + ".json");
            }
            else if (Tested(shipName))
            {
                file = Path.Combine(_testShips!, shipName + ".json");
            }

            if (file == null)
            {
                return null;
            }

            ShipLayout layout = ShipLoaders.ReadShipLayout(
                Json.Parse(File.ReadAllText(file)), Ships + "/" + shipName + ".json", new PropKinds(_dataRoot));
            layout.ResourceName = shipName;
            return layout;
        }

        /// <summary>
        /// Her open-sea scenario — a test-only ship's, her ship's; null when there is no ship
        /// called a name.
        /// </summary>
        public SinkScenario? Scenario(string shipName)
        {
            if (Names().Contains(shipName))
            {
                return Load(shipName + OpenSea);
            }

            if (Tested(shipName))
            {
                return Load(ShipOf(shipName) + OpenSea);
            }

            return null;
        }

        /// <summary>Whether a name is a test-only ship's: a variant of a ship of the fleet's.</summary>
        private bool Tested(string shipName)
        {
            return ShipOf(shipName).Length != 0
                && _testShips != null
                && File.Exists(Path.Combine(_testShips, shipName + ".json"));
        }

        /// <summary>
        /// The scenario called a name — one of a ship's of the fleet, its name hers and the
        /// setting's (steamer_coast) — or null when the fleet has none.
        /// </summary>
        public SinkScenario? Setting(string scenarioName)
        {
            if (ShipOf(scenarioName).Length == 0 || !File.Exists(ScenarioFile(scenarioName)))
            {
                return null;
            }

            return Load(scenarioName);
        }

        /// <summary>The ship of the fleet whose scenario a name is, or empty for none.</summary>
        public string ShipOf(string scenarioName)
        {
            foreach (string shipName in Names())
            {
                if (scenarioName.StartsWith(shipName + "_", StringComparison.Ordinal))
                {
                    return shipName;
                }
            }

            return "";
        }

        /// <summary>The name a ship goes by: her file's.</summary>
        public static string NameOf(ShipLayout ship)
        {
            return ship.ResourceName;
        }

        private string ScenarioFile(string scenarioName)
        {
            return Path.Combine(_dataRoot, Scenarios, scenarioName + ".json");
        }

        private SinkScenario Load(string scenarioName)
        {
            string relative = Scenarios + "/" + scenarioName + ".json";
            return SinkingLoaders.ReadSinkScenario(
                Json.Parse(File.ReadAllText(ScenarioFile(scenarioName))), relative, new DataFiles(_dataRoot));
        }
    }
}
