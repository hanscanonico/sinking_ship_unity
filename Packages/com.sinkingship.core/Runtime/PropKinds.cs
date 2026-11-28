using System;
using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core
{
    /// <summary>
    /// Every kind of prop there is (PropKind), by name: the files under Data/props, each
    /// loaded the first time it is asked for and kept. In the Godot game these are
    /// PropKind's static named() and names(), which keep what they load in a static; the
    /// sim keeps no static state, so the kinds are an object a ship's props are handed as
    /// she is loaded (ShipProp.Kinds).
    /// </summary>
    public sealed class PropKinds
    {
        /// <summary>Where the Godot game keeps them: what a prop's problem names.</summary>
        public const string GodotDirectory = "res://data/props";

        private readonly string _dataRoot;
        private readonly Dictionary<string, PropKind?> _loaded = new Dictionary<string, PropKind?>();

        /// <summary>The kinds in the Data folder at a path.</summary>
        public PropKinds(string dataRoot)
        {
            _dataRoot = dataRoot;
        }

        /// <summary>The kind of a name (Data/props/NAME.json), loaded once; null when there is none.</summary>
        public PropKind? Named(string kindName)
        {
            if (!_loaded.TryGetValue(kindName, out PropKind? kind))
            {
                string relative = PropKind.Directory + "/" + kindName + ".json";
                string file = Path.Combine(_dataRoot, PropKind.Directory, kindName + ".json");
                kind = File.Exists(file) ? ShipLoaders.ReadPropKind(Json.Parse(File.ReadAllText(file)), relative) : null;
                _loaded.Add(kindName, kind);
            }

            return kind;
        }

        /// <summary>Every kind there is, by name, in name order.</summary>
        public List<string> Names()
        {
            List<string> found = new List<string>();
            string directory = Path.Combine(_dataRoot, PropKind.Directory);
            if (Directory.Exists(directory))
            {
                foreach (string file in Directory.GetFiles(directory, "*.json"))
                {
                    found.Add(Path.GetFileNameWithoutExtension(file));
                }
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }
    }
}
